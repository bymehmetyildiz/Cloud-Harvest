using System.Collections;
using UnityEngine;

/// <summary>Bir ticaret hattı: üretici, biriken mallar, tren ve tutulursa taşıyıcı işçi.</summary>
public class TradeLine : MonoBehaviour
{
    const int AlertAt = 3;

    public TradePlan.Line Plan { get; private set; }
    public Train Train { get; private set; }
    public bool Producing { get; private set; }
    public bool Hired { get; private set; }
    public Vector3 PileAt { get; private set; }
    /// <summary>Oyuncunun yükleme ve inme yerleri.</summary>
    public Vector3 HomeStand { get; private set; }
    public Vector3 TradeStand { get; private set; }
    public Vector3 TraderPost { get; private set; }
    public Villager Producer { get; private set; }
    public Villager Porter { get; private set; }

    /// <summary>Adada baskın var: köylü saklanır, üretim ve taşıma durur.</summary>
    public bool Raided
    {
        get => raided;
        set
        {
            raided = value;
            if (value && Producer) Producer.Halt();
        }
    }
    bool raided;
    /// <summary>Üreticinin yürüyerek varabildiği yer mi?</summary>
    public bool Reach(Vector3 p) => reach(p);

    TradeSystem trade;
    WagonRoute route;
    readonly CarryItem[] pile = new CarryItem[6];
    readonly Vector3[] slots = new Vector3[6];
    Vector3 pileStand, work, depot;
    System.Func<Vector3, bool> reach;
    float lonely;

    public int Piled { get { int n = 0; foreach (CarryItem c in pile) if (c) n++; return n; } }
    public bool RailsReady { get; private set; }
    /// <summary>Raydan çıkmış tren; tamir edilip kalkınca null.</summary>
    public TrainWreck Wreck { get; private set; }
    public bool RailsFixed => System.Array.TrueForAll(Plan.rails, TradeSystem.Fixed);
    /// <summary>Trenin önündeki engel; yoksa boş.</summary>
    public string Blocked => !RailsFixed ? "Önce demiryolunu tamir et" : "Tren raydan çıkmış";
    /// <summary>Mal birikti, gelip alınması gerekiyor.</summary>
    public bool Alert => Producing && !Raided && !Hired && Piled >= AlertAt;

    public static TradeLine Create(TradePlan.Line plan, TradeSystem trade)
    {
        GameObject r = RepairPlan.Find(plan.route);
        if (!r || !r.TryGetComponent(out WagonRoute route)) { Debug.LogWarning($"TradePlan: sahnede '{plan.route}' yok, '{plan.title}' hattı kapalı."); return null; }
        var line = new GameObject("Line " + plan.title).AddComponent<TradeLine>();
        line.transform.SetParent(trade.transform);
        line.Plan = plan;
        line.trade = trade;
        line.route = route;
        // Sahnede bozuk treni olmayan hattın treni baştan sağlamdır
        line.Wreck = System.Array.Find(FindObjectsByType<TrainWreck>(FindObjectsSortMode.None), w => w.route == plan.route);
        if (line.Wreck) line.Wreck.Begin(route);
        if (line.Wreck) line.HideOld();
        if (line.Wreck) line.savedWear = 0.5f; // fırtınadan yorgun çıktı, ilk bakımı erken ister
        return line;
    }

    /// <summary>Tamir edilen yapılara göre üreticiyi ve treni getirir. TradeSystem ara sıra çağırır.</summary>
    public void Check()
    {
        if (!Train && RailsFixed && (!Wreck || Wreck.Ready)) StartRailway();
        else if (!Train && Wreck && Wreck.Ready && !toldRails) { toldRails = true; if (!trade.Quiet) trade.UI.Toast(Plan.title + " treni raya oturdu!\nSıra demiryolunda."); }
        if (!Producing && TradeSystem.Fixed(Plan.arriveAfter) && Skeleton.Safe(Plan.arriveAfter)) StartProducer();
    }

    bool toldRails;

