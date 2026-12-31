using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Köylüler arada bir malzeme ister. Geciken her istek bir işi aksatır ve köyün mutluluğunu düşürür, karşılanan yükseltir.
/// Süre yalnızca oynarken işler; dövüşte ve konuşurken durur. Ayarlar Assets/Resources/NeedBook içindedir.
/// </summary>
public class VillageNeeds : MonoBehaviour
{
    /// <summary>Bir köylünün isteğinin şu anki durumu.</summary>
    public class State
    {
        public NeedBook.Need need;
        public bool open, warned;
        public int given, turn;
        /// <summary>Kapalıyken yeni isteğe, açıkken işlerin aksamasına kalan süre.</summary>
        public float left;
        public QuestUI mark;
        public NeedBook.Ask Ask => need.asks[turn % need.asks.Length];
        public bool Late => open && left <= 0;
    }

    const float BedRange = 1.2f;

    public static VillageNeeds Instance { get; private set; }

    public NeedBook Book { get; private set; }
    public float Mood { get; private set; }
    /// <summary>Şimdiye kadar karşılanan istek sayısı.</summary>
    public int Met { get; private set; }
    /// <summary>İlk tarla büyüyene kadar kimse bir şey istemez.</summary>
    public bool Started => jobs.Grown > 0 && (!jobs.Bread || jobs.Bread.Done);
    /// <summary>Mutluluk barı ekmek işi başlayınca görünür, her adımda biraz dolar.</summary>
    public bool Shown => jobs.Bread ? jobs.Bread.Begun : Started;
    /// <summary>Bahçıvanın buğday ektiği parsel; ötekiler sebze içindir.</summary>
    public const int WheatBed = 0;
    /// <summary>Bahçıvanın pazar için sebze ektiği parsel.</summary>
    public const int GreenBed = 1;
    /// <summary>Oyuncunun ektiği sebze parselleri; pazar işi açıksa hepsini bahçıvan eker.</summary>
    public readonly List<GardenBed> greens = new List<GardenBed>();
    /// <summary>Fırıncıya yeni buğday götürme zamanı geldi mi?</summary>
    public bool WantsWheat => Due(CollectibleType.Wheat);
    /// <summary>Pazarcıya yeni sebze götürme zamanı geldi mi?</summary>
    public bool WantsGreens => !jobs.Market.Done || Due(CollectibleType.Vegetable);
    bool Due(CollectibleType type) { State s = states.Find(x => x.need.asks[0].item == type); return !Started || s == null || (s.open || s.left <= 0) && !(helpers && helpers.Carrying(type)); }
    /// <summary>Bahçıvanın hasadı kenara konmadan fırıncı ve pazarcı bir şey istemez.</summary>
    bool Stocked(State s)
    {
        CollectibleType type = s.need.asks[0].item;
        if (type == CollectibleType.Wheat) return !jobs.Bread || jobs.Bread.SackOut;
        return type != CollectibleType.Vegetable || !jobs.Market || jobs.Market.CrateOut;
    }
    public readonly List<State> states = new List<State>();
    public readonly List<GardenBed> beds = new List<GardenBed>();

    public static bool Low => Instance && Instance.Started && Instance.Mood < Instance.Book.low;
    public static bool High => Instance && Instance.Started && Instance.Mood >= Instance.Book.high;
    /// <summary>Bu iş şu anda aksıyor mu?</summary>
    public static bool Suffers(NeedBook.Effect e) => Instance && Instance.states.Exists(s => s.Late && s.need.effect == e);
    /// <summary>Bu köylü istediğini alamadığı için işi bıraktı mı?</summary>
    public static bool Waiting(Villager kind) => Instance && Instance.states.Exists(s => s.Late && s.need.villager == kind);
    /// <summary>Üreticilerin hızı.</summary>
    public static float Pace => (Suffers(NeedBook.Effect.Hunger) ? 0.5f : 1) * (High ? 1.2f : 1);

    /// <summary>Köyü sevindiren iyi bir haber.</summary>
    public void Please(float amount) { if (Shown) Mood = Mathf.Min(100, Mood + amount); }

