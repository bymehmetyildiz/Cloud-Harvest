using System.Collections;
using UnityEngine;

/// <summary>
/// Testere adacığına inen ahşap asansör. Mekanizmanın kolu eksiktir; kol bulunup takılınca platform iner çıkar.
/// Oyuncu platformda değilken platform onun bulunduğu kata kendisi gelir.
/// </summary>
public class Lift : MonoBehaviour
{
    const float Speed = 1.3f, Tilt = 32, Half = 1.05f;

    public bool Fitted { get; private set; }
    public bool Moving { get; private set; }
    public Vector3 Mechanism => socket.position;
    public float Y => platform.position.y;

    [SerializeField] Transform platform, frame;
    [Tooltip("Platformun indiği yükseklik")]
    [SerializeField] Transform lowerStop;
    Transform socket, handle;
    Transform[] ropes, pulleys;
    Player player;
    FallGuard guard;
    GameObject handleModel;
    float up, down, top;

    public static Lift Create(CampPlan plan, Transform parent)
    {
        var l = new GameObject("Lift").AddComponent<Lift>();
        l.transform.SetParent(parent);
        l.transform.position = plan.lift;
        l.frame = Camp.Spawn(plan.liftFrame, plan.lift, Quaternion.identity, l.transform).transform;
        l.platform = Camp.Spawn(plan.liftPlatform, plan.lift, Quaternion.identity, l.transform).transform;
        l.lowerStop = new GameObject("Lower Stop").transform;
        l.lowerStop.SetParent(l.transform);
        l.lowerStop.position = new Vector3(plan.lift.x, plan.liftDown, plan.lift.z);
        l.Setup();
        return l;
    }

    public void Begin(CampPlan plan, Player player, FallGuard guard)
    {
        this.player = player;
        this.guard = guard;
        handleModel = plan.leverHandle;
        Setup();
    }

    void Setup()
    {
        up = platform.position.y;
        down = lowerStop.position.y;
        socket = platform.Find("Socket");
        pulleys = new[] { frame.Find("Pulley_1"), frame.Find("Pulley_2") };
        ropes = new[] { platform.Find("Rope_1"), platform.Find("Rope_2") };
        top = pulleys[0].position.y;
        Place(up);
    }

    public bool Aboard
    {
        get
        {
            Vector3 d = player.transform.position - platform.position;
            return Mathf.Abs(d.x) < Half && Mathf.Abs(d.z) < Half && Mathf.Abs(d.y) < 0.5f;
        }
    }

    void Place(float y)
    {
        float turn = (y - platform.position.y) / 0.11f * Mathf.Rad2Deg;
        platform.position = new Vector3(platform.position.x, y, platform.position.z);
        foreach (Transform p in pulleys) p.Rotate(0, 0, turn, Space.World);
        foreach (Transform r in ropes) r.localScale = new Vector3(1, top - r.position.y, 1);
    }

    /// <summary>Bulunan kolu mekanizmaya takar.</summary>
    public IEnumerator Fit()
    {
        Fitted = true;
        Moving = true;
        handle = Instantiate(handleModel, socket).transform;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.45f)
        {
            handle.localPosition = Vector3.up * 0.7f * (1 - t) * (1 - t);
            handle.localRotation = Quaternion.Euler(0, 0, Tilt);
            yield return null;
        }
        handle.localPosition = Vector3.zero;
        PlayerGathering.Effect(player.gathering.Plan ? player.gathering.Plan.dust : null, socket.position, 0.3f);
        yield return new WaitForSeconds(0.35f);
        Moving = false;
    }

    /// <summary>Kayıttan: kol zaten takılı.</summary>
    public void Restore()
    {
        Fitted = true;
        handle = Instantiate(handleModel, socket).transform;
        handle.localRotation = Quaternion.Euler(0, 0, Tilt);
    }

    /// <summary>Kol çekilir, platform üstündekiyle birlikte öbür kata gider.</summary>
    public IEnumerator Ride()
    {
        if (Moving) yield break;
        Moving = true;
        player.stateMachine.ChangeState(player.rideState);
        yield return Travel(Y < (up + down) / 2, true);
        Vector3 at = player.transform.position;
        player.transform.position = new Vector3(at.x, Y + 0.05f, at.z);
        Physics.SyncTransforms();
        player.stateMachine.ChangeState(player.idleState);
        Moving = false;
    }

    IEnumerator Call(bool rise)
    {
        Moving = true;
        yield return Travel(rise, false);
        Moving = false;
    }

    IEnumerator Travel(bool rise, bool carry)
    {
        float from = Y, to = rise ? up : down, long_ = Mathf.Abs(to - from) / Speed + 0.6f;
        Quaternion a = handle.localRotation, b = Quaternion.Euler(0, 0, rise ? Tilt : -Tilt);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f) { handle.localRotation = Quaternion.Slerp(a, b, t); yield return null; }
        handle.localRotation = b;
        guard.Deep |= carry;
        for (float t = 0; t < 1; t += Time.deltaTime / long_)
        {
            float before = Y;
            Place(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t)));
            if (carry) player.transform.position += Vector3.up * (Y - before);
            yield return null;
        }
        float last = Y;
        Place(to);
        if (carry) player.transform.position += Vector3.up * (Y - last);
        Physics.SyncTransforms();
    }

    void Update()
    {
        if (!player || Moving || guard.Over) return;
        bool high = player.transform.position.y > (up + down) / 2;
        if (high && player.controller.enabled && player.controller.isGrounded) guard.Deep = false;
        // Yukarıda kalan oyuncunun platformu geri gelir (ör. aşağıdan düşüp yeniden başlayınca)
        if (Fitted && !Aboard && high && Y < up - 0.1f && !guard.Deep) StartCoroutine(Call(true));
    }
}
