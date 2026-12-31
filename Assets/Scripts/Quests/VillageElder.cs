using System.Collections;
using UnityEngine;

/// <summary>Köyün yaşlısı: görev verir, getirilen malzemeyi alır, yaklaşan oyuncuya döner. Asası hep dik durur.</summary>
[RequireComponent(typeof(Animator))]
public class VillageElder : MonoBehaviour
{
    public string title = "Köyün Yaşlısı";
    [Tooltip("Bu kadar yaklaşınca konuşma butonu çıkar (m).")]
    public float range = 1.9f;

    public static VillageElder Instance { get; private set; }

    const float GripHeight = 0.8f, StaffFoot = 0.63f; // asanın ucu tutma noktasının bu kadar altında

    static readonly int Idle = Animator.StringToHash("Idle"), Look = Animator.StringToHash("LookAround"),
        Wave = Animator.StringToHash("Wave"), Talk = Animator.StringToHash("Talk"), Cheer = Animator.StringToHash("Cheer");

    QuestBook book;
    PlayerGathering player;
    QuestUI ui;
    Animator animator;
    Transform elbow, hand, slot;
    Vector3 fingers, slotHome;
    Quaternion slotTurn;
    Quaternion home;
    int index, given, page;
    bool accepted, thanking, greeted;
    float idleAt = -1, nextLook = 6, gaze;

    QuestBook.Quest Current => index < book.quests.Length ? book.quests[index] : null;
    bool Done => Current != null && Progress >= Current.amount;
    public Sprite TalkIcon => book.talkIcon;
    /// <summary>Konuşma açıkken buton gizlenir.</summary>
    public bool Talking => ui && ui.Open;

