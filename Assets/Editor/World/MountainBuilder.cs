using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Dünyanın çevresine karlı dağlar, ana adaların yakınına da küçük yüzen adacıklar dizer.
/// Doku yok: az üçgenli birkaç dağ modeli farklı boy ve açılarla tekrar kullanılır.
/// Adacıklar "Beautify World" ile üretilen adacıkların kopyalarıdır (birkaç prefab, farklı boy ve açı).
/// Collider yoktur; oyuncu zaten ada kenarındaki bariyerleri geçemez.
/// </summary>
public static class MountainBuilder
{
    public const string RootName = "World_Mountains";
    const string Dir = "Assets/World/Mountains";
    const string MeshPath = Dir + "/Mountains.asset", MatPath = Dir + "/Mountain.mat", IsletMeshPath = Dir + "/IsletMeshes.asset";
    const int Seed = 4127, ShapeCount = 6, IsletShapes = 10, IsletCount = 95, Margin = 120;
    const float CloudLevel = -2.6f, Bury = 2.2f; // etekler bulut denizinin altında kalır

    struct Ring
    {
        public string name;
        public float minGap, maxGap, minRadius, maxRadius, minPeak, maxPeak, spacing;
        public int attempts;
    }

    // gap: en yakın adaya/köprüye uzaklık; peak: zirvenin dünya yüksekliği (yürüme zemini y = 1)
    static readonly Ring[] Rings =
    {
        new Ring { name = "Far",  minGap = 42, maxGap = 100, minRadius = 24, maxRadius = 36, minPeak = 18, maxPeak = 40, spacing = 0.58f, attempts = 5000 },
        new Ring { name = "Mid",  minGap = 27, maxGap = 44,  minRadius = 14, maxRadius = 20, minPeak = 7,  maxPeak = 15, spacing = 0.56f, attempts = 5000 },
    };

