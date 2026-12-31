using System.Collections;
using UnityEngine;

/// <summary>Madenin sonundaki boss. Her saldırısını yerde önceden gösterir; durmayan oyuncu kurtulur. Yarı canda hızlanır.</summary>
public class MineBoss : Skeleton
{
    public enum Kind { Golem, Necromancer }

    static readonly int Run = Animator.StringToHash("Run"), Slam = Animator.StringToHash("Slam"), Roar = Animator.StringToHash("Roar"), Dizzy = Animator.StringToHash("Dizzy");

    [Header("Boss")]
    public Kind kind;
    public string title = "Taş Golem";
    [Tooltip("Başının yüksekliği (m)")]
    public float tall = 2.3f;
    [Tooltip("Yarı canda çağırdıkları")]
    public Skeleton helper;
    public int helpers = 4;
    [Tooltip("Tepeden düşen taş; büyücüde boş bırakılır")]
    public GameObject rock;

    /// <summary>Yarı canın altında daha sık saldırır.</summary>
    bool Angry => Health * 2 <= health;
    float Wait(float seconds) => Angry ? seconds * 0.65f : seconds;

    MineBook book;
    GatherSettings look;
    Rect room;
    bool called;
    int turn;

    static PlayerCombat Foe => PlayerCombat.Instance;
    Vector3 To => Flat(Foe.transform.position - transform.position);

    /// <summary>room: dövüştüğü odanın dünyadaki yeri (x, z).</summary>
    public void Begin(string cave, int hp, Rect room, MineBook book, GatherSettings look)
    {
        Summon(cave, hp);
        this.room = room;
        this.book = book;
        this.look = look;
        if (isActiveAndEnabled) base.OnEnable();
    }

    /// <summary>Sahnede bekleyen boss sayılmaz; yalnızca dövüşe giren kopyası düşmandır.</summary>
    protected override void OnEnable() { if (Summoned) base.OnEnable(); }

    protected override void Start()
    {
        if (!Summoned) return;
        base.Start();
        Play(Roar, 0);
        StartCoroutine(Fight());
    }

    protected override void Update() { }

    bool Inside(Vector3 p) => room.Contains(new Vector2(p.x, p.z)) && WalkPaths.CanStand(p, out _);

    public override void Hurt(int amount, Vector3 from, float push = 0)
    {
        if (!Alive) return;
        Health = Mathf.Max(0, Health - amount);
        if (Health > 0) return;
        StopAllCoroutines();
        foreach (Skeleton s in All.ToArray()) if (s != this && s.Summoned && s.island == island) s.Crumble();
        foreach (Danger d in FindObjectsByType<Danger>(FindObjectsSortMode.None)) Destroy(d.gameObject);
        foreach (MagicBolt b in FindObjectsByType<MagicBolt>(FindObjectsSortMode.None)) Destroy(b.gameObject);
        PlayerGathering.Effect(book.bossEffect, transform.position + Vector3.up, book.bossScale);
        Die();
    }

    IEnumerator Fight()
    {
        yield return Aim(2.2f);
        mode = Mode.Chase;
        while (Alive)
        {
            while (Foe.Down) { Play(Stand); yield return null; }
            if (Angry && !called && helper) { called = true; yield return Call(); }
            if (kind == Kind.Golem) yield return Golem(); else yield return Necromancer();
        }
    }

    /// <summary>Oyuncuya dönük bekler.</summary>
    IEnumerator Aim(float seconds)
    {
        for (float t = 0; t < seconds; t += Time.deltaTime) { Turn(To); yield return null; }
    }

    IEnumerator Walk4(float seconds, float near)
    {
        for (float t = 0; t < seconds && To.magnitude > near && !Foe.Down; t += Time.deltaTime) { Step(Foe.transform.position, Angry ? speed * 1.3f : speed); yield return null; }
        Play(Stand);
    }

    void Strike(Vector3 at, float radius, int hurt)
    {
        if (Flat(Foe.transform.position - at).magnitude <= radius) Foe.Hurt(hurt, at);
    }

    // ---- Golem ----

    IEnumerator Golem()
    {
        yield return Walk4(Wait(1.6f), 2);
        turn++;
        if (turn % 3 == 0) yield return Rocks(Angry ? 9 : 6);
        else if (To.magnitude < 3.2f) yield return Smash();
        else yield return Charge();
        yield return Aim(Wait(0.7f));
    }

    IEnumerator Smash()
    {
        const float R = 2.7f, Wind = 1.05f;
        Vector3 at = transform.position + To.normalized * 1.1f;
        Danger.Circle(look, at, R, Wind);
        Play(Slam);
        yield return new WaitForSeconds(Wind);
        PlayerGathering.Effect(book.slamEffect, at, book.slamScale);
        Strike(at, R, 2);
        yield return new WaitForSeconds(0.7f);
        Play(Stand);
    }

