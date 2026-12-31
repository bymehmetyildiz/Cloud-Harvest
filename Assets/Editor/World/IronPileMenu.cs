using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Sahnedeki toplanabilir demir parçalarını KayKit'in Parts_Pile_Large modeline çevirir; yerleri ve ayarları aynı kalır.</summary>
public static class IronPileMenu
{
    const string Model = "Assets/Models/KayKit/Resources/Assets/obj/Parts_Pile_Large.obj";
    /// <summary>Yığın, yerine geçtiği külçe kadar yer kaplasın.</summary>
    const float Size = 0.72f;

    [MenuItem("Cloud Harvest/World/Replace Iron Nuggets With Parts Pile")]
    public static void Swap() => Debug.Log("[Iron] " + Replace() + " demir parçası değişti.");

    /// <summary>Değişen parça sayısını döndürür; ikinci kez çalıştırılırsa bir şey yapmaz.</summary>
    public static int Replace()
    {
        var pile = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (!pile) return 0;
        Mesh mesh = pile.GetComponentInChildren<MeshFilter>().sharedMesh;
        Material[] look = pile.GetComponentInChildren<MeshRenderer>().sharedMaterials;
        int n = 0;
        foreach (Collectible c in Object.FindObjectsByType<Collectible>(FindObjectsSortMode.None).Where(c => c.collectibleType == CollectibleType.Metal))
        {
            var f = c.GetComponentInChildren<MeshFilter>();
            if (!f || f.sharedMesh == mesh || !c.name.StartsWith("Iron_Nuggets")) continue;
            Undo.RecordObject(f, "Replace Iron");
            Undo.RecordObject(f.GetComponent<MeshRenderer>(), "Replace Iron");
            Undo.RecordObject(c.transform, "Replace Iron");
            f.sharedMesh = mesh;
            f.GetComponent<MeshRenderer>().sharedMaterials = look;
            c.transform.localScale *= Size;
            // Çarpışma kutusu yeni modele göre
            foreach (Collider old in c.GetComponentsInChildren<Collider>())
                if (old is BoxCollider box) { Undo.RecordObject(box, "Replace Iron"); box.center = mesh.bounds.center; box.size = mesh.bounds.size; }
                else if (old is MeshCollider shape) { Undo.RecordObject(shape, "Replace Iron"); shape.sharedMesh = mesh; }
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return n;
    }
}
