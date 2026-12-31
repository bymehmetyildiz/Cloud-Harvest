using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Demircinin yaptığı aletler: malzemeleri sırayla ister, bazısını başka bir köylü yapar. Hepsi tamamlanınca aleti döver.
/// Adımlar Assets/Resources/JobBook içindedir. VillageJobs konuşmaları buraya sorar.
/// </summary>
public class WeaponJob : MonoBehaviour
{
    JobBook book;
    PlayerGathering player;
    QuestUI ui;
    int step, given, paid;
    bool told, makerTold;
    float heat;

    readonly List<string> made = new List<string>();
    readonly List<CarryItem> scraps = new List<CarryItem>();
    /// <summary>Üstünde çalışılan alet; hepsi yapıldıysa null.</summary>
    JobBook.Order order;

    int Count => order.errands.Length;
    JobBook.Errand Now => order != null && step < Count ? order.errands[step] : null;
    bool Forging => order != null && step == Count;
    bool Ready => order != null && step == Count + 1;

    /// <summary>Bu alet yapılıp alındı mı?</summary>
    public bool Has(JobBook.Gift gift) => made.Exists(id => Array.Exists(book.orders, o => o.id == id && o.gift == gift));
    /// <summary>Demirci su istediyse kuyulardan kova çekilebilir.</summary>
    public bool WantsWater => Now != null && told && Now.item == CollectibleType.Water;

    public static WeaponJob Create(VillageJobs jobs, JobBook book, PlayerGathering player, GatherSettings look)
    {
        var j = jobs.gameObject.AddComponent<WeaponJob>();
        j.book = book;
        j.player = player;
        j.ui = QuestUI.Create(player.UI, look, "", () => { }, 2);
        j.ui.name = "Weapon UI";
        foreach (CarryItem i in FindObjectsByType<CarryItem>(FindObjectsSortMode.None)) if (i.type == CollectibleType.Scrap) j.scraps.Add(i);
        if (j.scraps.Count == 0 && book.scrap) foreach (Vector3 at in book.scraps) j.scraps.Add(Instantiate(book.scrap, at, Quaternion.Euler(0, at.x * 50, 0)));
        foreach (CarryItem i in j.scraps) i.Offer(true);
        j.Next();
        return j;
    }

    static CarpenterJob Carpenter => VillageJobs.Instance ? VillageJobs.Instance.Wood : null;

    static bool Open(JobBook.Order o) => o.gift == JobBook.Gift.Saw ? Carpenter && Carpenter.Asked : string.IsNullOrEmpty(o.afterMine) || Mines.Instance && Mines.Instance.Beaten(o.afterMine);

    /// <summary>Demirci bu özel parçayı henüz almadı mı?</summary>
    public bool Lacks(CollectibleType type)
    {
        JobBook.Order o = Array.Find(book.orders, x => Array.Exists(x.errands, e => e.item == type));
        return o != null && !made.Contains(o.id) && (o != order || step <= Array.FindIndex(o.errands, e => e.item == type));
    }

    /// <summary>Sıradaki yapılmamış alete geçer.</summary>
    void Next()
    {
        // Testere kırıldıysa ama mobilyacı daha anlatmadıysa demirci başka işe başlamaz
        order = Carpenter && Carpenter.Broken && !Carpenter.Asked ? null : Array.Find(book.orders, o => !made.Contains(o.id) && Open(o));
        step = given = paid = 0;
        told = makerTold = false;
        heat = 0;
    }

    public void Store(SaveData.WeaponPart d)
    {
        d.saved = d.orders = d.sawFirst = true;
        d.now = order != null ? order.id : "";
        d.made = new List<string>(made);
        d.step = step;
        d.given = given;
        d.paid = paid;
        d.told = told;
        d.makerTold = makerTold;
        d.heat = heat;
    }

