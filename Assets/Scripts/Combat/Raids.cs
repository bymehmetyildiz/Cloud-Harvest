using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Üretimi süren adalara arada bir iskeletler çıkar: ada temizlenene kadar oradaki köylü saklanır, üretim ve taşıma durur.
/// Aynı anda tek ada basılır. Ayarlar Assets/Resources/RaidBook.
/// </summary>
public class Raids : MonoBehaviour
{
    public static Raids Instance { get; private set; }

    public RaidBook Book { get; private set; }
    /// <summary>Basılan ada; yoksa null.</summary>
    public TradeLine At { get; private set; }
    public int Count { get; private set; }
    /// <summary>Sıradaki baskına kalan oyun süresi.</summary>
    public float Left { get; private set; }
    public int Remaining => raiders.FindAll(s => s && s.Alive).Count;

    /// <summary>Basılan adada korucu var: oyuncu çağrılmaz.</summary>
    public bool Guarded => At && RangerPost.Guards(IslandOf(At));

    /// <summary>Uyarı bu baskında verildi: oyuncu temizlerse ödülünü alır.</summary>
    bool called;
    readonly List<Skeleton> raiders = new List<Skeleton>();
    PlayerGathering player;
    FallGuard guard;
    TradeLine last;
    GameObject fire;
    SaveData.RaidPart saved;

