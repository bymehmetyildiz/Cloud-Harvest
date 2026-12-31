using UnityEngine;
using UnityEngine.UI;

/// <summary>Dövüşte birinin başının üstünde duran can barı.</summary>
public class HealthBar : MonoBehaviour
{
    RectTransform box;
    Image fill;
    float shown = 1, wanted = 1;

    public static HealthBar Create(GatherUI ui, GatherSettings look, string name, Vector2 size, Color color)
    {
        RectTransform r = GatherUI.Box(name, ui.transform, size);
        r.SetAsFirstSibling();
        Slice(GatherUI.Paint(r, look.bar, GatherUI.Dark));
        RectTransform f = GatherUI.Box("Fill", r, Vector2.zero);
        f.anchorMin = Vector2.zero;
        f.anchorMax = Vector2.one;
        f.offsetMin = Vector2.one * 4;
        f.offsetMax = Vector2.one * -4;
        var b = r.gameObject.AddComponent<HealthBar>();
        b.box = r;
        b.fill = GatherUI.Paint(f, look.bar, color);
        Slice(b.fill);
        r.gameObject.SetActive(false);
        return b;
    }

    static void Slice(Image i)
    {
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 1.2f;
    }

    public void Show(GatherUI ui, Vector3 at, float health)
    {
        if (!gameObject.activeSelf) shown = health;
        gameObject.SetActive(true);
        wanted = health;
        shown = Mathf.MoveTowards(shown, wanted, Time.deltaTime * 2.5f);
        fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, shown), 1);
        Camera cam = Camera.main;
        if (cam) ui.Place(box, cam, at);
    }

    public void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }
}
