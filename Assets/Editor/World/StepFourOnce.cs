using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: ilan panosunu açık sahneye koyar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class StepFourOnce
{
    const string Done = "CloudHarvest.StepFourPlaced";

    static StepFourOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        NeedBook book = Resources.Load<NeedBook>("NeedBook");
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !book || !book.board) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if (!StepFourMenu.Place()) return;
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Village] İlan panosu meydana kondu (Notice_Board). " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
