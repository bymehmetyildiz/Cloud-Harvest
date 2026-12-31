using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Maden girişlerini ve mağaraları MineBook'taki yerlerine koyar; sonra elle taşınabilirler. Mağaralar adaların uzağında, batıdadır.</summary>
public static class StepFiveMenu
{
    [MenuItem("Cloud Harvest/Mines/Place Mines")]
    public static void Add() => Place();

    /// <summary>Sahnede duranlara dokunmaz; konan nesne sayısını döner.</summary>
    public static int Place()
    {
        MineBook book = Resources.Load<MineBook>("MineBook");
        if (!book) return 0;
        int n = 0;
        foreach (MineBook.Mine m in book.mines)
        {
            n += Put(m.door, m.id + "_Door", m.doorAt, m.doorYaw);
            n += Put(m.cave, m.id, m.caveAt, 0);
        }
        return n;
    }

    static int Put(GameObject prefab, string name, Vector3 at, float yaw)
    {
        if (!prefab || GameObject.Find("/" + name)) return 0;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        g.name = name;
        g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        Undo.RegisterCreatedObjectUndo(g, "Place Mines");
        EditorSceneManager.MarkSceneDirty(g.scene);
        return 1;
    }
}