    /// <summary>Dümdüz koşar; duvara ya da sütuna toslarsa sersemler.</summary>
    IEnumerator Charge()
    {
        const float Wind = 0.85f, Pace = 10.5f, Wide = 0.95f;
        Vector3 way = To.normalized;
        float length = 0;
        while (length < 12 && Inside(transform.position + way * (length + 0.7f))) length += 0.25f;
        if (length < 1.5f) { yield return Smash(); yield break; }
        Danger.Strip(transform.position, Quaternion.LookRotation(way).eulerAngles.y, length + 0.8f, Wide * 2, Wind);
        Play(Roar);
        for (float t = 0; t < Wind; t += Time.deltaTime) { Turn(way); yield return null; }
        Play(Run);
        bool hit = false;
        for (float gone = 0; gone < length;)
        {
            float step = Mathf.Min(Pace * Time.deltaTime, length - gone);
            gone += step;
            transform.position += way * step;
            if (!hit && To.magnitude < Wide + 0.25f) { hit = true; Foe.Hurt(2, transform.position); }
            yield return null;
        }
        bool wall = length < 12;
        if (wall) PlayerGathering.Effect(book.slamEffect, transform.position + way * 0.8f, book.slamScale * 0.7f);
        Play(wall ? Dizzy : Stand);
        yield return new WaitForSeconds(wall ? 1.7f : 0.5f);
        Play(Stand);
    }

    /// <summary>Tavandan taş yağdırır (büyücüde yerden büyü fışkırır); ilki hep oyuncunun üstüne.</summary>
    IEnumerator Rocks(int count)
    {
        Play(Roar);
        for (int i = 0; i < count; i++)
        {
            Vector3 at = Foe.transform.position;
            if (i % 3 != 0)
                for (int k = 0; k < 12; k++)
                {
                    Vector2 r = Random.insideUnitCircle * 4;
                    Vector3 p = Foe.transform.position + new Vector3(r.x, 0, r.y);
                    if (Inside(p)) { at = p; break; }
                }
            at.y = home.y;
            StartCoroutine(Drop(at));
            yield return new WaitForSeconds(Wait(0.38f));
        }
        yield return Aim(0.8f);
        Play(Stand);
    }

    IEnumerator Drop(Vector3 at)
    {
        const float R = 1.15f, Wind = 1.15f, High = 9;
        Danger.Circle(look, at, R, Wind);
        GameObject stone = rock ? Instantiate(rock, at + Vector3.up * High, Random.rotation) : null;
        for (float t = 0; t < 1; t += Time.deltaTime / Wind)
        {
            if (stone) stone.transform.position = at + Vector3.up * (0.4f + High * (1 - t * t));
            yield return null;
        }
        if (stone) Destroy(stone);
        PlayerGathering.Effect(rock ? book.slamEffect : book.magicEffect, at + Vector3.up * 0.2f, rock ? book.slamScale * 0.6f : book.magicScale);
        Strike(at, R, 1);
    }

    // ---- Büyücü ----

    IEnumerator Necromancer()
    {
        if (To.magnitude < 3) yield return Blink();
        else yield return Walk4(Wait(0.9f), 6);
        turn++;
        if (turn % 4 == 0) yield return Rocks(Angry ? 8 : 5);
        else if (turn % 4 == 2) yield return Ring();
        else yield return Fan();
        yield return Aim(Wait(0.8f));
    }

    IEnumerator Fan()
    {
        for (int k = 0; k < (Angry ? 2 : 1); k++)
        {
            Play(Cast);
            yield return Aim(0.75f);
            for (int i = -2; i <= 2; i++) MagicBolt.Throw(bolt, Chest, Quaternion.Euler(0, i * 17, 0) * To, 5, damage);
            yield return Aim(0.35f);
        }
        Play(Stand);
    }

    IEnumerator Ring()
    {
        Play(Roar);
        yield return Aim(1);
        for (int k = 0; k < (Angry ? 3 : 2); k++)
        {
            for (int i = 0; i < 12; i++) MagicBolt.Throw(bolt, Chest, Quaternion.Euler(0, i * 30 + k * 15, 0) * Vector3.forward, 3.6f, damage);
            yield return Aim(0.65f);
        }
        Play(Stand);
    }

    /// <summary>Dibine girilince dumana karışıp odanın öbür ucunda belirir.</summary>
    IEnumerator Blink()
    {
        PlayerGathering.Effect(book.magicEffect, Chest, book.magicScale);
        Vector3 best = transform.position;
        for (int k = 0; k < 24; k++)
        {
            Vector3 p = new Vector3(Random.Range(room.xMin, room.xMax), home.y, Random.Range(room.yMin, room.yMax));
            if (Inside(p) && Flat(p - Foe.transform.position).magnitude > Flat(best - Foe.transform.position).magnitude) best = p;
            if (Flat(best - Foe.transform.position).magnitude > 7) break;
        }
        transform.position = best;
        PlayerGathering.Effect(book.magicEffect, Chest, book.magicScale);
        yield return Aim(0.4f);
    }

    // ---- Yardımcılar ----

    IEnumerator Call()
    {
        Play(Roar);
        for (int i = 0; i < helpers; i++)
        {
            Vector3 p = transform.position + Quaternion.Euler(0, i * 360f / helpers, 0) * Vector3.forward * 2.2f;
            if (!Inside(p)) p = new Vector3(room.center.x, home.y, room.center.y) + Quaternion.Euler(0, i * 80, 0) * Vector3.forward * 2;
            Mines.Instance.Spawn(helper, p);
        }
        yield return Aim(1.2f);
    }
}
