using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class IslandBuilder
{
    const string MineralGrove = "Mineral_Grove_Island";
    const string MineralAssets = "Assets/Models/KayKit/Recources/Assets/fbx(unity)/";
    const string MineralIron = MineralAssets + "Iron_Nuggets.fbx";
    const string MineralGold = MineralAssets + "Gold_Nuggets.fbx";

    [MenuItem("Cloud Harvest/Islands/Expand Mineral Grove Iron Deposits")]
    public static void ExpandMineralGroveIron()
    {
        if (!CanBuild()) return;
        var root = FindRoot(MineralGrove);
        if (!root) return;
        var island = root.transform;
        var iron = island.Find("Ore_Deposits/Iron");
        var surface = island.Find("Terrain/Surface");
        if (!iron || !surface) return;
        ClearCaches();
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/Mine_KayKit_Resources.mat");
        if (!Load(MineralIron) || !material) { ReportMissing(); return; }

        var land = new HashSet<Vector2Int>();
        foreach (Transform tile in surface)
        {
            Vector3 p = tile.localPosition;
            if (tile.gameObject.activeInHierarchy && Mathf.Abs(p.y) < .02f)
                land.Add(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)));
        }

        var occupiedBounds = new List<Bounds>();
        foreach (string group in new[] { "Ore_Deposits", "Vegetation", "Collectibles", "Ore_Loading" })
        {
            var parent = island.Find(group);
            if (!parent) continue;
            foreach (var renderer in parent.GetComponentsInChildren<Renderer>())
            {
                Bounds obstacle = renderer.bounds;
                // An overhanging canopy can shade ore without occupying the ground below it.
                if (group == "Vegetation" && obstacle.size.y > 1.6f)
                {
                    Vector3 position = renderer.transform.position;
                    obstacle = new Bounds(new Vector3(position.x, obstacle.min.y + .5f, position.z),
                        new Vector3(obstacle.size.x * .43f, 1f, obstacle.size.z * .43f));
                }
                occupiedBounds.Add(obstacle);
            }
        }
        var added = iron.Find("Additional_Iron");
        bool newGroup = !added;
        if (newGroup) added = Group(iron, "Additional_Iron");
        var random = new System.Random(DefaultSeed + 128);
        var candidates = new List<Vector2Int>(land);
        candidates.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        MeasureCube();
        int count = 0;
        foreach (var cell in candidates)
        {
            if (added.childCount >= 20) break;
            bool entry = cell.y >= -1 && cell.y <= 1;
            bool spine = cell.x >= -2 && cell.x <= 0 && cell.y >= -6 && cell.y <= 7;
            bool loading = cell.x >= 4 && cell.x <= 7 && cell.y >= -6 && cell.y <= -2;
            bool rails = cell.x >= 5 && cell.x <= 7 && cell.y < -6;
            if (entry || spine || loading || rails) continue;
            bool interior = true;
            foreach (var side in Dir4)
                if (!land.Contains(cell + side)) { interior = false; break; }
            if (!interior) continue;

            var position = CellPos(cell.x, cell.y, Surface(0));
            var clearance = new Bounds(island.TransformPoint(position + Vector3.up * .5f),
                new Vector3(1.15f, 1.25f, 1.15f));
            if (occupiedBounds.Exists(clearance.Intersects)) continue;
            float width = count % 5 == 0 ? 1.05f : .6f + .28f * (float)random.NextDouble();
            var node = SpawnMineralNode(added, MineralIron, CollectibleType.Metal, material,
                cell, width, 90f * random.Next(4));
            if (!node) continue;
            if (!newGroup) Undo.RegisterCreatedObjectUndo(node, "Add iron deposit");
            occupiedBounds.Add(RendererBounds(node).Value);
            count++;
        }

        if (newGroup) Undo.RegisterCreatedObjectUndo(added.gameObject, "Add iron deposits");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeObject = null;
        if (SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(island.position, Quaternion.Euler(55f, -12f, 0f), 20f, true);
        Debug.Log($"[Mineral Grove] Added {count} iron deposits to open grass cells.");
    }

    [MenuItem("Cloud Harvest/Islands/Build Mineral Grove Island")]
    public static void BuildMineralGrove()
    {
        if (!CanBuild() || FindRoot(MineralGrove)) return;
        var crystal = FindRoot(CrystalRoot);
        var crystalGround = crystal ? crystal.transform.Find("Terrain/Surface") : null;
        var trunkRoot = FindRoot(TimberLine);
        var trunk = trunkRoot ? trunkRoot.GetComponentInChildren<WagonRoute>() : null;
        if (!crystalGround || !trunk || !FindRoot(TradeRootName))
        {
            Debug.LogWarning("[Mineral Grove] Kristal Adası ve ticaret hattı gerekli.");
            return;
        }

        Transform landing = null;
        foreach (Transform tile in crystalGround)
        {
            var p = tile.localPosition;
            if (Mathf.Abs(p.z - .5f) > .02f || Mathf.Abs(p.y) > .02f || !tile.gameObject.activeInHierarchy) continue;
            if (!landing || tile.position.x > landing.position.x) landing = tile;
        }

        int join = -1;
        for (int i = 0; i < trunk.Count - 1; i++)
        {
            Vector3 p = trunk.GetWaypoint(i).position;
            Vector3 next = trunk.GetWaypoint(i + 1).position;
            if (p.x >= 11f && next.x > p.x && Mathf.Abs(next.z - p.z) < .03f)
            {
                join = i;
                break;
            }
        }
        if (!landing || join < 0)
        {
            Debug.LogWarning("[Mineral Grove] Kristal kıyısı veya doğuya giden ray makası bulunamadı.");
            return;
        }

        ClearCaches();
        foreach (var asset in new[] { MineralIron, MineralGold, ItemDir + "Bridge.prefab",
                     ItemDir + "Railway.prefab", TimberBeam })
            if (!Load(asset)) { ReportMissing(); return; }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MineralAssets + "resource_bits_texture.png");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!texture || !shader)
        {
            Debug.LogWarning("[Mineral Grove] KayKit doku veya URP materyali bulunamadı.");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build mineral grove island");
        BeginIsland(DefaultSeed + 112, -18, 18, -15, 15, 14.5f, 11.5f, false);
        MarkRect(new RectInt(-10, -1, 17, 3), Use.Path);
        MarkRect(new RectInt(-2, -6, 3, 14), Use.Path);
        MarkRect(new RectInt(4, -6, 4, 5), Use.Station);
        GenerateShape(Vector2Int.zero);
        int west = Landing(-5, 0, -1, 0, Use.Path);
        int south = Landing(6, -3, 0, -1, Use.Rail);
        ComputeCoastDistance();

        var root = new GameObject(MineralGrove);
        var island = root.transform;
        island.position = new Vector3(-14f, landing.position.y, landing.position.z - .5f);
        // The reserved lanes share the same green surface as the rest of the island.
        // Keep their use flags so vegetation and ore cannot spawn on them.
        BuildTerrain(island, (x, z, use) => use == Use.Free ? GrassCube(x, z) : "Cube_SoilWGrass_1");
        float surfaceY = Surface(0);
        float bridgeStart = island.InverseTransformPoint(landing.position).x + 1f;
        BridgeLine(Group(island, "Bridge_ToCrystalIsland"), true, .5f, bridgeStart, west - .5f);
        OpenCrystalMineApproach(crystal.transform, landing.position);

        const string materialPath = "Assets/Settings/Mine_KayKit_Resources.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(shader);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", .24f);
            AssetDatabase.CreateAsset(material, materialPath);
        }

        var ores = Group(island, "Ore_Deposits");
        var iron = Group(ores, "Iron");
        var gold = Group(ores, "Gold");
        int ironCount = PlaceMineralCluster(iron, MineralIron, CollectibleType.Metal, material,
            new Vector2Int(-7, 5), new Vector2Int(8, 4));
        int goldCount = PlaceMineralCluster(gold, MineralGold, CollectibleType.Gold, material,
            new Vector2Int(-6, -5), new Vector2Int(5, 7));

        BuildVegetationAndCollectibles(island, new RectInt(-13, 2, 9, 9), 1.4f, .8f);
        var camp = Group(island, "Ore_Loading");
        Prop(ItemDir + "Box.prefab", camp, 4.5f, -3.5f, 15, .85f);
        Prop(ItemDir + "BarrelsGroup1.prefab", camp, 4.5f, -5.5f, 35, 1f);
        Prop(ItemDir + "Flag.prefab", camp, west + 2.5f, 2.5f, 0, .65f);
        BuildMineralFreight(island, south, surfaceY, trunk, join);

        EndIsland(root, MineralGrove);
        Undo.CollapseUndoOperations(undo);
        AssetDatabase.SaveAssets();
        Selection.activeObject = null;
        if (SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.LookAt(new Vector3(-26f, 0f, 93f), Quaternion.Euler(55f, -12f, 0f), 34f, true);
        ReportMissing();
        Debug.Log($"[Mineral Grove] Iron={ironCount}, Gold={goldCount}, Crystal landing {landing.position}, trade junction {trunk.GetWaypoint(join).position}.");
    }

    static int PlaceMineralCluster(Transform parent, string path, CollectibleType type, Material material,
        params Vector2Int[] centers)
    {
        int count = 0;
        foreach (var center in centers)
        {
            if (PlaceMineralNode(parent, path, type, material, center, 2.45f)) count++;
            for (int x = -4; x <= 4; x++)
                for (int z = -3; z <= 3; z++)
                {
                    int radiusSquared = x * x + z * z;
                    if (radiusSquared < 5 || radiusSquared > 17 || rng.NextDouble() > .34) continue;
                    var cell = center + new Vector2Int(x, z);
                    if (PlaceMineralNode(parent, path, type, material, cell, Range(.52f, 1.1f))) count++;
                }
        }
        return count;
    }

    static bool PlaceMineralNode(Transform parent, string path, CollectibleType type, Material material,
        Vector2Int cell, float width)
    {
        int margin = width > 1.3f ? 1 : 0;
        for (int x = -margin; x <= margin; x++)
            for (int z = -margin; z <= margin; z++)
            {
                int i = cell.x + x, j = cell.y + z;
                if (!IsLand(i, j) || IsOccupied(i, j) || GetUse(i, j) != Use.Free) return false;
            }

        var go = SpawnMineralNode(parent, path, type, material, cell, width, 90f * rng.Next(4));
        if (!go) return false;
        for (int x = -margin; x <= margin; x++)
            for (int z = -margin; z <= margin; z++) Occupy(cell.x + x, cell.y + z);
        return true;
    }

    static GameObject SpawnMineralNode(Transform parent, string path, CollectibleType type, Material material,
        Vector2Int cell, float width, float yaw)
    {
        var go = PlaceCentered(path, parent, cell.x + .5f, cell.y + .5f, Surface(0), yaw, FitScale(path, width));
        if (!go) return null;
        foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>())
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            renderer.sharedMaterials = materials;
            var filter = renderer.GetComponent<MeshFilter>();
            if (!filter || !filter.sharedMesh) continue;
            var collider = renderer.gameObject.AddComponent<BoxCollider>();
            collider.center = filter.sharedMesh.bounds.center;
            collider.size = filter.sharedMesh.bounds.size;
        }
        MakeCollectible(go, type);
        return go;
    }

    static void OpenCrystalMineApproach(Transform crystal, Vector3 landing)
    {
        var corridor = new Bounds(landing + new Vector3(-2.25f, 2f, 0f), new Vector3(5.5f, 2f, 1.8f));
        foreach (string group in new[] { "CollectibleCrystals", "CrystalVeins", "CrystalLandscape/PrismRidge",
                     "CrystalLandscape/LakesideTrees", "CrystalLandscape/BankPlants" })
        {
            var parent = crystal.Find(group);
            if (!parent) continue;
            foreach (Transform piece in parent)
            {
                var bounds = RendererBounds(piece.gameObject);
                if (!piece.gameObject.activeSelf || !bounds.HasValue || !bounds.Value.Intersects(corridor)) continue;
                Undo.RecordObject(piece.gameObject, "Clear crystal bridge landing");
                piece.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(piece.gameObject);
            }
        }
    }

    static void BuildMineralFreight(Transform island, int south, float surfaceY, WagonRoute trunk, int join)
    {
        var branch = Group(island, "Railway_ToTradePier");
        var rails = Group(branch, "Rails");
        var supports = Group(branch, "Trestles");
        var route = Group(island, "WagonRoute_MineralGroveToTrade").gameObject.AddComponent<WagonRoute>();
        route.requiredConnection = branch.gameObject;
        route.routeOpen = true;

        Vector3 lift = Vector3.up * (railHeight * .5f);
        Vector3 start = new Vector3(6.5f, surfaceY, south);
        Vector3 finish = island.InverseTransformPoint(trunk.GetWaypoint(join).position) - lift;
        RailLine(rails, false, start.x, south, -2f, surfaceY);
        Anchor(route.transform, "LoadOre", new Vector3(start.x, surfaceY, -2.5f) + lift);

        float handle = Vector3.Distance(start, finish) * .45f;
        Vector3 control1 = start + Vector3.back * handle;
        Vector3 control2 = finish + Vector3.left * handle;
        var samples = new List<Vector3> { start };
        var distances = new List<float> { 0 };
        const int steps = 96;
        for (int i = 1; i <= steps; i++)
        {
            float u = i / (float)steps, v = 1f - u;
            Vector3 point = v*v*v*start + 3*v*v*u*control1 + 3*v*u*u*control2 + u*u*u*finish;
            distances.Add(distances[i - 1] + Vector3.Distance(samples[i - 1], point));
            samples.Add(point);
        }

        float length = distances[steps];
        int spans = Mathf.CeilToInt(length / railLen);
        int index = 1;
        Vector3 previous = start;
        for (int span = 0; span < spans; span++)
        {
            float distance = length * ((span + 1f) / spans);
            while (index < steps && distances[index] < distance) index++;
            Vector3 next = Vector3.Lerp(samples[index - 1], samples[index],
                Mathf.InverseLerp(distances[index - 1], distances[index], distance));
            Vector3 offset = Vector3.up * (.02f * Mathf.InverseLerp(4f, 0f, length - distance));
            PlaceTrestleSpan(branch, rails, supports, previous + offset, next + offset, span);
            if (span % 2 == 0) Anchor(route.transform, $"Spur_{span:D2}", previous + lift);
            previous = next;
        }
        for (int i = join; i < trunk.Count; i++)
        {
            var waypoint = trunk.GetWaypoint(i);
            Anchor(route.transform, waypoint.name, island.InverseTransformPoint(waypoint.position));
        }
    }
}
