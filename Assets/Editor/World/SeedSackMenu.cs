using UnityEditor;
using UnityEngine;

/// <summary>Çiftçinin aradığı tohum çuvallarını sahneye koyar; sonra elle taşınabilir. Konmazsa oyun başında JobBook'taki yerlerde belirir.</summary>
public static class SeedSackMenu
{
    [MenuItem("Cloud Harvest/Village/Place Seed Sacks In Scene")]
    public static void Add()
    {
        GameObject root = Place();
        if (root) Selection.activeGameObject = root;
    }

    /// <summary>Çuvallar sahnedeyse dokunmaz, null döner.</summary>
    public static GameObject Place()
    {
        JobBook book = Resources.Load<JobBook>("JobBook");
        if (!book || GameObject.Find("/Seed_Sacks")) return null;
        var root = new GameObject("Seed_Sacks");
        foreach (Vector3 at in book.sacks)
        {
            var g = (CarryItem)PrefabUtility.InstantiatePrefab(book.seedSack, root.transform);
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, at.x * 40, 0));
        }
        Undo.RegisterCreatedObjectUndo(root, "Place Seed Sacks");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        return root;
    }
}
