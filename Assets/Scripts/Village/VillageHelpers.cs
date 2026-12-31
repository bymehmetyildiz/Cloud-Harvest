using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Köy yeterince mutlu olunca ilan panosundan tutulan işçiler. Her biri bir köylünün isteğini kendisi toplayıp götürür,
/// her istek için ücret alır. Köy mutsuzken ya da ücret ödenemezse çalışmaz. Ayarlar Assets/Resources/NeedBook içindedir.
/// </summary>
public class VillageHelpers : MonoBehaviour
{
    public class Hand
    {
        public NeedBook.Helper plan;
        /// <summary>Asıl işi; öteki istekler asks içinde bununla birlikte durur.</summary>
        public VillageNeeds.State need;
        public readonly List<VillageNeeds.State> asks = new List<VillageNeeds.State>();
        public bool hired, fresh, unpaid;
        public Villager villager;
        public Func<Vector3, bool> reach;
    }

    const float BoardRange = 1.7f;
    /// <summary>Pazara kadar uzayan yollar için arama sınırı.</summary>
    const int FarWalk = 60000;

    public static VillageHelpers Instance { get; private set; }

    /// <summary>Mutluluk bir kez yeterince yükseldi; pano artık açık.</summary>
    public bool Hiring { get; private set; }
    public readonly List<Hand> hands = new List<Hand>();
    public int Hired => hands.FindAll(h => h.hired).Count;
    public Transform Board { get; private set; }
    public bool PanelOpen => panel != null && panel.Open;

    VillageNeeds needs;
    VillageJobs jobs;
    PlayerGathering player;
    OfferPanel panel;
    QuestUI mark;
    NeedBook book;

