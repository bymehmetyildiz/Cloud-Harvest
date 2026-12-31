using UnityEngine;
using UnityEngine.UI;

/// <summary>Sol üstteki görev listesi ve sıradaki hedefin üstündeki işaret.</summary>
[DefaultExecutionOrder(205)]
public class CampQuestUI : MonoBehaviour
{
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Done = new Color(0.55f, 0.92f, 0.45f, 0.75f);

    const float Row = 40;

    GatherUI ui;
    RectTransform card, mark;
    Text[] lines;
    string[] titles;
    Vector3 target;
    bool marked;
    float leave = -1;

    public static CampQuestUI Create(GatherUI ui, GatherSettings look, string[] titles)
    {
        RectTransform root = GatherUI.Box("Camp Quests", ui.transform, Vector2.zero);
        root.SetAsFirstSibling();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        var q = root.gameObject.AddComponent<CampQuestUI>();
        q.ui = ui;
        q.titles = titles;

        q.card = GatherUI.Box("List", root, new Vector2(100, 76 + Row));
        q.card.anchorMin = q.card.anchorMax = q.card.pivot = new Vector2(0, 1);
        q.card.anchoredPosition = new Vector2(36, -36);
        Image back = GatherUI.Paint(q.card, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        Line(q.card, 30, -34, "Görevler").color = Gold;
        q.lines = new Text[titles.Length];
        float wide = 0;
        for (int i = 0; i < titles.Length; i++)
        {
            q.lines[i] = Line(q.card, 26, -78 - Row * i, "► " + titles[i]);
            wide = Mathf.Max(wide, q.lines[i].preferredWidth);
        }
        q.card.sizeDelta = new Vector2(wide + 60, q.card.sizeDelta.y);

        q.mark = GatherUI.Box("Target", root, new Vector2(60, 60));
        GatherUI.Paint(q.mark, look.circle, GatherUI.Dark);
        Text sign = RepairCard.Label(q.mark, 46, FontStyle.Bold);
        sign.text = "!";
        sign.color = Gold;
        return q;
    }

    static Text Line(RectTransform card, int size, float y, string text)
    {
        Text t = RepairCard.Label(card, size, FontStyle.Bold);
        t.alignment = TextAnchor.MiddleLeft;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0, 1);
        t.rectTransform.sizeDelta = new Vector2(900, 40);
        t.rectTransform.anchoredPosition = new Vector2(28, y + 20);
        t.text = text;
        return t;
    }

    /// <summary>current: sıradaki görev; hepsi bittiyse liste kısa süre sonra kapanır.</summary>
    public void Refresh(bool[] done, int current, bool mark, Vector3 at)
    {
        marked = mark;
        target = at;
        for (int i = 0; i < lines.Length; i++)
        {
            lines[i].gameObject.SetActive(done[i] || i == current); // sonrakiler gizli kalır
            lines[i].text = (done[i] ? "✓ " : "► ") + titles[i];
            lines[i].color = done[i] ? Done : Color.white;
        }
        card.sizeDelta = new Vector2(card.sizeDelta.x, 76 + Row * Mathf.Min(current + 1, titles.Length));
        if (current >= titles.Length && leave < 0) leave = Time.time + 5;
    }

    void LateUpdate()
    {
        if (leave > 0 && Time.time > leave) { Destroy(gameObject); return; }
        Camera cam = Camera.main;
        Vector3 d = Villager.Player ? target - Villager.Player.position : Vector3.zero;
        d.y = 0;
        bool on = cam && marked && leave < 0 && d.magnitude > 2.5f;
        mark.gameObject.SetActive(on);
        if (!on) return;
        ui.Place(mark, cam, target + Vector3.up * 1.9f);
        // Görev listesinin altında kalmasın
        Vector2 half = ((RectTransform)transform).rect.size / 2, p = mark.anchoredPosition;
        if (p.x < -half.x + card.sizeDelta.x + 80 && p.y > half.y - card.sizeDelta.y - 80) p.y = half.y - card.sizeDelta.y - 80;
        mark.anchoredPosition = p;
        mark.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(Time.time * 5));
    }
}
