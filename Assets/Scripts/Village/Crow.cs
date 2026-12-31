using System;
using UnityEngine;

/// <summary>Tarlaya konan karga: ekini gagalar, yaklaşınca havalanıp başka yere konar. Birkaç kez kovulunca bir daha dönmez.</summary>
public class Crow : MonoBehaviour
{
    public Transform model, wingLeft, wingRight;
    public float speed = 5;
    [Tooltip("Oyuncuyu bu kadar yakında fark eder")]
    public float fear = 1.35f;

    /// <summary>Kaçmadan önce kaç kez yeniden konar.</summary>
    [HideInInspector] public int nerve = 1;
    /// <summary>Konacağı yeni yer ve büsbütün gidince haber verilecek iş.</summary>
    public Func<Vector3, Vector3> Perch;
    public Action Gone;

    Vector3 from, to;
    float t = 1, length, seed;
    bool leaving;

    void Awake() => seed = UnityEngine.Random.value * 10;

    public void Land(Vector3 at)
    {
        from = at + new Vector3(UnityEngine.Random.Range(-3f, 3f), 5, 6);
        Fly(from, at);
        transform.position = from;
    }

    void Fly(Vector3 a, Vector3 b)
    {
        from = a;
        to = b;
        t = 0;
        length = Mathf.Max(1, Vector3.Distance(a, b));
    }

    void Update()
    {
        if (t < 1)
        {
            t = Mathf.Min(1, t + Time.deltaTime * speed / length);
            float k = Mathf.SmoothStep(0, 1, t);
            Vector3 next = Vector3.Lerp(from, to, k) + Vector3.up * (leaving ? 0 : Mathf.Sin(k * Mathf.PI) * 1.4f);
            Vector3 way = next - transform.position;
            transform.position = next;
            way.y *= 0.4f;
            if (way.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), Time.deltaTime * 10);
            float flap = Mathf.Sin((Time.time + seed) * 26) * 55;
            wingLeft.localRotation = Quaternion.Euler(0, 0, -flap);
            wingRight.localRotation = Quaternion.Euler(0, 0, flap);
            model.localRotation = Quaternion.identity;
            if (t < 1) return;
            if (leaving) { Destroy(gameObject); return; }
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            return;
        }

        // Kapalı kanatlar gövdeye yapışır
        wingLeft.localRotation = Quaternion.Slerp(wingLeft.localRotation, Quaternion.Euler(0, 0, 78), Time.deltaTime * 12);
        wingRight.localRotation = Quaternion.Slerp(wingRight.localRotation, Quaternion.Euler(0, 0, -78), Time.deltaTime * 12);
        float peck = Mathf.Max(0, Mathf.Sin((Time.time + seed) * 1.9f)) * Mathf.Abs(Mathf.Sin((Time.time + seed) * 8));
        model.localRotation = Quaternion.Euler(peck * 42, 0, 0);

        Transform man = Villager.Player;
        if (!man) return;
        Vector3 d = transform.position - man.position;
        d.y = 0;
        if (d.magnitude > fear) return;
        if (nerve-- > 0 && Perch != null) { Fly(transform.position, Perch(man.position)); return; }
        leaving = true;
        speed *= 1.6f;
        d = d.normalized;
        Fly(transform.position, transform.position + new Vector3(d.x * 9, 9, d.z * 9 + 4));
        Gone?.Invoke();
        Gone = null;
    }
}
