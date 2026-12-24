using UnityEngine;

/// <summary>Binaların tarifleri. Yeni bina: burada bir metot yaz, HouseBuilder.All listesine ekle.</summary>
public static partial class HouseBuilder
{
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    // ------------------------------------------------------------------ ev

    static void Cottage(Geo g)
    {
        var b = new Body();
        Draw(g, b);
        Chimney(g, 1f, 0.65f, 2.5f, 4.4f);
        Door(g, V(-0.62f, Base, -1.7f));
        Lantern(g, V(0.17f, Base + 1.3f, -1.9f));
        Window(g, V(0.88f, 1.22f, -1.7f), 0);
        Window(g, V(0, 2.93f, -1.7f), 0, 0.42f, 0.46f, false, false);
        Window(g, V(1.7f, 1.22f, -0.1f), -90);
        Window(g, V(-1.7f, 1.22f, 0.1f), 90);
        Window(g, V(0, 1.22f, 1.7f), 180, 0.72f, 0.7f, false, false);
        Scaffold(g, 3f, -2.1f, 2.4f);
    }

    // ------------------------------------------------------------------ ana bina

    static void MainHall(Geo g)
    {
        // Enine ana salon
        var hall = new Body { w = 3.5f, d = 5.4f, eave = 2.5f, ridge = 4.7f, skirt = 2, over = 0.4f, end = 0.35f };
        g.In(V(0, 0, 1.1f), 90, () => Draw(g, hall));
        // Öne çıkan giriş kanadı
        var wing = new Body { w = 2.7f, d = 2.2f, eave = 2.35f, ridge = 4.35f, skirt = 2, over = 0.35f, end = 0.4f };
        g.In(V(0, 0, -1.3f), 0, () => Draw(g, wing));
        const float front = -2.4f;

        // Merdiven, çift kanatlı kapı, altın arma
        g.Stage = 0;
        for (int i = 0; i < 3; i++)
            foreach (float s in Sides)
                g.Box(Mat.Stone, V(s * 0.5f, 0.25f - i * 0.1f, front - 0.3f - i * 0.28f), V(1f + i * 0.12f, 0.2f, 0.42f), 0.05f);
        Door(g, V(0, Base, front), 1.25f, 1.25f, true);
        g.In(V(0, 3.15f, front - 0.14f), 0, () =>
        {
            g.Stage = 2;
            Disc(g, Mat.Gold, 0.34f, 0.1f, 12);
            Disc(g, Mat.Blue, 0.27f, 0.1f, 12, -0.03f);
            for (int i = 0; i < 4; i++) g.Box(Mat.Gold, V(0, 0, -0.1f), V(0.09f, 0.42f, 0.05f), 0.01f, Quaternion.Euler(0, 0, i * 45));
        });
        foreach (float s in Sides)
        {
            Lantern(g, V(s * 0.95f, 1.75f, front - 0.2f));
            Banner(g, V(s * 1.0f, 2.45f, front - 0.22f), Mat.Blue, 0.34f, 0.32f);
            Planter(g, V(s * 1.35f, 0.12f, front - 0.35f), 0.6f);
            Window(g, V(s * 1.35f, 1.5f, -1.45f), -90 * s, 0.55f, 0.95f, false);
            Window(g, V(s * 2.7f, 1.5f, 1.1f), -90 * s, 0.7f, 1f);
            Window(g, V(s * 2.7f, 3.3f, 1.1f), -90 * s, 0.45f, 0.5f, false, false);
            Window(g, V(s * 1.4f, 1.5f, 2.85f), 180, 0.7f, 0.95f);

            // Köşe kuleleri
            g.In(V(s * 2.45f, 0, -0.75f), 0, () =>
            {
                g.Stage = 1;
                StoneTower(g, 0, 0.62f, 0.55f, 3f, 10);
                g.Collider(V(0, 1.4f, 0), V(1.2f, 2.8f, 1.2f));
                g.Round(Mat.Wood, V(0, 2.95f, 0), 0.66f, 0.72f, 0.18f, 10);
                Window(g, V(0, 1.95f, -0.52f), 0, 0.3f, 0.6f, false, false);
                g.Stage = 2;
                Spire(g, Roof.Blue, 3.05f, 0.8f, 1.35f, 10);
                Banner(g, V(0, 1.42f, -0.7f), Mat.Red, 0.36f, 0.75f);
            });
            // Merdiven başı fener direkleri
            g.Stage = 2;
            g.Box(Mat.Stone, V(s * 1.05f, 0.35f, front - 0.85f), V(0.3f, 0.7f, 0.3f), 0.05f);
            g.Box(Mat.Stone, V(s * 1.05f, 0.74f, front - 0.85f), V(0.4f, 0.1f, 0.4f), 0.03f);
            g.Box(Mat.Glow, V(s * 1.05f, 0.92f, front - 0.85f), V(0.2f, 0.26f, 0.2f), 0.04f);
            g.Box(Mat.Gold, V(s * 1.05f, 1.1f, front - 0.85f), V(0.3f, 0.1f, 0.3f), 0.02f, Quaternion.identity, 0.4f);
        }

        // Saat kulesi
        g.In(V(0, 0, 0.85f), 0, () =>
        {
            const float h = 0.82f, y0 = 3.7f, y1 = 6.1f;
            g.MinStage = 2; // kule ancak çatıyla birlikte yükselir
            g.Stage = 2;
            g.Box(Mat.Plaster, V(0, (y0 + y1) / 2, 0), V(h * 2, y1 - y0, h * 2), 0);
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    g.Box(Mat.Wood, V(sx * h, (y0 + y1) / 2, sz * h), V(0.24f, y1 - y0, 0.24f), 0.04f);
            foreach (float y in new[] { 4.62f, y1 - 0.1f })
                foreach (float s in Sides)
                {
                    g.Box(Mat.Wood, V(0, y, s * (h + 0.03f)), V(h * 2 + 0.36f, 0.2f, 0.2f), 0.04f);
                    g.Box(Mat.Wood, V(s * (h + 0.03f), y, 0), V(0.2f, 0.2f, h * 2 + 0.36f), 0.04f);
                }
            for (int i = 1; i < 4; i++) Window(g, Quaternion.Euler(0, i * 90, 0) * V(0, 5.3f, -h), i * 90, 0.45f, 0.65f, false, false);
            g.In(V(0, 5.33f, -h - 0.1f), 0, () =>
            {
                g.Stage = 2;
                Disc(g, Mat.Gold, 0.62f, 0.12f, 16);
                Disc(g, Mat.Cream, 0.53f, 0.12f, 16, -0.03f);
                for (int i = 0; i < 12; i++)
                    g.In(Vector3.zero, Quaternion.Euler(0, 0, i * 30), () => g.Box(Mat.WoodDark, V(0, 0.44f, -0.1f), V(0.05f, i % 3 == 0 ? 0.13f : 0.07f, 0.03f), 0));
                g.Moving("ClockHour", V(0, 0, -0.12f), MovingPart.Motion.Rotate, Vector3.forward, -0.5f, 0, () =>
                    g.Box(Mat.WoodDark, V(-0.1f, 0.1f, 0), V(0.08f, 0.34f, 0.03f), 0, Quaternion.Euler(0, 0, 45)));
                g.Moving("ClockMinute", V(0, 0, -0.15f), MovingPart.Motion.Rotate, Vector3.forward, -6f, 0, () =>
                    g.Box(Mat.Red, V(0, 0.18f, 0), V(0.06f, 0.46f, 0.03f), 0));
                g.Box(Mat.Gold, V(0, 0, -0.17f), Vector3.one * 0.1f, 0.03f);
            });
            Spire(g, Roof.Blue, y1 - 0.05f, 1.2f, 2f, 4);
            g.Moving("Flag", V(0, y1 + 2.2f, 0), MovingPart.Motion.Swing, Vector3.up, 0.25f, 22f, () =>
            {
                g.Box(Mat.Gold, V(0, 0.4f, 0), V(0.05f, 0.9f, 0.05f), 0);
                g.Box(Mat.Red, V(0.34f, 0.66f, 0), V(0.62f, 0.34f, 0.03f), 0);
                g.Box(Mat.Gold, V(0.34f, 0.66f, 0), V(0.16f, 0.16f, 0.05f), 0, Quaternion.Euler(0, 0, 45));
            });
        });
        g.MinStage = 0;
        Chimney(g, 1.95f, 1.9f, 3.2f, 4.9f, 0.55f);
        // Mahya uçlarında altın süsler
        g.Stage = 2;
        foreach (Vector3 p in new[] { V(0, 4.5f, -2.7f), V(-2.95f, 4.85f, 1.1f), V(2.95f, 4.85f, 1.1f) })
        {
            g.Round(Mat.Gold, p, 0.1f, 0.05f, 0.24f, 6);
            g.Box(Mat.Gold, p + V(0, 0.32f, 0), Vector3.one * 0.19f, 0.05f, Quaternion.Euler(45, 0, 45));
        }
        // Budanmış fidanlar
        foreach (float s in Sides)
        {
            Vector3 p = V(s * 1.85f, 0, front + 0.1f);
            g.Round(Mat.Wood, Mat.WoodDark, p, 0.2f, 0.26f, 0.32f, 8, Quaternion.identity);
            g.Round(Mat.Leaf, p + V(0, 0.3f, 0), 0.27f, 0.2f, 0.36f, 9);
            g.Round(Mat.Leaf, p + V(0, 0.64f, 0), 0.22f, 0.13f, 0.32f, 9);
            g.Round(Mat.Leaf, p + V(0, 0.94f, 0), 0.15f, 0.02f, 0.28f, 9);
        }
        Scaffold(g, 3.2f, front - 0.5f, 3f);
    }

