using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: demir madenlerini açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class IronVeinOnce
{
    const string Done = "CloudHarvest.IronVeinsPlaced";

    static IronVeinOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (IronVeinMenu.Place() == 0) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Iron] Demir madenleri kondu (Iron_Veins). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
