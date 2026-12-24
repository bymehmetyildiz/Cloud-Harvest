using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Manzara süsleri: omuz/tepe bitkileri ve kayaları, yüzen adacıklar, bulutlar.
public static partial class WorldBeautifier
{
    const string K = "Assets/Models/KUBIKOS - World/Prefabs/";
    const string PlantDir = K + "TreesAndPlants/";
    const string RockDir = K + "Rocks/Blue/";
    const string CrystalDir = K + "Crystals/";
    const string CloudDir = K + "Clouds/";
    const string MedDir = "Assets/Models/Low Poly Medieval Environment Pack (35+ Props)/Prefabs/";

    static readonly string[] LeafTrees = { PlantDir + "Tree_1", PlantDir + "Tree_2", PlantDir + "Tree_2", PlantDir + "Tree_3", PlantDir + "Tree_4", PlantDir + "Tree_4" };
    static readonly string[] Pines = { MedDir + "Tree_03", MedDir + "Tree_03.1", MedDir + "Tree_03.2" };
    static readonly string[] BigRocks = { RockDir + "RockLayered_1 (1)", RockDir + "RockLayered_2 (1)", RockDir + "RockLayered_3 (1)", RockDir + "RockLayered_5 (1)", RockDir + "Rock_1 (1)", RockDir + "Rock_3 (1)", RockDir + "Rock_5 (1)" };
    static readonly string[] SmallRocks = { RockDir + "RockSmallGroupBlue1", RockDir + "RockSmallGroupBlue3", RockDir + "RockSmallGroupBlue4", RockDir + "RockSmallGroupBlue8", RockDir + "RockFlat_1 (1)", RockDir + "RockFlat_2 (1)", RockDir + "RockGround_1 (1)" };
    static readonly string[] Plants = { PlantDir + "Grass3", PlantDir + "Grass4", PlantDir + "Grass5", PlantDir + "Grass6", PlantDir + "Grass7", PlantDir + "Plant1_2", PlantDir + "Plant2_2", PlantDir + "Plant2_3", PlantDir + "Plant3_4", PlantDir + "Plant4_2", PlantDir + "LeafGroup2" };
    static readonly string[] Flowers = { PlantDir + "Flower1", PlantDir + "Flower1_3", PlantDir + "Flower2", PlantDir + "Flower2_5", PlantDir + "Flower3_6", PlantDir + "Flower4", PlantDir + "Flower4_2", PlantDir + "Flower2Group1", PlantDir + "Flower4Group1" };
    static readonly string[] Crystals = { CrystalDir + "CrystalGroupPink8", CrystalDir + "CrystalGroupBlue8", CrystalDir + "CrystalGroupPink18", CrystalDir + "CrystalGroupBlue18" };
    static readonly string[] CloudPrefabs = { CloudDir + "Cloud1", CloudDir + "Cloud2", CloudDir + "Cloud3", CloudDir + "Cloud4" };

    class Theme
    {
        public string[] trees = LeafTrees;
        public float tree = 0.11f, bigRock = 0.035f, smallRock = 0.05f, plant = 0.34f, flower = 0.15f, crystal = 0f;
        public bool lowRocks; // alçak adacıklarda da (yürüme seviyesinin altında kaldığı için) iri kaya
    }

    static Theme ThemeFor(string islandName)
    {
        if (islandName.Contains("Forest")) return new Theme { trees = Pines, tree = 0.24f, plant = 0.26f };
        if (islandName.Contains("Quarry")) return new Theme { trees = Pines, tree = 0.03f, bigRock = 0.12f, smallRock = 0.12f, plant = 0.10f, flower = 0.03f };
        if (islandName.Contains("Crystal")) return new Theme { tree = 0.04f, bigRock = 0.06f, smallRock = 0.06f, crystal = 0.07f, plant = 0.14f };
        if (islandName.Contains("Mineral")) return new Theme { tree = 0.09f, bigRock = 0.08f, smallRock = 0.08f };
        if (islandName.Contains("Ancient")) return new Theme { tree = 0.06f, bigRock = 0.09f, smallRock = 0.07f, plant = 0.18f };
        return new Theme();
    }

