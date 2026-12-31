using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Ticaret arayüzü: altın ve seviye, uyarı işaretleri, kısa bildirimler ve tüccarın işçi listesi.</summary>
[DefaultExecutionOrder(210)]
public class TradeUI : MonoBehaviour
{
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f);

    class Mark { public TradeLine line; public bool care, raid; public RectTransform box, arrow; public Text count; }
    class Gauge { public TradeLine line; public RectTransform box, fill; public Image paint; public float shown; }

    GatherUI ui;
    TradeSystem trade;
    GatherSettings look;
    RectTransform root, purse, toast, fill;
    OfferPanel panel;
    Text coins, level, message, pop;
    readonly List<Mark> marks = new List<Mark>();
    readonly List<Gauge> gauges = new List<Gauge>();
    readonly Queue<string> queue = new Queue<string>();
    float toastAge = 99, popAge = 99, shown;
    Vector3 popAt;

    public bool Open => panel != null && panel.Open || VillageHelpers.Instance && VillageHelpers.Instance.PanelOpen;

    public static TradeUI Create(GatherUI ui, GatherSettings look, TradeSystem trade)
    {
        RectTransform r = GatherUI.Box("Trade UI", ui.transform, Vector2.zero);
        r.SetAsFirstSibling();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        var t = r.gameObject.AddComponent<TradeUI>();
        t.ui = ui;
        t.trade = trade;
        t.look = look;
        t.root = r;
        t.Build();
        return t;
    }

    RectTransform Card(string name, Transform parent, Vector2 size, Vector2 anchor, Vector2 at)
    {
        RectTransform r = GatherUI.Box(name, parent, size);
        r.anchorMin = r.anchorMax = r.pivot = anchor;
        r.anchoredPosition = at;
        Image back = GatherUI.Paint(r, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        return r;
    }

    static Text Say(Transform parent, int size, FontStyle style, TextAnchor anchor, Vector2 at, Vector2 box)
    {
        Text t = RepairCard.Label(parent, size, style);
        t.alignment = anchor;
        t.rectTransform.sizeDelta = box;
        t.rectTransform.anchoredPosition = at;
        return t;
    }

    void Build()
    {
        purse = Card("Purse", root, new Vector2(330, 92), Vector2.one, new Vector2(-36, -36));
        RectTransform icon = GatherUI.Box("Coin", purse, new Vector2(56, 56));
        icon.anchoredPosition = new Vector2(-122, 0);
        GatherUI.Paint(icon, trade.Plan.coin, Color.white);
        coins = Say(purse, 40, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(-42, 0), new Vector2(90, 60));
        coins.color = Gold;
        level = Say(purse, 26, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(82, 14), new Vector2(130, 40));
        RectTransform bar = GatherUI.Box("Bar", purse, new Vector2(130, 14));
        bar.anchoredPosition = new Vector2(82, -18);
        GatherUI.Paint(bar, look.bar, new Color(1, 1, 1, 0.18f)).type = Image.Type.Sliced;
        fill = GatherUI.Box("Fill", bar, Vector2.zero);
        fill.anchorMin = Vector2.zero;
        GatherUI.Paint(fill, look.bar, Gold).type = Image.Type.Sliced;
        purse.gameObject.SetActive(false);

        toast = Card("Toast", root, new Vector2(700, 100), new Vector2(0.5f, 1), new Vector2(0, -40));
        message = Say(toast, 32, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
        toast.gameObject.SetActive(false);
        toastBack = toast.GetComponent<Image>();
        edges = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            RectTransform e = GatherUI.Box("Alarm Edge", root, i < 2 ? new Vector2(0, 26) : new Vector2(26, 0));
            e.anchorMin = new Vector2(i == 3 ? 1 : 0, i == 1 ? 1 : 0);
            e.anchorMax = new Vector2(i == 2 ? 0 : 1, i == 0 ? 0 : 1);
            e.pivot = new Vector2(i == 3 ? 1 : i == 2 ? 0 : 0.5f, i == 1 ? 1 : i == 0 ? 0 : 0.5f);
            edges[i] = GatherUI.Paint(e, null, Color.clear);
        }

        pop = RepairCard.Label(GatherUI.Box("Pop", root, Vector2.zero), 44, FontStyle.Bold);
        pop.color = Gold;
        pop.gameObject.AddComponent<Outline>().effectColor = GatherUI.Dark;
        pop.gameObject.SetActive(false);
    }

    // ---- Bildirim ----

    public void Toast(string text) => queue.Enqueue(text);

    /// <summary>Bekleyenlerin önüne geçen kırmızı uyarı; ekranın kenarları da bir an kızarır.</summary>
    public void Alarm(string text)
    {
        alarm = text;
        toastAge = 99;
        glow = 1;
    }
    string alarm;
    float glow;
    Image toastBack;
    Image[] edges;
    static readonly Color Danger = new Color(0.78f, 0.16f, 0.13f, 0.96f);

    public void Pop(string text, Vector3 at)
    {
        pop.text = text;
        popAt = at;
        popAge = 0;
        pop.gameObject.SetActive(true);
    }

    // ---- Tüccarın listesi ----

    public void ShowOffers()
    {
        panel ??= new OfferPanel(root, look, "Taşıyıcı işçi tut", trade.lines.ConvertAll(l => new OfferPanel.Offer { title = l.Plan.title, icon = l.Plan.icon, now = () => Look(l), hire = () => trade.Hire(l) }));
        panel.Show();
    }

    public void Close() => panel?.Close();

    (string, string, bool, bool) Look(TradeLine l)
    {
        string state = l.Train && l.Train.Due ? TrainKeeper.Minds(l) ? "Bakım ustası trenle ilgileniyor" : "Tren bakım bekliyor" : l.Hired ? VillageNeeds.Low ? "Köy mutsuz, işçi çalışmıyor" : "İşçi malları taşıyor" : !l.Train ? l.Blocked : !l.Producing ? "Üretici henüz gelmedi" : l.Piled + " kasa bekliyor";
        string price = l.Hired ? "Çalışıyor" : VillageNeeds.Low ? "Köy mutsuz" : trade.Level < l.Plan.hireLevel ? "Seviye " + l.Plan.hireLevel : l.Plan.hireCost + " altın";
        return (state, price, trade.CanHire(l), l.Hired);
    }

    // ---- Her kare ----

    void LateUpdate()
    {
        bool started = trade.Trader || trade.Coins > 0 || trade.lines.Exists(l => l.Producing);
        purse.gameObject.SetActive(started);
        if (started)
        {
            coins.text = trade.Coins.ToString();
            level.text = "Seviye " + trade.Level;
            int[] steps = trade.Plan.levels;
            float k = trade.Level >= steps.Length ? 1 : Mathf.InverseLerp(steps[trade.Level - 1], steps[trade.Level], trade.Earned);
            shown = Mathf.MoveTowards(shown, k, Time.deltaTime);
            fill.anchorMax = new Vector2(Mathf.Max(0.1f, shown), 1);
        }

        toastAge += Time.deltaTime;
        glow = Mathf.MoveTowards(glow, 0, Time.deltaTime / 3.4f);
        foreach (Image e in edges)
        {
            e.enabled = glow > 0;
            e.color = new Color(0.9f, 0.12f, 0.08f, 0.75f * Mathf.Abs(Mathf.Sin((1 - glow) * Mathf.PI * 3)));
        }
        if (toastAge > 3.6f && (alarm != null || queue.Count > 0))
        {
            toastAge = alarm != null ? -1.4f : 0; // uyarı daha uzun kalır
            toastBack.color = alarm != null ? Danger : GatherUI.Dark;
            message.text = alarm ?? queue.Dequeue();
            alarm = null;
            toast.sizeDelta = new Vector2(message.preferredWidth + 90, message.preferredHeight + 40);
        }
        toast.gameObject.SetActive(toastAge < 3.4f);
        toast.localScale = Vector3.one * Mathf.SmoothStep(0.6f, 1, (toastAge < 0 ? toastAge + 1.4f : toastAge) / 0.18f) * (toastAge > 3.2f ? Mathf.InverseLerp(3.4f, 3.2f, toastAge) : 1);

        Camera cam = Camera.main;
        if (!cam) return;
        popAge += Time.deltaTime;
        pop.gameObject.SetActive(popAge < 1.1f);
        if (popAge < 1.1f)
        {
            ui.Place((RectTransform)pop.transform.parent, cam, popAt + Vector3.up * (0.5f + popAge * 0.7f));
            pop.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01((1.1f - popAge) * 3));
        }
        if (trade.Trader) panel?.Tick(trade.Trader.transform.position);
        while (gauges.Count < trade.lines.Count)
        {
            TradeLine l = trade.lines[gauges.Count];
            if (gauges.Count == 0 && Raids.Instance) marks.Add(MakeMark(l, false, true)); // en önde: ötekiler ona yer açar
            gauges.Add(MakeGauge(l));
            marks.Add(MakeMark(l, false));
            marks.Add(MakeMark(l, true));
        }
        foreach (Gauge g in gauges) Show(g, cam);
        foreach (Mark m in marks) Show(m, cam);
    }

    // ---- Trenin üstündeki bakım barı ----

    static readonly Color Fine = new Color(0.45f, 0.8f, 0.35f), Worn = new Color(0.93f, 0.32f, 0.24f);

    Gauge MakeGauge(TradeLine line)
    {
        var g = new Gauge { line = line, box = GatherUI.Box("Care", root, new Vector2(150, 34)) };
        g.box.SetAsFirstSibling();
        Image back = GatherUI.Paint(g.box, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        RectTransform track = GatherUI.Box("Track", g.box, new Vector2(100, 14));
        track.anchoredPosition = new Vector2(15, 0);
        GatherUI.Paint(track, look.bar, new Color(1, 1, 1, 0.18f)).type = Image.Type.Sliced;
        g.fill = GatherUI.Box("Fill", track, Vector2.zero);
        g.fill.anchorMin = Vector2.zero;
        g.paint = GatherUI.Paint(g.fill, look.bar, Fine);
        g.paint.type = Image.Type.Sliced;
        RectTransform icon = GatherUI.Box("Wrench", g.box, new Vector2(44, 44));
        icon.anchoredPosition = new Vector2(-56, 0);
        GatherUI.Paint(icon, trade.WrenchIcon, Color.white);
        return g;
    }

    void Show(Gauge g, Camera cam)
    {
        Train t = g.line.Train;
        Vector3 view = t ? cam.WorldToViewportPoint(t.Loco.position + Vector3.up * 1.5f) : Vector3.back;
        bool on = t && !Mines.Inside && view.z > 0 && view.x > 0 && view.x < 1 && view.y > 0 && view.y < 1 && VillageJobs.Has(JobBook.Gift.Wrench);
        g.box.gameObject.SetActive(on);
        if (!on) { if (t) g.shown = t.Wear; return; }
        g.shown = Mathf.MoveTowards(g.shown, t.Wear, Time.deltaTime);
        g.fill.gameObject.SetActive(g.shown > 0.01f);
        g.fill.anchorMax = new Vector2(Mathf.Max(0.14f, g.shown), 1);
        g.paint.color = g.shown < 0.6f ? Color.Lerp(Fine, Gold, g.shown / 0.6f) : Color.Lerp(Gold, Worn, (g.shown - 0.6f) / 0.4f);
        // Tren butonunun üstünde kalır
        g.box.anchoredPosition = Vector2.Scale(new Vector2(view.x - 0.5f, view.y - 0.5f), root.rect.size) + Vector2.up * 80;
        g.box.localScale = Vector3.one * (t.Due ? 1.1f + 0.08f * Mathf.Sin(Time.time * 6) : 1);
    }

    Mark MakeMark(TradeLine line, bool care, bool raid = false)
    {
        var m = new Mark { line = line, care = care, raid = raid, box = GatherUI.Box("Alert", root, new Vector2(92, 92)) };
        m.arrow = GatherUI.Box("Arrow", m.box, Vector2.zero);
        Say(m.arrow, 44, FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(66, 0), Vector2.zero).text = "►";
        m.arrow.GetChild(0).GetComponent<Text>().color = raid ? Danger : Gold;
        GatherUI.Paint(GatherUI.Box("Back", m.box, new Vector2(92, 92)), look.circle, raid ? Danger : GatherUI.Dark);
        GatherUI.Paint(GatherUI.Box("Ring", m.box, new Vector2(92, 92)), look.ring, raid ? Color.white : Gold);
        GatherUI.Paint(GatherUI.Box("Good", m.box, new Vector2(66, 66)), raid ? Raids.Instance.Book.icon : care ? trade.WrenchIcon : line.Plan.icon, Color.white);
        RectTransform dot = GatherUI.Box("Dot", m.box, new Vector2(42, 42));
        dot.anchoredPosition = new Vector2(34, 34);
        GatherUI.Paint(dot, look.circle, new Color(0.9f, 0.3f, 0.24f));
        m.count = Say(dot, 26, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
        return m;
    }

    /// <summary>Yığın ekrandaysa üstünde, değilse ekranın kenarında ok ile gösterilir.</summary>
    void Show(Mark m, Camera cam)
    {
        if (m.raid)
        {
            m.line = Raids.Instance && !Raids.Instance.Guarded ? Raids.Instance.At : null; // korucu varsa çağırmaz
            if (!m.line) { m.box.gameObject.SetActive(false); return; }
        }
        bool on = m.raid ? !Mines.Inside : (m.care ? m.line.Train && m.line.Train.Due && !TrainKeeper.Minds(m.line) : m.line.Alert) && !Mines.Inside && Villager.Player && (Villager.Player.position - m.line.PileAt).sqrMagnitude > (m.care ? 0 : 9);
        m.box.gameObject.SetActive(on);
        if (!on) return;
        m.count.text = m.raid ? Raids.Instance.Remaining.ToString() : m.care ? "!" : m.line.Piled.ToString();
        Vector3 view = cam.WorldToViewportPoint((m.raid ? Raids.Instance.Spot : m.care ? m.line.Train.Loco.position : m.line.PileAt) + Vector3.up * 1.1f);
        Vector2 half = root.rect.size / 2, p = Vector2.Scale(new Vector2(view.x - 0.5f, view.y - 0.5f), root.rect.size);
        if (view.z < 0) p = -p;
        Vector2 limit = half - new Vector2(90, 90);
        float over = Mathf.Max(Mathf.Abs(p.x) / limit.x, Mathf.Abs(p.y) / limit.y);
        bool outside = view.z < 0 || over > 1;
        if ((m.care || m.raid) && !outside) { m.box.gameObject.SetActive(false); return; } // ekrandaki trenin barı ve iskeletin kendisi yeter
        if (outside)
        {
            Vector2 dir = p.normalized;
            p /= Mathf.Max(over, 0.0001f);
            // Köşelerdeki altın, görev ve bırakma butonunun üstüne binmesin
            if (p.y > limit.y - 130) p.y = Mathf.Abs(p.x) < half.x - 480 ? limit.y - 110 : limit.y - 130;
            if (p.x > limit.x - 140 && p.y < -limit.y + 190) p.y = -limit.y + 190;
            if (p.x > half.x - 430 && p.y > half.y - NeedUI.Taken - 60) p.x = half.x - 430; // mutluluk ve istek kartları
            foreach (Mark other in marks) // aynı yöndeki uyarılar yan yana
            {
                if (other == m) break;
                if (other.box.gameObject.activeSelf && (other.box.anchoredPosition - p).magnitude < 100) p += Mathf.Abs(p.x) > limit.x - 5 ? Vector2.down * 104 : Vector2.right * (p.x > 0 ? -104 : 104);
            }
            m.arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }
        m.arrow.gameObject.SetActive(outside);
        m.box.anchoredPosition = p;
        m.box.localScale = Vector3.one * (1 + 0.06f * Mathf.Sin(Time.time * 5));
    }
}
