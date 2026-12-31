using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Sağ üstte köyün mutluluğu ve bekleyen istekler; bahçede parsellerin üstünde ne istediği.</summary>
[DefaultExecutionOrder(205)]
public class NeedUI : MonoBehaviour
{
    static readonly Color Green = new Color(0.45f, 0.82f, 0.35f), Yellow = new Color(1f, 0.8f, 0.24f), Red = new Color(0.94f, 0.36f, 0.27f);

    class Chip { public RectTransform box, fill; public Image back, icon, bar; public Text name, count; }

    /// <summary>Sağ üst köşede kartların kapladığı yükseklik; uyarı işaretleri buraya binmesin.</summary>
    public static float Taken { get; private set; }

    GatherUI ui;
    GatherSettings look;
    VillageNeeds village;
    RectTransform root, card, fill;
    Image face, bar;
    RectTransform goal;
    readonly Sprite[] faces = new Sprite[3];
    readonly List<Chip> chips = new List<Chip>();
    readonly List<Image> hints = new List<Image>();
    float shown = -1, lastMood, kick;

    public static NeedUI Create(GatherUI ui, GatherSettings look, VillageNeeds village)
    {
        RectTransform r = GatherUI.Box("Need UI", ui.transform, Vector2.zero);
        r.SetAsFirstSibling();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        var n = r.gameObject.AddComponent<NeedUI>();
        n.ui = ui;
        n.look = look;
        n.village = village;
        n.root = r;
        n.Build();
        return n;
    }

    void OnDestroy() => Taken = 0;

