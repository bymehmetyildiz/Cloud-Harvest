using UnityEngine;

/// <summary>Dövüş ayarları: Assets/Resources/CombatBook. İskeletlerin canı ve hızı kendi prefablarındadır.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Combat Book")]
public class CombatBook : ScriptableObject
{
    [Header("Oyuncu")]
    [Min(1)] public int health = 5;
    [Tooltip("Son darbeden bu kadar sonra can dolmaya başlar (sn)")]
    public float healAfter = 4;
    [Tooltip("Can bu aralıkla birer birer dolar (sn)")]
    public float healEvery = 0.8f;
    [Tooltip("Darbeden sonra bu kadar süre yeni darbe almaz (sn)")]
    public float safeTime = 0.7f;

    [Header("Arbalet: dururken yakındaki düşmana kendi ateş eder")]
    public GameObject weapon;
    public Vector3 weaponRotation;
    [Tooltip("Okun çıktığı yer, arbaletin kendi yerine göre")]
    public Vector3 weaponMuzzle = new Vector3(0, 0.05f, 0.9f);
    public GameObject arrow;
    public float range = 6;
    public float shootEvery = 0.4f;
    public int damage = 1;
    public float arrowSpeed = 12;

    [Header("Pompalı tüfek: kısa menzil, mermilerin yolundaki herkesi vurup savurur")]
    public GameObject shotgun;
    public Vector3 shotgunRotation;
    [Tooltip("Namlunun ucu, tüfeğin kendi yerine göre")]
    public Vector3 muzzle = new Vector3(0, 0.05f, 1.15f);
    public GameObject pellet;
    public float pelletSpeed = 14;
    public float blastRange = 4.2f;
    [Tooltip("Mermilerin açılması (derece); küçükse düz giderler")]
    public float blastAngle = 6;
    [Tooltip("Vurduğu yolun genişliği (m)")]
    public float blastWidth = 1.4f;
    public float blastEvery = 0.8f;
    public int blastDamage = 3;
    [Tooltip("Vurulanı geri ittiği yol (m)")]
    public float blastPush = 0.9f;
    public int pellets = 5;
    public GameObject blastEffect;
    public float blastScale = 0.4f;
    [Tooltip("Silah değiştirme düğmesindeki resimler")]
    public Sprite weaponIcon, shotgunIcon;

    [Header("Silahı taşıma")]
    [Tooltip("Son ateşten ya da silah değiştirmeden sonra elde kalma süresi (sn); sonra sırta asılır")]
    public float holdTime = 15;
    [Tooltip("Nişanda elin yeri, karaktere göre (kol 30 cm)")]
    public Vector3 aimHand = new Vector3(0.25f, 0.5f, 0.3f);
    [Tooltip("Nişanda gövdenin dönüşü; eksi değer sağ omzu öne getirir (derece)")]
    public float aimTwist = -30;
    [Tooltip("Yürürken elin yeri ve namlunun yere eğimi (derece)")]
    public Vector3 carryHand = new Vector3(0.28f, 0.33f, 0.1f);
    public float carryTilt = 22;
    [Tooltip("Avucun geldiği yer, silaha göre (m)")]
    public Vector3 weaponGrip = new Vector3(0, -0.04f, -0.05f), shotgunGrip = new Vector3(0, -0.03f, -0.02f);
    public float weaponScale = 1, shotgunScale = 0.75f;
    [Tooltip("Sırttaki yeri ve duruşu, karaktere göre")]
    public Vector3 weaponBack = new Vector3(0.26f, 0.45f, -0.24f), weaponBackTurn = new Vector3(316.26f, 266.82f, 92.2f);
    public Vector3 shotgunBack = new Vector3(0.2f, 0.51f, -0.31f), shotgunBackTurn = new Vector3(316.26f, 266.82f, 92.2f);

    [Header("Efektler")]
    public GameObject hitEffect;
    public float hitScale = 0.3f;
    public GameObject deathEffect;
    public float deathScale = 0.5f;

    [Header("İskeletlerin sahnedeki ilk yerleri; menü: Cloud Harvest/Combat")]
    public Skeleton[] kinds;
    [Tooltip("w: kinds içindeki sırası")]
    public Vector4[] places;
}
