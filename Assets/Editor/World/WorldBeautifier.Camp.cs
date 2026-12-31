using UnityEditor;
using UnityEngine;

/// <summary>İlk adanın bulmaca adacıkları (düz tepeli, ada ile aynı görünüş). Yer değişirse CampPlan'daki noktalar da değişmeli.</summary>
public static partial class WorldBeautifier
{
    const string CampDir = "Assets/Models/CloudHarvest_Camp";

    [MenuItem("Cloud Harvest/World/Rebuild Camp Islets")]
    public static GameObject[] BuildCampIslets()
    {
        if (!AssetDatabase.IsValidFolder(CampDir)) AssetDatabase.CreateFolder("Assets/Models", "CloudHarvest_Camp");
        ClearPrefabCache();
        seedX = 2100;
        seedZ = 3100;
        return new[]
        {
            CampIslet("Islet_Pickaxe", new Vector2(-21.4f, -1.4f), 2.7f, 4.6f),
            CampIslet("Islet_Lanterns", new Vector2(12.8f, 0.8f), 3.2f, 1f, new Vector2(3.6f, 2.3f), new Vector2(11f, 1.2f), 0.85f),
            CampIslet("Islet_Saw", new Vector2(21.4f, 0.8f), 3.2f, -2.2f),
            CampIslet("Islet_View", new Vector2(11.2f, 10.4f), 2.8f, 3.6f),
        };
    }

