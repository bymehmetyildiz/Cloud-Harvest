using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Uyuyan iskelet: oyuncu yaklaşınca uyanır, kovalar ve vurur; oyuncu adadan çıkınca yerine döner.</summary>
[RequireComponent(typeof(Animator))]
public class Skeleton : MonoBehaviour
{
    public int health = 3;
    public float speed = 2;
    public int damage = 1;
    [Tooltip("Oyuncu bu kadar yaklaşınca uyanır (m)")]
    public float sight = 5.5f;
    public float reach = 1.05f;
    [Tooltip("Vurmadan önce gerilme süresi: kaçmak için zaman bırakır (sn)")]
    public float windup = 0.5f;
    public float rest = 1;
    [Tooltip("Yenilince bıraktığı altın")]
    public int coins = 3;
    [Tooltip("Beklediği ada: sahnedeki kök nesnenin adı")]
    public string island = "Forest_Island";
    [Tooltip("Boş değilse uzaktan büyü topu atar")]
    public MagicBolt bolt;
    [Tooltip("Büyücü bu mesafeden atar (m)")]
    public float castFrom = 5;

    /// <summary>Madende topraktan çıkan: kaydedilmez, adanın temizliğine sayılmaz.</summary>
    public bool Summoned { get; private set; }

    protected enum Mode { Sleep, Wake, Chase, Strike, Rest, Home, Dead }

    protected static readonly int Asleep = Animator.StringToHash("Sleep"), Awaken = Animator.StringToHash("Awaken"), Stand = Animator.StringToHash("Idle"),
        Walk = Animator.StringToHash("Walk"), Attack = Animator.StringToHash("Attack"), Hit = Animator.StringToHash("Hit"), Death = Animator.StringToHash("Death"), Emerge = Animator.StringToHash("Rise"), Cast = Animator.StringToHash("Cast");

    public static readonly List<Skeleton> All = new List<Skeleton>();
    /// <summary>Biri yenildi.</summary>
    public static event Action<Skeleton> Fallen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { All.Clear(); Fallen = null; lands.Clear(); }

    static readonly Dictionary<string, Bounds> lands = new Dictionary<string, Bounds>();
    static int searched;

    public int Health { get; protected set; }
    public bool Awake => mode != Mode.Sleep && mode != Mode.Home && mode != Mode.Dead;
    public bool Alive => mode != Mode.Dead;
    public Vector3 Chest => transform.position + Vector3.up * 1.2f * transform.lossyScale.y;
    public Vector3 Head => transform.position + Vector3.up * 2.7f * transform.lossyScale.y;
    /// <summary>Kayıtta tanıtan ad: sahnedeki ilk yeri.</summary>
    public string SaveId { get; private set; }

    protected Animator animator;
    protected Mode mode;
    protected Vector3 home;
    Quaternion homeTurn;
    protected float until;
    float nextPath, nextCast;
    int playing;
    List<Vector3> path;
    int corner;

    protected virtual void OnEnable() => All.Add(this);
    protected virtual void OnDisable() => All.Remove(this);

    /// <summary>Madende topraktan çıkar ve hemen saldırır.</summary>
    public void Summon(string cave, int hp)
    {
        Summoned = true;
        island = cave;
        health = hp;
    }

    bool raider, roused;
    Vector3 loot;
    float nextBash;

    /// <summary>Baskına gelen: oyuncu yaklaşana kadar loot'taki malları döver, yenilen oyuncunun ardından da gitmez.</summary>
    public void Raid(Vector3 loot)
    {
        raider = true;
        this.loot = loot;
    }

    Ranger foe;

    /// <summary>Adanın korucusu vurdu: malları bırakıp onun üstüne yürür. Oyuncu yakındaysa yine oyuncuyu seçer.</summary>
    public void Bother(Ranger by) { if (raider) foe = by; }

    void Plunder()
    {
        roused = false;
        if (foe)
        {
            Vector3 way = Flat(foe.transform.position - transform.position);
            if (way.magnitude > reach) { Step(foe.transform.position, speed); return; }
            path = null;
            Turn(way);
            if (Time.time < nextBash) { if (Time.time > nextBash - 0.6f) Play(Stand); return; }
            nextBash = Time.time + 1.6f;
            Play(Attack);
            foe.Flinch();
            return;
        }
        path = null;
        if (Flat(home - transform.position).magnitude > 0.3f) { Step(home, speed * 0.8f); return; }
        Turn(loot - transform.position);
        if (nextBash == 0) nextBash = Time.time + UnityEngine.Random.Range(0.2f, 1.6f);
        if (Time.time > nextBash) { nextBash = Time.time + UnityEngine.Random.Range(1.5f, 2.6f); Play(Attack); }
        else if (Time.time > nextBash - 0.6f) Play(Stand);
    }