    public static void Begin(PlayerGathering player, FallGuard guard)
    {
        RaidBook book = Resources.Load<RaidBook>("RaidBook");
        if (!book || !PlayerCombat.Instance || !TradeSystem.Instance) return;
        var r = new GameObject("Raids").AddComponent<Raids>();
        r.Book = book;
        r.player = player;
        r.guard = guard;
        r.Left = book.first;
        Instance = r;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static string IslandOf(TradeLine l) => l.Plan.arriveAfter.Split('/')[0];

    // ---- Kayıt ----

    public void Store(SaveData.RaidPart d)
    {
        d.saved = true;
        d.left = Left;
        d.count = Count;
        d.last = last ? last.Plan.route : "";
        d.at = At ? At.Plan.route : saved != null ? saved.at : "";
        d.crowd = new int[3];
        if (At) foreach (Skeleton s in raiders) { if (s && s.Alive) d.crowd[KindOf(s)]++; }
        else if (saved != null) d.crowd = saved.crowd;
    }

    public void Restore(SaveData.RaidPart d)
    {
        if (!d.saved) return;
        Left = d.left;
        Count = d.count;
        last = TradeSystem.Instance.lines.Find(l => l.Plan.route == d.last);
        if (!string.IsNullOrEmpty(d.at)) saved = d; // köylüler yerini alınca sürer
    }

    int KindOf(Skeleton s) => s.name.StartsWith(Book.warrior.name) ? 2 : s.name.StartsWith(Book.rogue.name) ? 1 : 0;

    // ---- Zaman ----

    bool Paused => Mines.Inside || guard.Over || PlayerCombat.Instance.Threat || VillageJobs.Instance && VillageJobs.Instance.Talking || TradeSystem.Instance.Quiet || TradeSystem.Instance.UI.Open;

    void Update()
    {
        if (At)
        {
            if (Remaining == 0) Finish();
            return;
        }
        if (saved != null)
        {
            TradeLine l = TradeSystem.Instance.lines.Find(x => x.Plan.route == saved.at);
            if (l && !l.Producing) return;
            SaveData.RaidPart was = saved;
            saved = null;
            called = l && !RangerPost.Guards(IslandOf(l));
            if (l) Come(l, new RaidBook.Crowd { minions = was.crowd[0], rogues = was.crowd[1], warriors = was.crowd[2] });
            return;
        }
        if (Paused || !PlayerCombat.Instance.Armed) return;
        List<TradeLine> open = TradeSystem.Instance.lines.FindAll(l => l.Producing && l.Producer);
        if (open.Count < Book.islands) return;
        Left -= Time.deltaTime;
        if (Left > 0) return;
        // Oyuncunun durduğu ya da en son basılan ada, başkası varken seçilmez
        List<TradeLine> far = open.FindAll(l => l != last && !Skeleton.OnLand(IslandOf(l), player.transform.position));
        if (far.Count > 0) open = far;
        Strike(open[Random.Range(0, open.Count)]);
    }

    /// <summary>Kaçıncı baskının zorluğu gelecek: iki oku ya da tüfeği olmayana kalabalık büyümez.</summary>
    int Grade => PlayerCombat.Instance.HasShotgun || Mines.Instance && Mines.Instance.Arrows > 1 ? Count : Mathf.Min(Count, Book.easy);

    public void Strike(TradeLine line)
    {
        RaidBook.Crowd crowd = Book.crowds[Mathf.Min(Grade, Book.crowds.Length - 1)];
        Count++;
        Come(line, crowd);
        called = !Guarded;
        if (called) TradeSystem.Instance.UI.Alarm(Text(Book.warning));
    }

    string Text(string s) => string.Format(s, At.Plan.title, VillageJobs.Instance && At.Producer ? VillageJobs.Instance.Book.Of(At.Producer.Kind)?.name : "Köylü");

    void Come(TradeLine line, RaidBook.Crowd crowd)
    {
        At = last = line;
        Left = Random.Range(Book.least, Book.most);
        string island = IslandOf(line);
        raiders.Clear();
        int all = crowd.minions + crowd.rogues + crowd.warriors;
        for (int i = 0; i < all; i++)
        {
            Skeleton kind = i < crowd.warriors ? Book.warrior : i < crowd.warriors + crowd.rogues ? Book.rogue : Book.minion;
            // Yığının çevresinde halka; yer yoksa biraz öteye
            float a = i * 2 * Mathf.PI / all;
            Vector3 wish = line.PileAt + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.9f;
            if (!WalkPaths.Nearest(wish, 5, out Vector3 spot, p => line.Reach(p) && Skeleton.OnLand(island, p) && Villager.Allowed(p) && !raiders.Exists(s => (s.transform.position - p).sqrMagnitude < 0.8f))) continue;
            Vector3 to = line.PileAt - spot;
            to.y = 0;
            Skeleton s = Instantiate(kind, spot, Quaternion.LookRotation(to + Vector3.forward * 0.001f), transform);
            s.Summon(island, Mathf.RoundToInt(s.health * (1 + Book.tougher * Mathf.Min(Mathf.Max(0, Grade - 1), Book.hardest))));
            s.Raid(line.PileAt);
            raiders.Add(s);
            CombatBook look = PlayerCombat.Instance.Book;
            PlayerGathering.Effect(look.deathEffect, spot + Vector3.up * 0.1f, look.deathScale * 0.7f);
        }
        if (Book.fire && raiders.Count > 0)
        {
            fire = Instantiate(Book.fire, line.PileAt + Vector3.up * 0.15f, Book.fire.transform.rotation, transform);
            fire.transform.localScale = Vector3.one * Book.fireScale;
            foreach (ParticleSystem p in fire.GetComponentsInChildren<ParticleSystem>())
            {
                ParticleSystem.MainModule main = p.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            foreach (Light l in fire.GetComponentsInChildren<Light>()) l.enabled = false;
        }
        line.Raided = true;
    }

    /// <summary>Uyarı işaretinin gösterdiği yer: adadaysa en yakın iskelet, değilse mal yığını.</summary>
    public Vector3 Spot
    {
        get
        {
            Vector3 from = player.transform.position, best = At.PileAt;
            if (!Skeleton.OnLand(IslandOf(At), from)) return best;
            float near = float.MaxValue;
            foreach (Skeleton s in raiders)
            {
                if (!s || !s.Alive) continue;
                float d = (s.transform.position - from).sqrMagnitude;
                if (d < near) { near = d; best = s.transform.position; }
            }
            return best;
        }
    }

    void Finish()
    {
        TradeLine line = At;
        TradeSystem trade = TradeSystem.Instance;
        trade.UI.Toast(Text(called ? Book.saved : Book.guarded));
        int coins = called ? Book.coins : Book.guardCoins;
        if (coins > 0) trade.Reward(coins, line.PileAt + Vector3.up);
        if (called && VillageNeeds.Instance) VillageNeeds.Instance.Please(Book.cheer);
        if (fire)
        {
            foreach (ParticleSystem p in fire.GetComponentsInChildren<ParticleSystem>()) p.Stop();
            Destroy(fire, 2.5f);
        }
        At = null;
        line.Raided = false;
        if (line.Producer) line.Producer.Gesture(Villager.Cheer);
    }
}
