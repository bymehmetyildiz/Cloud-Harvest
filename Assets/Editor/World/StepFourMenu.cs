using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>İlan panosunu köy meydanına koyar; sonra elle taşınabilir. Konmazsa oyun başında NeedBook'taki yerde belirir.</summary>
public static class StepFourMenu
{
    [MenuItem("Cloud Harvest/Village/Place Notice Board")]
    public static void Add() { if (Place()) Selection.activeGameObject = GameObject.Find("/Notice_Board"); }

    /// <summary>Pano sahnedeyse dokunmaz, null döner.</summary>
    public static GameObject Place()
    {
        NeedBook book = Resources.Load<NeedBook>("NeedBook");
        if (!book || !book.board || GameObject.Find("/Notice_Board")) return null;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(book.board);
        g.name = "Notice_Board";
        g.transform.SetPositionAndRotation(book.boardAt, Quaternion.Euler(0, book.boardYaw, 0));
        Undo.RegisterCreatedObjectUndo(g, "Place Notice Board");
        EditorSceneManager.MarkSceneDirty(g.scene);
        return g;
    }
}
