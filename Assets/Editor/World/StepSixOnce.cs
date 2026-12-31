using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: bozuk trenleri ve hurdaları açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class StepSixOnce
{
    const string Done = "CloudHarvest.StepSixPlaced";

    static StepSixOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        JobBook book = Resources.Load<JobBook>("JobBook");
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !book) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (StepSixMenu.Place() == 0) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Trains] Bozuk trenler ve hurdalar kondu (Broken_Trains, Train_Scrap). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
