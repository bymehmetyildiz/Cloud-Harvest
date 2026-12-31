using UnityEngine;

/// <summary>
/// Oyuncunun yanındaki kaynağı / eşyayı seçer, butonu gösterir, eldeki eşyayı taşır.
/// Vurma animasyonları PlayerGatherState'tedir. Player bunu kendisi ekler, sahnede kurulum gerekmez.
/// </summary>
[RequireComponent(typeof(Player))]
public class PlayerGathering : MonoBehaviour
{
    public GatherSettings settings;

    public Collectible Target { get; private set; }
    public CarryItem TargetItem { get; private set; }
    /// <summary>Eğilmiş, hedefindekini alıyor mu?</summary>
    public bool Reaching => player.stateMachine.currentState == player.interactState;
    public CarryItem Carried { get; private set; }
    /// <summary>Yakındaki yıkık yapı.</summary>
    public RepairSite Site { get; private set; }
    public RepairPlan Plan { get; private set; }
    /// <summary>Konuşulabilecek kadar yakındaki köyün yaşlısı.</summary>
    public VillageElder Elder { get; private set; }
    public GatherUI UI { get; private set; }

    /// <summary>Tüccar ve trenle ilgili, şu an yapılabilecek iş.</summary>
    TradeSystem.Deal deal;
    bool dealing;

    const float LiftTime = 0.25f;

    Player player;
    Transform rightHand, leftHand;
    GameObject pickaxe, saw, hammer, wrench;
    int carryLayer;
    float nextSearch, liftAge;
    Vector3 liftFrom;
    Quaternion liftTurn;

    void Awake()
    {
        player = GetComponent<Player>();
        if (!settings) settings = Resources.Load<GatherSettings>("GatherSettings");
        if (!settings) { Debug.LogError("Assets/Resources/GatherSettings bulunamadı; toplama kapalı."); enabled = false; }
    }

    void Start()
    {
        foreach (Transform t in player.animator.GetComponentsInChildren<Transform>())
        {
            if (t.name == "handslot.r") rightHand = t;
            if (t.name == "handslot.l") leftHand = t;
        }
        carryLayer = player.animator.GetLayerIndex("Carry");
        pickaxe = MakeTool(settings.pickaxe, Vector3.zero);
        saw = MakeTool(settings.saw, settings.sawRotation);
        Plan = Resources.Load<RepairPlan>("RepairPlan");
        if (Plan) { hammer = MakeTool(Plan.hammer, Plan.hammerRotation); Plan.Apply(); }
        SaveGame save = SaveGame.Begin(this);
        UI = GatherUI.Create(settings);
        UI.Clicked += OnClick;
        UI.DropClicked += Drop;
        VillageElder.Begin(this, settings);
        TradeSystem.Begin(this, settings);
        if (TradeSystem.Instance) VillageJobs.Begin(this, settings);
        WorldEdge.Open();
        if (!SaveGame.Resumed) Camp.SendToStart(player);
        FallGuard guard = FallGuard.Begin(this);
        Camp.Begin(this, guard);
        PlayerCombat.Begin(this, guard);
        Mines.Begin(this, guard);
        Raids.Begin(this, guard);
        save.Restore(guard);
    }

    void OnDestroy() { if (UI) Destroy(UI.gameObject); }

    GameObject MakeTool(GameObject prefab, Vector3 turn)
    {
        GameObject tool = Instantiate(prefab, rightHand);
        tool.transform.localPosition = Vector3.zero;
        tool.transform.localRotation = Quaternion.Euler(turn);
        tool.SetActive(false);
        return tool;
    }

    public void ShowTool(GatherAction action, bool on) => (action == GatherAction.Saw ? saw : pickaxe).SetActive(on);

    public void ShowHammer(bool on) => hammer.SetActive(on);

    public void ShowWrench(bool on)
    {
        JobBook book = VillageJobs.Instance ? VillageJobs.Instance.Book : null;
        if (!wrench && book && book.wrench) wrench = MakeTool(book.wrench, book.wrenchTurn);
        if (wrench) wrench.SetActive(on);
    }

    /// <summary>Kazmanın ucu / testerenin kestiği yer.</summary>
    public Vector3 HitPoint(GatherAction action) => action == GatherAction.Saw
        ? transform.position + transform.forward * 0.5f + Vector3.up * 0.35f
        : transform.position + transform.forward * 0.8f + Vector3.up * 0.32f;