    RectTransform Card(string name, Vector2 size, float y, out Image back)
    {
        RectTransform r = GatherUI.Box(name, root, size);
        r.anchorMin = r.anchorMax = r.pivot = Vector2.one;
        r.anchoredPosition = new Vector2(-36, y);
        back = GatherUI.Paint(r, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        return r;
    }

    RectTransform Bar(Transform parent, Vector2 at, Vector2 size, out Image paint)
    {
        RectTransform b = GatherUI.Box("Bar", parent, size);
        b.anchoredPosition = at;
        GatherUI.Paint(b, look.bar, new Color(1, 1, 1, 0.18f)).type = Image.Type.Sliced;
        RectTransform f = GatherUI.Box("Fill", b, Vector2.zero);
        f.anchorMin = Vector2.zero;
        paint = GatherUI.Paint(f, look.bar, Green);
        paint.type = Image.Type.Sliced;
        return f;
    }

    static Text Say(Transform parent, int size, TextAnchor anchor, Vector2 at, float width)
    {
        Text t = RepairCard.Label(parent, size, FontStyle.Bold);
        t.alignment = anchor;
        t.rectTransform.sizeDelta = new Vector2(width, 40);
        t.rectTransform.anchoredPosition = at;
        return t;
    }

    void Build()
    {
        card = Card("Mood", new Vector2(330, 88), -140, out _);
        RectTransform f = GatherUI.Box("Face", card, new Vector2(64, 64));
        f.anchoredPosition = new Vector2(-118, 0);
        face = GatherUI.Paint(f, null, Color.white);
        Say(card, 26, TextAnchor.MiddleLeft, new Vector2(38, 16), 220).text = "Köy mutluluğu";
        fill = Bar(card, new Vector2(33, -17), new Vector2(210, 20), out bar);
        // İşçi almanın açılacağı yer
        goal = GatherUI.Box("Hire Mark", fill.parent, new Vector2(6, 32));
        goal.anchorMin = goal.anchorMax = new Vector2(village.Book.hireMood / 100, 0.5f);
        goal.anchoredPosition = Vector2.zero;
        GatherUI.Paint(goal, null, new Color(1f, 0.82f, 0.3f));
        for (int i = 0; i < 3; i++) faces[i] = Smile(i == 0 ? Red : i == 1 ? Yellow : Green, i - 1);

        for (int i = 0; i < village.states.Count; i++)
        {
            var c = new Chip();
            c.box = Card("Need", new Vector2(330, 70), 0, out c.back);
            RectTransform icon = GatherUI.Box("Icon", c.box, new Vector2(58, 58));
            icon.anchoredPosition = new Vector2(-118, 0);
            c.icon = GatherUI.Paint(icon, null, Color.white);
            c.name = Say(c.box, 26, TextAnchor.MiddleLeft, new Vector2(38, 12), 220);
            c.count = Say(c.box, 26, TextAnchor.MiddleRight, new Vector2(33, 12), 210);
            c.fill = Bar(c.box, new Vector2(33, -17), new Vector2(210, 12), out c.bar);
            chips.Add(c);
        }
        foreach (GardenBed _ in village.beds)
        {
            RectTransform h = GatherUI.Box("Bed Hint", root, new Vector2(70, 70));
            GatherUI.Paint(h, look.circle, GatherUI.Dark);
            hints.Add(GatherUI.Paint(GatherUI.Box("Icon", h, new Vector2(52, 52)), null, Color.white));
        }
    }

    /// <summary>mood: -1 asık, 0 düz, 1 gülen yüz.</summary>
    static Sprite Smile(Color skin, int mood)
    {
        const int N = 96;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        Color ink = new Color(0.2f, 0.16f, 0.16f);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N * 2 - 1, v = (y + 0.5f) / N * 2 - 1;
                float eye = new Vector2((Mathf.Abs(u) - 0.33f) / 0.8f, v - 0.22f).magnitude - 0.14f;
                float q = Mathf.Clamp(u, -0.42f, 0.42f);
                float lip = new Vector2(u - q, v + 0.34f - mood * (q * q * 1.5f - 0.13f)).magnitude - 0.065f;
                float line = Mathf.Clamp01(-Mathf.Min(eye, lip) * N / 2 + 0.5f);
                float round = new Vector2(u, v).magnitude;
                Color c = Color.Lerp(Color.Lerp(skin * 0.72f, skin, Mathf.Clamp01((0.86f - round) * N / 2)), ink, line);
                c.a = Mathf.Clamp01((0.97f - round) * N / 2);
                px[y * N + x] = c;
            }
        t.SetPixels(px);
        t.Apply(true, true);
        return Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one / 2);
    }

    void LateUpdate()
    {
        bool on = village.Shown && !Mines.Inside;
        card.gameObject.SetActive(on);
        float y = -236;
        if (on)
        {
            float mood = village.Mood;
            goal.gameObject.SetActive(village.Started && VillageHelpers.Instance && !VillageHelpers.Instance.Hiring);
            if (shown < 0) shown = lastMood = mood;
            if (mood > lastMood + 1) kick = 1;
            lastMood = mood;
            shown = Mathf.MoveTowards(shown, mood, Time.deltaTime * 25);
            fill.anchorMax = new Vector2(Mathf.Max(0.09f, shown / 100), 1);
            int k = mood < village.Book.low ? 0 : mood < village.Book.high ? 1 : 2;
            bar.color = k == 0 ? Red : k == 1 ? Yellow : Green;
            face.sprite = faces[k];
            kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * 2);
            face.transform.localScale = Vector3.one * (1 + 0.35f * Mathf.Sin(kick * Mathf.PI) + (k == 0 ? 0.05f * Mathf.Sin(Time.time * 6) : 0));
        }
        for (int i = 0; i < chips.Count; i++)
        {
            VillageNeeds.State s = village.states[i];
            Chip c = chips[i];
            bool show = on && village.Calls(s);
            c.box.gameObject.SetActive(show);
            if (!show) continue;
            c.box.anchoredPosition = new Vector2(-36, y);
            y -= 78;
            c.icon.sprite = village.Book.IconOf(s.Ask.item);
            c.name.text = village.NameOf(s);
            c.count.text = s.given + "/" + s.Ask.amount;
            float left = Mathf.Clamp01(s.left / village.Patience(s));
            c.fill.anchorMax = new Vector2(Mathf.Max(0.06f, left), 1);
            c.bar.color = left < 0.3f ? Red : left < 0.6f ? Yellow : Green;
            c.back.color = s.Late ? Color.Lerp(GatherUI.Dark, new Color(0.62f, 0.16f, 0.14f, 0.95f), 0.6f + 0.4f * Mathf.Sin(Time.time * 4)) : GatherUI.Dark;
        }
        Taken = on ? -y : 0;

        Camera cam = Camera.main;
        for (int i = 0; i < hints.Count; i++)
        {
            GardenBed b = village.beds[i];
            var box = (RectTransform)hints[i].transform.parent;
            Vector3 d = Villager.Player ? Villager.Player.position - b.Plot.center : Vector3.one * 99;
            float away = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));
            CollectibleType? want = cam && away < 10 && away > b.Plot.extents.x + 1.2f ? village.Hint(b) : null; // yanındayken buton çıkar
            box.gameObject.SetActive(want != null);
            if (want == null) continue;
            hints[i].sprite = village.Book.IconOf(want.Value);
            ui.Place(box, cam, b.Plot.center + Vector3.up * (1.3f + 0.06f * Mathf.Sin(Time.time * 3)));
        }
    }
}
