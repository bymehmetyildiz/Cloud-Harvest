using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Oyunu kendiliğinden kaydeder (arada bir, arka plana geçince ve çıkarken), açılışta kaldığı yerden sürdürür.
/// Tek kayıt vardır: persistentDataPath/save.json. Bir önceki hali save.json.bak olarak durur.
/// </summary>
public class SaveGame : MonoBehaviour
{
    const float Every = 10;

    /// <summary>Kayıt dosyası; boşsa ne okunur ne yazılır.</summary>
    public static string FilePath { get; set; }
    public static string DefaultPath => Path.Combine(Application.persistentDataPath, "save.json");
    /// <summary>Oyun kayıttan mı sürüyor?</summary>
    public static bool Resumed { get; private set; }

    /// <summary>Editörde kaydı kapatma ayarı; menü: Cloud Harvest/Save.</summary>
    public const string EditorOff = "CloudHarvest.SaveOff";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Resumed = false;
        FilePath = DefaultPath;
#if UNITY_EDITOR
        if (UnityEditor.EditorPrefs.GetBool(EditorOff)) FilePath = null;
#endif
    }

    PlayerGathering gathering;
    Player player;
    FallGuard guard;
    SaveData data;
    RepairSite[] sites;
    string written;
    float next;

    /// <summary>Kaydı okur, onarımları ve biten kaynakları geri getirir. Yapılar yıkıldıktan hemen sonra çağrılır.</summary>
    public static SaveGame Begin(PlayerGathering gathering)
    {
        var s = gathering.gameObject.AddComponent<SaveGame>();
        s.gathering = gathering;
        s.player = gathering.GetComponent<Player>();
        s.data = Read();
        Resumed = s.data != null;
        if (!Resumed) s.data = new SaveData();
        s.sites = FindObjectsByType<RepairSite>(FindObjectsSortMode.None);
        if (!Resumed) return s;

        foreach (RepairSite site in s.sites)
        {
            SaveData.Site saved = s.data.sites.Find(x => x.path == site.Plan.path);
            if (saved != null) { site.Restore(saved.repaired, saved.delivered); continue; }
            // Raylar bloklara bölünmeden önce yazılmış kayıt: biten hattın bütün blokları sağlamdır
            saved = site.Blocks > 1 ? s.data.sites.Find(x => x.path == site.Whole) : null;
            if (saved != null && saved.repaired) site.Restore(true, null);
        }
        var gone = new HashSet<string>(s.data.gone);
        if (gone.Count > 0)
            foreach (Collectible c in FindObjectsByType<Collectible>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (gone.Contains(c.SaveId)) c.gameObject.SetActive(false);
        Physics.SyncTransforms();
        return s;
    }

    /// <summary>Bütün sistemler kurulduktan sonra kalan her şeyi yerine koyar.</summary>
    public void Restore(FallGuard guard)
    {
        this.guard = guard;
        next = Time.time + Every;
        Collectible.Finished += OnFinished;
        if (!Resumed) { Track(true); return; }

        if (data.player.saved) guard.Restore(data.player);
        if (Camp.Instance && data.camp.saved) Camp.Instance.Restore(data.camp, i => Make(i.prefab, i.amount, Vector3.zero, 0));
        if (VillageElder.Instance && data.quest.saved) VillageElder.Instance.Restore(data.quest);
        if (TradeSystem.Instance && data.trade.saved) TradeSystem.Instance.Restore(data.trade);
        if (VillageJobs.Instance)
        {
            // Tarla işleri yokken yazılmış kayıt: seviye kadar tarla zaten ekiliydi
            bool farmed = !data.jobs.saved && data.trade.earned > 0;
            VillageJobs.Instance.Restore(data.jobs, data.weapon, data.needs, data.bread, data.wood, data.market, farmed ? TradeSystem.Instance.Level : 0);
        }
        // İskeletler yokken yazılmış kayıt: ormanda çalışılıyorsa ada temiz sayılır
        if (PlayerCombat.Instance) PlayerCombat.Instance.Restore(data.fight, !data.fight.saved && data.trade.earned > 0 && TradeSystem.Fixed("Forest_Island/Bridge_ToCentralIsland"));
        if (Mines.Instance) Mines.Instance.Restore(data.mines);
        if (Raids.Instance) Raids.Instance.Restore(data.raids);
        foreach (SaveData.Item i in data.ground)
        {
            CarryItem item = Make(i.prefab, i.amount, i.at, i.yaw);
            if (item) item.Offer(true);
        }
        if (!string.IsNullOrEmpty(data.player.carried))
            gathering.Lift(Make(data.player.carried, data.player.carriedAmount, player.transform.position, player.transform.eulerAngles.y));
        Track(true);
    }

    void OnDestroy() => Collectible.Finished -= OnFinished;

    void OnFinished(Collectible c) => data.gone.Add(c.SaveId);

    // ---- Eşyalar ----

    CarryItem Make(string prefab, int amount, Vector3 at, float yaw)
    {
        CarryItem found = Prefab(prefab);
        if (!found) { Debug.LogWarning($"Kayıttaki '{prefab}' eşyası artık yok, atlandı."); return null; }
        CarryItem item = Instantiate(found, at, Quaternion.Euler(0, yaw, 0));
        item.amount = Mathf.Max(1, amount);
        return item;
    }

    CarryItem Prefab(string title)
    {
        foreach (GatherSettings.Rule r in gathering.settings.rules)
        {
            if (r.item && r.item.name == title) return r.item;
            foreach (GatherSettings.Variant v in r.variants) if (v.item && v.item.name == title) return v.item;
        }
        JobBook jobs = VillageJobs.Instance ? VillageJobs.Instance.Book : null;
        if (jobs) foreach (CarryItem i in new[] { jobs.seedSack, jobs.waterBucket, jobs.scrap, jobs.bread.sack, jobs.market.hen, jobs.market.seed }) if (i && i.name == title) return i;
        if (jobs) foreach (JobBook.Piece p in jobs.wood.pieces) if (p.item && p.item.name == title) return p.item;
        if (jobs) foreach (JobBook.Order o in jobs.orders) if (o.product && o.product.name == title) return o.product;
        if (jobs) foreach (JobBook.Order o in jobs.orders) foreach (JobBook.Errand e in o.errands) if (e.product && e.product.name == title) return e.product;
        if (Mines.Instance) foreach (MineBook.Mine m in Mines.Instance.Book.mines) if (m.trophy && m.trophy.name == title) return m.trophy;
        if (VillageNeeds.Instance && (VillageNeeds.Instance.Book.vegetable.name == title || title == "Vegetable_Crate")) return VillageNeeds.Instance.Book.vegetable;
        if (TradeSystem.Instance)
            foreach (TradePlan.Line l in TradeSystem.Instance.Plan.lines) if (l.good && l.good.name == title) return l.good;
        return null;
    }

    public static string NameOf(CarryItem item) => item.name.Replace("(Clone)", "").Trim();

    // ---- Kaydetme ----

    /// <summary>Oyuncunun güvenle geri konabileceği son yer: trende, merdivende, asansörde ya da düşerken değişmez.</summary>
    void Track(bool now)
    {
        PlayerState s = player.stateMachine.currentState;
        bool standing = !guard.Over && !guard.Deep && !Mines.Inside && s != player.rideState && s != player.climbState && s != player.fallState && s != player.downState
            && player.controller.enabled && player.controller.isGrounded && !(Camp.Instance && Camp.Instance.Lift.Aboard);
        if (!standing && !(now && !data.player.saved)) return;
        data.player.saved = true;
        data.player.at = player.transform.position;
        data.player.yaw = player.transform.eulerAngles.y;
    }

    void LateUpdate()
    {
        if (!guard) return;
        Track(false);
        if (Time.time < next) return;
        next = Time.time + Every;
        Save();
    }

    void OnApplicationPause(bool paused) { if (paused) Save(); }
    void OnApplicationFocus(bool focused) { if (!focused) Save(); }
    void OnApplicationQuit() => Save();

    public void Save()
    {
        if (!guard || string.IsNullOrEmpty(FilePath)) return;
        Collect();
        string text = JsonUtility.ToJson(data, true);
        if (text == written) return;
        try { Write(text); written = text; }
        catch (Exception e) { Debug.LogWarning("Oyun kaydedilemedi: " + e.Message); }
    }

    /// <summary>Çalışmayan sistemlerin eski kaydına dokunmaz (ör. deneme için bulmacalar kapatıldıysa).</summary>
    void Collect()
    {
        data.version = SaveData.Current;
        data.player.carried = gathering.Carried ? NameOf(gathering.Carried) : "";
        data.player.carriedAmount = gathering.Carried ? gathering.Carried.amount : 0;
        guard.Store(data.player);
        foreach (RepairSite site in sites)
        {
            if (!site) continue;
            SaveData.Site s = data.sites.Find(x => x.path == site.Plan.path);
            if (s == null) data.sites.Add(s = new SaveData.Site { path = site.Plan.path });
            // Çekiçlenmekte olan malzeme verilmiş sayılır
            bool giving = player.stateMachine.currentState == player.hammeringState && player.hammeringState.Site == site;
            s.delivered = giving ? site.With(player.hammeringState.Type, player.hammeringState.Units) : site.With(default, 0);
            s.repaired = !site.IsBroken;
        }
        data.ground.Clear();
        foreach (CarryItem i in CarryItem.Loose)
        {
            Vector3 at = i.transform.position;
            if (!i.Ready) at.y = Mathf.Min(at.y, player.transform.position.y); // henüz elden yere iniyor
            data.ground.Add(new SaveData.Item { prefab = NameOf(i), amount = i.amount, at = at, yaw = i.transform.eulerAngles.y });
        }
        if (VillageElder.Instance) VillageElder.Instance.Store(data.quest);
        if (TradeSystem.Instance) TradeSystem.Instance.Store(data.trade);
        if (Camp.Instance) Camp.Instance.Store(data.camp);
        if (VillageJobs.Instance) VillageJobs.Instance.Store(data.jobs, data.weapon, data.needs, data.bread, data.wood, data.market);
        if (PlayerCombat.Instance) PlayerCombat.Instance.Store(data.fight);
        if (Mines.Instance) Mines.Instance.Store(data.mines);
        if (Raids.Instance) Raids.Instance.Store(data.raids);
    }

    // ---- Dosya ----

    static void Write(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        string fresh = FilePath + ".tmp";
        File.WriteAllText(fresh, text);
        // Yazma yarıda kesilse de elde hep sağlam bir kayıt kalır
        if (File.Exists(FilePath)) File.Replace(fresh, FilePath, FilePath + ".bak");
        else File.Move(fresh, FilePath);
    }

    static SaveData Read()
    {
        if (string.IsNullOrEmpty(FilePath)) return null;
        foreach (string file in new[] { FilePath, FilePath + ".bak" })
        {
            if (!File.Exists(file)) continue;
            try
            {
                // Taretli kayıt: taretlerin yerini korucular aldı
                string text = File.ReadAllText(file).Replace("Turrets/Turret_", "Rangers/Post_").Replace("\"turret\"", "\"ranger\"");
                var d = JsonUtility.FromJson<SaveData>(text);
                if (d != null && d.version > 0) return d;
            }
            catch (Exception e) { Debug.LogWarning($"Kayıt okunamadı ({file}): {e.Message}"); }
            try { File.Copy(file, file + ".bozuk", true); } catch (IOException) { }
        }
        return null;
    }
}
