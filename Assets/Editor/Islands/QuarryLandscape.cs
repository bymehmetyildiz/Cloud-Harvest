using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    // Half-open cell rectangles. The western fork runs behind the workshop to the north landing.
    static readonly RectInt[] QuarryTrails =
    {
        new RectInt(-1, -16, 3, 21),
        new RectInt(-16, -2, 16, 2),
        new RectInt(-8, -2, 2, 8),
        new RectInt(-8, 4, 6, 2),
        new RectInt(-4, 4, 2, 12),
        new RectInt(-5, -1, 5, 1),
        new RectInt(0, 4, 4, 1)
    };

    [MenuItem("Cloud Harvest/Islands/Dress Quarry Paths and Rocks")]
    static void RefreshQuarryLandscape()
    {
        var island = FindRoot(QuarryName);
        if (!CanBuild() || !island) return;
        ClearCaches();
        MeasureCube();
        if (DressQuarry(island.transform, true))
        {
            EditorSceneManager.MarkSceneDirty(island.scene);
            Selection.activeGameObject = island;
        }
        ReportMissing();
    }

    static bool DressQuarry(Transform island, bool editing)
    {
        var surface = island.Find("Terrain/Surface");
        if (!surface) return false;
        var tiles = new Dictionary<Vector2Int, Transform>();
        foreach (Transform tile in surface)
        {
            var p = tile.localPosition;
            tiles[new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z))] = tile;
        }
        var cells = new List<Vector2Int>(tiles.Keys);
        cells.Sort((a,b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        const string trailPrefab = CubeDir + "Cube_Ground.prefab";
        if (!Load(trailPrefab) || cells.Count == 0) return false;

        var paths = new HashSet<Vector2Int>();
        var free = new List<Vector2Int>();
        foreach (var c in cells)
        {
            bool trail = System.Array.Exists(QuarryTrails, r => r.Contains(c));
            if (trail) paths.Add(c);
            bool yard = new RectInt(-5, 0, 4, 4).Contains(c) ||
                new RectInt(3, 2, 4, 4).Contains(c) || (c.x >= -1 && c.y >= 4 && c.y <= 6);
            if (!trail && !yard) free.Add(c);
        }

        Vector2Int west = new Vector2Int(0,-1), north = new Vector2Int(-3,4);
        while (paths.Contains(west + Vector2Int.left)) west += Vector2Int.left;
        while (paths.Contains(north + Vector2Int.up)) north += Vector2Int.up;
        // Validate the marked ground from the existing bridge all the way to both future exits.
        var entry = new Vector2Int(0,-1);
        while (paths.Contains(entry + Vector2Int.down)) entry += Vector2Int.down;
        var reached = new HashSet<Vector2Int> { entry };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(entry);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in Dir4)
                if (paths.Contains(c+d) && reached.Add(c+d)) queue.Enqueue(c+d);
        }
        if (reached.Count != paths.Count || !reached.Contains(north) || !reached.Contains(west))
        {
            Debug.LogError("[Quarry] Ocak yolları kıyılara kesintisiz ulaşmıyor.");
            return false;
        }

        foreach (string group in new[] { "RockFaces", "CollectibleStone", "FutureLandings" })
        {
            var old = island.Find(group);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
        }
        foreach (var c in paths)
        {
            var tile = tiles[c];
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(tile.gameObject) == trailPrefab) continue;
            var replacement = Spawn(trailPrefab, surface, tile.localPosition);
            if (editing) Undo.RegisterCreatedObjectUndo(replacement, "Paint quarry trail");
            Undo.DestroyObjectImmediate(tile.gameObject);
        }

        var faces = Group(island, "RockFaces");
        var loose = Group(island, "CollectibleStone");
        var gates = Group(island, "FutureLandings");
        float y = Surface(0);
        Anchor(gates, "West_Walk", CellPos(west.x,west.y,y));
        Anchor(gates, "North_Walk", CellPos(north.x,north.y,y));

        var random = new System.Random(DefaultSeed+101);
        for (int i = free.Count-1; i > 0; i--)
        {
            int j = random.Next(i+1);
            var tmp = free[i]; free[i] = free[j]; free[j] = tmp;
        }
        var allowed = new HashSet<Vector2Int>(free);
        var used = new List<Rect>();
        // Build silhouettes first, smaller fractured rock next, then gatherable stones at ground level.
        void Scatter(int target, float minWidth, float maxWidth, string[] models, bool collectible)
        {
            int placed = 0;
            foreach (var c in free)
            {
                if (placed >= target) break;
                float width = Mathf.Lerp(minWidth,maxWidth,(float)random.NextDouble());
                string model = RockDir + models[random.Next(models.Length)] + ".prefab";
                Vector3 size = MeasureSize(model);
                float scale = width / Mathf.Max(0.01f,size.x,size.z);
                int turn = random.Next(4);
                float w = (turn%2 == 0 ? size.x : size.z)*scale;
                float h = (turn%2 == 0 ? size.z : size.x)*scale;
                var box = new Rect(c.x+0.5f-w/2-0.09f,c.y+0.5f-h/2-0.09f,w+0.18f,h+0.18f);
                bool fits = !used.Exists(r => r.Overlaps(box));
                for (int x=Mathf.FloorToInt(box.xMin); fits && x<Mathf.CeilToInt(box.xMax); x++)
                    for (int z=Mathf.FloorToInt(box.yMin); z<Mathf.CeilToInt(box.yMax); z++)
                        if (!allowed.Contains(new Vector2Int(x,z))) { fits=false; break; }
                if (!fits) continue;
                var rock = PlaceCentered(model, collectible ? loose : faces, c.x+0.5f,c.y+0.5f,y,90f*turn,scale);
                if (!rock) continue;
                MakeCollectible(rock,CollectibleType.Stone);
                if (!collectible) rock.GetComponent<Collectible>().renewal = Renewal.Endless; // büyük kayalar hiç bitmez
                used.Add(box);
                placed++;
            }
        }
        Scatter(14,2.25f,3.7f,StoneBig,false);
        Scatter(22,1.05f,1.85f,StoneBig,false);
        Scatter(34,0.50f,0.92f,StoneSmall,true);
        if (editing)
            foreach (var group in new[] {faces,loose,gates}) Undo.RegisterCreatedObjectUndo(group.gameObject,"Dress quarry");
        Debug.Log($"[Quarry] {faces.childCount} kaya, {loose.childCount} toplanabilir taş, {reached.Count} bağlantılı yol hücresi.");
        return true;
    }
}
