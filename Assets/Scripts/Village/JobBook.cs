using System;
using UnityEngine;

/// <summary>Köylülerin konuşmaları ve çiftçinin işleri: Assets/Resources/JobBook.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Job Book")]
public class JobBook : ScriptableObject
{
    [Serializable]
    public class Person
    {
        public Villager villager;
        public string name;
        [Tooltip("İşi yokken sırayla söyledikleri")]
        [TextArea] public string[] chat;
    }

    /// <summary>Demircinin istediği bir malzeme. maker doluysa onu başka bir köylü, price karşılığında yapar.</summary>
    [Serializable]
    public class Errand
    {
        public string track;
        public CollectibleType item;
        [Min(1)] public int amount = 1;
        [TextArea] public string[] ask;
        [Header("Başka bir köylü yapıyorsa")]
        public Villager maker;
        public string findMaker;
        public string makerTrack;
        public CollectibleType price;
        public int priceAmount;
        [Tooltip("Önce çiftçinin ilk tarlası bitsin")]
        public bool needsField;
        [TextArea] public string[] makerAsk;
        [TextArea] public string makerThanks;
        public CarryItem product;
    }

    public enum Gift { Weapon, Wrench, Shotgun, Ranger, Saw }

    /// <summary>Demircinin yaptığı bir alet: malzemeler, dövme süresi ve sözleri.</summary>
    [Serializable]
    public class Order
    {
        [Tooltip("Kayıtta tutulan ad; değiştirme")]
        public string id;
        public Gift gift;
        [Tooltip("Doluysa iş, MineBook'taki bu maden temizlenince başlar")]
        public string afterMine;
        public Errand[] errands;
        [Tooltip("Son malzemeden sonra; son sayfa beklerken de söylenir")]
        [TextArea] public string[] forging;
        public float forgeSeconds = 30;
        [TextArea] public string[] ready;
        [Tooltip("Köşedeki yazılar: dövülürken ve hazır olunca")]
        public string making;
        public string take;
        [Tooltip("Bildirimler: hazır olunca ve alınca")]
        [TextArea] public string done;
        [TextArea] public string got;
        [Tooltip("Doluysa alet oyuncunun eline verilir, bir köylüye götürülür")]
        public CarryItem product;
        [Tooltip("Götürülmeden kaybolursa demircinin yenisini verirken söylediği")]
        [TextArea] public string again;
    }

    /// <summary>Buğdaydan ekmeğe: fırıncının unu, bahçıvanın tarlası.</summary>
    [Serializable]
    public class Bread
    {
        [Tooltip("Bahçıvan boşsa bu iş hiç başlamaz")]
        public Villager baker, gardener;
        [Tooltip("Bahçıvan bu yapı tamir edilince gelir")]
        public string bakery = "Bakery";
        public string well = "Well";
        [Tooltip("Bahçıvanın dinlendiği yer ve buğday çuvalını koyduğu yer")]
        public Vector3 rest;
        public Vector3 sackAt;
        [Header("Fırıncı: iş başında ve ilk ekmekte")]
        [TextArea] public string[] flour;
        [TextArea] public string[] loaf;
        [Header("Bahçıvan: son sayfa, iş sürerken hatırlatılır")]
        [TextArea] public string[] clear;
        [TextArea] public string[] mendWell;
        [TextArea] public string[] seeds;
        [TextArea] public string[] sowing;
        [TextArea] public string[] growing;
        [Header("Çiftçi tohumu verirken")]
        [TextArea] public string[] spare;
        [TextArea] public string ready;
        public CarryItem sack;
        [Tooltip("Fırının bacasından çıkan duman")]
        public ParticleSystem smoke;
        public Vector3 smokeAt;
    }

