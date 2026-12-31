using System.Collections;
using UnityEngine;

/// <summary>Buharlı ticaret gemisi: bulutların arasından iskeleye yanaşır, malı alıp gider. TradePlan'da shipLevel açılınca gelir.</summary>
public class TradeShip : MonoBehaviour
{
    public float speed = 6;
    [Tooltip("İskelede bekleme (sn)")]
    public float stay = 18;
    [Tooltip("Dönen parçalar")]
    public Transform[] propellers, paddles;

    float power, bob;
    Vector3 at;

    /// <summary>Uzaktan gelir, dock noktasında durur, öbür yandan uzaklaşır.</summary>
    public IEnumerator Visit(Vector3 dock, float yaw)
    {
        Quaternion turn = Quaternion.Euler(0, yaw, 0);
        Vector3 fwd = turn * Vector3.forward, away = turn * Vector3.left; // iskele sağda kalır
        Vector3 from = dock - fwd * 45 + away * 16 + Vector3.up * 7, to = dock + fwd * 45 + away * 16 + Vector3.up * 9;
        yield return Fly(from, dock - fwd * 20, dock, false);
        for (float t = 0; t < stay; t += Time.deltaTime) { power = Mathf.MoveTowards(power, 0.15f, Time.deltaTime); Put(dock, turn); yield return null; }
        yield return Fly(dock, dock + fwd * 20, to, true);
        Destroy(gameObject);
    }

    IEnumerator Fly(Vector3 a, Vector3 b, Vector3 c, bool leaving)
    {
        float time = (Vector3.Distance(a, b) + Vector3.Distance(b, c)) / speed;
        Vector3 P(float k) => Vector3.Lerp(Vector3.Lerp(a, b, k), Vector3.Lerp(b, c, k), k);
        for (float t = 0; t < time; t += Time.deltaTime)
        {
            float x = t / time, k = leaving ? x * x : 1 - (1 - x) * (1 - x); // yavaşlayarak yanaşır, hızlanarak kalkar
            power = Mathf.MoveTowards(power, 1, Time.deltaTime);
            Vector3 d = leaving && k < 0.02f ? b - a : !leaving && k > 0.98f ? c - b : P(k + 0.01f) - P(k - 0.01f);
            d.y *= 0.4f;
            Put(P(k), Quaternion.LookRotation(d));
            yield return null;
        }
    }

    void Put(Vector3 p, Quaternion r)
    {
        bob += Time.deltaTime;
        transform.SetPositionAndRotation(p + Vector3.up * 0.12f * Mathf.Sin(bob * 0.9f), r * Quaternion.Euler(0, 0, 1.2f * Mathf.Sin(bob * 0.7f)));
        foreach (Transform x in propellers) x.Rotate(0, 0, power * 540 * Time.deltaTime, Space.Self);
        foreach (Transform x in paddles) x.Rotate(power * 160 * Time.deltaTime, 0, 0, Space.Self);
    }
}
