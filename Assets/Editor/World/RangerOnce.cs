using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: taretlerin yerine korucu nöbet noktalarını koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class RangerOnce
{
    const string Done = "CloudHarvest.RangersPlaced";

    static RangerOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/CloudHarvest_Village/Ranger_Post.prefab")) return; // henüz içe alınmadı
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (RangerMenu.Place() == 0) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Ranger] Taretler kalktı, nöbet noktaları kondu (Rangers). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
