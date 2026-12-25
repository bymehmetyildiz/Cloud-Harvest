using UnityEngine;

/// <summary>Tamir: eldeki malzemeyi yapıya koyar ve çekiçler. Yarıda bırakılsa da malzeme sayılır.</summary>
public class PlayerHammeringState : PlayerState
{
    const float Duration = 1.4f, FlyTime = 0.3f;

    RepairSite site;
    CarryItem item;
    CollectibleType type;
    int units;
    Vector3 from, spot;
    float age, nextDust;

    public PlayerHammeringState(StateMachine stateMachine, string animBoolName, CharacterController controller, Player player) : base(stateMachine, animBoolName, controller, player)
    {
    }

    public override void Enter()
    {
        base.Enter();
        PlayerGathering g = player.gathering;
        site = g.Site;
        item = g.TakeCarried();
        type = item.type;
        units = item.units;
        from = item.transform.position;
        spot = site.Edge(player.transform.position);
        spot.y = player.transform.position.y + 0.15f;
        age = 0;
        nextDust = 0.45f;
        g.ShowHammer(true);
    }

    public override void Exit()
    {
        base.Exit();
        player.gathering.ShowHammer(false);
        if (item) Object.Destroy(item.gameObject);
        site.Deliver(type, units);
    }

    public override void Update()
    {
        base.Update();
        age += Time.deltaTime;
        player.Face(spot);
        if (item)
        {
            float k = age / FlyTime;
            item.transform.position = Vector3.Lerp(from, spot, k) + Vector3.up * 0.3f * Mathf.Sin(k * Mathf.PI);
            item.transform.localScale = Vector3.one * Mathf.Lerp(1, 0.4f, k);
            if (k >= 1) Object.Destroy(item.gameObject);
        }
        if (age >= nextDust)
        {
            nextDust += 0.4f;
            PlayerGathering.Effect(player.gathering.Plan.dust, player.transform.position + player.transform.forward * 0.55f + Vector3.up * 0.35f, 0.15f);
        }
        if (age >= Duration || (player.IsMoving() && age > FlyTime)) stateMachine.ChangeState(player.idleState);
    }
}
