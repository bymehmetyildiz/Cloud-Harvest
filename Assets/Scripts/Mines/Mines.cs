using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Maden girişleri ve içerideki dövüş: her odanın kapısı kapanır, dalgalar bitince sonraki açılır, sonda boss ve sandık vardır.
/// Yenilen ya da çıkan oyuncu baştan başlar. Ayarlar Assets/Resources/MineBook.
/// </summary>
public class Mines : MonoBehaviour
{
    class Mine
    {
        public MineBook.Mine plan;
        public Transform door, cave;
        public int cleared;
        public float refill;
        /// <summary>Boss yenildi ama sandık açılmadı.</summary>
        public bool owed;
        public Transform[] gates;
        /// <summary>Mağaraya elle konmuş boss; dövüşte bunun kopyası uyanır.</summary>
        public MineBoss boss;
        public Vector3 Threshold => door.position - door.forward * 1.5f;
    }

    public static Mines Instance { get; private set; }
    /// <summary>Oyuncu bir madenin içinde; köyün işleri bu sırada bekler.</summary>
    public static bool Inside => Instance && Instance.at != null;

    public MineBook Book { get; private set; }
    public int Arrows { get; private set; } = 1;
    public int Power { get; private set; }
    public int Hearts { get; private set; }
    /// <summary>Yenilince dönülen yer: girişin önü.</summary>
    public Vector3 Door => at.Threshold;

    const float Range = 1.4f, Drop = 2.3f;

    readonly List<Mine> mines = new List<Mine>();
    PlayerGathering gathering;
    Player player;
    FallGuard guard;
    Mine at;
    Transform run; // bu girişte konan her şey
    Host host;
    MineBoss boss;
    Transform chest, shut;
    bool moving, opened;
    Image veil, bossFill;
    RectTransform bossBar;
    Text bossName;
    float bossShown, nextKeep;

    Light sun;
    (Color color, float power, AmbientMode mode, Color sky, Color side, Color ground) day;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => Instance = null;

    public static void Begin(PlayerGathering gathering, FallGuard guard)
    {
        MineBook book = Resources.Load<MineBook>("MineBook");
        if (!book || !PlayerCombat.Instance) return;
        var m = gathering.gameObject.AddComponent<Mines>();
        m.Book = book;
        m.gathering = gathering;
        m.player = gathering.GetComponent<Player>();
        m.guard = guard;
        foreach (MineBook.Mine plan in book.mines)
        {
            var mine = new Mine { plan = plan };
            GameObject door = GameObject.Find("/" + plan.id + "_Door"), cave = GameObject.Find("/" + plan.id);
            if (!door) door = Instantiate(plan.door, plan.doorAt, Quaternion.Euler(0, plan.doorYaw, 0));
            if (!cave) { cave = Instantiate(plan.cave, plan.caveAt, Quaternion.identity); cave.name = plan.id; }
            mine.boss = cave.GetComponentInChildren<MineBoss>(true);
            if (mine.boss) mine.boss.gameObject.SetActive(false);
            cave.SetActive(false); // içeri girilene kadar çizilmez
            mine.door = door.transform;
            mine.cave = cave.transform;
            m.mines.Add(mine);
        }
        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) m.sun = l;
        m.Build();
        m.nextKeep = Time.time + 1.5f; // önce kayıt yüklensin
        Instance = m;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public int Cleared(string id)
    {
        Mine m = mines.Find(x => x.plan.id == id);
        return m == null ? 1 : m.cleared;
    }

    /// <summary>Boss en az bir kez yenildi; sandığı açılmamış olabilir.</summary>
    public bool Beaten(string id) => mines.Exists(x => x.plan.id == id && (x.cleared > 0 || x.owed));

    // ---- Boss'tan düşen parça ----

    bool Lost(Mine m) => m.plan.trophy && (m.cleared > 0 || m.owed) && VillageJobs.Lacks(m.plan.trophy.type) && !(gathering.Carried && gathering.Carried.type == m.plan.trophy.type);

    CarryItem Lying(CollectibleType type)
    {
        foreach (CarryItem i in CarryItem.Loose) if (i.type == type) return i;
        return null;
    }

    /// <summary>Mağarada unutulan ya da kaybolan parça girişin yanında bekler.</summary>
    void Keep(Mine m)
    {
        if (!Lost(m)) return;
        CarryItem item = Lying(m.plan.trophy.type);
        bool left = item && Away(item.transform.position, m.cave.position) < 90;
        if (item && !left) return;
        Vector3 spot = m.Threshold - m.door.right * 1.3f;
        if (WalkPaths.Nearest(spot, 2, out Vector3 free)) spot = free;
        if (left) { item.transform.position = spot; return; }
        Instantiate(m.plan.trophy, spot, m.door.rotation).Appear();
    }

