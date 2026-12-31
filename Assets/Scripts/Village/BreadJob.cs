using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Buğdaydan ekmeğe: fırıncı un ister, bahçıvan bahçeyi, kuyuyu ve çiftçinin tohumunu bekler, sonra kendi eker, sular ve biçer.
/// Biçtiği buğdayı çuvalla tarlanın kenarına koyar; oyuncu fırıncıya götürür. İlk ekmekten sonra bu iş böyle sürüp gider.
/// Metinler ve yerler Assets/Resources/JobBook içindeki "bread" bölümündedir.
/// </summary>
public class BreadJob : MonoBehaviour
{
    public enum Stage { Baker, Clear, Well, Seed, Grow, Done }

    public Stage Now { get; private set; }
    /// <summary>İlk ekmek pişti; köylülerin düzenli istekleri başlayabilir.</summary>
    public bool Done => Now == Stage.Done;
    /// <summary>Fırıncı ya da bahçıvan derdini anlattı.</summary>
    public bool Begun => Now > Stage.Baker;
    public Villager Gardener { get; private set; }

    JobBook.Bread book;
    VillageJobs jobs;
    PlayerGathering player;
    QuestUI ui;
    Transform garden;
    GameObject well;
    ParticleSystem smoke;
    bool told;
    int left, all;
    float nextLook;

    static VillageNeeds Needs => VillageNeeds.Instance;
    GardenBed Bed => Needs.beds[VillageNeeds.WheatBed];

    public static BreadJob Create(VillageJobs jobs, PlayerGathering player, GatherSettings look)
    {
        var j = jobs.gameObject.AddComponent<BreadJob>();
        j.book = jobs.Book.bread;
        j.jobs = jobs;
        j.player = player;
        j.ui = QuestUI.Create(player.UI, look, "", () => { }, 2);
        j.ui.name = "Bread UI";
        GameObject root = RepairPlan.Find(Resources.Load<NeedBook>("NeedBook").gardenRoot);
        j.garden = root ? root.transform : null;
        j.left = j.all = root ? root.GetComponentsInChildren<Collectible>(true).Length : 0;
        j.well = RepairPlan.Find(jobs.Book.bread.well);
        if (j.book.smoke)
        {
            j.smoke = Instantiate(j.book.smoke, j.book.smokeAt, j.book.smoke.transform.rotation, j.transform);
            j.smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        return j;
    }

    void Start() => StartCoroutine(Garden());

    // ---- Kayıt ----

    public void Store(SaveData.BreadPart d)
    {
        d.saved = true;
        d.stage = (int)Now;
        d.told = told;
    }

    /// <summary>older: bu iş yokken yazılmış kayıtta tarla zaten ekiliydi; ekmek pişiyor sayılır.</summary>
    public void Restore(SaveData.BreadPart d, bool older)
    {
        if (d.saved) { Now = (Stage)d.stage; told = d.told; return; }
        if (!older) return;
        Now = Stage.Done;
        if (well && well.TryGetComponent(out RepairSite site)) site.Restore(true, null);
    }

    // ---- Durum ----

    static bool Fixed(GameObject g) => !g || !RepairPlan.IsBroken(g);

    /// <summary>Bu eşyadan oyuncunun elinde ya da yerde var mı?</summary>
    CarryItem Find(CollectibleType type)
    {
        if (player.Carried && player.Carried.type == type) return player.Carried;
        foreach (CarryItem i in CarryItem.Loose) if (i.type == type) return i;
        return null;
    }

    /// <summary>Biçilen buğday teslim edilmeyi bekliyor mu?</summary>
    public bool SackOut => Find(CollectibleType.Wheat);

    /// <summary>Köşede ekmek işi mi dursun? Buğday büyürken yerini başka işe bırakır.</summary>
    public bool Urgent => !Done && (Now < Stage.Grow || SackOut);

    /// <summary>Çiftçinin bahçıvana tohum verme sırası geldi mi?</summary>
    bool FarmerGives => Now == Stage.Seed && told && jobs.SeedToSpare && !Find(CollectibleType.Seed);

    void Go(Stage next)
    {
        Now = next;
        told = false;
        if (Needs) Needs.Please(next == Stage.Done ? 8 : 2);
    }

    // ---- Konuşma ----

    static string[] Last(string[] pages) => new[] { pages[pages.Length - 1] };

    /// <summary>Bu köylünün ekmek işiyle ilgili sözü; yoksa null.</summary>
    public string[] Words(Villager v, out Action done)
    {
        done = null;
        if (Done) return null;
        if (v.Kind == book.baker)
        {
            if (Now > Stage.Baker) return Last(book.flour);
            done = () => Go(Stage.Clear);
            return book.flour;
        }
        if (v.Kind == book.gardener)
        {
            if (Now == Stage.Grow) return book.growing;
            string[] say = Now == Stage.Well ? book.mendWell : Now == Stage.Seed ? book.seeds : book.clear;
            if (told) return Last(say);
            done = () =>
            {
                if (Now == Stage.Baker) Go(Stage.Clear); // fırıncıdan önce bahçıvana uğradı
                told = true;
            };
            return say;
        }
        if (FarmerGives && jobs.IsFarmer(v)) { done = () => Hand(v); return book.spare; }
        return null;
    }

    /// <summary>Çiftçi teşekkürünün ardından tohumu kendiliğinden uzatır.</summary>
    public void AfterField(Villager farmer)
    {
        if (FarmerGives) jobs.Speak(farmer, book.spare, () => Hand(farmer));
    }

    void Hand(Villager farmer)
    {
        if (!player.Carried) player.Lift(Instantiate(jobs.Book.seedSack, farmer.transform.position + Vector3.up * 0.7f, Quaternion.identity));
    }

    /// <summary>Eldeki eşya bu köylüye verilecekse yapılacak iş; değilse null.</summary>
    public Action Give(Villager v, CarryItem item)
    {
        // Çiftçinin kendi tarlası ekilmeden çuvallar buraya harcanmasın
        if (Now == Stage.Seed && v.Kind == book.gardener && item.type == CollectibleType.Seed && jobs.SeedToSpare) return () =>
        {
            Take(v);
            Go(Stage.Grow);
            jobs.Speak(v, book.sowing, null);
        };
        if (Now == Stage.Grow && v.Kind == book.baker && item.type == CollectibleType.Wheat) return () =>
        {
            Take(v);
            Go(Stage.Done);
            jobs.Speak(v, book.loaf, null);
            v.Gesture(Villager.Cheer);
        };
        return null;
    }

    void Take(Villager v) => player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);