    public static VillageHelpers Create(VillageNeeds needs, VillageJobs jobs, PlayerGathering player, GatherSettings look)
    {
        NeedBook book = needs.Book;
        if (book.helpers == null || book.helpers.Length == 0) return null;
        var h = needs.gameObject.AddComponent<VillageHelpers>();
        h.needs = needs;
        h.jobs = jobs;
        h.player = player;
        h.book = book;
        foreach (NeedBook.Helper p in book.helpers)
        {
            VillageNeeds.State s = needs.states.Find(x => x.need.id == p.need);
            if (s == null && !p.trains) continue;
            var hand = new Hand { plan = p, need = s };
            if (s != null) hand.asks.Add(s);
            foreach (string id in p.also) if (needs.states.Find(x => x.need.id == id) is VillageNeeds.State more) hand.asks.Add(more);
            h.hands.Add(hand);
        }
        GameObject board = GameObject.Find("/Notice_Board");
        if (!board && book.board) board = Instantiate(book.board, book.boardAt, Quaternion.Euler(0, book.boardYaw, 0));
        h.Board = board ? board.transform : null;
        h.mark = QuestUI.Create(player.UI, look, "", () => { });
        h.mark.name = "Board Mark";
        h.panel = new OfferPanel(player.UI.transform, look, "İlan panosu", h.hands.ConvertAll(x => new OfferPanel.Offer
        {
            title = x.plan.title,
            icon = x.plan.trains ? jobs.Book.wrenchIcon : book.IconOf(x.need.need.asks[0].item),
            now = () => h.Look(x),
            hire = () => h.Hire(x),
        }), 960);
        Instance = h;
        return h;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static TradeSystem Trade => TradeSystem.Instance;

    // ---- Kayıt ----

    public void Store(SaveData.NeedPart d)
    {
        d.hiring = Hiring;
        d.cares = Cares;
        d.keeperSeen = keeperSeen;
        d.hands.Clear();
        foreach (Hand h in hands) if (h.hired) d.hands.Add(h.plan.need);
        d.logs = Pile ? Pile.Count : 0;
        d.felling = felling;
    }

    public void Restore(SaveData.NeedPart d)
    {
        Hiring = d.hiring;
        Cares = d.cares;
        keeperSeen = d.keeperSeen;
        felling = d.felling;
        // Eskiden fırına odun taşıyan işçi artık mobilyacıya çalışıyor
        foreach (Hand h in hands) if (d.hands.Contains(h.plan.need) || h.plan.need == "lumber" && d.hands.Contains("bread")) Begin(h, false);
        if (Pile) Pile.Set(d.logs);
    }

    // ---- Pano ----

    /// <summary>Bu işçinin yardım edeceği köylü geldi ve işine başladı mı?</summary>
    bool Wanted(Hand h) => h.plan.trains ? VillageJobs.Has(JobBook.Gift.Wrench) && Cares >= h.plan.after : h.asks.Exists(s => needs.Ready(s, VillageNeeds.Folk(s.need.villager)));

    /// <summary>İşçi gelmeden önce onarılması gereken yapı sağlam mı?</summary>
    bool Settled => string.IsNullOrEmpty(book.hireAfter) || TradeSystem.Fixed(book.hireAfter);

    public bool CanHire(Hand h) => Hiring && !VillageNeeds.Low && !h.hired && Wanted(h) && Trade.Coins >= h.plan.cost;

    (string, string, bool, bool) Look(Hand h)
    {
        if (h.hired) return (VillageNeeds.Low ? "Köy mutsuz, işçi çalışmıyor" : h.unpaid ? "Ücretini bekliyor: " + h.plan.wage + " altın" : h.plan.duty + ", iş başı " + h.plan.wage + " altın", "Çalışıyor", false, true);
        if (!Hiring) return (Settled ? h.plan.duty : book.hireWait, Settled ? "Mutluluk " + book.hireMood : "Henüz değil", false, false);
        if (!Wanted(h)) return (h.plan.notYet, "Henüz değil", false, false);
        return (h.plan.duty + ", iş başı " + h.plan.wage + " altın", VillageNeeds.Low ? "Köy mutsuz" : h.plan.cost + " altın", CanHire(h), false);
    }

    public void Hire(Hand h)
    {
        if (!CanHire(h)) return;
        Trade.Pay(h.plan.cost);
        Begin(h, true);
        Trade.UI.Toast(h.plan.title + " işe başladı!");
    }

    void Begin(Hand h, bool fresh)
    {
        if (h.hired) return;
        h.hired = true;
        h.fresh = fresh;
        if (h.plan.cuts && book.pile && !Pile)
        {
            Pile = Instantiate(book.pile, book.pileAt, Quaternion.Euler(0, book.pileYaw, 0));
            Pile.name = book.pile.name;
            Physics.SyncTransforms();
        }
        if (h.plan.trains) gameObject.AddComponent<TrainKeeper>().Begin(h, fresh ? Board : null);
        else StartCoroutine(Serve(h));
    }

    // ---- Tren bakım ustası ----

    /// <summary>Oyuncunun kendi yaptığı tren bakımları.</summary>
    public int Cares { get; private set; }
    bool keeperSeen, keeperTold;
    float tellAt;

    public void Cared() => Cares++;

    /// <summary>Usta iş arıyor ama oyuncu panoya henüz bakmadı.</summary>
    bool KeeperCalls => Hiring && !keeperSeen && hands.Exists(h => h.plan.trains && !h.hired && Wanted(h));

    void ShowBoard()
    {
        if (KeeperCalls) keeperSeen = true;
        panel.Show();
    }

    // ---- Odun yığını ----

    public Woodpile Pile { get; private set; }
    bool felling; // yerdeki odunlar bitti, ağaçlara geçildi

    /// <summary>Mobilyacı günlük işinde yığından bir odun harcar.</summary>
    public void Burn() { if (Pile && Pile.Count > book.spare) Pile.Take(1); }

    /// <summary>Hasadı köylüsüne götürecek, çalışan bir işçi var mı?</summary>
    public bool Delivers(CollectibleType type) => !VillageNeeds.Low && hands.Exists(h => h.hired && !h.unpaid && Array.IndexOf(h.plan.gets, type) >= 0);

    /// <summary>Bir işçi bu malı şu an taşıyor mu?</summary>
    public bool Carrying(CollectibleType type) => hands.Exists(h => h.villager && h.villager.Carried && h.villager.Carried.type == type);

    /// <summary>Yığından ele sığan kadar odun.</summary>
    CarryItem Logs()
    {
        Vector3 from = Pile.Top;
        GatherSettings.Rule rule = player.settings.For(CollectibleType.Wood);
        CarryItem big = rule.item, small = Array.Find(rule.variants, v => v.item && v.item.units == 1)?.item;
        bool one = small && Pile.Count < big.units;
        Pile.Take(one ? 1 : big.units);
        return Instantiate(one ? small : big, from, Quaternion.identity);
    }

    /// <summary>Oyuncu panonun yanındaysa ilanları açan iş; yığının yanındaysa odun alma.</summary>
    public void Find(Vector3 from, Action<float, float, Vector3, Sprite, Action> offer)
    {
        if (Pile && Pile.Count > 0)
        {
            Vector3 rim = Pile.GetComponent<Collider>().bounds.ClosestPoint(new Vector3(from.x, Pile.transform.position.y, from.z));
            offer(Flat(rim, from), 1.2f, Pile.transform.position + Vector3.up * 2f, player.settings.liftIcon, () => player.Lift(Logs()));
        }
        if (Board && needs.Started && !PanelOpen) offer(Flat(Board.position, from), BoardRange, Board.position + Vector3.up * 1.5f, Trade.Plan.coin, ShowBoard);
    }

    void Update()
    {
        if (!Hiring && needs.Started && needs.Mood >= book.hireMood && Settled)
        {
            Hiring = true;
            Trade.UI.Toast(book.hireText);
        }
        if (!Board) return;
        if (!KeeperCalls || keeperTold) tellAt = Time.time + 5; // önceki bildirim okunsun
        else if (Time.time > tellAt) { keeperTold = true; Trade.UI.Toast(book.keeperText); }
        bool call = (Hiring && Hired == 0 || KeeperCalls) && !PanelOpen && !jobs.Talking && Flat(Board.position, player.transform.position) > BoardRange;
        mark.Mark(call ? "!" : null, Board.position + Vector3.up * 2.1f);
        panel.Tick(Board.position);
    }

    // ---- İşler ----

    public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>Bu isteği bir işçi üstlendi mi? Üstlendiyse oyuncu çağrılmaz.</summary>
    public bool Covers(VillageNeeds.State s) => !VillageNeeds.Low && hands.Exists(h => h.hired && h.asks.Contains(s) && Knows(h, s) && !h.unpaid);

    static bool Knows(Hand h, VillageNeeds.State s) => Array.IndexOf(h.plan.gets, s.Ask.item) >= 0;

    IEnumerator Serve(Hand h)
    {
        while (!h.asks.Exists(s => VillageNeeds.Folk(s.need.villager))) yield return null;
        WalkPaths.Nearest(h.plan.rest, 3, out Vector3 rest);
        h.reach = WalkPaths.Reach(rest, h.plan.cuts ? 34 : 24);
        Vector3 start = rest;
        // Yeni tutulan işçi panonun önünden yola çıkar
        if (h.fresh && Board) WalkPaths.Nearest(Board.position + Board.forward * 1.2f + Board.right * 1.1f, 2, out start);
        Villager v = h.villager = Trade.Arrive(h.plan.villager, start);
        v.reach = FarWalk;
        yield return new WaitForSeconds(2);
        float sulk = 0;
        while (true)
        {
            // Bekleyenlerden önce süresi en az kalan
            VillageNeeds.State ask = null;
            foreach (VillageNeeds.State s in h.asks)
                if (s.open && Knows(h, s) && VillageNeeds.Folk(s.need.villager) && (ask == null || s.left < ask.left)) ask = s;
            h.unpaid = ask != null && Trade.Coins < h.plan.wage;
            bool idle = VillageNeeds.Low || h.unpaid;
            if (!idle && ask != null)
            {
                Villager boss = VillageNeeds.Folk(ask.need.villager);
                if (h.plan.cuts) yield return Pile && Pile.Count > 0 ? Unstack(v) : Gather(h);
                else yield return Fetch(h, ask.Ask.item, boss.transform.position);
                if (v.Carried) { yield return Bring(h, ask, boss); continue; }
            }
            else if (!idle && h.plan.cuts && Pile && Pile.Room > 0)
            {
                yield return Gather(h);
                if (v.Carried) { yield return Stack(v); continue; }
            }
            if (!idle && h.plan.garden)
            {
                GardenBed dry = needs.beds.Find(b => b.Now == GardenBed.Stage.Thirsty);
                if (dry)
                {
                    yield return Fetch(h, CollectibleType.Water, dry.Plot.center);
                    if (v.Carried) { yield return Pour(v, dry, jobs.Book.splash); continue; }
                }
            }
            if (Flat(v.transform.position, rest) > 0.4f) yield return v.Go(rest);
            if (Villager.Player && Flat(Villager.Player.position, v.transform.position) < 5) v.Glance(Villager.Player.position);
            if (idle && Time.time > sulk) { sulk = Time.time + 9; v.Gesture(Villager.Wave); }
            yield return new WaitForSeconds(!idle && (ask != null || h.plan.cuts) ? 1 : 0.05f); // malzeme bulamadıysa (ağaçlar filizleniyorsa) biraz bekler
        }
    }

    /// <summary>İstenen malzemeyi bulup eline alır; bulamazsa eli boş kalır.</summary>
    IEnumerator Fetch(Hand h, CollectibleType type, Vector3 toward)
    {
        Villager v = h.villager;
        CarryItem got = null;
        switch (type)
        {
            case CollectibleType.Water:
                Transform well = jobs.WellNear(toward);
                if (!well || !Beside(well.position, toward, 1.3f, 3, null, out Vector3 at)) break;
                yield return v.Go(at);
                yield return v.Face(well.position);
                yield return Toil(v, 1.4f);
                got = Instantiate(jobs.Book.waterBucket, well.position + Vector3.up * 0.8f, Quaternion.identity);
                PlayerGathering.Effect(jobs.Book.splash, well.position + Vector3.up * 0.9f, 0.3f);
                break;

            case CollectibleType.Seed:
                if (!needs.MillDoor(toward, out Vector3 door, out Vector3 wall)) break;
                yield return v.Go(door);
                yield return v.Face(wall);
                yield return Toil(v, 1.4f);
                got = Instantiate(jobs.Book.seedSack, wall, Quaternion.identity);
                break;

            case CollectibleType.Wheat:
            case CollectibleType.Vegetable:
                CarryItem crate = needs.Lying(type);
                if (!crate)
                {
                    if (type == CollectibleType.Wheat) break; // bahçıvan daha biçmedi
                    GardenBed ripe = needs.greens.Find(b => b.Now == GardenBed.Stage.Ripe);
                    if (!ripe || !Beside(ripe.Plot.center, v.transform.position, 2.4f, 2, null, out Vector3 edge)) break;
                    yield return v.Go(edge);
                    yield return v.Face(ripe.Plot.center);
                    yield return Toil(v, 2);
                    if (ripe.Now == GardenBed.Stage.Ripe) got = needs.Reap(ripe, Vector3.MoveTowards(edge, ripe.Plot.center, 0.6f));
                    break;
                }
                if (!Beside(crate.transform.position, v.transform.position, 0.5f, 1.5f, null, out Vector3 by)) break;
                yield return v.Go(by);
                yield return v.Face(crate.transform.position);
                if (crate && crate.Ready) got = crate; // oyuncu önce davranmadıysa
                break;

            default:
                Collectible source = null;
                Vector3 stand = default;
                foreach (Collectible c in Collectible.Around(type, toward, 24))
                {
                    if (c.renewal == Renewal.OneTime || c == player.Target) continue;
                    Vector3 rim = c.EdgeTowards(toward);
                    if (Beside(new Vector3(rim.x, toward.y, rim.z), toward, 0.45f, 0.8f, h.reach, out stand)) { source = c; break; }
                }
                if (source) yield return Cut(v, source, stand, h.plan.seconds);
                yield break;
        }
        if (!got) yield break;
        v.Lift(got);
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>Kaynağı keser ve çıkan parçayı eline alır; o arada başkası aldıysa eli boş kalır.</summary>
    IEnumerator Cut(Villager v, Collectible source, Vector3 stand, float seconds, bool forGood = false)
    {
        GatherSettings.Rule rule = player.settings.For(source.collectibleType);
        yield return v.Go(stand);
        yield return v.Face(source.Body.center);
        Vector3 from = Vector3.MoveTowards(source.EdgeTowards(stand), source.Body.center, 0.2f);
        from.y = stand.y + 0.2f;
        v.Work(true);
        for (float t = 0, chip = 0.6f; t < seconds && source.CanHarvest; t += Time.deltaTime)
        {
            if (t >= chip) { chip = t + 1.2f; PlayerGathering.Effect(rule.hitEffect, from + Vector3.up * 0.2f, rule.hitEffectScale); }
            yield return null;
        }
        v.Work(false);
        yield return new WaitForSeconds(0.2f);
        CarryItem piece = GatherSettings.Result(rule, source).item;
        if (!source.CanHarvest) yield break;
        if (forGood) source.renewal = Renewal.OneTime;
        source.Harvest(Mathf.Max(1, source.amount));
        PlayerGathering.Effect(rule.breakEffect, from, rule.breakEffectScale);
        v.Lift(Instantiate(piece, from, Quaternion.identity));
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>Oduncu önce yerde yatan odunları toplar, bitince çamları keser. Yerden aldığı geri gelmez, çam kütüğünden filizlenir.</summary>
    IEnumerator Gather(Hand h)
    {
        Villager v = h.villager;
        Vector3 near = v.transform.position;
        Collectible tree = null, log = null;
        Vector3 treeAt = default, logAt = default;
        foreach (Collectible c in Collectible.Around(CollectibleType.Wood, near, 60))
        {
            Vector3 p = c.transform.position;
            if (c.renewal != Renewal.Regrows || c == player.Target || !book.cutArea.Contains(new Vector2(p.x, p.z)) || c.stumpPrefab && tree) continue;
            Vector3 rim = c.EdgeTowards(near);
            if (!Beside(new Vector3(rim.x, near.y, rim.z), near, 0.45f, 0.8f, h.reach, out Vector3 at)) continue;
            if (c.stumpPrefab) { tree = c; treeAt = at; continue; }
            log = c;
            logAt = at;
            break;
        }
        if (log) { yield return Cut(v, log, logAt, h.plan.seconds, true); yield break; }
        if (!tree) yield break;
        if (!felling) { felling = true; if (!string.IsNullOrEmpty(book.treesText)) Trade.UI.Toast(book.treesText); }
        yield return Cut(v, tree, treeAt, book.fellSeconds);
    }

    /// <summary>Yığının yanına gider.</summary>
    IEnumerator ToPile(Villager v)
    {
        if (Beside(Pile.transform.position, v.transform.position, 1.2f, 2, null, out Vector3 at)) yield return v.Go(at);
        yield return v.Face(Pile.transform.position);
    }

    IEnumerator Stack(Villager v)
    {
        yield return ToPile(v);
        CarryItem item = v.Release();
        int units = item.units;
        item.Vanish(Pile.Top + Vector3.up * 0.3f);
        yield return new WaitForSeconds(0.3f);
        Pile.Add(units);
        PlayerGathering.Effect(Trade.Dust, Pile.Top, 0.35f);
        yield return new WaitForSeconds(0.4f);
    }

    IEnumerator Unstack(Villager v)
    {
        yield return ToPile(v);
        if (Pile.Count == 0) yield break; // oyuncu bitirdi
        v.Lift(Logs());
        yield return new WaitForSeconds(0.4f);
    }

    public static IEnumerator Toil(Villager v, float seconds)
    {
        v.Work(true);
        yield return new WaitForSeconds(seconds);
        v.Work(false);
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>at noktasının toward tarafında durulacak yer.</summary>
    public static bool Beside(Vector3 at, Vector3 toward, float away, float range, Func<Vector3, bool> ok, out Vector3 spot)
    {
        Vector3 d = toward - at;
        d.y = 0;
        return WalkPaths.Nearest(at + d.normalized * away, range, out spot, ok);
    }

    /// <summary>Elindekini köylüye götürür; o sırada yer değiştirirse peşinden gider.</summary>
    IEnumerator Bring(Hand h, VillageNeeds.State ask, Villager boss)
    {
        Villager v = h.villager;
        CollectibleType type = v.Carried.type;
        for (int i = 0; i < 6 && Flat(v.transform.position, boss.transform.position) > 1.5f; i++)
        {
            Beside(boss.transform.position, v.transform.position, 0.9f, 2, null, out Vector3 at);
            yield return v.Go(at);
        }
        yield return v.Face(boss.transform.position);
        CarryItem item = v.Release();
        int units = item.units;
        item.Vanish(boss.transform.position + Vector3.up * 0.6f);
        // Oyuncu bu arada karşıladıysa getirdiği kenara konmuş sayılır
        if (ask.open && ask.Ask.item == type) needs.Receive(ask, boss, units, h.plan.wage);
        yield return new WaitForSeconds(0.5f);
    }

    /// <summary>Elindeki kovayı parsele döker.</summary>
    public static IEnumerator Pour(Villager v, GardenBed bed, GameObject splash)
    {
        Beside(bed.Plot.center, v.transform.position, 2.4f, 2, null, out Vector3 at);
        yield return v.Go(at);
        yield return v.Face(bed.Plot.center);
        Vector3 spot = Vector3.MoveTowards(at, bed.Plot.center, 0.9f);
        v.Release().Vanish(spot);
        PlayerGathering.Effect(splash, spot + Vector3.up * 0.15f, 0.5f);
        if (bed.Now == GardenBed.Stage.Thirsty) bed.Water();
        yield return new WaitForSeconds(0.6f);
    }
}
