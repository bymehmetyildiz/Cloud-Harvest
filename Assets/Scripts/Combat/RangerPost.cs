using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Üretim adasının kenarındaki nöbet noktası. Oyun başında yalnızca eski direği durur; demirci korucu arbaletlerini
/// yapınca malzemesi taşınıp kurulur (RepairSite) ve adanın korucusu göreve gelir.
/// </summary>
public class RangerPost : MonoBehaviour
{
    public static readonly List<RangerPost> All = new List<RangerPost>();

    [Tooltip("Koruduğu ada: sahnedeki kökün adı")]
    public string island;
    public Ranger ranger;
    [Header("Parçalar")]
    [Tooltip("Malzemenin yarısında gelen: fener ve tabure")]
    public Transform kit;
    [Tooltip("Kurulunca gelen: ok sepeti ve flama")]
    public Transform arrows;
    [Tooltip("Korucunun oturduğu yer ve baktığı yön")]
    public Transform seat;

    /// <summary>0 yalnız direk, 1 feneri ve taburesi var, 2 korucusu görevde.</summary>
    public int Stage { get; private set; }
    public bool Built => Stage == 2;
    public Ranger Guard { get; private set; }

    /// <summary>Demirci korucu arbaletlerini yaptı mı?</summary>
    public static bool Known => VillageJobs.Has(JobBook.Gift.Ranger);
    public static bool Guards(string island) => All.Exists(t => t.Built && t.island == island);
    public static int Count => All.FindAll(t => t.Built).Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => All.Clear();

    void Awake() => All.Add(this);
    void OnDestroy() => All.Remove(this);

    /// <summary>Kaçıncı aşamada görünsün; pop: parçalar yerine oturarak, korucu yürüyerek gelir.</summary>
    public void SetStage(int stage, bool pop = false)
    {
        int was = Stage;
        Stage = stage;
        StopAllCoroutines();
        kit.localScale = arrows.localScale = Vector3.one;
        kit.gameObject.SetActive(stage > 0);
        arrows.gameObject.SetActive(stage > 1);
        if (pop && was < 1 && stage > 0) StartCoroutine(Pop(kit));
        if (pop && was < 2 && stage > 1) StartCoroutine(Pop(arrows));
        if (Built && !Guard) StartCoroutine(Send(pop));
        if (!Built && Guard) { Destroy(Guard.gameObject); Guard = null; }
    }

    IEnumerator Send(bool walks)
    {
        yield return null; // ada ve hatlar yerini alsın
        if (walks) yield return new WaitForSeconds(0.6f);
        Guard = Instantiate(ranger, transform.position, transform.rotation, transform);
        Guard.Begin(this, walks);
    }

    static IEnumerator Pop(Transform t)
    {
        for (float k = 0; k < 1; k += Time.deltaTime / 0.45f)
        {
            t.localScale = Vector3.one * Mathf.Max(0.01f, 1 + 2.2f * Mathf.Pow(k - 1, 3) + 1.2f * Mathf.Pow(k - 1, 2)); // hafifçe taşıp oturur
            yield return null;
        }
        t.localScale = Vector3.one;
    }
}
