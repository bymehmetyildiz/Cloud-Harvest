using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Mobilyacı: atölyesi onarılınca gelir, odun ister, testeresini çalıştırıp ilk masayı yapar; oyuncu onu fırıncıya götürür.
/// Sonra getirilen her odunla köye yeni bir eşya yapar ve yerine kendisi koyar. Odunsuz kalırsa testere susar.
/// Metinler, eşyalar ve yerleri Assets/Resources/JobBook içindeki "wood" bölümündedir.
/// </summary>
public class CarpenterJob : MonoBehaviour
{
    public enum Stage { Ask, Wood, Build, Carry, Done }

    public Stage Now { get; private set; }
    /// <summary>İlk masa yerinde; mobilyacı artık düzenli odun isteyebilir.</summary>
    public bool Done => Now == Stage.Done;
    public Villager Carpenter { get; private set; }
    /// <summary>Oyuncunun mobilyacı için yapacağı bir iş var mı?</summary>
    public bool Active => Carpenter && Open && (!Done || Broken);
    /// <summary>Testerenin bıçağı kırık; yenisini demirci döver.</summary>
    public bool Broken => blade == Blade.Broken || blade == Blade.Told;
    /// <summary>Kırılan bıçağın yerine yenisi takıldı.</summary>
    public bool Mended => blade == Blade.New;
    /// <summary>Mobilyacı derdini anlattı: demirci bıçağı dövebilir.</summary>
    public bool Asked => blade == Blade.Told;
    /// <summary>İlk masa yerinde ve testere sağlam.</summary>
    public bool CanSaw => Done && !Broken;
    /// <summary>Köyde yerini alan eşya sayısı.</summary>
    public int Made { get; private set; }

    enum Blade { Old, Broken, Told, New }

    JobBook.Wood book;
    VillageJobs jobs;
    PlayerGathering player;
    QuestUI ui;
    MovingPart[] saws;
    int given;
    float built; // yapılan eşyaya verilen süre (sn)
    bool owed;   // odunu geldi, sıradaki eşya yapılacak
    bool sawing;
    Blade blade;
    MeshFilter disc;
    Mesh whole;
    Quaternion upright;
    GameObject shard;

    public static CarpenterJob Create(VillageJobs jobs, PlayerGathering player, GatherSettings look)
    {
        var j = jobs.gameObject.AddComponent<CarpenterJob>();
        j.book = jobs.Book.wood;
        j.jobs = jobs;
        j.player = player;
        j.ui = QuestUI.Create(player.UI, look, "", () => { }, 2);
        j.ui.name = "Carpenter UI";
        GameObject mill = RepairPlan.Find(j.book.workshop);
        // Tabela rüzgârda sallanır, testere ve kızağı yalnızca iş varken çalışır
        j.saws = mill ? Array.FindAll(mill.GetComponentsInChildren<MovingPart>(true), p => p.motion != MovingPart.Motion.Swing) : new MovingPart[0];
        foreach (MovingPart p in j.saws) p.Running = false;
        MovingPart b = Array.Find(j.saws, p => p.motion == MovingPart.Motion.Rotate);
        if (b) { j.disc = b.GetComponent<MeshFilter>(); j.whole = j.disc.sharedMesh; j.upright = b.transform.localRotation; }
        return j;
    }

    void Start() => StartCoroutine(Day());

    // ---- Kayıt ----

    public void Store(SaveData.WoodPart d)
    {
        d.saved = true;
        d.stage = (int)Now;
        d.given = given;
        d.built = built;
        d.made = Made;
        d.owed = owed;
        d.blade = (int)blade;
    }

    public void Restore(SaveData.WoodPart d)
    {
        if (!d.saved) return;
        Now = (Stage)d.stage;
        given = d.given;
        built = d.built;
        owed = d.owed;
        blade = (Blade)d.blade;
        Look();
        while (Made < Mathf.Min(d.made, book.pieces.Length)) Place(false);
    }

    // ---- Durum ----

    /// <summary>Bahçıvanın tohumu toprağa girene kadar mobilyacı yerleşmekle uğraşır; işler üst üste binmesin.</summary>
    bool Open => !jobs.Bread || jobs.Bread.Now >= BreadJob.Stage.Grow;

