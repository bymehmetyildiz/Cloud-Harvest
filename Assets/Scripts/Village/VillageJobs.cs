using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Köylülerle konuşma ve çiftçinin işleri: tarlayı temizle, tohum bul ve ek, sula. İlk tarla büyümeden hasat başlamaz.
/// Sonraki tarlalar köy seviyesi yükseldikçe sırayla istenir. Metinler ve sayılar Assets/Resources/JobBook içindedir.
/// </summary>
public class VillageJobs : MonoBehaviour
{
    enum Step { Clear, Seed, Water, Thanks, Rest }

    const float TalkRange = 1.8f, FieldRange = 1.3f, WellRange = 1.9f;

    public static VillageJobs Instance { get; private set; }

    public JobBook Book { get; private set; }
    /// <summary>Büyümüş tarla sayısı.</summary>
    public int Grown => field + (step == Step.Thanks ? 1 : 0);
    public bool Talking => ui.Open;
    /// <summary>Buğdaydan ekmeğe işi; kapalıysa boştur.</summary>
    public BreadJob Bread => bread;
    /// <summary>Mobilyacının işi; kapalıysa boştur.</summary>
    public CarpenterJob Wood => wood;
    /// <summary>Pazarcının sebze işi; kapalıysa boştur.</summary>
    public MarketJob Market => market;
    /// <summary>Çiftçinin ilk tarlası.</summary>
    public Bounds FirstPlot => fields[0].Plot;
    public Villager TheFarmer => Farmer;
    public bool IsFarmer(Villager v) => v && v == Farmer;
    /// <summary>İlk tarlanın işi bitti: çiftçinin başkasına verecek tohumu var.</summary>
    public bool SeedToSpare => field > 0;
    /// <summary>Çiftçinin anlattığı iş sürüyor mu?</summary>
    public bool FarmerBusy => told && step != Step.Rest;

    PlayerGathering player;
    QuestUI ui;
    FarmField[] fields;
    Transform[] wells;
    readonly List<CarryItem> sacks = new List<CarryItem>();
    readonly Dictionary<Villager, int> chats = new Dictionary<Villager, int>();

    // Çiftçinin sırası
    int field, have, total;
    Step step;
    bool told;

    // Süren konuşma
    Villager with;
    string[] pages;
    int page;
    Action heard;
    WeaponJob weapon;
    BreadJob bread;
    CarpenterJob wood;
    MarketJob market;
    VillageNeeds needs;

    FarmField Field => field < fields.Length ? fields[field] : null;

    Villager Farmer
    {
        get
        {
            TradeLine l = TradeSystem.Instance ? TradeSystem.Instance.lines.Find(x => x.Plan.route == Book.farmRoute) : null;
            return l ? l.Producer : null;
        }
    }

