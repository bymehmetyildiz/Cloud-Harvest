using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>İlk adanın kampını (adacıklar, kutular, merdivenler, asansör, sandıklar) açık sahneye koyar. Yeniden çalıştırılırsa baştan yerleştirir.</summary>
public static class CampSceneMenu
{
    [MenuItem("Cloud Harvest/World/Place Camp In Scene")]
    static void Menu()
    {
        if (Object.FindFirstObjectByType<Camp>() && !EditorUtility.DisplayDialog("Kamp", "Sahnedeki kamp silinip plandaki yerlere yeniden kurulacak. Elle yaptığın taşımalar kaybolur.", "Yeniden kur", "Vazgeç")) return;
        Camp camp = Place();
        if (!camp) return;
        Selection.activeGameObject = camp.gameObject;
        SceneView.FrameLastActiveSceneView();
    }

    public static Camp Place()
    {
        CampPlan plan = Resources.Load<CampPlan>("CampPlan");
        if (!plan || Application.isPlaying) return null;
        Undo.SetCurrentGroupName("Place Camp");
        Camp old = Object.FindFirstObjectByType<Camp>();
        if (old)
        {
            foreach (GameObject g in old.hidden)
                if (g) { Undo.RecordObject(g, "Place Camp"); g.SetActive(true); }
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        // Adaların çimenli kenarı ancak oyunda basılabilir olur; yer ararken burada da öyle olsun
        var added = new List<MeshCollider>();
        var layers = new List<(GameObject g, int layer)>();
        var walls = new List<BoxCollider>();
        GameObject world = GameObject.Find("World_Scenery");
        if (world)
        {
            Transform islands = world.transform.Find("Islands"), barriers = world.transform.Find("Barriers");
            if (islands)
                foreach (Transform t in islands)
                {
                    if (!t.TryGetComponent(out MeshFilter f)) continue;
                    layers.Add((t.gameObject, t.gameObject.layer));
                    t.gameObject.layer = WorldEdge.RimLayer;
                    if (t.GetComponent<MeshCollider>()) continue;
                    MeshCollider c = t.gameObject.AddComponent<MeshCollider>();
                    c.sharedMesh = f.sharedMesh;
                    added.Add(c);
                }
            if (barriers)
                foreach (BoxCollider w in barriers.GetComponentsInChildren<BoxCollider>())
                    if (w.enabled) { w.enabled = false; walls.Add(w); }
        }
        Physics.SyncTransforms();
        Camp camp;
        try { camp = Camp.Create(plan); }
        finally
        {
            foreach (MeshCollider c in added) Object.DestroyImmediate(c);
            foreach (var (g, layer) in layers) g.layer = layer;
            foreach (BoxCollider w in walls) w.enabled = true;
        }
        foreach (Collectible rock in camp.GetComponentsInChildren<Collectible>()) MakeMovable(rock.transform);
        if (camp.Scale) MakeMovable(camp.Scale.transform);
        Undo.RegisterCreatedObjectUndo(camp.gameObject, "Place Camp");
        foreach (GameObject g in camp.hidden) PrefabUtility.RecordPrefabInstancePropertyModifications(g);
        EditorSceneManager.MarkSceneDirty(camp.gameObject.scene);
        return camp;
    }

    /// <summary>Yalnızca teraziyi ekler: kampta elle yapılan taşımalar korunur. Zaten varsa seçer.</summary>
    [MenuItem("Cloud Harvest/World/Add Hammer Scale To Camp")]
    static void ScaleMenu()
    {
        AddScale();
        Camp camp = Object.FindFirstObjectByType<Camp>();
        if (!camp || !camp.Scale) return;
        Selection.activeGameObject = camp.Scale.gameObject;
        SceneView.FrameLastActiveSceneView();
    }

    public static bool AddScale()
    {
        Camp camp = Object.FindFirstObjectByType<Camp>();
        if (!camp || camp.Scale || Application.isPlaying) return false;
        Undo.SetCurrentGroupName("Add Hammer Scale");
        Undo.RecordObject(camp, "Add Hammer Scale");
        int before = camp.hidden.Count;
        HammerScale scale = camp.AddScale();
        if (!scale) return false;
        MakeMovable(scale.transform);
        Undo.RegisterCreatedObjectUndo(scale.gameObject, "Add Hammer Scale");
        for (int i = before; i < camp.hidden.Count; i++) PrefabUtility.RecordPrefabInstancePropertyModifications(camp.hidden[i]);
        EditorUtility.SetDirty(camp);
        EditorSceneManager.MarkSceneDirty(camp.gameObject.scene);
        return true;
    }

    /// <summary>Terazinin prefabı değişince sahnedekinin duruşunu ve çevresini yeniler.</summary>
    public static bool RefitScale()
    {
        Camp camp = Object.FindFirstObjectByType<Camp>();
        if (!camp || !camp.Scale || Application.isPlaying) return false;
        Undo.SetCurrentGroupName("Refit Hammer Scale");
        Undo.RecordObject(camp, "Refit Hammer Scale");
        int before = camp.hidden.Count;
        MakeMovable(camp.Scale.transform);
        camp.Scale.Rest();
        foreach (Transform t in camp.Scale.transform) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        camp.ClearScaleGround();
        for (int i = before; i < camp.hidden.Count; i++) PrefabUtility.RecordPrefabInstancePropertyModifications(camp.hidden[i]);
        EditorUtility.SetDirty(camp);
        EditorSceneManager.MarkSceneDirty(camp.gameObject.scene);
        return true;
    }

    /// <summary>Çadırın önüne başlangıç noktası, kamp ateşine alev ekler; var olana dokunmaz.</summary>
    [MenuItem("Cloud Harvest/World/Add Start Point And Campfire Flame")]
    public static bool AddStartAndFire()
    {
        Camp camp = Object.FindFirstObjectByType<Camp>();
        if (!camp || Application.isPlaying) return false;
        Undo.SetCurrentGroupName("Add Start Point And Campfire Flame");
        Undo.RecordObject(camp, "Add Start Point");
        Transform start = camp.AddStart();
        if (start) Undo.RegisterCreatedObjectUndo(start.gameObject, "Add Start Point");
        GameObject fire = GameObject.Find("Camping_Area/Decors/Bonfire");
        GameObject flame = fire && !fire.transform.Find("Flame") ? WorldBeautifier.LightCampfire(fire.transform) : null;
        if (flame) Undo.RegisterCreatedObjectUndo(flame, "Add Campfire Flame");
        if (!start && !flame) return false;
        EditorUtility.SetDirty(camp);
        EditorSceneManager.MarkSceneDirty(camp.gameObject.scene);
        return true;
    }

    /// <summary>Hazır modellerin çoğu Static işaretlidir; Unity onları oyunda yerine sabitler, hareket edenlerden bu işaret kalkmalı.</summary>
    public static void MakeMovable(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
    }
}
