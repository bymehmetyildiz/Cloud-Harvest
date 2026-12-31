using UnityEngine;

/// <summary>
/// Fırtınada raydan çıkmış tren. İngiliz anahtarının her çevirişinde bir parça yerine oturur: lokomotif, vagon, kopan teker.
/// Sahnede Broken_Trains altında durur ve elle taşınabilir; tamir edilince hattın gerçek treni yerini alır.
/// </summary>
public class TrainWreck : MonoBehaviour, IWrenchJob
{
    public const int Turns = 6;

    [Tooltip("Hangi hattın treni? (TradePlan'daki route)")]
    public string route;
    public Transform loco, wagon;
    [Tooltip("Yere düşmüş teker")]
    public Transform wheel;
    [Tooltip("Lokomotifte o tekerin yeri; tamir bitene kadar gizli")]
    public Transform axle;

    /// <summary>Şu ana kadarki anahtar çevirme sayısı.</summary>
    public int Done { get; private set; }
    public bool Broken => Done < Turns;
    /// <summary>Son parça da yerine oturdu; tren kalkabilir.</summary>
    public bool Ready => !Broken && Time.time > settled;

    struct Pose { public Vector3 at; public Quaternion turn; }

    Pose locoLost, wagonLost, wheelLost, locoHome, wagonHome;
    float settled = -1, jolt;
    ParticleSystem smoke;

    public void Begin(WagonRoute line)
    {
        locoLost = Of(loco);
        wagonLost = Of(wagon);
        wheelLost = Of(wheel);
        Train.HomePose(line, false, out locoHome.at, out locoHome.turn);
        Train.HomePose(line, true, out wagonHome.at, out wagonHome.turn);
        smoke = loco.GetComponentInChildren<ParticleSystem>();
        Show(1);
    }

    static Pose Of(Transform t) => new Pose { at = t.position, turn = t.rotation };

    /// <summary>Kayıttaki haline animasyonsuz getirir.</summary>
    public void Restore(int done)
    {
        Done = Mathf.Clamp(done, 0, Turns);
        Show(1);
    }

    public Vector3 Heart => loco.position;

    /// <summary>Anahtar bir kez çevrildi.</summary>
    public void Turn()
    {
        if (Broken) Done++;
        jolt = 1;
        settled = Time.time + 0.9f;
    }

    /// <summary>Üstünde çalışılan parça.</summary>
    public Transform Part => Done < 2 ? loco : Done < 4 ? wagon : loco;

    void Update()
    {
        if (settled < 0 || Time.time > settled + 0.5f) return;
        jolt = Mathf.MoveTowards(jolt, 0, Time.deltaTime * 3);
        Show(1 - Mathf.Exp(-9 * Time.deltaTime));
    }

    void Show(float k)
    {
        Ease(loco, locoLost, locoHome, Mathf.Clamp01(Done / 2f), k);
        Ease(wagon, wagonLost, wagonHome, Mathf.Clamp01((Done - 2) / 2f), k);
        bool on = Done >= Turns;
        Ease(wheel, wheelLost, Of(axle), Mathf.Clamp01(Done - 4), k);
        wheel.gameObject.SetActive(!on);
        axle.gameObject.SetActive(on);
        if (!smoke) return;
        // Bozukken kazan soğuktur, bacası tütmez
        ParticleSystem.EmissionModule e = smoke.emission;
        e.rateOverTime = on ? 0.8f : 0;
        if (!on) smoke.Clear();
    }

    /// <summary>Parça yerine giderken hafifçe kalkar ve sarsılır.</summary>
    void Ease(Transform t, Pose from, Pose to, float done, float k)
    {
        Vector3 at = Vector3.Lerp(from.at, to.at, done);
        Quaternion turn = Quaternion.Slerp(from.turn, to.turn, done);
        if (done > 0 && done < 1) at += Vector3.up * 0.06f;
        if (jolt > 0 && t == Part) turn *= Quaternion.Euler(0, 0, 3 * jolt * Mathf.Sin(Time.time * 45));
        t.SetPositionAndRotation(Vector3.Lerp(t.position, at, k), Quaternion.Slerp(t.rotation, turn, k));
    }

    /// <summary>Oyuncuya en yakın kenar; yükseklik sayılmaz.</summary>
    public float Distance(Vector3 from, out Vector3 edge) => Edge(from, loco, wagon, out edge);

    public static float Edge(Vector3 from, Transform loco, Transform wagon, out Vector3 edge)
    {
        float best = float.MaxValue;
        edge = loco.position;
        foreach (Transform car in new[] { loco, wagon })
        {
            Vector3 p = car.InverseTransformPoint(new Vector3(from.x, car.position.y, from.z));
            Vector3 q = car.TransformPoint(new Vector3(Mathf.Clamp(p.x, -0.45f, 0.45f), 0.3f, Mathf.Clamp(p.z, -0.9f, 0.9f)));
            float d = new Vector2(q.x - from.x, q.z - from.z).magnitude;
            if (d < best) { best = d; edge = q; }
        }
        return best;
    }
}
