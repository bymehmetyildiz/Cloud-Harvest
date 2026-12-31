using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Yıkık bir bina, köprü ya da ray bloğu (uzun hatlar aynı objede birden çok blok taşır). Malzemeler Deliver ile teslim edilir; hepsi tamamlanınca eski haline döner.</summary>
public class RepairSite : MonoBehaviour
{
    public static event System.Action<RepairSite> Repaired;

    static readonly List<RepairSite> broken = new List<RepairSite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { broken.Clear(); Repaired = null; }

    /// <summary>Yerinden alınmış, sarkmış ya da gizlenmiş parça.</summary>
    class Piece
    {
        public Transform t;
        public Renderer[] renderers;
        public Collider[] colliders;
        public Vector3 position;
        public Quaternion rotation;
    }

    public RepairPlan.Site Plan { get; private set; }
    public bool IsBroken { get; private set; }
    /// <summary>Kaçıncı blok (0'dan) ve hattaki blok sayısı; bölünmeyen yapılarda 0 ve 1.</summary>
    public int Block { get; private set; }
    public int Blocks { get; private set; } = 1;
    /// <summary>Yapının RepairPlan'daki yeri; blokların hepsinde aynıdır.</summary>
    public string Whole { get; private set; }

    int[] delivered;
    RepairPlan plan;
    GeneratedBuilding building;
    RangerPost post;
    MeshFilter prop; // kuyu gibi tek modelli eşya: yıkıkken yerine kırık modeli konur
    Mesh whole;
    readonly List<Piece> pieces = new List<Piece>();
    readonly List<Bounds> zones = new List<Bounds>(); // oyuncunun yaklaşacağı yerler

    // ---- Yıkım ----

    public static void Break(GameObject target, RepairPlan.Site site, RepairPlan owner)
    {
        if (target.TryGetComponent(out GeneratedBuilding house))
        {
            RepairSite s = Add(target, site, owner, 0, 1);
            s.building = house;
            house.ShowRuin(site.ruin);
            foreach (Collider c in target.GetComponentsInChildren<Collider>()) s.zones.Add(c.bounds);
        }
        else if (target.TryGetComponent(out RangerPost guard))
        {
            RepairSite s = Add(target, site, owner, 0, 1);
            s.post = guard;
            guard.SetStage(0);
            foreach (Collider c in target.GetComponentsInChildren<Collider>()) s.zones.Add(c.bounds);
        }
        else if (site.ruin && target.TryGetComponent(out MeshFilter shape))
        {
            RepairSite s = Add(target, site, owner, 0, 1);
            s.zones.Add(target.GetComponent<Collider>().bounds);
            s.prop = shape;
            s.whole = shape.sharedMesh;
            shape.sharedMesh = site.ruin;
            foreach (Transform t in target.transform) t.gameObject.SetActive(false);
        }
        else
        {
            var track = new Track(target);
            // Her blokta en az iki tahtalık boşluk ve bir ayak kalsın
            int n = Mathf.Clamp(site.blocks, 1, Mathf.Max(1, (track.decks.Count - 1) / 3));
            for (int i = 0; i < n; i++) Add(target, site, owner, i, n).BreakTrack(track);
        }
        foreach (WagonRoute r in FindObjectsByType<WagonRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.requiredConnection == target) r.routeOpen = false;
    }

    static RepairSite Add(GameObject target, RepairPlan.Site site, RepairPlan owner, int block, int blocks)
    {
        var s = target.AddComponent<RepairSite>();
        s.Whole = site.path;
        s.Block = block;
        s.Blocks = blocks;
        s.Plan = blocks == 1 ? site : new RepairPlan.Site { title = $"{site.title}  •  Blok {block + 1}/{blocks}", path = site.path + "#" + (block + 1), cost = site.cost };
        s.plan = owner;
        s.delivered = new int[site.cost.Length];
        s.IsBroken = true;
        broken.Add(s);
        return s;
    }

