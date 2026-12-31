using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: bahçe kaynaklarını, gök demirlerini ve iskeletleri açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class StepTwoOnce
{
    const string Done = "CloudHarvest.StepTwoPlaced";

    static StepTwoOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        JobBook jobs = Resources.Load<JobBook>("JobBook");
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !jobs || !jobs.skyIron || !Resources.Load<CombatBook>("CombatBook")) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        bool any = StepTwoMenu.Garden();
        any |= StepTwoMenu.Shards();
        any |= StepTwoMenu.Skeletons();
        if (!any) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Village] Bahçe kaynakları, gök demirleri ve iskeletler sahneye kondu. " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