    [MenuItem("Cloud Harvest/World/Add Mountains")]
    static void Menu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int count = Build();
        EditorUtility.DisplayDialog("Dağlar", count > 0
            ? $"{count} dağ ve adacık yerleştirildi.\n\nGeri almak için Ctrl+Z, saklamak için Ctrl+S."
            : "Dağlar yerleştirilemedi, ayrıntı Console penceresinde.", "Tamam");
    }

    [MenuItem("Cloud Harvest/World/Remove Mountains")]
    static void MenuRemove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Remove();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static void Remove()
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == RootName) Undo.DestroyObjectImmediate(go);
    }

    public static int Build()
    {
        var shader = Shader.Find("Cloud Harvest/Mountain");
        if (!shader) { Debug.LogError("[Mountains] Mountain shader bulunamadı."); return 0; }
        if (!BuildGapMap(out float[,] gap, out Vector2Int origin)) { Debug.LogError("[Mountains] Sahnede ada bulunamadı."); return 0; }

        Remove();
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/World", "Mountains");
        var material = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (!material) AssetDatabase.CreateAsset(material = new Material(shader), MatPath);
        Mesh[] shapes = BuildShapes();

        var random = new System.Random(Seed);
        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var root = new GameObject(RootName);
        var placed = new List<Vector3>(); // x, z, yarıçap
        int width = gap.GetLength(0), depth = gap.GetLength(1);
        foreach (var ring in Rings)
        {
            var parent = new GameObject(ring.name).transform;
            parent.SetParent(root.transform, false);
            for (int i = 0; i < ring.attempts; i++)
            {
                int gx = random.Next(width), gz = random.Next(depth);
                float g = gap[gx, gz], radius = Range(ring.minRadius, ring.maxRadius);
                if (g < ring.minGap || g > ring.maxGap || g < radius * 0.8f + 1.5f) continue;
                var at = new Vector2(origin.x + gx + 0.5f, origin.y + gz + 0.5f);
                if (placed.Any(o => Vector2.Distance(at, new Vector2(o.x, o.y)) < (radius + o.z) * ring.spacing)) continue;

                // Adaya yakın dağ alçak kalır: oyuncunun ve komşu adanın önünü kapatmaz
                float peak = Mathf.Min(Range(ring.minPeak, ring.maxPeak), -3.2f + g * 0.6f);
                float bottom = CloudLevel - Bury;
                var go = new GameObject("Mountain");
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(new Vector3(at.x, bottom, at.y), Quaternion.Euler(0, random.Next(360), 0));
                go.transform.localScale = new Vector3(radius, peak - bottom, radius);
                go.AddComponent<MeshFilter>().sharedMesh = shapes[random.Next(shapes.Length)];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                placed.Add(new Vector3(at.x, at.y, radius));
            }
        }
        int islets = PlaceIslets(root.transform, gap, origin, placed, random);
        AssetDatabase.SaveAssetIfDirty(material);
        Undo.RegisterCreatedObjectUndo(root, "Add mountains");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Mountains] {placed.Count - islets} dağ, {islets} adacık, {root.GetComponentsInChildren<MeshFilter>().Sum(f => (int)f.sharedMesh.GetIndexCount(0) / 3)} üçgen: " +
                  string.Join(", ", root.transform.Cast<Transform>().Select(t => $"{t.name}={t.childCount}")));
        return placed.Count;
    }

    // ------------------------------------------------------------------ adacıklar

    static int PlaceIslets(Transform root, float[,] gap, Vector2Int origin, List<Vector3> placed, System.Random random)
    {
        var scenery = GameObject.Find(WorldBeautifier.RootName);
        Transform source = scenery ? scenery.transform.Find("Islets") : null;
        var templates = source ? BuildIsletPrefabs(source) : new List<(GameObject prefab, float radius, float top)>();
        if (templates.Count == 0)
        {
            Debug.LogWarning("[Mountains] Kopyalanacak adacık yok; önce Beautify World çalıştırılmalı.");
            return 0;
        }
        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        // Dağlar eteklerinden, bulutlar kenarlarından iç içe geçebilir; adacıklar birbirinden ayrı durur
        var blockers = placed.Select(m => new Vector3(m.x, m.y, m.z * 0.8f)).ToList();
        Transform clouds = scenery.transform.Find("Clouds");
        if (clouds)
            foreach (var r in clouds.GetComponentsInChildren<Renderer>())
                blockers.Add(new Vector3(r.bounds.center.x, r.bounds.center.z, Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) * 0.7f - 1.2f));

        var parent = new GameObject("Islets").transform;
        parent.SetParent(root, false);
        BuildGapMap(out float[,] shore, out Vector2Int shoreOrigin, true);
        int width = gap.GetLength(0), depth = gap.GetLength(1), count = 0;
        for (int i = 0; i < 90000 && count < IsletCount; i++)
        {
            int gx = random.Next(width), gz = random.Next(depth);
            var (prefab, baseRadius, baseTop) = templates[random.Next(templates.Count)];
            float g = gap[gx, gz], scale = Range(0.55f, 1.2f), radius = baseRadius * scale;
            if (g > 26f || g < radius + 1.8f) continue;
            // Önce oyun kamerasının gördüğü kıyı şeridi (ana adalara 15 m), kalanlar daha dışarıya
            int sx = Mathf.Clamp(gx + origin.x - shoreOrigin.x, 0, shore.GetLength(0) - 1), sz = Mathf.Clamp(gz + origin.y - shoreOrigin.y, 0, shore.GetLength(1) - 1);
            if (count < IsletCount * 0.7f && i < 60000 && shore[sx, sz] > 15f) continue;
            float y = Range(-1.7f, 0.5f);
            // Yanındaki adada duran oyuncunun önünü kapatmasın
            if (y + baseTop * scale > g * 0.6f) continue;
            var at = new Vector2(origin.x + gx + 0.5f, origin.y + gz + 0.5f);
            if (blockers.Any(o => Vector2.Distance(at, new Vector2(o.x, o.y)) < radius + o.z + 1.5f)) continue;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(new Vector3(at.x, y, at.y), Quaternion.Euler(0, random.Next(360), 0));
            go.transform.localScale = Vector3.one * scale;
            blockers.Add(new Vector3(at.x, at.y, radius));
            placed.Add(new Vector3(at.x, at.y, radius));
            count++;
        }
        return count;
    }

    /// <summary>Sahnedeki küçük adacıklardan kalıp prefablar; pivot çim yüzeyinin ortasında.</summary>
    static List<(GameObject prefab, float radius, float top)> BuildIsletPrefabs(Transform source)
    {
        var result = new List<(GameObject, float, float)>();
        var candidates = source.Cast<Transform>()
            .Select(t => (t, filter: t.GetComponent<MeshFilter>()))
            .Where(c => c.filter && c.filter.sharedMesh && c.t.GetComponent<Renderer>().bounds.extents.x < 6f)
            .OrderBy(c => c.filter.sharedMesh.bounds.size.x).ToList();
        int shapes = Mathf.Min(IsletShapes, candidates.Count);
        for (int i = 0; i < shapes; i++)
        {
            var (original, filter) = candidates[i * candidates.Count / shapes]; // küçükten büyüğe eşit aralıkla
            Bounds body = original.GetComponent<Renderer>().bounds;
            // Kenardaki çim yüksekliği: gövdenin en geniş yerindeki noktaların en üstü
            float grass = filter.sharedMesh.vertices.Select(original.TransformPoint)
                .Where(v => new Vector2(v.x - body.center.x, v.z - body.center.z).magnitude > body.extents.x * 0.7f).Max(v => v.y);

            var go = new GameObject("Islet_" + (i + 1));
            go.transform.position = new Vector3(body.center.x, grass, body.center.z);
            var copy = Object.Instantiate(original.gameObject, original.position, original.rotation, go.transform);
            copy.name = "Body";
            Object.DestroyImmediate(copy.GetComponent<CloudDrift>());
            // Yalnızca manzara: toplanmaz, çarpılmaz
            foreach (var c in copy.GetComponentsInChildren<Collectible>(true)) Object.DestroyImmediate(c);
            foreach (var c in copy.GetComponentsInChildren<FadeWhenBlocking>(true)) Object.DestroyImmediate(c);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            var drift = go.AddComponent<CloudDrift>();
            drift.sway = Vector3.zero;
            drift.bobHeight = 0.1f;

            // Beautify World kendi mesh'lerini silip yenilediği için gövde ayrıca saklanır
            copy.GetComponent<MeshFilter>().sharedMesh = SaveMesh(IsletMeshPath, i, "IsletMeshes", "Islet_", m =>
            {
                m.Clear();
                m.indexFormat = filter.sharedMesh.indexFormat;
                m.CombineMeshes(new[] { new CombineInstance { mesh = filter.sharedMesh } }, true, false);
            });
            float top = go.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y) - grass;
            go.transform.position = Vector3.zero;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Dir}/Islet_{i + 1}.prefab");
            Object.DestroyImmediate(go);
            result.Add((prefab, Mathf.Max(body.extents.x, body.extents.z), top));
        }
        AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(IsletMeshPath));
        return result;
    }

    /// <summary>Mesh'i dosyada günceller, yoksa ekler. Unity ilk (ana) modele dosyanın adını verir.</summary>
    static Mesh SaveMesh(string path, int index, string mainName, string prefix, System.Action<Mesh> fill)
    {
        string name = index == 0 ? mainName : prefix + (index + 1);
        var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == name);
        bool isNew = !mesh;
        if (isNew) mesh = new Mesh();
        fill(mesh);
        mesh.name = name;
        if (!isNew) EditorUtility.SetDirty(mesh);
        else if (index > 0) AssetDatabase.AddObjectToAsset(mesh, path);
        else AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ------------------------------------------------------------------ boş alan haritası

    /// <summary>Her 1 m'lik hücrenin en yakın ada, köprü, ray veya adacığa uzaklığı. mainOnly: süs adacıkları sayılmaz.</summary>
    static bool BuildGapMap(out float[,] gap, out Vector2Int origin, bool mainOnly = false)
    {
        var used = new HashSet<Vector2Int>();
        void Fill(Vector3 min, Vector3 max)
        {
            for (int x = Mathf.FloorToInt(min.x); x <= Mathf.FloorToInt(max.x); x++)
                for (int z = Mathf.FloorToInt(min.z); z <= Mathf.FloorToInt(max.z); z++)
                    used.Add(new Vector2Int(x, z));
        }
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == RootName || root.name == "SeaEnvironmentStylized" || root.name == "Player") continue;
            if (mainOnly && root.name == WorldBeautifier.RootName) continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                Bounds b = r.bounds;
                if (!r.enabled || b.max.y < CloudLevel || b.min.y > 12f || r.GetComponentInParent<CloudDrift>() && r.name == "Cloud") continue;
                if (Mathf.Max(b.size.x, b.size.z) < 8f) { Fill(b.min, b.max); continue; }
                // Büyük gövdelerin (ada etekleri) kutusu değil, bulut üstündeki noktaları sayılır
                var filter = r.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                foreach (var v in filter.sharedMesh.vertices)
                {
                    Vector3 p = r.transform.TransformPoint(v);
                    if (p.y > CloudLevel) Fill(p, p);
                }
            }
        }
        foreach (var marker in Object.FindObjectsByType<PlannedIslandMarker>(FindObjectsSortMode.None))
        {
            var half = new Vector3(marker.size.x, 0, marker.size.y) * 0.5f;
            Fill(marker.transform.position - half, marker.transform.position + half);
        }

        gap = null; origin = default;
        if (used.Count == 0) return false;
        origin = new Vector2Int(used.Min(c => c.x) - Margin, used.Min(c => c.y) - Margin);
        int w = used.Max(c => c.x) + Margin - origin.x + 1, h = used.Max(c => c.y) + Margin - origin.y + 1;
        gap = new float[w, h];
        for (int x = 0; x < w; x++)
            for (int z = 0; z < h; z++)
                gap[x, z] = used.Contains(new Vector2Int(x, z) + origin) ? 0 : 9999;

        // İki geçişli uzaklık dönüşümü
        const float D = 1.41421f;
        for (int x = 0; x < w; x++)
            for (int z = 0; z < h; z++)
            {
                float v = gap[x, z];
                if (x > 0) v = Mathf.Min(v, gap[x - 1, z] + 1);
                if (z > 0) v = Mathf.Min(v, gap[x, z - 1] + 1);
                if (x > 0 && z > 0) v = Mathf.Min(v, gap[x - 1, z - 1] + D);
                if (x > 0 && z < h - 1) v = Mathf.Min(v, gap[x - 1, z + 1] + D);
                gap[x, z] = v;
            }
        for (int x = w - 1; x >= 0; x--)
            for (int z = h - 1; z >= 0; z--)
            {
                float v = gap[x, z];
                if (x < w - 1) v = Mathf.Min(v, gap[x + 1, z] + 1);
                if (z < h - 1) v = Mathf.Min(v, gap[x, z + 1] + 1);
                if (x < w - 1 && z < h - 1) v = Mathf.Min(v, gap[x + 1, z + 1] + D);
                if (x < w - 1 && z > 0) v = Mathf.Min(v, gap[x + 1, z - 1] + D);
                gap[x, z] = v;
            }
        return true;
    }

    // ------------------------------------------------------------------ modeller

    /// <summary>Birim dağlar (yarıçap 1, yükseklik 1); hepsi tek dosyada.</summary>
    static Mesh[] BuildShapes()
    {
        var shapes = new Mesh[ShapeCount];
        for (int i = 0; i < ShapeCount; i++)
        {
            var random = new System.Random(Seed + i * 31);
            shapes[i] = SaveMesh(MeshPath, i, "Mountains", "Mountain_", m => Shape(m, random));
        }
        AssetDatabase.SaveAssetIfDirty(shapes[0]);
        return shapes;
    }

    static void Shape(Mesh mesh, System.Random random)
    {
        float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
        var points = new List<Vector3>();
        var triangles = new List<int>();

        // Bir ana zirve ve ona yaslanan omuzlar
        Cone(Vector2.zero, 0.8f, 1f, 14, 6);
        int shoulders = random.Next(2, 5);
        float turn = Range(0, 6.28f);
        for (int s = 0; s < shoulders; s++)
        {
            float a = turn + s * 6.28f / shoulders + Range(-0.4f, 0.4f), size = Range(0.42f, 0.58f);
            Cone(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (1f - size), size, Range(0.42f, 0.74f), 10, 4);
        }

        void Cone(Vector2 center, float radius, float height, int sides, int rings)
        {
            int first = points.Count;
            var lean = new Vector2(Range(-0.12f, 0.12f), Range(-0.12f, 0.12f)) * radius;
            points.Add(new Vector3(center.x + lean.x, height, center.y + lean.y));
            // Dönüşümlü sırt ve oluklar
            var ridge = Enumerable.Range(0, sides).Select(j => (j % 2 == 0 ? 1f : -1f) * Range(0.35f, 1f)).ToArray();
            for (int i = 1; i <= rings; i++)
            {
                float t = i / (float)rings;
                for (int j = 0; j < sides; j++)
                {
                    float a = (j + Range(-0.22f, 0.22f)) / sides * Mathf.PI * 2f;
                    float r = radius * t * (1f + ridge[j] * 0.13f + Range(-0.05f, 0.05f));
                    float y = height * Mathf.Pow(1f - t, 1.15f);
                    if (i < rings) y += height * (ridge[j] * 0.07f * Mathf.Sin(t * Mathf.PI) + Range(-0.035f, 0.035f));
                    Vector2 p = center + lean * (1f - t) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    points.Add(new Vector3(p.x, Mathf.Clamp(y, 0, height * 0.97f), p.y));
                }
            }
            for (int j = 0; j < sides; j++)
            {
                int k = (j + 1) % sides;
                Triangle(first, first + 1 + j, first + 1 + k);
                for (int i = 0; i < rings - 1; i++)
                {
                    int a = first + 1 + i * sides, b = a + sides;
                    Triangle(a + j, b + j, b + k);
                    Triangle(a + j, b + k, a + k);
                }
            }
        }

        void Triangle(int a, int b, int c)
        {
            bool up = Vector3.Cross(points[b] - points[a], points[c] - points[a]).y > 0;
            triangles.Add(a); triangles.Add(up ? b : c); triangles.Add(up ? c : b);
        }

        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0, points.Select(p => new Vector2(p.y, 0)).ToList()); // kar sınırı bu yükseklikten okunur
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.Optimize();
    }
}