    /// <summary>Köprünün ya da hattın sağlamken alınmış dökümü; tahtalar uçtan uca sıralıdır.</summary>
    class Track
    {
        public readonly List<Renderer> decks, rails = new List<Renderer>(), posts = new List<Renderer>();
        public readonly Dictionary<Renderer, Vector3> home = new Dictionary<Renderer, Vector3>();

        public Track(GameObject target)
        {
            var found = new List<Renderer>();
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("Railway")) rails.Add(r);
                else if (r.TryGetComponent(out Collider c) && c.bounds.max.y > 0.9f && r.bounds.size.y < 0.4f) found.Add(r);
                else posts.Add(r);
            }
            foreach (Renderer r in found) home[r] = r.bounds.center;
            decks = InOrder(found, home);
            // Bloklar trenin kalktığı yerden sayılır
            foreach (WagonRoute w in FindObjectsByType<WagonRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (w.requiredConnection != target || w.Count == 0) continue;
                Vector3 start = w.GetWaypoint(0).position;
                if ((home[decks[0]] - start).sqrMagnitude > (home[decks[decks.Count - 1]] - start).sqrMagnitude) decks.Reverse();
                break;
            }
        }
    }

    void OnDestroy() => broken.Remove(this);

    /// <summary>Köprü ve ray: iki uç sağlam kalır, aradaki tahtalar eksilir ya da sarkar; boşluktan düşülür.</summary>
    void BreakTrack(Track track)
    {
        var random = new System.Random(Plan.path.GetHashCode() & 0xffff | 1);
        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();

        List<Renderer> decks = track.decks;
        bool longTrack = track.rails.Count > 0;

        // Yaya köprüsünde orta kısmın tamamı, bloklu hatta iki ayağın arası, tek parça rayda aralıklı boşluklar
        int margin = decks.Count >= 10 ? 2 : 1;
        var gap = new bool[decks.Count];
        if (Blocks > 1)
            for (int i = Pier(Block) + 1; i < Pier(Block + 1); i++) gap[i] = true;
        else if (!longTrack) for (int i = margin; i < decks.Count - margin; i++) gap[i] = true;
        else
            for (int i = margin; i < decks.Count - margin; i += random.Next(5, 9))
                for (int n = random.Next(3, 6); n > 0 && i < decks.Count - margin; n--) gap[i++] = true;

        for (int i = 0; i < decks.Count; i++)
        {
            if (!gap[i]) continue;
            Renderer d = decks[i];
            bool edge = !gap[i - 1] || !gap[i + 1];
            bool gone = decks.Count > 4 && !edge ? R(0, 1) < 0.72f : R(0, 1) < (decks.Count > 4 ? 0.25f : 1f);
            // Sarkanlar sağlam komşularına doğru eğik durur
            Vector3 side = edge ? decks[!gap[i - 1] ? i - 1 : i + 1].bounds.center - d.bounds.center : Vector3.zero;
            Take(d, gone, -R(0.12f, edge ? 0.2f : 0.45f), Quaternion.AngleAxis(R(14, 26), Vector3.Cross(side, Vector3.up).normalized) * Quaternion.Euler(R(-12, 12), R(-14, 14), R(-12, 12)));
        }
        foreach (Renderer r in track.rails)
            if (NearGap(r.bounds.center, 0.75f)) Take(r, true, 0, Quaternion.identity);
        foreach (Renderer r in track.posts)
            if (NearGap(r.bounds.center, 1.1f) && R(0, 1) < 0.6f)
                Take(r, r.gameObject.isStatic || R(0, 1) < 0.6f, -R(0.2f, 0.8f), Quaternion.Euler(R(-9, 9), 0, R(-9, 9)));

        // Yaklaşma yerleri: boşluğa komşu sağlam tahtalar
        for (int i = 1; i < decks.Count - 1; i++)
            if (gap[i] && (!gap[i - 1] || !gap[i + 1])) zones.Add(decks[i].bounds);
        if (longTrack && Block == 0) zones.Add(decks[0].bounds); // hattın karadaki uçları
        if (longTrack && Block == Blocks - 1) zones.Add(decks[decks.Count - 1].bounds);
        if (zones.Count == 0) zones.Add(decks[decks.Count / 2].bounds);

        // Bloklar arasında sağlam duran tahtalar
        int Pier(int i) => Mathf.RoundToInt((decks.Count - 1) * i / (float)Blocks);

        bool NearGap(Vector3 p, float range)
        {
            for (int i = 0; i < decks.Count; i++)
            {
                if (!gap[i]) continue;
                Vector3 d = track.home[decks[i]] - p;
                if (d.x * d.x + d.z * d.z < range * range) return true;
            }
            return false;
        }
    }

    /// <summary>Tahtaları uçtan uca sıralar: en uzak uçtan başlayıp hep en yakın komşuya geçer.</summary>
    static List<Renderer> InOrder(List<Renderer> items, Dictionary<Renderer, Vector3> home)
    {
        Renderer start = items[0];
        float far = 0;
        foreach (Renderer r in items)
        {
            float d = (home[r] - home[items[0]]).sqrMagnitude;
            if (d > far) { far = d; start = r; }
        }
        var left = new List<Renderer>(items);
        var line = new List<Renderer> { start };
        left.Remove(start);
        while (left.Count > 0)
        {
            Vector3 at = home[line[line.Count - 1]];
            Renderer next = left[0];
            foreach (Renderer r in left) if ((home[r] - at).sqrMagnitude < (home[next] - at).sqrMagnitude) next = r;
            line.Add(next);
            left.Remove(next);
        }
        return line;
    }

    void Take(Renderer r, bool gone, float drop, Quaternion tilt)
    {
        var p = new Piece { t = r.transform, renderers = r.GetComponentsInChildren<Renderer>(), colliders = r.GetComponentsInChildren<Collider>(), position = r.transform.position, rotation = r.transform.rotation };
        pieces.Add(p);
        foreach (Collider c in p.colliders) c.enabled = false;
        if (gone) foreach (Renderer x in p.renderers) x.enabled = false;
        else
        {
            Vector3 middle = r.bounds.center;
            p.t.rotation = tilt * p.rotation;
            p.t.position = middle + tilt * (p.position - middle) + Vector3.up * drop;
        }
    }

    // ---- Yaklaşma ----

    public static RepairSite Nearest(Vector3 from, float range)
    {
        RepairSite best = null;
        float bestDistance = range;
        foreach (RepairSite s in broken)
        {
            if (s.post && !RangerPost.Known) continue; // demirci daha bilmiyor: yalnızca eski bir direk
            float d = s.Distance(from, out _);
            if (d < bestDistance) { bestDistance = d; best = s; }
        }
        return best;
    }

    /// <summary>Listenin duracağı yer: binanın ortası, köprüde yaklaşılan ucun üstü.</summary>
    public Vector3 Anchor(Vector3 from)
    {
        Distance(from, out Bounds zone);
        return building || prop ? new Vector3(zone.center.x, transform.position.y + 1.3f, zone.center.z) : new Vector3(zone.center.x, 1.5f, zone.center.z);
    }

    /// <summary>Çekicin vuracağı, oyuncuya en yakın kenar.</summary>
    public Vector3 Edge(Vector3 from)
    {
        Distance(from, out Bounds zone);
        return zone.ClosestPoint(new Vector3(from.x, zone.center.y, from.z));
    }

    float Distance(Vector3 from, out Bounds zone)
    {
        float best = float.MaxValue;
        zone = default;
        foreach (Bounds b in zones)
        {
            Vector3 d = b.ClosestPoint(new Vector3(from.x, b.center.y, from.z)) - from;
            d.y = 0;
            if (d.sqrMagnitude < best) { best = d.sqrMagnitude; zone = b; }
        }
        return Mathf.Sqrt(best);
    }

    // ---- Malzeme ----

    public int Delivered(int index) => delivered[index];

    public bool Needs(CollectibleType type)
    {
        for (int i = 0; i < delivered.Length; i++)
            if (Plan.cost[i].type == type && delivered[i] < Plan.cost[i].amount) return true;
        return false;
    }

    public void Deliver(CollectibleType type, int units)
    {
        if (!IsBroken) return;
        int have = 0, all = 0;
        for (int i = 0; i < delivered.Length; i++)
        {
            if (Plan.cost[i].type == type) delivered[i] = Mathf.Min(Plan.cost[i].amount, delivered[i] + units);
            have += delivered[i];
            all += Plan.cost[i].amount;
        }
        if (have >= all) Repair();
        else if (building && building.Stage < 1 && have * 2 >= all) { building.SetStage(1); Dust(); } // yarısında duvarlar kalkar
        else if (post && post.Stage < 1 && have * 2 >= all) { post.SetStage(1, true); Dust(); }
    }

    [ContextMenu("Hemen tamir et (Play modunda)")]
    public void Repair()
    {
        if (!IsBroken) return;
        IsBroken = false;
        broken.Remove(this);
        OpenRoutes();
        if (building) { building.SetStage(GeneratedBuilding.Complete); Dust(); Repaired?.Invoke(this); }
        else if (prop) { Mend(); Dust(); Repaired?.Invoke(this); }
        else if (post) { post.SetStage(2, true); Dust(); Repaired?.Invoke(this); }
        else StartCoroutine(Rebuild());
    }

    /// <summary>Kayıt için: teslim edilen miktarlar, istenirse verilmek üzere olan malzeme de sayılarak.</summary>
    public int[] With(CollectibleType type, int units)
    {
        var sum = (int[])delivered.Clone();
        for (int i = 0; i < sum.Length; i++)
            if (Plan.cost[i].type == type) sum[i] = Mathf.Min(Plan.cost[i].amount, sum[i] + units);
        return sum;
    }

    /// <summary>Kayıttaki haline animasyonsuz getirir.</summary>
    public void Restore(bool repaired, int[] saved)
    {
        if (!IsBroken) return;
        int have = 0, all = 0;
        for (int i = 0; i < delivered.Length; i++)
        {
            if (saved != null && i < saved.Length) delivered[i] = Mathf.Clamp(saved[i], 0, Plan.cost[i].amount);
            have += delivered[i];
            all += Plan.cost[i].amount;
        }
        if (repaired || have >= all)
        {
            IsBroken = false;
            broken.Remove(this);
            OpenRoutes();
            if (building) building.SetStage(GeneratedBuilding.Complete);
            if (post) post.SetStage(2);
            if (prop) Mend();
            foreach (Piece p in pieces) PutBack(p);
        }
        else if (building && have * 2 >= all) building.SetStage(1);
        else if (post && have * 2 >= all) post.SetStage(1);
    }

    void Mend()
    {
        prop.sharedMesh = whole;
        foreach (Transform t in transform) t.gameObject.SetActive(true);
    }

    void OpenRoutes()
    {
        if (RepairPlan.IsBroken(gameObject)) return; // hattın başka bloğu duruyor
        foreach (WagonRoute r in FindObjectsByType<WagonRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.requiredConnection == gameObject) r.routeOpen = true;
    }

    static void PutBack(Piece p)
    {
        p.t.SetPositionAndRotation(p.position, p.rotation);
        foreach (Renderer r in p.renderers) r.enabled = true;
        foreach (Collider c in p.colliders) c.enabled = true;
    }

    void Dust()
    {
        foreach (Bounds b in zones)
            for (int i = 0; i < 4; i++)
                PlayerGathering.Effect(plan.dust, new Vector3(i % 2 == 0 ? b.min.x : b.max.x, transform.position.y + 0.6f, i < 2 ? b.min.z : b.max.z), 0.6f);
    }

    /// <summary>Tahtalar sırayla yerine oturur; yol en sonda açılır.</summary>
    IEnumerator Rebuild()
    {
        float wait = Mathf.Min(0.07f, 2.5f / Mathf.Max(1, pieces.Count)), due = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece p = pieces[i];
            PutBack(p);
            if (i % 5 == 0) PlayerGathering.Effect(plan.dust, p.renderers[0].bounds.center, 0.3f);
            for (due += wait; due > 0; due -= Time.deltaTime) yield return null;
        }
        Repaired?.Invoke(this);
    }
}
