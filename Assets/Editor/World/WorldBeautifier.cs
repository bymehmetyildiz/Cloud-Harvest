using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Dünyayı güzelleştirir; yürünebilir küp zemine DOKUNMAZ.
///  - Her adanın çevresine organik çimen omuz, (yalnızca yürünemeyen yerlerde) tepeler ve kıvrımlı uçurumlar
///  - Kenar bariyerleri (karakter ada dışına / manzaraya çıkamaz; köprüler açık kalır)
///  - Yüzen adacıklar, bulutlar, bulut denizi, ışık ve renk ayarı
/// Menü: Cloud Harvest/World. Her şey "World_Scenery" kökünde toplanır ve tek tıkla kaldırılabilir.
/// </summary>
public static partial class WorldBeautifier
{
    public const string RootName = "World_Scenery";
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string GenDir = "Assets/World/Generated";
    const string MeshDir = GenDir + "/Meshes";
    const string TerrainMatPath = GenDir + "/SceneryTerrain.mat";
    const string FogMatPath = "Assets/Settings/IslandHeightFog.mat";
    const int Seed = 2611;
    const float FogTop = -2.6f;

    class Island
    {
        public GameObject root;
        public readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        public readonly List<KeyValuePair<GameObject, Vector2Int>> lowTiles = new List<KeyValuePair<GameObject, Vector2Int>>();
        public Vector2Int min, max;
    }

    struct Obstacle
    {
        public Transform root;
        public Vector2 min, max;
        public Vector2Int cell;
    }

    static readonly string[] SurfaceGroups = { "Ground", "Ground_0", "Terrain/Surface" };
    static readonly string[] HiddenGroups = { "Terrain/Shore", "ShoreRocks" };
    /// <summary>Üzerinde yürünen geçitler: adı bunlardan biriyle başlayan (veya böyle bir objenin altındaki) collider'lar.
    /// Ray hatları bilerek dahil değil; oyuncu raylara çıkamaz.</summary>
    static readonly string[] CrossingNames = { "Bridge", "Pier" };
    static readonly HashSet<string> IgnoredRoots = new HashSet<string>
        { RootName, MountainBuilder.RootName, "Main Camera", "CinemachineCamera", "Directional Light", "Global Volume", "Player", "Island_Fog", "SeaEnvironmentStylized" };

    // =====================================================================
    // Menu
    // =====================================================================
    [MenuItem("Cloud Harvest/World/Beautify World (Rebuild Scenery)")]
    public static void MenuBuild()
    {
        if (EditorApplication.isPlaying) { Debug.LogError("[World] Play modundayken çalıştırılamaz."); return; }
        Build();
    }

    [MenuItem("Cloud Harvest/World/Remove World Scenery")]
    public static void MenuRemove()
    {
        if (EditorApplication.isPlaying) return;
        Remove(SceneManager.GetActiveScene());
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    /// <summary>Unity.exe -batchmode -executeMethod WorldBeautifier.Batch [-captureOut klasör] [-saveScene]</summary>
    public static void Batch()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var args = new List<string>(System.Environment.GetCommandLineArgs());
        if (args.Contains("-removeScenery")) Remove(scene); else Build();
        string dir = WorldCapture.Arg("-captureOut");
        if (dir != null) WorldCapture.Capture(dir);
        if (args.Contains("-saveScene"))
        {
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }
        EditorApplication.Exit(0);
    }

    // =====================================================================
    // Build / remove
    // =====================================================================
    public static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        Remove(scene);
        ClearPrefabCache();
        var rng = new System.Random(Seed);
        seedX = 2000f + (float)rng.NextDouble() * 500f;
        seedZ = 3000f + (float)rng.NextDouble() * 500f;

        var rootGo = new GameObject(RootName);
        var info = rootGo.AddComponent<WorldScenery>();
        Transform root = rootGo.transform;

