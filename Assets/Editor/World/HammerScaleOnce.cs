using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: ilk adaya çekicin terazisini koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class HammerScaleOnce
{
    const string Done = "CloudHarvest.HammerScalePlaced";

    static HammerScaleOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/CloudHarvest_Machines/Hammer_Scale.prefab")) return; // henüz içe alınmadı
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (!CampSceneMenu.AddScale()) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Camp] Çekicin terazisi ilk adanın güneybatı kenarına kondu (Camp/Hammer_Scale). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
