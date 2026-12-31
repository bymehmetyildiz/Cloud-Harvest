using UnityEngine;

/// <summary>
/// Kaçak tavuk: eşelenerek gezer, yaklaşan oyuncudan kaçar, birkaç adımda yorulur ve o sırada yakalanır.
/// Elde taşınıp kümese bırakılır; yere bırakılırsa gezmeye devam eder. Kümesteki tavuk çevresinden ayrılmaz ve kaçmaz.
/// </summary>
[RequireComponent(typeof(CarryItem))]
public class Hen : MonoBehaviour
{
    [Tooltip("Gövde: yürürken sallanır, yem ararken eğilir")]
    public Transform model;
    public float walk = 0.7f, run = 3.4f;
    [Tooltip("Oyuncuyu bu kadar yakında fark eder")]
    public float fear = 2.3f;
    [Tooltip("Kaçış ve soluklanma süreleri (sn)")]
    public float sprint = 0.9f, rest = 2.4f;

    /// <summary>Çevresinde gezdiği yer ve en çok ne kadar uzaklaştığı.</summary>
    [HideInInspector] public Vector3 center;
    [HideInInspector] public float range = 5;
    [HideInInspector] public bool tame;

    CarryItem item;
    PlayerGathering hunter;
    Vector3 to;
    float until, step, tired, fled;
    bool walking;

    void Awake()
    {
        item = GetComponent<CarryItem>();
        center = to = transform.position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (!tame && !item.Ready)
        {
            // Elde: ayakları boşta, huysuzlanıp kıpırdanır
            model.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 9) * 5, 0, Mathf.Sin(Time.time * 13) * 7);
            model.localPosition = Vector3.zero;
            fled = 0;
            tired = Time.time + 0.6f;
            to = transform.position;
            return;
        }

        Vector3 here = transform.position;
        Transform man = Villager.Player;
        if (!hunter && man) hunter = man.GetComponent<PlayerGathering>();
        if (hunter && hunter.TargetItem == item && hunter.Reaching) return; // yakalandı
        bool scared = !tame && man && Time.time > tired && Flat(man.position - here).magnitude < fear;
        if (scared)
        {
            fled += dt;
            if (fled > sprint) { fled = 0; tired = Time.time + rest; walking = false; until = Time.time + rest * 0.8f; }
            else if (Escape(here, Flat(here - man.position).normalized, run * dt)) { Bob(22, 9); return; }
        }
        else if (Time.time > tired) fled = Mathf.Max(0, fled - dt);

        if (Time.time > until)
        {
            walking = !walking;
            until = Time.time + (walking ? Random.Range(1.2f, 2.6f) : Random.Range(1.5f, 3.5f));
            Vector2 r = Random.insideUnitCircle * range;
            to = center + new Vector3(r.x, 0, r.y);
        }
        Vector3 way = Flat(to - here);
        if (walking && way.magnitude > 0.1f)
        {
            if (Move(here, way.normalized, walk * dt)) Bob(12, 5);
            else until = 0;
        }
        else
        {
            // Yorgunken soluk soluğa durur, yoksa arada bir yeri gagalar
            float peck = Time.time < tired ? 0 : Mathf.Max(0, Mathf.Sin(Time.time * 1.7f + center.x)) * Mathf.Abs(Mathf.Sin(Time.time * 9));
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(peck * 38, 0, 0), dt * 14);
            model.localPosition = Vector3.zero;
            model.localScale = Time.time < tired ? Vector3.one * (1 + 0.03f * Mathf.Sin(Time.time * 16)) : Vector3.one;
        }
    }

    void Bob(float speed, float tilt)
    {
        step += Time.deltaTime * speed;
        model.localPosition = Vector3.up * Mathf.Abs(Mathf.Sin(step)) * 0.035f;
        model.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(step) * tilt);
        model.localScale = Vector3.one;
    }

    /// <summary>Oyuncunun ters yönü kapalıysa yana kırar.</summary>
    bool Escape(Vector3 here, Vector3 away, float by)
    {
        // Yuvadan çok uzaklaşınca geri döner
        Vector3 home = Flat(center - here);
        if (home.magnitude > range) away = (away + home.normalized * 1.2f).normalized;
        foreach (float turn in new[] { 0f, 35f, -35f, 75f, -75f, 115f, -115f })
            if (Move(here, Quaternion.Euler(0, turn, 0) * away, by)) return true;
        return false;
    }

    bool Move(Vector3 here, Vector3 way, float by)
    {
        if (!WalkPaths.CanStand(here + way * (by + 0.12f), out Vector3 ground)) return false;
        Vector3 next = here + way * by;
        transform.position = new Vector3(next.x, ground.y, next.z);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), Time.deltaTime * 14);
        return true;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
}
