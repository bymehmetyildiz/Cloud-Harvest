using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// İlk adanın kurgusu: kutular ve patika → merdiven → kazma → kayalar → kolu kayıp asansör → testere → terazi → çekiç → köprü.
/// Sahnedeki "Camp" nesnesidir; parçaları elle taşınabilir. İlk yerleşim ve modeller Assets/Resources/CampPlan içindedir,
/// menü: Cloud Harvest/World/Place Camp In Scene.
/// </summary>
public class Camp : MonoBehaviour
{
    class Spot { public Vector3 at, prompt; public Func<Vector3> where; public float range = 1.3f, height = 0.8f; public Sprite icon; public Func<bool> on; public Func<CarryItem, bool> takes; public Action act; }

    public static Camp Instance { get; private set; }

    public bool HasPickaxe { get; private set; }
    public bool HasSaw { get; private set; }
    public bool HasHandle { get; private set; }
    /// <summary>Terazi henüz konmamış sahnede çekiç baştan eldedir.</summary>
    public bool HasHammer { get; private set; }
    public HammerScale Scale => scale;
    public Lift Lift => lift;
    public PushField Field => field;
    public CampLadder PickaxeLadder => pickaxeLadder;
    public CampLadder ViewLadder => viewLadder;
    public readonly bool[] done = new bool[5];

    [SerializeField] CampPlan plan;
    [SerializeField] PushField field;
    [SerializeField] CampLadder pickaxeLadder, viewLadder;
    [SerializeField] Lift lift;
    [SerializeField] HammerScale scale;
    [Tooltip("Kayıt yokken oyuncunun başladığı yer; elle taşınabilir")]
    [SerializeField] Transform start;
    [SerializeField] GameObject pickaxeChest, sawChest, viewChest, hammerChest;
    [SerializeField] List<GameObject> torches = new List<GameObject>();
    [Tooltip("Kampa yer açmak için kapatılan sahne nesneleri; kamp yeniden yerleştirilirken geri açılır")]
    public List<GameObject> hidden = new List<GameObject>();

    PlayerGathering player;
    Player body;
    FallGuard guard;
    CampQuestUI ui;
    RepairSite bridge;
    readonly List<Spot> spots = new List<Spot>();
    readonly List<GameObject> fires = new List<GameObject>();

    public static void Begin(PlayerGathering player, FallGuard guard)
    {
        Camp c = FindFirstObjectByType<Camp>();
        if (!c || !c.plan || c.plan.skip) return;
        c.player = player;
        c.body = player.GetComponent<Player>();
        c.guard = guard;
        Instance = c;
        c.Wire();
    }

    /// <summary>Kayıt yokken oyuncu, sahnede nereye konmuş olursa olsun çadırın önünde başlar.</summary>
    public static void SendToStart(Player player)
    {
        Camp c = FindFirstObjectByType<Camp>();
        if (!c || !c.start) return;
        player.controller.enabled = false;
        player.transform.SetPositionAndRotation(c.start.position + Vector3.up * 0.05f, Quaternion.Euler(0, c.start.eulerAngles.y, 0));
        player.controller.enabled = true;
        Physics.SyncTransforms();
        var cam = FindFirstObjectByType<Unity.Cinemachine.CinemachineCamera>();
        if (cam) cam.PreviousStateIsValid = false;
    }

