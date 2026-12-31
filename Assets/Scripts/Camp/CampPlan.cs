using System;
using UnityEngine;

/// <summary>
/// İlk ada: kazma, testere ve çekici bulduran bulmacalar ve görev listesi. Assets/Resources/CampPlan.
/// Kamp sahnede durur; buradaki yerler değişince Cloud Harvest/World/Place Camp In Scene ile yeniden yerleştirilir.
/// </summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Camp Plan")]
public class CampPlan : ScriptableObject
{
    [Serializable]
    public class Climb
    {
        [Tooltip("Merdivenin dibi ve adacığın içine doğru yönün tersi (dışarı)")]
        public Vector3 foot;
        public Vector3 outward;
        public float top;
    }

    [Tooltip("İşaretlenirse oyuncu bütün aletlerle başlar, bulmacalar kurulmaz (oyunun devamını denemek için).")]
    public bool skip;

    [Tooltip("Kayıt yokken oyuncunun başladığı yer: çadırın önü, ateşin yanı. Sahnede Camp/Start_Point taşınarak değiştirilir.")]
    public Vector3 startAt = new Vector3(-11.3f, 1, 4.9f);

    [Header("Görev listesi")]
    public string[] steps = new string[5];
    [Tooltip("Köprünün RepairPlan'daki yeri")]
    public string bridge = "Camping_Area/Bridge";

    [Header("Kutu itme (. zemin, _ kutu giremez, 2 yükselti, 3 duvar, O çukur, S kutu, B yükseltideki kutu); ilk satır en kuzey")]
    public string[] field;
    [Tooltip("Güneybatı karesinin ortası")]
    public Vector3 fieldOrigin;
    [Tooltip("Patikanın yükseltiye vardığı kenar; patika buradan kuzeye iner")]
    public Vector3 pathTop;

    [Header("Adacıklar (modelleri dünyadaki yerinde üretildi)")]
    public GameObject[] islets;
    public Climb pickaxeLadder;
    public Climb viewLadder;
    public Vector3 pickaxeChest;
    public Vector3 sawChest;
    [Tooltip("Asansörün kolu bu sandıktadır")]
    public Vector3 viewChest;

    [Header("Asansör: platformun üst kattaki yeri, alt katın yüksekliği")]
    public Vector3 lift;
    public float liftDown;

    [Header("Çekicin sandığını taşıyan terazi: direğin dibi; sandık batısında, kefe doğusunda")]
    public GameObject scale;
    public Vector3 scaleAt;

    [Header("Meşaleler; asansör çalışınca sırayla yanar")]
    public Vector3[] torches;

    [Header("Yolu kapatan kayalar")]
    public Vector3[] boulders;
    public GameObject boulder;

    [Header("Modeller")]
    public GameObject crate;
    public float crateScale = 2;
    public GameObject grass, soil, ladder, leverHandle, liftFrame, liftPlatform, torch;
    [Tooltip("Kapalı sandık; açılınca chestEmpty ile değişir")]
    public GameObject chest;
    public GameObject chestEmpty;
    public Sprite climbIcon, chestIcon, leverIcon;
}
