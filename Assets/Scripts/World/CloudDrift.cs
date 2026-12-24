using UnityEngine;

/// <summary>Bulutları ve yüzen adacıkları olduğu yerde yavaşça salındırır (yalnızca görsel).</summary>
public class CloudDrift : MonoBehaviour
{
    [Tooltip("Yatay salınım yönü ve genliği (metre).")]
    public Vector3 sway = new Vector3(1.2f, 0f, 0.3f);
    public float swaySpeed = 0.08f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 0.35f;

    Vector3 origin;
    float phase;

    void Awake()
    {
        origin = transform.position;
        phase = Mathf.Abs(origin.x * 0.37f + origin.z * 0.61f) % (Mathf.PI * 2f);
    }

    void Update()
    {
        float t = Time.time;
        Vector3 p = origin + sway * Mathf.Sin(t * swaySpeed + phase);
        p.y += Mathf.Sin(t * bobSpeed + phase * 1.7f) * bobHeight;
        transform.position = p;
    }
}
