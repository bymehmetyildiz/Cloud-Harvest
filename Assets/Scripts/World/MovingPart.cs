using UnityEngine;

/// <summary>
/// Binaların hareketli parçaları (testere, değirmen pervanesi, tabela, vinç...).
/// Oyun kodundan durdurup başlatmak için: part.Running = false;
/// </summary>
public class MovingPart : MonoBehaviour
{
    public enum Motion
    {
        Rotate, // sürekli döner; speed = derece/sn
        Swing,  // iki yana sallanır; speed = salınım/sn, amplitude = derece
        Strike, // kalkıp iner (çekiç); speed = vuruş/sn, amplitude = derece
        Slide   // ileri geri kayar; speed = tur/sn, amplitude = metre
    }

    public Motion motion = Motion.Rotate;
    [Tooltip("Parçanın yerel ekseni")] public Vector3 axis = Vector3.forward;
    public float speed = 90f;
    public float amplitude = 10f;
    [SerializeField] bool running = true;
    [Tooltip("Durup kalkarken hızın değişme süresi (sn)")] public float easeTime = 1f;

    Vector3 startPosition;
    Quaternion startRotation;
    float time, power;

    public bool Running { get => running; set => running = value; }

    void Awake()
    {
        startPosition = transform.localPosition;
        startRotation = transform.localRotation;
        power = running ? 1f : 0f;
        // Yan yana duran aynı parçalar birebir aynı anda hareket etmesin
        if (motion == Motion.Swing) time = Mathf.Repeat(transform.position.x * 0.37f + transform.position.z * 0.61f, 1f) / Mathf.Max(0.01f, speed);
    }

    void Update()
    {
        power = Mathf.MoveTowards(power, running ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, easeTime));
        if (power <= 0f) return;
        time += Time.deltaTime * power;

        float wave = Mathf.Sin(time * speed * Mathf.PI * 2f);
        switch (motion)
        {
            case Motion.Rotate:
                transform.localRotation = startRotation * Quaternion.AngleAxis(Mathf.Repeat(time * speed, 360f), axis);
                break;
            case Motion.Swing:
                transform.localRotation = startRotation * Quaternion.AngleAxis(wave * amplitude, axis);
                break;
            case Motion.Strike:
                transform.localRotation = startRotation * Quaternion.AngleAxis(Mathf.Abs(Mathf.Sin(time * speed * Mathf.PI)) * amplitude, axis);
                break;
            case Motion.Slide:
                transform.localPosition = startPosition + startRotation * axis * (wave * amplitude);
                break;
        }
    }
}