    /// <summary>Yenilen boss'un göğsünden oyuncuya doğru düşer; sandığın ineceği yeri boş bırakır.</summary>
    void DropTrophy(Vector3 from, Vector3 keepOff)
    {
        Vector3 way = player.transform.position - from;
        way.y = 0;
        way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.back;
        Vector3 spot = from;
        for (int i = 0; i < 24; i++)
        {
            Vector3 p = from + Quaternion.Euler(0, (i % 2 == 0 ? 15 : -15) * i, 0) * way * 1.7f;
            if (Away(p, keepOff) < 1.9f || !WalkPaths.CanStand(p, out Vector3 free)) continue;
            spot = free;
            break;
        }
        Instantiate(at.plan.trophy, from + Vector3.up * 1.4f, Quaternion.identity).PutDown(spot);
        PlayerGathering.Effect(Book.rewardEffect, spot + Vector3.up * 0.4f, Book.rewardScale * 0.8f);
    }

    // ---- Kayıt ----

    public void Store(SaveData.MinePart d)
    {
        d.saved = true;
        d.arrows = Arrows;
        d.power = Power;
        d.hearts = Hearts;
        d.list.Clear();
        foreach (Mine m in mines) d.list.Add(new SaveData.Mine { id = m.plan.id, cleared = m.cleared, refill = m.refill, owed = m.owed });
    }

    public void Restore(SaveData.MinePart d)
    {
        if (!d.saved) return;
        Arrows = Mathf.Max(1, d.arrows);
        Power = d.power;
        Hearts = d.hearts;
        foreach (SaveData.Mine s in d.list)
        {
            Mine m = mines.Find(x => x.plan.id == s.id);
            if (m == null) continue;
            m.cleared = s.cleared;
            m.refill = s.refill;
            m.owed = s.owed;
        }
    }

    // ---- Butonlar ----

    public bool Find(Vector3 from, CarryItem carried, out TradeSystem.Deal deal)
    {
        deal = default;
        if (moving) return false;
        if (!Inside)
        {
            foreach (Mine m in mines)
            {
                float d = Away(from, m.Threshold);
                if (d > Range) continue;
                deal = new TradeSystem.Deal { at = m.door.position + Vector3.up * 1.5f, icon = m.owed ? Book.chestIcon : Book.enterIcon, distance = d, act = () => Knock(m, carried) };
                return true;
            }
            return false;
        }
        if (chest && !opened && Away(from, chest.position) < Range + 0.3f)
            deal = new TradeSystem.Deal { at = chest.position + Vector3.up * 1.3f, icon = Book.chestIcon, distance = 0, act = () => host.StartCoroutine(Open()) };
        else if (Away(from, Way) < 1.1f)
            deal = new TradeSystem.Deal { at = Way + Vector3.up * 1.6f, icon = Book.enterIcon, distance = 0, act = () => StartCoroutine(Exit()) };
        else return false;
        return true;
    }

    /// <summary>Çıkış ışığı: başta girişte, sandık açılınca onun yanında.</summary>
    Vector3 Way => opened ? chest.position + new Vector3(0, 0, -3) : at.cave.position + new Vector3(0, 0, -1.6f);

    static float Away(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return (a - b).magnitude;
    }

    static void Say(string text) { if (TradeSystem.Instance) TradeSystem.Instance.UI.Toast(text); }

    void Knock(Mine m, CarryItem carried)
    {
        if (m.owed) { Pay(m, m.door.position + Vector3.up * 1.5f); return; }
        if (!PlayerCombat.Instance.Armed) { Say("İçeriden kemik sesleri geliyor.\nSilahsız girilmez!"); return; }
        if (carried) { Say("Ellerin doluyken giremezsin."); return; }
        if (m.refill > 0) { Say("Maden şimdilik sessiz.\n" + Mathf.CeilToInt(m.refill / 60) + " dakika sonra yine kıpırdanırlar."); return; }
        StartCoroutine(Enter(m));
    }

    // ---- Giriş ve çıkış ----

    IEnumerator Veil(float to)
    {
        while (!Mathf.Approximately(veil.color.a, to))
        {
            veil.color = new Color(0.03f, 0.03f, 0.06f, Mathf.MoveTowards(veil.color.a, to, Time.deltaTime / 0.3f));
            yield return null;
        }
    }