    int Progress
    {
        get
        {
            if (Current.goal == QuestBook.Goal.Bring) return given;
            if (Current.goal == QuestBook.Goal.Farm) return VillageJobs.Instance ? Mathf.Min(VillageJobs.Instance.Grown, Current.amount) : Current.amount;
            if (Current.goal == QuestBook.Goal.Weapon) return !PlayerCombat.Instance || PlayerCombat.Instance.Armed ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Fight) return Skeleton.Safe(Current.sitePath) ? Current.amount : Mathf.Min(PlayerCombat.Instance.Beaten(Current.sitePath), Current.amount - 1);
            if (Current.goal == QuestBook.Goal.Need) return VillageNeeds.Instance ? Mathf.Min(VillageNeeds.Instance.Met, Current.amount) : Current.amount;
            if (Current.goal == QuestBook.Goal.Garden) return VillageNeeds.Instance ? Mathf.Min(VillageNeeds.Instance.Tended, Current.amount) : Current.amount;
            if (Current.goal == QuestBook.Goal.Hire) return VillageHelpers.Instance ? Mathf.Min(VillageHelpers.Instance.Hired, Current.amount) : Current.amount;
            if (Current.goal == QuestBook.Goal.Mine) return Mines.Instance ? Mathf.Min(Mines.Instance.Cleared(Current.sitePath), Current.amount) : Current.amount;
            if (Current.goal == QuestBook.Goal.Wrench) return VillageJobs.Has(JobBook.Gift.Wrench) ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Shotgun) return VillageJobs.Has(JobBook.Gift.Shotgun) ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Ranger) return Mathf.Min(RangerPost.Count, Current.amount);
            if (Current.goal == QuestBook.Goal.Bread) return !VillageJobs.Instance || !VillageJobs.Instance.Bread || VillageJobs.Instance.Bread.Done ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Table) return !VillageJobs.Instance || !VillageJobs.Instance.Wood || VillageJobs.Instance.Wood.Done ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Saw) return !VillageJobs.Instance || !VillageJobs.Instance.Wood || VillageJobs.Instance.Wood.Mended ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Stalls) return !VillageJobs.Instance || !VillageJobs.Instance.Market || VillageJobs.Instance.Market.Done ? Current.amount : 0;
            if (Current.goal == QuestBook.Goal.Train)
            {
                TradeLine line = TradeSystem.Instance ? TradeSystem.Instance.lines.Find(l => l.Plan.route == Current.sitePath) : null;
                return !line || line.Train ? Current.amount : 0;
            }
            if (Current.goal == QuestBook.Goal.Clear) return Mathf.Max(0, Current.amount - Left(Current.sitePath));
            GameObject site = RepairPlan.Find(Current.sitePath);
            if (!site) return 0;
            return RepairPlan.IsBroken(site) ? 0 : Current.amount;
        }
    }

    /// <summary>Yaşlı bu yapının tamirini istedi mi, ya da isteme sırası geldi mi?</summary>
    public static bool Reached(string site)
    {
        if (!Instance) return false;
        int at = System.Array.FindIndex(Instance.book.quests, q => q.goal == QuestBook.Goal.Repair && q.sitePath == site);
        return at >= 0 && Instance.index >= at;
    }

    static int Left(string path)
    {
        GameObject root = GameObject.Find("/" + path);
        return root ? root.GetComponentsInChildren<Collectible>().Length : 0;
    }

    /// <summary>Yaşlıyı hazırlar; sahnede yoksa QuestBook'taki yere koyar.</summary>
    public static void Begin(PlayerGathering player, GatherSettings look)
    {
        QuestBook book = Resources.Load<QuestBook>("QuestBook");
        if (!book) return;
        VillageElder elder = FindFirstObjectByType<VillageElder>();
        if (!elder && book.elder) elder = Instantiate(book.elder, book.position, Quaternion.Euler(0, book.yaw, 0));
        if (!elder) return;
        elder.book = book;
        elder.player = player;
        elder.ui = QuestUI.Create(player.UI, look, elder.title, elder.Next);
        Instance = elder;
    }

    public void Store(SaveData.QuestPart d)
    {
        // Teşekkür konuşması açıkken görev bitmiştir
        int at = back >= 0 ? back : thanking ? index + 1 : index;
        d.saved = true;
        d.index = at;
        d.title = at < book.quests.Length ? book.quests[at].title : "";
        d.given = thanking ? 0 : given;
        d.accepted = accepted && !thanking;
    }

    /// <summary>Görev kitabı sonradan değişse de aynı görevi başlığından bulur.</summary>
    public void Restore(SaveData.QuestPart d)
    {
        int found = System.Array.FindIndex(book.quests, q => q.title == d.title);
        index = found >= 0 ? found : Mathf.Clamp(d.index, 0, book.quests.Length);
        given = d.given;
        accepted = d.accepted && index < book.quests.Length;
        greeted = true;
        Recall();
    }

    /// <summary>Asıl sıradaki görev; geride kalan bir tamir yoksa -1.</summary>
    int back = -1;

    /// <summary>Görevlerin sırası değiştiyse atlanmış tamirleri önce ister, bitince kaldığı yere döner.</summary>
    void Recall()
    {
        int from = back >= 0 ? back : index;
        int left = System.Array.FindIndex(book.quests, 0, from, q => q.goal == QuestBook.Goal.Repair && RepairPlan.Find(q.sitePath) is GameObject site && site && RepairPlan.IsBroken(site));
        if (left < 0 && back < 0) return;
        back = left < 0 ? -1 : from;
        index = left < 0 ? from : left;
        accepted = false;
        given = 0;
    }

    void Advance()
    {
        thanking = accepted = false;
        index++;
        given = 0;
        if (back >= 0) Recall();
    }

    void Awake()
    {
        animator = GetComponent<Animator>();
        home = transform.rotation;
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        foreach (Transform t in hand.GetComponentsInChildren<Transform>()) if (t.name == "handslot.r") slot = t;
        // İlk karede model T duruşunda: avucun parmak yönü buradan okunur
        fingers = Quaternion.Inverse(slot.rotation) * (hand.position - elbow.position);
        fingers.y = 0;
        slotHome = slot.localPosition;
        slotTurn = slot.localRotation;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public bool InReach(Vector3 from) => Distance(from) <= range;

    public float Distance(Vector3 from)
    {
        Vector3 d = transform.position - from;
        d.y = 0;
        return d.magnitude;
    }

    public Vector3 Head => transform.position + Vector3.up * 3.1f * transform.lossyScale.y;

    // ---- Konuşma ----

    /// <summary>Oyuncu butona bastı.</summary>
    public void Speak()
    {
        page = 0;
        if (Current == null) { Say(book.allDone, Wave); return; }
        if (Done) { Thank(); return; }
        Say(Current.ask[0], Talk);
    }

    void Thank()
    {
        thanking = true;
        if (VillageNeeds.Instance) VillageNeeds.Instance.Please(2);
        Say(Current.thanks, Cheer);
    }

    /// <summary>Konuşma kutusuna dokunuldu: sonraki sayfa, sonraki görev ya da kapat.</summary>
    void Next()
    {
        if (thanking)
        {
            Advance();
            Speak();
            return;
        }
        if (Current != null && ++page < Current.ask.Length) { Say(Current.ask[page], Talk); return; }
        if (Current != null) accepted = true;
        ui.Close();
    }

    void Say(string text, int gesture)
    {
        greeted = true;
        ui.Say(text);
        Play(gesture, gesture == Cheer ? 1.6f : gesture == Wave ? 2.1f : 1.2f);
    }

    public bool Wants(CollectibleType type) => accepted && Current != null && Current.goal == QuestBook.Goal.Bring && Current.item == type && !Done;

    /// <summary>Elindeki malzemeyi alır.</summary>
    public void Receive(CarryItem item)
    {
        given += item.units;
        StartCoroutine(Take(item));
        if (Done) { page = 0; Thank(); } else Play(Talk, 1.2f);
    }

    IEnumerator Take(CarryItem item)
    {
        Vector3 from = item.transform.position;
        for (float k = 0; k < 1; k += Time.deltaTime / 0.35f)
        {
            Vector3 to = transform.position + Vector3.up * 0.6f + transform.forward * 0.3f;
            item.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * 0.3f * Mathf.Sin(k * Mathf.PI);
            item.transform.localScale = Vector3.one * Mathf.Lerp(1, 0.2f, k);
            yield return null;
        }
        Destroy(item.gameObject);
    }

    // ---- Hareket ----

    void Play(int state, float seconds)
    {
        animator.CrossFadeInFixedTime(state, 0.2f, 0, 0);
        idleAt = Time.time + seconds;
    }

    void Update()
    {
        if (!player) return;
        Vector3 at = player.transform.position;
        float away = Distance(at);
        if (ui.Open && away > range + 1.2f)
        {
            if (thanking) Advance();
            ui.Close();
        }

        if (idleAt > 0 && Time.time >= idleAt)
        {
            idleAt = -1;
            nextLook = Time.time + Random.Range(6f, 12f);
            animator.CrossFadeInFixedTime(Idle, 0.25f);
        }
        if (idleAt < 0 && !greeted && away < 5) { greeted = true; Play(Wave, 2.1f); } // ilk karşılaşmada el sallar
        if (away > 9) greeted = false;
        if (idleAt < 0 && Time.time >= nextLook) Play(Look, 2.1f);

        bool near = away < 5;
        Vector3 to = at - transform.position;
        to.y = 0;
        Quaternion want = near && to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : home;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, Time.deltaTime * 150 * Mathf.Clamp01(Quaternion.Angle(transform.rotation, want) / 30));
        gaze = Mathf.MoveTowards(gaze, near ? 0.7f : 0, Time.deltaTime * 2);

        bool prompt = InReach(at) && !Talking;
        string mark = Talking || prompt || Current == null ? null : Done ? "?" : accepted ? null : "!";
        ui.Mark(mark, Head);
        ui.Track(accepted && Current != null ? Current.title : null, accepted && Current != null ? Progress : 0, Current?.amount ?? 0);
    }

    void OnAnimatorIK(int layer)
    {
        if (player)
        {
            animator.SetLookAtWeight(gaze, 0.1f, 0.9f, 0, 0.6f);
            animator.SetLookAtPosition(player.transform.position + Vector3.up * 0.8f);
        }
        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1);
        animator.SetIKPosition(AvatarIKGoal.RightHand, transform.TransformPoint(0.5f, GripHeight, 0.24f));
        animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 1);
        animator.SetIKHintPosition(AvatarIKHint.RightElbow, transform.TransformPoint(0.75f, 0.7f, -0.2f));
    }

    // Asa dik dursun, ucu yere değsin; el bileği asaya göre döner
    void LateUpdate()
    {
        Vector3 dir = hand.position - elbow.position;
        dir.y = 0;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        Quaternion upright = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fingers, Vector3.up));
        slot.localPosition = slotHome;
        hand.rotation = upright * Quaternion.Inverse(slotTurn);
        slot.localRotation = slotTurn;
        Vector3 p = slot.position;
        p.y = transform.position.y + StaffFoot * transform.lossyScale.y;
        slot.position = p;
    }

}