    /// <summary>Tarla istasyonunda süs olarak duran eski vagonun yerini tren alır.</summary>
    void HideOld()
    {
        Transform old = route.transform.parent.Find("Station/Wagon_01");
        if (old) old.gameObject.SetActive(false);
    }

    void StartRailway()
    {
        HideOld();
        if (Wreck) { Wreck.gameObject.SetActive(false); Wreck = null; }
        Train = Train.Create(route, trade.Plan, Plan.endGap);
        Train.SetWear(savedWear, savedDue);
        Train.CareChanged = OnCare;
        Physics.SyncTransforms();
        FindPile();
        HomeStand = StandBy(Train.Stop(false), PileAt, reach);
        WalkPaths.CloseRails(route);
        CareStand = StandAtLoco();
        TradeStand = StandBy(Train.Stop(true), trade.Center, trade.Reach);
        WalkPaths.Nearest(TradeStand + (trade.Center - TradeStand).normalized * 2.6f, 3, out Vector3 post, p => trade.Reach(p) && !Train.OnTrack(p, 1.1f) && Far(p, TradeStand, 2.2f));
        TraderPost = post;
        WalkPaths.Nearest(TradeStand + (trade.Center - TradeStand).normalized * 3.2f, 3, out depot, p => trade.Reach(p) && !Train.OnTrack(p, 1.1f));
        RailsReady = true;
        for (int i = 0; i < Mathf.Min(savedLoad, Train.cargo.Length); i++) Train.Load(Instantiate(Plan.good, Train.Wagon.position + Vector3.up * 0.4f, Quaternion.identity));
        savedLoad = 0;
        if (trade.Quiet) return;
        PlayerGathering.Effect(trade.Dust, Train.Wagon.position + Vector3.up * 0.4f, 0.8f);
        trade.UI.Toast(Plan.title + " treni hazır!");
    }

    /// <summary>Bakım ustası lokomotifin başında burada durur.</summary>
    public Vector3 CareStand { get; private set; }

    /// <summary>Lokomotifin peron tarafı; orada bekleyen taşıyıcıya da yer kalır.</summary>
    Vector3 StandAtLoco()
    {
        Train.HomePose(route, false, out Vector3 loco, out _);
        Vector3 side = HomeStand - Train.Stop(false);
        side.y = 0;
        Vector3 wish = new Vector3(loco.x, HomeStand.y, loco.z) + side.normalized;
        return WalkPaths.Nearest(wish, 3, out Vector3 spot, p => reach(p) && !Train.OnTrack(p, 0.85f) && Far(p, HomeStand, 1)) ? spot : HomeStand;
    }

    void OnCare(bool due)
    {
        VillageHelpers helpers = VillageHelpers.Instance;
        if (TrainKeeper.Minds(this)) return; // usta ilgileniyor, oyuncuya haber gerekmez
        if (!due && helpers) helpers.Cared();
        trade.UI.Toast(Plan.title + (due ? " treni tekliyor.\nBakım zamanı geldi!" : " treni yine tıkır tıkır!"));
    }

    static bool Far(Vector3 a, Vector3 b, float d) => (a - b).sqrMagnitude > d * d;

    /// <summary>Vagonun yanında, tercihen toward tarafında durulacak yer.</summary>
    Vector3 StandBy(Vector3 wagon, Vector3 toward, System.Func<Vector3, bool> reachable)
    {
        Vector3 d = toward - wagon;
        d.y = 0;
        WalkPaths.Nearest(wagon + d.normalized * Mathf.Min(1.1f, d.magnitude), 6, out Vector3 spot, p => reachable(p) && !Train.OnTrack(p, 0.85f));
        return spot;
    }

    // ---- Üretici ----

    void StartProducer()
    {
        Producing = true;
        FindPile();
        for (int i = 0; i < Mathf.Min(savedPile, pile.Length); i++) Stack(Instantiate(Plan.good, slots[i], Quaternion.identity), i);
        savedPile = 0;
        Producer = trade.Arrive(Plan.producer, pileStand);
        StartCoroutine(Produce());
    }

