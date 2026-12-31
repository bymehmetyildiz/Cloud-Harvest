using System;
using UnityEngine;

/// <summary>Düzeni kurulmuş adalara arada bir gelen iskelet baskınları: Assets/Resources/RaidBook.</summary>
[CreateAssetMenu(menuName = "Cloud Harvest/Raid Book")]
public class RaidBook : ScriptableObject
{
    [Serializable] public struct Crowd { [Min(0)] public int minions, rogues, warriors; }

    [Header("Zaman: yalnızca oynarken işler (sn)")]
    [Tooltip("Bu kadar adada üretim başlayınca baskınlar da başlar")]
    [Min(1)] public int islands = 2;
    [Tooltip("İlk baskına kadar geçen süre")]
    public float first = 300;
    [Tooltip("Sonraki baskınlar en az ve en çok bu kadar arayla gelir")]
    public float least = 420, most = 720;

    [Header("Gelenler: sırayla; bitince hep sonuncusu gelir")]
    public Crowd[] crowds;
    [Tooltip("Her baskında canları bu kadar artar (0.1 = onda bir)")]
    public float tougher = 0.1f;
    [Tooltip("Can artışı bu kadar baskından sonra durur")]
    public int hardest = 8;
    [Tooltip("İki oku ya da tüfeği olmayan oyuncuya en çok bu sıradaki kalabalık gelir (0 ilki)")]
    public int easy = 1;
    public Skeleton minion, rogue, warrior;

    [Header("Ödül")]
    public int coins = 25;
    [Tooltip("Köyün mutluluğuna katkısı")]
    public float cheer = 4;

    [Tooltip("Adayı korucu temizlediyse verilen altın")]
    public int guardCoins = 0;

    [Header("Yazılar: {0} adanın adı, {1} köylünün adı")]
    [TextArea] public string warning;
    [TextArea] public string saved;
    [Tooltip("Adayı korucu koruduysa")]
    [TextArea] public string guarded;

    [Header("Görünüş")]
    public Sprite icon;
    [Tooltip("Baskın boyunca mal yığınının yanında yanan ateş")]
    public GameObject fire;
    public float fireScale = 0.75f;
}
