using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyuncunun dövüşü: silahı varken durunca en yakın düşmana kendi ateş eder, yürürken ateş etmez.
/// Can yalnızca dövüşte görünür ve sonra kendiliğinden dolar. Ayarlar Assets/Resources/CombatBook.
/// </summary>
public class PlayerCombat : MonoBehaviour
{
    public static PlayerCombat Instance { get; private set; }

    public CombatBook Book { get; private set; }
    public bool Armed { get; private set; }
    /// <summary>Tüfeği var; düğmeyle arbaletle değiştirilir.</summary>
    public bool HasShotgun { get; private set; }
    /// <summary>Şu an tüfeği kullanıyor.</summary>
    public bool Shotgun { get; private set; }
    public bool Down { get; private set; }
    public int Health { get; private set; }
    public int Full => Book.health + (Mines.Instance ? Mines.Instance.Hearts : 0);
    /// <summary>Kovalayan bir düşman var; bu sırada toplama düğmeleri çıkmaz.</summary>
    public bool Threat { get; private set; }
    public Skeleton Target { get; private set; }

    Player player;
    PlayerGathering gathering;
    FallGuard guard;
    GameObject crossbow, shotgun;
    GameObject weapon => Shotgun ? shotgun : crossbow;
    Transform hand, back, arm, forearm, wrist, palm, head, chest;
    float chestHeight, kick, raised; // kick: geri tepme, 1'den 0'a; raised: 0 silah inik, 1 nişanda
    float stowed = 1; // 0: elde, 1: sırtta
    bool Holding => Time.time < drawn && !gathering.Carried && Free && !Down;
    float Range => Shotgun ? Book.blastRange : Book.range;
    Transform spine;
    Vector3 muzzle;
    GameObject swap;
    Image swapIcon;
    float nextShot, safeUntil, nextHeal, drawn;
    HealthBar bar;
    Image flash;
    readonly Dictionary<Skeleton, HealthBar> bars = new Dictionary<Skeleton, HealthBar>();
    readonly List<string> fallen = new List<string>();
    string warned;

    public static void Begin(PlayerGathering gathering, FallGuard guard)
    {
        CombatBook book = Resources.Load<CombatBook>("CombatBook");
        if (!book) return;
        var c = gathering.gameObject.AddComponent<PlayerCombat>();
        c.Book = book;
        c.gathering = gathering;
        c.guard = guard;
        c.player = gathering.GetComponent<Player>();
        c.Health = book.health;
        Animator body = c.player.animator;
        c.spine = body.GetBoneTransform(HumanBodyBones.Spine);
        c.head = body.GetBoneTransform(HumanBodyBones.Head);
        c.chest = body.GetBoneTransform(HumanBodyBones.Chest) ?? c.spine;
        c.chestHeight = c.transform.InverseTransformPoint(c.chest.position).y;
        // Sırttaki yer: karakter dik dururken ölçülür, sonra gövdeyle birlikte oynar
        c.back = new GameObject("Weapon Back").transform;
        c.back.SetParent(c.chest);
        c.back.SetPositionAndRotation(c.transform.position, c.transform.rotation);
        foreach (Transform t in c.player.animator.GetComponentsInChildren<Transform>())
            if (t.name == "handslot.r")
            {
                c.hand = t;
                c.palm = t.parent;
                c.wrist = c.palm.parent;
                c.forearm = c.wrist.parent;
                c.arm = c.forearm.parent;
                c.crossbow = Held(book.weapon, book.weaponScale, t);
                c.shotgun = Held(book.shotgun, book.shotgunScale, t);
            }
        if (Skeleton.All.Count == 0) // sahnede yoksa CombatBook'taki yerlerde
            foreach (Vector4 p in book.places) Instantiate(book.kinds[(int)p.w], new Vector3(p.x, p.y, p.z), Quaternion.Euler(0, p.x * 50, 0));
        // Bırakma düğmesinin yerinde: elde eşya varken o, yoksa bu görünür
        RectTransform s = GatherUI.Box("Weapon Swap", gathering.UI.transform, new Vector2(140, 140));
        s.SetAsFirstSibling();
        s.anchorMin = s.anchorMax = new Vector2(1, 0);
        s.anchoredPosition = new Vector2(-150, 150);
        c.swapIcon = GatherUI.RoundButton(s, gathering.settings, book.weaponIcon, () => c.Use(!c.Shotgun));
        c.swap = s.gameObject;
        c.swap.SetActive(false);
        c.bar = HealthBar.Create(gathering.UI, gathering.settings, "Player Health", new Vector2(150, 24), new Color(0.45f, 0.85f, 0.35f));
        RectTransform f = GatherUI.Box("Hurt", gathering.UI.transform, Vector2.zero);
        f.SetAsFirstSibling();
        f.anchorMin = Vector2.zero;
        f.anchorMax = Vector2.one;
        c.flash = GatherUI.Paint(f, null, Color.clear);
        c.flash.raycastTarget = false;
        Skeleton.Fallen += c.OnFallen;
        Instance = c;
    }

