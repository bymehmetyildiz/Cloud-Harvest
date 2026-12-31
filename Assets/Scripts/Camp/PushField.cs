using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kutu itme alanı: iki yükselti, aralarında bir geçit, merdivenli çıkıntının önünde bir çukur.
/// Oyuncu kutuya yürüyünce kutu bir kare kayar; altı boşsa düşer, kutular üst üste binebilir.
/// </summary>
public class PushField : MonoBehaviour
{
    const float HoldTime = 0.16f, SlideTime = 0.26f, BackTime = 0.7f, Ground = 1, High = 2, Wall = 3;

    /// <summary>Çukur iki kutuyla doldu, merdivene geçilebilir.</summary>
    public bool Solved { get; private set; }

    class Crate
    {
        public Transform body;
        public Vector2Int cell, start;
        public float y, startY, slide = 1, fall;
        public Vector3 from;
        public bool back;
    }

    [SerializeField] CampPlan plan;
    [SerializeField] List<Transform> boxes = new List<Transform>();
    [SerializeField] GameObject pitGuard;
    Camp camp;
    Player player;
    int width, depth;
    readonly List<Crate> crates = new List<Crate>();
    Vector2Int pit;
    float push;
    Crate pushed;
    Vector2Int pushDir;
    bool[] open;      // karenin zemini yürünebilir mi (alan + bir kare kenar)
    float stuck;      // kutular artık çukura ulaşamıyorsa kendiliğinden yerlerine dönmelerine kalan süre

    /// <summary>Alanın güneybatı karesinin ortası; nesne taşınırsa bulmaca da taşınır.</summary>
    Vector3 Origin => transform.position;
    Vector3 PathTop => Origin + plan.pathTop - plan.fieldOrigin;

    public static PushField Create(CampPlan plan, Camp camp)
    {
        var f = new GameObject("Push Puzzle").AddComponent<PushField>();
        f.transform.SetParent(camp.transform);
        f.transform.position = plan.fieldOrigin;
        f.plan = plan;
        f.camp = camp;
        f.Measure();
        f.Clear();
        for (int z = 0; z < f.depth; z++)
            for (int x = 0; x < f.width; x++) f.Fill(new Vector2Int(x, z));
        f.BuildPath();
        Physics.SyncTransforms();
        return f;
    }

    void Measure()
    {
        depth = plan.field.Length;
        width = plan.field[0].Length;
        for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
                if (Kind(new Vector2Int(x, z)) == 'O') pit = new Vector2Int(x, z);
    }

    public void Begin(Player player)
    {
        this.player = player;
        Measure();
        foreach (Transform b in boxes)
        {
            Vector3 d = b.position - Origin;
            var c = new Vector2Int(Mathf.RoundToInt(d.x), Mathf.RoundToInt(d.z));
            float y = Floor(c);
            b.position = At(c, y);
            crates.Add(new Crate { body = b, cell = c, start = c, y = y, startY = y, from = b.position });
        }
        Physics.SyncTransforms();
        Survey();
    }

    // ---- Alan ----

    /// <summary>. zemin, _ kutu giremez, 2 yükselti, 3 duvar, O çukur, S kutu, B yükseltideki kutu</summary>
    char Kind(Vector2Int c) => c.x < 0 || c.y < 0 || c.x >= width || c.y >= depth ? '_' : plan.field[depth - 1 - c.y][c.x];

    float Floor(Vector2Int c)
    {
        switch (Kind(c))
        {
            case '2': case 'B': return High;
            case '3': return Wall;
            case 'O': return Ground - 1;
            default: return Ground;
        }
    }

    Vector3 At(Vector2Int c, float y) => new Vector3(Origin.x + c.x, y, Origin.z + c.y);

    /// <summary>Karedeki zeminin ya da en üstteki kutunun yüksekliği.</summary>
    float Top(Vector2Int c)
    {
        float top = Floor(c);
        foreach (Crate k in crates) if (k.cell == c) top = Mathf.Max(top, k.y + 1);
        return top;
    }

