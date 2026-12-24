using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Binaların ortak parçaları: gövde, çatı, kapı, pencere, eşyalar.</summary>
public static partial class HouseBuilder
{
    enum Roof { Tile, Slate, Shingle, Thatch, Blue }
    enum Wall { Plaster, Planks, Stone, Open }

    /// <summary>Beşik çatılı gövde. Alınlıklar yerel ±Z'ye bakar.</summary>
    class Body
    {
        public float w = 3.4f, d = 3.4f, eave = 1.85f, ridge = 4.05f;
        public float over = 0.45f, end = 0.45f; // saçak ve alınlık taşması
        public Roof roof = Roof.Tile;
        public Wall wall = Wall.Plaster;
        public int skirt = 1; // duvar dibindeki taş sırası sayısı

        public Vector2 Profile(float t) => new Vector2(t * (w / 2 + over), ridge - (ridge - eave) * (1.25f * t - 0.25f * t * t));
        public float HeightAt(float x) => Profile(Mathf.Abs(x) / (w / 2 + over)).y;
        public float WallTop => HeightAt(w / 2);
    }

    const float Base = 0.3f; // taş temelin üstü

    static readonly float[] Sides = { -1f, 1f };

    static Mat RoofMat(Geo g, Roof r)
    {
        switch (r)
        {
            case Roof.Slate: return g.Pick(Mat.SlateA, Mat.SlateB);
            case Roof.Shingle: return g.Pick(Mat.ShingleA, Mat.ShingleA, Mat.ShingleB);
            case Roof.Thatch: return g.Pick(Mat.ThatchA, Mat.ThatchA, Mat.ThatchB);
            case Roof.Blue: return g.Pick(Mat.BlueA, Mat.BlueB);
            default: return g.Pick(Mat.RoofA, Mat.RoofA, Mat.RoofB, Mat.RoofB, Mat.RoofC);
        }
    }