    /// <summary>3x2 kasanın sığdığı, önünde durulabilen en yakın boşluk.</summary>
    void FindPile()
    {
        if (reach != null) return;
        WalkPaths.Nearest(Plan.work, 3, out work);
        reach = WalkPaths.Reach(work, 22);
        var track = new Vector3[12];
        for (int i = 0; i < track.Length; i++) track[i] = route.Evaluate(i / route.Length);
        PileAt = Plan.pile;
        bool Fits(Vector3 c)
        {
            for (int i = 0; i < 6; i++)
            {
                slots[i] = c + new Vector3((i % 3 - 1) * 0.5f, 0, (i / 3 - 0.5f) * 0.5f);
                if (!WalkPaths.CanStand(slots[i], out slots[i])) return false;
            }
            foreach (Vector3 p in track) if (!Far(new Vector3(p.x, c.y, p.z), c, 1.9f)) return false;
            return WalkPaths.CanStand(c + Vector3.back * 0.85f, out pileStand) && reach(pileStand);
        }
        if (WalkPaths.Nearest(Plan.pile, 4, out Vector3 at, Fits)) PileAt = at;
        else Debug.LogWarning($"TradePlan: '{Plan.title}' için mal yığacak boş yer bulunamadı ({Plan.pile}).");
        Fits(PileAt);
    }

    void Stack(CarryItem item, int i)
    {
        pile[i] = item;
        item.Taken = () => pile[i] = null;
        item.Toss(null, slots[i], true);
    }

    // ---- Kayıt ----

    int savedPile, savedLoad;
    float savedWear;
    bool savedDue;

    public void Store(SaveData.Line d)
    {
        d.hired = Hired;
        d.wear = Train ? Train.Wear : savedWear;
        d.due = Train ? Train.Due : savedDue;
        d.turns = Train ? TrainWreck.Turns : Wreck ? Wreck.Done : 0;
        // Kurulmamış hattın kayıttaki malı kaybolmasın; işçinin elindeki kasa da vagona sayılır
        d.piled = Producing ? Piled : savedPile;
        d.loaded = Train ? Train.Loaded + (Porter && Porter.Carried ? 1 : 0) : savedLoad;
    }

    /// <summary>Üretici ve tren gelince mallar yerine konur.</summary>
    public void Restore(SaveData.Line d, bool wrecks)
    {
        savedPile = d.piled;
        savedLoad = d.loaded;
        savedWear = d.wear;
        savedDue = d.due;
        // Trenler hep sağlamken yazılmış kayıtta çalışan hattın treni bozulmaz
        if (Wreck) Wreck.Restore(wrecks ? d.turns : RailsFixed ? TrainWreck.Turns : 0);
        if (d.hired) Hire();
    }

    int FreeSlot => System.Array.FindIndex(pile, c => !c);

