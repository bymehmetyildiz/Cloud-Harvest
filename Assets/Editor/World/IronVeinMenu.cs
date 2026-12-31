using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Demiryollarının uçlarına yakın demir madenlerini sahneye koyar; sonra elle taşınabilirler.</summary>
public static class IronVeinMenu
{
    const string Prefab = "Assets/Models/CloudHarvest_Village/Iron_Vein.prefab", Name = "Iron_Veins";

    // Ad, x, z, dönüş, boy
    static readonly (string island, float x, float z, float yaw, float size)[] places =
    {
        ("Farm", 25.6f, 31.8f, 20, 1.1f), ("Farm", 28f, 32.2f, 140, 0.8f),
        ("Trade", 36.2f, 52.3f, 80, 1), ("Trade", 27.9f, 52.6f, 200, 1.1f),
        ("Forest", -45.5f, 32f, 40, 1.1f), ("Forest", -39.1f, 34.8f, 170, 0.9f),
        ("Quarry", -57f, 71.7f, 10, 1.1f), ("Quarry", -58.6f, 68.5f, 120, 0.9f), ("Quarry", -56f, 64f, 230, 1.1f),
        ("Crystal", -57.9f, 99.5f, 60, 1.1f), ("Crystal", -55.3f, 97.7f, 250, 0.8f),
    };

    [MenuItem("Cloud Harvest/World/Place Iron Veins")]
    public static void Add() { if (Place() > 0) Selection.activeGameObject = GameObject.Find("/" + Name); }

    /// <summary>Sahnede varsa dokunmaz; konan maden sayısını döndürür.</summary>
    public static int Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        if (!prefab || GameObject.Find("/" + Name)) return 0;
        var root = new GameObject(Name);
        foreach (var p in places)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            g.name = "Iron_Vein_" + p.island;
            g.transform.SetPositionAndRotation(new Vector3(p.x, 1, p.z), Quaternion.Euler(0, p.yaw, 0));
            g.transform.localScale = Vector3.one * p.size;
        }
        Undo.RegisterCreatedObjectUndo(root, "Place Iron Veins");
        EditorSceneManager.MarkSceneDirty(root.scene);
        return places.Length;
    }
}
