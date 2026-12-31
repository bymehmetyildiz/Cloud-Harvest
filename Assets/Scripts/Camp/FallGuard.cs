using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Uçurumdan düşen oyuncu için "Oyun bitti" ekranı; "Tekrar dene" bulunduğu adanın başına döndürür, yaptıkları kalır.</summary>
public class FallGuard : MonoBehaviour
{
    const float DeadBelow = -0.6f, DeepBelow = -4f;

    public bool Over { get; private set; }
    /// <summary>Oyuncu asansörle aşağıdaki adacığa indi; düşme sınırı daha aşağıdadır.</summary>
    public bool Deep { get; set; }
    /// <summary>Düşünce dönülecek yer.</summary>
    public Vector3 Home { get; private set; }

    Player player;
    PlayerGathering gathering;
    CinemachineCamera cam;
    Transform focus;
    GameObject screen;
    CanvasGroup fade;
    Text title, body;
    System.Action risen;
    Vector3? back;
    readonly Dictionary<Transform, Vector3> homes = new Dictionary<Transform, Vector3>();

    public static FallGuard Begin(PlayerGathering gathering)
    {
        var g = gathering.gameObject.AddComponent<FallGuard>();
        g.gathering = gathering;
        g.player = gathering.GetComponent<Player>();
        g.cam = FindFirstObjectByType<CinemachineCamera>();
        g.Home = gathering.transform.position;
        return g;
    }

    void Update()
    {
        PlayerState s = player.stateMachine.currentState;
        if (Over || s == player.rideState || s == player.climbState || s == player.fallState) return;
        if (transform.position.y < (Deep ? DeepBelow : DeadBelow)) { StartCoroutine(Fall()); return; }
        if (player.controller.isGrounded) Remember();
    }

