using UnityEngine;

/// <summary>İngiliz anahtarıyla tren tamiri ve bakımı. Yürüyünce bırakılır; o ana kadar sıkılan cıvatalar sayılır.</summary>
public class PlayerWorkState : PlayerState
{
    const string Clip = "Working_B";
    // Animasyonda anahtarın bir turda dört kez indiği anlar
    static readonly float[] Hits = { 0.275f, 0.525f, 0.775f, 1.02f };
    const float Speed = 0.6f;

    IWrenchJob job;
    Vector3 spot;
    float before, rest;

    public PlayerWorkState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public void Repair(IWrenchJob target)
    {
        job = target;
        stateMachine.ChangeState(this);
    }

    public override void Enter()
    {
        base.Enter();
        before = 0;
        rest = 0.7f;
        job.Distance(player.transform.position, out spot);
        player.gathering.ShowWrench(true);
        player.animator.CrossFade(Clip, 0.15f, 0, 0);
        player.animator.speed = Speed;
    }

    public override void Exit()
    {
        player.animator.speed = 1;
        base.Exit();
        player.gathering.ShowWrench(false);
    }

    public override void Update()
    {
        base.Update();
        player.Face(spot);
        if ((Object)job == null || player.IsMoving()) { stateMachine.ChangeState(player.idleState); return; }
        if (!job.Broken)
        {
            rest -= Time.deltaTime;
            if (rest <= 0) stateMachine.ChangeState(player.idleState);
            return;
        }
        AnimatorStateInfo info = player.animator.IsInTransition(0) ? player.animator.GetNextAnimatorStateInfo(0) : player.animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(Clip)) return;
        float now = info.normalizedTime;
        foreach (float h in Hits)
        {
            float at = h + Mathf.Floor(now - h); // bu anın en son geçilen tekrarı
            if (at < 0 || at <= before || at > now) continue;
            job.Turn();
            PlayerGathering.Effect(player.gathering.Plan.dust, new Vector3(spot.x, player.transform.position.y + 0.35f, spot.z), 0.18f);
            if (!job.Broken) PlayerGathering.Effect(player.gathering.Plan.dust, job.Heart + Vector3.up * 0.5f, 0.7f);
            break;
        }
        before = now;
    }
}
