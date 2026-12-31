using UnityEngine;

/// <summary>Tamir: eldeki malzemeyi yapıya koyar ve çekiçler. Yarıda bırakılsa da malzeme sayılır.</summary>
public class PlayerHammeringState : PlayerState
{
    const string Clip = "Hammering";
    const float FlyTime = 0.3f;
    const int Hits = 3;
    // Animasyonun 0-1 arası anları: çekiç kalkmaya başlar, tepeye varır, vurur (1'den sonrası bir sonraki tur)
    const float WindFrom = 0.5f, WindTo = 1.1f, HitAt = 1.3f;
    const float WindTime = 0.65f, StrikeSpeed = 1.2f, RestTime = 0.12f; // kaldırma süresi, inme hızı, vuruştan sonra bekleme

    RepairSite site;
    CarryItem item;
    CollectibleType type;
    int units;
    Vector3 from, spot;
    float age, rest;
    int hits;

    /// <summary>Şu an verilen malzeme ve yapı; oyun tam bu sırada kaydedilirse sayılsın.</summary>
    public RepairSite Site => site;
    public CollectibleType Type => type;
    public int Units => units;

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
        age = rest = 0;
        hits = 0;
        g.ShowHammer(true);
        player.animator.CrossFade(Clip, 0.15f, 0, WindFrom);
    }

    public override void Exit()
    {
        player.animator.speed = 1;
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
        Swing();
        if ((hits == Hits && rest <= 0) || (player.IsMoving() && age > FlyTime)) stateMachine.ChangeState(player.idleState);
    }

    /// <summary>Çekici yavaşça kaldırır, hızla indirir, vurduğu yerde kısa bir an tutar.</summary>
    void Swing()
    {
        Animator animator = player.animator;
        if (rest > 0)
        {
            rest -= Time.deltaTime;
            if (rest <= 0 && hits < Hits) animator.CrossFade(Clip, 0.1f, 0, WindFrom);
            return;
        }
        if (hits == Hits) return;
        AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (!info.IsName(Clip) || info.normalizedTime < WindFrom) return;
        if (info.normalizedTime < HitAt)
        {
            // info.length o anki hıza göre verilir; hızla çarpınca animasyonun gerçek süresi çıkar
            animator.speed = info.normalizedTime < WindTo ? (WindTo - WindFrom) * info.length * animator.speed / WindTime : StrikeSpeed;
            return;
        }
        hits++;
        rest = hits < Hits ? RestTime : RestTime * 2;
        animator.speed = 0.05f;
        PlayerGathering.Effect(player.gathering.Plan.dust, player.transform.position + player.transform.forward * 0.55f + Vector3.up * 0.2f, 0.2f);
    }
}
