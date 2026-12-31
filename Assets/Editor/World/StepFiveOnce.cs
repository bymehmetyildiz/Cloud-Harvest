using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: maden girişlerini ve mağaraları açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class StepFiveOnce
{
    const string Done = "CloudHarvest.StepFivePlaced";

    static StepFiveOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        MineBook book = Resources.Load<MineBook>("MineBook");
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !book) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (StepFiveMenu.Place() == 0) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Mines] Maden girişleri ve mağaralar kondu (Quarry_Mine, Crystal_Mine). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
