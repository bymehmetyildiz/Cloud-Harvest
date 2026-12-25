using UnityEngine;
using UnityEngine.UI;

/// <summary>Yıkık yapının üstündeki malzeme listesi: ikon ve 1/3 gibi sayılar.</summary>
public class RepairCard : MonoBehaviour
{
    const float Cell = 104, Pad = 18;

    RepairPlan plan;
    GatherSettings look;
    Font font;
    Text title;
    RectTransform row;
    RepairSite shown;
    Text[] counts = new Text[0];
    Image[] icons = new Image[0];

    static readonly Color Done = new Color(0.5f, 0.92f, 0.42f);

    public static RepairCard Create(Transform canvas, GatherSettings look, RepairPlan plan)
    {
        var r = GatherUI.Box("Repair Card", canvas, Vector2.zero);
        r.pivot = new Vector2(0.5f, 0);
        Image back = GatherUI.Paint(r, look.bar, GatherUI.Dark);
        back.type = Image.Type.Sliced;
        back.pixelsPerUnitMultiplier = 0.3f;
        var card = r.gameObject.AddComponent<RepairCard>();
        card.plan = plan;
        card.look = look;
        card.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        card.title = card.Label(r, 28, FontStyle.Bold);
        card.title.rectTransform.anchorMin = new Vector2(0, 1);
        card.title.rectTransform.anchorMax = Vector2.one;
        card.title.rectTransform.pivot = new Vector2(0.5f, 1);
        card.title.rectTransform.sizeDelta = new Vector2(0, 46);
        card.title.rectTransform.anchoredPosition = new Vector2(0, -4);
        r.gameObject.SetActive(false);
        return card;
    }

    Text Label(Transform parent, int size, FontStyle style)
    {
        var t = GatherUI.Box("Text", parent, Vector2.zero).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    public void Show(RepairSite site)
    {
        if (site != shown) Build(site);
        for (int i = 0; i < counts.Length; i++)
        {
            int have = site.Delivered(i), need = site.Plan.cost[i].amount;
            counts[i].text = have + "/" + need;
            counts[i].color = have >= need ? Done : Color.white;
            icons[i].color = have >= need ? new Color(1, 1, 1, 0.55f) : Color.white;
        }
        gameObject.SetActive(true);
    }

    public void Hide() => gameObject.SetActive(false);

    void Build(RepairSite site)
    {
        shown = site;
        if (row) Destroy(row.gameObject);
        int n = site.Plan.cost.Length;
        title.text = site.Plan.title;
        row = GatherUI.Box("Row", transform, Vector2.zero);
        counts = new Text[n];
        icons = new Image[n];
        for (int i = 0; i < n; i++)
        {
            float x = (i - (n - 1) / 2f) * Cell;
            RectTransform icon = GatherUI.Box("Icon", row, new Vector2(78, 78));
            icon.anchoredPosition = new Vector2(x, 6);
            icons[i] = GatherUI.Paint(icon, plan.IconOf(site.Plan.cost[i].type), Color.white);
            counts[i] = Label(row, 28, FontStyle.Bold);
            counts[i].rectTransform.anchoredPosition = new Vector2(x, -48);
        }
        ((RectTransform)transform).sizeDelta = new Vector2(Mathf.Max(n * Cell, title.preferredWidth) + Pad * 2, 184);
        row.anchoredPosition = new Vector2(0, -14);
    }
}