    // ---- Gösterge ----

    void Update()
    {
        if (!TradeSystem.Instance) return;
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.4f;
            left = garden ? garden.GetComponentsInChildren<Collectible>().Length : 0;
            bool lit = Done && !VillageNeeds.Suffers(NeedBook.Effect.Hunger);
            if (smoke && lit != smoke.isEmitting) { if (lit) smoke.Play(); else smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        }
        if (told && Now == Stage.Clear && left == 0) { Go(Stage.Well); TradeSystem.Instance.UI.Toast("Bahçe tertemiz oldu!"); }
        // Kuyu ondan önce onarıldıysa sözü edilmez
        if (Now == Stage.Well && Fixed(well)) Go(Stage.Seed);

        Villager baker = VillageNeeds.Folk(book.baker), at = null;
        CarryItem sack = Now >= Stage.Grow ? Find(CollectibleType.Wheat) : null;
        bool holding = sack && sack == player.Carried;
        string sign = "!";
        if (Now == Stage.Baker) at = baker;
        else if (Now < Stage.Grow && !told) at = Gardener;
        else if (FarmerGives) at = jobs.TheFarmer;
        else if (Now == Stage.Seed && player.Carried && player.Carried.type == CollectibleType.Seed && jobs.SeedToSpare) at = Gardener;
        else if (Now == Stage.Grow && holding) { at = baker; sign = "?"; }
        bool taken = Done && VillageHelpers.Instance && VillageHelpers.Instance.Delivers(CollectibleType.Wheat); // işçi götürecek
        if (sack && !holding && !taken && Flat(sack.transform.position) > 1.6f) ui.Mark("▼", sack.transform.position + Vector3.up * 1.1f);
        else ui.Mark(at && !jobs.Talking && Flat(at.transform.position) > 1.8f ? sign : null, at ? at.Head + Vector3.up * 0.35f : default);

        // Çiftçinin kendi işi sürerken köşede yalnızca onun satırı durur
        ui.Track(Done || jobs.FarmerBusy && Now == Stage.Seed || !Urgent && jobs.Wood && jobs.Wood.Active ? null : Line(sack));
    }

    string Line(CarryItem sack)
    {
        string who = jobs.Book.Of(book.gardener)?.name + ": ";
        switch (Now)
        {
            case Stage.Baker: return null;
            case Stage.Clear: return told ? who + "Bahçeyi temizle  " + (all - left) + "/" + all : "Bahçıvanla konuş";
            case Stage.Well: return told ? who + "Köyün kuyusunu tamir et" : "Bahçıvanla konuş";
            case Stage.Seed: return !told ? "Bahçıvanla konuş" : Find(CollectibleType.Seed) && jobs.SeedToSpare ? who + "Tohumu bahçıvana götür" : who + "Çiftçiden tohum iste";
            default: return sack ? "Buğdayı fırıncıya götür"
                : Bed.Now == GardenBed.Stage.Ripe || Gardener && Gardener.Carried && Gardener.Carried.type == CollectibleType.Wheat ? who + "Buğday biçiliyor"
                : who + "Buğday büyüyor  " + Mathf.FloorToInt(Bed.Progress * 100) + "%";
        }
    }

    float Flat(Vector3 p) => new Vector2(p.x - player.transform.position.x, p.z - player.transform.position.z).magnitude;

    // ---- Bahçıvanın günü ----