    JobBook.Piece Next => Made < book.pieces.Length ? book.pieces[Made] : null;

    /// <summary>İlk masa elde ya da yerde mi?</summary>
    CarryItem Table()
    {
        if (player.Carried && player.Carried.type == CollectibleType.Furniture) return player.Carried;
        foreach (CarryItem i in CarryItem.Loose) if (i.type == CollectibleType.Furniture) return i;
        return null;
    }

    void Go(Stage next)
    {
        Now = next;
        if (VillageNeeds.Instance) VillageNeeds.Instance.Please(next == Stage.Done ? 8 : 2);
    }

    /// <summary>Düzenli odun isteği karşılandı: sıradaki eşyaya başlar.</summary>
    public void Supplied() => owed = true;

    /// <summary>Bıçağın kırılma zamanı geldi mi? Demirci işine sıra gelince ya da birkaç eşyadan sonra.</summary>
    bool Cracks => Done && blade == Blade.Old && book.brokenBlade && (!jobs.Bread || jobs.Bread.Done) && (Made >= book.cracksAfter || TradeSystem.Fixed(book.smithy) || VillageElder.Reached(book.smithy));

    /// <summary>Tezgâhta sağlam ya da kırık bıçak durur, kopan parçası yerde yatar.</summary>
    void Look()
    {
        if (!disc) return;
        disc.sharedMesh = Broken ? book.brokenBlade : whole;
        disc.GetComponent<MovingPart>().enabled = !Broken;
        if (Broken) disc.transform.localRotation = upright; // kırık yanı hep üstte kalsın
        if (Broken && !shard && book.shard)
        {
            shard = Instantiate(book.shard, book.shardAt, book.shard.transform.rotation);
            shard.name = book.shard.name;
        }
        else if (!Broken && shard) Destroy(shard);
    }

    /// <summary>Dövülen bıçak elde ya da yerde mi?</summary>
    public CarryItem NewBlade()
    {
        if (player.Carried && player.Carried.type == CollectibleType.Saw) return player.Carried;
        foreach (CarryItem i in CarryItem.Loose) if (i.type == CollectibleType.Saw) return i;
        return null;
    }

    /// <summary>Sıradaki eşya köydeki yerini alır.</summary>
    void Place(bool fresh)
    {
        JobBook.Piece p = book.pieces[Made++];
        Instantiate(p.prefab, p.at, Quaternion.Euler(0, p.yaw, 0)).name = p.prefab.name;
        if (!fresh) return;
        PlayerGathering.Effect(TradeSystem.Instance.Dust, p.at + Vector3.up * 0.4f, 0.8f);
        if (!string.IsNullOrEmpty(p.news)) TradeSystem.Instance.UI.Toast(p.news);
    }

    // ---- Konuşma ----

    /// <summary>Bu köylünün mobilya işiyle ilgili sözü; yoksa null.</summary>
    public string[] Words(Villager v, out Action done)
    {
        done = null;
        if (v != Carpenter) return null;
        if (Broken)
        {
            if (blade == Blade.Told) return new[] { book.cracked[book.cracked.Length - 1] };
            done = () => { if (blade == Blade.Broken) blade = Blade.Told; };
            return book.cracked;
        }
        if (Done) return null;
        if (!Open) return book.settle;
        switch (Now)
        {
            case Stage.Ask: done = () => { if (Now == Stage.Ask) Go(Stage.Wood); }; return book.ask;
            case Stage.Wood: return new[] { book.ask[book.ask.Length - 1] };
            case Stage.Build: return book.busy;
            default: return new[] { book.finished[book.finished.Length - 1] };
        }
    }

    /// <summary>Eldeki eşya bu köylüye verilecekse yapılacak iş; değilse null.</summary>
    public Action Give(Villager v, CarryItem item)
    {
        if (Now == Stage.Wood && v == Carpenter && item.type == CollectibleType.Wood) return () =>
        {
            given += item.units;
            Take(v);
            if (given < book.amount) { v.Gesture(Villager.Talk); return; }
            built = 0;
            Go(Stage.Build);
            jobs.Speak(v, book.start, null);
        };
        if (Broken && v == Carpenter && item.type == CollectibleType.Saw) return () =>
        {
            Take(v);
            blade = Blade.New;
            Look();
            PlayerGathering.Effect(TradeSystem.Instance.Dust, book.saw, 0.6f);
            owed = true; // ilk işi demirciye teşekkür
            built = 0;
            if (VillageNeeds.Instance) VillageNeeds.Instance.Please(6);
            jobs.Speak(v, book.mended, null);
            v.Gesture(Villager.Cheer);
        };
        if (Now == Stage.Carry && v.Kind == book.first && item.type == CollectibleType.Furniture) return () =>
        {
            Take(v);
            built = 0;
            Place(true);
            Go(Stage.Done);
            jobs.Speak(v, book.thanks, null);
            v.Gesture(Villager.Cheer);
        };
        return null;
    }