    public int Tended => greens.FindAll(b => b.Tended).Count;

    VillageJobs jobs;
    PlayerGathering player;
    FallGuard guard;
    Transform garden;
    Collider[] mill;
    VillageHelpers helpers;
    bool cleared, wasLow, wasHigh, dry;
    float nextLook;
    int chat;

    public static VillageNeeds Create(VillageJobs jobs, PlayerGathering player, GatherSettings look)
    {
        NeedBook book = Resources.Load<NeedBook>("NeedBook");
        if (!book) return null;
        var n = jobs.gameObject.AddComponent<VillageNeeds>();
        n.Book = book;
        n.jobs = jobs;
        n.player = player;
        n.Mood = book.startMood;
        n.wasHigh = book.startMood >= book.high;
        foreach (NeedBook.Need need in book.needs)
        {
            var s = new State { need = need, left = need.first, mark = QuestUI.Create(player.UI, look, "", () => { }) };
            s.mark.name = "Need Mark";
            n.states.Add(s);
        }
        GameObject root = RepairPlan.Find(book.gardenRoot);
        n.garden = root ? root.transform : null;
        GameObject sprout = jobs.Book.crop.transform.GetChild(0).gameObject;
        bool wheat = jobs.Book.bread.gardener;
        for (int i = 0; i < book.beds.Length; i++)
        {
            bool ours = wheat && i == WheatBed, green = wheat && i == GreenBed && jobs.Book.market.seller;
            n.beds.Add(GardenBed.Create(n.transform, book.beds[i], sprout, ours ? new[] { jobs.Book.crop.transform.GetChild(1).gameObject } : book.crops, book.growSeconds));
            if (!ours && !green) n.greens.Add(n.beds[i]);
        }
        GameObject m = RepairPlan.Find(book.mill);
        n.mill = m ? Array.FindAll(m.GetComponentsInChildren<Collider>(true), c => !c.isTrigger) : new Collider[0];
        NeedUI.Create(player.UI, look, n);
        Instance = n;
        n.helpers = VillageHelpers.Create(n, jobs, player, look);
        return n;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    public static Villager Folk(Villager kind) => TradeSystem.Instance.Folk.Find(v => v && v.Kind == kind);

    static void Tell(string text) { if (!string.IsNullOrEmpty(text)) TradeSystem.Instance.UI.Toast(text); }

    public string NameOf(State s) => jobs.Book.Of(s.need.villager)?.name;

    // ---- Kayıt ----

    public void Store(SaveData.NeedPart d)
    {
        d.saved = true;
        d.mood = Mood;
        d.met = Met;
        d.states.Clear();
        foreach (State s in states) d.states.Add(new SaveData.Need { id = s.need.id, open = s.open, warned = s.warned, given = s.given, turn = s.turn, left = s.left });
        d.beds.Clear();
        foreach (GardenBed b in beds) { var x = new SaveData.Bed(); b.Store(x); d.beds.Add(x); }
        if (helpers) helpers.Store(d);
    }

    public void Restore(SaveData.NeedPart d)
    {
        if (!d.saved) return;
        Mood = d.mood;
        Met = d.met;
        wasLow = Mood < Book.low;
        wasHigh = Mood >= Book.high;
        foreach (SaveData.Need x in d.states)
        {
            State s = states.Find(q => q.need.id == x.id);
            if (s == null) continue;
            s.open = x.open;
            s.warned = x.warned;
            s.given = x.given;
            s.turn = x.turn;
            s.left = x.left;
        }
        for (int i = 0; i < Mathf.Min(beds.Count, d.beds.Count); i++) beds[i].Restore(d.beds[i]);
        if (helpers) helpers.Restore(d);
    }

    // ---- Zaman ----

    /// <summary>Köylü geldi ve artık malzeme isteyebilir mi?</summary>
    public bool Ready(State s, Villager v)
    {
        if (!v) return false;
        switch (s.need.effect)
        {
            case NeedBook.Effect.Forge: return !PlayerCombat.Instance || PlayerCombat.Instance.Armed; // önce silah işi
            case NeedBook.Effect.Market: return jobs.Market ? jobs.Market.Done : Tended > 0; // önce ilk kasa
            case NeedBook.Effect.Lumber: return !jobs.Wood || jobs.Wood.CanSaw; // önce ilk masa; testere kırıkken de istemez
            default: return true;
        }
    }

    bool Paused => jobs.Talking || Mines.Inside || guard && guard.Over || PlayerCombat.Instance && PlayerCombat.Instance.Threat;

    void Update()
    {
        if (!guard) guard = player.GetComponent<FallGuard>();
        if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; cleared = !garden || garden.GetComponentsInChildren<Collectible>().Length == 0; }
        if (!Started || TradeSystem.Instance.Quiet) return;

        float dt = Paused ? 0 : Time.deltaTime;
        int late = 0;
        foreach (State s in states)
        {
            Villager v = Folk(s.need.villager);
            if (s.open || Ready(s, v))
            {
                bool before = s.Late;
                s.left = Mathf.Max(0, s.left - dt);
                if (!s.open && s.left <= 0 && Stocked(s)) Open(s);
                else if (s.open && !s.warned && s.left < Patience(s) * 0.3f) { s.warned = true; Tell(s.need.warn); }
                if (s.Late && !before) { Tell(s.need.late); if (v) v.Gesture(Villager.Wave); }
                if (s.Late) late++;
            }
            bool sign = Calls(s) && v && !jobs.Talking && !jobs.Signs(v) && Flat(v.transform.position, player.transform.position) > 1.8f;
            s.mark.Mark(sign ? "!" : null, v ? v.Head + Vector3.up * 0.35f : default);
        }
        Mood = Mathf.Max(0, Mood - late * Book.drain / 60 * dt);

        if (Low && !wasLow) { wasLow = true; Tell(Book.lowText); }
        if (wasLow && Mood >= Book.low) { wasLow = false; Tell(Book.lowOver); }
        if (High && !wasHigh) { wasHigh = true; Tell(Book.highText); }
        if (Mood < Book.high - 5) wasHigh = false;

        bool thirst = Suffers(NeedBook.Effect.Field);
        if (thirst != dry) { dry = thirst; jobs.Wither(dry); }
    }