    // ------------------------------------------------------------------ prefab helpers
    static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Bounds> prefabBounds = new Dictionary<string, Bounds>();
    static readonly HashSet<string> missingPrefabs = new HashSet<string>();
    static int spawned;

    static void ClearPrefabCache()
    {
        prefabCache.Clear(); prefabBounds.Clear(); missingPrefabs.Clear();
        spawned = 0;
    }

    static void ReportMissingPrefabs()
    {
        if (missingPrefabs.Count > 0)
            Debug.LogWarning("[World] Bulunamayan prefab'ler (atlandı):\n" + string.Join("\n", missingPrefabs));
    }

    static GameObject LoadPrefab(string path)
    {
        if (prefabCache.TryGetValue(path, out var p)) return p;
        p = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
        prefabCache[path] = p;
        if (!p) missingPrefabs.Add(path);
        return p;
    }

    /// <summary>Prefab'in pivotuna göre (ölçek 1, dönüş 0) görsel sınırları.</summary>
    static Bounds LocalBounds(string path)
    {
        if (prefabBounds.TryGetValue(path, out var b)) return b;
        b = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
        GameObject prefab = LoadPrefab(path);
        if (prefab)
        {
            var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            tmp.transform.position = Vector3.zero;
            if (MeshBounds(tmp.transform, out Bounds wb)) b = wb;
            Object.DestroyImmediate(tmp);
        }
        prefabBounds[path] = b;
        return b;
    }

    /// <summary>
    /// Prefab'i tabanı (x, y, z) noktasına oturacak şekilde yerleştirir.
    /// width > 0 ise yatay boyutu buna, height > 0 ise yüksekliği buna ölçekler.
    /// </summary>
    static GameObject Place(string path, Transform parent, Vector3 basePos, float yaw, float scale = 1f, float width = 0f, float height = 0f)
    {
        GameObject prefab = LoadPrefab(path);
        if (!prefab) return null;
        Bounds lb = LocalBounds(path);
        if (width > 0f) scale = width / Mathf.Max(0.01f, lb.size.x, lb.size.z);
        else if (height > 0f) scale = height / Mathf.Max(0.01f, lb.size.y);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
        go.transform.SetPositionAndRotation(basePos, rot);
        go.transform.localScale = prefab.transform.localScale * scale;
        // tabanı hedef yüksekliğe indir (pivot ortada olabilir)
        if (MeshBounds(go.transform, out Bounds wb))
            go.transform.position += new Vector3(basePos.x - wb.center.x, basePos.y - wb.min.y, basePos.z - wb.center.z);
        spawned++;
        return go;
    }