    void OnDrawGizmos()
    {
        if (!start) return;
        Gizmos.color = new Color(1, 0.8f, 0.2f);
        Gizmos.DrawWireSphere(start.position + Vector3.up * 0.5f, 0.35f);
        Gizmos.DrawRay(start.position + Vector3.up * 0.5f, start.forward);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>Bu iş için gereken alet bulundu mu? Bulunmadıysa ne gerektiğini söyler.</summary>
    public static bool Has(GatherAction action)
    {
        if (!Instance || action == GatherAction.Pick) return true;
        if (action == GatherAction.Pickaxe ? Instance.HasPickaxe : Instance.HasSaw) return true;
        Say(action == GatherAction.Pickaxe ? "Kayayı kırmak için önce kazma bulmalısın." : "Odun kesmek için önce testere bulmalısın.");
        return false;
    }

    /// <summary>Yapılara malzeme çakmak için çekiç gerekir.</summary>
    public static bool CanHammer()
    {
        if (!Instance || Instance.HasHammer) return true;
        Say("Malzemeyi yerine çakmak için önce çekiç bulmalısın.");
        return false;
    }

    static void Say(string text) { if (TradeSystem.Instance) TradeSystem.Instance.UI.Toast(text); }

    // ---- Yerleştirme (editörde) ----

    /// <summary>Kampı plandaki yerlere kurar.</summary>
    public static Camp Create(CampPlan plan)
    {
        var c = new GameObject("Camp").AddComponent<Camp>();
        c.plan = plan;
        foreach (GameObject i in plan.islets) c.MakeIslet(i);
        Physics.SyncTransforms();
        c.field = PushField.Create(plan, c);
        c.pickaxeLadder = CampLadder.Create("Ladder_Pickaxe", plan.pickaxeLadder, plan.ladder, c.transform);
        c.viewLadder = CampLadder.Create("Ladder_View", plan.viewLadder, plan.ladder, c.transform);
        c.lift = Lift.Create(plan, c.transform);
        c.pickaxeChest = c.AddChest("Chest_Pickaxe", plan.pickaxeChest);
        c.sawChest = c.AddChest("Chest_Saw", plan.sawChest);
        c.viewChest = c.AddChest("Chest_LiftHandle", plan.viewChest);
        c.AddScale();
        c.AddStart();
        foreach (Vector3 at in plan.torches)
        {
            GameObject g = Spawn(plan.torch, CampLadder.Ground(at), Quaternion.identity, c.transform);
            Block(g, new Vector3(0.35f, 2, 0.35f));
            c.torches.Add(g);
        }
        foreach (Vector3 at in plan.boulders) c.AddBoulder(at);
        return c;
    }

    /// <summary>Teraziyi ve askısındaki sandığı kampa ekler; kampın geri kalanına dokunmaz.</summary>
    public HammerScale AddScale()
    {
        if (scale || !plan.scale) return null;
        scale = Spawn(plan.scale, plan.scaleAt, Quaternion.identity, transform).GetComponent<HammerScale>();
        scale.Rest();
        hammerChest = Spawn(plan.chest, scale.cradleFloor.position, Quaternion.Euler(0, 180, 0), scale.cradleFloor);
        hammerChest.name = "Chest_Hammer";
        foreach (Collider c in hammerChest.GetComponentsInChildren<Collider>()) c.enabled = false;
        ClearScaleGround();
        return scale;
    }

    /// <summary>İskelenin, direğin ve kefenin dibinde ot bitmesin.</summary>
    public void ClearScaleGround()
    {
        var foot = new Bounds(scale.transform.position + new Vector3(0.95f, 0.4f, 0), new Vector3(5.1f, 1.2f, 1.4f));
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.transform.parent && r.transform.parent.name == "Plants" && foot.Intersects(r.bounds)) Hide(r.gameObject);
    }

    public Transform AddStart()
    {
        if (start) return null;
        start = new GameObject("Start_Point").transform;
        start.SetParent(transform);
        start.SetPositionAndRotation(plan.startAt, Quaternion.Euler(0, 180, 0)); // kameraya baksın
        return start;
    }

