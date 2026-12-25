using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Yıkık bir bina, köprü ya da ray hattı. Malzemeler Deliver ile teslim edilir; hepsi tamamlanınca eski haline döner.</summary>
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

    int[] delivered;
    RepairPlan plan;
    GeneratedBuilding building;
    readonly List<Piece> pieces = new List<Piece>();
    readonly List<Bounds> zones = new List<Bounds>(); // oyuncunun yaklaşacağı yerler
    GameObject blockers;

    // ---- Yıkım ----

    public void Break(RepairPlan.Site site, RepairPlan owner)
    {
        Plan = site;
        plan = owner;
        delivered = new int[site.cost.Length];
        IsBroken = true;
        broken.Add(this);
        if (TryGetComponent(out building))
        {
            building.ShowRuin(site.ruin);
            foreach (Collider c in GetComponentsInChildren<Collider>()) zones.Add(c.bounds);
        }
        else BreakTrack();
        foreach (WagonRoute r in FindObjectsByType<WagonRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.requiredConnection == gameObject) r.routeOpen = false;
    }

    void OnDestroy() => broken.Remove(this);

    /// <summary>Köprü ve ray: iki uç sağlam kalır, aradaki tahtalar eksilir ya da sarkar, boşluklara görünmez duvar konur.</summary>
    void BreakTrack()
    {
        var random = new System.Random(Plan.path.GetHashCode() & 0xffff | 1);
        float R(float a, float b) => a + (b - a) * (float)random.NextDouble();

        var decks = new List<Renderer>();
        var rails = new List<Renderer>();
        var posts = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r.name.StartsWith("Railway")) rails.Add(r);
            else if (r.TryGetComponent(out Collider c) && c.bounds.max.y > 0.9f && r.bounds.size.y < 0.4f) decks.Add(r);
            else posts.Add(r);
        }
        decks = InOrder(decks);
        bool longTrack = rails.Count > 0;
        blockers = new GameObject("Repair_Blockers");
        blockers.transform.SetParent(transform, true);

        // Yaya köprüsünde orta kısmın tamamı, rayda aralıklı boşluklar
        int margin = decks.Count >= 10 ? 2 : 1;
        var gap = new bool[decks.Count];
        if (!longTrack) for (int i = margin; i < decks.Count - margin; i++) gap[i] = true;
        else
            for (int i = margin; i < decks.Count - margin; i += random.Next(5, 9))
                for (int n = random.Next(3, 6); n > 0 && i < decks.Count - margin; n--) gap[i++] = true;

        for (int i = 0; i < decks.Count; i++)
        {
            if (!gap[i]) continue;
            Renderer d = decks[i];
            Block(d);
            bool edge = !gap[i - 1] || !gap[i + 1];
            bool gone = decks.Count > 4 && !edge ? R(0, 1) < 0.72f : R(0, 1) < (decks.Count > 4 ? 0.25f : 1f);
            // Sarkanlar sağlam komşularına doğru eğik durur
            Vector3 side = edge ? decks[!gap[i - 1] ? i - 1 : i + 1].bounds.center - d.bounds.center : Vector3.zero;
            Take(d, gone, -R(0.12f, edge ? 0.2f : 0.45f), Quaternion.AngleAxis(R(14, 26), Vector3.Cross(side, Vector3.up).normalized) * Quaternion.Euler(R(-12, 12), R(-14, 14), R(-12, 12)));
        }
        foreach (Renderer r in rails)
            if (NearGap(r.bounds.center, 0.75f)) Take(r, true, 0, Quaternion.identity);
        foreach (Renderer r in posts)
            if (NearGap(r.bounds.center, 1.1f) && R(0, 1) < 0.6f)
                Take(r, r.gameObject.isStatic || R(0, 1) < 0.6f, -R(0.2f, 0.8f), Quaternion.Euler(R(-9, 9), 0, R(-9, 9)));

        // Yaklaşma yerleri: boşluğa komşu sağlam tahtalar
        for (int i = 1; i < decks.Count - 1; i++)
            if (gap[i] && (!gap[i - 1] || !gap[i + 1])) zones.Add(decks[i].bounds);
        if (longTrack) { zones.Add(decks[0].bounds); zones.Add(decks[decks.Count - 1].bounds); } // hattın karadaki uçları
        if (zones.Count == 0) zones.Add(decks[decks.Count / 2].bounds);

        bool NearGap(Vector3 p, float range)
        {
            for (int i = 0; i < decks.Count; i++)
            {
                if (!gap[i]) continue;
                Vector3 d = home[decks[i]] - p;
                if (d.x * d.x + d.z * d.z < range * range) return true;
            }
            return false;
        }
    }

    readonly Dictionary<Renderer, Vector3> home = new Dictionary<Renderer, Vector3>();

    /// <summary>Tahtaları uçtan uca sıralar: en uzak uçtan başlayıp hep en yakın komşuya geçer.</summary>
    List<Renderer> InOrder(List<Renderer> items)
    {
        foreach (Renderer r in items) home[r] = r.bounds.center;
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

    void Block(Renderer deck)
    {
        var b = new GameObject("Blocker").AddComponent<BoxCollider>();
        b.transform.SetParent(blockers.transform, false);
        b.transform.SetPositionAndRotation(deck.bounds.center, Quaternion.Euler(0, deck.transform.eulerAngles.y, 0));
        BoxCollider own = deck.GetComponent<BoxCollider>();
        Vector3 size = own ? Vector3.Scale(own.size, deck.transform.lossyScale) : deck.bounds.size;
        // Yandaki yaya köprüsüne taşmasın diye geniş kenar biraz içeride
        b.size = new Vector3(Mathf.Abs(size.x) > 1.2f ? Mathf.Abs(size.x) - 0.3f : Mathf.Abs(size.x), 4f, Mathf.Abs(size.z) > 1.2f ? Mathf.Abs(size.z) - 0.3f : Mathf.Abs(size.z));
    }

    // ---- Yaklaşma ----

    public static RepairSite Nearest(Vector3 from, float range)
    {
        RepairSite best = null;
        float bestDistance = range;
        foreach (RepairSite s in broken)
        {
            float d = s.Distance(from, out _);
            if (d < bestDistance) { bestDistance = d; best = s; }
        }
        return best;
    }

    /// <summary>Listenin duracağı yer: binanın ortası, köprüde yaklaşılan ucun üstü.</summary>
    public Vector3 Anchor(Vector3 from)
    {
        Distance(from, out Bounds zone);
        return building ? new Vector3(zone.center.x, transform.position.y + 1.3f, zone.center.z) : new Vector3(zone.center.x, 1.5f, zone.center.z);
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
    }

    [ContextMenu("Hemen tamir et (Play modunda)")]
    public void Repair()
    {
        if (!IsBroken) return;
        IsBroken = false;
        broken.Remove(this);
        foreach (WagonRoute r in FindObjectsByType<WagonRoute>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.requiredConnection == gameObject) r.routeOpen = true;
        if (building) { building.SetStage(GeneratedBuilding.Complete); Dust(); Repaired?.Invoke(this); }
        else StartCoroutine(Rebuild());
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
            p.t.SetPositionAndRotation(p.position, p.rotation);
            foreach (Renderer r in p.renderers) r.enabled = true;
            foreach (Collider c in p.colliders) c.enabled = true;
            if (i % 5 == 0) PlayerGathering.Effect(plan.dust, p.renderers[0].bounds.center, 0.3f);
            for (due += wait; due > 0; due -= Time.deltaTime) yield return null;
        }
        Destroy(blockers);
        Repaired?.Invoke(this);
    }
}