    void OnDestroy()
    {
        Skeleton.Fallen -= OnFallen;
        if (Instance == this) Instance = null;
    }

    static GameObject Held(GameObject prefab, float size, Transform hand)
    {
        GameObject g = Instantiate(prefab, hand);
        g.transform.localScale = Vector3.one * size;
        g.SetActive(false);
        return g;
    }

    public void Arm() => Armed = true;

    public void ArmShotgun()
    {
        Armed = HasShotgun = true;
        Use(true);
    }

    /// <summary>Silahı değiştirir; yenisini sırtından eline alır.</summary>
    void Use(bool second)
    {
        if (Shotgun != second) stowed = 1;
        weapon.SetActive(false);
        Shotgun = second;
        swapIcon.sprite = second ? Book.shotgunIcon : Book.weaponIcon;
        nextShot = Mathf.Max(nextShot, Time.time + 0.25f);
        drawn = Time.time + Book.holdTime;
    }

    /// <summary>Adada yenilen iskelet sayısı.</summary>
    public int Beaten(string island) => fallen.FindAll(f => f.StartsWith(island + "@")).Count;

    // ---- Kayıt ----

    public void Store(SaveData.FightPart d)
    {
        d.saved = true;
        d.armed = Armed;
        d.shotgun = HasShotgun;
        d.second = Shotgun;
        d.fallen = new List<string>(fallen);
    }

    /// <summary>before: dövüş yokken yazılmış kayıtta orman zaten açık ve işliyordu.</summary>
    public void Restore(SaveData.FightPart d, bool before)
    {
        Armed = d.saved && d.armed;
        HasShotgun = d.saved && d.shotgun;
        if (HasShotgun) { Use(d.second); drawn = 0; }
        foreach (Skeleton s in Skeleton.All.ToArray())
        {
            string key = s.island + "@" + s.Key;
            if (!before && !d.fallen.Contains(key)) continue;
            fallen.Add(key);
            s.gameObject.SetActive(false);
        }
    }

    // ---- Dövüş ----

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    bool Free => player.stateMachine.currentState == player.idleState || player.stateMachine.currentState == player.moveState;

    void Update()
    {
        Target = null;
        Threat = false;
        float best = Range;
        foreach (Skeleton s in Skeleton.All)
        {
            float d = Flat(s.transform.position - transform.position).magnitude;
            if (s.Awake && (d < 8 || s is MineBoss)) Threat = true;
            if (Armed && s.Awake && d < best) { best = d; Target = s; }
        }
        if (Down || guard.Over) Target = null;
        Warn();

        bool aiming = Target && Free && !player.IsMoving();
        if (aiming && gathering.Carried) gathering.Drop(); // elleri dolu ateş edemez
        player.AimAt = aiming ? Target.transform.position : (Vector3?)null;
        if (Target && Free && !gathering.Carried) drawn = Time.time + Book.holdTime;
        else if (gathering.Carried || !Free) drawn = 0; // kaynak toplarken, taşırken sırta asılır ve orada kalır
        weapon.SetActive(Armed);
        if (aiming && stowed < 0.3f && raised > 0.8f && Time.time >= nextShot && Vector3.Angle(transform.forward, Flat(Target.transform.position - transform.position)) < (Shotgun ? 15 : 35))
        {
            nextShot = Time.time + (Shotgun ? Book.blastEvery : Book.shootEvery) * (VillageNeeds.Suffers(NeedBook.Effect.Forge) ? 1.5f : 1); // bakımsız silah
            kick = 1;
            if (Shotgun) StartCoroutine(Fire(Target));
            else
            {
                StartCoroutine(Fly(Target, 0));
                if (Mines.Instance && Mines.Instance.Arrows > 1) StartCoroutine(Fly(Second() ?? Target, 0.09f));
            }
        }

        if (!Threat && !Down && Health < Full && Time.time > safeUntil - Book.safeTime + Book.healAfter && Time.time >= nextHeal)
        {
            nextHeal = Time.time + Book.healEvery;
            Health++;
        }
        flash.color = Color.Lerp(flash.color, Color.clear, Time.deltaTime * 6);
        bool talking = VillageJobs.Instance && VillageJobs.Instance.Talking || VillageElder.Instance && VillageElder.Instance.Talking || TradeSystem.Instance && TradeSystem.Instance.UI.Open;
        swap.SetActive(HasShotgun && !gathering.Carried && !Down && !guard.Over && !talking);
    }