    protected virtual void Start()
    {
        animator = GetComponent<Animator>();
        home = transform.position;
        homeTurn = transform.rotation;
        Health = health;
        SaveId = IdAt(home);
        if (!Summoned) { Play(Asleep, 0); return; }
        mode = Mode.Wake;
        until = Time.time + 1.5f;
        playing = Emerge;
        animator.Play(Emerge, 0, 0);
    }

    static string IdAt(Vector3 p) => Mathf.RoundToInt(p.x * 10) + "," + Mathf.RoundToInt(p.z * 10);

    /// <summary>Kayıtta yenilmiş olan: hiç görünmeden kalkar.</summary>
    public string Key => SaveId ?? IdAt(transform.position);

    /// <summary>Bu yoldaki ada iskeletlerden temiz mi?</summary>
    public static bool Safe(string path) => !All.Exists(s => s.Alive && !s.Summoned && path.StartsWith(s.island));

    public static int Left(string island) => All.FindAll(s => s.Alive && s.island == island).Count;

    /// <summary>Adanın yürünen toprağı; köprüler sayılmaz.</summary>
    public static bool OnLand(string island, Vector3 p)
    {
        if (!lands.TryGetValue(island, out Bounds b))
        {
            GameObject root = GameObject.Find("/" + island);
            Transform ground = root ? root.transform.Find("Terrain") : null;
            if (!ground) return true;
            bool any = false;
            foreach (Renderer r in ground.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("Bridge")) continue;
                if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
            }
            lands[island] = b;
        }
        return p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z;
    }

    protected void Play(int state, float fade = 0.15f)
    {
        if (playing == state && fade > 0 && state != Attack && state != Hit) return;
        playing = state;
        if (fade == 0) animator.Play(state, 0, UnityEngine.Random.value); else animator.CrossFadeInFixedTime(state, fade, 0, 0);
    }

    protected static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    protected virtual void Update()
    {
        PlayerCombat player = PlayerCombat.Instance;
        if (!player || mode == Mode.Dead) return;
        Vector3 to = Flat(player.transform.position - transform.position);
        bool there = !player.Down && OnLand(island, player.transform.position);
        switch (mode)
        {
            case Mode.Sleep:
                if (there && to.magnitude < sight) Wake();
                break;
            case Mode.Wake:
                Turn(to);
                if (Time.time >= until) mode = Mode.Chase;
                break;
            case Mode.Chase:
                if (raider)
                {
                    roused = there && (roused && !foe || to.magnitude < (foe ? 3.5f : 7));
                    if (!roused) { Plunder(); break; }
                }
                if (!there) { mode = Summoned ? Mode.Chase : Mode.Home; path = null; if (Summoned) Play(Stand); break; }
                if (bolt)
                {
                    // Büyücü: görüyorsa uzaktan atar, dibine girilirse geri çekilir
                    if (to.magnitude > castFrom || !Open(player.transform.position)) Step(player.transform.position, speed);
                    else if (Time.time < nextCast) { Turn(to); if (to.magnitude < castFrom * 0.55f) Retreat(to); else Play(Stand); }
                    else { mode = Mode.Strike; until = Time.time + windup; Play(Cast); }
                    break;
                }
                if (to.magnitude <= reach * 0.9f)
                {
                    mode = Mode.Strike;
                    until = Time.time + windup;
                    Play(Attack);
                    break;
                }
                Step(player.transform.position, speed);
                break;
            case Mode.Strike:
                Turn(to);
                if (Time.time < until) break;
                if (bolt)
                {
                    nextCast = Time.time + rest * UnityEngine.Random.Range(2f, 3f);
                    MagicBolt.Throw(bolt, Chest, to, 4.2f, damage);
                }
                else if (there && to.magnitude <= reach * 1.2f) player.Hurt(damage, transform.position);
                mode = Mode.Rest;
                until = Time.time + rest;
                break;
            case Mode.Rest:
                if (Time.time > until - rest + 0.45f) Play(Stand);
                if (Time.time >= until) mode = Mode.Chase;
                break;
            case Mode.Home:
                if (there && to.magnitude < sight) { mode = Mode.Chase; break; }
                if (Flat(home - transform.position).magnitude < 0.15f) { Settle(); break; }
                Step(home, speed * 0.8f);
                break;
        }
    }

    void Settle()
    {
        transform.SetPositionAndRotation(home, homeTurn);
        Health = health;
        mode = Mode.Sleep;
        path = null;
        Play(Asleep, 0.4f);
    }

    /// <summary>Duvara yaslanmış birine de yol bulunsun: durulamayan yerin hemen yanındaki açıklık.</summary>
    static Vector3 Beside(Vector3 p) => !WalkPaths.CanStand(p, out _) && WalkPaths.Nearest(p, 0.75f, out Vector3 free) ? free : p;

    /// <summary>Oyuncu yenildi: herkes yerine döner.</summary>
    public void Return()
    {
        if (!Alive) return;
        if (raider) { Health = health; roused = false; mode = Mode.Chase; }
        else Settle();
    }

    /// <summary>Yanındakiler de ardından uyanır.</summary>
    public void Wake(float delay = 0)
    {
        if (mode != Mode.Sleep && mode != Mode.Home) return;
        mode = Mode.Wake;
        until = Time.time + 1.1f + delay;
        Play(Awaken, 0.2f);
        foreach (Skeleton s in All) if (s != this && s.mode == Mode.Sleep && Flat(s.transform.position - transform.position).magnitude < 3) s.Wake(delay + 0.35f);
    }

    /// <summary>push: darbenin onu geri ittiği yol (m); uzun savrulan daha geç toparlanır.</summary>
    public virtual void Hurt(int amount, Vector3 from, float push = 0.22f)
    {
        if (!Alive) return;
        Health -= amount;
        roused = true;
        foe = null;
        if (mode == Mode.Sleep || mode == Mode.Home) Wake();
        if (Health > 0)
        {
            // Darbe onu biraz geri iter
            Vector3 away = Flat(transform.position - from).normalized;
            for (float left = push; left > 0.01f; left -= 0.22f)
            {
                if (!WalkPaths.CanStand(transform.position + away * Mathf.Min(left, 0.22f), out Vector3 spot)) break;
                transform.position = spot;
            }
            if (mode == Mode.Chase || mode == Mode.Rest) { mode = Mode.Rest; until = Time.time + Mathf.Max(0.22f, push * 0.6f); Play(Hit, 0.05f); }
            return;
        }
        Die();
    }

    protected void Die()
    {
        mode = Mode.Dead;
        Play(Death, 0.08f);
        Fallen?.Invoke(this);
        StartCoroutine(Sink());
    }

    /// <summary>Boss yenilince çağırdıkları da dağılır.</summary>
    public void Crumble() { if (Alive) { Health = 0; Die(); } }

    System.Collections.IEnumerator Sink()
    {
        yield return new WaitForSeconds(2.2f);
        CombatBook book = PlayerCombat.Instance ? PlayerCombat.Instance.Book : null;
        if (book) PlayerGathering.Effect(book.deathEffect, transform.position + Vector3.up * 0.2f, book.deathScale);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.6f)
        {
            transform.position += Vector3.down * Time.deltaTime * 0.9f;
            yield return null;
        }
        Destroy(gameObject);
    }

    // ---- Yürüme ----

    protected void Turn(Vector3 way)
    {
        way.y = 0;
        if (way.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 480 * Time.deltaTime);
    }

    /// <summary>Arada engel yoksa doğruca, varsa yol bularak yaklaşır. Yol araması kare başına bir iskelete düşer.</summary>
    void Retreat(Vector3 to)
    {
        Vector3 back = transform.position - to.normalized * speed * 0.7f * Time.deltaTime;
        if (!WalkPaths.CanStand(back - to.normalized * 0.2f, out _)) { Play(Stand); return; }
        back.y = home.y;
        transform.position = back;
        Play(Walk);
    }

    protected void Step(Vector3 goal, float pace)
    {
        if (Time.time >= nextPath)
        {
            if (Open(goal)) { path = null; nextPath = Time.time + 0.2f; }
            else if (searched != Time.frameCount)
            {
                searched = Time.frameCount;
                nextPath = Time.time + 0.6f;
                path = WalkPaths.Find(Beside(transform.position), Beside(goal), p => OnLand(island, p));
                corner = 1;
            }
        }
        Vector3 next = goal;
        if (path != null)
        {
            while (corner < path.Count - 1 && Flat(path[corner] - transform.position).magnitude < 0.12f) corner++;
            next = path[Mathf.Min(corner, path.Count - 1)];
        }
        Vector3 way = Flat(next - transform.position);
        if (way.magnitude < 0.03f) { Play(Stand); return; }
        Vector3 move = way.normalized;
        foreach (Skeleton s in All) // üst üste binmesinler
        {
            Vector3 d = Flat(transform.position - s.transform.position);
            if (s != this && s.Alive && d.sqrMagnitude < 0.55f) move += (d.sqrMagnitude > 0.001f ? d.normalized : transform.right) * 0.7f;
        }
        Vector3 at = transform.position + Vector3.ClampMagnitude(move, 1) * Mathf.Min(pace * Time.deltaTime, way.magnitude);
        if (path == null && !WalkPaths.CanStand(at, out _)) at = transform.position + way.normalized * pace * Time.deltaTime;
        at.y = home.y;
        transform.position = at;
        Turn(way);
        Play(Walk);
    }

    protected bool Open(Vector3 goal)
    {
        Vector3 d = Flat(goal - transform.position);
        int n = Mathf.CeilToInt(d.magnitude / 0.3f);
        for (int i = 1; i < n; i++) if (!WalkPaths.CanStand(transform.position + d * i / n, out _)) return false;
        return true;
    }
}
