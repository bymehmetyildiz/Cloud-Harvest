using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Kaynağın üstündeki tıklama butonu, mini can barı ve bırakma butonu. Fare ve dokunmatik aynı butonu kullanır.</summary>
[DefaultExecutionOrder(200)] // kamera yerine oturduktan sonra
public class GatherUI : MonoBehaviour
{
    public event Action Clicked;
    public event Action DropClicked;

    Canvas canvas;
    RectTransform prompt, bar, pulse;
    Image promptIcon, pulseImage, fill;
    GameObject drop;
    RepairCard card;
    Vector3 cardAt;
    Vector3 promptAt, barAt;
    float barUntil, shownFill = 1, wantedFill = 1, promptAge, kick;

    public static readonly Color Dark = new Color(0.16f, 0.2f, 0.27f, 0.92f);
    static readonly Color Full = new Color(0.45f, 0.85f, 0.35f), Mid = new Color(1f, 0.8f, 0.2f), Low = new Color(0.95f, 0.35f, 0.25f);

    public static GatherUI Create(GatherSettings s)
    {
        var go = new GameObject("Gather UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1;
        if (!FindFirstObjectByType<EventSystem>())
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        var ui = go.AddComponent<GatherUI>();
        ui.Build(s);
        return ui;
    }

    void Build(GatherSettings s)
    {
        canvas = GetComponent<Canvas>();
        prompt = Box("Prompt", transform, new Vector2(84, 84));
        pulse = Box("Pulse", prompt, new Vector2(84, 84));
        pulseImage = Paint(pulse, s.ring, Color.white);
        promptIcon = RoundButton(prompt, s, s.tapIcon, () => Clicked?.Invoke());

        bar = Box("Health", transform, new Vector2(96, 18));
        Paint(bar, s.bar, Dark).type = Image.Type.Sliced;
        RectTransform f = Box("Fill", bar, Vector2.zero);
        f.anchorMin = Vector2.zero;
        f.anchorMax = Vector2.one;
        f.offsetMin = new Vector2(4, 4);
        f.offsetMax = new Vector2(-4, -4);
        fill = Paint(f, s.bar, Full);
        fill.type = Image.Type.Sliced;

        RectTransform d = Box("Drop", transform, new Vector2(140, 140));
        d.anchorMin = d.anchorMax = new Vector2(1, 0);
        d.anchoredPosition = new Vector2(-150, 150);
        RoundButton(d, s, s.dropIcon, () => DropClicked?.Invoke());
        drop = d.gameObject;

        prompt.gameObject.SetActive(false);
        bar.gameObject.SetActive(false);
        drop.SetActive(false);
    }

    public static RectTransform Box(string name, Transform parent, Vector2 size)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.sizeDelta = size;
        return r;
    }

    public static Image Paint(RectTransform r, Sprite sprite, Color color)
    {
        var image = r.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public static Image RoundButton(RectTransform r, GatherSettings s, Sprite icon, Action click)
    {
        RectTransform face = Box("Face", r, r.sizeDelta);
        Image back = Paint(face, s.circle, Dark);
        back.raycastTarget = true;
        back.raycastPadding = Vector4.one * -22; // parmak için görünenden geniş alan
        Paint(Box("Edge", face, r.sizeDelta), s.ring, Color.white);
        Image image = Paint(Box("Icon", face, r.sizeDelta * 0.62f), icon, Color.white);
        face.gameObject.AddComponent<PressArea>().Pressed = click;
        return image;
    }

    public void ShowPrompt(Vector3 at, Sprite icon)
    {
        if (!prompt.gameObject.activeSelf || (at - promptAt).sqrMagnitude > 0.01f) promptAge = 0;
        promptAt = at;
        promptIcon.sprite = icon;
        prompt.gameObject.SetActive(true);
    }

    /// <summary>Yıkık yapının malzeme listesi; site boşsa gizlenir.</summary>
    public void ShowRepair(RepairSite site, Vector3 at, GatherSettings look, RepairPlan plan)
    {
        if (!site) { if (card) card.Hide(); return; }
        if (!card) card = RepairCard.Create(transform, look, plan);
        cardAt = at;
        card.Show(site);
    }

    public void HidePrompt() => prompt.gameObject.SetActive(false);

    public void ShowDrop(bool on) { if (drop.activeSelf != on) drop.SetActive(on); }

    /// <summary>Can barını gösterir; vuruş olmazsa 2 sn sonra kaybolur.</summary>
    public void ShowHealth(Vector3 at, float health, bool hit)
    {
        if (!bar.gameObject.activeSelf || (at - barAt).sqrMagnitude > 0.01f) shownFill = hit ? 1 : health;
        barAt = at;
        wantedFill = health;
        barUntil = Time.time + 2f;
        if (hit) kick = 1;
        bar.gameObject.SetActive(true);
    }

    public void HideHealth() => bar.gameObject.SetActive(false);

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (!cam) return;
        if (prompt.gameObject.activeSelf)
        {
            promptAge += Time.deltaTime;
            Place(prompt, cam, promptAt);
            prompt.localScale = Vector3.one * Mathf.SmoothStep(0.4f, 1, promptAge / 0.15f);
            float k = Mathf.Repeat(promptAge, 1.2f) / 1.2f;
            pulse.localScale = Vector3.one * (1 + 0.45f * k);
            pulseImage.color = new Color(1, 1, 1, 0.6f * (1 - k));
        }
        if (card && card.gameObject.activeSelf) // butonun üstünde dursun
            Place((RectTransform)card.transform, cam, cardAt, 62, ((RectTransform)card.transform).sizeDelta);
        if (bar.gameObject.activeSelf)
        {
            if (Time.time > barUntil) { bar.gameObject.SetActive(false); return; }
            Place(bar, cam, barAt);
            kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * 5);
            bar.localScale = Vector3.one * (1 + 0.18f * kick);
            shownFill = Mathf.MoveTowards(shownFill, wantedFill, Time.deltaTime * 2.5f);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.06f, shownFill), 1);
            fill.color = shownFill > 0.5f ? Color.Lerp(Mid, Full, shownFill * 2 - 1) : Color.Lerp(Low, Mid, shownFill * 2);
        }
    }

    /// <summary>Dünya noktasını ekrana taşır, kenardan taşmasını önler.</summary>
    public void Place(RectTransform r, Camera cam, Vector3 at, float lift = 0, Vector2 size = default)
    {
        Vector3 p = cam.WorldToScreenPoint(at);
        float margin = cam.pixelHeight * 0.07f;
        float unit = canvas.scaleFactor;
        float half = Mathf.Max(margin, size.x / 2 * unit + 12);
        p.y += lift * unit;
        p.x = Mathf.Clamp(p.x, half, cam.pixelWidth - half);
        p.y = Mathf.Clamp(p.y, margin, cam.pixelHeight - Mathf.Max(margin, size.y * unit + 12));
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, p, canvas.worldCamera, out Vector2 local))
            r.anchoredPosition = local;
    }

    /// <summary>Basıldığı anda çalışır: kamera kayarken buton parmağın altından kaçsa da dokunuş boşa gitmez.</summary>
    public class PressArea : MonoBehaviour, IPointerDownHandler
    {
        public Action Pressed;
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Pressed?.Invoke();
        }
    }
}
