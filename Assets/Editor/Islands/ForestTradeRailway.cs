using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class IslandBuilder
{
    const string TimberLine = "Forest_To_Trade_Railway";
    const string TimberBeam = CubeDir + "Cube_Wood_Dark.prefab";

    [MenuItem("Cloud Harvest/Islands/Build Forest to Trade Railway")]
    static void BuildTimberLine()
    {
        if (!CanBuild()) return;
        var forest = FindRoot(ForestRootName);
        var trade = FindRoot(TradeRootName);
        var surface = forest ? forest.transform.Find("Terrain/Surface") : null;
        var pier = trade ? trade.transform.Find("Pier/Deck") : null;
        if (!surface || !pier || pier.childCount == 0)
        {
            Debug.LogWarning("[Islands] Önce Orman Adası ve Ticaret İskelesi kurulmalı.");
            return;
        }

        Transform shore = null;
        foreach (Transform tile in surface)
            if (Mathf.Abs(tile.localPosition.x - 0.5f) < 0.05f &&
                (!shore || tile.position.z > shore.position.z)) shore = tile;
        var dock = RendererBounds(pier.gameObject);
        if (!shore || !dock.HasValue) return;
        ClearCaches();
        if (!Load(TimberBeam) || !Load(ItemDir + "Railway.prefab")) { ReportMissing(); return; }
        MeasureCube();
        MeasureRail();
        DetectWater();
        Vector3 start = shore.position + new Vector3(0, Surface(0), 0.5f);
        Vector3 finish = new Vector3(dock.Value.min.x - 1.8f, start.y, dock.Value.max.z - 2.5f);
        float radius = Mathf.Min(20f, finish.z - start.z - 3f, finish.x - start.x - 5f);
        if (radius < 5f)
        {
            Debug.LogWarning("[Islands] Kuzey kıyı hattı için yeterli dönüş alanı yok.");
            return;
        }
        if (!ConfirmReplace(TimberLine)) return;

        var root = new GameObject(TimberLine);
        Undo.RegisterCreatedObjectUndo(root, "Build Forest to Trade Railway");
        var deck = Group(root.transform, "TimberViaduct");
        var rails = Group(deck, "Rails");
        var bents = Group(deck, "Trestles");
        var route = Group(root.transform, "WagonRoute_ToTradePier").gameObject.AddComponent<WagonRoute>();
        route.routeOpen = true;
        route.requiredConnection = deck.gameObject;
        float approach = finish.z - start.z - radius;
        float arc = Mathf.PI * radius / 2f;
        float length = approach + arc + finish.x - start.x - radius;
        Vector3 At(float d)
        {
            if (d <= approach) return start + Vector3.forward * d;
            if (d >= approach + arc) return new Vector3(start.x + radius + d - approach - arc, start.y, finish.z);
            float a = (d - approach) / radius;
            return start + new Vector3(radius * (1f - Mathf.Cos(a)), 0, approach + radius * Mathf.Sin(a));
        }
        int count = Mathf.CeilToInt(length / railLen);
        for (int i = 0; i < count; i++)
        {
            float distance = length * i / count;
            Vector3 a = At(distance), b = At(length * (i + 1) / count);
            PlaceTrestleSpan(deck, rails, bents, a, b, i);
            if (i % 2 == 0) Anchor(route.transform, $"WP_{i:D3}", a + Vector3.up * railHeight * 0.5f);
        }
        Anchor(route.transform, "Unload", finish + Vector3.up * railHeight * 0.5f);

        var loading = Group(root.transform, "Forest_Loading");
        Beam(loading, start + new Vector3(-1.41f,-0.24f,2f), 0, 1.17f, 0.24f, 4f);
        PlaceCentered(MedDir + "Firewood_02.prefab", loading, start.x - 1.45f, start.z + 2.8f, start.y, 10, 0.75f);
        var unloading = Group(root.transform, "Pier_Unloading");
        Beam(unloading, finish + new Vector3(0.91f,-0.24f,0), 0, 1.82f, 0.24f, 2.3f);
        Beam(unloading, finish + new Vector3(0.20f,0,0), 0, 0.18f, 0.26f, 1.15f);
        PlaceCentered(Containers + "rpgpp_lt_crate_01.prefab", unloading, finish.x + 1.2f, finish.z + 0.75f,
            finish.y, 8, 0.55f);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        ReportMissing();
        Debug.Log($"[Islands] Orman–Ticaret kıyı hattı: {length:F1} m, {count} ray parçası.");
    }

    static void PlaceTrestleSpan(Transform deck, Transform rails, Transform bents, Vector3 a, Vector3 b, int i)
    {
        Vector3 mid = (a + b) * 0.5f;
        float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
        float span = Vector3.Distance(a, b);
        Beam(deck, mid - Vector3.up * 0.24f, yaw, 1.65f, 0.24f, span - 0.012f);
        PlaceCentered(ItemDir + "Railway.prefab", rails, mid.x, mid.z, mid.y,
            yaw + railYawAlongZ, span / railLen);
        if (i % 4 == 1)
        {
            Quaternion rot = Quaternion.Euler(0, yaw, 0);
            float baseY = Mathf.Min(waterY - 1f, mid.y - 1f);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = mid + rot * Vector3.right * (side * 0.62f);
                foot.y = baseY;
                Beam(bents, foot, yaw, 0.23f, mid.y - 0.40f - baseY, 0.27f);
            }
            Beam(bents, mid - Vector3.up * 0.40f, yaw, 1.85f, 0.16f, 0.36f);
        }
    }

    // Cube atlas pivot is the center of the bottom face.
    static void Beam(Transform parent, Vector3 bottom, float yaw, float width, float height, float depth)
    {
        var piece = Spawn(TimberBeam, parent, bottom, yaw);
        piece.transform.localScale = Vector3.Scale(piece.transform.localScale, new Vector3(width, height, depth));
    }
}