    void Hold(bool on)
    {
        moving = on;
        player.stateMachine.ChangeState(player.idleState);
        player.enabled = !on;
    }

    IEnumerator Enter(Mine m)
    {
        Hold(true);
        yield return Veil(1);
        at = m;
        m.cave.gameObject.SetActive(true);
        Set(m);
        Dim(true);
        guard.Send(m.cave.position + Vector3.up * 0.05f, 0);
        yield return null;
        yield return Veil(0);
        Hold(false);
        Say(m.plan.title + (m.cleared > 0 ? "\n" + (m.cleared + 1) + ". derinlik: düşmanlar daha güçlü" : ""));
    }

    IEnumerator Exit()
    {
        Hold(true);
        yield return Veil(1);
        Vector3 to = Door;
        Leave();
        guard.Send((WalkPaths.Nearest(to, 2, out Vector3 free) ? free : to) + Vector3.up * 0.05f, 180);
        yield return null;
        yield return Veil(0);
        Hold(false);
    }

    /// <summary>İçeriyi toplar, dışarının ışığını geri getirir.</summary>
    public void Leave()
    {
        if (at == null) return;
        foreach (Skeleton s in Skeleton.All.ToArray()) if (s.Summoned && s.island == at.plan.id) Destroy(s.gameObject); // baskındakiler kalır
        Destroy(run.gameObject);
        at.cave.gameObject.SetActive(false);
        at = null;
        boss = null;
        chest = null;
        opened = false;
        bossBar.gameObject.SetActive(false);
        Dim(false);
    }

