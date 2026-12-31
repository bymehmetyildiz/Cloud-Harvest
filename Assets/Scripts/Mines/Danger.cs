using UnityEngine;

/// <summary>Darbenin ineceği yeri önceden gösteren kırmızı alan: içi dolunca darbe iner.</summary>
public class Danger : MonoBehaviour
{
    static readonly Color Edge = new Color(1, 0.25f, 0.12f, 0.9f), Base = new Color(1, 0.16f, 0.08f, 0.2f), Fill = new Color(1, 0.2f, 0.08f, 0.42f);
    static Sprite square;

    SpriteRenderer fill;
    float age, wait;
    Vector2 size;
    bool strip;

    static Danger Make(Vector3 at, float yaw, float wait)
    {
        var d = new GameObject("Danger").AddComponent<Danger>();
        d.transform.SetPositionAndRotation(new Vector3(at.x, at.y + 0.06f, at.z), Quaternion.Euler(90, yaw, 0));
        d.wait = wait;
        return d;
    }

    static SpriteRenderer Paint(Transform parent, Sprite sprite, Color color, Vector2 size, int order)
    {
        var r = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(parent, false);
        r.sprite = sprite;
        r.color = color;
        r.sortingOrder = order;
        Scale(r, size);
        return r;
    }

    static void Scale(SpriteRenderer r, Vector2 size)
    {
        Vector2 b = r.sprite.bounds.size;
        r.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1);
    }

    /// <summary>Yerdeki kalıcı renkli daire (çıkış ışığı).</summary>
    public static GameObject Disc(GatherSettings look, Transform parent, Vector3 at, float radius, Color color)
    {
        var g = new GameObject("Disc");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at + Vector3.up * 0.05f;
        g.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Paint(g.transform, look.circle, new Color(color.r, color.g, color.b, 0.35f), Vector2.one * radius * 2, 0);
        Paint(g.transform, look.circle, new Color(color.r, color.g, color.b, 0.3f), Vector2.one * radius * 1.3f, 1);
        Paint(g.transform, look.ring, color, Vector2.one * radius * 2, 2);
        return g;
    }

    public static Danger Circle(GatherSettings look, Vector3 at, float radius, float wait)
    {
        Danger d = Make(at, 0, wait);
        d.size = Vector2.one * radius * 2;
        Paint(d.transform, look.circle, Base, d.size, 0);
        d.fill = Paint(d.transform, look.circle, Fill, Vector2.zero, 1);
        Paint(d.transform, look.ring, Edge, d.size, 2);
        return d;
    }

    /// <summary>from'dan yaw yönünde uzanan şerit.</summary>
    public static Danger Strip(Vector3 from, float yaw, float length, float width, float wait)
    {
        if (!square) square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0), 4);
        Danger d = Make(from, yaw, wait);
        d.size = new Vector2(width, length);
        d.strip = true;
        Paint(d.transform, square, Base, d.size, 0);
        d.fill = Paint(d.transform, square, Fill, Vector2.zero, 1);
        foreach (int s in new[] { -1, 1 }) Paint(d.transform, square, Edge, new Vector2(0.07f, length), 2).transform.localPosition = new Vector3(s * width / 2, 0, 0);
        return d;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / wait);
        Scale(fill, strip ? new Vector2(size.x, size.y * k) : size * k);
        if (age >= wait || !Mines.Inside) Destroy(gameObject);
    }
}