    void Fill(Vector2Int c)
    {
        char kind = Kind(c);
        int turn = (c.x * 3 + c.y * 5) % 4;
        if (kind == '2' || kind == 'B' || kind == '3')
        {
            // Adanın dışına taşan yükseltinin altı boş kalmasın
            if (!Physics.Raycast(At(c, 1.5f), Vector3.down, out RaycastHit h, 1, ~(1 << WorldEdge.RimLayer)) || h.point.y < 0.9f) Block(plan.soil, At(c, Ground), 1, turn);
            Block(kind == '3' ? plan.soil : plan.grass, At(c, High), 1, turn);
            if (kind == '3') Block(plan.grass, At(c, Wall), 1, turn);
        }
        if (kind == 'O')
        {
            if (Physics.Raycast(At(c, 1.5f), Vector3.down, out RaycastHit tile, 1, ~(1 << WorldEdge.RimLayer))) camp.Hide(tile.collider.gameObject);
            GameObject floor = Block(plan.soil, At(c, Ground - 0.94f), 1, turn); // adanın gizli küpleri görünmez, dip boş kalmasın
            foreach (Collider own in floor.GetComponentsInChildren<Collider>()) own.enabled = false;
            floor.transform.localScale *= 1.2f; // yuvarlak köşelerin arasından gökyüzü görünmesin
            floor.transform.position += Vector3.up * (Ground - 0.94f - floor.GetComponentInChildren<Renderer>().bounds.max.y);
            // Çukurdan çıkılamaz; ilk kutu düşene kadar oyuncu giremez
            pitGuard = new GameObject("Pit Guard") { layer = WorldEdge.RimLayer };
            pitGuard.transform.SetParent(transform);
            pitGuard.transform.position = At(c, 2.5f);
            pitGuard.AddComponent<BoxCollider>().size = new Vector3(1, 3, 1);
        }
        if (kind == 'S' || kind == 'B')
        {
            GameObject g = Camp.Spawn(plan.crate, At(c, Floor(c)), Quaternion.identity, transform);
            g.transform.localScale *= plan.crateScale;
            foreach (Collider own in g.GetComponentsInChildren<Collider>()) own.enabled = false;
            var box = new GameObject("Solid").AddComponent<BoxCollider>();
            box.transform.SetParent(g.transform, true);
            box.transform.position = At(c, Floor(c) + 0.5f);
            box.size = Vector3.one;
            boxes.Add(g.transform);
        }
    }

    /// <summary>Hazır küpü, üst yüzü verilen yükseklikte olacak şekilde koyar. deep: z yönündeki kalınlık.</summary>
    GameObject Block(GameObject model, Vector3 top, float deep, int turn)
    {
        GameObject g = Camp.Spawn(model, top, Quaternion.Euler(0, 90 * turn, 0) * model.transform.rotation, transform);
        if (deep < 1) g.transform.localScale = new Vector3(g.transform.localScale.x, g.transform.localScale.y, g.transform.localScale.z * deep);
        Bounds b = g.GetComponentInChildren<Renderer>().bounds;
        g.transform.position += top - new Vector3(b.center.x, b.max.y, b.center.z);
        return g;
    }

    /// <summary>Yükseltiye çıkan toprak patika; basamak görünür, altında düz rampa vardır.</summary>
    void BuildPath()
    {
        for (int i = 0; i < 4; i++)
            foreach (Collider c in Block(plan.soil, PathTop + new Vector3(0, -0.12f - 0.25f * i, 0.25f + 0.5f * i), 0.5f, 0).GetComponentsInChildren<Collider>()) c.enabled = false;
        var ramp = new GameObject("Ramp").AddComponent<BoxCollider>();
        ramp.transform.SetParent(transform);
        Quaternion tilt = Quaternion.LookRotation(new Vector3(0, -1, 2));
        ramp.transform.SetPositionAndRotation(PathTop + new Vector3(0, -0.5f, 1) + tilt * Vector3.down * 0.25f, tilt);
        ramp.size = new Vector3(1, 0.5f, Mathf.Sqrt(5));
    }

