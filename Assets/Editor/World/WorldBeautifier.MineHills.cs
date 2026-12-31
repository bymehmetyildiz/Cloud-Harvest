using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Maden girişlerinin arkasındaki tepeler: ada kenarındaki tepelerle aynı örgü ve doku, ama daha yüksek.
// Girişin o anki yerine göre kurulur; giriş taşınırsa menüden yeniden çalıştırılır.
public static partial class WorldBeautifier
{
    const string HillDir = GenDir + "/MineHills";
    const string HillSuffix = "_Hill";

    struct Hill { public string door; public float height, west, east, back; }

    static readonly Hill[] MineHills =
    {
        new Hill { door = "Quarry_Mine_Door", height = 6.6f, west = 7f, east = 7f, back = 7.5f },
        new Hill { door = "Crystal_Mine_Door", height = 7.6f, west = 7f, east = 6.5f, back = 7.5f },
    };

    [MenuItem("Cloud Harvest/Mines/Raise Hills Behind Mines")]
    public static void MenuMineHills()
    {
        int n = RaiseMineHills();
        Debug.Log(n > 0 ? $"[Mines] {n} tepe kuruldu. Sahneyi Ctrl+S ile kaydet." : "[Mines] Maden girişi ya da World_Scenery bulunamadı.");
    }

    /// <summary>Eski tepeleri kaldırıp yeniden kurar; kurulan tepe sayısını döner.</summary>
    public static int RaiseMineHills()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject world = GameObject.Find("/" + RootName);
        Transform islandsT = world ? world.transform.Find("Islands") : null;
        if (!islandsT) return 0;
        ClearPrefabCache();
        seedX = 2000f; seedZ = 3000f; // her kuruluşta aynı biçim
        Directory.CreateDirectory(HillDir);
        AssetDatabase.Refresh();

        var cells = new HashSet<Vector2Int>();
        foreach (Island isl in CollectIslands(scene)) cells.UnionWith(isl.cells);
        List<Obstacle> obstacles = CollectObstacles(scene);
        int n = 0;
        foreach (Hill hill in MineHills)
        {
            GameObject door = GameObject.Find("/" + hill.door);
            if (!door) continue;
            Transform old = islandsT.Find(hill.door + HillSuffix);
            if (old) Undo.DestroyObjectImmediate(old.gameObject);
            Raise(hill, door.transform, islandsT, cells, obstacles);
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
        return n;
    }