    /// <summary>Pazarcının sebzesi: tohum için çiftçinin tavukları ve kargaları.</summary>
    [Serializable]
    public class Market
    {
        [Tooltip("Pazarcı boşsa bu iş hiç başlamaz")]
        public Villager seller;
        [Header("Pazarcı: henüz ekmek yokken, iş başında ve ilk kasada")]
        [TextArea] public string[] settle;
        [TextArea] public string[] ask;
        [TextArea] public string[] thanks;
        [Header("Bahçıvan: son sayfa, iş sürerken hatırlatılır")]
        [TextArea] public string[] seeds;
        [TextArea] public string[] sowing;
        [TextArea] public string[] growing;
        [Header("Çiftçi: tavuklar, kargalar, tohum")]
        [TextArea] public string[] askHens;
        [TextArea] public string[] askCrows;
        [TextArea] public string[] gift;
        [Header("Bildirimler")]
        [TextArea] public string hensHome;
        [TextArea] public string crowsGone;
        [TextArea] public string ready;
        [Header("Tavuklar ve kümes")]
        public CarryItem hen;
        [Min(1)] public int hens = 3;
        [Tooltip("Kaçan tavukların gezdiği yerler")]
        public Vector3[] henSpots;
        public GameObject coop;
        public Vector3 coopAt;
        public float coopYaw = 180;
        [Header("Kargalar ve korkuluk")]
        public Crow crow;
        [Min(1)] public int crows = 5;
        [Tooltip("Başakların üstüne konmaları için topraktan yükseklik")]
        public float crowHeight = 0.62f;
        [Tooltip("Tarlanın dışında en çok bu kadar uzağa konarlar")]
        public float crowRange = 0.6f;
        [Tooltip("Büsbütün kaçmadan önce kaç kez yeniden konarlar")]
        public int crowNerve = 3;
        public GameObject scarecrow;
        public Vector3 scareAt;
        public float scareYaw = 180;
        [Header("Tohum, hasat ve tezgâh")]
        public CarryItem seed;
        [Tooltip("Bahçıvanın kasayı bıraktığı yer")]
        public Vector3 crateAt;
        [Tooltip("Pazarcının yanında, malı varken duran tezgâh")]
        public GameObject stall;
        public Vector3 stallAt;
        public float stallYaw = 180;
    }

    /// <summary>Mobilyacının köye yaptığı bir eşya.</summary>
    [Serializable]
    public class Piece
    {
        [Tooltip("Köydeki yerinde duran hali")]
        public GameObject prefab;
        [Tooltip("Taşınırken")]
        public CarryItem item;
        public Vector3 at;
        public float yaw;
        [Tooltip("Doluysa ancak bu yapı onarılınca yapılır")]
        public string after;
        [Tooltip("Yerine konunca çıkan bildirim")]
        [TextArea] public string news;
    }

    /// <summary>Mobilyacı: odundan eşya yapar.</summary>
    [Serializable]
    public class Wood
    {
        [Tooltip("Mobilyacı boşsa bu iş hiç başlamaz")]
        public Villager carpenter;
        [Tooltip("İlk masanın sahibi")]
        public Villager first;
        [Tooltip("Mobilyacı bu yapı tamir edilince gelir")]
        public string workshop = "Lumber_Mill";
        [Tooltip("Beklediği yer, testerenin önü, çaktığı yer, testerenin kendisi ve masayı bıraktığı yer")]
        public Vector3 rest;
        public Vector3 sawAt, bench, saw, putAt;
        [Tooltip("İlk masa için istediği odun")]
        [Min(1)] public int amount = 4;
        [Tooltip("Bir eşyanın yapım süresi (sn)")]
        public float seconds = 25;
        [Header("Mobilyacı: bahçıvanın işi sürerken, isterken, başlarken, yaparken, bitince")]
        [TextArea] public string[] settle;
        [Tooltip("Son sayfa, iş sürerken hatırlatılır")]
        [TextArea] public string[] ask;
        [TextArea] public string[] start;
        [TextArea] public string[] busy;
        [TextArea] public string[] finished;
        [Header("Masanın sahibi teşekkür ederken")]
        [TextArea] public string[] thanks;
        [TextArea] public string ready;
        [Header("Testere kırılınca: anlatırken, yenisi takılınca, bildirim")]
        [TextArea] public string[] cracked;
        [TextArea] public string[] mended;
        [TextArea] public string crackNews;
        [Tooltip("Kırık bıçak ve yere düşen parçası; boşsa testere hiç kırılmaz")]
        public Mesh brokenBlade;
        public GameObject shard;
        public Vector3 shardAt;
        [Tooltip("Köye bu kadar eşya konunca kırılır; demirciye sıra gelirse daha erken")]
        public int cracksAfter = 2;
        public string smithy = "Smithy";
        [Tooltip("Sırayla yapılır; ilki oyuncunun taşıdığı masadır")]
        public Piece[] pieces = new Piece[0];
    }

