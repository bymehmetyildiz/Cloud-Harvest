using UnityEngine;

/// <summary>Büyücülerin attığı top: düz gider, taşa çarpınca söner, oyuncu yana çekilerek kurtulur.</summary>
public class MagicBolt : MonoBehaviour
{
    const float Height = 0.75f, Hit = 0.45f, Life = 5;

    Vector3 speed;
    int damage;
    float age;

    public static void Throw(MagicBolt prefab, Vector3 from, Vector3 way, float speed, int damage)
    {
        way.y = 0;
        if (way.sqrMagnitude < 0.0001f) return;
        way.Normalize();
        from.y = 1 + Height;
        MagicBolt b = Instantiate(prefab, from + way * 0.4f, Quaternion.LookRotation(way));
        b.speed = way * speed;
        b.damage = damage;
    }

    void Update()
    {
        age += Time.deltaTime;
        transform.position += speed * Time.deltaTime;
        transform.Rotate(0, 0, 400 * Time.deltaTime);
        PlayerCombat player = PlayerCombat.Instance;
        if (!player || age > Life || !Mines.Inside && age > 0.1f) { Destroy(gameObject); return; }
        Vector3 d = player.transform.position - transform.position;
        d.y = 0;
        if (d.magnitude < Hit && !player.Down) player.Hurt(damage, transform.position);
        else if (WalkPaths.CanStand(transform.position, out _)) return;
        PlayerGathering.Effect(player.Book.hitEffect, transform.position, player.Book.hitScale);
        Destroy(gameObject);
    }
}
