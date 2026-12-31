using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Büyüyen ticaret: köylüler yapılar tamir edildikçe gelir, üretir ve mal biriktirir. Oyuncu malı trenle tüccara taşır,
/// seviye atlayınca hatlara taşıyıcı işçi tutar. Ayarlar Assets/Resources/TradePlan; sahnede kurulum gerekmez.
/// </summary>
public class TradeSystem : MonoBehaviour
{
    /// <summary>Oyuncunun yanındaki iş: butonun yeri, simgesi ve basınca olacak şey.</summary>
    public struct Deal
    {
        public Vector3 at;
        public Sprite icon;
        public float distance;
        public Action act;
    }

    public static TradeSystem Instance { get; private set; }

    public TradePlan Plan { get; private set; }
    public TradeUI UI { get; private set; }
    public GameObject Dust { get; private set; }
    public Vector3 Center { get; private set; }
    public int Coins { get; private set; }
    public int Earned { get; private set; }
    public int Level { get; private set; } = 1;
    public Villager Trader { get; private set; }
    /// <summary>Gelmiş bütün köylüler.</summary>
    public readonly List<Villager> Folk = new List<Villager>();
    public readonly List<TradeLine> lines = new List<TradeLine>();

    PlayerGathering player;
    Player body;
    GatherSettings look;
    readonly HashSet<TradePlan.Resident> arrived = new HashSet<TradePlan.Resident>();
    TradeLine lastUsed;
    System.Func<Vector3, bool> reach;
    float nextCheck;
    bool shipsCalled;

    /// <summary>Kayıttan dönerken herkes yerini alana kadar yazı ve efekt çıkmasın.</summary>
    public bool Quiet { get; private set; }

    public static void Begin(PlayerGathering player, GatherSettings look)
    {
        TradePlan plan = Resources.Load<TradePlan>("TradePlan");
        if (!plan) return;
        var t = new GameObject("Trade").AddComponent<TradeSystem>();
        t.Plan = plan;
        t.player = player;
        t.body = player.GetComponent<Player>();
        t.look = look;
        t.Dust = player.Plan ? player.Plan.dust : null;
        t.UI = TradeUI.Create(player.UI, look, t);
        Instance = t;
        RepairSite.Repaired += t.OnRepaired;
        Villager.Player = player.transform;
        Villager.Allowed = p => !t.lines.Exists(l => l.Train && l.Train.OnTrack(p, 0.8f));
        foreach (TradePlan.Line l in plan.lines)
        {
            TradeLine line = TradeLine.Create(l, t);
            if (line) t.lines.Add(line);
        }
        GameObject island = GameObject.Find("Trade_Island");
        if (island) t.Center = island.transform.position + Vector3.up;
    }

    void OnDestroy()
    {
        RepairSite.Repaired -= OnRepaired;
        if (Instance != this) return;
        Instance = null;
        Villager.Allowed = null;
        Villager.Player = null;
    }

    /// <summary>Ticaret iskelesinde yürüyerek varılabilir mi?</summary>
    public bool Reach(Vector3 p)
    {
        if (reach == null)
        {
            WalkPaths.Nearest(Center + Vector3.back * 2, 5, out Vector3 at);
            reach = WalkPaths.Reach(at, 18);
        }
        return reach(p);
    }

    /// <summary>Hattın bir bloğu bitti: kaçının tamam olduğunu söyler.</summary>
    void OnRepaired(RepairSite site)
    {
        if (site.TryGetComponent(out RangerPost _)) { UI.Toast(site.Plan.title + " hazır!\nKorucu göreve geliyor."); return; }
        if (site.Blocks < 2) return;
        int left = Array.FindAll(site.GetComponents<RepairSite>(), s => s.IsBroken).Length;
        string title = Array.Find(player.Plan.sites, s => s.path == site.Whole).title;
        UI.Toast(title + (left > 0 ? $"\n{site.Blocks - left}/{site.Blocks} blok tamam" : "\nbaştan sona tamam!"));
    }