    public static void Begin(PlayerGathering player, GatherSettings look)
    {
        JobBook book = Resources.Load<JobBook>("JobBook");
        if (!book) return;
        var j = new GameObject("Village Jobs").AddComponent<VillageJobs>();
        j.Book = book;
        j.player = player;
        j.ui = QuestUI.Create(player.UI, look, "", j.Next, 1);
        j.ui.name = "Village Talk UI";
        j.fields = FindObjectsByType<FarmField>(FindObjectsSortMode.None);
        Array.Sort(j.fields, (a, b) => a.unlockOrder.CompareTo(b.unlockOrder));
        j.wells = Array.FindAll(Array.ConvertAll(book.wells, w => { GameObject g = RepairPlan.Find(w); return g ? g.transform : null; }), w => w);
        foreach (CarryItem i in FindObjectsByType<CarryItem>(FindObjectsSortMode.None)) if (i.type == CollectibleType.Seed) j.sacks.Add(i);
        if (j.sacks.Count == 0) foreach (Vector3 at in book.sacks) j.sacks.Add(Instantiate(book.seedSack, at, Quaternion.identity));
        foreach (CarryItem i in j.sacks) i.Offer(true);
        Instance = j;
        if (book.smith && book.orders.Length > 0) j.weapon = WeaponJob.Create(j, book, player, look);
        j.needs = VillageNeeds.Create(j, player, look);
        if (j.needs && book.bread.gardener) j.bread = BreadJob.Create(j, player, look);
        if (j.needs && book.wood.carpenter && book.wood.pieces.Length > 0) j.wood = CarpenterJob.Create(j, player, look);
        if (j.bread && book.market.seller && j.fields.Length > 0) j.market = MarketJob.Create(j, player, look);
        if (book.feasts.Length > 0) Feast.Create(j);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Bu hattın üreticisi çalışmaya başlayabilir mi?</summary>
    public bool Ready(string route) => route != Book.farmRoute || Grown > 0 && !VillageNeeds.Suffers(NeedBook.Effect.Field);

    /// <summary>Hattın üretim hızı: her yeni tarla hasadı çabuklaştırır.</summary>
    public float Pace(string route) => VillageNeeds.Pace * (route == Book.farmRoute ? 1 + 0.25f * Mathf.Max(0, Grown - 1) : 1);

    /// <summary>Demircinin yaptığı alet oyuncuda mı? Bu işler kapalıysa her alet vardır.</summary>
    /// <summary>Demirci bu özel parçayı bekliyor ya da ileride isteyecek.</summary>
    public static bool Lacks(CollectibleType type) => Instance && Instance.weapon && Instance.weapon.Lacks(type);
    public static bool Has(JobBook.Gift gift) => !Instance || !Instance.weapon || Instance.weapon.Has(gift);

    /// <summary>Köylünün başında zaten başka bir işin işareti var mı?</summary>
    public bool Signs(Villager v) => v == Farmer && step != Step.Rest && !told;

    /// <summary>Büyümüş tarlaların ekini solar ya da canlanır.</summary>
    public void Wither(bool dry) { for (int i = 0; i < Mathf.Min(field, fields.Length); i++) fields[i].Dry = dry; }

    // ---- Kayıt ----

    public void Store(SaveData.JobPart d, SaveData.WeaponPart w, SaveData.NeedPart n, SaveData.BreadPart b, SaveData.WoodPart c, SaveData.MarketPart m)
    {
        if (market) market.Store(m);
        if (bread) bread.Store(b);
        if (wood) wood.Store(c);
        if (weapon) weapon.Store(w);
        if (needs) needs.Store(n);
        d.saved = true;
        d.field = field;
        d.step = (int)step;
        d.told = told;
        d.have = have;
    }

    public void Restore(SaveData.JobPart d, SaveData.WeaponPart w, SaveData.NeedPart n, SaveData.BreadPart b, SaveData.WoodPart c, SaveData.MarketPart m, int openBefore)
    {
        if (weapon) weapon.Restore(w);
        if (needs) needs.Restore(n);
        // Çuvalların yeni yeri yerdeki eşyaların kaydındadır; tarlası önceden açık köyde gerekmez
        if (d.saved || openBefore > 0) foreach (CarryItem i in sacks) if (i) Destroy(i.gameObject);
        if (d.saved)
        {
            field = Mathf.Clamp(d.field, 0, fields.Length);
            step = Field ? (Step)d.step : Step.Rest;
            told = d.told;
            have = d.have;
        }
        else if (openBefore > 0) // bu işler yokken seviyeyle açılmış tarlalar
        {
            field = Mathf.Min(openBefore, fields.Length);
            step = Step.Rest;
        }
        if (bread) bread.Restore(b, Grown > 0);
        if (wood) wood.Restore(c);
        if (market) market.Restore(m);
        for (int i = 0; i < field; i++) Show(fields[i], 1, 1);
        if (Field && step != Step.Rest && step > Step.Clear)
            Show(Field, step == Step.Seed ? have / (float)Book.seedsNeeded : 1, step == Step.Seed ? 0 : step == Step.Water ? have / (float)Book.waterNeeded : 1);
    }

    void Show(FarmField f, float sown, float grown)
    {
        f.SetUnlocked(true);
        f.Grow(Book.crop, sown, grown);
    }

    // ---- İşler ----

    static bool Counts(Collectible c) => c.gameObject.activeSelf && c.harvestable && (c.collectibleType == CollectibleType.Wood || c.collectibleType == CollectibleType.Stone);

    /// <summary>Tarlada kalan odun ve taş.</summary>
    int Left(out int all)
    {
        Collectible[] c = Field.lockedState.GetComponentsInChildren<Collectible>(true);
        all = Array.FindAll(c, x => x.harvestable && (x.collectibleType == CollectibleType.Wood || x.collectibleType == CollectibleType.Stone)).Length;
        return Array.FindAll(c, Counts).Length;
    }

    /// <summary>Temizlenecek en yakın odun ya da taş; dibine gelince toplama düğmesi çıktığı için boş döner.</summary>
    Collectible Nearest()
    {
        Collectible best = null;
        float far = float.MaxValue;
        foreach (Collectible c in Field.lockedState.GetComponentsInChildren<Collectible>())
        {
            if (!Counts(c)) continue;
            float d = Flat(c.transform.position, player.transform.position);
            if (d < far) { far = d; best = c; }
        }
        return far > 1.6f ? best : null;
    }

    void Go(Step next)
    {
        step = next;
        told = false;
        have = 0;
    }

    /// <summary>Çiftçinin şu anki iş için söyleyecekleri.</summary>
    string[] Words()
    {
        bool first = field == 0;
        switch (step)
        {
            case Step.Clear: return first ? Book.clear : Book.clearNext;
            case Step.Seed: return Book.seeds;
            case Step.Water: return first ? Book.water : Book.waterNext;
            default: return first ? Book.thanks : Book.thanksNext;
        }
    }

    void Update()
    {
        Villager farmer = Farmer;
        if (with && (Flat(with.transform.position, player.transform.position) > TalkRange + 1.4f)) Close(false);
        if (!farmer) return;

        if (step == Step.Rest && Field && TradeSystem.Instance.Level >= Field.unlockOrder) Go(Step.Clear);
        int left = 0;
        if (step == Step.Clear)
        {
            left = Left(out total);
            if (told && left == 0) Cleared();
        }

        else if (step != Step.Rest) Tidy();

        bool near = Flat(farmer.transform.position, player.transform.position) <= TalkRange;
        bool wants = step != Step.Rest && !told;
        Collectible next = step == Step.Clear && told ? Nearest() : null;
        if (next) ui.Mark("▼", PlayerGathering.PromptPoint(next)); // hangi tarlanın temizleneceği belli olsun
        else ui.Mark(!wants || near || ui.Open ? null : step == Step.Thanks ? "?" : "!", farmer.Head + Vector3.up * 0.35f);
        string who = Book.Of(farmer.Kind)?.name + ": ";
        ui.Track(!told ? null :
            step == Step.Clear ? who + "Tarlayı temizle  " + (total - left) + "/" + total :
            step == Step.Seed ? who + "Tohum bul ve tarlaya ek  " + have + "/" + Book.seedsNeeded :
            step == Step.Water ? who + "Tarlayı sula  " + have + "/" + Book.waterNeeded : null);
    }

    void Cleared()
    {
        Show(Field, 0, 0);
        Dust();
        Go(field == 0 ? Step.Seed : Step.Water);
        if (step == Step.Water) Show(Field, 1, 0); // sonraki tarlalarda tohum önceki hasattan
        Tell("Tarla tertemiz oldu! Çiftçiyle konuş.");
    }

    /// <summary>Sürülmüş toprağın üstünde kalan odun ve taşlar kenara çekilir.</summary>
    void Tidy()
    {
        if (Time.time < nextTidy) return;
        nextTidy = Time.time + 0.5f;
        Bounds plot = Field.Plot;
        int n = 0;
        foreach (CarryItem i in new List<CarryItem>(CarryItem.Loose))
        {
            Vector3 p = i.transform.position;
            if (Mathf.Abs(p.x - plot.center.x) > plot.extents.x || Mathf.Abs(p.z - plot.center.z) > plot.extents.z || !i.Ready || i.type == CollectibleType.Hen) continue;
            Vector3 aside = (Field.dropOffPoint ? Field.dropOffPoint.position : plot.center + Vector3.forward * (plot.extents.z + 1)) + new Vector3((n % 5 - 2) * 0.6f, 0, n / 5 * 0.5f);
            if (!WalkPaths.Nearest(aside, 2, out aside)) continue;
            i.Offer(false);
            i.Toss(null, aside, true);
            n++;
        }
    }
    float nextTidy;

    void Dust()
    {
        Bounds b = Field.Plot;
        for (int i = 0; i < 4; i++)
            PlayerGathering.Effect(TradeSystem.Instance.Dust, new Vector3(b.center.x + (i % 2 - 0.5f) * b.size.x * 0.6f, b.max.y + 0.3f, b.center.z + (i / 2 - 0.5f) * b.size.z * 0.6f), 0.6f);
    }

    static void Tell(string text) => TradeSystem.Instance.UI.Toast(text);

    void Sow(Vector3 at)
    {
        player.TakeCarried().Vanish(at);
        PlayerGathering.Effect(TradeSystem.Instance.Dust, at + Vector3.up * 0.2f, 0.4f);
        have++;
        Field.Grow(Book.crop, have / (float)Book.seedsNeeded, 0);
        if (have < Book.seedsNeeded) return;
        Go(Step.Water);
        Tell("Bütün tohumlar ekildi! Çiftçiyle konuş.");
    }

    void Pour(Vector3 at)
    {
        player.TakeCarried().Vanish(at);
        PlayerGathering.Effect(Book.splash, at + Vector3.up * 0.1f, 0.5f);
        have++;
        Field.Grow(Book.crop, 1, have / (float)Book.waterNeeded);
        if (have < Book.waterNeeded) return;
        Go(Step.Thanks);
        Tell("Ekinler boy verdi! Hasat başlıyor.");
        if (Farmer) Farmer.Gesture(Villager.Cheer);
    }

    /// <summary>Kuyu sağlam ve yolu açık mı?</summary>
    bool Works(Transform well) => !RepairPlan.IsBroken(well.gameObject) && (well.root.name != "Trade_Island" || TradeSystem.Fixed(Book.tradeBridge));

    /// <summary>Verilen yere en yakın sağlam kuyu; yoksa boş.</summary>
    public Transform WellNear(Vector3 at)
    {
        Transform best = null;
        foreach (Transform w in wells) if (Works(w) && (!best || Flat(w.position, at) < Flat(best.position, at))) best = w;
        return best;
    }

    void Draw(Transform well)
    {
        CarryItem bucket = Instantiate(Book.waterBucket, well.position + Vector3.up * 0.8f, Quaternion.identity);
        PlayerGathering.Effect(Book.splash, well.position + Vector3.up * 0.9f, 0.3f);
        player.Lift(bucket);
    }

    // ---- Konuşma ----

    public void Talk(Villager v)
    {
        Action done = null;
        string[] say = bread ? bread.Words(v, out done) : null;
        if (say == null && wood) say = wood.Words(v, out done);
        if (say == null && weapon) say = weapon.Words(v, out done);
        if (say == null && market && !(v == Farmer && FarmerBusy)) say = market.Words(v, out done);
        if (say == null && v == Farmer && step != Step.Rest && !(told && needs && needs.Asks(v)))
        {
            say = told ? new[] { Words()[Words().Length - 1] } : Words();
            done = Heard;
        }
        if (say == null && needs) say = needs.Words(v);
        if (say == null)
        {
            string[] chat = Book.Of(v.Kind).chat;
            chats.TryGetValue(v, out int n);
            chats[v] = n + 1;
            say = new[] { chat[n % chat.Length] };
        }
        Speak(v, say, done);
    }

    /// <summary>Köylü sayfaları sırayla söyler; sonuna kadar dinlenirse done çalışır.</summary>
    public void Speak(Villager v, string[] say, Action done)
    {
        pages = say;
        heard = done;
        with = v;
        with.Held = true;
        page = 0;
        Say();
    }

    void Say()
    {
        ui.Say(pages[page], Book.Of(with.Kind).name);
        with.Gesture(heard == Heard && step == Step.Thanks ? Villager.Cheer : Villager.Talk);
    }

    void Next()
    {
        if (++page < pages.Length) Say();
        else Close(true);
    }

    void Close(bool finished)
    {
        ui.Close();
        if (with) with.Held = false;
        with = null;
        if (finished) heard?.Invoke();
    }

    void Heard()
    {
        if (step != Step.Thanks) { told = true; return; }
        field++;
        Go(Step.Rest);
        if (bread && Farmer) bread.AfterField(Farmer);
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    /// <summary>Oyuncunun yanındaki en yakın köy işi.</summary>
    public bool Find(Vector3 from, CarryItem carried, out TradeSystem.Deal deal)
    {
        var best = new TradeSystem.Deal { distance = float.MaxValue };
        void Offer(float distance, float range, Vector3 at, Sprite icon, Action act)
        {
            if (distance <= range && distance < best.distance) best = new TradeSystem.Deal { at = at, icon = icon, distance = distance, act = act };
        }

        if (carried)
        {
            if (market) market.Find(from, carried, Offer);
            if (weapon || needs || bread || wood)
                foreach (Villager v in TradeSystem.Instance.Folk)
                {
                    if (!v || v.Riding) continue;
                    Action give = (bread ? bread.Give(v, carried) : null) ?? (wood ? wood.Give(v, carried) : null) ?? (weapon ? weapon.Give(v, carried) : null) ?? (market ? market.Give(v, carried) : null) ?? (needs ? needs.Give(v, carried) : null);
                    if (give != null) Offer(Flat(v.transform.position, from), TalkRange, v.Head + Vector3.up * 0.25f, player.settings.dropIcon, give);
                }
            bool sow = step == Step.Seed && carried.type == CollectibleType.Seed, pour = step == Step.Water && carried.type == CollectibleType.Water;
            if (Field && (sow || pour) && told)
            {
                Bounds plot = Field.Plot;
                var edge = new Vector3(Mathf.Clamp(from.x, plot.min.x, plot.max.x), plot.max.y, Mathf.Clamp(from.z, plot.min.z, plot.max.z));
                Vector3 spot = Vector3.MoveTowards(edge, new Vector3(plot.center.x, plot.max.y, plot.center.z), 0.8f);
                Offer(Flat(edge, from), FieldRange, spot + Vector3.up * 1.2f, player.settings.dropIcon, () => { if (sow) Sow(spot); else Pour(spot); });
            }
        }
        else
        {
            if (step == Step.Water && told || needs && needs.WantsWater || weapon && weapon.WantsWater)
                foreach (Transform w in wells) if (!RepairPlan.IsBroken(w.gameObject)) Offer(Flat(w.position, from), WellRange, w.position + Vector3.up * 2.1f, player.settings.liftIcon, () => Draw(w));
            foreach (Villager v in TradeSystem.Instance.Folk)
                if (v && !v.Riding && Book.Of(v.Kind) != null) Offer(Flat(v.transform.position, from), TalkRange, v.Head + Vector3.up * 0.25f, VillageElder.Instance ? VillageElder.Instance.TalkIcon : player.settings.tapIcon, () => Talk(v));
        }
        if (needs) needs.Find(from, carried, Offer);
        deal = best;
        return best.act != null;
    }
}
