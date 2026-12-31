using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>İşçi tutma penceresi: her satırda resim, ad, durum ve ücret butonu. Tüccar ve ilan panosu kullanır.</summary>
public class OfferPanel
{
    public class Offer
    {
        public string title;
        public Sprite icon;
        /// <summary>Durum yazısı, butondaki yazı, basılabilir mi, zaten tutuldu mu.</summary>
        public Func<(string state, string price, bool can, bool done)> now;
        public Action hire;
    }

    class Row { public Offer offer; public Text state, price; public Image button; }

    const float Line = 96;
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f), Green = new Color(0.36f, 0.68f, 0.32f), Grey = new Color(0.36f, 0.4f, 0.47f);

    readonly RectTransform box;
    readonly List<Row> rows = new List<Row>();
    Vector3 at;

    public bool Open => box && box.gameObject.activeSelf;

    public OfferPanel(Transform parent, GatherSettings look, string title, List<Offer> offers, float width = 860)
    {
        box = GatherUI.Box("Offers", parent, new Vector2(width, 130 + Line * offers.Count));
        Image back = GatherUI.Paint(box, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        back.raycastTarget = true;
        float top = box.sizeDelta.y / 2, left = -width / 2, text = width - 430;
        Text head = Say(box, 36, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(-40, top - 42), new Vector2(width - 160, 50));
        head.text = title;
        head.color = Gold;
        RectTransform x = GatherUI.Box("Close", box, new Vector2(64, 64));
        x.anchoredPosition = new Vector2(-left - 50, top - 46);
        Button(x, look.circle, Grey, Close);
        Say(x, 34, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero).text = "X";
        for (int i = 0; i < offers.Count; i++)
        {
            Offer o = offers[i];
            float y = top - 130 - Line * i;
            RectTransform icon = GatherUI.Box("Good", box, new Vector2(80, 80));
            icon.anchoredPosition = new Vector2(left + 60, y);
            GatherUI.Paint(icon, o.icon, Color.white);
            Say(box, 32, FontStyle.Bold, TextAnchor.MiddleLeft, new Vector2(left + 110 + text / 2, y + 18), new Vector2(text, 40)).text = o.title;
            Text state = Say(box, 24, FontStyle.Normal, TextAnchor.MiddleLeft, new Vector2(left + 110 + text / 2, y - 18), new Vector2(text, 34));
            state.color = new Color(1, 1, 1, 0.75f);
            RectTransform b = GatherUI.Box("Hire", box, new Vector2(270, 72));
            b.anchoredPosition = new Vector2(-left - 165, y);
            Image face = Button(b, look.bar, Green, () => o.hire());
            face.type = Image.Type.Sliced;
            face.pixelsPerUnitMultiplier = 0.4f;
            rows.Add(new Row { offer = o, state = state, button = face, price = Say(b, 28, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero) });
        }
        Close();
    }

    static Text Say(Transform parent, int size, FontStyle style, TextAnchor anchor, Vector2 at, Vector2 box)
    {
        Text t = RepairCard.Label(parent, size, style);
        t.alignment = anchor;
        t.rectTransform.sizeDelta = box;
        t.rectTransform.anchoredPosition = at;
        return t;
    }

    static Image Button(RectTransform r, Sprite sprite, Color color, Action click)
    {
        Image i = GatherUI.Paint(r, sprite, color);
        i.raycastTarget = true;
        r.gameObject.AddComponent<GatherUI.PressArea>().Pressed = click;
        return i;
    }

    public void Show()
    {
        box.SetAsLastSibling();
        box.gameObject.SetActive(true);
        Refresh();
    }

    public void Close() => box.gameObject.SetActive(false);

    /// <summary>Açıkken her kare çağrılır; oyuncu uzaklaşınca kapanır.</summary>
    public void Tick(Vector3 owner)
    {
        if (!Open) return;
        Refresh();
        if ((owner - Villager.Player.position).sqrMagnitude > 9) Close();
    }

    void Refresh()
    {
        foreach (Row r in rows)
        {
            var (state, price, can, done) = r.offer.now();
            r.state.text = state;
            r.price.text = price;
            r.button.color = can ? Green : Grey;
            r.price.color = done ? Gold : can ? Color.white : new Color(1, 1, 1, 0.6f);
        }
    }
}
