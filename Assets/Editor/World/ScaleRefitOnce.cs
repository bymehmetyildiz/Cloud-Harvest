using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: terazinin alçalan kefesini ve iskelesini sahneye uydurur. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class ScaleRefitOnce
{
    const string Done = "CloudHarvest.ScaleRefitted";

    static ScaleRefitOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage()) return;
        if (!AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/CloudHarvest_Machines/Hammer_Scale.prefab").transform.Find("ScaleDock")) return; // yeni hali henüz içe alınmadı
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (!CampSceneMenu.RefitScale()) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Camp] Terazinin kefesi alçaldı, iskelesi ve yükleme platformu eklendi (Camp/Hammer_Scale). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