    void Update()
    {
        bool free = player.stateMachine.currentState == player.idleState || player.stateMachine.currentState == player.moveState;
        Elder = null;
        dealing = false;
        // Tüccarın listesi açıkken butonlar üstüne binmesin
        if (TradeSystem.Instance && TradeSystem.Instance.UI.Open) free = false;
        if (VillageJobs.Instance && VillageJobs.Instance.Talking) free = false;
        if (PlayerCombat.Instance && PlayerCombat.Instance.Threat && !Carried) free = false; // kovalanırken toplama yok
        if (!free) { UI.HidePrompt(); UI.ShowDrop(false); UI.ShowRepair(null, default, settings, Plan); return; }

        UI.ShowDrop(Carried && liftAge >= 0.6f); // eline yerleşip belirmesi bitsin
        Site = Plan ? RepairSite.Nearest(transform.position, Plan.range) : null;
        Vector3 siteAt = Site ? Site.Anchor(transform.position) : default;
        UI.ShowRepair(Site, siteAt, settings, Plan);
        VillageElder elder = VillageElder.Instance;
        if (elder && !elder.Talking && elder.InReach(transform.position)) Elder = elder;
        if (Carried)
        {
            Target = null;
            TargetItem = null;
            if (CanRepair) UI.ShowPrompt(siteAt, Plan.repairIcon);
            else if (liftAge >= 0.6f && FindDeal()) UI.ShowPrompt(deal.at, deal.icon);
            else if (Elder) UI.ShowPrompt(Elder.Head, CanGive ? settings.dropIcon : elder.TalkIcon);
            else UI.HidePrompt();
            return;
        }

        if (Time.time >= nextSearch || (Target && !Target.CanHarvest))
        {
            nextSearch = Time.time + 0.1f;
            TargetItem = CarryItem.Nearest(transform.position, settings.range + 0.5f);
            Target = TargetItem ? null : Collectible.FindInReach(transform.position, transform.forward, settings.range);
            if (Target && settings.For(Target.collectibleType) == null) Target = null;
        }
        // Yaşlının dibindeki eşya ondan yakınsa önce eşya
        if (Elder && TargetItem && Vector3.Distance(TargetItem.transform.position, transform.position) < Elder.Distance(transform.position)) Elder = null;
        // Vagondaki ya da yığındaki mal daha yakınsa önce o
        if (FindDeal() && TargetItem && Vector3.Distance(TargetItem.transform.position, transform.position) < deal.distance + 0.5f) dealing = false;
        if (dealing) UI.ShowPrompt(deal.at, deal.icon);
        else if (Elder) UI.ShowPrompt(Elder.Head, elder.TalkIcon);
        else if (TargetItem) UI.ShowPrompt(TargetItem.transform.position + Vector3.up * (TargetItem.height + 0.6f), settings.liftIcon);
        else if (Target) UI.ShowPrompt(PromptPoint(Target), settings.tapIcon);
        else UI.HidePrompt();
    }

    /// <summary>Kaynağın tepesi; ağaçlarda gövde hizası (tepe ekran dışında kalıyor).</summary>
    public static Vector3 PromptPoint(Collectible c)
    {
        Bounds b = c.Body;
        return new Vector3(b.center.x, Mathf.Min(b.max.y, c.transform.position.y + 1.3f) + 0.65f, b.center.z);
    }

    bool FindDeal()
    {
        dealing = TradeSystem.Instance && TradeSystem.Instance.Find(transform.position, Carried, out deal);
        if (Camp.Instance && Camp.Instance.Find(transform.position, Carried, out TradeSystem.Deal near) && (!dealing || near.distance < deal.distance))
        {
            deal = near;
            dealing = true;
        }
        if (VillageJobs.Instance && VillageJobs.Instance.Find(transform.position, Carried, out TradeSystem.Deal job) && (!dealing || job.distance < deal.distance))
        {
            deal = job;
            dealing = true;
        }
        if (Mines.Instance && Mines.Instance.Find(transform.position, Carried, out TradeSystem.Deal mine) && (!dealing || mine.distance < deal.distance))
        {
            deal = mine;
            dealing = true;
        }
        return dealing;
    }

    bool CanRepair => Site && Carried && liftAge >= 0.6f && Site.Needs(Carried.type);

    bool CanGive => Elder && Carried && liftAge >= 0.6f && Elder.Wants(Carried.type);

    void OnClick()
    {
        if (CanRepair) { if (Camp.CanHammer()) player.stateMachine.ChangeState(player.hammeringState); return; }
        if (dealing) { dealing = false; deal.act(); return; }
        if (CanGive) { Elder.Receive(TakeCarried()); return; }
        if (Elder) { Elder.Speak(); return; }
        if (Carried) return;
        if (TargetItem) { player.stateMachine.ChangeState(player.interactState); return; }
        if (!Target || !Target.CanHarvest) return;
        if (!Camp.Has(settings.For(Target.collectibleType).action)) return;
        switch (settings.For(Target.collectibleType).action)
        {
            case GatherAction.Pickaxe: player.stateMachine.ChangeState(player.pixaxeState); break;
            case GatherAction.Saw: player.stateMachine.ChangeState(player.sawState); break;
            default: player.stateMachine.ChangeState(player.interactState); break;
        }
    }

    // ---- Kaynağın eşyaya dönüşmesi ----

