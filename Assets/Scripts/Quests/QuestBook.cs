using System;
using UnityEngine;

/// <summary>Köyün yaşlısı ve sırayla verdiği görevler: Assets/Resources/QuestBook.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Quest Book")]
public class QuestBook : ScriptableObject
{
    public enum Goal
    {
        Repair, // sitePath'teki yapıyı tamir et
        Bring,  // yaşlıya item taşı
        Farm,   // çiftçinin amount kadar tarlasını büyüt
        Clear,  // sitePath altındaki amount kaynağı topla
        Weapon, // demirciye silah yaptır
        Fight,  // sitePath adasındaki amount iskeleti yen
        Need,   // köylülerin toplam amount isteğini karşıla
        Garden, // köy bahçesinin amount parselini ek ve sula
        Hire,   // ilan panosundan amount işçi tut
        Mine,   // sitePath madenini amount kez temizle
        Wrench, // demirciye İngiliz anahtarı yaptır
        Train,  // sitePath hattının trenini çalıştır
        Shotgun, // demirciye tüfek yaptır
        Ranger, // amount adaya korucu ata
        Bread,  // fırıncıya ilk buğdayı götür
        Table,  // mobilyacının ilk masasını yaptır
        Saw,    // mobilyacının kırılan testeresini demirciye yaptır
        Stalls, // bahçenin ilk sebzesini pazarcıya ulaştır
    }

    [Serializable]
    public class Quest
    {
        [Tooltip("Ekranın köşesinde görünen kısa hedef")]
        public string title;
        [Tooltip("Görevi anlatırken söyledikleri; her satır ayrı sayfa")]
        [TextArea] public string[] ask;
        [Tooltip("Görev bitince söylediği")]
        [TextArea] public string thanks;
        public Goal goal;
        [Tooltip("Repair: yapının sahnedeki yeri, RepairPlan'daki Path ile aynı")]
        public string sitePath;
        [Tooltip("Bring: getirilecek malzeme")]
        public CollectibleType item;
        [Min(1)] public int amount = 1;
    }

    [Header("Yaşlı (sahnede VillageElder yoksa oyun başında buraya konur)")]
    public VillageElder elder;
    public Vector3 position;
    public float yaw = 180;

    [Header("Görevler")]
    public Quest[] quests;
    [TextArea] public string allDone;
    public Sprite talkIcon;
}
