using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: çadırın önüne başlangıç noktası, kamp ateşine alev koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class StartPointOnce
{
    const string Done = "CloudHarvest.StartPointPlaced";

    static StartPointOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (!CampSceneMenu.AddStartAndFire()) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Camp] Başlangıç noktası (Camp/Start_Point) ve kamp ateşinin alevi eklendi. " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