    /// <summary>Yapı sağlam mı? (Yıkık başlamayanlar da sağlam sayılır.)</summary>
    public static bool Fixed(string path)
    {
        GameObject g = RepairPlan.Find(path);
        return g && !RepairPlan.IsBroken(g);
    }

    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 1;
        if (!Trader && Plan.trader && (Array.Exists(Plan.traderAfter, Fixed) || lines.Exists(l => l.Train)))
        {
            WalkPaths.Nearest(Center + Vector3.back * 2, 5, out Vector3 at);
            Trader = Arrive(Plan.trader, at);
            StartCoroutine(Trading());
        }
        foreach (TradeLine l in lines) l.Check();
        foreach (TradePlan.Resident r in Plan.residents)
            if (!arrived.Contains(r) && Fixed(r.arriveAfter)) { arrived.Add(r); StartCoroutine(Live(r)); }
        if (!shipsCalled && Plan.shipLevel > 0 && Level >= Plan.shipLevel && Trader) { shipsCalled = true; StartCoroutine(Ships()); }
        Quiet = false;
    }

    /// <summary>Köylü puf efektiyle gelir ve el sallar.</summary>
    public Villager Arrive(Villager prefab, Vector3 at)
    {
        Vector3 d = player.transform.position - at;
        d.y = 0;
        Villager v = Instantiate(prefab, at, d.sqrMagnitude > 0.1f ? Quaternion.LookRotation(d) : Quaternion.identity, transform);
        v.Kind = prefab;
        Folk.Add(v);
        if (!Quiet) PlayerGathering.Effect(Dust, at + Vector3.up * 0.4f, 0.6f);
        v.Gesture(Villager.Wave);
        return v;
    }

    // ---- Köylüler ----

    IEnumerator Live(TradePlan.Resident r)
    {
        WalkPaths.Nearest(r.work, 3, out Vector3 work);
        WalkPaths.Nearest(r.stroll, 3, out Vector3 stroll);
        Villager v = Arrive(r.villager, work);
        yield return new WaitForSeconds(2.5f);
        while (true)
        {
            yield return v.Go(work);
            yield return v.Face(work + Quaternion.Euler(0, r.yaw, 0) * Vector3.forward * 2);
            v.Work(true);
            for (float t = UnityEngine.Random.Range(9f, 16f); t > 0 && !VillageNeeds.Waiting(r.villager); t -= Time.deltaTime) yield return null;
            v.Work(false);
            yield return v.Go(stroll);
            float until = Time.time + UnityEngine.Random.Range(4f, 8f);
            bool waved = false;
            while (Time.time < until)
            {
                if ((player.transform.position - v.transform.position).sqrMagnitude < 16)
                {
                    v.Glance(player.transform.position);
                    if (!waved) { waved = true; v.Gesture(Villager.Wave); }
                }
                yield return null;
            }
            // İstediği gelmezse işi bırakır, gözü yolda bekler
            for (float wave = 0; VillageNeeds.Waiting(r.villager); wave -= Time.deltaTime)
            {
                if ((player.transform.position - v.transform.position).sqrMagnitude < 49) v.Glance(player.transform.position);
                if (wave <= 0) { wave = 7; v.Gesture(Villager.Wave); }
                yield return null;
            }
        }
    }

    /// <summary>Tüccar, oyuncunun trenle geldiği iskeleye yürür.</summary>
    IEnumerator Trading()
    {
        yield return new WaitForSeconds(2.5f);
        TradeLine at = null;
        while (true)
        {
            TradeLine want = lines.Find(l => l.Train && l.Train.Passenger && !l.Train.AtTrade)
                ?? lines.Find(l => l.Train && l.Train.AtTrade && l.Train.Loaded > 0 && !l.Hired) ?? at ?? lines.Find(l => l.RailsReady);
            if (want && want != at)
            {
                at = want;
                yield return Trader.Go(at.TraderPost);
            }
            if ((player.transform.position - Trader.transform.position).sqrMagnitude < 36) Trader.Glance(player.transform.position);
            yield return null;
        }
    }

    IEnumerator Ships()
    {
        UI.Toast("Ticaret gemileri gelmeye başladı!");
        for (int i = 0; ; i++)
        {
            TradeShip ship = Instantiate(Plan.ships[i % Plan.ships.Length], transform);
            yield return ship.Visit(Plan.dock, Plan.dockYaw);
            yield return new WaitForSeconds(Plan.shipEvery);
        }
    }

    // ---- Satış ----

    public void Sell(CarryItem item, Vector3 to, bool byPlayer)
    {
        int price = Price(item);
        Coins += price;
        Earned += price;
        item.Vanish(to + Vector3.up * 0.6f);
        if (byPlayer) { Trader.Gesture(Villager.Talk); UI.Pop("+" + price, Trader.Head); }
        int level = Reached();
        if (level == Level) return;
        Level = level;
        TradeLine open = lines.Find(l => l.Plan.hireLevel == level);
        UI.Toast("Seviye " + level + "!" + (open ? "\n" + open.Plan.title + " hattına işçi tutabilirsin." : ""));
        if (Trader) Trader.Gesture(Villager.Cheer);
    }

    /// <summary>Tezgâhlar boşken tüccar daha az verir.</summary>
    static int Price(CarryItem item) => VillageNeeds.Suffers(NeedBook.Effect.Market) ? Mathf.Max(1, Mathf.RoundToInt(item.price * 0.6f)) : item.price;

    /// <summary>Satış dışında kazanılan altın; köy seviyesini artırmaz.</summary>
    public void Reward(int coins, Vector3 at)
    {
        Coins += coins;
        UI.Pop("+" + coins, at);
    }

    /// <summary>İşçi ücreti gibi harcamalar.</summary>
    public void Pay(int coins) => Coins = Mathf.Max(0, Coins - coins);

    int Reached()
    {
        int level = 1;
        while (level < Plan.levels.Length && Earned >= Plan.levels[level]) level++;
        return level;
    }

    // ---- Kayıt ----

    public void Store(SaveData.TradePart d)
    {
        d.saved = d.wrecks = true;
        d.coins = Coins;
        d.earned = Earned;
        foreach (TradeLine l in lines)
        {
            SaveData.Line s = d.lines.Find(x => x.route == l.Plan.route);
            if (s == null) d.lines.Add(s = new SaveData.Line { route = l.Plan.route });
            l.Store(s);
        }
    }

    public void Restore(SaveData.TradePart d)
    {
        Quiet = true;
        Coins = d.coins;
        Earned = d.earned;
        Level = Reached();
        foreach (TradeLine l in lines)
        {
            SaveData.Line s = d.lines.Find(x => x.route == l.Plan.route);
            if (s != null) l.Restore(s, d.wrecks);
        }
    }

    public bool CanHire(TradeLine l) => !VillageNeeds.Low && l.Train && !l.Hired && Level >= l.Plan.hireLevel && Coins >= l.Plan.hireCost;

    public void Hire(TradeLine l)
    {
        if (!CanHire(l)) return;
        Coins -= l.Plan.hireCost;
        l.Hire();
        UI.Toast(l.Plan.title + " hattında artık bir işçi çalışıyor.");
    }

    // ---- Oyuncunun yapabilecekleri ----

    public Sprite WrenchIcon => VillageJobs.Instance && VillageJobs.Instance.Book.wrenchIcon ? VillageJobs.Instance.Book.wrenchIcon : Plan.train;

    void Mend(IWrenchJob w)
    {
        if (VillageJobs.Has(JobBook.Gift.Wrench)) body.workState.Repair(w);
        else UI.Toast("Cıvataları elle sıkılmıyor.\nBuna sağlam bir İngiliz anahtarı lazım.");
    }

    /// <summary>Oyuncunun yanındaki en yakın iş; yoksa false.</summary>
    public bool Find(Vector3 from, CarryItem carried, out Deal deal)
    {
        Deal best = new Deal { distance = float.MaxValue };
        void Offer(Vector3 spot, float range, Vector3 at, Sprite icon, Action act)
        {
            Vector3 d = spot - from;
            d.y = 0;
            if (d.magnitude <= range && d.magnitude < best.distance) best = new Deal { at = at, icon = icon, distance = d.magnitude, act = act };
        }

        bool good = carried && carried.type == CollectibleType.Trade;
        if (Trader && (good || !carried) && !UI.Open)
            Offer(Trader.transform.position, 1.7f, Trader.Head + Vector3.up * 0.25f, good ? look.dropIcon : Plan.coin, () =>
            {
                if (good) Sell(player.TakeCarried(), Trader.transform.position, true);
                else { Trader.Gesture(Villager.Talk); UI.ShowOffers(); }
            });
        if (!carried)
            foreach (TradeLine l in lines)
            {
                if (!l.Wreck || !l.Wreck.Broken) continue;
                TrainWreck w = l.Wreck;
                w.Distance(from, out Vector3 edge);
                Offer(edge, 1.3f, w.Part.position + Vector3.up * 1.6f, WrenchIcon, () => Mend(w));
            }
        foreach (TradeLine l in lines)
        {
            Train t = l.Train;
            if (!t || t.Moving || t.Passenger) continue;
            TradeLine line = l;
            if (good)
            {
                if (t.AtHome && t.HasRoom) Offer(l.HomeStand, 1.7f, t.Wagon.position + Vector3.up * 1.2f, look.dropIcon, () => { lastUsed = line; t.Load(player.TakeCarried()); });
                continue;
            }
            Vector3 cab = t.Loco.position + Vector3.up * 1.5f;
            if (t.Due)
            {
                t.Distance(from, out Vector3 side);
                side.y = from.y;
                // Başında bekleyen işçiyle konuşmanın önüne geçsin
                if (!carried && (side - from).magnitude < 1.3f) Offer(from, 1, cab, WrenchIcon, () => { lastUsed = line; Mend(t); });
                continue;
            }
            // Yük varken önce boşaltılsın
            if (t.AtHome || t.AtTrade && (l.Hired || t.Loaded == 0))
                Offer(t.AtHome ? l.HomeStand : l.TradeStand, 1.4f, cab, Plan.train, () => { lastUsed = line; line.Ride(body); });
        }
        // Tren öbür uçtaysa çağır
        TradeLine call = null;
        foreach (TradeLine l in lines)
            if (l.Train && !l.Train.Moving && !l.Hired && !l.Train.Passenger && !carried)
            {
                Vector3 away = (l.Train.AtHome ? l.TradeStand : l.HomeStand) - from;
                away.y = 0;
                // Peron doluyken (iskeleyi dört hat paylaşır) başka tren çağrılmaz
                Vector3 stop = l.Train.Stop(l.Train.AtHome);
                bool taken = lines.Exists(o => o.Train && o != l && (o.Train.Wagon.position - stop).sqrMagnitude < 9);
                if (!taken && away.magnitude < 1.5f && (!call || l == lastUsed)) call = l;
            }
        if (call)
        {
            bool toTrade = call.Train.AtHome;
            Offer(toTrade ? call.TradeStand : call.HomeStand, 1.5f, call.Train.Stop(toTrade) + Vector3.up * 1.2f, Plan.train, () =>
            {
                if (call.Train.Due) { UI.Toast(call.Plan.title + " treni istasyonda bakım bekliyor."); return; }
                call.Train.Send(toTrade);
                UI.Toast(call.Plan.title + " treni geliyor.");
            });
        }
        deal = best;
        return best.act != null;
    }
}
