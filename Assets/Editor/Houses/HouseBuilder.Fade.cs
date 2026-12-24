using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Karakterin önünü kapatan bina ve ağaçlarda pencere açılması için prefablara yazılan veriler (bkz. FadeWhenBlocking).</summary>
public static partial class HouseBuilder
{
    const string TreeFadeDir = "Assets/World/SeeThrough";
    static readonly string[] TreeFolders =
    {
        "Assets/Models/KUBIKOS - World/Prefabs/TreesAndPlants",
        "Assets/Models/Low Poly Medieval Environment Pack (35+ Props)/Prefabs",
    };

    [MenuItem("Cloud Harvest/World/Set Up See-Through Window")]
    static void MenuSeeThrough()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        BuildAllPrefabs();
        int trees = SetUpTrees();
        EditorUtility.DisplayDialog("Pencere", All.Length + " bina ve " + trees + " ağaç prefabı hazır. Sahnedekiler kendiliğinden güncellendi.", "Tamam");
    }

    /// <summary>Ağaç prefablarına FadeWhenBlocking ekler; varsa verisini yeniler. Sahnedeki bütün ağaçlar prefabdan alır.</summary>
    public static int SetUpTrees()
    {
        if (!AssetDatabase.IsValidFolder(TreeFadeDir)) AssetDatabase.CreateFolder("Assets/World", "SeeThrough");
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab Tree", TreeFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!System.IO.Path.GetFileName(path).StartsWith("Tree_")) continue;
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                GameObject root = scope.prefabContentsRoot;
                var verts = new List<Vector3>();
                var tris = new List<int>();
                var materials = new List<Material>();
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    Matrix4x4 m = root.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    int first = verts.Count;
                    foreach (Vector3 v in mesh.vertices) verts.Add(m.MultiplyPoint3x4(v));
                    foreach (int t in mesh.triangles) tris.Add(first + t);
                    materials.AddRange(r.sharedMaterials);
                }
                if (verts.Count == 0) continue;
                float scale = Mathf.Max(0.0001f, Mathf.Abs(root.transform.localScale.x));
                AddFade(root, verts, new[] { tris }, materials, TreeFadeDir, 0.25f / scale);
                // İnce çamlarda büyük pencere ağacın tamamını yutar, havada bir tepe kalır
                root.GetComponent<FadeWhenBlocking>().radius = root.name.StartsWith("Tree_03") ? 1.7f : 3f;
                MakeChoppable(root, verts);
            }
            count++;
        }
        AssetDatabase.SaveAssets();
        return count;
    }

    /// <summary>Kesilebilir ve yeniden büyüyen odun kaynağı; gövdesine de tırmanılamayan dik bir çarpışma ekler.</summary>
    static void MakeChoppable(GameObject root, List<Vector3> verts)
    {
        if (!root.TryGetComponent(out Collectible c))
        {
            c = root.AddComponent<Collectible>();
            c.collectibleType = CollectibleType.Wood;
            c.amount = 5;
            c.regrowTime = 150f;
        }
        if (!c.stumpPrefab) c.stumpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreeFolders[0] + "/Stump1.prefab");
        // Statik birleştirilen mesh ölçeklenemez, fidan büyüyemez
        GameObjectUtility.SetStaticEditorFlags(root, GameObjectUtility.GetStaticEditorFlags(root) & ~StaticEditorFlags.BatchingStatic);

        // Dalları da kaplayan mesh çarpışması sık ormanda geçilmez bir duvar oluyordu (taş ocağı köprüsü kapalıydı)
        foreach (MeshCollider m in root.GetComponentsInChildren<MeshCollider>()) m.enabled = false;
        // Kök yayılması eğimli olduğu için oyuncu üstüne yürüyebiliyordu
        Transform t = root.transform;
        float bottom = float.MaxValue;
        foreach (Vector3 v in verts) bottom = Mathf.Min(bottom, v.y);
        float k = Mathf.Max(0.0001f, Mathf.Abs(t.localScale.y));
        Bounds low = default;
        bool any = false;
        foreach (Vector3 v in verts)
            if (v.y < bottom + 0.25f / k) { if (any) low.Encapsulate(v); else { low = new Bounds(v, Vector3.zero); any = true; } }
        if (!root.TryGetComponent(out CapsuleCollider trunk)) trunk = root.AddComponent<CapsuleCollider>();
        var crown = new Bounds(verts[0], Vector3.zero);
        foreach (Vector3 v in verts) crown.Encapsulate(v);
        float r = Mathf.Max(Mathf.Max(low.extents.x, low.extents.z), 0.36f * Mathf.Min(crown.extents.x, crown.extents.z));
        trunk.radius = r;
        trunk.height = 2f / k + 2 * r; // alttaki yuvarlak kısım toprağın içinde
        trunk.center = new Vector3(low.center.x, bottom - r + trunk.height / 2, low.center.z);
    }

    static void AddFade(GameObject root, List<Vector3> verts, IEnumerable<List<int>> triangles, IEnumerable<Material> materials, string folder, float size)
    {
        if (!root.TryGetComponent(out FadeWhenBlocking f)) f = root.AddComponent<FadeWhenBlocking>();
        var solid = new List<Material>();
        foreach (Material m in materials) if (m && !solid.Contains(m)) solid.Add(m);
        f.solid = solid.ToArray();
        f.faded = solid.ConvertAll(m => FadeMaterial(m, folder)).ToArray();

        // Yüzeyleri hacim hücrelerine işaretle
        var b = new Bounds(verts[0], Vector3.zero);
        foreach (Vector3 v in verts) b.Encapsulate(v);
        f.origin = b.min;
        f.sizeX = Mathf.CeilToInt(b.size.x / size) + 1;
        f.sizeZ = Mathf.CeilToInt(b.size.z / size) + 1;
        f.cellSize = new Vector3(size, b.size.y * 1.001f / FadeWhenBlocking.Layers, size);
        f.cells = new int[f.sizeX * f.sizeZ];
        float step = Mathf.Min(size, f.cellSize.y) * 0.7f;
        foreach (List<int> t in triangles)
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = verts[t[i]], ab = verts[t[i + 1]] - a, ac = verts[t[i + 2]] - a;
                float longest = Mathf.Max(ab.magnitude, Mathf.Max(ac.magnitude, (ab - ac).magnitude));
                int n = Mathf.Max(1, Mathf.CeilToInt(longest / step));
                for (int x = 0; x <= n; x++)
                    for (int y = 0; y <= n - x; y++)
                    {
                        Vector3 p = a + ab * (x / (float)n) + ac * (y / (float)n) - f.origin;
                        int cell = Mathf.Max(0, (int)(p.z / size)) * f.sizeX + Mathf.Max(0, (int)(p.x / size));
                        f.cells[cell] |= 1 << Mathf.Clamp((int)(p.y / f.cellSize.y), 0, FadeWhenBlocking.Layers - 1);
                    }
            }
    }

    /// <summary>Malzemenin saydamlaşan kopyası; asıl malzemede yapılan renk ayarları her üretimde buna da geçer.</summary>
    static Material FadeMaterial(Material source, string folder)
    {
        string path = folder + "/" + source.name + "_Fade.mat";
        Shader shader = Shader.Find("Cloud Harvest/Building Fade");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = !m;
        if (isNew) m = new Material(shader);
        m.shader = shader;
        m.CopyPropertiesFromMaterial(source);
        m.SetFloat("_Fade", 1);
        if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }
}
