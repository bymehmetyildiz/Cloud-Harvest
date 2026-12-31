using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Köylüler için yol bulma: zemini ve engelleri 25 cm'lik karelerle yoklar. Sahnede hazırlık gerektirmez.</summary>
public static class WalkPaths
{
    const float Cell = 0.25f, Radius = 0.24f;
    const int Limit = 9000;
    /// <summary>Odun, taş gibi kaynakların arasından geçmenin bedeli: çevresinden kısa yol varsa oradan gidilir.</summary>
    const float Squeeze = 6;
    /// <summary>Çimenli dış kenar yol sayılmaz.</summary>
    const int Tiles = ~(1 << WorldEdge.RimLayer);

    static readonly Collider[] hits = new Collider[8];

    /// <summary>Gökyüzünden geçen ray tahtaları: köprü sanılıp üstünde yürünmesin, tren çarpar.</summary>
    static readonly HashSet<Collider> rails = new HashSet<Collider>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => rails.Clear();

    /// <summary>Hattın altında ada olmayan tahtalarını yola kapatır; istasyonların durakları açık kalır.</summary>
    public static void CloseRails(WagonRoute route)
    {
        const float Stop = 6;
        var line = new List<Vector3>();
        route.GetPoints(line);
        float along = 0;
        for (int i = 1; i < line.Count; i++)
        {
            Vector3 a = line[i - 1], ab = line[i] - a, side = Vector3.Cross(Vector3.up, ab).normalized;
            for (float d = 0; d < ab.magnitude; d += 0.4f)
            {
                if (along + d < Stop || along + d > route.Length - Stop) continue;
                Vector3 p = a + ab.normalized * d;
                if (!Deck(p, out Collider deck)) continue;
                rails.Add(deck);
                foreach (float s in new[] { -1f, -0.5f, 0.5f, 1f }) if (Deck(p + side * s, out Collider edge) && edge.transform.parent == deck.transform.parent) rails.Add(edge);
            }
            along += ab.magnitude;
        }
    }

    /// <summary>Buradaki zemin, altında başka bir şey olmayan bir tahta mı?</summary>
    static bool Deck(Vector3 p, out Collider deck)
    {
        RaycastHit[] under = Physics.RaycastAll(new Vector3(p.x, 1.35f, p.z), Vector3.down, 1.2f, Tiles, QueryTriggerInteraction.Ignore);
        deck = under.Length > 0 ? under[0].collider : null;
        foreach (RaycastHit h in under) if (h.collider.transform.parent != deck.transform.parent) return false;
        if (!deck || deck.GetComponentInParent<Train>()) return false;
        string of = deck.transform.parent ? deck.transform.parent.name : "";
        return of != "Surface" && of != "Ground"; // adaların karoları
    }

    /// <summary>Bir köylü burada durabilir mi?</summary>
    public static bool CanStand(Vector3 p, out Vector3 ground) => CanStand(p, out ground, false);

    static bool CanStand(Vector3 p, out Vector3 ground, bool amongResources)
    {
        ground = p;
        if (!Physics.Raycast(new Vector3(p.x, 2.6f, p.z), Vector3.down, out RaycastHit hit, 1.8f, Tiles, QueryTriggerInteraction.Ignore)) return false;
        if (hit.point.y < 0.85f || hit.point.y > 1.25f || rails.Contains(hit.collider)) return false;
        ground = hit.point;
        int n = Physics.OverlapCapsuleNonAlloc(ground + Vector3.up * (Radius + 0.1f), ground + Vector3.up * 0.95f, Radius, hits, Tiles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!(hits[i] is CharacterController) && !(amongResources && hits[i].GetComponentInParent<Collectible>())) return false;
        return true;
    }

