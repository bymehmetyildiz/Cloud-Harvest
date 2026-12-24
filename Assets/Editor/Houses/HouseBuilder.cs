using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Paket modeli kullanmadan bina üretir: her bina pahlı kutulardan ve silindirlerden kurulan mesh'lerdir.
/// Ahşap ve taş KUBIKOS dokularıdır; taban plakası yoktur, bina doğrudan küplerin üstüne oturur.
/// Binaların ön yüzü (kapısı) yerel -Z yönüne bakar, pivot zemindedir; sahnedeki yönü Facing belirler.
/// Bu dosya: menüler, prefab ve malzemeler. HouseBuilder.Geo: geometri. HouseBuilder.Parts: çatı, kapı,
/// eşya gibi ortak parçalar. HouseBuilder.Buildings: binaların kendisi.
/// </summary>
public static partial class HouseBuilder
{
    const string OutDir = "Assets/Models/CloudHarvest_Houses";
    const string KubikosTex = "Assets/Models/KUBIKOS - World/Textures/";
    const string Rts = "Assets/Models/ToonyTinyPeople/TT_RTS/TT_RTS_Standard/models/buildings/";

    class Building
    {
        public string name, replaces; // replaces: yerine geçtiği eski modelin yolu
        public int seed;
        public Action<Geo> shape;
    }

    static readonly Building[] All =
    {
        new Building { name = "Cottage_01", seed = 7, replaces = Rts + "House.FBX", shape = Cottage },
        new Building { name = "Main_Hall", seed = 21, replaces = Rts + "Temple.FBX", shape = MainHall },
        new Building { name = "Bakery", seed = 11, replaces = "Assets/Models/LowpolyBakersHouse/Prefabs/Baker_house.prefab", shape = Bakery },
        new Building { name = "Market_Hall", seed = 12, replaces = Rts + "Market.FBX", shape = Market },
        new Building { name = "Lumber_Mill", seed = 13, replaces = Rts + "LumberMill.FBX", shape = LumberMill },
        new Building { name = "Smithy", seed = 14, replaces = Rts + "Blacksmith.FBX", shape = Smithy },
        new Building { name = "Windmill", seed = 15, replaces = Rts + "Granary.FBX", shape = Windmill },
        new Building { name = "Farmhouse_01", seed = 16, replaces = Rts + "Farm.FBX", shape = Farmhouse },
        new Building { name = "Stone_Workshop", seed = 17, replaces = Rts + "Workshop.FBX", shape = StoneWorkshop },
        new Building { name = "Warehouse_01", seed = 18, replaces = "Assets/Models/free Storage House/Prefab/Storage_House.prefab", shape = Warehouse },
    };

    // ------------------------------------------------------------------ menüler