    public void Restore(SaveData.WeaponPart d)
    {
        if (d.orders) foreach (CarryItem i in scraps) if (i) Destroy(i.gameObject); // yerleri yerdeki eşyaların kaydındadır
        if (!d.saved) return;
        JobBook.Order was;
        if (d.orders)
        {
            made.AddRange(d.made);
            was = Array.Find(book.orders, o => o.id == d.now);
        }
        else
        {
            // Demircinin tek işi silahken yazılmış kayıt: başlanmamışsa sıra ilk işten başlar
            was = Array.Find(book.orders, o => o.gift == JobBook.Gift.Weapon);
            if (d.step > was.errands.Length + 1) made.Add(was.id);
            if (d.step == 0 && !d.told) was = null;
        }
        Next();
        if (was == null || made.Contains(was.id)) return;
        order = was;
        step = d.step;
        given = d.given;
        paid = d.paid;
        told = d.told;
        makerTold = d.makerTold;
        heat = d.heat;
        // Ekmek eskiden arbaletin üçüncü malzemesiydi, şimdi testere işinde
        if (!d.sawFirst && order.gift == JobBook.Gift.Weapon && step >= 2)
        {
            if (step == 2) { given = paid = 0; told = makerTold = false; }
            else step--;
        }
    }

    /// <summary>Teslim edilecek alet yapıldı ama ortada yok: demirci yenisini verir.</summary>
    JobBook.Order Lost => Carpenter && Carpenter.Broken && !Carpenter.NewBlade() ? Array.Find(book.orders, o => o.gift == JobBook.Gift.Saw && made.Contains(o.id)) : null;

    static Villager Folk(Villager kind) => TradeSystem.Instance ? TradeSystem.Instance.Folk.Find(v => v && v.Kind == kind) : null;

    string NameOf(Villager kind) => book.Of(kind)?.name;

    /// <summary>Köylünün yaptığı eşya elde ya da yerde mi?</summary>
    bool Made(CollectibleType type)
    {
        if (player.Carried && player.Carried.type == type) return true;
        foreach (CarryItem i in CarryItem.Loose) if (i.type == type) return true;
        return false;
    }

    bool MakerWaits => Now != null && Now.maker && told && !Made(Now.item);

    // ---- Konuşma ----

    /// <summary>Bu köylünün silah işiyle ilgili sözü; yoksa null.</summary>
    public string[] Words(Villager v, out Action done)
    {
        done = null;
        if (v.Kind == book.smith)
        {
            JobBook.Order lost = Lost;
            if (lost != null) { done = () => Lift(lost); return new[] { lost.again }; }
            if (Carpenter && Carpenter.Broken && Has(JobBook.Gift.Saw)) return null; // önce bıçak yerine gitsin
            if (Now != null)
            {
                done = () => told = true;
                return told ? Last(Now.ask) : Now.ask;
            }
            if (Forging) return Last(order.forging);
            if (Ready) { done = Hand; return order.ready; }
            return null;
        }
        if (!MakerWaits || v.Kind != Now.maker) return null;
        if (Now.needsField && VillageJobs.Instance.Grown == 0) return null; // önce tarlası
        if (paid >= Now.priceAmount) { done = Make; return new[] { Now.makerThanks }; }
        done = () => makerTold = true;
        return makerTold ? Last(Now.makerAsk) : Now.makerAsk;
    }

    static string[] Last(string[] pages) => new[] { pages[pages.Length - 1] };

    void Hand()
    {
        if (order.gift == JobBook.Gift.Weapon && PlayerCombat.Instance) PlayerCombat.Instance.Arm();
        if (order.gift == JobBook.Gift.Shotgun && PlayerCombat.Instance) PlayerCombat.Instance.ArmShotgun();
        if (!string.IsNullOrEmpty(order.got)) TradeSystem.Instance.UI.Toast(order.got);
        if (order.product) Lift(order);
        made.Add(order.id);
        Next();
        PlayerGathering.Effect(TradeSystem.Instance.Dust, player.transform.position + Vector3.up * 0.6f, 0.5f);
    }

    void Lift(JobBook.Order o)
    {
        Villager smith = Folk(book.smith);
        if (smith && !player.Carried) player.Lift(Instantiate(o.product, smith.transform.position + Vector3.up * 0.7f, Quaternion.identity));
    }