    // ------------------------------------------------------------------ fırın

    static void Bakery(Geo g)
    {
        var b = new Body { w = 3f, d = 3.3f, eave = 1.95f, ridge = 4f };
        g.In(V(-0.55f, 0, 0.45f), 0, () =>
        {
            Draw(g, b);
            Door(g, V(-0.82f, Base, -1.65f), 0.8f);
            Window(g, V(0.62f, 1.25f, -1.65f), 0, 1.05f, 0.72f, false, false);
            Window(g, V(0, 2.9f, -1.65f), 0, 0.42f, 0.46f, false, false);
            Window(g, V(-1.5f, 1.25f, 0), 90);
            Window(g, V(0, 1.25f, 1.65f), 180, 0.72f, 0.7f, true, false);
            Awning(g, V(0.62f, 1.98f, -1.75f), 1.55f, 0.75f, Mat.Red, 0.32f);
            // Ekmek tezgahı
            g.Box(Mat.WoodLight, V(0.62f, 0.74f, -2f), V(1.45f, 0.1f, 0.5f), 0.02f);
            foreach (float s in Sides) g.Box(Mat.Wood, V(0.62f + s * 0.62f, 0.35f, -2.12f), V(0.12f, 0.7f, 0.12f), 0.02f);
            for (int i = 0; i < 4; i++)
                g.Box(Mat.Bread, V(0.14f + i * 0.32f, 0.86f, -2f), V(0.2f, 0.17f, 0.4f), 0.07f, Quaternion.Euler(0, g.Range(-12f, 12f), 0));
        });

        // Kubbeli taş fırın
        g.In(V(1.78f, 0, 0.05f), 0, () =>
        {
            g.Stage = 1;
            StoneTower(g, 0, 0.92f, 0.9f, 0.7f, 10);
            g.Collider(V(0, 0.8f, 0), V(1.7f, 1.6f, 1.7f));
            g.Stage = 2;
            g.Round(Mat.Plaster, V(0, 0.7f, 0), 0.86f, 0.76f, 0.4f, 12);
            g.Round(Mat.Plaster, V(0, 1.1f, 0), 0.76f, 0.5f, 0.3f, 12);
            g.Round(Mat.Plaster, V(0, 1.4f, 0), 0.5f, 0.2f, 0.15f, 12);
            g.Box(Mat.Ember, V(0, 0.92f, -0.76f), V(0.56f, 0.4f, 0.2f), 0);
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / 5;
                g.Box(Mat.Stone, V(Mathf.Cos(a) * 0.38f, 0.8f + Mathf.Sin(a) * 0.42f, -0.84f), V(0.22f, 0.26f, 0.26f), 0.04f, Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90));
            }
            g.Box(Mat.Stone, V(0, 0.68f, -1f), V(0.95f, 0.12f, 0.4f), 0.04f);
            Chimney(g, 0.1f, 0.3f, 1.2f, 2.7f, 0.46f);
        });
        g.Stage = 2;
        LogPile(g, V(2.0f, 0, -1.45f), 0, 0.75f, 3, 0.1f);
        SackAt(g, V(-2.3f, 0, -1.55f), 20);
        SackAt(g, V(-2.02f, 0, -1.85f), -15);
        Barrel(g, V(-2.35f, 0, -0.95f), 0.95f);
        Sign(g, V(0.95f, 0, -1.95f), 1, () => // simit
        {
            for (int i = 0; i < 8; i++)
                g.In(Vector3.zero, Quaternion.Euler(0, 0, i * 45), () => g.Box(Mat.Bread, V(0, 0.14f, -0.07f), V(0.15f, 0.1f, 0.09f), 0.03f));
        });
        Scaffold(g, 2.8f, -1.7f, 2.4f);
    }

    // ------------------------------------------------------------------ pazar

    static void Market(Geo g)
    {
        var b = new Body { w = 2.3f, d = 3.6f, eave = 2f, ridge = 3.5f, end = 0.35f };
        g.In(V(0, 0, 1.3f), 90, () => Draw(g, b));
        Door(g, V(0, Base, 0.15f), 0.9f);
        foreach (float s in Sides)
        {
            Window(g, V(s * 1.15f, 1.25f, 0.15f), 0, 0.6f, 0.62f, false);
            Window(g, V(s * 1.8f, 1.25f, 1.3f), -90 * s);
            Lantern(g, V(s * 0.68f, 1.62f, -0.06f));
        }
        // Çatının ortasında küçük kule
        g.In(V(0, 0, 1.3f), 0, () =>
        {
            g.Stage = 2;
            g.Round(Mat.Plaster, V(0, 3.1f, 0), 0.52f, 0.52f, 0.85f, 8);
            for (int i = 0; i < 8; i++)
                g.In(Vector3.zero, i * 45 + 22.5f, () => g.Box(Mat.Wood, V(0.5f, 3.52f, 0), V(0.12f, 0.9f, 0.12f), 0.02f));
            Spire(g, Roof.Blue, 3.9f, 0.75f, 1f, 8);
            WeatherVane(g, V(0, 4.95f, 0));
        });

        // İki tezgah
        for (int k = 0; k < 2; k++)
        {
            float s = Sides[k];
            Mat cloth = k == 0 ? Mat.Red : Mat.Blue;
            g.In(V(s * 1.75f, 0, -1.35f), 0, () =>
            {
                g.Stage = 0;
                foreach (float x in Sides)
                {
                    g.Box(Mat.Wood, V(x * 0.9f, 1.05f, 0.5f), V(0.13f, 2.1f, 0.13f), 0.03f);
                    g.Box(Mat.Wood, V(x * 0.9f, 0.8f, -0.65f), V(0.13f, 1.6f, 0.13f), 0.03f);
                }
                g.Box(Mat.Wood, V(0, 2.05f, 0.5f), V(2.05f, 0.12f, 0.12f), 0.02f);
                g.Box(Mat.Wood, V(0, 1.58f, -0.65f), V(2.05f, 0.12f, 0.12f), 0.02f);
                g.Collider(V(0, 0.5f, -0.1f), V(1.9f, 1f, 0.9f));
                Awning(g, V(0, 2.18f, 0.6f), 2.1f, 1.45f, cloth, 0.52f);
                g.Box(Mat.WoodLight, V(0, 0.62f, -0.15f), V(1.75f, 0.1f, 0.85f), 0.02f);
                foreach (float x in Sides) g.Box(Mat.WoodDark, V(x * 0.7f, 0.3f, -0.15f), V(0.16f, 0.6f, 0.7f), 0.02f);
                Mat[] goods = k == 0 ? new[] { Mat.Pumpkin, Mat.Leaf, Mat.Red } : new[] { Mat.Bread, Mat.Gold, Mat.Flower };
                for (int i = 0; i < 3; i++) Crate(g, V((i - 1) * 0.56f, 0.66f, -0.2f), 0.4f, g.Range(-5f, 5f), goods[i]);
                Crate(g, V(-0.45f, 0, -0.95f), 0.42f, g.Range(-12f, 12f), goods[0]);
                Crate(g, V(0.1f, 0, -1f), 0.38f, g.Range(-12f, 12f), goods[1]);
            });
            Barrel(g, V(s * 2.55f, 0, 0.35f), 1f, k == 0 ? Mat.Red : Mat.Water);
        }
        SackAt(g, V(-2.15f, 0, 0.55f), 10);
        SackAt(g, V(2.1f, 0, 0.6f), -20);
        // Flama ipi
        g.Stage = 2;
        for (int i = 0; i < 7; i++)
        {
            float t = i / 6f, x = Mathf.Lerp(-0.85f, 0.85f, t), y = 2.12f - 0.28f * Mathf.Sin(Mathf.PI * t);
            g.Box(new[] { Mat.Red, Mat.Cream, Mat.Blue, Mat.Gold }[i % 4], V(x, y, -0.85f), V(0.17f, 0.17f, 0.03f), 0, Quaternion.Euler(0, 0, 45));
        }
        Sign(g, V(-0.55f, 0, -2.3f), 1, () => { Disc2(g, Mat.Gold, 0.17f); });
        Scaffold(g, 3f, -0.2f, 2.4f);
    }

    static void Disc2(Geo g, Mat m, float r) => Disc(g, m, r, 0.06f, 12, -0.07f);

    // ------------------------------------------------------------------ kereste atölyesi

    static void LumberMill(Geo g)
    {
        var b = new Body { w = 2.7f, d = 2.9f, eave = 2f, ridge = 3.8f, roof = Roof.Shingle, wall = Wall.Planks };
        g.In(V(-1.2f, 0, 0.95f), 0, () =>
        {
            Draw(g, b);
            Door(g, V(-0.5f, Base, -1.45f), 0.86f);
            Window(g, V(0.65f, 1.3f, -1.45f), 0, 0.55f, 0.6f, false, false);
            Window(g, V(0, 2.8f, -1.45f), 0, 0.4f, 0.42f, false, false);
            Window(g, V(-1.35f, 1.3f, 0), 90, 0.7f, 0.65f, true, false);
        });
        // Kereste sundurması
        var shed = new Body { w = 2.1f, d = 2.1f, eave = 1.85f, ridge = 2.75f, roof = Roof.Shingle, wall = Wall.Open, over = 0.3f, end = 0.25f };
        g.In(V(1.5f, 0, 1.35f), 90, () => Draw(g, shed));
        g.Stage = 2;
        LogPile(g, V(1.5f, 0, 1.6f), 0, 1.8f, 4, 0.16f);

        // Testere tezgahı: kütük bıçağın içinden ileri geri geçer
        const float tz = -1.35f, tx = 1.05f;
        g.Stage = 0;
        foreach (float x in new[] { -1.15f, 0f, 1.15f })
            foreach (float s in Sides)
                g.Box(Mat.Wood, V(tx + x, 0.36f, tz + s * 0.34f), V(0.16f, 0.72f, 0.16f), 0.03f);
        foreach (float s in Sides) g.Box(Mat.Wood, V(tx, 0.76f, tz + s * 0.3f), V(2.75f, 0.14f, 0.3f), 0.03f);
        g.Collider(V(tx, 0.6f, tz), V(2.8f, 1.2f, 1f));
        g.Stage = 2;
        g.Box(Mat.Metal, V(tx, 0.84f, tz), V(0.12f, 0.12f, 0.8f), 0.02f);
        foreach (float s in Sides) g.Box(Mat.WoodDark, V(tx, 0.84f, tz + s * 0.42f), V(0.26f, 0.26f, 0.14f), 0.04f);
        g.Moving("SawBlade", V(tx, 0.86f, tz), MovingPart.Motion.Rotate, Vector3.forward, -420f, 0, () =>
        {
            Disc(g, Mat.Steel, 0.56f, 0.045f, 20);
            Disc(g, Mat.Red, 0.2f, 0.09f, 10);
            Disc(g, Mat.Metal, 0.1f, 0.14f, 8);
            for (int i = 0; i < 16; i++)
                g.In(Vector3.zero, Quaternion.Euler(0, 0, i * 22.5f), () =>
                    g.Box(Mat.Steel, V(0, 0.56f, 0), V(0.13f, 0.13f, 0.045f), 0, Quaternion.Euler(0, 0, 25)));
            for (int i = 0; i < 4; i++)
                g.In(Vector3.zero, Quaternion.Euler(0, 0, i * 90), () => g.Box(Mat.Metal, V(0, 0.36f, 0), V(0.09f, 0.18f, 0.055f), 0));
        });
        g.Moving("LogCarriage", V(tx, 1f, tz), MovingPart.Motion.Slide, Vector3.right, 0.12f, 0.5f, () =>
        {
            foreach (float s in Sides) // ikiye biçilmiş kütük
            {
                g.Round(Mat.Wood, Mat.WoodLight, V(-0.8f, 0.01f, s * 0.13f), 0.15f, 0.15f, 1.6f, 8, Quaternion.Euler(0, 0, -90));
                g.Box(Mat.Metal, V(-0.72f, -0.1f, s * 0.2f), V(0.12f, 0.12f, 0.2f), 0.02f);
            }
        });
        // Talaş, tahta istifi, kütükler
        g.Round(Mat.ThatchA, V(tx + 0.1f, 0, tz - 0.62f), 0.36f, 0.05f, 0.24f, 9);
        for (int i = 0; i < 4; i++)
            for (int k = 0; k < 3; k++)
                g.Box(Mat.WoodLight, V(-1.5f + g.Range(-0.04f, 0.04f), 0.06f + i * 0.1f, -1.75f + (k - 1) * 0.24f), V(1.3f, 0.08f, 0.22f), 0.015f);
        LogPile(g, V(-2.75f, 0, 0.6f), 90, 1.5f, 3, 0.15f);
        // Kütüğe saplı balta
        g.Round(Mat.Wood, Mat.WoodLight, V(-0.2f, 0, -2.2f), 0.24f, 0.22f, 0.36f, 9, Quaternion.identity);
        g.Beam(Mat.WoodLight, V(-0.2f, 0.42f, -2.2f), V(0.2f, 0.86f, -2.2f), 0.07f);
        g.Box(Mat.Steel, V(-0.18f, 0.44f, -2.2f), V(0.26f, 0.2f, 0.06f), 0.015f, Quaternion.Euler(0, 0, -42));
        Sign(g, V(-2.75f, 0, -1.3f), 1, () =>
        {
            foreach (float s in Sides) g.Box(Mat.Steel, V(s * 0.07f, 0.02f, -0.06f), V(0.07f, 0.36f, 0.04f), 0, Quaternion.Euler(0, 0, s * 40));
        });
        Scaffold(g, 2.4f, -0.8f, 2.4f);
    }

    // ------------------------------------------------------------------ demirci

    static void Smithy(Geo g)
    {
        var b = new Body { w = 2.9f, d = 3f, eave = 2f, ridge = 3.9f, roof = Roof.Slate, wall = Wall.Stone };
        g.In(V(-1.25f, 0, 0.9f), 0, () =>
        {
            Draw(g, b);
            Door(g, V(-0.55f, Base, -1.58f), 0.9f);
            Window(g, V(0.75f, 1.3f, -1.55f), 0, 0.6f, 0.6f, false, false);
            Window(g, V(0, 2.85f, -1.5f), 0, 0.4f, 0.42f, false, false);
            Window(g, V(-1.55f, 1.3f, 0), 90, 0.7f, 0.65f, true, false);
            Lantern(g, V(0.17f, 1.65f, -1.8f));
        });
        var shed = new Body { w = 1.7f, d = 2.3f, eave = 1.95f, ridge = 2.7f, roof = Roof.Slate, wall = Wall.Open, over = 0.25f, end = 0.25f };
        g.In(V(1.55f, 0, 1.45f), 90, () => Draw(g, shed));

        // Ocak
        g.In(V(1.55f, 0, 0.05f), 0, () =>
        {
            g.Stage = 0;
            for (int i = 0; i < 3; i++) StoneRing(g, i * 0.24f, 1.35f, 0.95f, i);
            g.Box(Mat.Stone, V(0, 0.38f, 0), V(1.35f, 0.72f, 0.95f), 0);
            g.Collider(V(0, 1f, 0), V(1.6f, 2f, 1.2f));
            g.Stage = 2;
            g.Box(Mat.Ember, V(0, 0.8f, -0.12f), V(1f, 0.1f, 0.66f), 0);
            for (int i = 0; i < 14; i++)
                g.Box(i % 3 == 0 ? Mat.Ember : Mat.Metal, V(g.Range(-0.42f, 0.42f), 0.87f, g.Range(-0.38f, 0.15f)), Vector3.one * g.Range(0.1f, 0.17f), 0.03f,
                      Quaternion.Euler(g.Range(0, 90f), g.Range(0, 90f), 0));
            foreach (float s in Sides) g.Box(Mat.Stone, V(s * 0.6f, 1.15f, 0.2f), V(0.28f, 0.75f, 0.6f), 0.05f);
            g.Box(Mat.Stone, V(0, 1.75f, 0.25f), V(1.5f, 0.5f, 0.8f), 0.07f, Quaternion.identity, 0.6f);
            Chimney(g, 0, 0.25f, 1.9f, 4.1f, 0.62f);
        });

        // Örs ve kendi kendine vuran çekiç
        g.Stage = 2;
        g.Round(Mat.Wood, Mat.WoodLight, V(0.75f, 0, -1.65f), 0.3f, 0.27f, 0.42f, 9, Quaternion.identity);
        g.Box(Mat.Metal, V(0.75f, 0.5f, -1.65f), V(0.34f, 0.16f, 0.26f), 0.03f);
        g.Box(Mat.Metal, V(0.75f, 0.66f, -1.65f), V(0.68f, 0.18f, 0.3f), 0.04f);
        g.Box(Mat.Metal, V(1.14f, 0.68f, -1.65f), V(0.26f, 0.12f, 0.18f), 0.04f);
        g.Box(Mat.Ember, V(0.72f, 0.77f, -1.65f), V(0.4f, 0.05f, 0.09f), 0);
        foreach (float s in Sides) g.Box(Mat.Wood, V(-0.25f, 0.55f, -1.65f + s * 0.17f), V(0.16f, 1.1f, 0.12f), 0.02f);
        g.Moving("TripHammer", V(-0.25f, 0.96f, -1.65f), MovingPart.Motion.Strike, Vector3.forward, 0.9f, 28f, () =>
        {
            g.Box(Mat.WoodLight, V(0.42f, 0, 0), V(1.25f, 0.12f, 0.12f), 0.02f);
            g.Box(Mat.Metal, V(1.0f, -0.02f, 0), V(0.24f, 0.32f, 0.26f), 0.04f);
        });
        // Bileği taşı
        foreach (float s in Sides) g.Box(Mat.Wood, V(2.3f, 0.32f, -1.65f + s * 0.2f), V(0.5f, 0.12f, 0.1f), 0.02f);
        foreach (float s in Sides) foreach (float x in Sides) g.Box(Mat.Wood, V(2.3f + x * 0.22f, 0.2f, -1.65f + s * 0.2f), V(0.1f, 0.4f, 0.1f), 0.02f);
        g.Moving("Grindstone", V(2.3f, 0.45f, -1.65f), MovingPart.Motion.Rotate, Vector3.forward, 160f, 0, () =>
        {
            Disc(g, Mat.Stone, 0.34f, 0.17f, 14);
            g.Box(Mat.Metal, Vector3.zero, V(0.08f, 0.08f, 0.62f), 0);
            g.Box(Mat.Wood, V(0, 0.1f, -0.32f), V(0.07f, 0.28f, 0.05f), 0);
        });
        Barrel(g, V(2.5f, 0, -0.75f), 1f, Mat.Water);
        Barrel(g, V(-2.55f, 0, -1.05f));
        for (int i = 0; i < 5; i++) g.Box(Mat.Steel, V(-2.0f + (i % 2) * 0.05f, 0.05f + i / 2 * 0.1f, -1.35f + i % 2 * 0.2f), V(0.5f, 0.1f, 0.17f), 0.02f);
        Sign(g, V(-0.75f, 0, -2.35f), -1, () =>
        {
            g.Box(Mat.Metal, V(0, 0.09f, -0.07f), V(0.3f, 0.14f, 0.07f), 0.02f);
            g.Box(Mat.WoodDark, V(0, -0.08f, -0.06f), V(0.06f, 0.24f, 0.05f), 0);
        });
        Scaffold(g, 2.6f, -0.9f, 2.4f);
    }

    // ------------------------------------------------------------------ değirmen

    static void Windmill(Geo g)
    {
        var barn = new Body { w = 1.7f, d = 1.9f, eave = 1.45f, ridge = 2.5f, over = 0.3f, end = 0.3f, wall = Wall.Planks };
        g.In(V(1.75f, 0, 0.75f), 90, () => Draw(g, barn));
        g.Collider(V(0, 2f, 0.3f), V(2.7f, 4f, 2.7f));
        g.In(V(0, 0, 0.3f), 0, () =>
        {
            const int n = 10;
            const float y0 = 1f, y1 = 4.2f, r0 = 1.4f, r1 = 1.02f;
            g.Stage = 0;
            StoneTower(g, 0, 1.55f, 1.45f, y0, 12);
            float k = 1 / Mathf.Cos(Mathf.PI / n);
            for (int i = 0; i < n; i++) // eğik dikmeler
            {
                Vector3 d = Quaternion.Euler(0, (i + 0.5f) * 360f / n, 0) * Vector3.right;
                g.Beam(Mat.Wood, d * r0 * k + V(0, y0, 0), d * r1 * k + V(0, y1, 0), 0.15f);
            }
            g.Stage = 1;
            g.Round(Mat.Plaster, V(0, y0, 0), r0 * k, r1 * k, y1 - y0, n);
            foreach (float y in new[] { y0, 2.55f, y1 - 0.14f })
            {
                float r = Mathf.Lerp(r0, r1, (y - y0) / (y1 - y0)) * k + 0.07f;
                g.Round(Mat.Wood, V(0, y, 0), r, r - 0.02f, 0.17f, n);
            }
            Door(g, V(0, Base, -1.6f), 0.86f);
            Window(g, V(1.28f, 2f, 0), -90, 0.45f, 0.55f, false);
            Window(g, V(-1.28f, 2f, 0), 90, 0.45f, 0.55f, false);
            g.Stage = 2;
            Spire(g, Roof.Tile, y1, 1.45f, 1.9f, n);
            // Pervane kapının değil, sol yan cephenin üstünde: kapı doğudaki yola bakarken pervane kameraya dönük kalır
            g.In(Vector3.zero, 90, () => g.Box(Mat.Wood, V(0, 3.9f, -1.35f), V(0.34f, 0.34f, 1.3f), 0.05f));
            g.In(Vector3.zero, 90, () => g.Moving("Sails", V(0, 3.9f, -2.05f), MovingPart.Motion.Rotate, Vector3.forward, -28f, 0, () =>
            {
                Disc(g, Mat.WoodDark, 0.27f, 0.3f, 8);
                Disc(g, Mat.Gold, 0.13f, 0.4f, 8, -0.02f);
                for (int i = 0; i < 4; i++)
                    g.In(Vector3.zero, Quaternion.Euler(0, 0, i * 90 + 20), () =>
                    {
                        g.Box(Mat.Wood, V(0, 1.15f, 0), V(0.13f, 2.3f, 0.11f), 0.025f);
                        g.In(V(0, 0, 0), Quaternion.Euler(0, 9, 0), () =>
                        {
                            g.Box(i % 2 == 0 ? Mat.Cream : Mat.Red, V(0.31f, 1.4f, 0.02f), V(0.5f, 1.6f, 0.03f), 0);
                            for (int j = 0; j < 5; j++) g.Box(Mat.WoodLight, V(0.3f, 0.62f + j * 0.39f, -0.03f), V(0.6f, 0.06f, 0.05f), 0);
                            g.Box(Mat.WoodLight, V(0.58f, 1.4f, -0.03f), V(0.07f, 1.7f, 0.06f), 0);
                        });
                    });
            }));
        });
        g.Stage = 2;
        SackAt(g, V(-0.95f, 0, -1.7f), 15);
        SackAt(g, V(-1.3f, 0, -1.5f), -25);
        SackAt(g, V(-1.1f, 0.42f, -1.6f), 60);
        Barrel(g, V(1.15f, 0, -1.55f));
        Hay(g, V(2.1f, 0, -0.75f), 8);
        Hay(g, V(1.95f, 0.38f, -0.72f), -10, 0.9f);
        // Değirmen taşı
        g.In(V(-1.75f, 0.4f, -0.95f), Quaternion.Euler(12, 25, 0), () => { Disc(g, Mat.Stone, 0.42f, 0.16f, 14); Disc(g, Mat.WoodDark, 0.09f, 0.18f, 8); });
        Scaffold(g, 2.2f, -1.9f, 3.4f);
    }

    // ------------------------------------------------------------------ çiftlik evi

    static void Farmhouse(Geo g)
    {
        var b = new Body { w = 3.1f, d = 3.1f, eave = 1.9f, ridge = 4f, roof = Roof.Thatch };
        g.In(V(-0.75f, 0, 0.5f), 0, () =>
        {
            Draw(g, b);
            Door(g, V(-0.6f, Base, -1.55f));
            Window(g, V(0.75f, 1.25f, -1.55f), 0);
            Window(g, V(0, 2.95f, -1.55f), 0, 0.44f, 0.46f, true, false);
            Window(g, V(-1.55f, 1.25f, 0), 90);
            Window(g, V(0, 1.25f, 1.55f), 180, 0.72f, 0.7f, true, false);
            Lantern(g, V(0.12f, 1.62f, -1.75f));
            Chimney(g, -0.9f, 0.7f, 2.5f, 4.35f, 0.55f);
            WeatherVane(g, V(0, 4.25f, -0.9f));
        });
        var shed = new Body { w = 1.6f, d = 2.2f, eave = 1.6f, ridge = 2.55f, roof = Roof.Thatch, wall = Wall.Open, over = 0.25f, end = 0.2f };
        g.In(V(1.55f, 0, 0.75f), 0, () =>
        {
            Draw(g, shed);
            g.Stage = 2;
            Hay(g, V(-0.38f, 0, 0.35f), 90);
            Hay(g, V(0.2f, 0, 0.35f), 88);
            Hay(g, V(-0.1f, 0.4f, 0.35f), 95);
            Hay(g, V(0.35f, 0, -0.55f), 10);
        });
        // Küçük sebze bahçesi
        g.In(V(1.45f, 0, -1.65f), 0, () =>
        {
            g.Stage = 2;
            foreach (float s in Sides)
            {
                g.Box(Mat.Wood, V(0, 0.11f, s * 0.52f), V(1.7f, 0.2f, 0.12f), 0.03f);
                g.Box(Mat.Wood, V(s * 0.82f, 0.11f, 0), V(0.12f, 0.2f, 1f), 0.03f);
            }
            g.Box(Mat.WoodDark, V(0, 0.07f, 0), V(1.6f, 0.13f, 1f), 0);
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = V((i % 4 - 1.5f) * 0.38f, 0.2f, i < 4 ? -0.23f : 0.23f);
                g.Box(i < 4 ? Mat.Pumpkin : Mat.Leaf, p, V(0.27f, 0.22f, 0.27f), 0.08f, Quaternion.Euler(0, g.Range(0, 90f), 0));
                g.Box(Mat.Leaf, p + Vector3.up * 0.13f, V(0.08f, 0.1f, 0.08f), 0.02f, Quaternion.Euler(g.Range(-15f, 15f), 0, g.Range(-15f, 15f)));
            }
        });
        Barrel(g, V(0.35f, 0, -1.5f), 0.95f, Mat.Water);
        Crate(g, V(-2.2f, 0, -1.6f), 0.42f, 12, Mat.Pumpkin);
        SackAt(g, V(-2.05f, 0, -2.05f), 30);
        Scaffold(g, 2.8f, -1.7f, 2.4f);
    }

    // ------------------------------------------------------------------ taş atölyesi

    static void StoneWorkshop(Geo g)
    {
        var b = new Body { w = 2.2f, d = 2.2f, eave = 1.9f, ridge = 3.3f, roof = Roof.Slate, wall = Wall.Stone, over = 0.35f, end = 0.3f };
        g.In(V(-0.6f, 0, 0.6f), 0, () =>
        {
            Draw(g, b);
            Door(g, V(-0.3f, Base, -1.18f), 0.8f);
            Window(g, V(0.62f, 1.3f, -1.15f), 0, 0.42f, 0.5f, false, false);
            Window(g, V(-1.2f, 1.3f, 0), 90, 0.6f, 0.6f, false, false);
        });
        // Vinç: taş blok sallanır, makara döner
        g.In(V(1.35f, 0, 0.1f), 0, () =>
        {
            g.Stage = 0;
            g.Box(Mat.Stone, V(0, 0.12f, 0), V(0.6f, 0.24f, 0.6f), 0.05f);
            g.Box(Mat.Wood, V(0, 1.4f, 0), V(0.22f, 2.6f, 0.22f), 0.04f);
            g.Beam(Mat.Wood, V(0, 2.6f, 0.35f), V(0, 2.75f, -1.35f), 0.19f);
            g.Beam(Mat.Wood, V(0, 1.8f, -0.05f), V(0, 2.6f, -0.8f), 0.13f);
            g.Collider(V(0, 1.2f, 0), V(0.6f, 2.4f, 0.6f));
            g.Stage = 2;
            g.Beam(Mat.Sack, V(0, 2.62f, -0.9f), V(0, 1f, -0.26f), 0.035f);
            g.Moving("CraneLoad", V(0, 2.68f, -1.22f), MovingPart.Motion.Swing, V(1, 0, 0.5f).normalized, 0.22f, 6f, () =>
            {
                g.Box(Mat.Sack, V(0, -0.72f, 0), V(0.04f, 1.45f, 0.04f), 0);
                g.Box(Mat.Metal, V(0, -1.4f, 0), V(0.12f, 0.14f, 0.12f), 0.02f);
                g.Box(Mat.Stone, V(0, -1.7f, 0), V(0.6f, 0.45f, 0.45f), 0.05f);
                g.Box(Mat.Metal, V(0, -1.7f, 0), V(0.08f, 0.49f, 0.49f), 0);
            });
            g.Moving("Winch", V(0, 0.98f, -0.24f), MovingPart.Motion.Rotate, Vector3.right, 60f, 0, () =>
            {
                g.Round(Mat.Sack, Mat.Wood, V(-0.2f, 0, 0), 0.13f, 0.13f, 0.4f, 10, Quaternion.Euler(0, 0, -90));
                g.Box(Mat.Metal, V(0.27f, 0.12f, 0), V(0.05f, 0.34f, 0.06f), 0);
                g.Box(Mat.WoodLight, V(0.36f, 0.27f, 0), V(0.18f, 0.07f, 0.07f), 0.01f);
            });
        });
        // İşlenmiş taş blokları, su çarklı bileği
        g.Stage = 2;
        for (int i = 0; i < 5; i++)
            g.Box(Mat.Stone, V(0.02f + (i % 3) * 0.42f + (i > 2 ? 0.2f : 0), 0.16f + (i > 2 ? 0.32f : 0), -1.45f), V(0.4f, 0.31f, 0.42f), 0.04f, Quaternion.Euler(0, g.Range(-5f, 5f), 0));
        g.Beam(Mat.WoodLight, V(-1.62f, 0.03f, -1.05f), V(-1.55f, 0.85f, -0.8f), 0.06f);
        g.Box(Mat.Metal, V(-1.55f, 0.85f, -0.8f), V(0.42f, 0.09f, 0.09f), 0.02f, Quaternion.Euler(0, 0, 8));
        Scaffold(g, 2f, -0.8f, 2.2f);
    }

    // ------------------------------------------------------------------ depo

    static void Warehouse(Geo g)
    {
        var b = new Body { w = 2.9f, d = 2.8f, eave = 2.1f, ridge = 3.9f, wall = Wall.Planks, over = 0.35f, end = 0.35f };
        g.In(V(0, 0, 0.4f), 0, () =>
        {
            Draw(g, b);
            // Çapraz destekli geniş kapı
            g.Entrance(V(0, 0, -1.46f));
            g.Stage = 1;
            foreach (float s in Sides)
            {
                g.Box(Mat.Wood, V(s * 0.47f, 1.1f, -1.46f), V(0.9f, 1.6f, 0.1f), 0.02f);
                foreach (float k in Sides)
                {
                    g.Box(Mat.WoodLight, V(s * 0.47f, 1.1f + k * 0.73f, -1.54f), V(0.9f, 0.14f, 0.07f), 0.02f);
                    g.Box(Mat.WoodLight, V(s * 0.47f + k * 0.38f, 1.1f, -1.54f), V(0.14f, 1.6f, 0.07f), 0.02f);
                }
                g.Beam(Mat.WoodLight, V(s * 0.15f, 0.42f, -1.53f), V(s * 0.8f, 1.78f, -1.53f), 0.1f);
                g.Box(Mat.Metal, V(s * 0.1f, 1.1f, -1.6f), V(0.05f, 0.24f, 0.06f), 0);
            }
            g.Box(Mat.Stone, V(0, 0.13f, -1.75f), V(2f, 0.24f, 0.6f), 0.05f);
            Window(g, V(1.45f, 1.3f, 0), -90, 0.6f, 0.5f, false, false);
            Window(g, V(-1.45f, 1.3f, 0), 90, 0.6f, 0.5f, false, false);
            Window(g, V(0, 2.75f, -1.4f), 0, 0.5f, 0.5f, true, false);
            Lantern(g, V(-1.15f, 1.65f, -1.62f));
            // Yük makarası
            g.Stage = 2;
            g.Box(Mat.Wood, V(0, 3.45f, -1.75f), V(0.18f, 0.2f, 1.3f), 0.03f);
            g.Moving("Pulley", V(0, 3.18f, -2.3f), MovingPart.Motion.Swing, Vector3.forward, 0.1f, 170f, () =>
            {
                Disc(g, Mat.WoodDark, 0.2f, 0.1f, 12);
                Disc(g, Mat.Gold, 0.07f, 0.14f, 8);
                g.Box(Mat.WoodLight, V(0, 0.1f, 0), V(0.06f, 0.14f, 0.12f), 0);
            });
            g.Box(Mat.Metal, V(0, 3.27f, -2.3f), V(0.06f, 0.28f, 0.17f), 0);
            g.Moving("Load", V(0, 1.75f, -2.3f), MovingPart.Motion.Slide, Vector3.up, 0.1f, 0.18f, () =>
            {
                g.Box(Mat.Sack, V(0, 0.95f, 0), V(0.035f, 1.32f, 0.035f), 0); // üst ucu makaranın ve kirişin içinde kalır
                Crate(g, V(0, -0.12f, 0), 0.42f, 0);
            });
        });
        g.Stage = 2;
        Crate(g, V(-1.35f, 0, -1.5f), 0.55f, 8);
        Crate(g, V(-1.42f, 0.55f, -1.48f), 0.42f, -14);
        Crate(g, V(-0.85f, 0, -1.8f), 0.38f, 25);
        Barrel(g, V(1.3f, 0, -1.45f), 1.05f);
        Barrel(g, V(1.65f, 0, -0.98f), 0.95f);
        SackAt(g, V(0.95f, 0, -1.85f), 20);
        Scaffold(g, 2.4f, -1.4f, 2.4f);
    }
}