    bool InArea(Vector3 p)
    {
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector3 q = p + new Vector3(x * 0.3f, 0, z * 0.3f) - Origin;
                if (Kind(new Vector2Int(Mathf.RoundToInt(q.x), Mathf.RoundToInt(q.z))) != '_') return true;
            }
        Vector3 d = p - PathTop;
        return Mathf.Abs(d.x) < 0.8f && d.z > 0 && d.z < 2.8f;
    }

    /// <summary>Alandaki ağaç, ot ve taşları kaldırır.</summary>
    void Clear()
    {
        foreach (Collectible c in FindObjectsByType<Collectible>(FindObjectsSortMode.None))
            if (c.transform.position.y < 2 && InArea(c.transform.position)) camp.Hide(c.gameObject);
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Bounds b = r.bounds;
            if (!r.transform.IsChildOf(transform.parent) && !r.GetComponentInParent<Player>() && b.max.y > 1.04f && b.min.y > 0.5f && b.size.y < 1.5f && b.size.x < 2 && b.size.z < 2 && InArea(b.center))
                camp.Hide(r.gameObject);
        }
        Physics.SyncTransforms();
    }

    // ---- Çözülebilir mi? ----

    static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    int Wide => width + 2;
    int Index(Vector2Int c) => (c.y + 1) * Wide + c.x + 1;
    bool Inside(Vector2Int c) => c.x >= -1 && c.y >= -1 && c.x <= width && c.y <= depth;

    void Survey()
    {
        open = new bool[Wide * (depth + 2)];
        for (int z = -1; z <= depth; z++)
            for (int x = -1; x <= width; x++)
            {
                var c = new Vector2Int(x, z);
                float floor = Floor(c);
                open[Index(c)] = floor != Ground || Physics.Raycast(At(c, 2.8f), Vector3.down, out RaycastHit h, 4, ~0, QueryTriggerInteraction.Ignore) && h.point.y > 0.8f
                    && (Kind(c) != '_' || h.point.y < 1.2f && !Physics.CheckCapsule(At(c, 1.6f), At(c, 2), 0.24f, ~0, QueryTriggerInteraction.Ignore));
            }
    }

    /// <summary>Kutuların şimdiki yerlerinden, oyuncunun yürüyebildiği yerler hesaba katılarak çukur doldurulabilir mi?</summary>
    bool CanSolve()
    {
        Crate a = crates[0], b = crates[1];
        Vector2Int ramp = new Vector2Int(Mathf.RoundToInt(PathTop.x - Origin.x), Mathf.FloorToInt(PathTop.z - Origin.z));
        Vector2Int me = Vector2Int.RoundToInt(new Vector2(player.transform.position.x - Origin.x, player.transform.position.z - Origin.z));
        me = Vector2Int.Max(-Vector2Int.one, Vector2Int.Min(me, new Vector2Int(width, depth)));
        var seen = new HashSet<(Vector2Int, float, Vector2Int, float, ulong, ulong)>();
        var todo = new Stack<(Vector2Int a, float ay, Vector2Int b, float by, Vector2Int me)>();
        todo.Push((a.cell, a.y, b.cell, b.y, me));
        var walk = new Stack<Vector2Int>();
        while (todo.Count > 0)
        {
            var s = todo.Pop();
            float Up(Vector2Int c) => Mathf.Max(Floor(c), s.a == c ? s.ay + 1 : 0, s.b == c ? s.by + 1 : 0);
            if (Up(pit) >= High) return true;
            // Oyuncunun gidebildiği kareler: aşağı inebilir, yukarı yalnızca patikadan çıkar
            var reach = new bool[open.Length];
            ulong low = 0, far = 0;
            void Step(Vector2Int c)
            {
                int i = Index(c);
                if (reach[i]) return;
                reach[i] = true;
                if (i < 64) low |= 1ul << i; else far |= 1ul << (i - 64);
                walk.Push(c);
            }
            Step(s.me);
            while (walk.Count > 0)
            {
                Vector2Int c = walk.Pop();
                float h = Up(c);
                if (c.y >= depth - 1 && h == Ground && Up(ramp) == High) Step(ramp);
                foreach (Vector2Int d in Sides)
                {
                    Vector2Int n = c + d;
                    if (Inside(n) && open[Index(n)] && Up(n) <= h && Up(n) >= Ground) Step(n);
                }
            }
            if (!seen.Add((s.a, s.ay, s.b, s.by, low, far))) continue;
            for (int k = 0; k < 2; k++)
            {
                Vector2Int cell = k == 0 ? s.a : s.b;
                float y = k == 0 ? s.ay : s.by;
                if (Up(cell) > y + 1) continue;
                foreach (Vector2Int d in Sides)
                {
                    Vector2Int from = cell - d, to = cell + d;
                    if (!Inside(from) || !reach[Index(from)] || Up(from) != y || Kind(to) == '_' || Up(to) > y) continue;
                    todo.Push(k == 0 ? (to, Up(to), s.b, s.by, from) : (s.a, s.ay, to, Up(to), from));
                }
            }
        }
        return false;
    }

    // ---- Kutular ----

    /// <summary>Kutuları başlangıç yerlerine döndürür.</summary>
    void Restart()
    {
        foreach (Crate c in crates)
        {
            if (c.cell == c.start && c.y == c.startY) continue;
            Send(c, c.start, c.startY);
            c.back = true;
        }
        pitGuard.SetActive(true);
    }

    public void Store(List<Vector3Int> to)
    {
        to.Clear();
        foreach (Crate c in crates) to.Add(new Vector3Int(c.cell.x, Mathf.RoundToInt(c.y), c.cell.y));
    }

    /// <summary>Kutuları kayıttaki karelerine koyar.</summary>
    public void Restore(List<Vector3Int> from)
    {
        if (from.Count != crates.Count || from.Exists(p => p.x < 0 || p.z < 0 || p.x >= width || p.z >= depth)) return; // alan sonradan değişmiş
        for (int i = 0; i < crates.Count; i++)
        {
            Crate c = crates[i];
            c.cell = new Vector2Int(from[i].x, from[i].z);
            c.y = from[i].y;
            c.body.position = c.from = At(c.cell, c.y);
            if (c.cell == pit) pitGuard.SetActive(false);
        }
        Physics.SyncTransforms();
        Solved = Top(pit) >= High;
        if (!Solved && !CanSolve()) stuck = 1.2f;
    }

    static void Send(Crate c, Vector2Int to, float y)
    {
        c.from = c.body.position;
        c.cell = to;
        c.y = y;
        c.slide = 0;
        c.fall = 0;
        c.back = false;
    }

    void Update()
    {
        if (!player) return;
        foreach (Crate c in crates) Move(c);
        if (Solved) return;
        Solved = Top(pit) >= High && crates.TrueForAll(Settled);
        if (stuck > 0 && crates.TrueForAll(Settled) && (stuck -= Time.deltaTime) <= 0)
        {
            Restart();
            if (TradeSystem.Instance) TradeSystem.Instance.UI.Toast("Kutular sıkıştı, yerlerine döndü.");
        }
        Push();
    }

    void Move(Crate c)
    {
        Vector3 to = At(c.cell, c.y);
        if (c.slide < 1)
        {
            if (c.back)
            {
                // Başa dönerken oyuncunun içine girmesin
                Vector3 gap = to - player.transform.position;
                if (c.slide == 0 && new Vector2(gap.x, gap.z).sqrMagnitude < 0.8f && Mathf.Abs(gap.y) < 1.5f) return;
                c.slide = Mathf.Min(1, c.slide + Time.deltaTime / BackTime);
                c.body.position = Vector3.Lerp(c.from, to, Mathf.SmoothStep(0, 1, c.slide)) + Vector3.up * 1.6f * Mathf.Sin(c.slide * Mathf.PI);
                return;
            }
            c.slide = Mathf.Min(1, c.slide + Time.deltaTime / SlideTime);
            c.body.position = Vector3.Lerp(c.from, new Vector3(to.x, c.from.y, to.z), c.slide);
            return;
        }
        if (c.body.position.y <= to.y) return;
        c.fall += 14 * Time.deltaTime;
        c.body.position = new Vector3(to.x, Mathf.Max(to.y, c.body.position.y - c.fall * Time.deltaTime), to.z);
        if (c.body.position.y > to.y) return;
        PlayerGathering.Effect(player.gathering.Plan ? player.gathering.Plan.dust : null, to + Vector3.up * 0.2f, 0.5f);
        if (c.cell == pit) pitGuard.SetActive(false);
    }

    bool Settled(Crate c) => c.slide >= 1 && c.body.position.y <= c.y;

    void Push()
    {
        Vector2 i = player.moveInput;
        var dir = Mathf.Abs(i.x) > Mathf.Abs(i.y) ? new Vector2Int(Math.Sign(i.x), 0) : new Vector2Int(0, Math.Sign(i.y));
        Crate hit = null;
        if (i.sqrMagnitude > 0.2f && player.stateMachine.currentState == player.moveState)
            foreach (Crate c in crates)
            {
                Vector3 d = c.body.position - player.transform.position;
                float ahead = d.x * dir.x + d.z * dir.y, side = Mathf.Abs(d.x * dir.y) + Mathf.Abs(d.z * dir.x);
                if (Settled(c) && Mathf.Abs(d.y) < 0.4f && ahead > 0.4f && ahead < 0.95f && side < 0.42f) hit = c;
            }
        if (hit == null || hit != pushed || dir != pushDir) { pushed = hit; pushDir = dir; push = 0; return; }
        push += Time.deltaTime;
        if (push < HoldTime) return;
        push = 0;
        Vector2Int to = hit.cell + dir;
        // Üstünde kutu varsa ya da önü kapalıysa kımıldamaz
        if (Kind(to) == '_' || Top(hit.cell) > hit.y + 1 || Top(to) > hit.y) return;
        Send(hit, to, Top(to));
        stuck = CanSolve() ? 0 : 1.2f;
    }
}