    void Dim(bool on)
    {
        if (on) day = (sun ? sun.color : default, sun ? sun.intensity : 0, RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
        if (sun) { sun.color = on ? Book.sun : day.color; sun.intensity = on ? Book.sunPower : day.power; }
        RenderSettings.ambientMode = on ? AmbientMode.Trilight : day.mode;
        RenderSettings.ambientSkyColor = on ? Book.sky : day.sky;
        RenderSettings.ambientEquatorColor = on ? Book.side : day.side;
        RenderSettings.ambientGroundColor = on ? Book.ground : day.ground;
    }

    // ---- İçerisi ----

    Vector3 World(Vector2 p) => at.cave.position + new Vector3(p.x, 0, p.y);

    Rect Area(MineBook.Room r, float inset)
    {
        Vector3 c = World(r.center);
        return new Rect(c.x - r.half.x + inset, c.z - r.half.y + inset, (r.half.x - inset) * 2, (r.half.y - inset) * 2);
    }

    void Set(Mine m)
    {
        run = new GameObject("Run").transform;
        run.SetParent(m.cave, false);
        host = run.gameObject.AddComponent<Host>();
        m.gates = new Transform[m.plan.rooms.Length];
        for (int i = 0; i < m.gates.Length; i++)
        {
            // Mağaradaki kapı kullanılır; silinmişse MineBook'taki yere yenisi konur
            Transform set = m.cave.Find("Gates/Gate_" + (i + 1));
            m.gates[i] = set ? set : Instantiate(Book.gate, World(m.plan.rooms[i].gate), Quaternion.identity, run).transform;
            Vector3 p = m.gates[i].position;
            m.gates[i].position = new Vector3(p.x, m.cave.position.y - (i == 0 ? Drop : 0), p.z);
        }
        Danger.Disc(gathering.settings, run, new Vector3(0, 0, -1.6f), 0.8f, new Color(1, 0.88f, 0.55f));
        host.StartCoroutine(Rooms());
    }

    IEnumerator Slide(int gate, bool open)
    {
        if (gate >= at.gates.Length) yield break;
        Transform g = at.gates[gate];
        float to = at.cave.position.y - (open ? Drop : 0);
        if (Mathf.Approximately(g.position.y, to)) yield break;
        PlayerGathering.Effect(Book.slamEffect, new Vector3(g.position.x, at.cave.position.y, g.position.z), Book.slamScale * 0.5f);
        while (g && !Mathf.Approximately(g.position.y, to))
        {
            g.position = new Vector3(g.position.x, Mathf.MoveTowards(g.position.y, to, Time.deltaTime * (open ? 2.5f : 9)), g.position.z);
            yield return null;
        }
    }

    IEnumerator Rooms()
    {
        MineBook.Room[] rooms = at.plan.rooms;
        for (int i = 0; i < rooms.Length; i++)
        {
            Rect area = Area(rooms[i], 0.7f);
            float past = at.gates[i].position.z + 1;
            while (player.transform.position.z < past || !area.Contains(new Vector2(player.transform.position.x, player.transform.position.z))) yield return null;
            host.StartCoroutine(Slide(i, false));
            if (i == rooms.Length - 1) { yield return Last(rooms[i]); yield break; }
            for (int w = 0; w < rooms[i].waves.Length; w++)
            {
                yield return Rise(rooms[i], rooms[i].waves[w]);
                // Sonuncular bitmeden yenileri gelir: ortalık boşalmasın
                int few = w == rooms[i].waves.Length - 1 ? 0 : 1;
                while (Skeleton.Left(at.plan.id) > few) yield return null;
            }
            host.StartCoroutine(Slide(i, true));
            host.StartCoroutine(Slide(i + 1, true));
        }
    }

    IEnumerator Rise(MineBook.Room room, MineBook.Wave wave)
    {
        // Her derinlikte kalabalık biraz artar
        var list = new List<Skeleton>();
        for (int k = 0; k < wave.minions + Mathf.Min(at.cleared, 4); k++) list.Add(Book.minion);
        for (int k = 0; k < wave.rogues; k++) list.Add(Book.rogue);
        for (int k = 0; k < wave.warriors; k++) list.Add(Book.warrior);
        for (int k = 0; k < wave.mages; k++) list.Add(Book.mage);
        Rect area = Area(room, 1.2f);
        foreach (Skeleton kind in list)
        {
            Vector3 spot = World(room.center);
            for (int k = 0; k < 40; k++)
            {
                var p = new Vector3(Random.Range(area.xMin, area.xMax), at.cave.position.y, Random.Range(area.yMin, area.yMax));
                if (!WalkPaths.CanStand(p, out Vector3 free) || Away(p, player.transform.position) < 3.5f || Skeleton.All.Exists(s => s.Summoned && Away(s.transform.position, p) < 0.9f)) continue;
                spot = free;
                break;
            }
            Spawn(kind, spot);
            yield return new WaitForSeconds(0.12f);
        }
    }

    float Tougher => 1 + Book.tougher * at.cleared;

    public void Spawn(Skeleton kind, Vector3 spot)
    {
        Vector3 to = player.transform.position - spot;
        to.y = 0;
        Skeleton s = Instantiate(kind, spot, Quaternion.LookRotation(to), run);
        s.Summon(at.plan.id, Mathf.RoundToInt(s.health * Tougher));
        s.coins = Mathf.Max(1, s.coins / 2); // kalabalık; asıl ödül sandıkta
        PlayerGathering.Effect(PlayerCombat.Instance.Book.deathEffect, spot + Vector3.up * 0.1f, PlayerCombat.Instance.Book.deathScale * 0.7f);
    }

    IEnumerator Last(MineBook.Room room)
    {
        yield return new WaitForSeconds(0.5f);
        Vector3 spot = at.boss ? at.boss.transform.position : World(room.center + new Vector2(0, room.half.y * 0.35f));
        PlayerGathering.Effect(Book.bossEffect, spot + Vector3.up, Book.bossScale);
        boss = Instantiate(at.boss ? at.boss : at.plan.boss, spot, at.boss ? at.boss.transform.rotation : Quaternion.Euler(0, 180, 0), run);
        boss.Begin(at.plan.id, Mathf.RoundToInt(at.plan.bossHealth * Tougher), Area(room, 1.3f), Book, gathering.settings);
        boss.gameObject.SetActive(true);
        bossName.text = boss.title;
        bossShown = 0;
        StartCoroutine(guard.Show(spot + Vector3.up * 0.5f, 1.5f));
        while (boss.Alive) yield return null;

        at.owed = true;
        Vector3 place = World(room.center + new Vector2(0, room.half.y * 0.3f));
        bool drops = Lost(at) && !Lying(at.plan.trophy.type);
        Say(boss.title + " yenildi!" + (drops ? "\n" + at.plan.trophyText : ""));
        if (drops) DropTrophy(boss.transform.position, place);
        yield return new WaitForSeconds(1.8f);
        if (Away(place, player.transform.position) < 1.6f) place += new Vector3(player.transform.position.x < place.x ? 2.5f : -2.5f, 0, 0);
        chest = new GameObject("Reward").transform;
        chest.SetParent(run, false);
        chest.position = place;
        chest.rotation = Quaternion.Euler(0, 180, 0);
        chest.localScale = Vector3.one * 1.5f;
        shut = Put(Book.chest);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.45f) { chest.position = place + Vector3.up * 5 * (1 - t * t); yield return null; }
        chest.position = place;
        PlayerGathering.Effect(Book.slamEffect, place, Book.slamScale * 0.7f);
        for (int i = 0; i < at.gates.Length; i++) host.StartCoroutine(Slide(i, true));
    }