    /// <summary>Köylü artık bekleyemeyeceği isteğinden vazgeçer; verilenler boşa gitmesin diye kalan kısım sayılmaz.</summary>
    public void Quit(NeedBook.Effect effect)
    {
        foreach (State s in states)
        {
            if (s.need.effect != effect || !s.open) continue;
            s.open = s.warned = false;
            s.given = 0;
            s.left = s.need.first;
        }
    }

    /// <summary>İlk isteklerde oyuncuya alışması için iki kat süre.</summary>
    public float Patience(State s) => s.need.patience * (Met < 2 ? 2 : 1);

    void Open(State s)
    {
        for (int i = 0; i < s.need.asks.Length && !string.IsNullOrEmpty(s.Ask.after) && !TradeSystem.Fixed(s.Ask.after); i++) s.turn++;
        s.open = true;
        s.warned = false;
        s.given = 0;
        s.left = Patience(s);
        if (Calls(s)) Tell(s.need.call);
    }

    /// <summary>İstek oyuncuyu bekliyor mu? İşçinin üstlendiği istek ancak süresi azalınca görünür.</summary>
    public bool Calls(State s) => s.open && (s.warned || !helpers || !helpers.Covers(s));

    /// <summary>wage: isteği karşılayan işçinin ücreti; oyuncu karşıladıysa sıfırdır ve ödülü o alır.</summary>
    void Meet(State s, Villager v, int wage)
    {
        bool calm = !Calls(s);
        s.open = false;
        s.turn++;
        s.left = s.need.every * UnityEngine.Random.Range(0.85f, 1.15f);
        Met++;
        Mood = Mathf.Min(100, Mood + (wage > 0 ? Book.helperGain : Book.gain));
        v.Gesture(Villager.Cheer);
        if (wage > 0) TradeSystem.Instance.Pay(wage);
        else TradeSystem.Instance.Reward(s.need.coins, v.Head);
        if (s.need.effect == NeedBook.Effect.Lumber && jobs.Wood) jobs.Wood.Supplied();
        if (!calm) Tell(s.need.thanks);
    }