    /// <summary>İstenen noktaya en yakın durulabilir yer; ok verilirse ona da uymalı.</summary>
    public static bool Nearest(Vector3 wish, float range, out Vector3 spot, System.Func<Vector3, bool> ok = null)
    {
        for (float r = 0; r <= range; r += Cell)
        {
            int n = r == 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / Cell);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2 * Mathf.PI / n;
                Vector3 p = wish + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                if ((ok == null || ok(p)) && CanStand(p, out spot)) return true;
            }
        }
        spot = wish;
        return false;
    }

    /// <summary>from noktasından yürüyerek varılabilen yerler (en çok range uzakta).</summary>
    public static System.Func<Vector3, bool> Reach(Vector3 from, float range)
    {
        Vector2Int start = Key(from);
        var seen = new HashSet<Vector2Int> { start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                Vector2Int n = c + d;
                if (seen.Contains(n) || (n - start).sqrMagnitude * Cell * Cell > range * range || !CanStand(Point(n), out _)) continue;
                seen.Add(n);
                queue.Enqueue(n);
            }
        }
        return p => seen.Contains(Key(p));
    }

    static Vector2Int Key(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
    static Vector3 Point(Vector2Int c) => new Vector3(c.x * Cell, 1, c.y * Cell);

    /// <summary>A*: a'dan b'ye köşeleri düzleştirilmiş yol; yoksa null.</summary>
    public static List<Vector3> Find(Vector3 a, Vector3 b, System.Func<Vector3, bool> ok = null, int limit = Limit)
    {
        List<Vector3> path = null;
        IEnumerator search = Search(a, b, ok, limit, int.MaxValue, p => path = p);
        while (search.MoveNext()) { }
        return path;
    }

    /// <summary>Aynı arama, karelere bölünmüş: adalar arası uzun yollarda oyun takılmaz. Yol yoksa done(null).</summary>
    public static IEnumerator Search(Vector3 a, Vector3 b, System.Func<Vector3, bool> ok, int limit, int perFrame, System.Action<List<Vector3>> done)
    {
        int looked = 0;
        var free = new Dictionary<Vector2Int, bool>();
        Vector2Int start = Key(a), goal = Key(b);
        bool Free(Vector2Int c)
        {
            if (c == start || c == goal) return true;
            if (!free.TryGetValue(c, out bool f)) free[c] = f = (ok == null || ok(Point(c))) && CanStand(Point(c), out _);
            return f;
        }
        var tight = new Dictionary<Vector2Int, bool>();
        bool Tight(Vector2Int c)
        {
            if (Free(c)) return false;
            if (!tight.TryGetValue(c, out bool t)) tight[c] = t = (ok == null || ok(Point(c))) && CanStand(Point(c), out _, true);
            return t;
        }
        bool Open(Vector2Int c) => Free(c) || Tight(c);
        var from = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var cost = new Dictionary<Vector2Int, float> { [start] = 0 };
        var open = new SortedSet<(float f, int x, int y)> { (0, start.x, start.y) };
        while (open.Count > 0 && from.Count < limit)
        {
            var top = open.Min;
            open.Remove(top);
            var at = new Vector2Int(top.x, top.y);
            if (at == goal) break;
            if (++looked % perFrame == 0) yield return null;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var next = new Vector2Int(at.x + dx, at.y + dy);
                    if (!Open(next) || dx != 0 && dy != 0 && (!Open(new Vector2Int(at.x + dx, at.y)) || !Open(new Vector2Int(at.x, at.y + dy)))) continue;
                    float c = cost[at] + (dx != 0 && dy != 0 ? 1.414f : 1) * (Free(next) ? 1 : Squeeze);
                    if (cost.TryGetValue(next, out float old) && old <= c) continue;
                    if (cost.ContainsKey(next)) open.Remove((old + Vector2Int.Distance(next, goal), next.x, next.y));
                    cost[next] = c;
                    from[next] = at;
                    open.Add((c + Vector2Int.Distance(next, goal), next.x, next.y));
                }
        }
        if (!from.ContainsKey(goal)) { done(null); yield break; }

        var cells = new List<Vector2Int> { goal };
        while (cells[cells.Count - 1] != start) cells.Add(from[cells[cells.Count - 1]]);
        cells.Reverse();
        bool Clear(Vector2Int p, Vector2Int q)
        {
            int n = Mathf.CeilToInt(Vector2Int.Distance(p, q) * 1.5f);
            for (int i = 1; i < n; i++) if (!Free(Vector2Int.RoundToInt(Vector2.Lerp(p, q, i / (float)n)))) return false;
            return true;
        }
        var path = new List<Vector3> { a };
        for (int i = 0; i < cells.Count - 1;)
        {
            int far = i + 1;
            for (int j = Mathf.Min(cells.Count - 1, i + 60); j > i + 1; j--) if (Clear(cells[i], cells[j])) { far = j; break; }
            i = far;
            path.Add(i == cells.Count - 1 ? b : Ground(Point(cells[i])));
        }
        done(path);
    }

    static Vector3 Ground(Vector3 p) => CanStand(p, out Vector3 g) ? g : p;
}
