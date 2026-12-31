using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Üretim adalarının kenarına nöbet noktalarını koyar; sonra elle taşınabilirler (adları RepairPlan'da geçer, değiştirme).</summary>
public static class RangerMenu
{
    const string Prefab = "Assets/Models/CloudHarvest_Village/Ranger_Post.prefab", Name = "Rangers";

    // Ad, koruduğu ada, x, z, baktığı yön
    static readonly (string name, string island, float x, float z, float yaw)[] places =
    {
        ("Farm", "Farm_Island", 24, 35, 160), ("Forest", "Forest_Island", -40.4f, 39.6f, 180), ("Quarry", "Quarry_Island", -64, 71, 150),
        ("Crystal", "Crystal_Island", -57.5f, 92.5f, 180), ("Mineral_Grove", "Mineral_Grove_Island", -13.5f, 109, 180),
    };

    [MenuItem("Cloud Harvest/World/Place Ranger Posts")]
    public static void Add() { if (Place() > 0) Selection.activeGameObject = GameObject.Find("/" + Name); }

    /// <summary>Eski taretleri kaldırır. Nöbet noktaları sahnede varsa dokunmaz; konanların sayısını döndürür.</summary>
    public static int Place()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        if (!prefab || GameObject.Find("/" + Name)) return 0;
        GameObject old = GameObject.Find("/Turrets");
        if (old) Undo.DestroyObjectImmediate(old);
        var root = new GameObject(Name);
        foreach (var p in places)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            g.name = "Post_" + p.name;
            g.GetComponent<RangerPost>().island = p.island;
            g.transform.SetPositionAndRotation(new Vector3(p.x, 1, p.z), Quaternion.Euler(0, p.yaw, 0));
        }
        Undo.RegisterCreatedObjectUndo(root, "Place Ranger Posts");
        EditorSceneManager.MarkSceneDirty(root.scene);
        return places.Length;
    }
}