        var islands = CollectIslands(scene);
        if (islands.Count == 0)
        {
            Debug.LogWarning("[World] Sahnede ada bulunamadı.");
            Object.DestroyImmediate(rootGo);
            return;
        }
        foreach (var isl in islands)
            foreach (string path in HiddenGroups)
            {
                var t = isl.root.transform.Find(path);
                if (!t || !t.gameObject.activeSelf) continue;
                t.gameObject.SetActive(false);
                info.hiddenObjects.Add(t.gameObject);
            }

        // Ada kenarındaki 1 m çukur "çentik" küpleri: artık bariyerin dışında kalıyor, çim şeridi üstünü kapatıyor.
        int hiddenLow = 0;
        foreach (var isl in islands)
            foreach (var low in isl.lowTiles)
            {
                if (isl.cells.Contains(low.Value) || !low.Key.activeSelf) continue;
                low.Key.SetActive(false);
                info.hiddenObjects.Add(low.Key);
                hiddenLow++;
            }
        // ... ve o çentiklerin altındaki yan küpler (ada gövdesinin dışına taşıp uçurumdan çıkıntı yapıyorlar)
        foreach (var isl in islands)
        {
            Transform cliffs = isl.root.transform.Find("Terrain/Cliffs");
            if (!cliffs) continue;
            foreach (Transform cube in cliffs)
            {
                if (!cube.gameObject.activeSelf || !MeshBounds(cube, out Bounds b)) continue;
                if (isl.cells.Contains(new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.z)))) continue;
                cube.gameObject.SetActive(false);
                info.hiddenObjects.Add(cube.gameObject);
                hiddenLow++;
            }
        }
        if (hiddenLow > 0) Debug.Log($"[World] {hiddenLow} kenar çukuru küpü gizlendi.");

        var obstacles = CollectObstacles(scene);
        var islandCells = new HashSet<Vector2Int>();
        foreach (var isl in islands) islandCells.UnionWith(isl.cells);
        HashSet<Vector2Int> crossing = CollectCrossingCells(scene, islandCells);
        var solid = new HashSet<Vector2Int>(islandCells); // gerçekten üzerinde durulabilen hücreler
        solid.UnionWith(crossing);
        var walkable = new HashSet<Vector2Int>(solid);     // kamera kuralı için (köprü görselleri dahil)
        CollectBridgeCells(scene, walkable);

        PrepareFolders();
        Material terrainMat = TerrainMaterial();

        // Bariyerler manzaradan ÖNCE: yürünebilirlik testi yalnızca mevcut dünyaya bakar.
        Transform barriers = Child(root, "Barriers");
        Physics.SyncTransforms();
        foreach (var isl in islands) BuildBarrier(isl.root.name, isl.cells, solid, barriers);
        BuildBarrier("Crossings", crossing, solid, barriers);
        VerifyCrossings(islands, crossing, solid);

        Transform islandsT = Child(root, "Islands");
        var grids = new List<Grid>();
        var islets = new List<Blob>();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var isl in islands)
            {
                Grid g = BuildIslandGrid(isl, obstacles, walkable);
                grids.Add(g);
                Mesh mesh = BuildBodyMesh(g, 0.45f, 0f, isl.root.name + "_Body");
                AssetDatabase.CreateAsset(mesh, $"{MeshDir}/{isl.root.name}_Body.asset");
                GameObject go = MeshObject(isl.root.name + "_Scenery", islandsT, mesh, terrainMat);
                Decorate(g, Child(go.transform, "Decor"), rng, ThemeFor(isl.root.name));
            }
            BuildIslets(Child(root, "Islets"), islands, grids, obstacles, walkable, rng, terrainMat, out islets);
            BuildClouds(Child(root, "Clouds"), islands, grids, islets, rng);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        ApplyAtmosphere(info);
        ReportMissingPrefabs();
        RaiseMineHills();
        Undo.RegisterCreatedObjectUndo(rootGo, "Beautify World");
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[World] Manzara kuruldu: {islands.Count} ada, {islets.Count} adacık, obje={spawned}.");
    }

    public static void Remove(Scene scene)
    {
        foreach (var go in scene.GetRootGameObjects())
        {
            if (go.name != RootName) continue;
            var info = go.GetComponent<WorldScenery>();
            if (info)
            {
                foreach (var hidden in info.hiddenObjects)
                    if (hidden) hidden.SetActive(true);
                RestoreAtmosphere(info);
            }
            Object.DestroyImmediate(go);
        }
    }

    static void PrepareFolders()
    {
        if (AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.DeleteAsset(MeshDir);
        Directory.CreateDirectory(MeshDir);
        AssetDatabase.Refresh();
    }

    static Material TerrainMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(TerrainMatPath);
        if (mat) return mat;
        var shader = Shader.Find("Cloud Harvest/Scenery Terrain");
        if (!shader) { Debug.LogError("[World] Scenery Terrain shader bulunamadı."); shader = Shader.Find("Universal Render Pipeline/Lit"); }
        mat = new Material(shader);
        const string tex = "Assets/Models/KUBIKOS - World/Textures/";
        // Paketin çimen/toprak dokuları küp açılımı (döşenemez); orta yüzü kesip döşenebilir kopya üret.
        var face = new Rect(0.30f, 0.52f, 0.18f, 0.18f);
        mat.SetTexture("_GrassTex", BakeTileable(tex + "Grass_D.png", GenDir + "/Textures/GrassTile.png", face));
        mat.SetTexture("_SoilTex", BakeTileable(tex + "Soil_D.png", GenDir + "/Textures/SoilTile.png", face));
        mat.SetTexture("_RockTex", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "Rocks_D.png"));
        mat.SetColor("_GrassTint", new Color(0.92f, 0.97f, 0.90f));
        mat.SetColor("_RockTint", new Color(1.30f, 1.36f, 1.52f));
        mat.SetFloat("_RockTiling", 0.55f);
        AssetDatabase.CreateAsset(mat, TerrainMatPath);
        return mat;
    }

    static Texture2D BakeTileable(string sourcePath, string targetPath, Rect uv)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
        if (existing) return existing;
        var source = AssetDatabase.LoadAssetAtPath<Texture2D>(sourcePath);
        if (!source) return null;

        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var full = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        full.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        full.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        const int size = 256;
        Color Crop(int x, int y) => full.GetPixelBilinear(uv.x + (x + 0.5f) / size * uv.width, uv.y + (y + 0.5f) / size * uv.height);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // kenarlara yaklaşınca yarım kaydırılmış kopyaya geç: karo sınırında dikiş kalmaz
                float edge = 1f - Mathf.Max(Mathf.Abs((x + 0.5f) / size - 0.5f), Mathf.Abs((y + 0.5f) / size - 0.5f)) * 2f;
                Color a = Crop(x, y), b = Crop((x + size / 2) % size, (y + size / 2) % size);
                Color c = Color.Lerp(b, a, Smooth(edge / 0.3f));
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        var tile = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tile.SetPixels(pixels);
        tile.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
        File.WriteAllBytes(targetPath, tile.EncodeToPNG());
        Object.DestroyImmediate(full);
        Object.DestroyImmediate(tile);
        AssetDatabase.ImportAsset(targetPath, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(targetPath);
    }

    // =====================================================================
    // Scene analysis
    // =====================================================================
    static List<Island> CollectIslands(Scene scene)
    {
        var result = new List<Island>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.activeSelf || root.name == RootName) continue;
            if (!root.name.Contains("Island") && root.name != "Camping_Area") continue;
            var isl = new Island { root = root };
            int low = 0;
            foreach (string path in SurfaceGroups)
            {
                Transform group = root.transform.Find(path);
                if (!group) continue;
                foreach (Transform tile in group)
                {
                    if (!tile.gameObject.activeInHierarchy || !tile.name.StartsWith("Cube_")) continue;
                    if (!MeshBounds(tile, out Bounds b)) continue;
                    if (b.max.y < WalkY - 0.1f)
                    {
                        low++;
                        isl.lowTiles.Add(new KeyValuePair<GameObject, Vector2Int>(tile.gameObject, new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.z))));
                        continue;
                    }
                    for (int x = Mathf.FloorToInt(b.min.x + 0.1f); x <= Mathf.FloorToInt(b.max.x - 0.1f); x++)
                        for (int z = Mathf.FloorToInt(b.min.z + 0.1f); z <= Mathf.FloorToInt(b.max.z - 0.1f); z++)
                            isl.cells.Add(new Vector2Int(x, z));
                }
            }
            if (isl.cells.Count < 4) continue;
            FillHoles(isl);
            Debug.Log($"[World] {root.name}: {isl.cells.Count} yürünebilir hücre, {low} alçak küp, sınır {isl.min}..{isl.max}");
            result.Add(isl);
        }
        return result;
    }

    public struct EdgeSample
    {
        public string island;
        public Vector2Int cell, dir;
        public bool open; // kenarın ötesinde yürünebilir yüzey (köprü, iskele) var
    }

    /// <summary>Tüm adaların dış kenarlarını (hücre + dışa bakan yön) döndürür; yürüme testi kullanır.</summary>
    public static List<EdgeSample> CollectEdges(Scene scene)
    {
        Physics.SyncTransforms();
        var result = new List<EdgeSample>();
        var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        List<Island> islands = CollectIslands(scene);
        var solid = new HashSet<Vector2Int>();
        foreach (Island isl in islands) solid.UnionWith(isl.cells);
        HashSet<Vector2Int> crossing = CollectCrossingCells(scene, solid);
        solid.UnionWith(crossing);
        System.Comparison<Vector2Int> order = (a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
        foreach (Island isl in islands)
        {
            var cells = new List<Vector2Int>(isl.cells);
            cells.Sort(order);
            foreach (var c in cells)
                foreach (var d in dirs)
                    if (!isl.cells.Contains(c + d))
                        result.Add(new EdgeSample { island = isl.root.name, cell = c, dir = d, open = solid.Contains(c + d) });
        }
        var bridgeCells = new List<Vector2Int>(crossing);
        bridgeCells.Sort(order);
        foreach (var c in bridgeCells)
            foreach (var d in dirs)
                if (!solid.Contains(c + d))
                    result.Add(new EdgeSample { island = "Kopru_ve_Iskeleler", cell = c, dir = d, open = false });
        return result;
    }

    static void FillHoles(Island isl)
    {
        var min = new Vector2Int(int.MaxValue, int.MaxValue);
        var max = new Vector2Int(int.MinValue, int.MinValue);
        foreach (var c in isl.cells) { min = Vector2Int.Min(min, c); max = Vector2Int.Max(max, c); }
        isl.min = min; isl.max = max;
        var outside = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        var start = new Vector2Int(min.x - 1, min.y - 1);
        outside.Add(start); queue.Enqueue(start);
        var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in dirs)
            {
                var q = c + d;
                if (q.x < min.x - 1 || q.y < min.y - 1 || q.x > max.x + 1 || q.y > max.y + 1) continue;
                if (isl.cells.Contains(q) || !outside.Add(q)) continue;
                queue.Enqueue(q);
            }
        }
        for (int x = min.x; x <= max.x; x++)
            for (int z = min.y; z <= max.y; z++)
            {
                var c = new Vector2Int(x, z);
                if (!outside.Contains(c)) isl.cells.Add(c);
            }
    }

    static List<Obstacle> CollectObstacles(Scene scene)
    {
        var list = new List<Obstacle>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.activeSelf || IgnoredRoots.Contains(root.name)) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                Bounds b = r.bounds;
                if (b.max.y < -4.6f || b.min.y > 9f) continue;
                list.Add(new Obstacle
                {
                    root = root.transform,
                    min = new Vector2(b.min.x, b.min.z),
                    max = new Vector2(b.max.x, b.max.z),
                    cell = new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.z))
                });
            }
        }
        return list;
    }

    /// <summary>Köprü parçaları da "üzerinde yüründüğü" için kamera kuralına dahil edilir.</summary>
    static void CollectBridgeCells(Scene scene, HashSet<Vector2Int> walkable)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.activeSelf || IgnoredRoots.Contains(root.name)) continue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            {
                bool bridge = false;
                Transform t = r.transform;
                for (int up = 0; up < 3 && t && !bridge; up++, t = t.parent)
                    bridge = t.name.StartsWith("Bridge");
                if (!bridge) continue;
                Bounds b = r.bounds;
                walkable.Add(new Vector2Int(Mathf.FloorToInt(b.center.x), Mathf.FloorToInt(b.center.z)));
            }
        }
    }

    static readonly Vector3[] BoxSigns =
    {
        new Vector3(-1,-1,-1), new Vector3(1,-1,-1), new Vector3(-1,1,-1), new Vector3(1,1,-1),
        new Vector3(-1,-1,1), new Vector3(1,-1,1), new Vector3(-1,1,1), new Vector3(1,1,1)
    };

    static bool MeshBounds(Transform t, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>(false))
        {
            Mesh m = mf.sharedMesh;
            if (!m) continue;
            Bounds lb = m.bounds;
            Matrix4x4 mat = mf.transform.localToWorldMatrix;
            foreach (var s in BoxSigns)
            {
                Vector3 p = mat.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, s));
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
            }
        }
        return any;
    }

    // =====================================================================
    // Edge barriers
    // =====================================================================
    /// <summary>cells kümesinin dış kenarlarına görünmez duvar örer; komşusu passable olan kenarlar açık kalır.</summary>
    static void BuildBarrier(string name, HashSet<Vector2Int> cells, HashSet<Vector2Int> passable, Transform parent)
    {
        var go = new GameObject(name + "_EdgeBarrier") { layer = 2 }; // Ignore Raycast
        go.transform.SetParent(parent, false);
        go.isStatic = true;

        // dir: 0 = +x, 1 = -x, 2 = +z, 3 = -z ; anahtar (dir, sabit koordinat) -> kenar boyunca konumlar
        var runs = new Dictionary<Vector2Int, List<int>>();
        int open = 0, closed = 0;
        var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        foreach (var c in cells)
            for (int d = 0; d < 4; d++)
            {
                Vector2Int q = c + dirs[d];
                if (cells.Contains(q)) continue;
                if (passable.Contains(q)) { open++; continue; }
                closed++;
                int fixedCoord = d == 0 ? c.x + 1 : d == 1 ? c.x : d == 2 ? c.y + 1 : c.y;
                var key = new Vector2Int(d, fixedCoord);
                if (!runs.TryGetValue(key, out var list)) runs[key] = list = new List<int>();
                list.Add(d < 2 ? c.y : c.x);
            }

        const float thick = 0.12f, bottom = 0.7f, top = 4.2f;
        int boxes = 0;
        foreach (var pair in runs)
        {
            int d = pair.Key.x;
            float plane = pair.Key.y + (d == 0 || d == 2 ? thick * 0.5f : -thick * 0.5f);
            var list = pair.Value;
            list.Sort();
            int s = 0;
            while (s < list.Count)
            {
                int e = s;
                while (e + 1 < list.Count && list[e + 1] == list[e] + 1) e++;
                float from = list[s], to = list[e] + 1f;
                var box = go.AddComponent<BoxCollider>();
                float mid = (from + to) * 0.5f, len = to - from;
                box.center = d < 2 ? new Vector3(plane, (bottom + top) * 0.5f, mid) : new Vector3(mid, (bottom + top) * 0.5f, plane);
                box.size = d < 2 ? new Vector3(thick, top - bottom, len) : new Vector3(len, top - bottom, thick);
                boxes++;
                s = e + 1;
            }
        }
        Debug.Log($"[World] {name} bariyeri: {closed} kapalı kenar ({boxes} kutu), {open} açık geçiş kenarı.");
    }

    static readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    static bool IsCrossing(Transform t)
    {
        for (int up = 0; up < 4 && t; up++, t = t.parent)
            foreach (string n in CrossingNames)
                if (t.name.StartsWith(n)) return true;
        return false;
    }

    /// <summary>Köprü / iskele gibi geçitlerin gerçekten üzerinde durulabilen hücreleri (ada hücreleri hariç).</summary>
    static HashSet<Vector2Int> CollectCrossingCells(Scene scene, HashSet<Vector2Int> islandCells)
    {
        Physics.SyncTransforms();
        var result = new HashSet<Vector2Int>();
        var tested = new HashSet<Vector2Int>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (!root.activeSelf || root.name == RootName) continue;
            foreach (var col in root.GetComponentsInChildren<Collider>(false))
            {
                if (col.isTrigger || !col.enabled || !IsCrossing(col.transform)) continue;
                Bounds b = col.bounds;
                if (b.max.y < WalkY - 0.25f || b.min.y > WalkY + 0.25f) continue;
                for (int x = Mathf.FloorToInt(b.min.x); x <= Mathf.FloorToInt(b.max.x); x++)
                    for (int z = Mathf.FloorToInt(b.min.z); z <= Mathf.FloorToInt(b.max.z); z++)
                    {
                        var c = new Vector2Int(x, z);
                        if (islandCells.Contains(c) || !tested.Add(c)) continue;
                        if (CrossingCoverage(c) >= 6) result.Add(c);
                    }
            }
        }
        return result;
    }

    /// <summary>Hücrenin 3x3 örnek noktasından kaçında yürüme seviyesinde geçit yüzeyi var (0..9).</summary>
    static int CrossingCoverage(Vector2Int c)
    {
        int covered = 0;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                var origin = new Vector3(c.x + 0.5f + i * 0.3f, 3.2f, c.y + 0.5f + j * 0.3f);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuffer, 2.6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                for (int h = 0; h < count; h++)
                    if (Mathf.Abs(hitBuffer[h].point.y - WalkY) < 0.25f && hitBuffer[h].normal.y > 0.5f && IsCrossing(hitBuffer[h].collider.transform))
                    {
                        covered++;
                        break;
                    }
            }
        return covered;
    }

    /// <summary>Geçit hücrelerinden komşu yürünebilir hücrelere kapsül süpürür (bariyer yolu kesmemeli) ve
    /// hangi adalara yürüyerek ulaşılabildiğini raporlar.</summary>
    static void VerifyCrossings(List<Island> islands, HashSet<Vector2Int> crossing, HashSet<Vector2Int> solid)
    {
        Physics.SyncTransforms();
        var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        int links = 0, blocked = 0;
        foreach (var c in crossing)
            foreach (var d in dirs)
            {
                if (!solid.Contains(c + d)) continue;
                links++;
                Vector3 feet = new Vector3(c.x + 0.5f, WalkY + 0.3f, c.y + 0.5f);
                if (Physics.CapsuleCast(feet, feet + Vector3.up * 0.7f, 0.25f, new Vector3(d.x, 0f, d.y), 1f, 1 << 2, QueryTriggerInteraction.Ignore))
                {
                    blocked++;
                    Debug.LogError($"[World] Köprü geçişi bariyerle kapanmış: hücre {c} -> {c + d}");
                }
            }
        Debug.Log($"[World] Köprü kontrolü: {crossing.Count} geçit hücresi, {links} geçiş denendi, {blocked} kapalı.");

        // İlk adadan (Kamp) yürüyerek ulaşılabilen adalar
        var seen = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        foreach (var c in islands[0].cells) { seen.Add(c); queue.Enqueue(c); break; }
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in dirs)
                if (solid.Contains(c + d) && seen.Add(c + d)) queue.Enqueue(c + d);
        }
        var reached = new List<string>();
        var unreached = new List<string>();
        foreach (var isl in islands)
        {
            bool any = false;
            foreach (var c in isl.cells) { any = seen.Contains(c); break; }
            (any ? reached : unreached).Add(isl.root.name);
        }
        Debug.Log($"[World] {islands[0].root.name} adasından yürüyerek ulaşılan adalar: {string.Join(", ", reached)}" +
                  (unreached.Count > 0 ? $" | köprüsü olmayan: {string.Join(", ", unreached)}" : ""));
    }

    // =====================================================================
    // Atmosphere
    // =====================================================================
    static void ApplyAtmosphere(WorldScenery info)
    {
        Light sun = RenderSettings.sun;
        if (!sun)
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        var fog = Object.FindFirstObjectByType<IslandFogSettings>();

        info.hasPrevious = true;
        if (sun) { info.previousSunColor = sun.color; info.previousSunIntensity = sun.intensity; }
        info.previousAmbientMode = RenderSettings.ambientMode;
        info.previousAmbientSky = RenderSettings.ambientSkyColor;
        info.previousAmbientEquator = RenderSettings.ambientEquatorColor;
        info.previousAmbientGround = RenderSettings.ambientGroundColor;
        if (fog) { info.previousFogTop = fog.topHeight; info.previousFogDensity = fog.density; }

        if (sun)
        {
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 1.75f;
            EditorUtility.SetDirty(sun);
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(0.60f, 0.64f, 0.70f);
        RenderSettings.ambientGroundColor = new Color(0.46f, 0.50f, 0.58f);

        if (fog)
        {
            fog.topHeight = FogTop;
            fog.density = 1.5f;
            fog.enabled = false; fog.enabled = true; // global shader değerini hemen uygula
            EditorUtility.SetDirty(fog);
        }
        var fogMat = AssetDatabase.LoadAssetAtPath<Material>(FogMatPath);
        if (fogMat)
        {
            fogMat.SetColor("_FogColor", new Color(0.93f, 0.96f, 1f));
            fogMat.SetColor("_ShadowColor", new Color(0.60f, 0.74f, 0.95f));
            fogMat.SetColor("_HorizonColor", new Color(0.78f, 0.88f, 0.99f));
            EditorUtility.SetDirty(fogMat);
        }

        var volume = Object.FindFirstObjectByType<Volume>();
        VolumeProfile profile = volume ? volume.sharedProfile : null;
        if (profile)
        {
            var color = GetOrAdd<ColorAdjustments>(profile);
            color.contrast.Override(9f);
            color.saturation.Override(6f);
            color.colorFilter.Override(new Color(1f, 0.985f, 0.955f));
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.threshold.Override(1.0f);
                bloom.intensity.Override(0.32f);
                bloom.scatter.Override(0.6f);
            }
            if (profile.TryGet(out Vignette vignette))
            {
                vignette.intensity.Override(0.24f);
                vignette.smoothness.Override(0.35f);
            }
            EditorUtility.SetDirty(profile);
        }
    }

    static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T existing)) return existing;
        T comp = profile.Add<T>();
        comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        if (EditorUtility.IsPersistent(profile)) AssetDatabase.AddObjectToAsset(comp, profile);
        return comp;
    }

    static void RestoreAtmosphere(WorldScenery info)
    {
        if (!info.hasPrevious) return;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                l.color = info.previousSunColor;
                l.intensity = info.previousSunIntensity;
                EditorUtility.SetDirty(l);
                break;
            }
        RenderSettings.ambientMode = info.previousAmbientMode;
        RenderSettings.ambientSkyColor = info.previousAmbientSky;
        RenderSettings.ambientEquatorColor = info.previousAmbientEquator;
        RenderSettings.ambientGroundColor = info.previousAmbientGround;
        var fog = Object.FindFirstObjectByType<IslandFogSettings>();
        if (fog)
        {
            fog.topHeight = info.previousFogTop;
            fog.density = info.previousFogDensity;
            fog.enabled = false; fog.enabled = true;
            EditorUtility.SetDirty(fog);
        }
    }

    // =====================================================================
    // Helpers
    // =====================================================================
    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        return go;
    }
}