    static string Pick(System.Random rng, string[] options) => options[rng.Next(options.Length)];
    static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // ------------------------------------------------------------------ decor on a body
    static void Decorate(Grid g, Transform parent, System.Random rng, Theme theme, float density = 1f)
    {
        Transform trees = Child(parent, "Trees"), rocks = Child(parent, "Rocks"), plants = Child(parent, "Plants");
        var treeSpots = new List<Vector2>();
        float xEnd = g.x0 + (g.nx - 1) * Res, zEnd = g.z0 + (g.nz - 1) * Res;
        const float step = 0.8f;
        for (float cz = g.z0 + 1f; cz < zEnd - 1f; cz += step)
            for (float cx = g.x0 + 1f; cx < xEnd - 1f; cx += step)
            {
                float x = cx + Range(rng, 0f, step), z = cz + Range(rng, 0f, step);
                float f = g.Bil(g.f, x, z);
                if (f < 0.3f) continue;
                float d = g.Bil(g.d, x, z);
                if (d < 0.35f) continue;
                float y = g.Bil(g.h, x, z);
                float tall = g.Bil(g.tall, x, z);
                float slope = g.Grad(g.h, x, z).magnitude;
                var pos = new Vector3(x, y, z);
                double r = rng.NextDouble() / (density * step * step);

                float pTree = tall > 0.85f && f > 1.0f && d > 1.3f && slope < 0.9f ? theme.tree : 0f;
                float pBig = (tall > 0.85f || theme.lowRocks) && f > 0.9f && d > 1.2f ? theme.bigRock : 0f;
                float pSmall = f > 0.45f && d > 0.5f ? theme.smallRock : 0f;
                float pCrystal = f > 0.6f && d > 0.8f ? theme.crystal * Mathf.Lerp(0.4f, 1f, tall) : 0f;
                float pPlant = slope < 0.9f ? theme.plant : 0f;
                float pFlower = slope < 0.7f ? theme.flower : 0f;

                if (r < pTree)
                {
                    bool crowded = false;
                    foreach (var s in treeSpots)
                        if ((s - new Vector2(x, z)).sqrMagnitude < 1.7f * 1.7f) { crowded = true; break; }
                    if (crowded) continue;
                    Place(Pick(rng, theme.trees), trees, pos + Vector3.down * 0.12f, rng.Next(360), Range(rng, 0.9f, 1.45f));
                    treeSpots.Add(new Vector2(x, z));
                }
                else if ((r -= pTree) < pBig)
                    Place(Pick(rng, BigRocks), rocks, pos + Vector3.down * 0.25f, rng.Next(360), 1f, tall > 0.85f ? Range(rng, 1.2f, 2.6f) : Range(rng, 1.0f, 1.5f));
                else if ((r -= pBig) < pSmall)
                    Place(Pick(rng, SmallRocks), rocks, pos + Vector3.down * 0.08f, rng.Next(360), 1f, Range(rng, 0.45f, 0.95f));
                else if ((r -= pSmall) < pCrystal)
                    Place(Pick(rng, Crystals), rocks, pos + Vector3.down * 0.1f, rng.Next(360), 1f, Mathf.Lerp(0.5f, Range(rng, 0.8f, 1.6f), tall));
                else if ((r -= pCrystal) < pPlant)
                    Place(Pick(rng, Plants), plants, pos + Vector3.down * 0.03f, rng.Next(360), Range(rng, 0.9f, 1.35f));
                else if ((r -= pPlant) < pFlower)
                    Place(Pick(rng, Flowers), plants, pos + Vector3.down * 0.03f, rng.Next(360), Range(rng, 0.9f, 1.2f));
            }
    }

    // ------------------------------------------------------------------ floating islets
    struct Blob { public Vector2 center; public float radius; }

    /// <summary>p noktasının ada gövdelerine (omuz dahil) en yakın mesafesi (yaklaşık, temkinli).</summary>
    static float GapToIslands(List<Grid> grids, Vector2 p)
    {
        float best = float.MaxValue;
        foreach (var g in grids)
        {
            float dx = Mathf.Max(g.x0 - p.x, 0f, p.x - (g.x0 + (g.nx - 1) * Res));
            float dz = Mathf.Max(g.z0 - p.y, 0f, p.y - (g.z0 + (g.nz - 1) * Res));
            float gap = -g.Bil(g.f, p.x, p.y) + Mathf.Sqrt(dx * dx + dz * dz);
            if (gap < best) best = gap;
        }
        return best;
    }

    static float GapToObstacles(List<Obstacle> obstacles, Vector2 p, float limit)
    {
        float best = limit * limit;
        foreach (var o in obstacles)
        {
            float dx = Mathf.Max(o.min.x - p.x, 0f, p.x - o.max.x);
            float dz = Mathf.Max(o.min.y - p.y, 0f, p.y - o.max.y);
            float s = dx * dx + dz * dz;
            if (s < best) best = s;
        }
        return Mathf.Sqrt(best);
    }

    static void BuildIslets(Transform parent, List<Island> islands, List<Grid> grids, List<Obstacle> obstacles,
        HashSet<Vector2Int> walkable, System.Random rng, Material mat, out List<Blob> islets)
    {
        islets = new List<Blob>();
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var isl in islands)
        {
            min = Vector2.Min(min, isl.min);
            max = Vector2.Max(max, new Vector2(isl.max.x + 1, isl.max.y + 1));
        }
        Vector2 worldCenter = (min + max) * 0.5f;

