using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pazarın sebzesi: pazarcı mal ister, bahçıvan tohum, çiftçi de tohum için kaçan tavuklarını ve kargalardan kurtulmayı ister.
/// Tohum gelince bahçıvan ikinci parsele karpuz, bal kabağı ve havuç eker; hasat kasasını oyuncu pazarcıya götürür.
/// İlk kasadan sonra bu iş böyle sürüp gider. Metinler ve yerler Assets/Resources/JobBook içindeki "market" bölümündedir.
/// </summary>
public class MarketJob : MonoBehaviour
{
    public enum Stage { Ask, Gardener, Hens, Crows, Seed, Grow, Done }

    public Stage Now { get; private set; }
    /// <summary>İlk kasa tezgâha ulaştı; pazarcı bundan sonra düzenli mal ister.</summary>
    public bool Done => Now == Stage.Done;
    /// <summary>Bahçıvanın elinde sebze tohumu var.</summary>
    public bool Planted => Now >= Stage.Grow;
    public int Home { get; private set; }
    public int Chased { get; private set; }

    /// <summary>Kümeste gezen tavukların uzaklaşabildiği yer.</summary>
    const float Yard = 1.6f, CoopRange = 1.7f;

    JobBook.Market book;
    VillageJobs jobs;
    PlayerGathering player;
    QuestUI ui;
    bool told;
    Transform coop;
    GameObject scarecrow, stall;
    readonly List<Hen> loose = new List<Hen>(), kept = new List<Hen>();
    readonly List<Crow> crows = new List<Crow>();
    float nextLook;

    static VillageNeeds Needs => VillageNeeds.Instance;
    public GardenBed Bed => Needs.beds[VillageNeeds.GreenBed];
    static Villager Folk(Villager kind) => VillageNeeds.Folk(kind);
    /// <summary>Pazarcı ancak ilk ekmekten sonra mal ister; bahçıvan o zamana kadar buğdayla uğraşır.</summary>
    bool Open => !jobs.Bread || jobs.Bread.Done;

    public static MarketJob Create(VillageJobs jobs, PlayerGathering player, GatherSettings look)
    {
        var j = jobs.gameObject.AddComponent<MarketJob>();
        j.book = jobs.Book.market;
        j.jobs = jobs;
        j.player = player;
        j.ui = QuestUI.Create(player.UI, look, "", () => { }, 2);
        j.ui.name = "Market UI";
        j.coop = Instantiate(j.book.coop, j.book.coopAt, Quaternion.Euler(0, j.book.coopYaw, 0)).transform;
        j.coop.name = j.book.coop.name;
        return j;
    }

    // ---- Kayıt ----

    public void Store(SaveData.MarketPart d)
    {
        d.saved = true;
        d.stage = (int)Now;
        d.told = told;
        d.home = Home;
        d.chased = Chased;
    }

    public void Restore(SaveData.MarketPart d)
    {
        if (d.saved)
        {
            Now = (Stage)d.stage;
            told = d.told;
            Home = d.home;
            Chased = d.chased;
        }
        // Bu iş yokken yazılmış kayıt: sebze parseli oyuncunun eliyle ekilmişse pazar zaten işliyordur
        else if (Bed.Now != GardenBed.Stage.Bare) { Now = Stage.Done; Home = book.hens; Chased = book.crows; }
    }

    void Go(Stage next)
    {
        Now = next;
        told = false;
        if (Needs) Needs.Please(next == Stage.Done ? 8 : 2);
    }

    // ---- Durum ----

    CarryItem Find(CollectibleType type)
    {
        if (player.Carried && player.Carried.type == type) return player.Carried;
        foreach (CarryItem i in CarryItem.Loose) if (i.type == type) return i;
        return null;
    }

    /// <summary>Toplanan sebze teslim edilmeyi bekliyor mu?</summary>
    public bool CrateOut => Find(CollectibleType.Vegetable);

    // ---- Konuşma ----

    static string[] Last(string[] pages) => new[] { pages[pages.Length - 1] };

    /// <summary>Bu köylünün pazar işiyle ilgili sözü; yoksa null.</summary>
    public string[] Words(Villager v, out Action done)
    {
        done = null;
        if (Done) return null;
        if (v.Kind == book.seller)
        {
            if (!Open) return book.settle;
            if (Now > Stage.Ask) return Last(book.ask);
            done = () => { if (Now == Stage.Ask) Go(Stage.Gardener); };
            return book.ask;
        }
        if (v.Kind == jobs.Book.bread.gardener)
        {
            if (Now == Stage.Ask) return null;
            if (Now == Stage.Grow) return book.growing;
            if (Now > Stage.Gardener) return Last(book.seeds);
            done = () => { if (Now == Stage.Gardener) Go(Stage.Hens); };
            return book.seeds;
        }
        if (!jobs.IsFarmer(v)) return null;
        switch (Now)
        {
            case Stage.Hens: done = () => told = true; return told ? Last(book.askHens) : book.askHens;
            case Stage.Crows: done = () => told = true; return told ? Last(book.askCrows) : book.askCrows;
            case Stage.Seed:
                if (Find(CollectibleType.GreenSeed)) return null;
                done = () => Hand(v);
                return told ? Last(book.gift) : book.gift;
            default: return null;
        }
    }