    void LateUpdate()
    {
        if (Armed) Hold();
        if (!Down && (Threat || Health < Full)) bar.Show(gathering.UI, transform.position + Vector3.up * 1.65f, Health / (float)Full);
        else bar.Hide();
        foreach (Skeleton s in Skeleton.All)
        {
            bool show = s.Awake && !(s is MineBoss) && (s.Health < s.health || s == Target);
            if (!bars.TryGetValue(s, out HealthBar b))
            {
                if (!show) continue;
                bars[s] = b = HealthBar.Create(gathering.UI, gathering.settings, "Skeleton Health", new Vector2(110, 20), new Color(0.95f, 0.35f, 0.25f));
            }
            if (show) b.Show(gathering.UI, s.Head, s.Health / (float)s.health); else b.Hide();
        }
    }

    /// <summary>Dururken kolunu öne uzatıp nişan alır, yürürken silahı indirir; boştayken sırta asar.</summary>
    void Hold()
    {
        stowed = Mathf.MoveTowards(stowed, Holding ? 0 : 1, Time.deltaTime / 0.3f);
        kick = Mathf.MoveTowards(kick, 0, Time.deltaTime / 0.22f);
        raised = Mathf.MoveTowards(raised, Holding && !player.IsMoving() ? 1 : 0, Time.deltaTime / 0.14f);
        float k = Mathf.SmoothStep(0, 1, stowed), up = Mathf.SmoothStep(0, 1, raised), push = kick * kick;
        // Nişanda sağ omuz öne gelir, yüz hedefte kalır
        Turn(spine, Book.aimTwist * up * (1 - k));
        Turn(head, -Book.aimTwist * up * (1 - k));

        // Elin yeri gövdeyle birlikte iner kalkar; atışta geri teper. Yürürken kol biraz da kendi sallanır
        Vector3 place = Vector3.Lerp(Book.carryHand, Book.aimHand, up) + Vector3.back * push * (Shotgun ? 0.09f : 0.04f);
        place.y += transform.InverseTransformPoint(chest.position).y - chestHeight;
        Quaternion ahead = transform.rotation * Quaternion.Euler(push * (Shotgun ? -16 : -7) + Book.carryTilt * (1 - up), 0, 0) * Quaternion.Euler(Shotgun ? Book.shotgunRotation : Book.weaponRotation);
        Reach(transform.TransformPoint(place), Mathf.Lerp(0.6f, 1, up) * (1 - k));
        Vector3 held = hand.position - ahead * (Shotgun ? Book.shotgunGrip : Book.weaponGrip); // kabza hep avuçta

        Vector3 at = back.TransformPoint(Shotgun ? Book.shotgunBack : Book.weaponBack);
        Quaternion hung = back.rotation * Quaternion.Euler(Shotgun ? Book.shotgunBackTurn : Book.weaponBackTurn);
        weapon.transform.SetPositionAndRotation(Vector3.Lerp(held, at, k) + Vector3.up * 0.25f * Mathf.Sin(k * Mathf.PI), Quaternion.Slerp(ahead, hung, k));
        muzzle = weapon.transform.TransformPoint(Shotgun ? Book.muzzle : Book.weaponMuzzle);
    }