    /// <summary>Elindekini yığına bırakır, iskeletlerden uzağa kaçar ve ada temizlenene kadar yardım çağırır.</summary>
    IEnumerator Hide()
    {
        if (Producer.Carried)
        {
            CarryItem item = Producer.Release();
            int i = FreeSlot;
            if (i >= 0) Stack(item, i); else item.Vanish(PileAt);
        }
        Vector3 away = Producer.transform.position;
        for (float far = 11; far > 5; far -= 1.5f)
        {
            // Yığından uzakta, kendine en yakın durulacak yer
            float best = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                Vector3 p = PileAt + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * far;
                float d = (p - Producer.transform.position).sqrMagnitude;
                if (d >= best || !reach(p) || !Villager.Allowed(p) || !WalkPaths.CanStand(p, out Vector3 free)) continue;
                best = d;
                away = free;
            }
            if (best < float.MaxValue) break;
        }
        yield return Producer.Go(away, 2.2f);
        for (float wave = 0; Raided; wave -= Time.deltaTime)
        {
            Producer.Glance(Villager.Player && !Far(Villager.Player.position, Producer.transform.position, 9) ? Villager.Player.position : PileAt);
            if (wave <= 0) { wave = 4; Producer.Gesture(Villager.Wave); }
            yield return null;
        }
        yield return new WaitForSeconds(1.5f); // sevinsin
    }

    IEnumerator Produce()
    {
        yield return new WaitForSeconds(2.5f); // el sallasın
        float wave = 0;
        bool told = false;
        while (true)
        {
            if (Raided) yield return Hide();
            // Çiftçi, ilk tarla ekilip sulanana kadar ya da ekin susuz kaldıkça tarlanın başında bekler
            while (!Raided && VillageJobs.Instance && !VillageJobs.Instance.Ready(Plan.route))
            {
                yield return Producer.Go(work);
                if (Villager.Player && !Far(Villager.Player.position, Producer.transform.position, 5)) Producer.Glance(Villager.Player.position);
                yield return null;
            }
            if (FreeSlot < 0)
            {
                // Yer kalmadı: yığının başında bekler, oyuncuyu çağırır
                yield return Producer.Go(pileStand);
                while (FreeSlot < 0 && !Raided)
                {
                    if (Villager.Player && !Far(Villager.Player.position, Producer.transform.position, 7)) Producer.Glance(Villager.Player.position);
                    if (Time.time > wave) { wave = Time.time + 7; Producer.Gesture(Villager.Wave); }
                    yield return null;
                }
            }
            if (Raided) continue;
            yield return Producer.Go(work);
            if (Raided) continue;
            yield return Producer.Face(Plan.work + (Plan.work - PileAt).normalized * 3);
            Producer.Work(true);
            for (float t = Plan.seconds / (1 + 0.15f * (trade.Level - 1)) / (VillageJobs.Instance ? VillageJobs.Instance.Pace(Plan.route) : 1); t > 0 && !Raided; t -= Time.deltaTime) yield return null;
            Producer.Work(false);
            if (Raided) continue;
            yield return new WaitForSeconds(0.3f);
            CarryItem item = Instantiate(Plan.good, Producer.transform.position + Producer.transform.forward * 0.4f, Producer.transform.rotation);
            PlayerGathering.Effect(trade.Dust, item.transform.position + Vector3.up * 0.2f, 0.3f);
            Producer.Lift(item);
            yield return new WaitForSeconds(0.4f);
            if (Raided) continue;
            yield return Producer.Go(pileStand);
            if (Raided) continue;
            yield return Producer.Face(PileAt);
            int i = FreeSlot;
            if (i < 0) i = 0; // olmaz: yığına yalnızca üretici koyar
            Producer.Release();
            Stack(item, i);
            yield return new WaitForSeconds(0.5f);
            if (Alert && !told)
            {
                told = true;
                trade.UI.Toast(Plan.alert + (RailsReady ? "" : !RailsFixed ? "\nTaşımak için önce demiryolunu tamir et." : "\nTaşımak için treni çalıştırmak gerek."));
            }
            if (!Alert) told = false;
        }
    }

    // ---- Oyuncunun yolculuğu ----

    public void Ride(Player player)
    {
        Train.Board(player);
        if (!Hired) Train.Send(Train.AtHome);
    }

    void Update()
    {
        if (!Train || Train.Moving) return;
        if (Train.Passenger)
        {
            bool arrived = Train.AtTrade != boardedAtTrade;
            // İşçinin kalkmasını beklerken yürümek isterse iner
            if (arrived || Hired && Train.Passenger.IsMoving())
            {
                Vector3 look = Train.AtTrade ? TraderPost : PileAt;
                Player p = Train.Passenger;
                Train.Leave(Train.AtTrade ? TradeStand : HomeStand);
                p.transform.rotation = Quaternion.LookRotation(Vector3.Scale(look - p.transform.position, new Vector3(1, 0, 1)) + Vector3.forward * 0.001f);
            }
        }
        else boardedAtTrade = Train.AtTrade;
        if (Train.AtTrade && !opened) { opened = true; if (!Hired) Train.Open(); }
        if (Train.AtHome) opened = false;

        // Oyuncu treni iskelede bırakıp gittiyse tren istasyonuna döner
        if (Train.AtTrade && !Hired && !Train.Passenger)
        {
            bool alone = !Villager.Player || Far(Villager.Player.position, TradeStand, 9);
            lonely = alone || Train.Blocking && Train.Loaded == 0 ? lonely + Time.deltaTime : 0;
            if (lonely > 8) { lonely = 0; Train.Send(false); }
        }
        else lonely = 0;
    }

    bool boardedAtTrade, opened;

    // ---- İşçi ----

    public void Hire()
    {
        Hired = true;
        StartCoroutine(Haul());
    }

    IEnumerator Haul()
    {
        float sulk = 0;
        while (!Train) yield return null;
        if (Train.AtTrade) Train.Send(false);
        Porter = trade.Arrive(trade.Plan.porter, HomeStand);
        while (Train.Moving || !Train.AtHome) yield return null;
        yield return new WaitForSeconds(2);
        while (true)
        {
            // Yükle: vagon dolana ya da yolcu binene kadar
            float idle = 0;
            while (Train.HasRoom && !(Train.Passenger && Porter.Carried == null))
            {
                if (VillageNeeds.Low || Raided) // mutsuz köyde ve baskında yük taşımaz
                {
                    if (Time.time > sulk) { sulk = Time.time + 9; Porter.Gesture(Villager.Wave); }
                    yield return null;
                    continue;
                }
                int i = System.Array.FindIndex(pile, c => c && c.Ready);
                if (i < 0)
                {
                    idle += Time.deltaTime;
                    if (Train.Loaded >= 3 && idle > 6) break;
                    yield return null;
                    continue;
                }
                idle = 0;
                yield return Porter.Go(pileStand);
                yield return Porter.Face(slots[i]);
                if (!pile[i] || !pile[i].Ready) continue; // oyuncu önce davrandı
                Porter.Lift(pile[i]);
                yield return new WaitForSeconds(0.35f);
                yield return Porter.Go(HomeStand);
                yield return Porter.Face(Train.Wagon.position);
                if (Train.HasRoom) Train.Load(Porter.Release());
                else trade.Sell(Porter.Release(), HomeStand, false); // vagonu bu sırada oyuncu doldurduysa
                yield return new WaitForSeconds(0.3f);
            }
            yield return Porter.Go(HomeStand);
            // Bakım isteyen trenle yola çıkmaz, başında bekler
            while (Train.Due || Raided)
            {
                if (Villager.Player && !Far(Villager.Player.position, Porter.transform.position, 7)) Porter.Glance(Villager.Player.position);
                if (Time.time > sulk) { sulk = Time.time + 9; Porter.Gesture(Villager.Wave); }
                yield return null;
            }
            Train.Seat(Porter);
            yield return new WaitForSeconds(0.6f);
            Train.Send(true);
            while (Train.Moving) yield return null;
            Alight(TradeStand);
            for (int i = 0; i < Train.cargo.Length; i++)
            {
                if (!Train.cargo[i]) continue;
                yield return Porter.Go(TradeStand);
                yield return Porter.Face(Train.Wagon.position);
                if (!Train.cargo[i]) continue;
                Porter.Lift(Train.cargo[i]);
                yield return new WaitForSeconds(0.35f);
                yield return Porter.Go(depot);
                trade.Sell(Porter.Release(), depot + Porter.transform.forward * 0.5f, false);
            }
            yield return Porter.Go(TradeStand);
            Train.Seat(Porter);
            yield return new WaitForSeconds(0.6f);
            Train.Send(false);
            while (Train.Moving) yield return null;
            Alight(HomeStand);
        }
    }

    void Alight(Vector3 spot)
    {
        Porter.Ride(null, default);
        Porter.transform.position = spot;
    }
}
