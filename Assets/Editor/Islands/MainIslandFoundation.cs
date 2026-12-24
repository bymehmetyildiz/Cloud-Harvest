using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Add Main Island Foundation")]
    static void AddMainIslandFoundation()
    {
        AddIslandFoundation("Central_Island", "Ground");
    }

    [MenuItem("Cloud Harvest/Islands/Add Camping Island Foundation")]
    static void AddCampingIslandFoundation()
    {
        AddIslandFoundation("Camping_Area", "Ground_0");
    }

    static void AddIslandFoundation(string rootName, string groundName)
    {
        if (!CanBuild()) return;
        var island = FindRoot(rootName);
        var ground = island ? island.transform.Find(groundName) : null;
        if (!ground || island.transform.Find("Foundation")) return;
        ClearCaches();
        MeasureCube();
        DetectWater();
        var cells = new Dictionary<Vector2Int, Bounds>();
        foreach (Transform tile in ground)
        {
            if (!tile.name.StartsWith("Cube_")) continue;
            var bounds = RendererBounds(tile.gameObject);
            if (!bounds.HasValue) continue;
            var b = bounds.Value;
            var key = new Vector2Int(Mathf.RoundToInt(b.center.x - 0.5f), Mathf.RoundToInt(b.center.z - 0.5f));
            if (!cells.ContainsKey(key) || b.min.y < cells[key].min.y) cells[key] = b;
        }
        if (cells.Count == 0) return;
        foreach (string model in new[] { "Cube_Soil", "Cube_Rock", "Cube_Rock_2" })
            if (!Load(CubeDir + model + ".prefab")) { ReportMissing(); return; }
        float floor = bottomLayer * cellH;
        var forest = FindRoot("Forest_Island");
        var cliffs = forest ? forest.transform.Find("Terrain/Cliffs") : null;
        if (cliffs && cliffs.childCount > 0)
        {
            floor = float.PositiveInfinity;
            foreach (var renderer in cliffs.GetComponentsInChildren<Renderer>())
                floor = Mathf.Min(floor, renderer.bounds.min.y);
        }
        var foundation = Group(island.transform, "Foundation");
        int count = 0;
        foreach (var pair in cells)
        {
            bool edge = false;
            foreach (var direction in Dir4)
                if (!cells.ContainsKey(pair.Key + direction)) edge = true;
            var b = pair.Value;
            int depth = Mathf.Max(0, Mathf.CeilToInt((b.min.y - floor) / cellH));
            for (int layer = 1; layer <= depth; layer++)
            {
                if (!edge && layer != depth) continue;
                string model = layer <= 2 ? "Cube_Soil" :
                    ((pair.Key.x + pair.Key.y + layer) % 3 == 0 ? "Cube_Rock_2" : "Cube_Rock");
                var center = foundation.InverseTransformPoint(new Vector3(b.center.x, b.min.y - layer * cellH, b.center.z));
                PlaceCentered(CubeDir + model + ".prefab", foundation, center.x, center.z, center.y, 0, 1);
                count++;
            }
        }
        Undo.RegisterCreatedObjectUndo(foundation.gameObject, "Add Island Foundation");
        EditorSceneManager.MarkSceneDirty(island.scene);
        Selection.activeGameObject = foundation.gameObject;
        Debug.Log($"[Islands] {rootName} tabanı: {count} küp, alt sınır {floor:F2}.");
    }
}