    void Take(Villager v) => player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);

    // ---- Gösterge ----

    void Update()
    {
        if (!TradeSystem.Instance) return;
        foreach (MovingPart p in saws) if (p && p.Running != sawing) p.Running = sawing;

        if (!Active) { ui.Mark(null, default); ui.Track(null); return; }
        CarryItem table = Broken ? NewBlade() : Now == Stage.Carry ? Table() : null;
        bool holding = table && table == player.Carried;
        Villager at = Now == Stage.Ask || blade == Blade.Broken || Broken && holding ? Carpenter : holding ? VillageNeeds.Folk(book.first) : null;
        if (table && !holding && Flat(table.transform.position) > 1.6f) ui.Mark("▼", table.transform.position + Vector3.up * 1.1f);
        else ui.Mark(at && !jobs.Talking && Flat(at.transform.position) > 1.8f ? holding ? "?" : "!" : null, at ? at.Head + Vector3.up * 0.35f : default);

        // Köşede tek köylü işi durur: çiftçinin işi ve bekleyen buğday önce gelir
        ui.Track(jobs.FarmerBusy || jobs.Bread && jobs.Bread.Urgent ? null : Line(table));
    }

    string Line(CarryItem table)
    {
        string who = jobs.Book.Of(book.carpenter)?.name;
        if (Broken)
        {
            if (table) return "Testereyi mobilyacıya götür";
            if (blade == Blade.Broken) return who + "yla konuş";
            // Demirci geldiyse gerisini o anlatır, onarımı yaşlı istediyse onun satırı yeter
            return TradeSystem.Fixed(book.smithy) || VillageElder.Reached(book.smithy) ? null : who + ": Demirciyi köye döndür";
        }
        switch (Now)
        {
            case Stage.Ask: return who + "yla konuş";
            case Stage.Wood: return who + ": Odun getir  " + given + "/" + book.amount;
            case Stage.Carry when table: return "Masayı fırıncıya götür";
            default: return who + ": Masa yapılıyor  " + Mathf.FloorToInt(Mathf.Clamp01(built / book.seconds) * 100) + "%";
        }
    }

    float Flat(Vector3 p) => new Vector2(p.x - player.transform.position.x, p.z - player.transform.position.z).magnitude;

    // ---- Mobilyacının günü ----

    IEnumerator Day()
    {
        while (!TradeSystem.Instance || !VillageNeeds.Instance || !TradeSystem.Fixed(book.workshop)) yield return new WaitForSeconds(0.5f);
        WalkPaths.Nearest(book.rest, 3, out Vector3 rest);
        Villager v = Carpenter = TradeSystem.Instance.Arrive(book.carpenter, rest);
        v.reach = 60000; // eşyaları köyün öbür ucuna kadar taşır
        yield return new WaitForSeconds(2);
        float idle = 0;
        while (true)
        {
            if (Cracks && !jobs.Talking) { yield return Crack(v); continue; }
            if (Now == Stage.Build || CanSaw && owed && Next != null && Ready(Next)) { yield return Build(v); continue; }
            // Masa kaybolduysa (uçuruma düştü, kayıtta kaldı) yenisini çıkarır
            if (Now == Stage.Carry && !Table()) { yield return Show(v); continue; }
            // Yapacak eşya kalmadıysa da gelen odunu biçer; odunsuzken testere susar
            if (CanSaw && Time.time > idle && !VillageNeeds.Suffers(NeedBook.Effect.Lumber))
            {
                yield return Saw(v, owed ? 12 : 6);
                if (VillageHelpers.Instance) VillageHelpers.Instance.Burn();
                if (Next == null) owed = false;
                idle = Time.time + UnityEngine.Random.Range(14f, 24f);
                continue;
            }
            if (VillageHelpers.Flat(v.transform.position, rest) > 0.4f) yield return v.Go(rest);
            if (Flat(v.transform.position) < 5) v.Glance(player.transform.position);
            yield return new WaitForSeconds(0.05f);
        }
    }

    /// <summary>Biçerken bıçak kırılır: testere susar, usta el sallar.</summary>
    IEnumerator Crack(Villager v)
    {
        yield return Saw(v, 2.5f);
        blade = Blade.Broken;
        Look();
        PlayerGathering.Effect(TradeSystem.Instance.Dust, book.saw, 0.7f);
        if (VillageNeeds.Instance) VillageNeeds.Instance.Quit(NeedBook.Effect.Lumber);
        TradeSystem.Instance.UI.Toast(book.crackNews);
        v.Gesture(Villager.Wave);
        yield return new WaitForSeconds(1.5f);
    }

    static bool Ready(JobBook.Piece p) => string.IsNullOrEmpty(p.after) || TradeSystem.Fixed(p.after);

    /// <summary>Testerenin başında tomruk biçer.</summary>
    IEnumerator Saw(Villager v, float seconds)
    {
        WalkPaths.Nearest(book.sawAt, 2, out Vector3 at);
        yield return v.Go(at);
        yield return v.Face(book.saw);
        sawing = true;
        for (float t = 0, puff = 0; t < seconds; t += Time.deltaTime)
        {
            if (Now == Stage.Build || owed) built = Mathf.Min(book.seconds, built + Time.deltaTime);
            if (t >= puff) { puff = t + 1.1f; PlayerGathering.Effect(TradeSystem.Instance.Dust, book.saw, 0.35f); }
            yield return null;
        }
        sawing = false;
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>Biçer, çakar, biten eşyayı yerine götürür. İlk masayı oyuncu taşısın diye atölyenin önüne bırakır.</summary>
    IEnumerator Build(Villager v)
    {
        while (built < book.seconds)
        {
            yield return Saw(v, Mathf.Min(8, book.seconds - built));
            if (built >= book.seconds) break;
            WalkPaths.Nearest(book.bench, 2, out Vector3 at);
            yield return v.Go(at);
            yield return v.Face(book.saw);
            v.Work(true);
            for (float t = 0; t < 5 && built < book.seconds; t += Time.deltaTime) { built += Time.deltaTime; yield return null; }
            v.Work(false);
            yield return new WaitForSeconds(0.2f);
        }
        if (Now == Stage.Build)
        {
            Go(Stage.Carry);
            yield return Show(v);
            TradeSystem.Instance.UI.Toast(book.ready);
            v.Gesture(Villager.Cheer);
            yield return new WaitForSeconds(1);
            yield break;
        }
        yield return Lift(v);
        JobBook.Piece p = Next;
        if (VillageHelpers.Beside(p.at, v.transform.position, 1.3f, 2, null, out Vector3 near))
        {
            yield return v.Seek(near, 400, _ => { });
            yield return v.Go(near);
        }
        yield return v.Face(p.at);
        owed = false;
        built = 0;
        v.Release().Vanish(p.at + Vector3.up * 0.3f);
        Place(true);
        if (VillageNeeds.Instance) VillageNeeds.Instance.Please(2);
        v.Gesture(Villager.Cheer);
        yield return new WaitForSeconds(1.5f);
    }

    IEnumerator Lift(Villager v)
    {
        v.Lift(Instantiate(Next.item, Vector3.MoveTowards(v.transform.position, book.saw, 0.6f) + Vector3.up * 0.3f, Quaternion.identity));
        PlayerGathering.Effect(TradeSystem.Instance.Dust, v.Carried.transform.position, 0.5f);
        yield return new WaitForSeconds(0.5f);
    }

    IEnumerator Show(Villager v)
    {
        yield return Lift(v);
        WalkPaths.Nearest(book.putAt, 2, out Vector3 spot);
        if (VillageHelpers.Beside(spot, v.transform.position, 0.9f, 1.5f, null, out Vector3 at)) yield return v.Go(at);
        yield return v.Face(spot);
        v.Release().PutDown(spot);
        yield return new WaitForSeconds(0.3f);
    }
}
