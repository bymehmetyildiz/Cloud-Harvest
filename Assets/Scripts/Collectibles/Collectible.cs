using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Toplanabilir kaynak: ağaç, odun, taş, mantar, maden, kristal.
/// Toplama kodu yalnızca Harvest() ve FindNearest() kullanır; tükenme ve yeniden büyüme burada yönetilir.
/// </summary>
public class Collectible : MonoBehaviour
{
    public CollectibleType collectibleType;
    public Renewal renewal = Renewal.Regrows;
    [Tooltip("Doluyken verdiği toplam miktar. Endless kaynakta kullanılmaz.")]
    public int amount = 1;
    [Tooltip("Tükendikten sonra yeniden dolma süresi (sn). Bölgedeki benzerleri azaldıkça 3 kata kadar hızlanır.")]
    public float regrowTime = 90f;
    [Tooltip("Ağaç kesilince yerinde kalan kütük. Doluysa kaynak fidandan büyüyerek döner.")]
    public GameObject stumpPrefab;
    [Tooltip("Kapalıysa yalnızca manzaradır: buton çıkmaz, oyuncu ve işçi toplayamaz (çam olmayan ağaçlar).")]
    public bool harvestable = true;

    /// <summary>Bir daha gelmeyecek bir kaynak bitti (kayıt için).</summary>
    public static event Action<Collectible> Finished;
    /// <summary>Kaynağı kayıtta tanıtan ad: sahnedeki yeri değişmez.</summary>
    public string SaveId => name + "@" + Mathf.RoundToInt(transform.position.x * 10) + "," + Mathf.RoundToInt(transform.position.y * 10) + "," + Mathf.RoundToInt(transform.position.z * 10);

    public event Action<Collectible> Depleted;
    public event Action<Collectible> Regrown;

    public int Remaining { get; private set; }
    /// <summary>Can (1 = dolu). Yarım bırakılan işte kaldığı yerde durur.</summary>
    public float Health { get; set; } = 1;
    /// <summary>Çarpışma kutularının tamamı; ağaçta yalnızca gövde.</summary>
    public Bounds Body { get; private set; }
    public bool CanHarvest => isActiveAndEnabled && harvestable && !scenery && (renewal == Renewal.Endless || Remaining > 0);

    const float WallHeight = 2f;      // oyuncunun adım yüksekliğinden (0.3) çok yüksek: üstüne çıkılamaz
    const float StumpShare = 0.35f;   // sürenin bu kadarında kütük durur, kalanında fidan büyür
    const float SaplingScale = 0.15f;

    static readonly List<Collectible> all = new List<Collectible>();
    static Player player;

    bool scenery;
    Vector3 fullScale;
    float reach;
    Renderer[] renderers;
    Collider[] colliders;
    GameObject stump;

    void Awake()
    {
        Remaining = Mathf.Max(1, amount);
        scenery = GetComponentInParent<WorldScenery>();              // uzaktaki süs ağaçları
        if (GetComponentInParent<FarmField>(true)) renewal = Renewal.OneTime; // tarla temizlenince temiz kalmalı
        fullScale = transform.localScale;
        MakeSolid();
    }

    void OnEnable()
    {
        if (!scenery) all.Add(this);
        if (Remaining == 0) StartCoroutine(Regrow());
    }

    void OnDisable() => all.Remove(this);

    void OnDestroy() { if (stump) Destroy(stump); }

    /// <summary>Kaynaktan en çok power kadar alır, gerçekten alınan miktarı döndürür.</summary>
    public int Harvest(int power = 1)
    {
        if (!CanHarvest || power <= 0) return 0;
        if (renewal == Renewal.Endless) return power;
        int taken = Mathf.Min(power, Remaining);
        Remaining -= taken;
        if (Remaining > 0) return taken;
        if (renewal == Renewal.OneTime) { gameObject.SetActive(false); Finished?.Invoke(this); }
        else StartCoroutine(Regrow());
        Depleted?.Invoke(this);
        return taken;
    }

    /// <summary>İşçi ya da oyuncu için şu an toplanabilen en yakın kaynak; yoksa null.</summary>
    public static Collectible FindNearest(CollectibleType type, Vector3 from, float maxDistance = Mathf.Infinity)
    {
        Collectible best = null;
        float bestSqr = maxDistance * maxDistance;
        foreach (Collectible c in all)
        {
            if (c.collectibleType != type || !c.CanHarvest) continue;
            float d = (c.transform.position - from).sqrMagnitude;
            if (d <= bestSqr) { bestSqr = d; best = c; }
        }
        return best;
    }

