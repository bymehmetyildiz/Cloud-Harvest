using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Match Camping Lake")]
    public static void MatchCampingLake()
    {
        if (!CanBuild()) return;
        var root = FindRoot("Camping_Area");
        if (!root) return;
        var ground = root.transform.Find("Ground_0");
        if (!ground) return;
        const string water = K + "Planes/Plane_Water.prefab";
        const string bed = CubeDir + "Cube_Soil.prefab";
        ClearCaches();
        if (!Load(water) || !Load(bed)) { ReportMissing(); return; }
        var cells = new List<GameObject>();
        foreach (Transform t in ground)
            if (t.name.StartsWith("Cube_Water")) cells.Add(t.gameObject);
        if (cells.Count == 0) return;
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Match Camping Lake");
        var old = root.transform.Find("Shallow_Lake");
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var lake = Group(root.transform, "Shallow_Lake");
        foreach (var cell in cells)
        {
            var bounds = RendererBounds(cell);
            if (!bounds.HasValue) continue;
            Bounds b = bounds.Value;
            Vector3 p = lake.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
            float width = b.size.x / lake.lossyScale.x;
            float bedScale = width / MeasureSize(bed).x;
            PlaceCentered(bed, lake, p.x, p.z, p.y - .1f - MeasureSize(bed).y * bedScale, 0, bedScale);
            PlaceCentered(water, lake, p.x, p.z, p.y, 0, width / MeasureSize(water).x);
            // Keep original prefab and colliders, replacing only its transparent cube rendering.
            foreach (var r in cell.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Replace lake surface");
                r.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }
        Undo.RegisterCreatedObjectUndo(lake.gameObject, "Create shallow lake");
        Undo.CollapseUndoOperations(undo);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[CampingLake] {cells.Count} shallow water tiles and opaque beds created.");
    }
}
