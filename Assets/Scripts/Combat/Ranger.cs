using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Adanın korucusu: devriye gezer, nöbet noktasında dinlenir. Ayakta bir iskelet görünce koşar, arbaletiyle vurur,
/// dibine girilirse geri çekilir. Yenilmez; adayı temizleyince nöbetine döner.
/// </summary>
[RequireComponent(typeof(Villager), typeof(Animator))]
public class Ranger : MonoBehaviour
{
    [Header("Atış")]
    public float range = 6.5f;
    public float every = 0.75f;
    public int damage = 5;
    public GameObject arrow;
    public float arrowSpeed = 15;
    [Tooltip("Dövüşte elinde, nöbette sırtında duran arbalet")]
    public GameObject inHand;
    public GameObject onBack;
    [Header("Hareket")]
    public float run = 3.4f;
    [Tooltip("Düşman bu kadar yaklaşınca geri çekilir (m)")]
    public float tooClose = 1.9f;
    [Tooltip("Devriyesi nöbet noktasından en çok bu kadar uzaklaşır (m)")]
    public float patrol = 7;

    static readonly int Walking = Animator.StringToHash("Walking"), Running = Animator.StringToHash("Running"), Sitting = Animator.StringToHash("Sitting"), Aiming = Animator.StringToHash("Aiming"), Shoot = Animator.StringToHash("Shoot");

    public bool Fighting { get; private set; }
    public bool Seated { get; private set; }

    RangerPost post;
    Villager body;
    Animator animator;
    Transform hand;
    System.Func<Vector3, bool> reach;
    Vector3 home;
    float nextShot, nextPath, nextFlee, nextFlinch, greeted = -99;
    Skeleton target;
    List<Vector3> path;
    int corner;
    Vector3? refuge;

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    public void Begin(RangerPost post, bool walks)
    {
        this.post = post;
        body = GetComponent<Villager>();
        animator = GetComponent<Animator>();
        foreach (Transform t in GetComponentsInChildren<Transform>()) if (t.name == "handslot.r") hand = t;
        WalkPaths.Nearest(post.seat.position + post.seat.forward * 0.6f, 3, out home);
        reach = WalkPaths.Reach(home, 20);
        Vector3 from = home;
        if (walks)
        {
            // Trenden iner; hat çalışmıyorsa adanın içinden gelir
            TradeLine line = TradeSystem.Instance ? TradeSystem.Instance.lines.Find(l => l.Plan.arriveAfter.StartsWith(post.island + "/")) : null;
            if (line && line.RailsReady && reach(line.HomeStand)) from = line.HomeStand;
            else for (int i = 0; i < 24; i++) if (Spot(home, 5, 9, out from)) break;
        }
        transform.SetPositionAndRotation(from, walks ? Quaternion.LookRotation(Flat(home - from) + Vector3.forward * 0.001f) : post.seat.rotation);
        StartCoroutine(Watch(walks));
    }

    bool Ground(Vector3 p) => reach(p) && Skeleton.OnLand(post.island, p) && (Villager.Allowed == null || Villager.Allowed(p));

    bool Spot(Vector3 around, float least, float most, out Vector3 spot)
    {
        Vector3 p = around + Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * Random.Range(least, most);
        spot = around;
        if (!Ground(p) || !WalkPaths.CanStand(p, out Vector3 free)) return false;
        spot = free;
        return true;
    }

    // ---- Nöbet ----

    IEnumerator Watch(bool arrives)
    {
        if (arrives)
        {
            body.Gesture(Villager.Wave);
            yield return new WaitForSeconds(1.8f);
            yield return body.Go(home, 1.4f);
            body.Gesture(Villager.Cheer);
            yield return new WaitForSeconds(2);
        }
        while (true)
        {
            yield return body.Go(home);
            yield return Sit(Random.Range(10f, 18f));
            for (int stops = Random.Range(2, 4); stops > 0; stops--)
            {
                Vector3 to = home;
                for (int i = 0; i < 12; i++) if (Spot(home, 2.5f, patrol, out to)) break;
                yield return body.Go(to);
                // Bir süre çevreye bakar
                float turn = transform.eulerAngles.y;
                for (float t = 0, rest = Random.Range(2.5f, 5f); t < rest; t += Time.deltaTime)
                {
                    if (!Greet()) body.Glance(transform.position + Quaternion.Euler(0, turn + Mathf.Sin(t * 1.3f) * 60, 0) * Vector3.forward);
                    yield return null;
                }
            }
        }
    }