    /// <summary>Yeni bir adaya ilk ayak basılan yer o adanın başlangıcıdır; köprü ve raylar sayılmaz.</summary>
    void Remember()
    {
        if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1, ~(1 << WorldEdge.RimLayer), QueryTriggerInteraction.Ignore)) return;
        Transform root = hit.transform.root;
        if (homes.TryGetValue(root, out Vector3 at)) { Home = at; return; }
        if (hit.transform == root) return;
        for (Transform t = hit.transform; t != root; t = t.parent)
            if (t.name.StartsWith("Bridge") || t.name.StartsWith("Pier") || t.name.Contains("Rail") || t.name.Contains("Viaduct") || t.name.StartsWith("Branch")) return;
        if (!root.name.EndsWith("Island") && !root.name.EndsWith("Area")) return;
        homes[root] = Home = homes.Count == 0 ? Home : transform.position; // ilk ada: oyunun başladığı yer
    }

    IEnumerator Fall()
    {
        Over = true;
        if (cam) cam.Follow = null;
        player.stateMachine.ChangeState(player.fallState);
        yield return Ask(0.9f, "Oyun bitti", "Bulutların arasına düştün.\nYaptıkların duruyor, adanın başından devam edebilirsin.");
    }

    /// <summary>Dövüşte yenildi: aynı ekran başka sözlerle; tekrar deneyince risen çalışır.</summary>
    public void Lose(string head, string text, System.Action risen, Vector3? back = null)
    {
        if (Over) return;
        this.back = back;
        Over = true;
        this.risen = risen;
        StartCoroutine(Ask(1.6f, head, text));
    }

    IEnumerator Ask(float wait, string head, string text)
    {
        yield return new WaitForSeconds(wait);
        if (!screen) Build();
        title.text = head;
        body.text = text;
        screen.SetActive(true);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f) { fade.alpha = t; yield return null; }
        fade.alpha = 1;
    }

    void Retry()
    {
        if (!Over || fade.alpha < 1) return;
        screen.SetActive(false);
        Vector3 wish = back ?? Home;
        back = null;
        Vector3 at = WalkPaths.Nearest(wish, 3, out Vector3 free) ? free : wish;
        Place(at, 180);
        player.StopFalling();
        player.stateMachine.ChangeState(player.idleState);
        if (cam) { cam.Follow = transform; cam.PreviousStateIsValid = false; }
        Over = false;
        risen?.Invoke();
        risen = null;
        PlayerGathering.Effect(gathering.Plan ? gathering.Plan.dust : null, at + Vector3.up * 0.4f, 0.6f);
    }

    /// <summary>Maden kapısından geçiş: oyuncuyu ve kamerayı bir anda taşır.</summary>
    public void Send(Vector3 at, float yaw)
    {
        player.controller.enabled = false;
        Place(at, yaw);
        player.controller.enabled = true;
        player.StopFalling();
        if (cam) { cam.Follow = transform; cam.PreviousStateIsValid = false; }
    }

    void Place(Vector3 at, float yaw)
    {
        transform.SetPositionAndRotation(at + Vector3.up * 0.05f, Quaternion.Euler(0, yaw, 0));
        Physics.SyncTransforms();
    }

    public void Store(SaveData.PlayerPart d)
    {
        d.home = Home;
        d.homes.Clear();
        foreach (KeyValuePair<Transform, Vector3> h in homes) if (h.Key) d.homes.Add(new SaveData.Place { name = h.Key.name, at = h.Value });
    }

    /// <summary>Oyuncuyu kayıttaki yerine koyar; orası artık doluysa en yakın boş yere.</summary>
    public void Restore(SaveData.PlayerPart d)
    {
        Home = d.home;
        foreach (SaveData.Place p in d.homes)
        {
            GameObject root = GameObject.Find("/" + p.name);
            if (root) homes[root.transform] = p.at;
        }
        Vector3 at = d.at;
        bool floor = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        bool taken = false;
        foreach (Collider c in Physics.OverlapCapsule(at + Vector3.up * 0.6f, at + Vector3.up * 1.1f, 0.2f, ~0, QueryTriggerInteraction.Ignore)) taken |= c != player.controller;
        if ((!floor || taken) && !WalkPaths.Nearest(at, 4, out at)) at = Home;
        player.controller.enabled = false;
        Place(at, d.yaw);
        player.controller.enabled = true;
        if (cam) cam.PreviousStateIsValid = false;
    }

    /// <summary>Kamera kısa süre başka bir yere bakar.</summary>
    public IEnumerator Show(Vector3 at, float seconds)
    {
        if (!cam || Over) yield break;
        if (!focus) focus = new GameObject("Camera Focus").transform;
        focus.position = at;
        cam.Follow = focus;
        yield return new WaitForSeconds(seconds);
        if (!Over && cam.Follow == focus) cam.Follow = transform;
    }

    void Build()
    {
        GatherSettings look = gathering.settings;
        RectTransform r = GatherUI.Box("Game Over", gathering.UI.transform, Vector2.zero);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        GatherUI.Paint(r, null, new Color(0.07f, 0.1f, 0.16f, 0.86f)).raycastTarget = true;
        fade = r.gameObject.AddComponent<CanvasGroup>();
        title = Label(r, 110, FontStyle.Bold, 130, "");
        title.color = new Color(1f, 0.82f, 0.3f);
        body = Label(r, 40, FontStyle.Normal, 20, "");
        RectTransform b = GatherUI.Box("Retry", r, new Vector2(420, 110));
        b.anchoredPosition = new Vector2(0, -150);
        Image face = GatherUI.Paint(b, look.bar, new Color(0.36f, 0.68f, 0.32f));
        face.type = Image.Type.Sliced;
        face.pixelsPerUnitMultiplier = 0.3f;
        face.raycastTarget = true;
        b.gameObject.AddComponent<GatherUI.PressArea>().Pressed = Retry;
        Label(b, 44, FontStyle.Bold, 0, "Tekrar dene");
        screen = r.gameObject;
    }

    static Text Label(Transform parent, int size, FontStyle style, float y, string text)
    {
        Text t = RepairCard.Label(parent, size, style);
        t.alignment = TextAnchor.MiddleCenter;
        t.rectTransform.anchoredPosition = new Vector2(0, y);
        t.text = text;
        return t;
    }
}
