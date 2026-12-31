using System;
using UnityEngine;

/// <summary>Köylülerin tekrarlayan ihtiyaçları, mutluluk ve köy bahçesi: Assets/Resources/NeedBook.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Need Book")]
public class NeedBook : ScriptableObject
{
    /// <summary>İhtiyaç karşılanmazsa köyde ne aksar?</summary>
    public enum Effect
    {
        Hunger, // ekmek yok: üreticiler yavaşlar
        Field,  // tarlalar kurur, hasat durur
        Market, // tüccar düşük fiyat verir
        Forge,  // trenler ve arbalet yavaşlar
        Lumber, // mobilyacının testeresi susar
    }

    [Serializable]
    public class Ask
    {
        public CollectibleType item;
        [Min(1)] public int amount = 2;
        [Tooltip("Doluysa ancak bu yapı onarılınca istenir")]
        public string after;
        [TextArea] public string[] say;
    }

    [Serializable]
    public class Need
    {
        public string id;
        public Villager villager;
        public Effect effect;
        [Tooltip("Sırayla istenir")]
        public Ask[] asks;
        [Tooltip("Köylü hazır olunca ilk isteğe kadar (sn)")]
        public float first = 60;
        [Tooltip("Karşılandıktan sonra yeni isteğe kadar (sn)")]
        public float every = 240;
        [Tooltip("İşler aksamadan önce beklediği süre (sn)")]
        public float patience = 200;
        public int coins = 5;
        [Header("Kısa bildirimler")]
        [TextArea] public string call;
        [TextArea] public string warn;
        [TextArea] public string late;
        [TextArea] public string thanks;
    }

    /// <summary>İlan panosundan tutulan işçi.</summary>
    [Serializable]
    public class Helper
    {
        [Tooltip("Hangi isteği karşılar (needs içindeki id)")]
        public string need;
        [Tooltip("Karşıladığı öteki istekler")]
        public string[] also = new string[0];
        public string title;
        [Tooltip("Panoda görünen kısa tanım")]
        public string duty;
        [Tooltip("Köylüsü henüz iş vermiyorsa panoda yazan")]
        public string notYet;
        public Villager villager;
        [Tooltip("Getirebildikleri; ötekiler oyuncuya kalır")]
        public CollectibleType[] gets;
        [Tooltip("Köy bahçesini de sular")]
        public bool garden;
        [Tooltip("İstek yokken de çalışır: yerdeki odunları, sonra ağaçları toplayıp yığına dizer")]
        public bool cuts;
        [Tooltip("Köylüye değil trenlere bakar; ücretini her bakımda alır")]
        public bool trains;
        [Tooltip("Tren ustası, oyuncu bu kadar bakımı kendi yapınca iş arar")]
        public int after;
        [Tooltip("Boşken beklediği yer")]
        public Vector3 rest;
        [Tooltip("Bir ağacı ya da kayayı kesme süresi (sn)")]
        public float seconds = 5;
        public int cost = 40;
        [Tooltip("Karşıladığı her istek için aldığı ücret")]
        public int wage = 4;
    }

    [Serializable]
    public struct Icon { public CollectibleType type; public Sprite sprite; }

    public Need[] needs;

    [Header("Mutluluk (0-100)")]
    public float startMood = 40;
    [Tooltip("Karşılanan her ihtiyaçta artar")]
    public float gain = 10;
    [Tooltip("Aksayan her iş için dakikada düşer")]
    public float drain = 4;
    [Tooltip("Altında işçi tutulamaz, taşıyıcılar çalışmaz")]
    public float low = 30;
    [Tooltip("Üstünde herkes daha hızlı üretir")]
    public float high = 75;
    [TextArea] public string lowText, lowOver, highText;
    [Tooltip("Köy mutsuzken köylülerin söyledikleri")]
    [TextArea] public string[] lowChat;

    [Header("Köy bahçesi")]
    [Tooltip("Önce temizlenecek kaynakların sahnedeki kökü")]
    public string gardenRoot = "Village_Garden";
    [Tooltip("Parsellerin ortası; her biri 4x4 metre")]
    public Vector3[] beds;
    [Tooltip("Parsellerin ekinleri, sırayla")]
    public GameObject[] crops;
    public float growSeconds = 75;
    [Min(1)] public int harvest = 2;
    public CarryItem vegetable;
    [Tooltip("Tohum alınan yapı")]
    public string mill;

    [Header("İşçi alma")]
    [Tooltip("Mutluluk bir kez buna ulaşınca ilan panosu açılır")]
    public float hireMood = 90;
    [Tooltip("Pano açılmadan önce onarılması gereken yapı")]
    public string hireAfter = "Cottage_01";
    [Tooltip("O yapı yıkıkken panoda yazan")]
    public string hireWait = "Ada halkının önce bir evi olmalı";
    [Tooltip("İsteği işçi karşılarsa mutluluk bu kadar artar")]
    public float helperGain = 4;
    [TextArea] public string hireText;
    [Tooltip("Tren ustası iş aramaya başlayınca")]
    [TextArea] public string keeperText;
    [Tooltip("Sahnede Notice_Board yoksa oyun başında buraya konur")]
    public GameObject board;
    public Vector3 boardAt;
    public float boardYaw = 180;
    public Helper[] helpers;

    [Header("Odun yığını")]
    [Tooltip("Oduncu tutulunca buraya konur")]
    public Woodpile pile;
    public Vector3 pileAt;
    public float pileYaw;
    [Tooltip("Oduncunun çalıştığı yer (x, z)")]
    public Rect cutArea = new Rect(-28, 20, 41, 40);
    [Tooltip("Bir ağacı kesme süresi (sn)")]
    public float fellSeconds = 9;
    [Tooltip("Mobilyacı günlük işi için yığını bunun altına indirmez")]
    [Min(0)] public int spare = 3;
    [Tooltip("Yerdeki odunlar bitip ağaçlara sıra gelince")]
    [TextArea] public string treesText;

    public Icon[] icons;

    public Sprite IconOf(CollectibleType type) => Array.Find(icons, i => i.type == type).sprite;
}