    /// <summary>Editörde prefab bağlantısını koruyarak kopyalar.</summary>
    public static GameObject Spawn(GameObject prefab, Vector3 at, Quaternion turn, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            var g = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
            g.transform.SetPositionAndRotation(at, turn);
            return g;
        }
#endif
        return Instantiate(prefab, at, turn, parent);
    }

    public void Hide(GameObject g)
    {
        if (!g.activeSelf) return;
        g.SetActive(false);
        hidden.Add(g);
    }

    // ---- Oyun başı ----

    void Wire()
    {
        GameObject b = RepairPlan.Find(plan.bridge);
        if (b) b.TryGetComponent(out bridge);
        field.Begin(body);
        AddLadder(pickaxeLadder);
        AddLadder(viewLadder);
        AddLift();
        AddChest(pickaxeChest, player.settings.pickaxe, () => { HasPickaxe = true; Say("Kazma buldun! Artık kaya kırabilirsin."); });
        AddChest(sawChest, player.settings.saw, () => { HasSaw = true; Say("Testere buldun! Artık çam kesebilirsin."); });
        AddChest(viewChest, plan.leverHandle, () => { HasHandle = true; Say("Eski bir mekanizma kolu buldun."); });
        if (scale)
        {
            scale.Rest();
            AddChest(hammerChest, player.Plan.hammer, () => { HasHammer = true; Say("Çekiç buldun! Artık yıkık yapıları onarabilirsin."); }, 1.75f, 1.6f, () => scale.Blocked);
            spots.Add(new Spot { where = () => scale.Tray, range = 1.8f, height = 2.5f, icon = player.settings.dropIcon, on = () => !HasHammer, takes = scale.Takes, act = () => scale.Put(player.TakeCarried()) });
        }
        else HasHammer = true;
        foreach (GameObject t in torches)
        {
            if (!t) continue;
            GameObject fire = t.transform.Find("Fire").gameObject;
            fire.SetActive(false);
            fires.Add(fire);
        }
        ui = CampQuestUI.Create(player.UI, player.settings, plan.steps);
    }

    void MakeIslet(GameObject prefab)
    {
        GameObject g = Spawn(prefab, prefab.transform.position, prefab.transform.rotation, transform);
        g.layer = WorldEdge.RimLayer;
        g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
        Bounds mine = g.GetComponent<Renderer>().bounds;
        Transform plants = g.transform.Find("Decor/Plants");
        if (plants)
            foreach (Transform t in plants)
                if (NearPiece(t.position)) t.gameObject.SetActive(false);
        // Aynı yerdeki süs adacıkları ve bulutları kaldır
        foreach (string path in new[] { "World_Scenery/Islets", "World_Scenery/Clouds", "World_Mountains/Islets" })
        {
            GameObject group = GameObject.Find(path);
            if (!group) continue;
            foreach (Transform t in group.transform)
            {
                Renderer r = t.GetComponentInChildren<Renderer>();
                if (r && r.bounds.Intersects(mine)) Hide(t.gameObject);
            }
        }
    }

    /// <summary>Sandık, meşale ve asansörün dibinde ot bitmesin.</summary>
    bool NearPiece(Vector3 p)
    {
        bool Near(Vector3 q) => new Vector2(p.x - q.x, p.z - q.z).magnitude < 0.8f;
        return Near(plan.pickaxeChest) || Near(plan.sawChest) || Near(plan.viewChest) || Array.Exists(plan.torches, Near) || Mathf.Abs(p.x - plan.lift.x) < 2.2f && Mathf.Abs(p.z - plan.lift.z) < 1.4f;
    }

    // ---- Kayıt ----

    public void Store(SaveData.CampPart d)
    {
        d.saved = true;
        d.bridgeSeen = told;
        d.pickaxe = HasPickaxe;
        d.saw = HasSaw;
        d.handle = HasHandle;
        d.liftFitted = Lift.Fitted;
        d.hammer = HasHammer;
        if (scale) scale.Store(d.tray);
        field.Store(d.crates);
    }

    public void Restore(SaveData.CampPart d, Func<SaveData.Item, CarryItem> make)
    {
        told = done[0] = d.bridgeSeen;
        if (HasPickaxe = d.pickaxe) Emptied(pickaxeChest);
        if (HasSaw = d.saw) Emptied(sawChest);
        if (HasHandle = d.handle) Emptied(viewChest);
        if (d.liftFitted)
        {
            Lift.Restore();
            foreach (GameObject f in fires) f.SetActive(true);
        }
        field.Restore(d.crates);
        if (!scale) return;
        foreach (SaveData.Item i in d.tray)
        {
            CarryItem item = make(i);
            if (item) scale.Restore(item);
        }
        if (d.hammer) OwnHammer();
    }

    void OwnHammer()
    {
        HasHammer = true;
        if (hammerChest) Emptied(hammerChest);
    }

    void Emptied(GameObject box)
    {
        EmptyChest(box);
        Destroy(box);
    }

    // ---- Etkileşim yerleri ----

    void AddLadder(CampLadder l)
    {
        l.Begin();
        spots.Add(new Spot { at = l.Stand, prompt = l.Foot + Vector3.up * 1.5f, icon = plan.climbIcon, on = () => true, act = () => body.climbState.Use(l, true) });
        spots.Add(new Spot { at = l.Top, prompt = l.Top + Vector3.up * 1.4f, range = 1f, icon = plan.climbIcon, on = () => true, act = () => body.climbState.Use(l, false) });
    }

    void AddLift()
    {
        lift.Begin(plan, body, guard);
        var s = new Spot { range = 1.6f, icon = plan.leverIcon, on = () => !Lift.Moving && Lift.Aboard, act = () => StartCoroutine(UseLift()) };
        s.where = () => Lift.Mechanism;
        spots.Add(s);
    }

    IEnumerator UseLift()
    {
        if (!Lift.Fitted)
        {
            if (!HasHandle) { Say("Mekanizmanın kolu yok."); yield break; }
            yield return Lift.Fit();
            StartCoroutine(LightTorches());
        }
        yield return Lift.Ride();
    }

    public static void Block(GameObject g, Vector3 size)
    {
        var box = g.AddComponent<BoxCollider>();
        box.center = Vector3.up * size.y / 2;
        box.size = size;
    }

    GameObject AddChest(string title, Vector3 at)
    {
        GameObject box = Spawn(plan.chest, CampLadder.Ground(at), Quaternion.Euler(0, 180, 0), transform); // kameraya baksın
        box.name = title;
        foreach (Collider c in box.GetComponentsInChildren<Collider>()) c.enabled = false;
        Block(box, new Vector3(1, 2, 0.64f));
        return box;
    }

    void AddChest(GameObject box, GameObject content, Action found, float range = 1.5f, float height = 0.8f, Func<string> blocked = null)
    {
        bool open = false;
        spots.Add(new Spot { where = () => box ? box.transform.position : default, range = range, height = height, icon = plan.chestIcon, on = () => !open && box, act = () => { string why = blocked?.Invoke(); if (why != null) { Say(why); return; } open = true; StartCoroutine(Open(box, content, box.transform.position, found)); } });
    }

    GameObject EmptyChest(GameObject box)
    {
        GameObject now = Instantiate(plan.chestEmpty, box.transform.position, box.transform.rotation, box.transform.parent);
        foreach (Collider c in now.GetComponentsInChildren<Collider>()) c.enabled = false;
        if (box != hammerChest) Block(now, new Vector3(1, 2, 0.64f));
        return now;
    }

    IEnumerator Open(GameObject box, GameObject content, Vector3 at, Action found)
    {
        PlayerGathering.Effect(player.Plan ? player.Plan.dust : null, at + Vector3.up * 0.6f, 0.4f);
        Transform prize = Instantiate(content, transform).transform;
        foreach (Collider c in prize.GetComponentsInChildren<Collider>()) c.enabled = false;
        // Kapağı kapalı sandıktakinin duruşundan açık sandıktakine çevir
        GameObject now = EmptyChest(box);
        Transform lid = now.transform.Find("ChestHead"), shut = box.transform.Find("ChestHead");
        Vector3 lidFrom = shut.localPosition, lidTo = lid.localPosition;
        Quaternion turnFrom = shut.localRotation, turnTo = lid.localRotation;
        lid.localPosition = lidFrom;
        lid.localRotation = turnFrom;
        Destroy(box);
        for (float t = 0; t < 1.6f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, t / 0.5f), rise = Mathf.SmoothStep(0, 1, (t - 0.25f) / 0.7f);
            lid.localPosition = Vector3.Lerp(lidFrom, lidTo, k);
            lid.localRotation = Quaternion.Slerp(turnFrom, turnTo, k);
            prize.SetPositionAndRotation(at + Vector3.up * (0.3f + 1.1f * rise), Quaternion.Euler(0, t * 260, 25));
            prize.localScale = Vector3.one * 0.75f * rise;
            yield return null;
        }
        Vector3 from = prize.position;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f)
        {
            prize.position = Vector3.Lerp(from, player.transform.position + Vector3.up * 0.6f, t);
            prize.localScale = Vector3.one * Mathf.Lerp(0.75f, 0.2f, t);
            yield return null;
        }
        Destroy(prize.gameObject);
        found();
    }

    // ---- Meşaleler ----

    IEnumerator LightTorches()
    {
        foreach (GameObject f in fires)
        {
            f.SetActive(true);
            yield return new WaitForSeconds(0.3f);
        }
    }

    // ---- Kayalar ----

    void AddBoulder(Vector3 at)
    {
        var holder = new GameObject("RockLayered_Boulder");
        holder.SetActive(false); // Collectible çarpışma kutusunu Awake'te okur
        holder.transform.SetParent(transform);
        holder.transform.position = CampLadder.Ground(at);
        GameObject rock = Instantiate(plan.boulder, holder.transform);
        foreach (Collectible c in rock.GetComponentsInChildren<Collectible>()) DestroyImmediate(c);
        foreach (Collider c in rock.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
        rock.transform.localPosition = Vector3.zero;
        var b = new Bounds(holder.transform.position, Vector3.zero);
        foreach (MeshFilter f in rock.GetComponentsInChildren<MeshFilter>()) b.Encapsulate(new Bounds(f.transform.TransformPoint(f.sharedMesh.bounds.center), Vector3.Scale(f.sharedMesh.bounds.size, f.transform.lossyScale)));
        rock.transform.localScale *= 1.9f / Mathf.Max(b.size.x, b.size.z);
        var box = holder.AddComponent<BoxCollider>(); // yanından sızılmasın diye geçitten geniş
        box.center = Vector3.up;
        box.size = new Vector3(0.9f, 2, 2.6f);
        var rockToBreak = holder.AddComponent<Collectible>();
        rockToBreak.collectibleType = CollectibleType.Stone;
        rockToBreak.renewal = Renewal.OneTime;
        holder.SetActive(true);
    }

    // ---- Oyuncu ----

    /// <summary>Oyuncunun yanındaki en yakın iş. Eli doluyken yalnızca terazinin kefesine koyabilir.</summary>
    public bool Find(Vector3 from, CarryItem carried, out TradeSystem.Deal deal)
    {
        deal = new TradeSystem.Deal { distance = float.MaxValue };
        foreach (Spot s in spots)
        {
            if (carried ? s.takes == null || !s.takes(carried) : s.takes != null) continue;
            if (s.where != null) { s.at = s.where(); s.prompt = s.at + Vector3.up * 1.3f; }
            Vector3 d = s.at - from;
            if (Mathf.Abs(d.y) > s.height || !s.on()) continue;
            d.y = 0;
            if (d.magnitude <= s.range && d.magnitude < deal.distance)
                deal = new TradeSystem.Deal { at = s.prompt, icon = s.icon, distance = d.magnitude, act = s.act };
        }
        return deal.act != null;
    }

    void Update()
    {
        if (!ui) return;
        bool fixedBridge = !bridge || !bridge.IsBroken;
        done[0] |= bridge && player.Site == bridge || HasPickaxe;
        if (done[0] && !told) { told = true; Say("Köprü yıkılmış! Onarmak için kazma, testere ve çekiç bulmalısın."); StartCoroutine(guard.Show(plan.pickaxeChest, 2)); }
        done[1] = HasPickaxe;
        done[2] = HasSaw;
        if (fixedBridge && !HasHammer) OwnHammer(); // terazi yokken yazılmış kayıt
        done[3] = HasHammer;
        done[4] = fixedBridge;
        if (fixedBridge) for (int i = 0; i < done.Length; i++) done[i] = true;
        int now = Array.FindIndex(done, d => !d);
        if (now < 0) now = done.Length;
        // Aletlerin yolunu oyuncu kendisi bulur: yalnızca köprü işaretlenir
        bool marked = bridge && (now == 0 || now == 4);
        ui.Refresh(done, now, marked, marked ? bridge.Anchor(player.transform.position) - Vector3.up * 0.5f : default);
    }

    bool told;
}
