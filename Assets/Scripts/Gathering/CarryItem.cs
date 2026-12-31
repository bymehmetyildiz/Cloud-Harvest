using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Kaynaktan çıkan, yerden alınıp elde taşınan eşya. Orta alt noktası (pivot) yere oturur.</summary>
public class CarryItem : MonoBehaviour
{
    public CollectibleType type;
    [HideInInspector] public int amount = 1;
    [Tooltip("Tamirde kaç malzeme sayılır (büyük odun yığını 2).")]
    public int units = 1;
    [Tooltip("Sırayla üst üste dizilerek beliren parçalar (odunlar). Boşsa eşya tek parça belirir.")]
    public Transform[] pieces;
    [Tooltip("Ticaret malıysa tüccarın verdiği altın")]
    public int price;
    public float height = 0.4f;
    public float depth = 0.4f;

    public bool Ready { get; private set; }
    /// <summary>Yığından ya da vagondan alınınca bir kez çağrılır.</summary>
    public System.Action Taken;

    static readonly List<CarryItem> lying = new List<CarryItem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => lying.Clear();

    void OnDisable() => lying.Remove(this);

    /// <summary>Yerde sahipsiz duranlar; yığındaki ve vagondaki mallar hattın kaydındadır.</summary>
    public static IEnumerable<CarryItem> Loose { get { foreach (CarryItem i in lying) if (i.Taken == null) yield return i; } }

    /// <summary>Puf efektinin içinden belirir.</summary>
    public void Appear()
    {
        lying.Add(this);
        StartCoroutine(AppearRoutine());
    }

    public void Lift()
    {
        lying.Remove(this);
        Ready = false;
        transform.SetParent(null, true);
        System.Action taken = Taken;
        Taken = null;
        taken?.Invoke();
    }

    /// <summary>Yerinde duran malı oyuncuya açar ya da kapatır.</summary>
    public void Offer(bool on)
    {
        lying.Remove(this);
        if (on) lying.Add(this);
        Ready = on;
    }

    /// <summary>Elden, parent üzerindeki yerine kavisle atılır.</summary>
    public void Toss(Transform parent, Vector3 to, bool offer)
    {
        transform.SetParent(parent, true);
        StartCoroutine(TossRoutine(to, offer));
    }

    IEnumerator TossRoutine(Vector3 to, bool offer)
    {
        Vector3 from = transform.localPosition;
        Quaternion turn = transform.localRotation;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
        {
            transform.localPosition = Vector3.Lerp(from, to, t) + Vector3.up * 0.45f * Mathf.Sin(t * Mathf.PI);
            transform.localRotation = Quaternion.Slerp(turn, Quaternion.identity, t);
            yield return null;
        }
        transform.localPosition = to;
        transform.localRotation = Quaternion.identity;
        if (offer) Offer(true);
    }

    /// <summary>Verilen noktaya uçup küçülerek kaybolur.</summary>
    public void Vanish(Vector3 to)
    {
        lying.Remove(this);
        Ready = false;
        StartCoroutine(VanishRoutine(to));
    }

    IEnumerator VanishRoutine(Vector3 to)
    {
        Vector3 from = transform.position;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
        {
            transform.position = Vector3.Lerp(from, to, t) + Vector3.up * 0.3f * Mathf.Sin(t * Mathf.PI);
            transform.localScale = Vector3.one * Mathf.Lerp(1, 0.2f, t);
            yield return null;
        }
        Destroy(gameObject);
    }

    /// <summary>Elden yere, verilen noktaya bırakılır.</summary>
    public void PutDown(Vector3 spot)
    {
        lying.Add(this);
        StartCoroutine(Fall(spot));
    }

    public static CarryItem Nearest(Vector3 from, float range)
    {
        CarryItem best = null;
        float bestSqr = range * range;
        foreach (CarryItem i in lying)
        {
            float d = FlatSqr(i.transform.position - from);
            if (i.Ready && d <= bestSqr) { bestSqr = d; best = i; }
        }
        return best;
    }

    /// <summary>Yerde duran eşyanın üstünde kaynak yeniden belirmesin.</summary>
    public static bool AnyWithin(Vector3 center, float range)
    {
        foreach (CarryItem i in lying)
            if (FlatSqr(i.transform.position - center) < range * range) return true;
        return false;
    }

    static float FlatSqr(Vector3 d) => d.x * d.x + d.z * d.z;

    IEnumerator AppearRoutine()
    {
        Transform[] parts = pieces != null && pieces.Length > 0 ? pieces : new[] { transform };
        var home = new Vector3[parts.Length];
        var size = new Vector3[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            home[i] = parts[i].localPosition;
            size[i] = parts[i].localScale;
            parts[i].localScale = Vector3.zero;
        }
        const float each = 0.28f, gap = 0.09f;
        float total = each + gap * (parts.Length - 1);
        for (float t = 0; t < total; t += Time.deltaTime)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                float k = Mathf.Clamp01((t - i * gap) / each);
                parts[i].localScale = size[i] * Pop(k);
                parts[i].localPosition = home[i] + Vector3.up * 0.5f * (1 - k) * (1 - k);
            }
            yield return null;
        }
        for (int i = 0; i < parts.Length; i++) { parts[i].localPosition = home[i]; parts[i].localScale = size[i]; }
        Ready = true;
    }

    /// <summary>0'dan 1'e, sonda hafif taşarak.</summary>
    static float Pop(float k) { float q = k - 1; return k <= 0 ? 0 : 1 + 2.7f * q * q * q + 1.7f * q * q; }

    IEnumerator Fall(Vector3 spot)
    {
        Vector3 start = transform.position;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.22f)
        {
            transform.position = Vector3.Lerp(start, spot, t) + Vector3.up * 0.15f * Mathf.Sin(t * Mathf.PI);
            yield return null;
        }
        transform.position = spot;
        Ready = true;
    }
}