    /// <summary>Onarımı kutlanan büyük bina.</summary>
    [Serializable]
    public class Party
    {
        [Tooltip("RepairPlan'daki Path ile aynı")]
        public string site;
        [TextArea] public string news;
        [Tooltip("Mutluluk barına eklenen")]
        public float mood = 12;
        [Header("Havai fişek")]
        public GameObject firework;
        public Vector3 skyAt;
        public float spread = 3;
        public float fireworkScale = 0.5f;
        [Min(0)] public int rockets = 9;
        [Header("Onarıldıktan sonra tüten baca")]
        public ParticleSystem smoke;
        public Vector3 smokeAt;
    }

    public Person[] people;

    public Bread bread = new Bread();
    public Wood wood = new Wood();
    [Header("Pazarcı: tohumdan tezgâha")]
    public Market market = new Market();
    [Header("Büyük onarımların kutlaması")]
    public Party[] feasts = new Party[0];

    [Header("Çiftçinin işleri: temizle, ek, sula. Her tarlada baştan başlar")]
    [Tooltip("Çiftçinin TradePlan'daki hattı (route)")]
    public string farmRoute;
    [Tooltip("Her satır ayrı sayfa; son sayfa, iş sürerken yeniden konuşunca hatırlatılır")]
    [TextArea] public string[] clear;
    [TextArea] public string[] seeds;
    [TextArea] public string[] water;
    [TextArea] public string[] thanks;
    [Tooltip("İkinci ve sonraki tarlalarda")]
    [TextArea] public string[] clearNext;
    [TextArea] public string[] waterNext;
    [TextArea] public string[] thanksNext;
    [Min(1)] public int seedsNeeded = 3, waterNeeded = 3;

    [Header("Eşyalar")]
    public CarryItem seedSack;
    public CarryItem waterBucket;
    [Tooltip("Toprağın her karesinde büyüyen ekin")]
    public GameObject crop;
    public GameObject splash;
    [Tooltip("Tohum çuvallarının ilk yerleri; menü: Cloud Harvest/Village/Place Seed Sacks In Scene")]
    public Vector3[] sacks;
    [Tooltip("Su alınabilen kuyuların sahnedeki yerleri")]
    public string[] wells;
    [Tooltip("Ticaret adasındaki kuyunun yolunu açan köprü")]
    public string tradeBridge = "Trade_Island/Bridge_ToCentralIsland";

    [Header("Demircinin işleri: sırayla yaptıkları")]
    public Villager smith;
    public Order[] orders;
    [Tooltip("Bozuk trenlerden kopup dağılan hurda ve sahnedeki ilk yerleri")]
    public CarryItem scrap;
    public Vector3[] scraps;
    public GameObject wrench;
    public Vector3 wrenchTurn;
    public Sprite wrenchIcon;
    [Tooltip("Gökten düşen demirin kaynağı ve sahnedeki ilk yerleri")]
    public Collectible skyIron;
    public Vector3[] shards;

    public Person Of(Villager kind) => Array.Find(people, p => p.villager == kind);
}