    public CarryItem Break(Collectible source)
    {
        GatherSettings.Rule rule = settings.For(source.collectibleType);
        CarryItem prefab = GatherSettings.Result(rule, source).item;
        Bounds body = source.Body;
        int taken = source.Harvest(Mathf.Max(1, source.amount));
        if (taken == 0) return null;

        // Kaynak yok olduysa tam yerine, kütük ya da bitmeyen kaya duruyorsa yanına
        bool gone = !source.stumpPrefab && source.renewal != Renewal.Endless;
        Vector3 center = new Vector3(body.center.x, transform.position.y, body.center.z);
        if (gone) // büyük kayanın ortası uzak kalmasın
            center = transform.position + Vector3.ClampMagnitude(center - transform.position, 1f);
        Vector3 spot = gone ? OnGround(center, out Vector3 g) ? g : transform.position
                            : FreeSpot(center, body);
        Effect(rule.breakEffect, spot + Vector3.up * 0.25f, rule.breakEffectScale);
        if (!gone) Effect(rule.breakEffect, new Vector3(body.center.x, spot.y + 0.6f, body.center.z), rule.breakEffectScale);

        CarryItem item = Instantiate(prefab, spot, Quaternion.LookRotation(Flat(transform.position - spot, transform.forward)));
        item.amount = taken;
        item.Appear();
        return item;
    }

    public static void Effect(GameObject prefab, Vector3 at, float scale, Quaternion? turn = null)
    {
        if (!prefab) return;
        GameObject fx = Instantiate(prefab, at, turn ?? prefab.transform.rotation);
        fx.transform.localScale = Vector3.one * scale;
        foreach (ParticleSystem p in fx.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = p.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }
        // Efektin ışığı küçülmüyor, bütün zemini boyuyor
        foreach (Light l in fx.GetComponentsInChildren<Light>()) l.enabled = false;
        Destroy(fx, 3f);
    }

    /// <summary>Kaynağın çevresinde, oyuncunun olduğu taraftan başlayarak boş ve yürünebilir bir nokta.</summary>
    Vector3 FreeSpot(Vector3 center, Bounds body)
    {
        Vector3 toPlayer = Flat(transform.position - center, -transform.forward);
        foreach (float turn in new[] { 50f, -50f, 80f, -80f, 110f, -110f, 0f })
        {
            Vector3 dir = Quaternion.Euler(0, turn, 0) * toPlayer;
            // Kutunun bu yöndeki kenarı + eşya payı
            float edge = Mathf.Min(body.extents.x / Mathf.Max(0.01f, Mathf.Abs(dir.x)), body.extents.z / Mathf.Max(0.01f, Mathf.Abs(dir.z)));
            if (IsFree(center + dir * (edge + 0.4f), out Vector3 spot)) return spot;
        }
        return transform.position;
    }

    bool IsFree(Vector3 at, out Vector3 spot)
    {
        if (!OnGround(at, out spot)) return false;
        foreach (Collider c in Physics.OverlapSphere(spot + Vector3.up * 0.45f, 0.25f, ~0, QueryTriggerInteraction.Ignore))
            if (c != player.controller) return false;
        return true;
    }

    bool OnGround(Vector3 at, out Vector3 ground)
    {
        ground = at;
        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, transform.position.y + 0.5f, at.z), Vector3.down, 0.9f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider != player.controller && hit.normal.y > 0.7f) { ground = hit.point; return true; }
        return false;
    }

    static Vector3 Flat(Vector3 v, Vector3 fallback)
    {
        v.y = 0;
        return v.sqrMagnitude > 0.0001f ? v.normalized : fallback;
    }

    // ---- Taşıma ----

    public void Lift(CarryItem item)
    {
        if (!item || Carried) return;
        item.Lift();
        Carried = item;
        liftAge = 0;
        liftFrom = item.transform.position;
        liftTurn = item.transform.rotation;
    }

    /// <summary>Eldeki eşyayı tamir için verir.</summary>
    public CarryItem TakeCarried()
    {
        CarryItem item = Carried;
        Carried = null;
        return item;
    }

    public void Drop()
    {
        if (!Carried) return;
        CarryItem item = Carried;
        Carried = null;
        Vector3 spot = transform.position;
        foreach (float turn in new[] { 0f, 45f, -45f, 90f, -90f, 180f })
            if (IsFree(transform.position + Quaternion.Euler(0, turn, 0) * transform.forward * 0.65f, out Vector3 s)) { spot = s; break; }
        item.PutDown(spot);
    }

    void LateUpdate()
    {
        float weight = player.animator.GetLayerWeight(carryLayer);
        player.animator.SetLayerWeight(carryLayer, Mathf.MoveTowards(weight, Carried ? 1 : 0, Time.deltaTime * 6));
        if (!Carried) return;

        liftAge += Time.deltaTime;
        Vector3 hold = (rightHand.position + leftHand.position) / 2 + transform.forward * (Carried.depth / 2 - 0.1f) - Vector3.up * 0.04f;
        float k = Mathf.SmoothStep(0, 1, liftAge / LiftTime);
        Carried.transform.SetPositionAndRotation(
            Vector3.Lerp(liftFrom, hold, k) + Vector3.up * 0.2f * Mathf.Sin(k * Mathf.PI),
            Quaternion.Slerp(liftTurn, transform.rotation, k));
    }
}
