using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Yürüyebilen, çalışabilen ve elinde mal taşıyabilen köylü. Ne yapacağını TradeLine ve TradeSystem söyler.</summary>
[RequireComponent(typeof(Animator))]
public class Villager : MonoBehaviour
{
    public float speed = 1.6f;
    [Tooltip("Mal taşırken gizlenen alet")]
    public GameObject tool;
    /// <summary>Yol ararken en çok bu kadar kareye bakar; uzağa gidenlerde büyüktür.</summary>
    public int reach { get; set; } = 9000;

    static readonly int Walking = Animator.StringToHash("Walking"), Working = Animator.StringToHash("Working");
    public static readonly int Wave = Animator.StringToHash("Wave"), Talk = Animator.StringToHash("Talk"), Cheer = Animator.StringToHash("Cheer");

    /// <summary>Köylülerin geçmemesi gereken yerler (duran trenler).</summary>
    public static System.Func<Vector3, bool> Allowed;
    public static Transform Player;

    /// <summary>Hangi prefabdan geldiği; adı ve sözleri buna göre bulunur.</summary>
    public Villager Kind { get; set; }

    /// <summary>Konuşurken durur ve oyuncuya bakar.</summary>
    public bool Held
    {
        get => held;
        set { held = value; animator.SetBool(Working, working && !held); }
    }
    bool held, working;

    /// <summary>Elindeki işi ve yolunu hemen bırakır.</summary>
    public void Halt()
    {
        halts++;
        Work(false);
    }
    int halts;

    public CarryItem Carried { get; private set; }
    public bool Riding { get; private set; }

    Animator animator;
    Transform right, left;
    int carryLayer;
    float liftAge;
    Vector3 liftFrom;
    readonly Dictionary<(Vector3, Vector3), List<Vector3>> known = new Dictionary<(Vector3, Vector3), List<Vector3>>();

    void Awake()
    {
        animator = GetComponent<Animator>();
        carryLayer = animator.GetLayerIndex("Carry");
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            if (t.name == "handslot.r") right = t;
            if (t.name == "handslot.l") left = t;
        }
        // Oyuncu dar iskelede köylüye takılıp kalmasın
        if (TryGetComponent(out Collider c)) c.isTrigger = true;
    }

    public void Gesture(int trigger) => animator.SetTrigger(trigger);

    public void Work(bool on)
    {
        working = on;
        animator.SetBool(Working, on && !held);
    }

    void Update() { if (held && Player) Glance(Player.position); }

    public Vector3 Head => transform.position + Vector3.up * 1.45f;

    // ---- Yürüme ----

    /// <summary>Yolu yürümeden önce, kareler boyunca arar. done: yol var mı?</summary>
    public IEnumerator Seek(Vector3 to, int perFrame, System.Action<bool> done)
    {
        Vector3 from = transform.position;
        var key = (Round(from), Round(to));
        if (known.ContainsKey(key)) { done(true); yield break; }
        List<Vector3> path = null;
        yield return WalkPaths.Search(from, to, Allowed, reach, perFrame, p => path = p);
        if (path != null) known[key] = path;
        done(path != null);
    }

    /// <summary>hurry: kaçarken adımlarını hızlandırır.</summary>
    public IEnumerator Go(Vector3 to, float hurry = 1)
    {
        int calm = halts;
        float speed = this.speed * hurry;
        Vector3 from = transform.position;
        if (Flat(to - from).sqrMagnitude < 0.01f) yield break;
        var key = (Round(from), Round(to));
        if (!known.TryGetValue(key, out List<Vector3> path))
        {
            path = WalkPaths.Find(from, to, Allowed, reach) ?? new List<Vector3> { from, to };
            known[key] = path;
        }
        Work(false);
        animator.SetBool(Walking, true);
        animator.speed = speed / 1.6f;
        float patience = 1.2f;
        for (int i = 1; i < path.Count; i++)
            while (calm == halts)
            {
                if (held) { animator.SetBool(Walking, false); yield return null; continue; }
                Vector3 d = path[i] - transform.position;
                float step = speed * Time.deltaTime;
                if (d.magnitude <= step) { transform.position = path[i]; break; }
                if (patience > 0 && PlayerAhead(d)) { patience -= Time.deltaTime; animator.SetBool(Walking, false); yield return null; continue; }
                animator.SetBool(Walking, true);
                transform.position += d.normalized * step;
                Turn(d);
                yield return null;
            }
        animator.SetBool(Walking, false);
        animator.speed = 1;
    }

    static Vector3 Round(Vector3 v) => new Vector3(Mathf.Round(v.x * 4) / 4, 0, Mathf.Round(v.z * 4) / 4);

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    bool PlayerAhead(Vector3 way)
    {
        if (!Player) return false;
        Vector3 d = Flat(Player.position - transform.position);
        return d.sqrMagnitude < 0.5f && Vector3.Dot(d, way) > 0;
    }

    void Turn(Vector3 way)
    {
        way.y = 0;
        if (way.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 500 * Time.deltaTime);
    }

    public IEnumerator Face(Vector3 at)
    {
        Vector3 d = Flat(at - transform.position);
        if (d.sqrMagnitude < 0.01f) yield break;
        for (float t = 0; t < 1 && Vector3.Angle(transform.forward, d) > 3; t += Time.deltaTime) { Turn(d); yield return null; }
    }

    /// <summary>Bir kare boyunca noktaya doğru döner.</summary>
    public void Glance(Vector3 at) => Turn(at - transform.position);

    // ---- Taşıma ----

    public void Lift(CarryItem item)
    {
        item.Lift();
        Carried = item;
        liftAge = 0;
        liftFrom = item.transform.position;
        if (tool) tool.SetActive(false);
    }

    public CarryItem Release()
    {
        CarryItem item = Carried;
        Carried = null;
        if (tool) tool.SetActive(true);
        return item;
    }

    /// <summary>Trene biner; seat boşsa iner.</summary>
    public void Ride(Transform car, Vector3 seat)
    {
        Riding = car;
        transform.SetParent(car, true);
        if (car) transform.SetLocalPositionAndRotation(seat, Quaternion.identity);
    }

    void LateUpdate()
    {
        if (carryLayer >= 0) animator.SetLayerWeight(carryLayer, Mathf.MoveTowards(animator.GetLayerWeight(carryLayer), Carried ? 1 : 0, Time.deltaTime * 6));
        if (!Carried) return;
        liftAge += Time.deltaTime;
        Vector3 hold = (right.position + left.position) / 2 + transform.forward * (Carried.depth / 2 - 0.1f) - Vector3.up * 0.04f;
        float k = Mathf.SmoothStep(0, 1, liftAge / 0.25f);
        Carried.transform.SetPositionAndRotation(Vector3.Lerp(liftFrom, hold, k), transform.rotation);
    }
}
