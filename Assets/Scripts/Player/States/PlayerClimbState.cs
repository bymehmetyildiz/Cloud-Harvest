using UnityEngine;

/// <summary>Merdivende tırmanış ya da iniş. Emekleme animasyonu, gövde merdivene yapışacak şekilde dik çevrilir.</summary>
public class PlayerClimbState : PlayerState
{
    const float Speed = 1.7f, StepTime = 0.3f, BodyGap = 0.16f;

    CampLadder ladder;
    bool up;
    float height, blend;
    int phase; // 0 merdivene geç, 1 tırman, 2 merdivenden ayrıl
    Vector3 from;
    Quaternion turn;

    public PlayerClimbState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public void Use(CampLadder l, bool goUp)
    {
        ladder = l;
        up = goUp;
        stateMachine.ChangeState(this);
    }

    Vector3 On(float y) => new Vector3(ladder.Foot.x, y, ladder.Foot.z) + ladder.Out * BodyGap;
    float Bottom => ladder.Foot.y + 0.15f;
    float High => ladder.Top.y - 0.75f; // gövde dikken başı kenarı aşar

    public override void Enter()
    {
        base.Enter();
        controller.enabled = false;
        phase = 0;
        height = up ? Bottom : High;
        Begin();
    }

    public override void Exit()
    {
        base.Exit();
        player.animator.speed = 1;
        player.StopFalling();
        controller.enabled = true;
    }

    void Begin()
    {
        blend = 0;
        from = player.transform.position;
        turn = player.transform.rotation;
    }

    public override void Update()
    {
        base.Update();
        Quaternion flat = Quaternion.LookRotation(Vector3.up, ladder.Out);
        Transform t = player.transform;
        if (phase == 1)
        {
            height = Mathf.MoveTowards(height, up ? High : Bottom, Speed * Time.deltaTime);
            t.SetPositionAndRotation(On(height), flat);
            if (height == (up ? High : Bottom)) { phase = 2; Begin(); }
            return;
        }
        blend += Time.deltaTime / StepTime;
        float k = Mathf.SmoothStep(0, 1, blend);
        Vector3 to = phase == 0 ? On(height) : (up ? ladder.Top : ladder.Stand) + Vector3.up * 0.03f;
        Quaternion want = phase == 0 ? flat : Quaternion.LookRotation(up ? -ladder.Out : ladder.Out);
        t.SetPositionAndRotation(Vector3.Lerp(from, to, k) + Vector3.up * (phase == 2 && up ? 0.25f * Mathf.Sin(k * Mathf.PI) : 0), Quaternion.Slerp(turn, want, k));
        if (blend < 1) return;
        if (phase == 2) { Physics.SyncTransforms(); stateMachine.ChangeState(player.idleState); }
        else phase = 1;
    }
}