    static void Draw(Geo g, Body b)
    {
        float hw = b.w / 2, hd = b.d / 2, top = b.WallTop;
        bool open = b.wall == Wall.Open;
        g.Collider(new Vector3(0, b.ridge * 0.4f, 0), new Vector3(b.w + 0.2f, b.ridge * 0.8f, b.d + 0.2f));

        // Temel
        g.Stage = 0;
        if (!open)
        {
            g.Box(Mat.Stone, new Vector3(0, Base / 2, 0), new Vector3(b.w, Base, b.d), 0);
            int courses = b.wall == Wall.Stone ? Mathf.FloorToInt((top - 0.35f) / Base) : b.skirt;
            for (int k = 0; k < courses; k++)
            {
                g.Stage = k == 0 ? 0 : 1;
                StoneRing(g, k * Base, b.w, b.d, k);
            }
        }

        // Karkas
        g.Stage = 0;
        foreach (float sx in Sides)
            foreach (float sz in Sides)
            {
                float y0 = open ? 0 : Base;
                g.Box(Mat.Wood, new Vector3(sx * hw, (y0 + top) / 2, sz * hd), new Vector3(0.28f, top - y0, 0.28f), 0.05f, Quaternion.identity, 0.8f);
                if (!open) continue;
                g.Box(Mat.Stone, new Vector3(sx * hw, 0.1f, sz * hd), new Vector3(0.46f, 0.2f, 0.46f), 0.05f);
                g.Beam(Mat.Wood, new Vector3(sx * hw, top - 0.65f, sz * hd), new Vector3(sx * (hw - 0.45f), top - 0.2f, sz * hd), 0.13f);
            }
        foreach (float sz in Sides)
        {
            float z = sz * (hd + 0.03f), rise = b.ridge - top;
            g.Box(Mat.Wood, new Vector3(0, top - 0.2f, z), new Vector3(b.w + 0.1f, 0.24f, 0.26f), 0.05f);
            if (rise < 1f) continue;
            foreach (float sx in Sides)
                g.Beam(Mat.Wood, new Vector3(sx * hw * 0.62f, top - 0.12f, z), new Vector3(sx * 0.1f, b.ridge - 0.45f, z), 0.16f);
        }
        foreach (float sx in Sides)
        {
            g.Box(Mat.Wood, new Vector3(sx * hw, top - 0.22f, 0), new Vector3(0.24f, 0.2f, b.d), 0.04f);
            if (b.wall == Wall.Plaster)
                g.Box(Mat.Wood, new Vector3(sx * (hw + 0.02f), Base * b.skirt + 0.16f, 0), new Vector3(0.14f, 0.16f, b.d), 0.03f);
        }

        // Duvarlar
        g.Stage = 1;
        if (!open)
        {
            float inset = b.wall == Wall.Planks ? 0.05f : 0;
            var poly = new List<Vector2> { new Vector2(hw - inset, Base) };
            for (int i = 6; i >= -6; i--)
            {
                float x = i / 6f * (hw - inset);
                poly.Add(new Vector2(x, b.HeightAt(x) - 0.1f));
            }
            poly.Add(new Vector2(-hw + inset, Base));
            g.Prism(b.wall == Wall.Planks ? Mat.WoodDark : Mat.Plaster, Mat.WoodDark, poly, new Vector2(0, Base), -hd + inset, hd - inset);
            if (b.wall == Wall.Planks) Planks(g, b);
        }

        // Çatı
        g.Stage = 2;
        float len = b.d + b.end * 2;
        int rows = Mathf.Max(3, Mathf.RoundToInt((b.w / 2 + b.over) * 1.25f / (b.roof == Roof.Thatch ? 0.55f : 0.4f)));
        foreach (float yaw in new[] { 0f, 180f })
            g.In(Vector3.zero, yaw, () => RoofFace(g, b.roof, b.Profile, rows, t => len, true));
        int caps = Mathf.Max(2, Mathf.RoundToInt(len / 0.5f));
        for (int i = 0; i < caps; i++)
        {
            float z = -len / 2 + (i + 0.5f) * len / caps;
            float lift = (b.roof == Roof.Thatch ? 0.18f : 0.1f) + 0.1f * Mathf.Pow(2 * z / len, 2);
            g.Box(RoofMat(g, b.roof), new Vector3(0, b.ridge + lift, z), new Vector3(0.42f, 0.2f, len / caps * 1.04f), 0.07f,
                  Quaternion.Euler(g.Range(-2f, 2f), 0, 0), 0.65f, true);
        }
    }

