using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Köy bahçesindeki kaynakları, gök demirlerini ve orman iskeletlerini sahneye koyar; sonra elle taşınabilirler.</summary>
public static class StepTwoMenu
{
    const string Kubikos = "Assets/Models/KUBIKOS - World/Prefabs/", Medieval = "Assets/Models/Low Poly Medieval Environment Pack (35+ Props)/Prefabs/";

    /// <summary>Bahçenin toprağı: iki parselin güneybatı köşesi, her biri 4x4 kare.</summary>
    static readonly Vector3[] plots = { new Vector3(-21, 1, 22), new Vector3(-16, 1, 22) };

    // Her parselde: x, z (0..4), prefab, dönüş
    static readonly (float x, float z, string prefab, float yaw)[] mess =
    {
        (0.7f, 3.2f, Medieval + "Firewood_02.prefab", 25), (1.9f, 3.4f, Kubikos + "Rocks/Blue/RockSmallGroupBlue3.prefab", 80), (3.3f, 3.1f, Medieval + "Firewood_02.prefab", 110),
        (0.8f, 1.9f, Kubikos + "TreesAndPlants/MushroomRedGroup1.prefab", 0), (2.2f, 2.0f, Medieval + "Firewood_04.prefab", 60), (3.4f, 1.7f, Kubikos + "Rocks/Blue/RockSmallGroupBlue8.prefab", 200),
        (0.9f, 0.7f, Kubikos + "Rocks/Blue/RockSmallGroupBlue11.prefab", 140), (2.1f, 0.6f, Kubikos + "TreesAndPlants/MushroomYellowGroup1.prefab", 90), (3.3f, 0.6f, Medieval + "Firewood_02.prefab", 170),
    };

    [MenuItem("Cloud Harvest/Village/Fill Village Garden")]
    public static GameObject Garden()
    {
        GameObject root = Root("Village_Garden");
        if (!root) return null;
        for (int p = 0; p < plots.Length; p++)
            foreach (var m in mess)
            {
                // İkinci parsel birincinin aynadaki hali olsun, tekrar gibi durmasın
                var at = plots[p] + new Vector3(p == 0 ? m.x : 4 - m.x, 0, p == 0 ? m.z : 4 - m.z);
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(m.prefab), root.transform);
                g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, m.yaw + p * 130, 0));
                if (m.prefab.Contains("Rock")) g.transform.localScale *= 0.8f;
                if (!g.TryGetComponent(out Collectible c))
                {
                    c = g.AddComponent<Collectible>();
                    c.collectibleType = m.prefab.Contains("Firewood") ? CollectibleType.Wood : m.prefab.Contains("Rock") ? CollectibleType.Stone : CollectibleType.Food;
                }
                c.renewal = Renewal.OneTime;
                foreach (Transform t in g.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            }
        return Finish(root);
    }

    [MenuItem("Cloud Harvest/Village/Place Sky Iron")]
    public static GameObject Shards()
    {
        JobBook book = Resources.Load<JobBook>("JobBook");
        GameObject root = book && book.skyIron ? Root("Sky_Iron") : null;
        if (!root) return null;
        foreach (Vector3 at in book.shards)
            ((Collectible)PrefabUtility.InstantiatePrefab(book.skyIron, root.transform)).transform.SetPositionAndRotation(at, Quaternion.Euler(0, at.x * 70, 0));
        return Finish(root);
    }

    [MenuItem("Cloud Harvest/Combat/Place Forest Skeletons")]
    public static GameObject Skeletons()
    {
        CombatBook book = Resources.Load<CombatBook>("CombatBook");
        GameObject root = book ? Root("Forest_Skeletons") : null;
        if (!root) return null;
        foreach (Vector4 p in book.places)
            ((Skeleton)PrefabUtility.InstantiatePrefab(book.kinds[(int)p.w], root.transform)).transform.SetPositionAndRotation(new Vector3(p.x, p.y, p.z), Quaternion.Euler(0, p.x * 50, 0));
        return Finish(root);
    }

    /// <summary>Sahnede varsa null: elle taşınanlara dokunulmaz.</summary>
    static GameObject Root(string name) => GameObject.Find("/" + name) ? null : new GameObject(name);

    static GameObject Finish(GameObject root)
    {
        Undo.RegisterCreatedObjectUndo(root, root.name);
        EditorSceneManager.MarkSceneDirty(root.scene);
        return root;
    }
}
