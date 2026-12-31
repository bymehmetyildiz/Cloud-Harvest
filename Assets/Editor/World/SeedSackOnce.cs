using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: tohum çuvallarını açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class SeedSackOnce
{
    const string Done = "CloudHarvest.SeedSacksPlaced";

    static SeedSackOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !Resources.Load<JobBook>("JobBook")) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (!SeedSackMenu.Place()) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Village] Tohum çuvalları sahneye kondu (Seed_Sacks). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
