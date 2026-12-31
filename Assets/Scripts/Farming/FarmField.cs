using UnityEngine;

public enum CropType
{
    Wheat,
    Carrot,
    Cabbage,
    Pumpkin,
    Watermelon,
}

/// <summary>
/// Tarla adasındaki tek bir tarla parseli.
/// Kilitli halde: çimen, yabani ot, kütük (temizlenmesi gereken alan).
/// Açık halde: sürülmüş toprak, ekin sıraları ve çit.
/// İleride yükseltme sistemi sadece SetUnlocked(true) çağıracak.
/// </summary>
public class FarmField : MonoBehaviour
{
    [Tooltip("Kayıt / save sistemi için benzersiz kimlik (örn. Field_02)")]
    public string fieldId;
    public CropType crop;
    [Tooltip("Açılış sırası: 1 = başlangıçta açık, sonrakiler yükseltmeyle açılır")]
    public int unlockOrder = 1;
    public bool unlocked;

    [Header("States")]
    public GameObject lockedState;
    public GameObject unlockedState;

    [Header("Hooks")]
    [Tooltip("Ekinlerin bulunduğu kök. Hasat / büyüme sistemi buradan okuyabilir.")]
    public Transform cropsRoot;
    [Tooltip("Hasat edilen ürünün vagona taşınmak için bırakılacağı nokta")]
    public Transform dropOffPoint;

    void Awake() => Apply();

    /// <summary>Kilitli parselde hâlâ toplanmamış (aktif) odun / taş / mantar sayısı.</summary>
    public int RemainingCollectibles =>
        lockedState ? lockedState.GetComponentsInChildren<Collectible>(false).Length : 0;

    /// <summary>Tüm toplanabilirler toplandıysa parsel ekime açılabilir.</summary>
    public bool IsCleared => RemainingCollectibles == 0;

    public void SetUnlocked(bool value)
    {
        unlocked = value;
        Apply();
    }

    // ---- Ekin ----

    readonly System.Collections.Generic.List<Transform> crops = new System.Collections.Generic.List<Transform>();
    int sownCount;
    float grown, shown;

    /// <summary>Sürülmüş toprağın kapladığı yer.</summary>
    public Bounds Plot
    {
        get
        {
            Renderer[] r = unlockedState.transform.Find("Ground").GetComponentsInChildren<Renderer>(true);
            if (plot.size == Vector3.zero)
            {
                // Kapalı nesnenin sınırı okunamaz; mesh'ten hesaplanır
                for (int i = 0; i < r.Length; i++)
                {
                    Bounds m = r[i].GetComponent<MeshFilter>().sharedMesh.bounds;
                    Vector3 c = r[i].transform.TransformPoint(m.center), s = r[i].transform.TransformVector(m.size);
                    var b = new Bounds(r[i].isPartOfStaticBatch ? r[i].transform.position : c, r[i].isPartOfStaticBatch ? Vector3.one : new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
                    if (i == 0) plot = b; else plot.Encapsulate(b);
                }
                plot.SetMinMax(plot.min, new Vector3(plot.max.x, transform.position.y + 1, plot.max.z)); // toprağın üstü
            }
            return plot;
        }
    }
    Bounds plot;

    /// <summary>sown: toprağın ne kadarı ekili, water: ekinin boyu (0 filiz, 1 olgun).</summary>
    public void Grow(GameObject crop, float sown, float water)
    {
        if (crops.Count == 0)
        {
            const int Side = 4;
            Bounds p = Plot;
            for (int i = 0; i < Side * Side; i++)
            {
                var at = new Vector3(p.min.x + (i % Side + 0.5f) * p.size.x / Side, p.max.y, p.min.z + (i / Side + 0.5f) * p.size.z / Side);
                GameObject g = Instantiate(crop, at, Quaternion.Euler(0, i * 90 % 360, 0), cropsRoot ? cropsRoot : unlockedState.transform);
                g.SetActive(false);
                crops.Add(g.transform);
            }
        }
        sownCount = Mathf.RoundToInt(crops.Count * sown);
        grown = water;
        if (sownCount == 0) shown = 0;
        for (int i = 0; i < crops.Count; i++) crops[i].gameObject.SetActive(i < sownCount);
        Resize();
    }
    /// <summary>Susuz kalan ekin sararıp yatar.</summary>
    public bool Dry { get; set; }
    float dryness;
    static MaterialPropertyBlock tint;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void Fade()
    {
        dryness = Mathf.MoveTowards(dryness, Dry ? 1 : 0, Time.deltaTime * 0.7f);
        tint ??= new MaterialPropertyBlock();
        tint.SetColor(BaseColor, Color.Lerp(Color.white, new Color(0.62f, 0.45f, 0.34f), dryness));
        foreach (Transform c in crops)
        {
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(dryness > 0 ? tint : null);
            c.localRotation = Quaternion.Euler(0, c.localEulerAngles.y, 0);
        }
        Resize();
    }

    /// <summary>İlk çocuk filiz, ikincisi başaklı hali; yolun yarısından önce filiz büyür.</summary>
    void Resize()
    {
        bool ripe = shown > 0.4f;
        float tall = ripe ? Mathf.Lerp(0.45f, 1, (shown - 0.4f) / 0.6f) : Mathf.Lerp(1, 1.8f, shown / 0.4f);
        foreach (Transform c in crops)
        {
            c.GetChild(0).gameObject.SetActive(!ripe);
            c.GetChild(1).gameObject.SetActive(ripe);
            c.localScale = new Vector3(1, tall * (1 - 0.45f * dryness), 1);
        }
    }

    void Update()
    {
        if (crops.Count == 0) return;
        if (dryness != (Dry ? 1 : 0)) Fade();
        if (shown == grown) return;
        shown = Mathf.MoveTowards(shown, grown, Time.deltaTime * 0.5f);
        Resize();
    }

    void Apply()
    {
        if (lockedState) lockedState.SetActive(!unlocked);
        if (unlockedState) unlockedState.SetActive(unlocked);
    }

    [ContextMenu("Unlock")]
    void UnlockFromMenu() => SetUnlocked(true);

    [ContextMenu("Lock")]
    void LockFromMenu() => SetUnlocked(false);

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (dropOffPoint)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(dropOffPoint.position, 0.4f);
        }
    }
#endif
}