    /// <summary>Yuvarlak adacık; wide verilirse a-b arası dar bir geçit de eklenir.</summary>
    static GameObject CampIslet(string name, Vector2 center, float radius, float top, Vector2 a = default, Vector2 b = default, float wide = 0)
    {
        Vector2 min = center - Vector2.one * radius, max = center + Vector2.one * radius;
        if (wide > 0) { min = Vector2.Min(min, Vector2.Min(a, b) - Vector2.one * wide); max = Vector2.Max(max, Vector2.Max(a, b) + Vector2.one * wide); }
        var g = new Grid { island = false, x0 = Mathf.Floor(min.x) - 2, z0 = Mathf.Floor(min.y) - 2 };
        g.nx = (Mathf.CeilToInt(max.x) + 2 - (int)g.x0) * Sub + 1;
        g.nz = (Mathf.CeilToInt(max.y) + 2 - (int)g.z0) * Sub + 1;
        int n = g.nx * g.nz;
        g.d = new float[n]; g.obs = new float[n]; g.f = new float[n]; g.h = new float[n]; g.tall = new float[n];
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                int k = j * g.nx + i;
                float x = g.X(i), z = g.Z(j);
                var p = new Vector2(x, z);
                float f = radius * (1 + 0.12f * (N(x, z, 0.35f, 211f) - 0.5f)) - Vector2.Distance(p, center);
                if (wide > 0)
                {
                    Vector2 ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    f = Mathf.Max(f, wide - Vector2.Distance(p, a + ab * t));
                }
                g.f[k] = f;
                g.d[k] = g.obs[k] = 100f;
                float rim = 1f - Mathf.Clamp01(f / 0.6f);
                g.h[k] = top + (N(x, z, 1f, 5f) - 0.5f) * 0.05f - rim * rim * 0.1f;
            }
        Mesh mesh = BuildBodyMesh(g, 1e6f, radius, name);
        string path = $"{CampDir}/{name}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        GameObject go = MeshObject(name, null, mesh, TerrainMaterial());
        Decorate(g, Child(go.transform, "Decor"), new System.Random(name.GetHashCode()), new Theme { trees = LeafTrees, plant = 0.16f, flower = 0.16f, bigRock = 0, smallRock = 0 }, 0.7f);
        Dress(name, g, go.transform.Find("Decor"), center, radius);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{CampDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---- Süsleme ----

    static readonly string[] Blooms = { PlantDir + "Flower2_4", PlantDir + "Flower2Group1", PlantDir + "Flower1Group", PlantDir + "Flower3", PlantDir + "Flower2_4", PlantDir + "Flower3_2", PlantDir + "Flower1Group" };
    static readonly string[] Greens = { PlantDir + "Grass4", PlantDir + "Grass5", PlantDir + "Plant1_3", PlantDir + "Plant2_2", PlantDir + "LeafGroup2" };

    /// <summary>Adacığın kenarına çiçek kuşağı, içine konusuna uygun eşyalar.</summary>
    static void Dress(string name, Grid g, Transform decor, Vector2 center, float radius)
    {
        Transform plants = decor.Find("Plants"), props = Child(decor, "Props");
        var rng = new System.Random(name.Length * 31 + 7);
        void Put(string path, float x, float z, float yaw, float scale, bool solid = true, float lift = 0)
        {
            GameObject o = Place(path, solid ? props : plants, new Vector3(x, g.Bil(g.h, x, z) - 0.02f + lift, z), yaw, scale);
            if (o && solid) Solid(o, props);
        }
        // Yürünen yerler açık kalsın: merdiven başı, asansör, geçit
        float[] gaps = name == "Islet_Pickaxe" ? new[] { -30f } : name == "Islet_Lanterns" ? new[] { 0f, 180f } : name == "Islet_Saw" ? new[] { 180f } : new[] { -101f };
        for (float a = 0; a < 360; a += 360 / (radius * 8.5f))
        {
            if (System.Array.Exists(gaps, q => Mathf.Abs(Mathf.DeltaAngle(a, q)) < 28)) continue;
            float reach = radius - Range(rng, 0.35f, 0.8f), t = (a + Range(rng, -4f, 4f)) * Mathf.Deg2Rad;
            Put(Pick(rng, rng.NextDouble() < 0.72 ? Blooms : Greens), center.x + Mathf.Cos(t) * reach, center.y + Mathf.Sin(t) * reach, rng.Next(360), Range(rng, 0.7f, 1.05f), false);
        }
        float X(float x) => center.x + x;
        float Z(float z) => center.y + z;
        if (name == "Islet_Pickaxe")
        {
            // Çiçekli bahçe: arkada bir ağaç, sandığın iki yanında çiçek tarhı
            Put(PlantDir + "Tree_2", X(-1.5f), Z(1.2f), 40, 0.9f);
            Put(RockDir + "RockSmallGroupBlue3", X(1.35f), Z(1.55f), 20, 0.8f, false);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                    Put(Blooms[(i * 2 + (side > 0 ? 1 : 0)) % Blooms.Length], X(-0.1f + side * (0.95f + 0.4f * (i % 2))), Z(1.55f - 0.42f * i), i * 77, 0.8f, false);
            for (int i = 0; i < 6; i++) Put(PlantDir + "Flower1Group", X(-1.6f + 0.35f * i), Z(-1.5f - 0.1f * (i % 3)), i * 50, 0.85f, false);
        }
        else if (name == "Islet_Saw")
        {
            // Oduncu kampı
            Put(K + "Items/Camp", X(-0.7f), Z(1.95f), 200, 0.55f);
            AddCampfire(props, new Vector3(X(0.1f), g.Bil(g.h, X(0.1f), Z(0.25f)) - 0.02f, Z(0.25f)));
            Put(K + "Items/Wood2", X(-0.55f), Z(-1.05f), 15, 1.1f);
            Put(K + "Items/Wood2", X(1.45f), Z(-0.35f), 75, 1.1f);
            Put(MedDir + "Firewood_04", X(2.4f), Z(0.55f), 80, 0.65f);
            Put(PlantDir + "Stump1", X(0.9f), Z(-1.75f), 0, 1f);
            Put(PlantDir + "Stump3", X(2.15f), Z(-1.3f), 60, 1f);
            Put(MedDir + "Tree_03", X(2.45f), Z(1.75f), 0, 0.75f);
            Put(MedDir + "Tree_03.1", X(-2.05f), Z(1.75f), 120, 0.65f);
            Put(K + "Items/Barrel", X(0.35f), Z(2.6f), 0, 0.9f);
        }
        else if (name == "Islet_Lanterns")
        {
            // Asansör iskelesi: yük bekleyen eşyalar, çit
            Put(PlantDir + "Tree_4", X(-1.6f), Z(2.1f), 0, 0.85f);
            Put(K + "Items/BarrelsGroup1", X(0.35f), Z(2.45f), 20, 1f);
            Put(K + "Items/Bag", X(-0.5f), Z(2.3f), 60, 0.9f);
            Put(K + "Items/Box", X(1.25f), Z(2.35f), 15, 1.1f);
            for (int i = -1; i <= 1; i++) Put(K + "Items/FanceWooden", X(i * 0.98f - 0.2f), Z(-2.5f + Mathf.Abs(i) * 0.12f), i * -12, 1f);
            Put(PlantDir + "Stump2", X(-1.9f), Z(-1.55f), 0, 1f);
        }
        else
        {
            Put(PlantDir + "Tree_1", X(1.35f), Z(1.35f), 0, 0.85f);
            Put(K + "Items/Flag", X(-1.5f), Z(1.5f), 0, 1.7f);
            Put(K + "Items/Wood2", X(-1.55f), Z(-0.2f), 80, 1.1f);
        }
    }

    /// <summary>Eşyanın kendi çarpışmaları yerine tek bir sade gövde koyar.</summary>
    static void Solid(GameObject o, Transform parent)
    {
        foreach (Collectible c in o.GetComponentsInChildren<Collectible>()) Object.DestroyImmediate(c); // buradakiler süs, toplanmaz
        foreach (Collider c in o.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        if (!MeshBounds(o.transform, out Bounds b)) return;
        bool tree = o.name.Contains("Tree");
        var box = new GameObject("Solid").AddComponent<BoxCollider>();
        box.transform.SetParent(parent);
        box.transform.position = new Vector3(b.center.x, b.min.y + 1, b.center.z);
        box.size = tree ? new Vector3(0.45f, 2, 0.45f) : new Vector3(b.size.x * 0.85f, 2, b.size.z * 0.85f);
    }

    // ---- Asansör ve meşale ----

    static Transform Beam(Transform parent, string model, Vector3 a, Vector3 b, float wide, float thick)
    {
        // Model x boyunca uzanır; tutucu döndürülüp ölçeklenir
        Bounds lb = LocalBounds(K + "Items/" + model);
        Transform holder = Child(parent, "Beam");
        GameObject o = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(K + "Items/" + model), holder);
        foreach (Collider c in o.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        o.transform.localPosition -= lb.center;
        Vector3 d = (b - a).normalized;
        holder.localRotation = Quaternion.LookRotation(Mathf.Abs(d.y) > 0.99f ? Vector3.forward : Vector3.Cross(d, Vector3.up), Mathf.Abs(d.y) > 0.99f ? Vector3.Cross(Vector3.forward, d) : Vector3.Cross(Vector3.Cross(d, Vector3.up), d));
        holder.localPosition = (a + b) / 2;
        holder.localScale = new Vector3((b - a).magnitude / lb.size.x, thick / lb.size.y, wide / lb.size.z);
        return holder;
    }

    static GameObject SaveCamp(GameObject o)
    {
        GameObject p = PrefabUtility.SaveAsPrefabAsset(o, $"{CampDir}/{o.name}.prefab");
        Object.DestroyImmediate(o);
        return p;
    }

    /// <summary>Orijin: platformun üst kattaki yüzünün ortası. piece: üretilmiş küçük parçalar (Rope, Pulley, LeverBase).</summary>
    public static GameObject BuildLiftFrame(System.Func<string, GameObject> piece)
    {
        ClearPrefabCache();
        Transform t = new GameObject("Lift_Frame").transform;
        const float x = -1.45f, h = 2.9f;
        for (int s = -1; s <= 1; s += 2)
        {
            float z = s * 1.2f;
            Beam(t, "Wood1", new Vector3(x, -0.4f, z), new Vector3(x, h, z), 0.24f, 0.24f);
            Beam(t, "Wood1", new Vector3(x - 0.35f, h, z), new Vector3(0.35f, h, z), 0.22f, 0.22f);
            Beam(t, "Wood1", new Vector3(x + 0.05f, h - 0.95f, z), new Vector3(x + 0.95f, h - 0.05f, z), 0.13f, 0.13f);
            GameObject wheel = (GameObject)PrefabUtility.InstantiatePrefab(piece("Pulley"), t);
            wheel.name = s < 0 ? "Pulley_1" : "Pulley_2";
            wheel.transform.localPosition = new Vector3(0, h - 0.24f, s * 1.02f);
            var post = t.gameObject.AddComponent<BoxCollider>();
            post.center = new Vector3(x, 1, z);
            post.size = new Vector3(0.3f, 2, 0.3f);
        }
        Beam(t, "Wood1", new Vector3(x, h + 0.2f, -1.5f), new Vector3(x, h + 0.2f, 1.5f), 0.22f, 0.22f);
        return SaveCamp(t.gameObject);
    }

    public static GameObject BuildLiftPlatform(System.Func<string, GameObject> piece)
    {
        ClearPrefabCache();
        Transform t = new GameObject("Lift_Platform").transform;
        for (int i = -2; i <= 2; i++) Beam(t, "Wood3", new Vector3(i * 0.4f, -0.06f, -1.08f), new Vector3(i * 0.4f, -0.06f, 1.08f), 0.385f, 0.12f);
        for (int s = -1; s <= 1; s += 2)
        {
            Beam(t, "Wood1", new Vector3(-1, -0.2f, s * 0.7f), new Vector3(1, -0.2f, s * 0.7f), 0.18f, 0.18f);
            for (int k = -1; k <= 1; k += 2)
            {
                Beam(t, "Wood1", new Vector3(k * 0.92f, 0, s * 1.02f), new Vector3(k * 0.92f, 0.62f, s * 1.02f), 0.13f, 0.13f);
            }
            Beam(t, "Wood1", new Vector3(-1, 0.54f, s * 1.02f), new Vector3(1, 0.54f, s * 1.02f), 0.1f, 0.1f);
            Beam(t, "Wood1", new Vector3(-0.98f, 0.28f, s * 1.02f), new Vector3(0.98f, 0.28f, s * 1.02f), 0.07f, 0.07f);
            GameObject rope = (GameObject)PrefabUtility.InstantiatePrefab(piece("Rope"), t);
            rope.name = s < 0 ? "Rope_1" : "Rope_2";
            rope.transform.localPosition = new Vector3(0, 0.56f, s * 1.02f);
            var rail = t.gameObject.AddComponent<BoxCollider>();
            rail.center = new Vector3(0, 1, s * 1.05f);
            rail.size = new Vector3(2, 2, 0.12f);
        }
        GameObject stand = (GameObject)PrefabUtility.InstantiatePrefab(piece("LeverBase"), t);
        stand.transform.localPosition = new Vector3(0, 0, 0.72f);
        Child(t, "Socket").localPosition = new Vector3(0, 0.46f, 0.72f);
        var box = t.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 1, 0.75f);
        box.size = new Vector3(0.6f, 2, 0.5f);
        var floor = t.gameObject.AddComponent<BoxCollider>();
        floor.center = new Vector3(0, -0.1f, 0);
        floor.size = new Vector3(2, 0.2f, 2.2f);
        CampSceneMenu.MakeMovable(t);
        return SaveCamp(t.gameObject);
    }

    /// <summary>KUBIKOS meşalesi, büyütülmüş; alevi "Fire" altındadır.</summary>
    public static GameObject BuildTorch()
    {
        ClearPrefabCache();
        const float size = 3;
        Transform t = new GameObject("Torch").transform;
        GameObject o = Place(K + "Items/Torch", t, Vector3.zero, 0, size);
        foreach (Collider c in o.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        Transform fire = Child(t, "Fire");
        AddFlame(fire, new Vector3(0, 0.4f * size - 0.12f, 0), 0.42f, 4.5f, false);
        return SaveCamp(t.gameObject);
    }

    /// <summary>Sahnedeki kamp ateşinin odunlarına alev koyar; ateşle birlikte taşınır.</summary>
    public static GameObject LightCampfire(Transform fire)
    {
        Bounds wood = fire.GetComponent<Renderer>().bounds;
        var at = new Vector3(wood.center.x, wood.min.y + 0.22f, wood.center.z);
        AddFlame(fire, fire.InverseTransformPoint(at), 0.68f / fire.lossyScale.x, 5, true);
        GameObject flame = fire.Find("Flame").gameObject;
        ParticleSystem.MainModule m = flame.GetComponent<ParticleSystem>().main;
        m.startColor = new Color(1f, 0.36f, 0.07f); // açık renkli zeminde sarıya kaçmasın
        return flame;
    }

    /// <summary>Cartoon FX alevi; ışığı ve titremesi içindedir.</summary>
    static void AddFlame(Transform parent, Vector3 at, float scale, float range, bool smoke)
    {
        const string path = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR Fire.prefab";
        var flame = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), parent);
        flame.name = "Flame";
        flame.transform.localPosition = at;
        flame.transform.localScale = Vector3.one * scale;
        foreach (ParticleSystem p in flame.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule m = p.main;
            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SmallFlame(r.sharedMaterial);
            if (p.transform == flame.transform) m.startColor = new Color(1f, 0.45f, 0.1f); // özgün rengi bu ışıkta limon sarısına kaçıyor
            if (p.name != "Smoke") continue;
            p.gameObject.SetActive(smoke);
            // Duman arkasındakileri kapatmasın
            p.transform.localScale = Vector3.one * 0.45f;
            ParticleSystem.EmissionModule e = p.emission;
            e.rateOverTimeMultiplier *= 0.35f;
        }
        // Işığın gücünü ve menzilini efektin kendisi oynatır
        var so = new SerializedObject(flame.GetComponent<CartoonFX.CFXR_Effect>());
        SerializedProperty light = so.FindProperty("animatedLights").GetArrayElementAtIndex(0);
        light.FindPropertyRelative("intensityStart").floatValue = 2;
        light.FindPropertyRelative("intensityEnd").floatValue = 4;
        light.FindPropertyRelative("rangeStart").floatValue = range * 0.8f;
        light.FindPropertyRelative("rangeEnd").floatValue = range;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Paketteki malzeme bir metre içindeki yüzeylere göre silikleşir; küçük alevde görünmez olmasın diye kopyası ayarlanır.</summary>
    static Material SmallFlame(Material source)
    {
        string path = $"{CampDir}/Small {source.name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) AssetDatabase.CreateAsset(m = new Material(source), path);
        m.CopyPropertiesFromMaterial(source);
        if (m.GetFloat("_HdrMultiply") > 4) m.SetFloat("_HdrMultiply", 4);
        m.SetFloat("_UseSP", 0);
        m.DisableKeyword("_FADING_ON");
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Kamp ateşi: KUBIKOS odunları, üstünde aynı alev.</summary>
    static void AddCampfire(Transform props, Vector3 at)
    {
        GameObject o = Place(K + "Items/FirePlace", props, at, 30);
        PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (ParticleSystem p in o.GetComponentsInChildren<ParticleSystem>(true)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (Light l in o.GetComponentsInChildren<Light>(true)) if (l) Object.DestroyImmediate(l.gameObject);
        Solid(o, props);
        AddFlame(props, at + Vector3.up * 0.05f, 0.6f, 5, true);
    }
}