    [MenuItem("Cloud Harvest/Houses/Replace All Buildings")]
    static void MenuReplace()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        BuildAllPrefabs();
        int turned = FaceRoads();
        int n = ReplaceInScene();
        int tidied = TidyProps();
        EditorUtility.DisplayDialog("Binalar", n + " bina yenisiyle değiştirildi, " + turned + " binanın kapısı yola çevrildi, " + tidied + " eşya boş yere taşındı.\n\nEskiler silinmedi, gizlendi. Geri almak için: " +
            "Cloud Harvest > Houses > Restore Original Buildings.\n\nBeğendiysen sahneyi Ctrl+S ile kaydet.", "Tamam");
    }

    [MenuItem("Cloud Harvest/Houses/Restore Original Buildings")]
    static void MenuRestore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Debug.Log("[HouseBuilder] " + RestoreInScene() + " yeni bina kaldırıldı, eskiler geri açıldı.");
    }

    [MenuItem("Cloud Harvest/Houses/Rebuild Building Prefabs")]
    public static void BuildAllPrefabs()
    {
        try
        {
            for (int i = 0; i < All.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Binalar üretiliyor", All[i].name, i / (float)All.Length);
                BuildPrefab(All[i]);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Sahnedeki görünür eski binaları gizler, yerlerine yenilerini koyar. Tekrar çalıştırmak güvenlidir.</summary>
    public static int ReplaceInScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Replace all buildings");

        var bySource = new Dictionary<string, Building>();
        foreach (Building b in All) bySource[b.replaces] = b;

        var targets = new List<GameObject>();
        GameObject hiddenHouse = null;
        GeneratedBuilding sample = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "House" && !root.activeSelf) hiddenHouse = root;
            if (root.name == "Cottage_01") sample = root.GetComponent<GeneratedBuilding>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
                if (t.gameObject.activeInHierarchy && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && bySource.ContainsKey(SourcePath(t.gameObject)))
                    targets.Add(t.gameObject);
        }
        // Önceki "Build Sample House" menüsüyle eklenen örnek ev, gizlediği evi hatırlasın
        if (sample && hiddenHouse && sample.replaced.Count == 0)
        {
            Undo.RecordObject(sample, "Link sample house");
            sample.replaced.Add(hiddenHouse);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sample);
        }

        int count = 0;
        foreach (GameObject old in targets)
        {
            Building b = bySource[SourcePath(old)];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutDir + "/" + b.name + ".prefab");
            if (!prefab || !TryBounds(old, out Bounds was)) continue;

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Fit(go, was, Facing(b, old), Nudge(b));
            if (old.transform.parent) go.transform.SetParent(old.transform.parent, true);
            Undo.RegisterCreatedObjectUndo(go, "Place building");

            var gb = go.GetComponent<GeneratedBuilding>();
            gb.replaced.Add(old);
            PrefabUtility.RecordPrefabInstancePropertyModifications(gb);
            Undo.RecordObject(old, "Hide old building");
            old.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(old);
            count++;
            Debug.Log($"[HouseBuilder] {old.name} -> {b.name} konum={go.transform.position} yön={go.transform.eulerAngles.y:0} ölçek={go.transform.localScale.x:0.00}");
        }
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(scene);
        return count;
    }

    /// <summary>
    /// Kapının baktığı yön (Y açısı): 0 güney, 90 batı, -90 doğu. Taş yol ya da meydan binanın neresindeyse kapı oraya bakar.
    /// </summary>
    static float Facing(Building b, GameObject old)
    {
        switch (b.name)
        {
            case "Cottage_01":
            case "Warehouse_01": return 90;
            case "Bakery":
            case "Windmill": return -90;
            // Ana adada yol batıdan geliyor, ticaret adasında meydan güneyde
            case "Market_Hall": return old.transform.root.name.Contains("Trade") ? 0 : 90;
            default: return 0;
        }
    }

    /// <summary>Doğuya kaydırma: deponun makarasındaki yük, önünden geçen vagonlara çarpmasın.</summary>
    static float Nudge(Building b) => b.name == "Warehouse_01" ? 0.5f : 0f;

    /// <summary>Binayı döndürür, eski binanın kapladığı alana sığdırır ve ortalar.</summary>
    static void Fit(GameObject go, Bounds area, float yaw, float east)
    {
        Transform t = go.transform;
        t.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, yaw, 0));
        t.localScale = Vector3.one;
        TryBounds(go, out Bounds now);
        // Kapı boyu karakterle uyumlu kalsın diye ölçek sınırlı
        float s = Mathf.Clamp(Mathf.Min(area.size.x / now.size.x, area.size.z / now.size.z), 0.85f, 1.12f);
        t.localScale = Vector3.one * s;
        t.position = new Vector3(area.center.x - now.center.x * s + east, 1f, area.center.z - now.center.z * s);
    }

    /// <summary>Daha önce yerleştirilmiş binaların kapısını yola çevirir. Elle döndürülmüş binalara dokunmaz.</summary>
    public static int FaceRoads()
    {
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Face buildings to roads");
        int count = 0;
        foreach (GeneratedBuilding gb in Object.FindObjectsByType<GeneratedBuilding>(FindObjectsSortMode.None))
        {
            GameObject old = gb.replaced.Find(o => o);
            Building b = Array.Find(All, x => old && x.replaces == SourcePath(old));
            if (b == null || Mathf.Abs(Mathf.DeltaAngle(gb.transform.eulerAngles.y, 0)) > 1f) continue;
            float yaw = Facing(b, old);
            if (yaw == 0) continue;

            old.SetActive(true); // gizli objenin sınırları ölçülemez
            bool measured = TryBounds(old, out Bounds area);
            old.SetActive(false);
            if (!measured) continue;

            Undo.RecordObject(gb.transform, "Face road");
            Fit(gb.gameObject, area, yaw, Nudge(b));
            PrefabUtility.RecordPrefabInstancePropertyModifications(gb.transform);
            count++;
        }
        Undo.CollapseUndoOperations(undo);
        if (count > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return count;
    }

    public static int RestoreInScene()
    {
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Restore original buildings");
        int count = 0;
        foreach (GeneratedBuilding gb in Object.FindObjectsByType<GeneratedBuilding>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            gb.replaced.RemoveAll(o => !o);
            if (gb.replaced.Count == 0) continue; // elle eklenmiş bina: dokunma
            foreach (GameObject old in gb.replaced)
            {
                Undo.RecordObject(old, "Show old building");
                old.SetActive(true);
                PrefabUtility.RecordPrefabInstancePropertyModifications(old);
            }
            PutPropsBack(gb);
            Undo.DestroyObjectImmediate(gb.gameObject);
            count++;
        }
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return count;
    }

    static string SourcePath(GameObject go) => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);

    static bool TryBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(false))
        {
            if (any) b.Encapsulate(r.bounds); else b = r.bounds;
            any = true;
        }
        return any;
    }

    // ------------------------------------------------------------------ prefab

    static void BuildPrefab(Building b)
    {
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Models", "CloudHarvest_Houses");
        var root = new GameObject(b.name);
        var gb = root.AddComponent<GeneratedBuilding>();
        gb.stages = new GameObject[3];
        int tris = 0;
        var materials = new List<Material>();
        for (int stage = 0; stage < 3; stage++)
        {
            var g = new Geo(b.seed, stage);
            b.shape(g);
            var holder = new GameObject(stage == 2 ? "Complete" : "Stage_" + stage);
            holder.transform.SetParent(root.transform, false);
            gb.stages[stage] = holder;
            foreach (Part p in g.Parts)
            {
                if (p.verts.Count == 0) continue;
                string suffix = stage == 2 ? (p.name == null ? "" : "_" + p.name) : "_Stage" + stage;
                Mesh mesh = SaveMesh(b.name + suffix + "_Mesh", p, out List<Mat> used);
                GameObject go = holder;
                if (p.name != null)
                {
                    go = new GameObject(p.name);
                    go.transform.SetParent(holder.transform, false);
                    go.transform.localPosition = p.position;
                    go.transform.localRotation = p.rotation;
                    var mp = go.AddComponent<MovingPart>();
                    mp.motion = p.motion; mp.axis = p.axis; mp.speed = p.speed; mp.amplitude = p.amplitude;
                }
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                List<Material> mats = used.ConvertAll(Material);
                go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
                if (stage == 2) { tris += p.TriangleCount; materials.AddRange(mats); }
            }
            if (stage == 2)
            {
                foreach (Bounds c in g.Colliders)
                {
                    var col = root.AddComponent<BoxCollider>();
                    col.center = c.center;
                    col.size = c.size;
                }
                AddFade(root, g.Parts[0].verts, g.Parts[0].tris, materials, OutDir, 0.25f);
                gb.entrance = new GameObject("Entrance").transform;
                gb.entrance.SetParent(root.transform, false);
                gb.entrance.localPosition = new Vector3(g.DoorAt.x, 0, g.DoorAt.z);
                gb.entrance.localRotation = Quaternion.LookRotation(g.DoorOut);
            }
            holder.SetActive(stage == 2);
        }
        PrefabUtility.SaveAsPrefabAsset(root, OutDir + "/" + b.name + ".prefab");
        Object.DestroyImmediate(root);
        Debug.Log($"[HouseBuilder] {b.name}: {tris} üçgen");
    }

    static Mesh SaveMesh(string name, Part p, out List<Mat> used)
    {
        string path = OutDir + "/" + name + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = !mesh;
        if (isNew) mesh = new Mesh();
        used = p.Fill(mesh);
        mesh.name = name;
        MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    // ------------------------------------------------------------------ malzemeler

    enum Mat
    {
        Wood, WoodDark, WoodLight, Stone, Plaster, RoofA, RoofB, RoofC, SlateA, SlateB, ShingleA, ShingleB, ThatchA, ThatchB, BlueA, BlueB,
        Glow, Ember, Leaf, Flower, Metal, Steel, Gold, Red, Cream, Blue, Sack, Bread, Pumpkin, Water, Count
    }

    static Material Material(Mat m)
    {
        Color C(float r, float g, float b) => new Color(r, g, b);
        switch (m)
        {
            case Mat.Wood: return Lit("House_Wood", "Wood_Normal_D", Color.white, null, 0.3f, "Wood_N");
            case Mat.WoodDark: return Lit("House_Wood_Dark", "Wood_Dark_D", Color.white, null, 0.3f, "Wood_N");
            case Mat.WoodLight: return Lit("House_Wood_Light", "Wood_Light_D", Color.white, null, 0.3f, "Wood_N");
            case Mat.Stone: return Lit("House_Stone", "Stone_3_D", Color.white, null, 0.25f, "Stone_3_N");
            case Mat.Plaster: return Lit("House_Plaster", "Concrete_D", C(1.5f, 1.2f, 0.82f));
            case Mat.RoofA: return Lit("House_Roof_A", "Wood_Light_D", C(1.6f, 0.74f, 0.42f));
            case Mat.RoofB: return Lit("House_Roof_B", "Wood_Light_D", C(1.38f, 0.64f, 0.36f));
            case Mat.RoofC: return Lit("House_Roof_C", "Wood_Light_D", C(1.6f, 0.92f, 0.5f));
            case Mat.SlateA: return Lit("House_Slate_A", "Wood_Light_D", C(0.62f, 0.95f, 1.9f));
            case Mat.SlateB: return Lit("House_Slate_B", "Wood_Light_D", C(0.5f, 0.78f, 1.65f));
            case Mat.ShingleA: return Lit("House_Shingle_A", "Wood_Light_D", C(1.2f, 0.95f, 0.7f));
            case Mat.ShingleB: return Lit("House_Shingle_B", "Wood_Light_D", C(0.98f, 0.74f, 0.52f));
            case Mat.ThatchA: return Lit("House_Thatch_A", "Wood_Light_D", C(1.75f, 1.55f, 0.8f));
            case Mat.ThatchB: return Lit("House_Thatch_B", "Wood_Light_D", C(1.5f, 1.28f, 0.62f));
            case Mat.BlueA: return Lit("House_BlueTile_A", "Wood_Light_D", C(0.3f, 0.85f, 2.9f));
            case Mat.BlueB: return Lit("House_BlueTile_B", "Wood_Light_D", C(0.24f, 0.68f, 2.4f));
            case Mat.Glow: return Lit("House_Window_Glow", null, C(1f, 0.72f, 0.3f), C(1.6f, 0.85f, 0.2f));
            case Mat.Ember: return Lit("House_Ember", null, C(1f, 0.35f, 0.05f), C(2.4f, 0.65f, 0.08f));
            case Mat.Leaf: return Lit("House_Leaf", null, C(0.3f, 0.62f, 0.1f));
            case Mat.Flower: return Lit("House_Flower", null, C(0.95f, 0.35f, 0.5f));
            case Mat.Metal: return Lit("House_Iron", null, C(0.24f, 0.26f, 0.31f), null, 0.45f);
            case Mat.Steel: return Lit("House_Steel", null, C(0.72f, 0.78f, 0.84f), null, 0.55f);
            case Mat.Gold: return Lit("House_Gold", null, C(1f, 0.68f, 0.14f), C(0.12f, 0.07f, 0f), 0.6f);
            case Mat.Red: return Lit("House_Cloth_Red", null, C(0.86f, 0.17f, 0.12f));
            case Mat.Cream: return Lit("House_Cloth_Cream", null, C(0.97f, 0.9f, 0.74f));
            case Mat.Blue: return Lit("House_Cloth_Blue", null, C(0.12f, 0.36f, 0.8f));
            case Mat.Sack: return Lit("House_Sack", null, C(0.8f, 0.64f, 0.4f));
            case Mat.Bread: return Lit("House_Bread", null, C(0.85f, 0.47f, 0.15f));
            case Mat.Pumpkin: return Lit("House_Pumpkin", null, C(1f, 0.45f, 0.06f));
            default: return Lit("House_Water", null, C(0.12f, 0.45f, 0.85f), null, 0.8f);
        }
    }

    /// <summary>
    /// Malzeme ilk seferde oluşturulur; sonradan elle yapılan renk ayarları korunur.
    /// KUBIKOS'un kendi gölgelendiricisinde DepthNormals geçişi yok: onu kullanan duvarların önünü bulut sisi örtüyor.
    /// Bu yüzden KUBIKOS dokuları URP/Lit ile kullanılır.
    /// </summary>
    static Material Lit(string name, string texture, Color color, Color? emission = null, float smoothness = 0.15f, string normal = null)
    {
        string path = OutDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        color.a = 1;
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        if (texture != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KubikosTex + texture + ".png"));
        if (normal != null)
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(KubikosTex + normal + ".png"));
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emission.Value);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
