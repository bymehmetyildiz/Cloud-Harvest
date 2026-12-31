using UnityEditor;
using UnityEngine;

/// <summary>Köyün yaşlısını açık sahneye koyar; sonra elle taşınabilir. Konmazsa oyun başında QuestBook'taki yerde belirir.</summary>
public static class VillageElderMenu
{
    [MenuItem("Cloud Harvest/Village/Add Village Elder To Scene")]
    public static void Add()
    {
        VillageElder elder = Place();
        if (!elder) return;
        Selection.activeGameObject = elder.gameObject;
        SceneView.FrameLastActiveSceneView();
    }

    public static VillageElder Place()
    {
        VillageElder elder = Object.FindFirstObjectByType<VillageElder>();
        QuestBook book = Resources.Load<QuestBook>("QuestBook");
        if (elder || !book || !book.elder) return elder;
        elder = (VillageElder)PrefabUtility.InstantiatePrefab(book.elder);
        elder.transform.SetPositionAndRotation(book.position, Quaternion.Euler(0, book.yaw, 0));
        Undo.RegisterCreatedObjectUndo(elder.gameObject, "Add Village Elder");
        return elder;
    }
}
