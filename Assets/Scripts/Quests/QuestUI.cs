using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Yaşlının konuşma kutusu, sol üstte görev hedefi ve başının üstündeki "!" / "?" işareti.</summary>
public class QuestUI : MonoBehaviour, IPointerDownHandler
{
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Done = new Color(0.5f, 0.92f, 0.42f);

    /// <summary>Köşedeki satırlar arada boşluk kalmadan alt alta dizilir.</summary>
    static readonly List<QuestUI> rows = new List<QuestUI>();

    GatherUI ui;
    int row;
    RectTransform panel, tracker, mark;
    Text who, body, goal, sign;
    Action next;
    Vector3 markAt;
    float opened, letters;
    string full = "", head;
    bool wanted;
    int fresh;
    static int turns;

    public bool Open => panel.gameObject.activeSelf;

    public static QuestUI Create(GatherUI ui, GatherSettings look, string speaker, Action next, int row = 0)
    {
        RectTransform root = GatherUI.Box("Quest UI", ui.transform, Vector2.zero);
        root.SetAsFirstSibling(); // butonlar üstte kalsın
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        var q = root.gameObject.AddComponent<QuestUI>();
        q.ui = ui;
        q.next = next;
        q.row = row;
        rows.Add(q);

        q.panel = Card("Dialog", root, look, new Vector2(1000, 210));
        q.panel.anchorMin = q.panel.anchorMax = q.panel.pivot = new Vector2(0.5f, 0);
        q.panel.anchoredPosition = new Vector2(0, 40);
        q.panel.GetComponent<Image>().raycastTarget = true; // dokunuş QuestUI'ye çıkar
        Text who = q.who = RepairCard.Label(q.panel, 32, FontStyle.Bold);
        who.text = speaker;
        who.color = Gold;
        Stretch(who, new Vector2(40, 148), new Vector2(-40, -14), TextAnchor.MiddleLeft);
        q.body = RepairCard.Label(q.panel, 32, FontStyle.Normal);
        q.body.horizontalOverflow = HorizontalWrapMode.Wrap;
        Stretch(q.body, new Vector2(40, 20), new Vector2(-110, -64), TextAnchor.UpperLeft);
        Text more = RepairCard.Label(q.panel, 40, FontStyle.Bold);
        more.text = "►";
        more.color = Gold;
        more.rectTransform.anchorMin = more.rectTransform.anchorMax = new Vector2(1, 0);
        more.rectTransform.anchoredPosition = new Vector2(-56, 48);

        q.tracker = Card("Quest", root, look, new Vector2(420, 64));
        q.tracker.anchorMin = q.tracker.anchorMax = q.tracker.pivot = new Vector2(0, 1);
        q.tracker.anchoredPosition = new Vector2(36, -36 - 76 * row);
        q.goal = RepairCard.Label(q.tracker, 28, FontStyle.Bold);
        Stretch(q.goal, new Vector2(28, 0), new Vector2(-28, 0), TextAnchor.MiddleLeft);

        q.mark = GatherUI.Box("Mark", root, new Vector2(64, 64));
        GatherUI.Paint(q.mark, look.circle, GatherUI.Dark);
        q.sign = RepairCard.Label(q.mark, 50, FontStyle.Bold);
        q.sign.color = Gold;

        q.panel.gameObject.SetActive(false);
        q.tracker.gameObject.SetActive(false);
        q.mark.gameObject.SetActive(false);
        return q;
    }

    void OnDestroy() => rows.Remove(this);

    static RectTransform Card(string name, Transform parent, GatherSettings look, Vector2 size)
    {
        RectTransform r = GatherUI.Box(name, parent, size);
        Image back = GatherUI.Paint(r, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        return r;
    }

    static void Stretch(Text t, Vector2 min, Vector2 max, TextAnchor anchor)
    {
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = min;
        t.rectTransform.offsetMax = max;
        t.alignment = anchor;
    }

    public void Say(string text, string speaker = null)
    {
        if (speaker != null) who.text = speaker;
        full = text;
        letters = 0;
        opened = Time.unscaledTime;
        body.text = "";
        // Dar ekranda sağ alttaki bırakma butonuna binmesin
        float wide = ((RectTransform)transform).rect.width;
        panel.sizeDelta = new Vector2(Mathf.Min(1000, wide - 480), panel.sizeDelta.y);
        panel.gameObject.SetActive(true);
    }

    public void Close() => panel.gameObject.SetActive(false);

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || Time.unscaledTime - opened < 0.2f) return;
        if (letters < full.Length) letters = full.Length; // önce yazının tamamı çıkar
        else next();
    }

    /// <summary>text boşsa işaret gizlenir.</summary>
    public void Mark(string text, Vector3 at)
    {
        mark.gameObject.SetActive(text != null);
        markAt = at;
        if (text != null) sign.text = text;
    }

    public void Track(string title, int have, int need)
    {
        bool done = have >= need;
        Track(title == null ? null : done ? title + "  ✓ Yaşlıya dön" : need > 1 ? title + "  " + have + "/" + need : title, done);
    }

    /// <summary>Köşedeki hedef satırı; boşsa gizlenir.</summary>
    public void Track(string line, bool done = false)
    {
        wanted = line != null;
        if (!wanted) { tracker.gameObject.SetActive(false); head = null; return; }
        // Sayaç ilerleyince değil, iş değişince öne geçer
        string start = line.TrimEnd('%', '/', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ');
        if (start != head) { head = start; fresh = ++turns; }
        if (goal.text == line) return;
        goal.text = line;
        goal.color = done ? Done : Color.white;
        tracker.sizeDelta = new Vector2(goal.preferredWidth + 56, tracker.sizeDelta.y);
    }

    void LateUpdate()
    {
        if (Open && letters < full.Length)
        {
            letters += Time.unscaledDeltaTime * 60;
            int n = Mathf.Min(full.Length, (int)letters);
            body.text = full.Substring(0, n) + "<color=#00000000>" + full.Substring(n) + "</color>"; // satırlar yazılırken kaymasın
        }
        // Köşede yaşlının görevinin altında tek köylü satırı durur: en son yeni bir şey söyleyeninki
        bool show = wanted && (row == 0 || !rows.Exists(q => q.row > 0 && q.wanted && q.fresh > fresh));
        if (tracker.gameObject.activeSelf != show) tracker.gameObject.SetActive(show);
        if (show)
        {
            int above = 0;
            foreach (QuestUI q in rows) if (q.row < row && q.tracker.gameObject.activeSelf) above++;
            tracker.anchoredPosition = new Vector2(36, -36 - 76 * above);
        }
        Camera cam = Camera.main;
        if (mark.gameObject.activeSelf && cam)
        {
            Vector3 p = cam.WorldToScreenPoint(markAt);
            bool seen = p.z > 0 && p.x > 0 && p.y > 0 && p.x < cam.pixelWidth && p.y < cam.pixelHeight;
            mark.localScale = Vector3.one * (seen ? 1 + 0.08f * Mathf.Sin(Time.time * 5) : 0);
            if (seen) ui.Place(mark, cam, markAt);
        }
    }
}
