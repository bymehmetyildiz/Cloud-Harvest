using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Sahnedeki toplanabilirleri doğal kümelere dağıtır: odun ve mantar ağaç diplerine, taş kayaların ve ada kenarının yakınına,
/// maden ve kristal damarlara. Nesne eklemez ve silmez; yolları, kapı önlerini, köprü ve ray girişlerini boş bırakır.
/// Taş ocağının büyük kayalarını ve büyük kristalleri de bitmeyen kaynak yapar.
/// </summary>
public static class ResourceArranger
{
    const int Seed = 4711;
    const float PlayerRadius = 0.35f, Cell = HouseBuilder.Cell;
    const float ClusterGap = 2 * PlayerRadius + 0.2f;

    class Item { public Collectible c; public float radius, full; public Vector3 offset; }
    class Placed { public Vector2 p; public float r; public int cluster; }

    class Region
    {
        public HashSet<Vector2Int> ground = new HashSet<Vector2Int>(); // üstüne kaynak konabilen karolar
        public HashSet<Vector2Int> tiles = new HashSet<Vector2Int>();  // bütün karolar
        public List<Item> items = new List<Item>();
        public List<Vector2> open = new List<Vector2>();
    }

    [MenuItem("Cloud Harvest/World/Arrange Resources")]
    static void Menu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        HouseBuilder.SetUpTrees();
        string result = Arrange();
        EditorUtility.DisplayDialog("Kaynaklar", result + "\nBeğenmezsen Ctrl+Z ile geri alabilirsin.", "Tamam");
    }

    static string Source(GameObject g)
    {
        string p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g);
        return string.IsNullOrEmpty(p) ? g.name : System.IO.Path.GetFileNameWithoutExtension(p);
    }

    static Vector2Int Tile(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
    static bool Under(Transform t, string pattern)
    {
        for (; t; t = t.parent) if (Regex.IsMatch(t.name, pattern)) return true;
        return false;
    }

    public static string Arrange()
    {
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Arrange resources");
        int endless = MarkEndless();

        // ---- Sahneyi tara ----
        var regions = new Dictionary<Object, Region>();
        var regionAt = new Dictionary<Vector2Int, Region>();
        var blocked = new HashSet<Vector2Int>();
        var trees = new List<Vector2>();
        var rocks = new List<Vector2>();
        var crystals = new List<Vector2>();
        var goals = new List<Vector2>();
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
        {
            Bounds b = r.bounds;
            if (b.max.y < 0.8f || b.min.y > 3f) continue;
            string source = Source(r.gameObject);
            if (source.StartsWith("Cube_") && b.max.y > 0.95f && b.max.y < 1.06f && b.size.x > 0.9f && b.size.x < 1.2f && b.size.z > 0.9f && b.size.z < 1.2f)
            {
                FarmField field = r.GetComponentInParent<FarmField>();
                Object key = field ? field : (Object)r.transform.root;
                if (!regions.TryGetValue(key, out Region region)) regions[key] = region = new Region();
                Vector2Int t = Tile(Flat(b.center));
                region.tiles.Add(t);
                regionAt[t] = region;
                bool rocky = source == "Cube_Rock_2" && Regex.IsMatch(r.transform.root.name, "Quarry|Crystal|Mine");
                // Kampta yarım toprak karolar patikayı çizer; diğer adalarda yalnızca süs
                bool path = r.transform.root.name == "Camping_Area" && Regex.IsMatch(source, "_[56]$");
                if ((source.StartsWith("Cube_SoilWGrass") && !path) || rocky) region.ground.Add(t);
                continue;
            }
            Collectible c = r.GetComponentInParent<Collectible>();
            if (c && Movable(c)) continue;
            if (Regex.IsMatch(source, "^(Grass|Flower|Plant|Fern|Clover)")) continue; // otların arasına konabilir
            if (Under(r.transform, "Bridge|Rail|Track"))
            {
                if (b.size.x < 8 && b.size.z < 8) Block(blocked, b, 1f);
                continue;
            }
            if (b.size.x > 12 || b.size.z > 12) continue;
            if (source.StartsWith("Tree_"))
            {
                // Dalların altı boş sayılır, yalnızca gövde çevresi dolu
                Vector2 at = Flat(r.transform.position);
                trees.Add(at);
                float trunk = r.TryGetComponent(out CapsuleCollider stem) ? stem.bounds.extents.x + 0.1f : 0.6f;
                for (float x = -trunk; x <= trunk; x += Cell)
                    for (float z = -trunk; z <= trunk; z += Cell)
                        if (x * x + z * z <= trunk * trunk) blocked.Add(HouseBuilder.ToCell(new Vector3(at.x + x, 0, at.y + z)));
                continue;
            }
            if (source.StartsWith("Rock") && b.size.x > 1f) rocks.Add(Flat(b.center));
            else if (source.StartsWith("Crystal") && b.size.y > 1.2f) crystals.Add(Flat(b.center));
            HouseBuilder.Trace(r, blocked);
        }
        foreach (GeneratedBuilding gb in Object.FindObjectsByType<GeneratedBuilding>(FindObjectsSortMode.InstanceID))
        {
            if (!gb.entrance) continue;
            var b = new Bounds(gb.transform.position, Vector3.zero);
            foreach (Renderer r in gb.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            HouseBuilder.TraceDoorway(gb.entrance, b, blocked);
            goals.Add(Flat(gb.entrance.position + gb.entrance.forward));
        }

        // Her adada seyrek bir patika ağı: hiçbir köşe kaynakların arkasında kapalı kalmaz
        foreach (KeyValuePair<Object, Region> pair in regions)
        {
            int spacing = pair.Key is FarmField ? 3 : 4;
            foreach (Vector2Int t in pair.Value.tiles)
                if ((t.x % spacing + spacing) % spacing == 0 && (t.y % spacing + spacing) % spacing == 0) goals.Add(t + new Vector2(0.5f, 0.5f));
        }
        HashSet<Vector2Int> walk = Walk(goals, out HashSet<Vector2Int> trail);

        // ---- Kaynakları üzerinde durdukları adaya ya da tarlaya ver ----
        int outside = 0;
        foreach (Collectible c in Object.FindObjectsByType<Collectible>(FindObjectsSortMode.InstanceID))
        {
            if (!Movable(c)) continue;
            Region region = Nearest(regionAt, Flat(c.transform.position));
            if (region == null) { outside++; continue; }
            var b = new Bounds();
            bool any = false;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) { if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; } }
            if (!any) continue;
            region.items.Add(new Item { c = c, radius = Mathf.Clamp((b.size.x + b.size.z) / 4 * Packing(c.collectibleType), 0.2f, 1.1f), full = new Vector2(b.extents.x, b.extents.z).magnitude * 0.9f, offset = b.center - c.transform.position });
        }

        // ---- Yerleştir ----
        int moved = 0, left = 0, clusters = 0;
        var placed = new List<Placed>();
        var random = new System.Random(Seed);
        foreach (Region region in regions.Values)
        {
            if (region.items.Count == 0) continue;
            foreach (Vector2Int t in region.ground)
                for (int x = 0; x < PerTile; x++)
                    for (int y = 0; y < PerTile; y++)
                    {
                        var k = new Vector2Int(t.x * PerTile + x, t.y * PerTile + y);
                        if (walk.Contains(k)) region.open.Add(Center(k));
                    }
            if (region.open.Count == 0) region.open = region.ground.Select(t => t + new Vector2(0.5f, 0.5f)).ToList(); // köprüsü henüz olmayan ada
            foreach (var group in region.items.GroupBy(i => i.c.collectibleType).OrderByDescending(g => g.Max(i => i.radius)))
            {
                var queue = group.OrderByDescending(i => i.radius).ThenBy(i => random.Next()).ToList();
                var seeds = new List<Vector2>();
                int wanted = Mathf.Max(1, Mathf.RoundToInt(queue.Count / Size(group.Key)));
                // Büyükler ayrı kümelerin ortasına, küçükler çevresine: sırayla dağıt
                var sets = new List<List<Item>>();
                for (int i = 0; i < wanted; i++) sets.Add(new List<Item>());
                for (int i = 0; i < queue.Count; i++) sets[i < wanted ? i : (int)(Mathf.Pow((float)random.NextDouble(), 1.4f) * wanted)].Add(queue[i]);
                foreach (List<Item> set in sets)
                {
                    clusters++;
                    Vector2 seed = PickSeed(region, group.Key, seeds, placed, blocked, trail, set[0], trees, rocks, crystals, random);
                    seeds.Add(seed);
                    float yaw = random.Next(360);
                    foreach (Item item in set)
                    {
                        if (!FindSpot(region, blocked, trail, placed, clusters, seed, item, random, out Vector2 spot)) { left++; Debug.LogWarning($"[ResourceArranger] {item.c.transform.root.name}/{item.c.name} için yer yok, yerinde kaldı.", item.c); continue; }
                        placed.Add(new Placed { p = spot, r = item.radius, cluster = clusters });
                        Transform t = item.c.transform;
                        Undo.RecordObject(t, "Arrange resources");
                        // Odunlar aynı yöne devrilmiş gibi, gerisi rastgele
                        float turn = group.Key == CollectibleType.Wood ? yaw + random.Next(-28, 29) - t.eulerAngles.y : random.Next(360);
                        Vector3 offset = Quaternion.Euler(0, turn, 0) * item.offset;
                        t.rotation = Quaternion.Euler(0, turn, 0) * t.rotation;
                        t.position = new Vector3(spot.x - offset.x, t.position.y, spot.y - offset.z);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                        moved++;
                    }
                }
            }
        }
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        string result = $"{moved} kaynak {clusters} doğal kümeye dağıtıldı, {endless} büyük kaya ve kristal bitmeyen kaynak oldu.";
        if (left + outside > 0) result += $" {left + outside} kaynak yer bulunamadığı için yerinde kaldı.";
        Debug.Log("[ResourceArranger] " + result);
        return result;
    }

    static bool Movable(Collectible c) => c.renewal != Renewal.Endless && !c.stumpPrefab;

    static int MarkEndless()
    {
        int count = 0;
        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID))
        {
            string source = Source(r.gameObject);
            bool stone = Under(r.transform, "^RockFaces$") && source.StartsWith("Rock");
            bool crystal = r.transform.root.name == "Crystal_Island" && Regex.IsMatch(source, "^Crystal[0-9]_");
            if (!stone && !crystal) continue;
            GameObject go = PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject);
            if (!go) go = r.gameObject;
            if (!go.TryGetComponent(out Collectible c)) c = Undo.AddComponent<Collectible>(go);
            else if (c.renewal == Renewal.Endless) continue;
            Undo.RecordObject(c, "Endless resource");
            c.collectibleType = stone ? CollectibleType.Stone : CollectibleType.Diamond;
            c.renewal = Renewal.Endless;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            count++;
        }
        return count;
    }

    /// <summary>Bir kümedeki ortalama kaynak sayısı.</summary>
    static float Size(CollectibleType type) => type switch
    {
        CollectibleType.Wood => 3f,
        CollectibleType.Food => 2.5f,
        CollectibleType.Stone => 3.5f,
        CollectibleType.Diamond => 14f,
        _ => 6f,
    };

    /// <summary>Kristal ve maden parçaları iç içe geçince damar gibi durur.</summary>
    static float Packing(CollectibleType type) => type switch
    {
        CollectibleType.Diamond => 0.65f,
        CollectibleType.Metal or CollectibleType.Gold => 0.8f,
        _ => 1f,
    };

    static Vector2 PickSeed(Region region, CollectibleType type, List<Vector2> seeds, List<Placed> placed, HashSet<Vector2Int> blocked, HashSet<Vector2Int> trail, Item first,
        List<Vector2> trees, List<Vector2> rocks, List<Vector2> crystals, System.Random random)
    {
        Vector2 best = region.open.Count > 0 ? region.open[0] : Vector2.zero;
        float bestScore = float.MinValue;
        for (int i = 0; i < 260 && region.open.Count > 0; i++)
        {
            Vector2 p = region.open[random.Next(region.open.Count)];
            if (!Fits(region, blocked, placed, -1, p, first.radius, ClusterGap) || Near(trail, p, first.full)) continue;
            float edge = EdgeDistance(region, p), score = (float)random.NextDouble() * 1.5f;
            switch (type)
            {
                case CollectibleType.Wood:
                case CollectibleType.Food: score -= Mathf.Min(6, Mathf.Abs(Distance(trees, p) - 1.6f)) * 1.2f; break;
                case CollectibleType.Diamond: score -= Mathf.Min(12, Distance(crystals, p)) * 0.35f + edge * 0.3f; break;
                default: score -= Mathf.Min(Mathf.Min(6, Distance(rocks, p) * 0.8f), edge) * 1.2f; break;
            }
            // Aynı türün kümeleri birbirinden ayrı dursun, başka türlere de yapışmasın
            score += Mathf.Min(5, Distance(seeds, p)) * 0.7f;
            float other = 3;
            foreach (Placed q in placed) other = Mathf.Min(other, (q.p - p).magnitude - q.r);
            score += other * 0.5f;
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    static bool FindSpot(Region region, HashSet<Vector2Int> blocked, HashSet<Vector2Int> trail, List<Placed> placed, int cluster, Vector2 seed, Item item, System.Random random, out Vector2 spot)
    {
        // Yer azaldıkça komşu kümeye yanaşır, sonra yığın gibi üst üste biner; yürüme yolu hiçbir durumda kapanmaz
        spot = seed;
        foreach ((float size, float gap) in new[] { (1f, ClusterGap), (1f, 0.05f), (0.65f, 0.02f) })
        {
            float radius = item.radius * size;
            for (int i = 0; i < 1100; i++)
            {
                // Merkezde sık, dışa doğru seyrek; olmazsa bölgenin herhangi bir yeri
                float reach = 0.3f + i / 30 * 0.2f, angle = (float)random.NextDouble() * Mathf.PI * 2;
                float d = i == 0 ? 0 : reach * Mathf.Sqrt((float)random.NextDouble());
                spot = i < 700 || region.open.Count == 0
                    ? seed + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * d
                    : region.open[random.Next(region.open.Count)];
                if (Fits(region, blocked, placed, cluster, spot, radius, gap) && !Near(trail, spot, item.full)) return true;
            }
        }
        // Tamamen dolu ada: çevresi en boş yer (büyük istifler birbirine en uzak kalsın)
        float best = float.MinValue;
        for (int i = 0; i < 1500 && region.open.Count > 0; i++)
        {
            Vector2 p = region.open[random.Next(region.open.Count)] + new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.4f;
            float room = 9;
            foreach (Placed q in placed) room = Mathf.Min(room, (q.p - p).magnitude - q.r - item.radius);
            if (room <= best || Near(trail, p, item.full * 0.8f) || !Fits(region, blocked, placed, cluster, p, item.radius * 0.35f, -1f)) continue;
            best = room;
            spot = p;
        }
        return best > float.MinValue;
    }

    static bool Near(HashSet<Vector2Int> cells, Vector2 p, float radius)
    {
        int n = Mathf.CeilToInt(radius / Cell);
        Vector2Int c = HouseBuilder.ToCell(new Vector3(p.x, 0, p.y));
        for (int x = -n; x <= n; x++)
            for (int y = -n; y <= n; y++)
                if (x * x + y * y <= n * n && cells.Contains(new Vector2Int(c.x + x, c.y + y))) return true;
        return false;
    }

    static bool Fits(Region region, HashSet<Vector2Int> blocked, List<Placed> placed, int cluster, Vector2 p, float radius, float clusterGap)
    {
        // Farklı kümelerin arasından oyuncu geçebilmeli
        if (clusterGap >= 0) foreach (Placed q in placed)
        {
            float gap = q.r + radius + (q.cluster == cluster ? 0.04f : clusterGap);
            if ((q.p - p).sqrMagnitude < gap * gap) return false;
        }
        float r = radius + 0.1f;
        for (float x = -r; x <= r; x += Cell)
            for (float y = -r; y <= r; y += Cell)
            {
                if (x * x + y * y > r * r) continue;
                var q = new Vector2(p.x + x, p.y + y);
                if (!region.ground.Contains(Tile(q)) || blocked.Contains(HouseBuilder.ToCell(new Vector3(q.x, 0, q.y)))) return false;
            }
        return true;
    }

    const int PerTile = 5;
    static Vector2 Center(Vector2Int k) => new Vector2((k.x + 0.5f) / PerTile, (k.y + 0.5f) / PerTile);

    /// <summary>
    /// Oyuncunun başladığı yerden köprüler dahil yürüyerek ulaşabildiği hücreler (taşınacak kaynaklar yok sayılır).
    /// trail: kapılara, ağaçlara, kayalara ve öteki adalara giden yolların oyuncu genişliğinde izi; buraya kaynak konmaz.
    /// </summary>
    static HashSet<Vector2Int> Walk(List<Vector2> goals, out HashSet<Vector2Int> trail)
    {
        trail = new HashSet<Vector2Int>();
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        Player player = Object.FindFirstObjectByType<Player>();
        if (!player) return new HashSet<Vector2Int>();
        Physics.SyncTransforms();
        var movable = new Dictionary<Collider, bool>();
        var hits = new Collider[32];
        bool Free(Vector2Int k)
        {
            Vector2 c = Center(k);
            var p = new Vector3(c.x, 0, c.y);
            // Zemin: ada karosu ya da köprü
            bool ground = false;
            foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 1.6f, Vector3.down, 0.8f)) if (h.point.y < 1.1f) { ground = true; break; }
            if (!ground) return false;
            int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * (1.05f + PlayerRadius), p + Vector3.up * 1.95f, PlayerRadius, hits);
            for (int i = 0; i < n; i++)
            {
                if (!movable.TryGetValue(hits[i], out bool skip))
                {
                    Collectible c0 = hits[i].GetComponentInParent<Collectible>();
                    movable[hits[i]] = skip = hits[i].isTrigger || (c0 && Movable(c0)) || hits[i].GetComponentInParent<Player>();
                }
                if (!skip) return false;
            }
            return true;
        }

        var start = new Vector2Int(Mathf.FloorToInt(player.transform.position.x * PerTile), Mathf.FloorToInt(player.transform.position.z * PerTile));
        var closed = new HashSet<Vector2Int> { start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        parent[start] = start;
        var steps = new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        while (queue.Count > 0)
        {
            Vector2Int k = queue.Dequeue();
            foreach (Vector2Int d in steps)
            {
                Vector2Int e = k + d;
                if (!closed.Add(e) || !Free(e)) continue;
                parent[e] = k;
                queue.Enqueue(e);
            }
        }

        var used = new HashSet<Vector2Int>();
        foreach (Vector2 goal in goals)
        {
            // Hedefin çevresinde ulaşılabilen en yakın hücre
            float best = 9f;
            Vector2Int at = start;
            var g = new Vector2Int(Mathf.FloorToInt(goal.x * PerTile), Mathf.FloorToInt(goal.y * PerTile));
            for (int x = -3 * PerTile; x <= 3 * PerTile; x++)
                for (int y = -3 * PerTile; y <= 3 * PerTile; y++)
                {
                    var k = new Vector2Int(g.x + x, g.y + y);
                    float d = (Center(k) - goal).sqrMagnitude;
                    if (d < best && parent.ContainsKey(k) && Vector2.Distance(Center(k), goal) < 1.5f) { best = d; at = k; }
                }
            while (used.Add(at) && at != start) at = parent[at];
        }
        int pad = Mathf.CeilToInt((PlayerRadius + 0.1f) / Cell);
        foreach (Vector2Int k in used)
        {
            Vector2 c = Center(k);
            Vector2Int m = HouseBuilder.ToCell(new Vector3(c.x, 0, c.y));
            for (int x = -pad; x <= pad; x++)
                for (int y = -pad; y <= pad; y++)
                    if (x * x + y * y <= pad * pad) trail.Add(new Vector2Int(m.x + x, m.y + y));
        }
        return new HashSet<Vector2Int>(parent.Keys);
    }

    static float EdgeDistance(Region region, Vector2 p)
    {
        Vector2Int t = Tile(p);
        for (int d = 1; d < 8; d++)
            for (int i = -d; i <= d; i++)
                if (!region.tiles.Contains(t + new Vector2Int(i, d)) || !region.tiles.Contains(t + new Vector2Int(i, -d)) ||
                    !region.tiles.Contains(t + new Vector2Int(d, i)) || !region.tiles.Contains(t + new Vector2Int(-d, i))) return d - 1;
        return 7;
    }

    static float Distance(List<Vector2> points, Vector2 p)
    {
        float best = 1e6f;
        foreach (Vector2 q in points) best = Mathf.Min(best, (q - p).sqrMagnitude);
        return Mathf.Sqrt(best);
    }

    static Region Nearest(Dictionary<Vector2Int, Region> at, Vector2 p)
    {
        Vector2Int t = Tile(p);
        for (int d = 0; d <= 3; d++)
            for (int x = -d; x <= d; x++)
                for (int y = -d; y <= d; y++)
                    if (at.TryGetValue(t + new Vector2Int(x, y), out Region r)) return r;
        return null;
    }

    static void Block(HashSet<Vector2Int> cells, Bounds b, float margin)
    {
        for (float x = b.min.x - margin; x <= b.max.x + margin; x += Cell)
            for (float z = b.min.z - margin; z <= b.max.z + margin; z += Cell) cells.Add(HouseBuilder.ToCell(new Vector3(x, 0, z)));
    }
}