    /// <summary>Sağ kolu omuzdan ve dirsekten bükerek avucu verilen noktaya götürür.</summary>
    void Reach(Vector3 grip, float weight)
    {
        if (weight <= 0) return;
        Quaternion upper = arm.localRotation, lower = forearm.localRotation, w = wrist.localRotation, h = palm.localRotation;
        wrist.localRotation = palm.localRotation = Quaternion.identity; // bilek düz
        Vector3 shoulder = arm.position, side = transform.right;
        float a = (forearm.position - shoulder).magnitude, b = (hand.position - forearm.position).magnitude;
        Vector3 to = grip - shoulder;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.002f);
        to.Normalize();
        // Dirsek arkada ve biraz dışarıda kalır
        Vector3 bend = Vector3.ProjectOnPlane(-transform.forward + side * 0.5f - Vector3.up * 0.3f, to).normalized;
        float along = (a * a - b * b + d * d) / (2 * d);
        Vector3 elbow = shoulder + to * along + bend * Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
        arm.rotation = Along(elbow - shoulder, side);
        forearm.rotation = Along(shoulder + to * d - elbow, side);
        // Avuç kemiğin biraz yanında durur; kalan küçük sapma tam kapatılır
        forearm.rotation = Quaternion.FromToRotation(hand.position - forearm.position, shoulder + to * d - forearm.position) * forearm.rotation;
        arm.localRotation = Quaternion.Slerp(upper, arm.localRotation, weight);
        forearm.localRotation = Quaternion.Slerp(lower, forearm.localRotation, weight);
        wrist.localRotation = Quaternion.Slerp(w, Quaternion.identity, weight);
        palm.localRotation = Quaternion.Slerp(h, Quaternion.identity, weight);
    }

    /// <summary>Kol kemikleri y boyunca uzanır, z'leri elin dışına bakar.</summary>
    static Quaternion Along(Vector3 bone, Vector3 outside) => Quaternion.LookRotation(Vector3.ProjectOnPlane(outside, bone), bone);

    static void Turn(Transform bone, float angle) => bone.rotation = Quaternion.AngleAxis(angle, Vector3.up) * bone.rotation;

    /// <summary>Adaya her ayak basışta bir kez uyarır.</summary>
    void Warn()
    {
        string here = null;
        foreach (Skeleton s in Skeleton.All) if (s.Alive && !s.Summoned && Skeleton.OnLand(s.island, transform.position)) { here = s.island; break; }
        if (here == warned) return;
        warned = here;
        if (here != null && TradeSystem.Instance)
            TradeSystem.Instance.UI.Toast(Armed ? "İskeletler! Yürürken ateş edemezsin,\nkaç ve durunca vur." : "Burada iskeletler var!\nSilahsız dövüşemezsin.");
    }

    /// <summary>İkinci okun hedefi: menzildeki öteki en yakın düşman.</summary>
    Skeleton Second()
    {
        Skeleton found = null;
        float best = Range;
        foreach (Skeleton s in Skeleton.All)
        {
            float d = Flat(s.transform.position - transform.position).magnitude;
            if (s != Target && s.Awake && d < best) { best = d; found = s; }
        }
        return found;
    }

    IEnumerator Fly(Skeleton at, float late)
    {
        yield return new WaitForSeconds(0.06f + late);
        Transform arrow = Instantiate(Book.arrow, muzzle, transform.rotation).transform;
        Vector3 goal = at ? at.Chest : arrow.position + transform.forward * Book.range;
        while (true)
        {
            if (at && at.Alive) goal = at.Chest;
            Vector3 d = goal - arrow.position;
            float step = Book.arrowSpeed * Time.deltaTime;
            if (d.magnitude <= step) break;
            arrow.SetPositionAndRotation(arrow.position + d.normalized * step, Quaternion.LookRotation(d));
            yield return null;
        }
        Destroy(arrow.gameObject);
        if (!at || !at.Alive) yield break;
        PlayerGathering.Effect(Book.hitEffect, goal, Book.hitScale);
        at.Hurt(Book.damage + (Mines.Instance ? Mines.Instance.Power : 0), transform.position);
    }

    /// <summary>Tüfek: birkaç mermi yan yana hedefe düz gider, yollarında kim varsa vurur ve savurur.</summary>
    IEnumerator Fire(Skeleton at)
    {
        yield return new WaitForSeconds(0.06f);
        Vector3 from = muzzle, ahead = transform.forward, way = ahead;
        if (at)
        {
            Vector3 to = Flat(at.transform.position - transform.position);
            if (to.magnitude > 0.1f) way = ahead = to.normalized;
            if (Vector3.Dot(at.Chest - from, ahead) > 0.6f) way = (at.Chest - from).normalized;
        }
        Quaternion turn = Quaternion.LookRotation(way);
        PlayerGathering.Effect(Book.blastEffect, from, Book.blastScale, turn);
        for (int i = 0; i < Book.pellets; i++)
        {
            float side = Book.pellets > 1 ? Mathf.Lerp(-1, 1, i / (Book.pellets - 1f)) : 0;
            Vector3 start = from + turn * new Vector3(side * 0.1f, i % 2 * 0.09f - 0.045f, 0);
            StartCoroutine(Straight(start, turn * Quaternion.Euler(0, side * Book.blastAngle / 2, 0) * Vector3.forward, i * 2 % Book.pellets * 0.022f));
        }
        int damage = Book.blastDamage + (Mines.Instance ? Mines.Instance.Power * 2 : 0);
        foreach (Skeleton s in Skeleton.All.ToArray())
        {
            if (!s || !s.Alive || !s.Awake) continue;
            Vector3 to = Flat(s.transform.position - transform.position);
            float along = Vector3.Dot(to, ahead);
            if (to.magnitude > Book.blastRange + 0.3f || to.magnitude > 0.6f && (along < 0 || (to - ahead * along).magnitude > Book.blastWidth / 2)) continue;
            StartCoroutine(Land(s, damage, to.magnitude / Book.pelletSpeed));
        }
    }

    /// <summary>Darbe, mermi hedefe varınca iner.</summary>
    IEnumerator Land(Skeleton s, int damage, float flight)
    {
        yield return new WaitForSeconds(flight);
        if (!s || !s.Alive) yield break;
        PlayerGathering.Effect(Book.hitEffect, s.Chest, Book.hitScale);
        s.Hurt(damage, transform.position, Book.blastPush);
    }

    IEnumerator Straight(Vector3 from, Vector3 way, float late)
    {
        yield return new WaitForSeconds(late);
        Transform p = Instantiate(Book.pellet, from, Quaternion.LookRotation(way)).transform;
        for (float gone = 0; gone < Book.blastRange; gone += Book.pelletSpeed * Time.deltaTime)
        {
            p.position = from + way * gone;
            yield return null;
        }
        // Mermi söner, izi kısa bir an daha kalır
        foreach (LineRenderer l in p.GetComponentsInChildren<LineRenderer>()) l.enabled = false;
        Destroy(p.gameObject, 0.25f);
    }

    void OnFallen(Skeleton s)
    {
        if (!s.Summoned) fallen.Add(s.island + "@" + s.Key);
        if (bars.TryGetValue(s, out HealthBar b)) { Destroy(b.gameObject); bars.Remove(s); }
        TradeSystem trade = TradeSystem.Instance;
        if (!trade) return;
        if (s.coins > 0) trade.Reward(s.coins, s.Head);
        if (!s.Summoned && Skeleton.Safe(s.island)) trade.UI.Toast("Ada iskeletlerden temizlendi!");
    }

    public void Hurt(int amount, Vector3 from)
    {
        PlayerState state = player.stateMachine.currentState;
        if (Down || guard.Over || Time.time < safeUntil || state == player.rideState || state == player.fallState) return;
        safeUntil = Time.time + Book.safeTime;
        Health -= amount;
        flash.color = new Color(0.9f, 0.1f, 0.05f, 0.32f);
        PlayerGathering.Effect(Book.hitEffect, transform.position + Vector3.up * 0.7f, Book.hitScale);
        if (Health > 0) { if (!Free) player.stateMachine.ChangeState(player.idleState); return; }
        Health = 0;
        Down = true;
        if (gathering.Carried) gathering.Drop();
        player.stateMachine.ChangeState(player.downState);
        if (Mines.Inside)
        {
            guard.Lose("Yenildin", "Maden bu kez ağır bastı.\nGirişte kendine gelip yeniden deneyebilirsin.", Rise, Mines.Instance.Door);
            return;
        }
        guard.Lose("Yenildin", (Armed ? "İskeletler bu kez üstün geldi.\n" : "Silahın olmadan iskeletlerle başa çıkamazsın.\n") + "Yaptıkların duruyor, adanın başından devam edebilirsin.", Rise);
    }

    void Rise()
    {
        Down = false;
        Mines.Instance?.Leave();
        Health = Full;
        safeUntil = Time.time + 1.5f;
        foreach (Skeleton s in Skeleton.All) s.Return();
    }
}