    /// <summary>Köylüye getirilen malzemeyi isteğine sayar.</summary>
    public void Receive(State s, Villager v, int units, int wage)
    {
        s.given += units;
        if (s.given >= s.Ask.amount) Meet(s, v, wage);
        else v.Gesture(Villager.Talk);
    }

    // ---- Konuşma ve verme ----

    /// <summary>Köylünün ihtiyacıyla ya da köyün haliyle ilgili sözü; yoksa null.</summary>
    public string[] Words(Villager v)
    {
        State s = states.Find(x => x.open && x.need.villager == v.Kind);
        if (s != null) return s.Ask.say;
        return Low && Book.lowChat.Length > 0 && ++chat % 2 == 1 ? new[] { Book.lowChat[chat / 2 % Book.lowChat.Length] } : null;
    }

    /// <summary>Köylünün bekleyen bir isteği var mı?</summary>
    public bool Asks(Villager v) => states.Exists(x => x.open && x.need.villager == v.Kind);

    public Action Give(Villager v, CarryItem item)
    {
        State s = states.Find(x => x.open && x.need.villager == v.Kind && x.Ask.item == item.type);
        if (s == null) return null;
        return () =>
        {
            int units = player.Carried.units;
            player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);
            Receive(s, v, units, 0);
        };
    }

    // ---- Bahçe, kuyu ve değirmen ----

    bool Asked(CollectibleType type) => states.Exists(s => s.open && s.Ask.item == type);

    /// <summary>Kuyudan su çekmenin bir işe yarayacağı an.</summary>
    public bool WantsWater => Asked(CollectibleType.Water) || !jobs.Bread && beds.Exists(b => b.Now == GardenBed.Stage.Thirsty);

    bool MillReady => (!jobs.Bread || Started) && TradeSystem.Fixed(Book.mill);

    bool WantsSeed
    {
        get
        {
            if (!MillReady) return false;
            // Değirmenin önünde alınmamış çuval varken yenisi verilmez
            foreach (CarryItem i in CarryItem.Loose) if (i.type == CollectibleType.Seed && Flat(i.transform.position, player.transform.position) < 8) return false;
            return (Asked(CollectibleType.Seed) || cleared && greens.Exists(b => b.Now == GardenBed.Stage.Bare));
        }
    }

    /// <summary>Parselin üstünde gösterilecek ihtiyaç.</summary>
    public CollectibleType? Hint(GardenBed b)
    {
        if (!greens.Contains(b)) return null; // buğdayla bahçıvan ilgilenir
        switch (b.Now)
        {
            case GardenBed.Stage.Bare: return cleared && MillReady ? CollectibleType.Seed : (CollectibleType?)null;
            case GardenBed.Stage.Thirsty: return jobs.Bread ? (CollectibleType?)null : CollectibleType.Water;
            case GardenBed.Stage.Ripe: return CollectibleType.Vegetable;
            default: return null;
        }
    }

    // Onarılınca yıkık halin yerine başka çarpışma nesneleri gelir
    bool Standing(Collider c) => c && c.enabled && c.gameObject.activeInHierarchy;

    /// <summary>Oyuncunun yanındaki bahçe ve değirmen işleri; offer: uzaklık, menzil, buton yeri, simge, iş.</summary>
    public void Find(Vector3 from, CarryItem carried, Action<float, float, Vector3, Sprite, Action> offer)
    {
        foreach (GardenBed b in greens)
        {
            var edge = new Vector3(Mathf.Clamp(from.x, b.Plot.min.x, b.Plot.max.x), b.Plot.center.y, Mathf.Clamp(from.z, b.Plot.min.z, b.Plot.max.z));
            Vector3 spot = Vector3.MoveTowards(edge, b.Plot.center, 0.8f);
            Vector3 at = spot + Vector3.up * 1.2f;
            float d = Flat(edge, from);
            if (carried)
            {
                if (cleared && MillReady && b.Now == GardenBed.Stage.Bare && carried.type == CollectibleType.Seed) offer(d, BedRange, at, player.settings.dropIcon, () => { Use(spot, TradeSystem.Instance.Dust, 0.4f); Sweep(b); b.Sow(); });
                if (b.Now == GardenBed.Stage.Thirsty && carried.type == CollectibleType.Water) offer(d, BedRange, at, player.settings.dropIcon, () => { Use(spot, jobs.Book.splash, 0.5f); b.Water(); });
            }
            else if (b.Now == GardenBed.Stage.Ripe) offer(d, BedRange, at, player.settings.tapIcon, () => Pick(b, spot));
        }
        if (!carried && helpers) helpers.Find(from, offer);
        if (carried || !WantsSeed) return;
        foreach (Collider c in mill)
        {
            if (!Standing(c)) continue;
            Vector3 p = c.bounds.ClosestPoint(from);
            if (Mathf.Abs(p.y - from.y) < 1.5f) offer(Flat(p, from), 1.3f, new Vector3(p.x, from.y + 1.3f, p.z), player.settings.liftIcon, () => player.Lift(Instantiate(jobs.Book.seedSack, p, Quaternion.identity)));
        }
    }

    void Use(Vector3 at, GameObject effect, float scale)
    {
        player.TakeCarried().Vanish(at);
        PlayerGathering.Effect(effect, at + Vector3.up * 0.15f, scale);
    }

    /// <summary>Değirmenin toward tarafında durulacak yer ve çuvalın alınacağı duvar.</summary>
    public bool MillDoor(Vector3 toward, out Vector3 door, out Vector3 wall)
    {
        door = wall = toward;
        if (!MillReady) return false;
        float far = float.MaxValue;
        foreach (Collider c in mill)
        {
            if (!Standing(c)) continue;
            Vector3 p = c.bounds.ClosestPoint(toward);
            if (p.y - toward.y > 1.5f || Flat(p, toward) >= far) continue;
            far = Flat(p, toward);
            wall = new Vector3(p.x, toward.y + 0.3f, p.z);
        }
        return far < float.MaxValue && WalkPaths.Nearest(Vector3.MoveTowards(new Vector3(wall.x, toward.y, wall.z), toward, 0.5f), 2.5f, out door);
    }

    /// <summary>Bahçenin çevresinde yerde duran hasat (buğday çuvalı ya da sebze kasası).</summary>
    public CarryItem Lying(CollectibleType type)
    {
        foreach (CarryItem i in CarryItem.Loose)
            if (i.type == type && i.Ready && beds.Exists(b => Flat(b.Plot.center, i.transform.position) < 5)) return i;
        return null;
    }

    void Pick(GardenBed b, Vector3 spot) => player.Lift(Reap(b, spot));

    /// <summary>Parseli toplar: ilk kasayı döndürür, ötekiler kenara konur.</summary>
    public CarryItem Reap(GardenBed b, Vector3 spot)
    {
        CarryItem first = null;
        b.Harvest();
        for (int i = 0; i < Book.harvest; i++)
        {
            CarryItem v = Instantiate(Book.vegetable, spot + Vector3.up * 0.3f, Quaternion.identity);
            if (i == 0) first = v;
            else Aside(b, v, i);
        }
        PlayerGathering.Effect(TradeSystem.Instance.Dust, spot + Vector3.up * 0.3f, 0.6f);
        return first;
    }

    /// <summary>Temizlikten kalan odun ve taşlar ekilen toprağın kenarına çekilir.</summary>
    public void Sweep(GardenBed b)
    {
        int n = 0;
        foreach (CarryItem i in new List<CarryItem>(CarryItem.Loose))
            if (i.Ready && Mathf.Abs(i.transform.position.x - b.Plot.center.x) < 2 && Mathf.Abs(i.transform.position.z - b.Plot.center.z) < 2) { i.Offer(false); Aside(b, i, n++); }
    }

    void Aside(GardenBed b, CarryItem i, int n)
    {
        Vector3 to = b.Plot.center + new Vector3((n % 5 - 2) * 0.7f, 0, -b.Plot.extents.z - 0.45f - n / 5 * 0.4f);
        i.Toss(null, WalkPaths.Nearest(to, 2, out Vector3 free) ? free : to, true);
    }
}