    /// <summary>Dikdörtgen çevresinde bir sıra iri taş.</summary>
    static void StoneRing(Geo g, float y, float w, float d, int course)
    {
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side < 2;
            float len = (alongX ? w : d) + 0.2f, s = side % 2 == 0 ? -1 : 1;
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.55f)) + (course % 2);
            for (int i = 0; i < n; i++)
            {
                float a = -len / 2 + (i + 0.5f) * len / n, h = Base + (course == 0 ? g.Range(0f, 0.1f) : 0.01f);
                Vector3 c = alongX ? new Vector3(a, y + h / 2, s * (d / 2 + 0.02f)) : new Vector3(s * (w / 2 + 0.02f), y + h / 2, a);
                float l = len / n * g.Range(0.93f, 1.01f), t = 0.26f * g.Range(0.85f, 1.1f);
                g.Box(Mat.Stone, c, alongX ? new Vector3(l, h, t) : new Vector3(t, h, l), 0.05f, Quaternion.Euler(0, g.Range(-3f, 3f), 0));
            }
        }
    }

    static void Planks(Geo g, Body b)
    {
        float hw = b.w / 2, hd = b.d / 2;
        void Row(float len, Func<float, float> topAt, Func<float, Vector3> at, float yaw)
        {
            int n = Mathf.RoundToInt(len / 0.3f);
            for (int i = 0; i < n; i++)
            {
                float a = -len / 2 + (i + 0.5f) * len / n, h = topAt(a) - Base;
                g.Box(g.Pick(Mat.WoodLight, Mat.WoodLight, Mat.ShingleA), at(a) + Vector3.up * (Base + h / 2),
                      new Vector3(len / n * 0.96f, h, 0.08f * g.Range(0.8f, 1.3f)), 0.02f, Quaternion.Euler(0, yaw, g.Range(-0.6f, 0.6f)));
            }
        }
        foreach (float s in Sides)
        {
            Row(b.w, x => b.HeightAt(x) - 0.14f, x => new Vector3(x, 0, s * (hd - 0.03f)), 0);
            Row(b.d, z => b.WallTop - 0.1f, z => new Vector3(s * (hw - 0.03f), 0, z), 90);
        }
    }

    /// <summary>+X yönüne inen tek çatı yüzü. profile: t (0 mahya, 1 saçak) -> (x, y); width: t'deki genişlik.</summary>
    static void RoofFace(Geo g, Roof style, Func<float, Vector2> profile, int rows, Func<float, float> width, bool gable)
    {
        bool thatch = style == Roof.Thatch;
        float tile = thatch ? 0.55f : 0.43f, thick = thatch ? 0.2f : 0.1f;
        for (int row = 0; row < rows; row++)
        {
            Vector2 a = profile(row / (float)rows), b = profile((row + 1) / (float)rows), mid = (a + b) / 2;
            float slope = (a.y - b.y) / (b.x - a.x), seg = Vector2.Distance(a, b), len = width((row + 1) / (float)rows);
            if (gable)
            {
                Quaternion deck = Quaternion.LookRotation(Vector3.forward, new Vector3(slope, 1, 0));
                g.Box(Mat.WoodDark, new Vector3(mid.x, mid.y - 0.05f, 0), new Vector3(seg + 0.06f, 0.1f, len - 0.1f), 0, deck);
                foreach (float e in Sides) // alın tahtaları
                    g.Box(Mat.Wood, new Vector3(mid.x, mid.y - 0.03f, e * len / 2), new Vector3(seg + 0.08f, 0.26f, 0.12f), 0.03f, deck);
            }
            Quaternion rot = Quaternion.LookRotation(Vector3.forward, new Vector3(slope - (thatch ? 0.22f : 0.16f), 1, 0));
            int cols = Mathf.Max(1, Mathf.RoundToInt(len / tile));
            bool odd = row % 2 == 1 && cols > 1;
            float w = len / cols;
            for (int c = 0; c < cols + (odd ? 1 : 0); c++)
            {
                float z0 = Mathf.Max(-len / 2, -len / 2 + (c - (odd ? 0.5f : 0)) * w), z1 = Mathf.Min(len / 2, -len / 2 + (c + 1 - (odd ? 0.5f : 0)) * w);
                float z = (z0 + z1) / 2, lift = 0.02f + thick / 2 + (gable ? 0.1f * Mathf.Pow(2 * z / len, 2) : 0);
                g.Box(RoofMat(g, style), new Vector3(mid.x, mid.y + lift, z),
                      new Vector3(seg * g.Range(1.25f, 1.42f), thick, (z1 - z0) * (gable ? 0.97f : 1.03f)), thatch ? 0.07f : 0.035f,
                      rot * Quaternion.Euler(0, g.Range(-2.5f, 2.5f), 0), 1f, true);
            }
        }
    }

    /// <summary>Kule çatısı: n=4 piramit, büyük n koni. r: saçağın merkeze uzaklığı.</summary>
    static void Spire(Geo g, Roof style, float y, float r, float h, int n)
    {
        Vector2 P(float t) => new Vector2(t * r, y + h - h * (1.25f * t - 0.25f * t * t));
        int rows = Mathf.Max(3, Mathf.RoundToInt(Mathf.Sqrt(r * r + h * h) / 0.4f));
        float k = 1 / Mathf.Cos(Mathf.PI / n);
        for (int i = 0; i < rows; i++)
        {
            Vector2 a = P(i / (float)rows), b = P((i + 1) / (float)rows);
            g.Round(Mat.WoodDark, new Vector3(0, b.y - 0.04f, 0), b.x * k, a.x * k, a.y - b.y, n);
        }
        for (int i = 0; i < n; i++)
        {
            g.In(Vector3.zero, i * 360f / n, () => RoofFace(g, style, P, rows, t => 2 * t * r * Mathf.Tan(Mathf.PI / n), false));
            if (n > 4) continue;
            g.In(Vector3.zero, i * 360f / n + 45, () => // köşe sırtları
            {
                for (int j = 0; j < rows; j++)
                {
                    Vector2 a = P(j / (float)rows), b = P((j + 1) / (float)rows);
                    g.Beam(RoofMat(g, style), new Vector3(a.x * k, a.y + 0.07f, 0), new Vector3(b.x * k, b.y + 0.07f, 0), 0.17f);
                }
            });
        }
        g.Round(Mat.Gold, new Vector3(0, y + h - 0.05f, 0), 0.11f, 0.05f, 0.25f, 6);
        g.Box(Mat.Gold, new Vector3(0, y + h + 0.28f, 0), Vector3.one * 0.2f, 0.06f, Quaternion.Euler(45, 0, 45));
    }

    /// <summary>Taş örülü yuvarlak gövde.</summary>
    static void StoneTower(Geo g, float y, float r0, float r1, float h, int n)
    {
        g.Round(Mat.WoodDark, new Vector3(0, y, 0), r0 - 0.08f, r1 - 0.08f, h, n);
        int courses = Mathf.Max(1, Mathf.RoundToInt(h / 0.32f));
        for (int k = 0; k < courses; k++)
        {
            float ch = h / courses, r = Mathf.Lerp(r0, r1, (k + 0.5f) / courses);
            for (int i = 0; i < n; i++)
                g.In(Vector3.zero, (i + (k % 2) * 0.5f) * 360f / n, () =>
                    g.Box(Mat.Stone, new Vector3(r - 0.1f, y + (k + 0.5f) * ch, 0),
                          new Vector3(0.24f * g.Range(0.9f, 1.15f), ch * 0.99f, 2 * r * Mathf.Tan(Mathf.PI / n) * 0.99f), 0.045f));
        }
    }

    static void Chimney(Geo g, float x, float z, float bottom, float top, float size = 0.6f)
    {
        float y = bottom;
        for (int i = 0; y < top; i++)
        {
            float h = g.Range(0.2f, 0.27f);
            foreach (float k in Sides)
            {
                Vector3 off = i % 2 == 0 ? new Vector3(k * size / 4, 0, 0) : new Vector3(0, 0, k * size / 4);
                Vector3 s = i % 2 == 0 ? new Vector3(size / 2, h, size) : new Vector3(size, h, size / 2);
                g.Box(Mat.Stone, new Vector3(x, y + h / 2, z) + off, s * g.Range(0.97f, 1.04f), 0.045f);
            }
            y += h;
        }
        g.Box(Mat.Stone, new Vector3(x, y + 0.07f, z), new Vector3(size * 1.3f, 0.16f, size * 1.3f), 0.05f);
        g.Box(Mat.RoofC, new Vector3(x, y + 0.27f, z), new Vector3(size * 0.6f, 0.28f, size * 0.6f), 0.06f, Quaternion.identity, 0.75f);
    }

    // ------------------------------------------------------------------ kapı, pencere

    static void Door(Geo g, Vector3 pos, float w = 0.86f, float h = 1.12f, bool twoLeaves = false) => g.In(pos, 0, () =>
    {
        g.Entrance(Vector3.zero);
        g.Stage = 1;
        int planks = Mathf.RoundToInt(w / 0.21f);
        for (int i = 0; i < planks; i++)
        {
            float x = (i + 0.5f) / planks * w - w / 2;
            float ph = h + Mathf.Sqrt(Mathf.Max(0, 0.25f * w * w - x * x)) * 0.75f;
            g.Box(Mat.WoodLight, new Vector3(x, ph / 2, -0.05f), new Vector3(w / planks * 0.96f, ph, 0.12f), 0.025f);
        }
        foreach (float y in new[] { 0.32f, 0.98f })
            g.Box(Mat.WoodDark, new Vector3(0, y, -0.13f), new Vector3(w * 0.92f, 0.1f, 0.05f), 0.015f);
        if (twoLeaves)
        {
            g.Box(Mat.WoodDark, new Vector3(0, h * 0.62f, -0.12f), new Vector3(0.05f, h * 1.24f, 0.05f), 0);
            foreach (float s in Sides) g.Box(Mat.Gold, new Vector3(s * 0.13f, 0.66f, -0.17f), Vector3.one * 0.1f, 0.03f);
        }
        else g.Box(Mat.WoodDark, new Vector3(w * 0.33f, 0.66f, -0.15f), Vector3.one * 0.09f, 0.03f);

        foreach (float s in Sides)
            g.Box(Mat.Wood, new Vector3(s * (w / 2 + 0.08f), h / 2, -0.09f), new Vector3(0.18f, h, 0.24f), 0.04f);
        const int arc = 5;
        for (int i = 0; i < arc; i++)
        {
            float a0 = Mathf.PI * i / arc, a1 = Mathf.PI * (i + 1) / arc, rx = w / 2 + 0.08f, ry = rx * 0.8f;
            g.Beam(Mat.Wood, new Vector3(Mathf.Cos(a0) * rx, h + Mathf.Sin(a0) * ry, -0.09f),
                   new Vector3(Mathf.Cos(a1) * rx, h + Mathf.Sin(a1) * ry, -0.09f), 0.2f, 0.07f);
        }
        g.Box(Mat.Stone, new Vector3(0, -0.12f, -0.3f), new Vector3(w + 0.3f, 0.2f, 0.45f), 0.05f);
        g.Box(Mat.Stone, new Vector3(0.05f, -0.22f, -0.58f), new Vector3(w + 0.1f, 0.16f, 0.4f), 0.05f, Quaternion.Euler(0, 3, 0));
        g.Stage = 2;
    });

    static void Lantern(Geo g, Vector3 pos) => g.In(pos, 0, () =>
    {
        g.Stage = 2;
        g.Box(Mat.WoodDark, new Vector3(0, 0.17f, 0.06f), new Vector3(0.07f, 0.07f, 0.3f), 0.02f);
        g.Box(Mat.Glow, Vector3.zero, new Vector3(0.14f, 0.18f, 0.14f), 0.03f);
        g.Box(Mat.WoodDark, new Vector3(0, 0.12f, 0), new Vector3(0.22f, 0.07f, 0.22f), 0.02f, Quaternion.identity, 0.5f);
        g.Box(Mat.WoodDark, new Vector3(0, -0.11f, 0), new Vector3(0.18f, 0.05f, 0.18f), 0.015f);
    });

    /// <summary>yaw: 0 ön (-Z), -90 sağ (+X), 90 sol, 180 arka.</summary>
    static void Window(Geo g, Vector3 pos, float yaw, float w = 0.72f, float h = 0.7f, bool shutters = true, bool flowers = true) => g.In(pos, yaw, () =>
    {
        g.Stage = 1;
        g.Box(Mat.Glow, new Vector3(0, 0, -0.03f), new Vector3(w, h, 0.1f), 0);
        g.Box(Mat.Wood, new Vector3(0, 0, -0.08f), new Vector3(0.06f, h, 0.07f), 0);
        g.Box(Mat.Wood, new Vector3(0, 0, -0.08f), new Vector3(w, 0.06f, 0.07f), 0);
        foreach (float s in Sides)
        {
            g.Box(Mat.Wood, new Vector3(s * w / 2, 0, -0.08f), new Vector3(0.12f, h + 0.12f, 0.2f), 0.03f);
            g.Box(Mat.Wood, new Vector3(0, s * h / 2, -0.09f), new Vector3(w + 0.26f, 0.13f, 0.23f), 0.03f);
            if (shutters)
                for (int i = 0; i < 2; i++)
                    g.Box(Mat.WoodLight, new Vector3(s * (w / 2 + 0.14f + i * 0.13f), 0, -0.07f - i * 0.03f), new Vector3(0.125f, h, 0.06f), 0.02f,
                          Quaternion.Euler(0, s * 12, 0));
        }
        g.Stage = 2;
        if (flowers) Planter(g, new Vector3(0, -h / 2 - 0.16f, -0.2f), w + 0.1f);
    });

    static void Planter(Geo g, Vector3 pos, float w)
    {
        g.Box(Mat.WoodLight, pos, new Vector3(w, 0.2f, 0.26f), 0.03f);
        int n = Mathf.RoundToInt(w / 0.12f);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = pos + new Vector3((i + 0.5f) / n * w - w / 2, 0.13f, g.Range(-0.05f, 0.05f));
            g.Box(Mat.Leaf, p, Vector3.one * g.Range(0.14f, 0.2f), 0.045f, Quaternion.Euler(g.Range(0, 90f), g.Range(0, 90f), 0));
            if (i % 2 == 0)
                g.Box(g.Pick(Mat.Flower, Mat.Flower, Mat.Cream), p + new Vector3(0, 0.1f, -0.05f), Vector3.one * 0.11f, 0.03f, Quaternion.Euler(g.Range(0, 90f), 45, 0));
        }
    }

    // ------------------------------------------------------------------ eşyalar

    static void Barrel(Geo g, Vector3 p, float s = 1f, Mat fill = Mat.WoodDark)
    {
        g.Round(Mat.Wood, p, 0.22f * s, 0.27f * s, 0.32f * s, 10);
        g.Round(Mat.Wood, fill, p + Vector3.up * 0.32f * s, 0.27f * s, 0.22f * s, 0.32f * s, 10, Quaternion.identity);
        foreach (float y in new[] { 0.1f, 0.5f }) g.Round(Mat.Metal, p + Vector3.up * y * s, 0.262f * s, 0.262f * s, 0.06f * s, 10);
    }

    static void Crate(Geo g, Vector3 p, float s, float yaw, Mat fill = Mat.Count) => g.In(p, yaw, () =>
    {
        g.Box(Mat.WoodLight, new Vector3(0, s / 2, 0), new Vector3(s * 0.94f, s * 0.94f, s * 0.94f), 0);
        foreach (float x in Sides)
            foreach (float z in Sides)
            {
                g.Box(Mat.Wood, new Vector3(x * s * 0.46f, s / 2, z * s * 0.46f), new Vector3(s * 0.14f, s, s * 0.14f), 0.015f);
                g.Box(Mat.Wood, new Vector3(0, s * (0.5f + 0.44f * x), z * s * 0.46f), new Vector3(s * 0.9f, s * 0.12f, s * 0.12f), 0.015f);
                g.Box(Mat.Wood, new Vector3(z * s * 0.46f, s * (0.5f + 0.44f * x), 0), new Vector3(s * 0.12f, s * 0.12f, s * 0.9f), 0.015f);
            }
        if (fill != Mat.Count)
            for (int i = 0; i < 9; i++)
                g.Box(fill, new Vector3((i % 3 - 1) * s * 0.27f, s + g.Range(-0.01f, 0.05f), (i / 3 - 1) * s * 0.27f), Vector3.one * s * 0.34f, s * 0.1f,
                      Quaternion.Euler(g.Range(0, 90f), g.Range(0, 90f), 0));
    });

    static void SackAt(Geo g, Vector3 p, float yaw)
    {
        Quaternion r = Quaternion.Euler(0, yaw, 0);
        g.Box(Mat.Sack, p + Vector3.up * 0.2f, new Vector3(0.36f, 0.4f, 0.3f), 0.09f, r, 0.8f);
        g.Box(Mat.Sack, p + Vector3.up * 0.44f, new Vector3(0.17f, 0.14f, 0.15f), 0.03f, r, 1.4f);
    }

    static void Log(Geo g, Vector3 a, Vector3 b, float r) =>
        g.Round(Mat.Wood, Mat.WoodLight, a, r, r, Vector3.Distance(a, b), 8, Quaternion.FromToRotation(Vector3.up, b - a));

    /// <summary>Uzunluğu yerel X boyunca olan kütük yığını.</summary>
    static void LogPile(Geo g, Vector3 p, float yaw, float len, int bottom, float r = 0.15f) => g.In(p, yaw, () =>
    {
        for (int row = 0; row < bottom; row++)
            for (int i = 0; i < bottom - row; i++)
            {
                float z = (i - (bottom - row - 1) / 2f) * r * 2.02f, y = r + row * r * 1.75f, o = g.Range(-0.06f, 0.06f);
                Log(g, new Vector3(-len / 2 + o, y, z), new Vector3(len / 2 + o, y, z), r);
            }
    });

    static void Hay(Geo g, Vector3 p, float yaw, float s = 1f)
    {
        Quaternion r = Quaternion.Euler(0, yaw, 0);
        g.Box(g.Pick(Mat.ThatchA, Mat.ThatchB), p + Vector3.up * 0.2f * s, new Vector3(0.7f, 0.4f, 0.42f) * s, 0.06f, r);
        foreach (float x in Sides) g.Box(Mat.Wood, p + r * new Vector3(x * 0.18f * s, 0.2f * s, 0), new Vector3(0.05f, 0.42f, 0.44f) * s, 0, r);
    }

    /// <summary>Direkten sarkan, rüzgarda sallanan tabela. icon tabelanın önüne çizilir (merkez 0, yüzey z=-0.05).</summary>
    static void Sign(Geo g, Vector3 foot, float side, Action icon)
    {
        g.Stage = 2;
        g.Box(Mat.Wood, foot + new Vector3(0, 0.95f, 0), new Vector3(0.15f, 1.9f, 0.15f), 0.03f);
        g.Box(Mat.Wood, foot + new Vector3(side * 0.38f, 1.78f, 0), new Vector3(0.95f, 0.12f, 0.12f), 0.02f);
        g.Beam(Mat.Wood, foot + new Vector3(0, 1.4f, 0), foot + new Vector3(side * 0.34f, 1.74f, 0), 0.08f);
        g.Moving("Sign", foot + new Vector3(side * 0.48f, 1.72f, 0), MovingPart.Motion.Swing, Vector3.right, 0.35f, 9f, () =>
        {
            foreach (float x in Sides) g.Box(Mat.Metal, new Vector3(x * 0.2f, -0.07f, 0), new Vector3(0.03f, 0.16f, 0.03f), 0);
            g.In(new Vector3(0, -0.4f, 0), 0, () =>
            {
                g.Box(Mat.WoodLight, Vector3.zero, new Vector3(0.62f, 0.5f, 0.07f), 0.03f);
                icon();
            });
        });
    }

    /// <summary>Duvardan sarkan, uçuşan flama.</summary>
    static void Banner(Geo g, Vector3 top, Mat cloth, float w = 0.42f, float h = 1.1f)
    {
        g.Stage = 2;
        g.Box(Mat.Gold, top, new Vector3(w + 0.16f, 0.07f, 0.07f), 0.02f);
        g.Moving("Banner", top, MovingPart.Motion.Swing, Vector3.right, 0.4f, 5f, () =>
        {
            g.Box(cloth, new Vector3(0, -h / 2, -0.02f), new Vector3(w, h, 0.04f), 0);
            g.Box(cloth, new Vector3(0, -h, -0.02f), new Vector3(w * 0.7f, w * 0.7f, 0.04f), 0, Quaternion.Euler(0, 0, 45));
            foreach (float x in Sides) g.Box(Mat.Gold, new Vector3(x * w * 0.45f, -h / 2, -0.025f), new Vector3(0.05f, h, 0.05f), 0);
            g.Box(Mat.Gold, new Vector3(0, -h * 0.5f, -0.05f), new Vector3(0.2f, 0.2f, 0.04f), 0, Quaternion.Euler(0, 0, 45));
        });
    }

    /// <summary>Çatı üstünde dönen rüzgar gülü.</summary>
    static void WeatherVane(Geo g, Vector3 p)
    {
        g.Stage = 2;
        g.Box(Mat.Metal, p + Vector3.up * 0.25f, new Vector3(0.05f, 0.6f, 0.05f), 0);
        g.Moving("WeatherVane", p + Vector3.up * 0.5f, MovingPart.Motion.Swing, Vector3.up, 0.08f, 55f, () =>
        {
            g.Box(Mat.Gold, Vector3.zero, new Vector3(0.75f, 0.05f, 0.05f), 0);
            g.Box(Mat.Gold, new Vector3(0.38f, 0, 0), new Vector3(0.16f, 0.16f, 0.04f), 0, Quaternion.Euler(0, 0, 45));
            g.Box(Mat.Red, new Vector3(-0.3f, 0.06f, 0), new Vector3(0.22f, 0.22f, 0.04f), 0.01f);
            g.Box(Mat.Gold, new Vector3(0.02f, 0.17f, 0), new Vector3(0.24f, 0.2f, 0.07f), 0.03f); // horoz
            g.Box(Mat.Gold, new Vector3(0.14f, 0.3f, 0), new Vector3(0.1f, 0.16f, 0.06f), 0.02f);
            g.Box(Mat.Red, new Vector3(0.14f, 0.41f, 0), new Vector3(0.09f, 0.07f, 0.04f), 0);
            g.Box(Mat.Gold, new Vector3(-0.13f, 0.28f, 0), new Vector3(0.1f, 0.22f, 0.05f), 0.02f, Quaternion.Euler(0, 0, 25));
        });
    }

    /// <summary>Çizgili tente; arkası pos'ta, öne (-Z) doğru iner.</summary>
    static void Awning(Geo g, Vector3 pos, float w, float depth, Mat cloth, float drop = 0.45f)
    {
        g.Stage = 2;
        int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.26f) | 1);
        Quaternion r = Quaternion.Euler(-Mathf.Atan2(drop, depth) * Mathf.Rad2Deg, 0, 0);
        for (int i = 0; i < n; i++)
        {
            float x = (i + 0.5f) / n * w - w / 2;
            Mat m = i % 2 == 0 ? cloth : Mat.Cream;
            g.Box(m, pos + new Vector3(x, -drop / 2, -depth / 2), new Vector3(w / n, 0.06f, Mathf.Sqrt(depth * depth + drop * drop)), 0, r);
            g.Box(m, pos + new Vector3(x, -drop - 0.1f, -depth), new Vector3(w / n * 0.98f, 0.24f, 0.05f), 0.02f);
        }
    }

    /// <summary>Dişli çark/teker: ekseni yerel Z olan disk.</summary>
    static void Disc(Geo g, Mat m, float r, float thick, int n, float z = 0) =>
        g.Round(m, m, new Vector3(0, 0, z + thick / 2), r, r, thick, n, Quaternion.Euler(-90, 0, 0));

    /// <summary>İnşaat aşamalarında binanın önüne kurulan iskele ve malzemeler.</summary>
    static void Scaffold(Geo g, float w, float z, float h)
    {
        if (!g.UnderConstruction) return;
        g.Stage = 0;
        foreach (float s in Sides)
            foreach (float dz in new[] { 0f, -0.7f })
                g.Box(Mat.WoodLight, new Vector3(s * w / 2, h / 2, z + dz), new Vector3(0.1f, h, 0.1f), 0.02f, Quaternion.Euler(0, 0, s * 1.5f));
        for (float y = h * 0.45f; y < h; y += h * 0.45f)
            for (int i = 0; i < 3; i++)
                g.Box(Mat.WoodLight, new Vector3(0, y, z - 0.12f - i * 0.23f), new Vector3(w + 0.3f, 0.06f, 0.21f), 0.015f, Quaternion.Euler(0, g.Range(-1f, 1f), 0));
        g.Beam(Mat.WoodLight, new Vector3(-w / 2, 0.1f, z - 0.75f), new Vector3(w / 2, h * 0.9f, z - 0.75f), 0.08f);
        LogPile(g, new Vector3(w / 2 + 0.2f, 0, z - 1f), 0, 1.1f, 2, 0.11f);
    }
}
