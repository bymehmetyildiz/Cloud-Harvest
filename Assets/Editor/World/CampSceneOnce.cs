using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: açık sahnedeki kampın kayalarından Static işaretini kaldırır. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class CampSceneOnce
{
    static CampSceneOnce() { if (!Application.isBatchMode) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        Camp camp = Object.FindFirstObjectByType<Camp>();
        if (!camp || scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        EditorApplication.update -= Try;
        bool clean = !scene.isDirty, changed = false;
        foreach (Collectible rock in camp.GetComponentsInChildren<Collectible>(true))
            foreach (Transform t in rock.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0)
                {
                    Undo.RecordObject(t.gameObject, "Camp Rocks Movable");
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    changed = true;
                }
        if (!changed) return;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Camp] Kayaların Static işareti kaldırıldı. " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
