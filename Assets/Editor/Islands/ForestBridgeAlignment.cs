using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class IslandBuilder
{
    [MenuItem("Cloud Harvest/Islands/Align Forest Bridge")]
    public static void AlignForestBridge()
    {
        if (!CanBuild()) return;
        var forest = FindRoot("Forest_Island");
        var central = FindRoot("Central_Island");
        if (!forest || !central) return;
        var ground = central.transform.Find("Ground");
        var surface = forest.transform.Find("Terrain/Surface");
        var old = forest.transform.Find("Bridge_ToCentralIsland");
        if (!ground || !surface || !old) return;
        Transform landing = null;
        foreach (Transform tile in ground)
            if (tile.name.StartsWith("Cube_Rock_2") && Mathf.Abs(tile.localPosition.y) < .02f &&
                (!landing || tile.position.x < landing.position.x)) landing = tile;
        if (!landing) return;
        ClearCaches(); MeasureCube();
        if (!Load(CubeDir + "Cube_Ground.prefab") || !Load(ItemDir + "Bridge.prefab")) return;
        float z = forest.transform.InverseTransformPoint(landing.position).z;
        float end = forest.transform.InverseTransformPoint(landing.position).x - 1f;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Align forest bridge with main road");
        Undo.DestroyObjectImmediate(old.gameObject);
        var bridge = Group(forest.transform, "Bridge_ToCentralIsland");
        BridgeLine(bridge, true, z, 10.5f, end);
        Undo.RegisterCreatedObjectUndo(bridge.gameObject, "Align bridge");
        var replacements = new List<Transform>();
        foreach (Transform tile in surface)
            if (tile.localPosition.x >= 8.4f && tile.localPosition.x <= 9.6f &&
                tile.localPosition.z >= .4f && tile.localPosition.z <= z + .1f)
                replacements.Add(tile);
        foreach (var tile in replacements)
        {
            var replacement = Spawn(CubeDir + "Cube_Ground.prefab", surface, tile.localPosition);
            Undo.RegisterCreatedObjectUndo(replacement, "Forest approach path");
            Undo.DestroyObjectImmediate(tile.gameObject);
        }
        // Clear only decoration/collectibles intersecting the two-cell approach corridor.
        Bounds corridor = new Bounds(forest.transform.TransformPoint(new Vector3(9f, 1.5f, (z+.5f)/2)),
            new Vector3(2f, 2f, z+.5f));
        foreach (string category in new[] { "Vegetation", "Collectibles" })
        {
            var parent = forest.transform.Find(category);
            if (!parent) continue;
            var roots = new HashSet<GameObject>();
            foreach (var r in parent.GetComponentsInChildren<Renderer>())
            {
                var instance = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                if (instance && r.bounds.Intersects(corridor)) roots.Add(instance);
            }
            foreach (var instance in roots)
            { Undo.RecordObject(instance, "Clear approach"); instance.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(instance); }
        }
        var anchor = forest.transform.Find("Anchors/East_Walk");
        if (anchor) { Undo.RecordObject(anchor, "Move bridge anchor"); anchor.localPosition = new Vector3(9.5f, Surface(0), z); }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(forest.scene);
        Selection.activeGameObject = bridge.gameObject;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log($"[ForestBridge] Aligned at world Z={landing.position.z}; approach tiles={replacements.Count}.");
    }
}
