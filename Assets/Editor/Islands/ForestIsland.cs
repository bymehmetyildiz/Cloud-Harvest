using UnityEditor;
using UnityEngine;

public static partial class IslandBuilder
{
    const string ForestRootName = "Forest_Island";
    static readonly string[] ForestPines =
    {
        MedDir + "Tree_03.prefab", MedDir + "Tree_03.1.prefab", MedDir + "Tree_03.2.prefab"
    };

    static string ForestPineAt(int x, int z)
    {
        int index = unchecked(x * 73856093 ^ z * 19349663) & int.MaxValue;
        return ForestPines[index % ForestPines.Length];
    }

    [MenuItem("Cloud Harvest/Islands/Match Forest Pines to Main Island")]
    static void MatchForestPines()
    {
        if (!CanBuild()) return;
        var forest = FindRoot(ForestRootName);
        var trees = forest ? forest.transform.Find("Vegetation/Trees") : null;
        if (!trees) return;
        ClearCaches();
        foreach (var path in ForestPines)
            if (!Load(path)) { ReportMissing(); return; }

        int changed = 0;
        for (int i = trees.childCount - 1; i >= 0; i--)
        {
            var old = trees.GetChild(i);
            var pos = old.localPosition;
            string path = ForestPineAt(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.z));
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject) == path) continue;
            var bounds = RendererBounds(old.gameObject);
            float height = MeasureSize(path).y;
            if (!bounds.HasValue || height < 0.01f) continue;
            var replacement = Spawn(path, trees, pos, old.localEulerAngles.y, bounds.Value.size.y / height);
            Undo.RegisterCreatedObjectUndo(replacement, "Match Forest Pines");
            Undo.DestroyObjectImmediate(old.gameObject);
            changed++;
        }
        Selection.activeGameObject = trees.gameObject;
        Debug.Log($"[Islands] Ana adadaki çam modellerine geçirilen ağaç: {changed}.");
    }
    static readonly RectInt LumberMillLot = new RectInt(-3, 1, 5, 5);

    [MenuItem("Cloud Harvest/Islands/Build Forest Island")]
    static void MenuBuildForest()
    {
        if (!CanBuild()) return;
        var central = FindRoot("Central_Island");
        var ground = central ? central.transform.Find("Ground") : null;
        Transform westTile = null;
        if (ground)
        {
            // Same crossing row as the eastern farm road, on the opposite shore.
            foreach (Transform tile in ground)
            {
                var p = tile.localPosition;
                if (!tile.name.StartsWith("Cube_") || Mathf.Abs(p.z - 2.5f) > 0.02f ||
                    Mathf.Abs(p.y) > 0.02f || !tile.gameObject.activeInHierarchy) continue;
                if (!westTile || tile.position.x < westTile.position.x) westTile = tile;
            }
        }
        if (!westTile)
        {
            Debug.LogWarning("[Islands] Central_Island/Ground üzerinde batı köprü ayağı bulunamadı.");
            return;
        }
        if (!ConfirmReplace(ForestRootName)) return;
        ClearCaches();
        BeginIsland(DefaultSeed + 13, -17, 17, -13, 13, 12.5f, 9.5f, false);

        MarkRect(LumberMillLot, Use.Building);
        MarkRect(new RectInt(-7, -1, 12, 2), Use.Path);
        GenerateShape(Vector2Int.zero);
        int eastEdge = Landing(0, 0, 1, 0, Use.Path);
        // The whole woodland, including its outermost walkable cells, is level.
        ComputeCoastDistance();

        var root = new GameObject(ForestRootName);
        root.transform.position = westTile.position - new Vector3(22.5f, 0f, 0.5f);
        var t = root.transform;
        BuildTerrain(t);
        BuildStaged(Group(t, "Buildings"), "LumberMill", BldDir + "LumberMill.FBX",
            new[] { BldDir + "construction/LumberMill_0.FBX", BldDir + "construction/LumberMill_1.FBX" },
            LumberMillLot, 180f, 4.5f, Surface(0));
        BuildVegetationAndCollectibles(t, new RectInt(-13, -10, 19, 20), 1.7f, 1.4f, ForestPineAt);
        BridgeLine(Group(t, "Bridge_ToCentralIsland"), true, 0.5f, eastEdge + 1.5f,
            westTile.position.x - t.position.x - 1f);
        Anchor(Group(t, "Anchors"), "East_Walk", CellPos(eastEdge, 0, Surface(0)));
        EndIsland(root, ForestRootName);
        Selection.activeGameObject = root;
        ReportMissing();
    }
}