    IEnumerator Sit(float seconds)
    {
        yield return Slide(post.seat.position, post.seat.rotation);
        Seated = true;
        animator.SetBool(Sitting, true);
        for (float t = 0; t < seconds; t += Time.deltaTime) { if (Near(3)) Greet(false); yield return null; }
        animator.SetBool(Sitting, false);
        yield return new WaitForSeconds(0.35f);
        Seated = false;
        yield return Slide(home, transform.rotation);
    }

    /// <summary>Tabureye son adım: yol aramadan kayar.</summary>
    IEnumerator Slide(Vector3 to, Quaternion turn)
    {
        Vector3 from = transform.position;
        Quaternion was = transform.rotation;
        for (float k = 0; k < 1; k += Time.deltaTime / 0.4f)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(was, turn, k));
            yield return null;
        }
        transform.SetPositionAndRotation(to, turn);
    }

    bool Near(float d) => Villager.Player && Flat(Villager.Player.position - transform.position).sqrMagnitude < d * d;

    /// <summary>Yanına gelen oyuncuya bakar, arada bir el sallar.</summary>
    bool Greet(bool turn = true)
    {
        if (!Near(3)) return false;
        if (turn) body.Glance(Villager.Player.position);
        if (turn && Time.time > greeted + 25) { greeted = Time.time; body.Gesture(Villager.Wave); }
        return true;
    }

    // ---- Dövüş ----

    void Update()
    {
        if (!post) return;
        Skeleton near = Nearest();
        if (near && !Fighting) Alert();
        if (Fighting && !near) { Calm(); return; }
        if (Fighting) Fight(near);
    }

    void Alert()
    {
        Fighting = true;
        Draw(true);
        StopAllCoroutines();
        body.Halt();
        animator.speed = 1;
        animator.SetBool(Walking, false);
        animator.SetBool(Sitting, false);
        animator.SetBool(Aiming, true);
        if (Seated) transform.position = home;
        Seated = false;
        path = null;
        refuge = null;
        nextShot = Time.time + 0.5f;
    }

    void Draw(bool on)
    {
        inHand.SetActive(on);
        onBack.SetActive(!on);
    }

    void Calm()
    {
        Fighting = false;
        Draw(false);
        target = null;
        animator.SetBool(Running, false);
        animator.SetBool(Aiming, false);
        StartCoroutine(Relax());
    }

    IEnumerator Relax()
    {
        yield return new WaitForSeconds(0.5f);
        body.Gesture(Villager.Cheer);
        yield return new WaitForSeconds(2);
        yield return Watch(false);
    }

    void Fight(Skeleton near)
    {
        float close = Flat(near.transform.position - transform.position).magnitude;
        if (refuge == null && close < tooClose) Flee();
        if (refuge != null)
        {
            if (Flat(refuge.Value - transform.position).magnitude < 0.15f) refuge = null;
            else { Move(refuge.Value, true); return; }
        }
        if (close < tooClose) target = near; // dibindekini bırakıp uzaktakine atmaz
        if (!target || !target.Alive || !target.Awake) { target = near; path = null; }
        if (Flat(target.transform.position - transform.position).magnitude > range)
        {
            if (close <= range) target = near; // yakındaki dururken uzağa koşmaz
            else { Move(target.transform.position, false); return; }
        }
        path = null;
        animator.SetBool(Running, false);
        body.Glance(target.transform.position);
        if (Time.time < nextShot || Vector3.Angle(transform.forward, Flat(target.transform.position - transform.position)) > 12) return;
        nextShot = Time.time + every;
        animator.CrossFadeInFixedTime(Shoot, 0.04f, 0, 0);
        Bolt.Fly(this, target, (hand ? hand.position : transform.position + Vector3.up * 0.6f) + transform.forward * 0.25f);
    }

    /// <summary>Geri çekilir; dar yerde kıstırılırsa durmadan kaçmak yerine iki çekilme arasında dibindekine ateş eder.</summary>
    void Flee()
    {
        if (Time.time < nextFlee) return;
        nextFlee = Time.time + 3;
        refuge = Refuge();
    }

    /// <summary>Adada ayakta olan en yakın iskelet; uyuyan ada bekçilerine karışmaz.</summary>
    Skeleton Nearest()
    {
        Skeleton best = null;
        float least = float.MaxValue;
        foreach (Skeleton s in Skeleton.All)
        {
            if (!s.Alive || !s.Awake || s.island != post.island) continue;
            float d = (s.transform.position - transform.position).sqrMagnitude;
            if (d < least) { least = d; best = s; }
        }
        return best;
    }

    /// <summary>İskeletlerden en uzak, dümdüz koşulabilecek yer.</summary>
    Vector3? Refuge()
    {
        Vector3? best = null;
        float most = 0;
        for (int i = 0; i < 16; i++)
            for (float far = 3.6f; far > 2; far -= 1.4f)
            {
                Vector3 way = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward, p = transform.position + way * far;
                if (!Ground(p) || !Clear(p)) continue;
                float room = float.MaxValue;
                foreach (Skeleton s in Skeleton.All)
                    if (s.Alive && s.Awake && s.island == post.island)
                        room = Mathf.Min(room, Flat(s.transform.position - p).magnitude, Flat(s.transform.position - (transform.position + way * 1.2f)).magnitude + 1);
                if (room > most) { most = room; best = p; }
                break;
            }
        return best;
    }

    bool Clear(Vector3 to)
    {
        Vector3 d = Flat(to - transform.position);
        int n = Mathf.CeilToInt(d.magnitude / 0.3f);
        for (int i = 1; i <= n; i++) if (!WalkPaths.CanStand(transform.position + d * i / n, out _)) return false;
        return true;
    }

    void Move(Vector3 goal, bool straight)
    {
        if (straight) path = null;
        else if (Time.time >= nextPath)
        {
            nextPath = Time.time + 0.7f;
            path = Clear(goal) ? null : WalkPaths.Find(transform.position, goal, Ground);
            corner = 1;
        }
        Vector3 next = goal;
        if (path != null)
        {
            while (corner < path.Count - 1 && Flat(path[corner] - transform.position).magnitude < 0.12f) corner++;
            next = path[Mathf.Min(corner, path.Count - 1)];
        }
        Vector3 way = Flat(next - transform.position);
        animator.SetBool(Running, true);
        if (way.magnitude < 0.02f) return;
        transform.position += way.normalized * Mathf.Min(way.magnitude, run * Time.deltaTime);
        body.Glance(transform.position + way);
    }

    /// <summary>Bir iskelet yetişip vurdu: canı yanmaz, irkilip geri çekilir.</summary>
    public void Flinch()
    {
        CombatBook book = PlayerCombat.Instance ? PlayerCombat.Instance.Book : null;
        if (book) PlayerGathering.Effect(book.hitEffect, transform.position + Vector3.up * 0.7f, book.hitScale);
        if (Time.time < nextFlinch) return;
        nextFlinch = Time.time + 2.5f;
        nextShot = Mathf.Max(nextShot, Time.time + 0.4f);
        if (Fighting && refuge == null) Flee();
    }

    /// <summary>Yoldaki ok: korucu başka işe dönse de hedefine varır.</summary>
    class Bolt : MonoBehaviour
    {
        Ranger from;
        Skeleton at;
        Vector3 goal;

        public static void Fly(Ranger from, Skeleton at, Vector3 start)
        {
            GameObject g = Instantiate(from.arrow, start, from.transform.rotation);
            var b = g.AddComponent<Bolt>();
            b.from = from;
            b.at = at;
            b.goal = at.Chest;
        }

        void Update()
        {
            if (!from) { Destroy(gameObject); return; }
            if (at && at.Alive) goal = at.Chest;
            Vector3 d = goal - transform.position;
            float step = from.arrowSpeed * Time.deltaTime;
            if (d.magnitude > step) { transform.SetPositionAndRotation(transform.position + d.normalized * step, Quaternion.LookRotation(d)); return; }
            Destroy(gameObject);
            if (!at || !at.Alive) return;
            CombatBook book = PlayerCombat.Instance ? PlayerCombat.Instance.Book : null;
            if (book) PlayerGathering.Effect(book.hitEffect, goal, book.hitScale);
            at.Hurt(from.damage, from.transform.position, 0.12f);
            at.Bother(from);
        }
    }
}
