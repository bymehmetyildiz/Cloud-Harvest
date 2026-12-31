using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bir WagonRoute üzerinde gidip gelen lokomotif ve yük vagonu. Vagon önde (ticaret yönünde), lokomotif iter.
/// Birden çok hattın paylaştığı ray bölümüne aynı anda tek tren girer; diğeri makasın önünde bekler.
/// </summary>
public class Train : MonoBehaviour, IWrenchJob
{
    const float Home = 1, Link = 2.05f, Nose = 0.85f, Accel = 2.6f, WheelRadius = 0.17f;
    static readonly Vector3 PlayerSeat = new Vector3(0, 0.33f, 0.62f), PorterSeat = new Vector3(0, 0.33f, 0.08f);

    /// <summary>Hattın kalkış yerinde lokomotifin ya da vagonun raydaki duruşu.</summary>
    public static void HomePose(WagonRoute route, bool wagon, out Vector3 at, out Quaternion turn)
    {
        var list = new List<Vector3>();
        route.GetPoints(list);
        float d = Home + (wagon ? Link : 0);
        Vector3 a = Along(list, d - 0.5f), b = Along(list, d + 0.5f);
        at = (a + b) / 2;
        turn = Quaternion.LookRotation(b - a);
    }

    static Vector3 Along(List<Vector3> line, float d)
    {
        int i = 1;
        for (float seg; i < line.Count - 1 && (seg = Vector3.Distance(line[i - 1], line[i])) < d; i++) d -= seg;
        return Vector3.LerpUnclamped(line[i - 1], line[i], d / Vector3.Distance(line[i - 1], line[i]));
    }

    static readonly List<Train> all = new List<Train>();
    static Train trunk;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { all.Clear(); trunk = null; }

    public readonly CarryItem[] cargo = new CarryItem[6];

    public Transform Loco { get; private set; }
    public Transform Wagon { get; private set; }
    public bool Moving => goal != s;
    public bool AtHome => s == home;
    public bool AtTrade => s == end;
    public bool Waiting { get; private set; }
    public Player Passenger { get; private set; }
    /// <summary>Paylaşılan rayda bizi bekleyen tren var mı?</summary>
    public bool Blocking => trunk == this && all.Exists(t => t.Waiting);

    /// <summary>Bakım barı: seferlerle dolar, anahtarla boşalır (0-1).</summary>
    public float Wear { get; private set; }
    /// <summary>Bar doldu: tren istasyonundan kalkmaz.</summary>
    public bool Due { get; private set; }
    public System.Action<bool> CareChanged;

    const int CareTurns = 6;
    static readonly Color Sooty = new Color(0.24f, 0.23f, 0.26f);

    bool IWrenchJob.Broken => Due;
    public Vector3 Heart => Loco.position;
    public float Distance(Vector3 from, out Vector3 edge) => TrainWreck.Edge(from, Loco, Wagon, out edge);

    public void Turn()
    {
        if (!Due) return;
        jolt = 1;
        Wear = Mathf.Max(0, Wear - 1f / CareTurns);
        if (Wear > 0.01f) return;
        Wear = 0;
        Due = false;
        CareChanged?.Invoke(false);
    }

    public void SetWear(float wear, bool due)
    {
        Wear = Mathf.Clamp01(wear);
        Due = due;
    }

    /// <summary>Bir yön tamamlandı. Yolda kalmasın diye tren yalnızca kendi istasyonunda bakıma durur.</summary>
    void Tire()
    {
        if (!VillageJobs.Has(JobBook.Gift.Wrench)) return; // anahtarı olmayandan bakım istenmez
        Wear = Mathf.Min(1, Wear + 0.5f / careTrips);
        if (Due || Wear < 0.999f || !AtHome) return;
        Wear = 1;
        Due = true;
        CareChanged?.Invoke(true);
    }

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    MaterialPropertyBlock soot;
    ParticleSystemRenderer puffs;
    int careTrips;
    float jolt;

    Vector3[] points;
    float[] along;
    float s, v, goal, home, end, join = float.MaxValue, top;
    readonly List<Transform> wheels = new List<Transform>();
    BoxCollider[] boxes;
    ParticleSystem smoke;

    public static Train Create(WagonRoute route, TradePlan plan, float endGap)
    {
        var t = new GameObject("Train " + route.name).AddComponent<Train>();
        t.Loco = Instantiate(plan.loco, t.transform).transform;
        t.Wagon = Instantiate(plan.wagon, t.transform).transform;
        t.top = plan.trainSpeed;
        t.careTrips = Mathf.Max(1, plan.careTrips);
        var list = new List<Vector3>();
        route.GetPoints(list);
        t.points = list.ToArray();
        t.along = new float[t.points.Length];
        for (int i = 1; i < t.points.Length; i++) t.along[i] = t.along[i - 1] + Vector3.Distance(t.points[i - 1], t.points[i]);
        t.home = t.s = t.goal = Home;
        t.end = t.along[t.points.Length - 1] - endGap - Link;
        t.FindJoin(route);
        foreach (Transform w in t.GetComponentsInChildren<Transform>()) if (w.name == "Wheel") t.wheels.Add(w);
        t.boxes = t.GetComponentsInChildren<BoxCollider>();
        t.smoke = t.GetComponentInChildren<ParticleSystem>();
        if (t.smoke) t.puffs = t.smoke.GetComponent<ParticleSystemRenderer>();
        t.Place();
        all.Add(t);
        return t;
    }

    void OnDestroy()
    {
        all.Remove(this);
        if (trunk == this) trunk = null;
    }