    Transform Put(GameObject prefab)
    {
        Transform t = Instantiate(prefab, chest.position, chest.rotation, chest).transform;
        foreach (Collider c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
        return t;
    }

    IEnumerator Open()
    {
        opened = true;
        PlayerGathering.Effect(Book.rewardEffect, chest.position + Vector3.up * 0.8f, Book.rewardScale);
        // Kapağı kapalı sandıktakinin duruşundan açık sandıktakine çevir
        Transform top = Put(Book.chestOpen).Find("ChestHead"), old = shut.Find("ChestHead");
        Vector3 to = top.localPosition, from = old.localPosition;
        Quaternion turned = top.localRotation, turn = old.localRotation;
        Destroy(shut.gameObject);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.45f)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            top.localPosition = Vector3.Lerp(from, to, k);
            top.localRotation = Quaternion.Slerp(turn, turned, k);
            yield return null;
        }
        top.localPosition = to;
        top.localRotation = turned;
        Pay(at, chest.position + Vector3.up);
        Danger.Disc(gathering.settings, run, run.InverseTransformPoint(Way), 0.8f, new Color(1, 0.88f, 0.55f));
    }

    /// <summary>Sandığın ödülü; maden bir süre boşalır.</summary>
    void Pay(Mine m, Vector3 where)
    {
        if (TradeSystem.Instance) TradeSystem.Instance.Reward(Mathf.RoundToInt(m.plan.coins * (1 + Book.richer * m.cleared)), where);
        if (m.cleared < m.plan.gifts.Length)
        {
            MineBook.Reward r = m.plan.gifts[m.cleared];
            if (r.gift == MineBook.Gift.Arrow) Arrows = 2;
            if (r.gift == MineBook.Gift.Power) Power++;
            if (r.gift == MineBook.Gift.Heart) Hearts++;
            Say(r.text);
        }
        m.cleared++;
        m.owed = false;
        m.refill = Book.refill;
    }

    // ---- Her kare ----

    void Update()
    {
        foreach (Mine m in mines) if (m != at) m.refill = Mathf.Max(0, m.refill - Time.deltaTime);
        if (!Inside && !moving && Time.time >= nextKeep)
        {
            nextKeep = Time.time + 1.5f;
            foreach (Mine m in mines) Keep(m);
        }
        bool show = boss && boss.Alive;
        bossBar.gameObject.SetActive(show);
        if (!show) return;
        bossShown = Mathf.MoveTowards(bossShown, boss.Health / (float)boss.health, Time.deltaTime * 0.9f);
        bossFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, bossShown), 1);
    }

    void Build()
    {
        GatherSettings look = gathering.settings;
        RectTransform v = GatherUI.Box("Veil", gathering.UI.transform, Vector2.zero);
        v.anchorMin = Vector2.zero;
        v.anchorMax = Vector2.one;
        veil = GatherUI.Paint(v, null, Color.clear);

        bossBar = GatherUI.Box("Boss", gathering.UI.transform, new Vector2(620, 40));
        bossBar.SetAsFirstSibling();
        bossBar.anchorMin = bossBar.anchorMax = new Vector2(0.5f, 1);
        bossBar.anchoredPosition = new Vector2(0, -92);
        Slice(GatherUI.Paint(bossBar, look.bar, GatherUI.Dark));
        RectTransform f = GatherUI.Box("Fill", bossBar, Vector2.zero);
        f.anchorMin = Vector2.zero;
        f.anchorMax = Vector2.one;
        f.offsetMin = Vector2.one * 6;
        f.offsetMax = Vector2.one * -6;
        bossFill = GatherUI.Paint(f, look.bar, new Color(0.9f, 0.27f, 0.22f));
        Slice(bossFill);
        bossName = RepairCard.Label(bossBar, 34, FontStyle.Bold);
        bossName.alignment = TextAnchor.MiddleCenter;
        bossName.rectTransform.anchoredPosition = new Vector2(0, 42);
        bossName.gameObject.AddComponent<Outline>().effectColor = GatherUI.Dark;
        bossBar.gameObject.SetActive(false);
    }

    /// <summary>İçerideki akışı yürütür; içerisi toplanınca onunla birlikte durur.</summary>
    class Host : MonoBehaviour { }

    static void Slice(Image i)
    {
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 0.7f;
    }
}
