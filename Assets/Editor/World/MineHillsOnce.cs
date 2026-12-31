using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir kerelik: Taş Ocağı madeninin girişini köprünün önünden sola alır, tepeleri yeni yere göre kurar. İşi bitince silinebilir.</summary>
[InitializeOnLoad]
public static class MineHillsOnce
{
    const string Done = "CloudHarvest.QuarryDoorMoved";
    static readonly Vector3 Old = new Vector3(-62.3f, 1, 76.4f);
    /// <summary>Rayın önünde kalan taş kümeleri: eski girişe göre yeri > yeni yeri.</summary>
    static readonly (Vector2 from, Vector2 to)[] Stones =
    {
        (new Vector2(-0.2f, -0.9f), new Vector2(-2.25f, -1.85f)),
        (new Vector2(-1.0f, -0.9f), new Vector2(-2.05f, -0.95f)),
        (new Vector2(-1.7f, -0.8f), new Vector2(-2.6f, -0.85f)),
    };

    static MineHillsOnce() { if (!Application.isBatchMode && !EditorPrefs.GetBool(Done)) EditorApplication.update += Try; }

    public static void Try()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        Scene scene = SceneManager.GetActiveScene();
        GameObject door = GameObject.Find("/Quarry_Mine_Door");
        if (scene.path != "Assets/Scenes/SampleScene.unity" || PrefabStageUtility.GetCurrentPrefabStage() || !GameObject.Find("/World_Scenery") || !door) return;
        EditorApplication.update -= Try;
        EditorPrefs.SetBool(Done, true);
        bool clean = !scene.isDirty;
        if ((door.transform.position - Old).magnitude < 0.1f) // elle taşınmışsa dokunma
        {
            Undo.RecordObject(door.transform, "Move Quarry Mine");
            door.transform.position = Resources.Load<MineBook>("MineBook").mines[0].doorAt;
            GameObject group = GameObject.Find("/Quarry_Island/CollectibleStone");
            if (group)
                foreach (Transform t in group.transform)
                {
                    Vector3 p = t.position - Old;
                    foreach ((Vector2 from, Vector2 to) in Stones)
                    {
                        if ((new Vector2(p.x, p.z) - from).magnitude > 0.2f) continue;
                        Undo.RecordObject(t, "Move Quarry Mine");
                        t.position = new Vector3(Old.x + to.x, t.position.y, Old.z + to.y);
                        break;
                    }
                }
            Physics.SyncTransforms();
        }
        if (WorldBeautifier.RaiseMineHills() == 0) return;
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = clean && EditorSceneManager.SaveScene(scene);
        Debug.Log("[Mines] Taş Ocağı madeninin girişi köprünün önünden çekildi. " + (saved ? "Sahne kaydedildi." : "Sahneyi Ctrl+S ile kaydet."));
    }
}
