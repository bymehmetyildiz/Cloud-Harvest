using UnityEngine;

/// <summary>Kaynağa yanaşır, döner, animasyondaki her vuruşta canını azaltır. Hareket tuşu işi bırakır; kalan can saklanır.</summary>
public abstract class PlayerGatherState : PlayerState
{
    readonly GatherAction action;
    readonly string clipState;      // Animator'daki durum adı
    readonly float[] hitTimes;      // vuruş anları (animasyonun 0-1 arası)
    readonly float standDistance;   // kaynağın kenarına uzaklık

    /// <summary>İlk vuruştan önceki gerilme: animasyonda başladığı ve bittiği an (0-1), kaç saniye süreceği. Süre 0 ise yok.</summary>
    protected float windFrom, windTo, windTime;

    Collectible target;
    bool working, broken, winding;
    float lastTime;

    protected PlayerGatherState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player,
        GatherAction action, string clipState, float[] hitTimes, float standDistance) : base(stateMachine, animBoolName, controller, player)
    {
        this.action = action;
        this.clipState = clipState;
        this.hitTimes = hitTimes;
        this.standDistance = standDistance;
    }

    public override void Enter()
    {
        target = player.gathering.Target;
        working = broken = winding = false;
        lastTime = 0;
        stateTimer = 0.6f; // yanaşma için en uzun süre
        player.animator.SetBool("Move", true);
    }

    public override void Exit()
    {
        player.animator.speed = 1;
        player.animator.SetBool("Move", false);
        base.Exit();
        player.gathering.ShowTool(action, false);
    }

    public override void Update()
    {
        base.Update();
        if (player.IsMoving()) { stateMachine.ChangeState(player.moveState); return; }
        if (broken) { if (stateTimer <= 0) stateMachine.ChangeState(player.idleState); return; }
        if (!target || !target.CanHarvest) { stateMachine.ChangeState(player.idleState); return; }

        Vector3 edge = target.EdgeTowards(player.transform.position);
        player.Face(Vector3.Lerp(edge, target.Body.center, 0.5f));
        if (!working) { Approach(edge); return; }

        AnimatorStateInfo info = player.animator.IsInTransition(0) ? player.animator.GetNextAnimatorStateInfo(0) : player.animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(clipState)) return;
        if (winding)
        {
            // Aleti yavaşça kaldırır, tepeye varınca normal hızla indirir
            winding = info.normalizedTime < windTo;
            player.animator.speed = winding ? (windTo - windFrom) * info.length * player.animator.speed / windTime : 1;
        }
        foreach (float hit in hitTimes)
            if (Mathf.Floor(info.normalizedTime - hit) > Mathf.Floor(lastTime - hit)) { Hit(); if (broken) break; }
        lastTime = info.normalizedTime;
    }

    void Approach(Vector3 edge)
    {
        Vector3 gap = edge - player.transform.position;
        gap.y = 0;
        float left = gap.magnitude - standDistance;
        if (left > 0.03f && stateTimer > 0)
        {
            controller.Move(gap.normalized * Mathf.Min(left, 3f * Time.deltaTime));
            return;
        }
        working = true;
        player.animator.SetBool("Move", false);
        player.animator.SetBool(animBoolName, true);
        player.gathering.ShowTool(action, true);
        if (windTime <= 0) return;
        winding = true;
        lastTime = windFrom;
        player.animator.CrossFade(clipState, 0.15f, 0, windFrom);
    }

    void Hit()
    {
        PlayerGathering g = player.gathering;
        GatherSettings.Rule rule = g.settings.For(target.collectibleType);
        PlayerGathering.Effect(rule.hitEffect, g.HitPoint(action), rule.hitEffectScale);

        target.Health -= 1f / GatherSettings.Result(rule, target).hits;
        broken = target.Health < 0.001f;
        g.UI.ShowHealth(PlayerGathering.PromptPoint(target), Mathf.Max(0, target.Health), true);
        if (!broken) return;
        target.Health = 1;
        g.Break(target);
        g.UI.HideHealth();
        stateTimer = 0.25f;
    }
}