        // --- adaların arasını ve yakın çevresini dolduran küçük adacıklar
        const int target = 30;
        for (int attempt = 0; attempt < 1500 && islets.Count < target; attempt++)
        {
            var p = new Vector2(Range(rng, min.x - 16f, max.x + 16f), Range(rng, min.y - 10f, max.y + 16f));
            float radius = Mathf.Lerp(1.9f, 4.8f, Mathf.Pow((float)rng.NextDouble(), 1.6f));
            float reach = radius * 1.45f;
            if (GapToIslands(grids, p) < reach + 1.8f) continue;
            if (GapToObstacles(obstacles, p, reach + 2f) < reach + 1.5f) continue;
            if (TooClose(islets, p, reach, 1.6f)) continue;
            bool tallOk = !BlocksCamera(walkable, p.x, p.y, reach);
            float topY = tallOk ? Range(rng, -1.4f, 0.7f) : Range(rng, -2.1f, -1.1f);
            float hill = tallOk ? Range(rng, 0.3f, 0.45f * radius + 0.5f) : Range(rng, 0.1f, 0.45f);
            MakeIslet(parent, islets, p, radius, topY, hill, tallOk, rng, mat, 1f);
        }

        // --- uzak arka plan: kuzeyde ve yanlarda büyük tepeli adalar (kamera hep kuzeye bakar)
        int far = 0;
        for (int attempt = 0; attempt < 600 && far < 11; attempt++)
        {
            float angle = Range(rng, -25f, 205f) * Mathf.Deg2Rad; // güney yayı hariç
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 half = (max - min) * 0.5f;
            float edge = Mathf.Min(half.x / Mathf.Max(Mathf.Abs(dir.x), 0.001f), half.y / Mathf.Max(Mathf.Abs(dir.y), 0.001f));
            Vector2 p = worldCenter + dir * (edge + Range(rng, 14f, 30f));
            float radius = Range(rng, 5f, 9f);
            float reach = radius * 1.45f;
            if (GapToIslands(grids, p) < reach + 5f) continue;
            if (GapToObstacles(obstacles, p, reach + 5f) < reach + 4f) continue;
            if (TooClose(islets, p, reach, 3f)) continue;
            if (BlocksCamera(walkable, p.x, p.y, reach + 2f)) continue;
            MakeIslet(parent, islets, p, radius, Range(rng, -0.5f, 2.2f), Range(rng, 2.5f, 5.5f), true, rng, mat, 1.2f);
            far++;
        }
    }

    static bool TooClose(List<Blob> blobs, Vector2 p, float reach, float gap)
    {
        foreach (var b in blobs)
            if (Vector2.Distance(b.center, p) < reach + b.radius * 1.45f + gap) return true;
        return false;
    }

    static void MakeIslet(Transform parent, List<Blob> islets, Vector2 p, float radius, float topY, float hill,
        bool tallOk, System.Random rng, Material mat, float density)
    {
        Grid g = BuildIsletGrid(p, radius, topY, hill, tallOk);
        string name = $"Islet_{islets.Count:D2}";
        Mesh mesh = BuildBodyMesh(g, 1e6f, radius, name);
        if (mesh.vertexCount < 12) { Object.DestroyImmediate(mesh); return; }
        AssetDatabase.CreateAsset(mesh, $"{MeshDir}/{name}.asset");
        GameObject go = MeshObject(name, parent, mesh, mat);
        var theme = new Theme
        {
            trees = rng.Next(3) == 0 ? Pines : LeafTrees,
            tree = radius > 2.2f ? 0.10f : 0.05f,
            bigRock = tallOk ? 0.05f : 0.09f, smallRock = 0.09f, plant = 0.36f, flower = 0.14f, lowRocks = true,
            crystal = rng.Next(6) == 0 ? 0.06f : 0f
        };
        Decorate(g, go.transform, rng, theme, density);
        var drift = go.AddComponent<CloudDrift>();
        drift.sway = Vector3.zero;
        drift.bobHeight = Range(rng, 0.06f, 0.14f);
        drift.bobSpeed = Range(rng, 0.25f, 0.5f);
        islets.Add(new Blob { center = p, radius = radius });
    }

    // ------------------------------------------------------------------ clouds
    static void BuildClouds(Transform parent, List<Island> islands, List<Grid> grids, List<Blob> islets, System.Random rng)
    {
        const string matPath = GenDir + "/SceneryCloud.mat";
        var cloudMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!cloudMat)
        {
            var shader = Shader.Find("Cloud Harvest/Scenery Cloud");
            if (!shader) { Debug.LogError("[World] Scenery Cloud shader bulunamadı."); return; }
            cloudMat = new Material(shader);
            AssetDatabase.CreateAsset(cloudMat, matPath);
        }
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var isl in islands)
        {
            min = Vector2.Min(min, isl.min);
            max = Vector2.Max(max, new Vector2(isl.max.x + 1, isl.max.y + 1));
        }
        var clouds = new List<Blob>();
        for (int attempt = 0; attempt < 2500 && clouds.Count < 70; attempt++)
        {
            var p = new Vector2(Range(rng, min.x - 30f, max.x + 30f), Range(rng, min.y - 14f, max.y + 34f));
            float width = Range(rng, 3.5f, 9f);
            float reach = width * 0.5f;
            if (GapToIslands(grids, p) < reach + 0.4f) continue;
            bool blocked = false;
            foreach (var b in islets)
                if (Vector2.Distance(b.center, p) < reach + b.radius * 1.1f) { blocked = true; break; }
            if (blocked || TooCloseClouds(clouds, p, reach)) continue;

            // Paketin bulut modelleri, kendi malzememizle (paketin shader'ı derinlik-normal geçişi yazmıyor)
            GameObject prefab = LoadPrefab(Pick(rng, CloudPrefabs));
            MeshFilter source = prefab ? prefab.GetComponentInChildren<MeshFilter>() : null;
            if (!source || !source.sharedMesh) continue;
            Bounds mb = source.sharedMesh.bounds;
            Quaternion rot = Quaternion.Euler(0f, rng.Next(360), 0f) * source.transform.rotation;
            Vector3 baseScale = source.transform.lossyScale;
            Vector3 size = Vector3.Scale(mb.size, baseScale);
            float scale = width / Mathf.Max(0.01f, size.x, size.y, size.z);
            var go = new GameObject("Cloud");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.y), rot);
            go.transform.localScale = baseScale * scale * Range(rng, 0.9f, 1.1f);
            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = cloudMat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // bulut denizinden taşar ama asla yürüme seviyesine çıkmaz
            Bounds wb = renderer.bounds;
            float topY = Mathf.Min(FogTop + wb.size.y * Range(rng, 0.5f, 0.8f), 0.1f);
            go.transform.position += new Vector3(p.x - wb.center.x, topY - wb.max.y, p.y - wb.center.z);
            spawned++;
            var drift = go.AddComponent<CloudDrift>();
            float a = Range(rng, 0f, Mathf.PI * 2f);
            drift.sway = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Range(rng, 0.4f, 1.1f);
            drift.swaySpeed = Range(rng, 0.05f, 0.12f);
            drift.bobHeight = Range(rng, 0.08f, 0.2f);
            drift.bobSpeed = Range(rng, 0.2f, 0.4f);
            clouds.Add(new Blob { center = p, radius = reach });
        }
        Debug.Log($"[World] {clouds.Count} bulut yerleştirildi.");
    }

    static bool TooCloseClouds(List<Blob> clouds, Vector2 p, float reach)
    {
        foreach (var b in clouds)
            if (Vector2.Distance(b.center, p) < (reach + b.radius) * 0.75f) return true;
        return false;
    }
}
