using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Dünyanın çevresine ve adalar arasındaki geniş boşluklara karlı dağlar dizer.
/// Doku yok: az üçgenli birkaç dağ modeli farklı boy ve açılarla tekrar kullanılır.
/// Oyun kamerası aşağı baktığı için alçak zirveler ada kıyısına yakın, yüksek dağlar arkada durur.
/// Collider yoktur; oyuncu zaten ada kenarındaki bariyerleri geçemez.
/// </summary>
public static class MountainBuilder
{
    public const string RootName = "World_Mountains";
    const string Dir = "Assets/World/Mountains";
    const string MeshPath = Dir + "/Mountains.asset", MatPath = Dir + "/Mountain.mat";
    const int Seed = 4127, ShapeCount = 6, Margin = 120;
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
        new Ring { name = "Mid",  minGap = 17, maxGap = 42,  minRadius = 11, maxRadius = 17, minPeak = 5,  maxPeak = 13, spacing = 0.56f, attempts = 5000 },
        new Ring { name = "Near", minGap = 4.5f, maxGap = 19, minRadius = 3.6f, maxRadius = 8, minPeak = 0, maxPeak = 4, spacing = 0.52f, attempts = 25000 },
    };

    [MenuItem("Cloud Harvest/World/Add Mountains")]
    static void Menu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int count = Build();
        EditorUtility.DisplayDialog("Dağlar", count > 0
            ? $"{count} dağ yerleştirildi.\n\nGeri almak için Ctrl+Z, saklamak için Ctrl+S."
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
        AssetDatabase.SaveAssetIfDirty(material);
        Undo.RegisterCreatedObjectUndo(root, "Add mountains");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[Mountains] {placed.Count} dağ, {root.GetComponentsInChildren<MeshFilter>().Sum(f => (int)f.sharedMesh.GetIndexCount(0) / 3)} üçgen: " +
                  string.Join(", ", root.transform.Cast<Transform>().Select(t => $"{t.name}={t.childCount}")));
        return placed.Count;
    }

    // ------------------------------------------------------------------ boş alan haritası

    /// <summary>Her 1 m'lik hücrenin en yakın ada, köprü, ray veya adacığa uzaklığı.</summary>
    static bool BuildGapMap(out float[,] gap, out Vector2Int origin)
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
        var existing = AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().ToDictionary(m => m.name);
        var shapes = new Mesh[ShapeCount];
        for (int i = 0; i < ShapeCount; i++)
        {
            string name = i == 0 ? "Mountains" : "Mountain_" + (i + 1); // Unity ana modele dosyanın adını verir
            bool isNew = !existing.TryGetValue(name, out Mesh mesh);
            if (isNew) mesh = new Mesh { name = name };
            Shape(mesh, new System.Random(Seed + i * 31));
            if (!isNew) EditorUtility.SetDirty(mesh);
            else if (AssetDatabase.LoadMainAssetAtPath(MeshPath)) AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            else AssetDatabase.CreateAsset(mesh, MeshPath);
            shapes[i] = mesh;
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