    static void Raise(Hill hill, Transform door, Transform islandsT, HashSet<Vector2Int> cells, List<Obstacle> obstacles)
    {
        var rng = new System.Random(Seed + hill.door.Length);
        Vector3 at = door.position;
        const int half = 13;
        var g = new Grid { x0 = Mathf.Floor(at.x) - half, z0 = Mathf.Floor(at.z) - half, nx = half * 2 * Sub + 1, nz = half * 2 * Sub + 1 };
        int count = g.nx * g.nz;
        g.d = new float[count]; g.obs = new float[count]; g.f = new float[count]; g.h = new float[count]; g.tall = new float[count];
        var tile = new float[count];

        // Köprü ve raylara (obs), giriş dışındaki karolara (tile) uzaklık
        for (int k = 0; k < count; k++) g.obs[k] = tile[k] = 1e6f;
        foreach (Obstacle o in obstacles)
        {
            if (o.root == door || cells.Contains(o.cell)) continue;
            for (int j = 0; j < g.nz; j++)
                for (int i = 0; i < g.nx; i++)
                    if (g.X(i) >= o.min.x - 0.17f && g.X(i) <= o.max.x + 0.17f && g.Z(j) >= o.min.y - 0.17f && g.Z(j) <= o.max.y + 0.17f) g.obs[j * g.nx + i] = 0;
        }
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                float x = g.X(i), z = g.Z(j);
                if (!cells.Contains(new Vector2Int(Mathf.FloorToInt(x), Mathf.FloorToInt(z)))) continue;
                Vector3 p = door.InverseTransformPoint(new Vector3(x, at.y, z));
                if (Mathf.Abs(p.x) > 2.9f || p.z < 0.7f) tile[j * g.nx + i] = 0;
            }
        Chamfer(g.obs, g.nx, g.nz);
        Chamfer(tile, g.nx, g.nz);

        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                int k = j * g.nx + i;
                float x = g.X(i), z = g.Z(j);
                Vector3 p = door.InverseTransformPoint(new Vector3(x, at.y, z));
                const float middle = 3.4f;
                float dx = p.x / (p.x < 0 ? hill.west : hill.east), dz = (p.z - middle) / (p.z < middle ? 5f : hill.back - middle + 2f);
                float q = Mathf.Sqrt(dx * dx + dz * dz) * (0.82f + 0.42f * N(x, z, 0.21f, 91f));
                // Önde kapının iki yanından öne gelir, ortada kapının kayalarına yaslanır
                float front = Mathf.Lerp(1.1f, -0.9f, Smooth((Mathf.Abs(p.x) - 2.5f) / 1.3f));
                float rise = Smooth((p.z - front) / 2.3f);
                float gap = Mathf.Min(g.obs[k] - 0.35f, tile[k] - 0.05f);
                g.f[k] = Mathf.Min((1 - q) * 6f, gap * 1.2f, (p.z - front + 0.4f) * 2);
                float dome = Mathf.Pow(Mathf.Clamp01(1.06f - q * q), 1.15f);
                float body = hill.height * dome * (0.72f + 0.55f * Fbm(x, z, 0.19f, 57f)) * rise * Mathf.Lerp(0.55f, 1, Smooth(gap / 2.2f));
                g.h[k] = 0.45f + body + (N(x, z, 1.1f, 9f) - 0.5f) * 0.35f * Mathf.Clamp01(body);
                g.d[k] = 100;
                g.tall[k] = g.obs[k] > 2.4f ? 1 : 0;
            }
        Blur(g.f, g.nx, g.nz, 1);
        Blur(g.h, g.nx, g.nz, 1);

        string name = hill.door + HillSuffix;
        Mesh mesh = BuildBodyMesh(g, 1e6f, 0, name);
        string path = $"{HillDir}/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        GameObject go = MeshObject(name, islandsT, mesh, TerrainMaterial());
        Undo.RegisterCreatedObjectUndo(go, "Raise Hills Behind Mines");

        // Tepenin adadan yüksekte kaldığı yerler süslenir; ada kenarının gömülen süsleri tepenin üstüne çıkar
        var ground = new List<MeshCollider>();
        foreach (Transform island in islandsT)
            if (island != go.transform && !island.name.EndsWith(HillSuffix) && !island.GetComponent<Collider>() && island.TryGetComponent(out MeshFilter f))
            {
                MeshCollider c = island.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh = f.sharedMesh;
                ground.Add(c);
            }
        for (int k = 0; k < count; k++)
        {
            float x = g.X(k % g.nx), z = g.Z(k / g.nx);
            Vector3 p = door.InverseTransformPoint(new Vector3(x, at.y, z));
            bool rocks = Mathf.Abs(p.x) < 3.3f && p.z < 3.1f; // girişin kendi kayaları
            if (rocks || Under(ground, x, z) > g.h[k] - 0.1f) g.d[k] = 0;
        }
        foreach (MeshCollider c in ground)
        {
            Transform decor = c.transform.Find("Decor");
            if (decor)
                foreach (Transform kind in decor)
                    foreach (Transform t in kind)
                    {
                        if (!g.Contains(t.position.x, t.position.z) || !MeshBounds(t, out Bounds b)) continue;
                        float fits = g.Bil(g.f, t.position.x, t.position.z), up = Lowest(g, b) - 0.15f - b.min.y;
                        if (fits < 0.3f || up < 0.15f)
                        {
                            // Tepe başka yere kurulunca eskisinin üstünde kalanlar adaya iner
                            float floor = Mathf.Max(Under(ground, t.position.x, t.position.z), fits > 0 ? g.Bil(g.h, t.position.x, t.position.z) : -99);
                            up = floor - 0.1f - b.min.y;
                            if (fits < -3 || floor < 0 || up > -0.3f) continue;
                        }
                        Undo.RecordObject(t, "Raise Hills Behind Mines");
                        t.position += Vector3.up * up;
                    }
        }
        foreach (MeshCollider c in ground) Object.DestroyImmediate(c);
        Theme theme = hill.door.StartsWith("Crystal")
            ? new Theme { tree = 0.03f, bigRock = 0.05f, smallRock = 0.06f, crystal = 0.09f, plant = 0.2f, flower = 0.08f }
            : new Theme { trees = Pines, tree = 0.14f, bigRock = 0.05f, smallRock = 0.1f, plant = 0.2f, flower = 0.06f };
        Transform own = Child(go.transform, "Decor");
        Decorate(g, own, rng, theme);
        // Yamaçtaki kayaların altı boşta kalmasın
        foreach (Transform t in own.Find("Rocks")) if (MeshBounds(t, out Bounds b)) t.position += Vector3.up * Mathf.Min(0, Lowest(g, b) - b.min.y);

        // Tepenin içinde kalan yüzen adacıklar gizlenir (silinmez)
        foreach (string root in new[] { "/" + RootName + "/Islets", "/" + MountainBuilder.RootName })
        {
            GameObject islets = GameObject.Find(root);
            if (!islets) continue;
            foreach (CloudDrift islet in islets.GetComponentsInChildren<CloudDrift>())
            {
                if (!islet.TryGetComponent(out MeshRenderer r) || !Touches(g, r.bounds)) continue;
                Undo.RecordObject(islet.gameObject, "Raise Hills Behind Mines");
                islet.gameObject.SetActive(false);
                Debug.Log("[Mines] Tepenin içinde kalan adacık gizlendi: " + islet.name);
            }
        }
    }

    /// <summary>Nesnenin oturduğu alandaki en alçak tepe yüksekliği.</summary>
    static float Lowest(Grid g, Bounds b)
    {
        float low = float.MaxValue;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++) low = Mathf.Min(low, g.Bil(g.h, b.center.x + i * b.extents.x * 0.6f, b.center.z + j * b.extents.z * 0.6f));
        return low;
    }

    static bool Touches(Grid g, Bounds b)
    {
        for (int i = -3; i <= 3; i++)
            for (int j = -3; j <= 3; j++)
            {
                float x = b.center.x + i * b.extents.x / 3, z = b.center.z + j * b.extents.z / 3;
                if (new Vector2(i, j).magnitude <= 3.1f && g.Contains(x, z) && g.Bil(g.f, x, z) > 0) return true;
            }
        return false;
    }

    static float Under(List<MeshCollider> ground, float x, float z)
    {
        float best = -99;
        foreach (MeshCollider c in ground)
            if (c.Raycast(new Ray(new Vector3(x, 30, z), Vector3.down), out RaycastHit hit, 60)) best = Mathf.Max(best, hit.point.y);
        return best;
    }
}