    void Make()
    {
        Villager maker = Folk(Now.maker);
        if (!maker || player.Carried) return;
        player.Lift(Instantiate(Now.product, maker.transform.position + Vector3.up * 0.7f, Quaternion.identity));
    }

    // ---- Malzeme verme ----

    /// <summary>Eldeki eşya bu köylüye verilecekse yapılacak iş; değilse null.</summary>
    public Action Give(Villager v, CarryItem item)
    {
        // Közü ya da gözü sormadan getirene de demirci derdini anlatır
        if (Now != null && !told && (Now.item == CollectibleType.Ember || Now.item == CollectibleType.Eye) && v.Kind == book.smith && item.type == Now.item)
            return () => VillageJobs.Instance.Speak(v, Now.ask, () => told = true);
        if (Now == null || !told) return null;
        if (v.Kind == book.smith && item.type == Now.item) return () =>
        {
            given += Now.maker ? Now.amount : player.Carried.units;
            player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);
            v.Gesture(Villager.Talk);
            if (given < Now.amount) return;
            step++;
            given = paid = 0;
            told = makerTold = false;
            heat = 0;
            if (Forging) VillageJobs.Instance.Speak(v, order.forging, null);
            else VillageJobs.Instance.Talk(v);
        };
        if (v.Kind == Now.maker && makerTold && item.type == Now.price && paid < Now.priceAmount) return () =>
        {
            paid += player.Carried.units;
            player.TakeCarried().Vanish(v.transform.position + Vector3.up * 0.6f);
            v.Gesture(Villager.Talk);
            if (paid >= Now.priceAmount) VillageJobs.Instance.Speak(v, new[] { Now.makerThanks }, Make);
        };
        return null;
    }

    // ---- Gösterge ----

    void Update()
    {
        // Maden temizlenince yeni iş açılır; kırılan testere, başlanmamış işin önüne geçer
        if (order == null || Carpenter && Carpenter.Broken && order.gift != JobBook.Gift.Saw && !Has(JobBook.Gift.Saw) && step == 0 && !told) Next();
        Villager smith = Folk(book.smith);
        if (!smith) return;
        if (Forging)
        {
            heat += Time.deltaTime;
            if (heat >= order.forgeSeconds) { step++; TradeSystem.Instance.UI.Toast(order.done); }
        }

        // İşaret: sıradaki sözü olan köylünün üstünde
        Villager at = null;
        string sign = "!";
        bool errand = Carpenter && Carpenter.Broken && Has(JobBook.Gift.Saw); // bıçak takılana kadar yeni iş anlatmaz
        if (errand) at = Lost != null ? smith : null;
        else if (Now != null && !told) at = smith;
        else if (Ready) { at = smith; sign = "?"; }
        else if (MakerWaits && (!makerTold || paid >= Now.priceAmount) && !(Now.needsField && VillageJobs.Instance.Grown == 0)) at = Folk(Now.maker);
        bool near = at && (at.transform.position - player.transform.position).sqrMagnitude < 3.3f;
        ui.Mark(at && !near && !VillageJobs.Instance.Talking ? sign : null, at ? at.Head + Vector3.up * 0.35f : default);

        string line = null;
        if (errand) line = Lost != null ? NameOf(book.smith) + ": Testereyi yeniden al" : null;
        else if (Ready) line = NameOf(book.smith) + ": " + order.take;
        else if (Forging) line = NameOf(book.smith) + ": " + order.making + "  " + Mathf.FloorToInt(100 * heat / order.forgeSeconds) + "%";
        else if (Now != null && told)
        {
            if (!Now.maker) line = NameOf(book.smith) + ": " + Now.track + "  " + given + "/" + Now.amount;
            else if (Made(Now.item)) line = NameOf(book.smith) + ": " + Now.track;
            else if (makerTold) line = NameOf(Now.maker) + ": " + Now.makerTrack + "  " + paid + "/" + Now.priceAmount;
            else line = NameOf(book.smith) + ": " + Now.findMaker;
        }
        ui.Track(line);
    }
}