    IEnumerator Garden()
    {
        while (!TradeSystem.Instance || !Needs || !TradeSystem.Fixed(book.bakery)) yield return new WaitForSeconds(0.5f);
        WalkPaths.Nearest(book.rest, 3, out Vector3 rest);
        Villager v = Gardener = TradeSystem.Instance.Arrive(book.gardener, rest);
        yield return new WaitForSeconds(2);
        float weed = 0;
        while (true)
        {
            if (Now >= Stage.Grow)
            {
                if (Bed.Now == GardenBed.Stage.Bare && left == 0) { yield return Sow(v, Bed); continue; }
                if (Bed.Now == GardenBed.Stage.Ripe && !SackOut && Needs.WantsWheat) { yield return Reap(v, Bed, book.sack, book.sackAt, Now == Stage.Grow ? book.ready : null); continue; } // sonrakileri fırıncının isteği duyurur
                MarketJob market = jobs.Market;
                if (market && market.Planted)
                {
                    if (market.Bed.Now == GardenBed.Stage.Bare && left == 0) { yield return Sow(v, market.Bed); continue; }
                    if (market.Bed.Now == GardenBed.Stage.Ripe && !market.CrateOut && Needs.WantsGreens) { yield return Reap(v, market.Bed, Needs.Book.vegetable, jobs.Book.market.crateAt, market.Done ? null : jobs.Book.market.ready); continue; }
                }
                GardenBed dry = Needs.beds.Find(b => b.Now == GardenBed.Stage.Thirsty);
                Transform from = dry ? jobs.WellNear(dry.Plot.center) : null;
                if (from) { yield return Water(v, dry, from); continue; }
            }
            // İşi yokken bahçenin kenarında ot ayıklar, arada bir dinlenir
            if (Now >= Stage.Grow && left == 0 && Time.time > weed && Beside(Bed, v, out Vector3 edge))
            {
                yield return v.Go(edge);
                yield return v.Face(Bed.Plot.center);
                yield return VillageHelpers.Toil(v, 4);
                weed = Time.time + UnityEngine.Random.Range(12f, 20f);
                continue;
            }
            if (VillageHelpers.Flat(v.transform.position, rest) > 0.4f) yield return v.Go(rest);
            if (Flat(v.transform.position) < 5) v.Glance(player.transform.position);
            yield return new WaitForSeconds(0.05f);
        }
    }

    static bool Beside(GardenBed bed, Villager v, out Vector3 at) => VillageHelpers.Beside(bed.Plot.center, v.transform.position, 2.4f, 2, null, out at);

    IEnumerator Sow(Villager v, GardenBed bed)
    {
        if (Beside(bed, v, out Vector3 at)) yield return v.Go(at);
        yield return v.Face(bed.Plot.center);
        yield return VillageHelpers.Toil(v, 2.5f);
        Needs.Sweep(bed);
        bed.Sow();
        PlayerGathering.Effect(TradeSystem.Instance.Dust, bed.Plot.center + Vector3.up * 0.2f, 0.7f);
    }

    IEnumerator Water(Villager v, GardenBed bed, Transform from)
    {
        if (!VillageHelpers.Beside(from.position, bed.Plot.center, 1.3f, 3, null, out Vector3 at)) { yield return new WaitForSeconds(1); yield break; }
        yield return v.Go(at);
        yield return v.Face(from.position);
        yield return VillageHelpers.Toil(v, 1.4f);
        v.Lift(Instantiate(jobs.Book.waterBucket, from.position + Vector3.up * 0.8f, Quaternion.identity));
        PlayerGathering.Effect(jobs.Book.splash, from.position + Vector3.up * 0.9f, 0.3f);
        yield return new WaitForSeconds(0.4f);
        yield return VillageHelpers.Pour(v, bed, jobs.Book.splash);
    }

    /// <summary>Biçer, ürünü bahçenin kenarına koyar; kökler yeniden su bekler.</summary>
    IEnumerator Reap(Villager v, GardenBed bed, CarryItem crop, Vector3 to, string news)
    {
        if (Beside(bed, v, out Vector3 at)) yield return v.Go(at);
        yield return v.Face(bed.Plot.center);
        yield return VillageHelpers.Toil(v, 2.5f);
        Vector3 from = Vector3.MoveTowards(at, bed.Plot.center, 0.7f) + Vector3.up * 0.3f;
        bed.Harvest();
        PlayerGathering.Effect(TradeSystem.Instance.Dust, from, 0.7f);
        v.Lift(Instantiate(crop, from, Quaternion.identity));
        WalkPaths.Nearest(to, 2, out Vector3 spot);
        if (VillageHelpers.Beside(spot, v.transform.position, 0.8f, 1.5f, null, out at)) yield return v.Go(at);
        yield return v.Face(spot);
        v.Release().PutDown(spot);
        if (news != null) TradeSystem.Instance.UI.Toast(news);
        v.Gesture(Villager.Cheer);
        yield return new WaitForSeconds(1);
    }
}