    void Hand(Villager farmer)
    {
        told = true;
        if (!player.Carried) player.Lift(Instantiate(book.seed, farmer.transform.position + Vector3.up * 0.7f, Quaternion.identity));
    }

    /// <summary>Eldeki eşya bu köylüye verilecekse yapılacak iş; değilse null.</summary>
    public Action Give(Villager v, CarryItem item)
    {
        if (Now == Stage.Seed && v.Kind == jobs.Book.bread.gardener && item.type == CollectibleType.GreenSeed) return () =>
        {
            Take(v);
            Go(Stage.Grow);
            jobs.Speak(v, book.sowing, null);
        };
        if (Now == Stage.Grow && v.Kind == book.seller && item.type == CollectibleType.Vegetable) return () =>
        {
            Take(v);
            Go(Stage.Done);
            jobs.Speak(v, book.thanks, null);
            v.Gesture(Villager.Cheer);
        };
        return null;
    }

    void Take(Villager v) => player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);

    // ---- Tavuklar ----

    /// <summary>Eldeki tavuk kümesin önünde bırakılır.</summary>
    public void Find(Vector3 from, CarryItem carried, Action<float, float, Vector3, Sprite, Action> offer)
    {
        if (!carried || carried.type != CollectibleType.Hen) return;
        Vector3 door = coop.position + coop.forward * 0.9f;
        offer(Flat(door, from), CoopRange, coop.position + Vector3.up * 1.9f, player.settings.dropIcon, () => Shelter(door));
    }

    void Shelter(Vector3 door)
    {
        loose.Remove(player.Carried.GetComponent<Hen>());
        player.TakeCarried().Vanish(coop.position + coop.forward * 0.4f + Vector3.up * 0.6f);
        PlayerGathering.Effect(TradeSystem.Instance.Dust, door + Vector3.up * 0.3f, 0.4f);
        Home++;
        if (Now != Stage.Hens || Home < book.hens) return;
        Go(Stage.Crows);
        TradeSystem.Instance.UI.Toast(book.hensHome);
    }

    void Herd()
    {
        // Kümestekiler: kapının önünde gezinir
        while (kept.Count < Home) kept.Add(Release(coop.position + coop.forward * (1.1f + 0.35f * kept.Count) + coop.right * (kept.Count - 1) * 0.6f, true));
        if (Now != Stage.Hens || !told) return;
        // Yerdeki ve eldeki kaçaklar; kayıttan dönenler de sayılır, boşluğa düşenin yerine yenisi gelir
        loose.Clear();
        foreach (CarryItem i in CarryItem.Loose) if (i.type == CollectibleType.Hen && i.TryGetComponent(out Hen h)) loose.Add(h);
        if (player.Carried && player.Carried.TryGetComponent(out Hen mine)) loose.Add(mine);
        for (int i = Home + loose.Count; i < book.hens; i++) loose.Add(Release(book.henSpots[i % book.henSpots.Length], false));
        foreach (Hen h in loose) { h.center = Nearest(book.henSpots, h.transform.position); h.range = 3.5f; }
    }

    static Vector3 Nearest(Vector3[] all, Vector3 to)
    {
        Vector3 best = all[0];
        foreach (Vector3 a in all) if (Flat(a, to) < Flat(best, to)) best = a;
        return best;
    }

    Hen Release(Vector3 at, bool tame)
    {
        if (WalkPaths.Nearest(at, 2, out Vector3 free)) at = free;
        CarryItem i = Instantiate(book.hen, at, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0));
        var h = i.GetComponent<Hen>();
        h.tame = tame;
        if (tame) { h.center = coop.position + coop.forward * 1.3f; h.range = Yard; }
        else i.Offer(true);
        return h;
    }

    // ---- Kargalar ----

    void Flock()
    {
        crows.RemoveAll(c => !c);
        if (Now == Stage.Crows && told)
            while (crows.Count < book.crows - Chased)
            {
                Crow c = Instantiate(book.crow);
                crows.Add(c);
                c.nerve = book.crowNerve;
                c.Perch = Perch;
                c.Gone = () => Away(c);
                c.Land(Perch(player.transform.position));
            }
        if (Now > Stage.Crows && !scarecrow) scarecrow = Instantiate(book.scarecrow, book.scareAt, Quaternion.Euler(0, book.scareYaw, 0));
    }

    /// <summary>Başakların üstünde ya da tarlanın çevresinde, oyuncudan uzak ve öteki kargalara karışmayan bir yer.</summary>
    Vector3 Perch(Vector3 man)
    {
        Bounds plot = jobs.FirstPlot;
        Vector3 best = plot.center;
        float score = float.MinValue;
        best.y = plot.max.y + book.crowHeight;
        for (int i = 0; i < 16; i++)
        {
            float wide = i % 2 == 0 ? -0.2f : book.crowRange;
            var at = new Vector3(UnityEngine.Random.Range(plot.min.x - wide, plot.max.x + wide), best.y, UnityEngine.Random.Range(plot.min.z - wide, plot.max.z + wide));
            bool wheat = at.x > plot.min.x - 0.3f && at.x < plot.max.x + 0.3f && at.z > plot.min.z - 0.3f && at.z < plot.max.z + 0.3f;
            if (!wheat && !WalkPaths.CanStand(at, out at)) continue;
            float s = Mathf.Min(Flat(at, man), 5);
            foreach (Crow c in crows) if (c) s = Mathf.Min(s, Flat(c.transform.position, at) * 2);
            if (s > score) { score = s; best = at; }
        }
        return best;
    }

    void Away(Crow c)
    {
        crows.Remove(c);
        Chased++;
        if (Now != Stage.Crows || Chased < book.crows) return;
        Go(Stage.Seed);
        TradeSystem.Instance.UI.Toast(book.crowsGone);
        PlayerGathering.Effect(TradeSystem.Instance.Dust, book.scareAt + Vector3.up * 0.4f, 0.8f);
        if (jobs.TheFarmer) jobs.TheFarmer.Gesture(Villager.Cheer);
    }

    // ---- Gösterge ----

    void Update()
    {
        if (!TradeSystem.Instance || !Needs) return;
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.4f;
            Herd();
            Flock();
            // Tezgâh, pazarcı istediğini aldığı sürece doludur
            bool full = Done && Folk(book.seller) && !VillageNeeds.Suffers(NeedBook.Effect.Market);
            if (full && !stall) stall = Instantiate(book.stall, book.stallAt, Quaternion.Euler(0, book.stallYaw, 0));
            if (stall && stall.activeSelf != full) stall.SetActive(full);
        }

        Villager at = null, seller = Folk(book.seller), farmer = jobs.TheFarmer;
        string sign = "!";
        CarryItem item = Now == Stage.Seed ? Find(CollectibleType.GreenSeed) : Now == Stage.Grow ? Find(CollectibleType.Vegetable) : null;
        bool holding = item && item == player.Carried;
        Vector3? spot = null;
        if (Now == Stage.Ask) at = Open ? seller : null;
        else if (Now == Stage.Gardener) at = Folk(jobs.Book.bread.gardener);
        else if (Now == Stage.Hens && told)
        {
            if (player.Carried && player.Carried.type == CollectibleType.Hen) spot = Far(coop.position) ? coop.position + Vector3.up * 1.9f : (Vector3?)null;
            else
            {
                Hen next = null;
                foreach (Hen h in loose) if (h && (!next || Flat(h.transform.position, player.transform.position) < Flat(next.transform.position, player.transform.position))) next = h;
                if (next && Far(next.transform.position)) spot = next.transform.position + Vector3.up * 1.1f;
            }
        }
        else if (Now == Stage.Hens || Now == Stage.Crows && !told) at = farmer;
        else if (Now == Stage.Seed && !item) { at = farmer; sign = "?"; }
        else if (holding) { at = Now == Stage.Seed ? Folk(jobs.Book.bread.gardener) : seller; sign = "?"; }
        else if (item && Far(item.transform.position)) spot = item.transform.position + Vector3.up * 1.1f;

        if (jobs.Talking) ui.Mark(null, default);
        else if (spot.HasValue) ui.Mark("▼", spot.Value);
        else ui.Mark(at && Far(at.transform.position) ? sign : null, at ? at.Head + Vector3.up * 0.35f : default);
        ui.Track(Line(item, farmer));
    }

    string Line(CarryItem item, Villager farmer)
    {
        string who = farmer ? jobs.Book.Of(farmer.Kind)?.name + ": " : "";
        switch (Now)
        {
            case Stage.Ask: case Stage.Done: return null;
            case Stage.Gardener: return "Bahçıvandan sebze iste";
            case Stage.Hens: return told ? who + "Tavukları kümese taşı  " + Home + "/" + book.hens : "Çiftçiden sebze tohumu iste";
            case Stage.Crows: return told ? who + "Kargaları tarladan kov  " + Chased + "/" + book.crows : "Çiftçiyle konuş";
            case Stage.Seed: return item ? "Sebze tohumunu bahçıvana götür" : "Çiftçiyle konuş";
            default: return item ? "Sebze kasasını pazarcıya götür"
                : Bed.Now == GardenBed.Stage.Ripe ? "Bahçıvan: Sebzeler toplanıyor"
                : "Bahçıvan: Sebzeler büyüyor  " + Mathf.FloorToInt(Bed.Progress * 100) + "%";
        }
    }

    bool Far(Vector3 p) => Flat(p, player.transform.position) > 1.8f;

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