    /// <summary>Başka bir hattın rayına ilk kez yan yana sığmayacak kadar yaklaştığı yer.</summary>
    void FindJoin(WagonRoute mine)
    {
        const float Clear = 1.5f;
        var other = new List<Vector3>();
        foreach (WagonRoute r in FindObjectsByType<WagonRoute>(FindObjectsSortMode.None))
        {
            if (r == mine) continue;
            r.GetPoints(other);
            for (float d = 0; d < Mathf.Min(join, end); d += 0.25f)
            {
                Vector3 p = At(d);
                for (int i = 1; i < other.Count; i++)
                {
                    Vector3 a = other[i - 1], ab = other[i] - a;
                    Vector3 near = a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                    if ((near - p).sqrMagnitude < Clear * Clear) { join = d; break; }
                }
            }
        }
    }

    Vector3 At(float d)
    {
        int i = 1;
        while (i < points.Length - 1 && along[i] < d) i++;
        return Vector3.LerpUnclamped(points[i - 1], points[i], (d - along[i - 1]) / (along[i] - along[i - 1]));
    }

    void Set(Transform car, float d)
    {
        Vector3 a = At(d - 0.5f), b = At(d + 0.5f);
        car.SetPositionAndRotation((a + b) / 2, Quaternion.LookRotation(b - a));
    }

    void Place()
    {
        Set(Loco, s);
        Set(Wagon, s + Link);
        if (Passenger) Passenger.transform.SetPositionAndRotation(Loco.TransformPoint(PlayerSeat), Loco.rotation);
    }

    /// <summary>Vagonun kalkış ya da varış yerindeki ortası.</summary>
    public Vector3 Stop(bool trade) => At((trade ? end : home) + Link);

    /// <summary>Trenin durduğu yerlere bu kadar yakın mı?</summary>
    public bool OnTrack(Vector3 p, float range)
    {
        foreach (float from in new[] { home, end })
            for (float d = from - 0.95f; d <= from + Link + Nose; d += 0.4f)
            {
                Vector3 q = At(d) - p;
                if (q.x * q.x + q.z * q.z < range * range) return true;
            }
        return false;
    }

    // ---- Yolculuk ----

    public void Send(bool toTrade)
    {
        if (Moving || Due) return;
        goal = toTrade ? end : home;
        foreach (CarryItem c in cargo) if (c) c.Offer(false);
    }

    void Update()
    {
        bool moving = Moving;
        foreach (BoxCollider b in boxes) b.enabled = !moving;
        if (smoke)
        {
            ParticleSystem.EmissionModule e = smoke.emission;
            e.rateOverTime = moving ? 7 : Due ? 3.5f : 0.8f;
            soot ??= new MaterialPropertyBlock();
            soot.SetColor(BaseColor, Color.Lerp(Color.white, Sooty, Due ? 1 : (Wear - 0.6f) * 1.5f));
            puffs.SetPropertyBlock(soot);
        }
        if (jolt > 0)
        {
            jolt = Mathf.MoveTowards(jolt, 0, Time.deltaTime * 3);
            Set(Loco, s);
            Loco.rotation *= Quaternion.Euler(0, 0, 3 * jolt * Mathf.Sin(Time.time * 45));
        }
        if (!moving) { v = 0; Waiting = false; return; }

        float stop = goal;
        if (goal > s && join < end && trunk != this)
        {
            bool near = s + Link + Nose > join - 9;
            bool passengerFirst = !Passenger && all.Exists(t => t != this && t.Waiting && t.Passenger);
            if (near && !trunk && !passengerFirst) trunk = this;
            else stop = Mathf.Min(goal, join - Link - Nose - 0.6f);
        }
        float left = Mathf.Abs(stop - s);
        v = Mathf.Min(v + Accel * Time.deltaTime, top * (VillageNeeds.Suffers(NeedBook.Effect.Forge) ? 0.55f : 1), Mathf.Sqrt(2 * Accel * left) + 0.02f);
        float step = Mathf.Min(left, v * Time.deltaTime), dir = Mathf.Sign(stop - s);
        s = step >= left ? stop : s + dir * step;
        Waiting = s == stop && stop != goal;
        if (goal < s && trunk == this && s + Link + Nose < join - 0.3f || s == home && trunk == this) trunk = null;
        foreach (Transform w in wheels) w.Rotate(dir * step / WheelRadius * Mathf.Rad2Deg, 0, 0, Space.Self);
        Place();
        if (!Moving) Tire();
    }

    public void Board(Player player)
    {
        Passenger = player;
        player.stateMachine.ChangeState(player.rideState);
        Place();
    }

    public void Leave(Vector3 spot)
    {
        Player p = Passenger;
        Passenger = null;
        p.transform.position = spot + Vector3.up * 0.05f;
        Physics.SyncTransforms();
        p.stateMachine.ChangeState(p.idleState);
    }

    public void Seat(Villager worker) => worker.Ride(Loco, PorterSeat);

    // ---- Yük ----

    public int Loaded { get { int n = 0; foreach (CarryItem c in cargo) if (c) n++; return n; } }
    public bool HasRoom => Loaded < cargo.Length;

    public void Load(CarryItem item)
    {
        int i = System.Array.FindIndex(cargo, c => !c);
        cargo[i] = item;
        item.Taken = () => cargo[i] = null;
        item.Toss(Wagon, new Vector3(i % 2 == 0 ? -0.215f : 0.215f, 0.33f, 0.52f - i / 2 * 0.52f), false);
    }

    /// <summary>Vagondaki mallar elle alınabilir olsun.</summary>
    public void Open() { foreach (CarryItem c in cargo) if (c) c.Offer(true); }
}