    /// <summary>Şu an toplanabilenler, yakından uzağa.</summary>
    public static List<Collectible> Around(CollectibleType type, Vector3 from, float range)
    {
        List<Collectible> found = all.FindAll(c => c.collectibleType == type && c.CanHarvest && (c.transform.position - from).sqrMagnitude < range * range);
        found.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
        return found;
    }

    /// <summary>Türü ne olsun, kenarına range kadar yaklaşılmış en yakın kaynak; önde olan yeğlenir.</summary>
    public static Collectible FindInReach(Vector3 from, Vector3 forward, float range)
    {
        Collectible best = null;
        float bestScore = Mathf.Infinity;
        foreach (Collectible c in all)
        {
            Vector3 to = c.transform.position - from;
            if (Mathf.Abs(to.x) > 8 || Mathf.Abs(to.z) > 8 || Mathf.Abs(to.y) > 2 || !c.CanHarvest) continue;
            Vector3 gap = c.EdgeTowards(from) - from;
            gap.y = to.y = 0;
            if (gap.magnitude > range) continue;
            float score = gap.magnitude + Vector3.Angle(forward, to) / 180f * 0.5f;
            if (score < bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    /// <summary>Kaynağın, verilen noktaya en yakın kenarı.</summary>
    public Vector3 EdgeTowards(Vector3 from) => Body.ClosestPoint(new Vector3(from.x, Body.center.y, from.z));

    IEnumerator Regrow()
    {
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>();
        bool tree = stumpPrefab;
        transform.localScale = fullScale;
        Show(false);
        if (tree) { if (!stump) stump = MakeStump(); stump.SetActive(true); }
        else SetColliders(false);

        float age = 0, hidden = regrowTime * (tree ? StumpShare : 1);
        while (age < hidden) { yield return null; age += Time.deltaTime * Speed(); }
        // Oyuncunun içinde ya da burnunun dibinde belirmesin
        while (PlayerWithin(reach + (tree ? 0.6f : 3f)) || (!tree && CarryItem.AnyWithin(transform.position, reach + 0.3f))) yield return null;

        if (stump) stump.SetActive(false);
        bool scalable = !renderers[0].isPartOfStaticBatch;
        if (scalable) transform.localScale = fullScale * SaplingScale;
        Show(true);
        SetColliders(true);
        float grown = 0, growTime = tree ? regrowTime * (1 - StumpShare) : 0.4f;
        while (grown < growTime)
        {
            yield return null;
            if (PlayerWithin(reach + 0.6f)) continue; // büyürken oyuncuyu içine almasın
            grown += Time.deltaTime * (tree ? Speed() : 1);
            if (scalable) transform.localScale = fullScale * Mathf.Lerp(SaplingScale, 1, grown / growTime);
        }
        transform.localScale = fullScale;
        Remaining = Mathf.Max(1, amount);
        Health = 1;
        Regrown?.Invoke(this);
    }

    /// <summary>Çevrede aynı kaynaktan ne kadar azı kaldıysa o kadar hızlı büyür; orman tümden kesilse de işçi uzun beklemez.</summary>
    float Speed()
    {
        if (Time.time >= nextCount)
        {
            nextCount = Time.time + 2f;
            int total = 0, empty = 0;
            foreach (Collectible c in all)
            {
                if (!c.harvestable || c.collectibleType != collectibleType || (bool)c.stumpPrefab != (bool)stumpPrefab ||
                    (c.transform.position - transform.position).sqrMagnitude > 20f * 20f) continue;
                total++;
                if (c.renewal != Renewal.Endless && c.Remaining == 0) empty++;
            }
            speed = 1 + 2f * empty / Mathf.Max(1, total);
        }
        return speed;
    }
    float speed = 1, nextCount;

    bool PlayerWithin(float distance)
    {
        if (!player) player = FindFirstObjectByType<Player>();
        if (!player) return false;
        Vector3 d = player.transform.position - transform.position;
        return d.x * d.x + d.z * d.z < distance * distance;
    }

    void Show(bool on) { foreach (Renderer r in renderers) r.enabled = on; }
    void SetColliders(bool on) { foreach (Collider c in colliders) c.enabled = on; }

    GameObject MakeStump()
    {
        GameObject s = Instantiate(stumpPrefab, transform.position, Quaternion.Euler(0, transform.eulerAngles.y, 0), transform.parent);
        s.name = name + "_Stump";
        Bounds b = s.GetComponentInChildren<Renderer>().bounds;
        float width = TryGetComponent(out CapsuleCollider trunk) ? trunk.bounds.size.x * 0.85f : 0.8f;
        s.transform.localScale *= width / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
        return s;
    }

    // ---- Çarpışma: alçak kutular oyuncunun üstüne çıkabildiği basamaklardır; hepsi dik duvara çevrilir ----
    void MakeSolid()
    {
        colliders = SolidOnes();
        if (colliders.Length == 0) { FitBox(); colliders = SolidOnes(); }
        foreach (Collider c in colliders)
        {
            Vector3 e = c.bounds.extents;
            reach = Mathf.Max(reach, Mathf.Max(e.x, e.z));
            if (c is BoxCollider box) Raise(box);
        }
        Body = ShapeBounds();
    }

    /// <summary>Yanlardan çarpışma kutusu, yukarıdan modelin gerçek tepesi (kutular duvar gibi yükseltilmiştir).</summary>
    Bounds ShapeBounds()
    {
        var b = new Bounds(transform.position, Vector3.zero);
        for (int i = 0; i < colliders.Length; i++)
            if (i == 0) b = colliders[i].bounds; else b.Encapsulate(colliders[i].bounds);
        float top = transform.position.y + 0.1f;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
        b.SetMinMax(new Vector3(b.min.x, transform.position.y, b.min.z), new Vector3(b.max.x, top, b.max.z));
        return b;
    }

    /// <summary>Bilerek kapatılmış çarpışmalar (ağaç dalları) kapalı kalır.</summary>
    Collider[] SolidOnes() => Array.FindAll(GetComponentsInChildren<Collider>(), c => c.enabled);

    void FitBox()
    {
        var b = new Bounds();
        bool any = false;
        foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>())
        {
            if (!f.sharedMesh) continue;
            Matrix4x4 m = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            Bounds s = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = m.MultiplyPoint3x4(s.center + Vector3.Scale(s.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (any) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); any = true; }
            }
        }
        if (!any) return;
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = b.center;
        box.size = b.size;
    }

    static void Raise(BoxCollider box)
    {
        Vector3 up = box.transform.InverseTransformDirection(Vector3.up);
        int axis = Mathf.Abs(up.y) > 0.7f ? 1 : Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2;
        Vector3 size = box.size, center = box.center;
        float wanted = WallHeight / Mathf.Max(0.0001f, Mathf.Abs(box.transform.lossyScale[axis]));
        if (size[axis] >= wanted) return;
        center[axis] += Mathf.Sign(up[axis] * box.transform.lossyScale[axis]) * (wanted - size[axis]) / 2;
        size[axis] = wanted;
        box.size = size;
        box.center = center;
    }

    [ContextMenu("Harvest All (Play Mode)")]
    void HarvestAll() { if (Application.isPlaying) Harvest(int.MaxValue); }
}

public enum CollectibleType
{
    Stone,
    Wood,
    Food,
    Gold,
    Diamond,
    Metal,
    Trade, // köylülerin ürettiği, tüccara satılan mal kasası; kaynak olarak kullanılmaz
    Seed,  // tohum çuvalı
    Water, // su dolu kova
    SkyIron, // gökten düşen demir; yalnızca demirci ister
    Bread, // fırıncının ekmeği
    Rope,  // çiftçinin urganı
    Vegetable, // köy bahçesinin ürünü
    Scrap, // bozuk trenden kopan hurda; yalnızca demirci ister
    Ember, // golemin sönmeyen közü; yalnızca demirci ister
    Eye,   // büyücünün gözü; yalnızca demirci ister
    Wheat, // bahçıvanın biçtiği buğday; fırıncıya gider
    Furniture, // mobilyacının yaptığı eşya
    Saw, // demircinin dövdüğü testere bıçağı; mobilyacıya gider
    Hen, // çiftçinin kaçan tavuğu; kümese taşınır
    GreenSeed, // çiftçinin sebze tohumu; bahçıvana gider
}

public enum Renewal
{
    Regrows,  // biter, bir süre sonra geri gelir
    Endless,  // hiç bitmez (taş ocağındaki kayalar, büyük kristaller)
    OneTime,  // bir kez toplanır (tarlayı temizlerken)
}
