using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: açık sahnedeki demir parçalarının modelini değiştirir. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class IronPileOnce
{
    const string Done = "CloudHarvest.IronPilesSwapped";

    static IronPileOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        int n = IronPileMenu.Replace();
        if (n == 0) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Iron] " + n + " demir parçası Parts_Pile_Large oldu. " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
