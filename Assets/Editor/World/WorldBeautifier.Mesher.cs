using System.Collections.Generic;
using UnityEngine;

// Alan ızgarası (mesafe / yükseklik) ve organik gövde ağ örgüsü: üst yüzey marching-squares,
// kenardan aşağı kıvrılan uçurum perdesi.
public static partial class WorldBeautifier
{
    const int Sub = 3;               // hücre başına örnek
    const float Res = 1f / Sub;      // ince ızgara adımı (m)
    const float WalkY = 1f;          // yürünebilir küp üst yüzeyi
    const float ShoulderY = 0.955f;  // küp kenarına yaslanan çimen omuzun yüksekliği

    class Grid
    {
        public int nx, nz;
        public float x0, z0;
        public float[] d;      // yürünebilir alana işaretli mesafe (+ dışarı)
        public float[] obs;    // en yakın engele (köprü, ray, başka ada) mesafe
        public float[] f;      // gövde alanı: > 0 gövdenin içinde, ~ dış kenara mesafe
        public float[] h;      // üst yüzey yüksekliği
        public float[] tall;   // 1 = yüksek manzara kamerayı kapatmaz, 0 = alçak kalmalı
        public bool island;    // küp uçurumlarını örtmesi gereken ada gövdesi mi

        public float X(int i) => x0 + i * Res;
        public float Z(int j) => z0 + j * Res;
        public bool Contains(float x, float z) =>
            x >= x0 && z >= z0 && x <= x0 + (nx - 1) * Res && z <= z0 + (nz - 1) * Res;

        public float Bil(float[] a, float x, float z)
        {
            float fx = Mathf.Clamp((x - x0) / Res, 0f, nx - 1.001f);
            float fz = Mathf.Clamp((z - z0) / Res, 0f, nz - 1.001f);
            int i = (int)fx, j = (int)fz;
            float tx = fx - i, tz = fz - j;
            int k = j * nx + i;
            return Mathf.Lerp(Mathf.Lerp(a[k], a[k + 1], tx), Mathf.Lerp(a[k + nx], a[k + nx + 1], tx), tz);
        }

        public Vector2 Grad(float[] a, float x, float z)
        {
            return new Vector2(Bil(a, x + Res, z) - Bil(a, x - Res, z),
                               Bil(a, x, z + Res) - Bil(a, x, z - Res)) / (2f * Res);
        }
    }

    // ------------------------------------------------------------------ noise
    static float seedX = 2000f, seedZ = 3000f;

    static float N(float x, float z, float freq, float shift = 0f) =>
        Mathf.PerlinNoise(x * freq + seedX + shift, z * freq + seedZ + shift * 0.37f);

    static float Fbm(float x, float z, float freq, float shift = 0f) =>
        N(x, z, freq, shift) * 0.58f + N(x, z, freq * 2.1f, shift + 17f) * 0.28f + N(x, z, freq * 4.3f, shift + 31f) * 0.14f;

    static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    static void Blur(float[] a, int nx, int nz, int passes)
    {
        var tmp = new float[a.Length];
        for (int p = 0; p < passes; p++)
        {
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    float l = a[j * nx + Mathf.Max(i - 1, 0)], r = a[j * nx + Mathf.Min(i + 1, nx - 1)];
                    tmp[k] = (l + 2f * a[k] + r) * 0.25f;
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    float u = tmp[Mathf.Max(j - 1, 0) * nx + i], v = tmp[Mathf.Min(j + 1, nz - 1) * nx + i];
                    a[k] = (u + 2f * tmp[k] + v) * 0.25f;
                }
        }
    }

    // ------------------------------------------------------------------ island grid
    static Grid BuildIslandGrid(Island isl, List<Obstacle> obstacles, HashSet<Vector2Int> walkable)
    {
        const int margin = 12;
        var g = new Grid { island = true };
        int cx0 = isl.min.x - margin, cz0 = isl.min.y - margin;
        int cx1 = isl.max.x + 1 + margin, cz1 = isl.max.y + 1 + margin;
        g.x0 = cx0; g.z0 = cz0;
        g.nx = (cx1 - cx0) * Sub + 1;
        g.nz = (cz1 - cz0) * Sub + 1;
        int n = g.nx * g.nz;
        g.d = new float[n]; g.obs = new float[n]; g.f = new float[n]; g.h = new float[n]; g.tall = new float[n];

        // --- işaretli mesafe (sınır hücrelerine tam mesafe)
        var inner = new List<Vector2Int>();
        var outerSet = new HashSet<Vector2Int>();
        foreach (var c in isl.cells)
        {
            bool edge = false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    var q = new Vector2Int(c.x + dx, c.y + dz);
                    if (isl.cells.Contains(q)) continue;
                    edge = true;
                    outerSet.Add(q);
                }
            if (edge) inner.Add(c);
        }
        var outer = new List<Vector2Int>(outerSet);
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                float x = g.X(i), z = g.Z(j);
                bool inside = isl.cells.Contains(new Vector2Int(cx0 + i / Sub, cz0 + j / Sub));
                var list = inside ? outer : inner;
                float best = float.MaxValue;
                for (int c = 0; c < list.Count; c++)
                {
                    float dx = Mathf.Max(list[c].x - x, 0f, x - (list[c].x + 1));
                    float dz = Mathf.Max(list[c].y - z, 0f, z - (list[c].y + 1));
                    float s = dx * dx + dz * dz;
                    if (s < best) best = s;
                }
                g.d[j * g.nx + i] = inside ? -Mathf.Sqrt(best) : Mathf.Sqrt(best);
            }

        // --- engeller (köprüler, raylar, iskeleler, diğer adalar)
        for (int k = 0; k < n; k++) g.obs[k] = 1e6f;
        foreach (var o in obstacles)
        {
            if (o.root == isl.root.transform && isl.cells.Contains(o.cell)) continue;
            int i0 = Mathf.Max(0, Mathf.CeilToInt((o.min.x - Res * 0.5f - g.x0) / Res));
            int i1 = Mathf.Min(g.nx - 1, Mathf.FloorToInt((o.max.x + Res * 0.5f - g.x0) / Res));
            int j0 = Mathf.Max(0, Mathf.CeilToInt((o.min.y - Res * 0.5f - g.z0) / Res));
            int j1 = Mathf.Min(g.nz - 1, Mathf.FloorToInt((o.max.y + Res * 0.5f - g.z0) / Res));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    g.obs[j * g.nx + i] = 0f;
        }
        Chamfer(g.obs, g.nx, g.nz);

        // --- kamera kuralı: yürünebilir bir hücrenin hemen güneyinde yüksek manzara olmaz
        ComputeTall(g, walkable);

        // --- kuzey yönü (bulanık mesafenin gradyanı)
        var soft = (float[])g.d.Clone();
        Blur(soft, g.nx, g.nz, 5);

        var width = new float[n];
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                int k = j * g.nx + i;
                float x = g.X(i), z = g.Z(j);
                int il = Mathf.Max(i - 1, 0), ir = Mathf.Min(i + 1, g.nx - 1);
                int jd = Mathf.Max(j - 1, 0), ju = Mathf.Min(j + 1, g.nz - 1);
                var grad = new Vector2(soft[j * g.nx + ir] - soft[j * g.nx + il], soft[ju * g.nx + i] - soft[jd * g.nx + i]);
                float north = grad.sqrMagnitude > 1e-8f ? Smooth(Mathf.InverseLerp(-0.25f, 0.6f, grad.normalized.y)) : 0.5f;

                float baseW = Mathf.Lerp(0.8f, 1.45f, north) + (Fbm(x, z, 0.33f, 3f) - 0.5f) * 0.8f;
                float big = Smooth(Mathf.InverseLerp(0.38f, 0.60f, N(x, z, 0.085f, 71f))) *
                            Mathf.Lerp(0.9f, 8.0f, g.tall[k] * Mathf.Lerp(0.4f, 1f, north));
                float w = Mathf.Min(baseW + big, Mathf.Max(0.3f, (g.obs[k] - 0.45f) * 0.6f));
                width[k] = w;
                g.f[k] = w - g.d[k];
            }
        Blur(g.f, g.nx, g.nz, 1);

        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                int k = j * g.nx + i;
                float x = g.X(i), z = g.Z(j), dd = g.d[k], f = g.f[k];
                float y = ShoulderY;
                if (dd > 0f)
                {
                    float t = Mathf.Clamp01(dd / Mathf.Max(width[k], 0.05f));
                    y -= 0.26f * t * t;
                    float mask = Smooth(Mathf.InverseLerp(0.6f, 2.6f, dd)) * Smooth(Mathf.InverseLerp(0.15f, 2.8f, f));
                    float amp = (1.1f + 4.2f * Fbm(x, z, 0.11f, 133f)) * Mathf.Lerp(0.2f, 1f, g.tall[k]);
                    y += mask * (amp + (N(x, z, 1.1f, 9f) - 0.5f) * 0.35f);
                    float rim = 1f - Mathf.Clamp01(f / 0.8f);
                    y -= rim * rim * 0.22f;
                }
                g.h[k] = y;
            }
        return g;
    }

    static void Chamfer(float[] a, int nx, int nz)
    {
        const float o = Res, dg = Res * 1.41421356f;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * nx + i;
                float v = a[k];
                if (i > 0) v = Mathf.Min(v, a[k - 1] + o);
                if (j > 0)
                {
                    v = Mathf.Min(v, a[k - nx] + o);
                    if (i > 0) v = Mathf.Min(v, a[k - nx - 1] + dg);
                    if (i < nx - 1) v = Mathf.Min(v, a[k - nx + 1] + dg);
                }
                a[k] = v;
            }
        for (int j = nz - 1; j >= 0; j--)
            for (int i = nx - 1; i >= 0; i--)
            {
                int k = j * nx + i;
                float v = a[k];
                if (i < nx - 1) v = Mathf.Min(v, a[k + 1] + o);
                if (j < nz - 1)
                {
                    v = Mathf.Min(v, a[k + nx] + o);
                    if (i < nx - 1) v = Mathf.Min(v, a[k + nx + 1] + dg);
                    if (i > 0) v = Mathf.Min(v, a[k + nx - 1] + dg);
                }
                a[k] = v;
            }
    }

    /// <summary>Oyun kamerası oyuncunun 5 m güneyinde ve 5 m yukarısında: bu aralığa giren yüksek şeyler görüşü kapatır.</summary>
    static bool BlocksCamera(HashSet<Vector2Int> walkable, float x, float z, float extra = 0f)
    {
        int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
        int half = Mathf.CeilToInt(5f + extra), ahead = Mathf.CeilToInt(8f + extra);
        for (int dz = 0; dz <= ahead; dz++)
            for (int dx = -half; dx <= half; dx++)
                if (walkable.Contains(new Vector2Int(cx + dx, cz + dz))) return true;
        return false;
    }

    static void ComputeTall(Grid g, HashSet<Vector2Int> walkable)
    {
        // hücre çözünürlüğünde hesapla, ince ızgaraya yay ve yumuşat
        int cw = (g.nx - 1) / Sub, ch = (g.nz - 1) / Sub;
        var cell = new float[cw * ch];
        for (int cj = 0; cj < ch; cj++)
            for (int ci = 0; ci < cw; ci++)
                cell[cj * cw + ci] = BlocksCamera(walkable, g.x0 + ci + 0.5f, g.z0 + cj + 0.5f) ? 0f : 1f;
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
                g.tall[j * g.nx + i] = cell[Mathf.Min(j / Sub, ch - 1) * cw + Mathf.Min(i / Sub, cw - 1)];
        Blur(g.tall, g.nx, g.nz, 6);
    }

    // ------------------------------------------------------------------ islet grid
    static Grid BuildIsletGrid(Vector2 center, float radius, float topY, float hill, bool tallAllowed)
    {
        var g = new Grid { island = false };
        int half = Mathf.CeilToInt(radius * 1.45f) + 2;
        g.x0 = Mathf.Floor(center.x) - half;
        g.z0 = Mathf.Floor(center.y) - half;
        g.nx = half * 2 * Sub + 1;
        g.nz = half * 2 * Sub + 1;
        int n = g.nx * g.nz;
        g.d = new float[n]; g.obs = new float[n]; g.f = new float[n]; g.h = new float[n]; g.tall = new float[n];
        for (int j = 0; j < g.nz; j++)
            for (int i = 0; i < g.nx; i++)
            {
                int k = j * g.nx + i;
                float x = g.X(i), z = g.Z(j);
                float dist = Vector2.Distance(new Vector2(x, z), center);
                float r = radius * (0.62f + 0.75f * N(x, z, 0.22f, 211f));
                float f = r - dist;
                g.f[k] = f;
                g.d[k] = 100f;            // adacıkta yürünebilir alan yok
                g.obs[k] = 100f;
                g.tall[k] = tallAllowed ? 1f : 0f;
                float inside = Smooth(f / Mathf.Max(radius * 0.8f, 0.5f));
                float rim = 1f - Mathf.Clamp01(f / 0.8f);
                g.h[k] = topY + inside * hill * (0.35f + 0.9f * Fbm(x, z, 0.3f, 57f)) +
                         (N(x, z, 1.0f, 5f) - 0.5f) * 0.2f - rim * rim * 0.3f;
            }
        return g;
    }

    // ------------------------------------------------------------------ mesh
    static readonly float[] IslandDepths = { 0f, 0.18f, 0.45f, 0.85f, 1.4f, 2.1f, 2.9f, 3.8f, 4.8f, 6.0f, 7.4f };

    static float CliffOffset(float x, float z, float y, float depth)
    {
        float lip = 0.10f * Mathf.Clamp01(depth / 0.2f) * (1f - Mathf.Clamp01((depth - 0.3f) / 0.5f));
        float body = Smooth(Mathf.InverseLerp(0.25f, 1.4f, depth));
        float strata = (Mathf.PerlinNoise(x * 0.42f + y * 0.31f + 300f, z * 0.42f - y * 0.27f + 500f) - 0.5f) * 0.9f;
        float ledge = Mathf.Sin(y * 2.4f + Mathf.PerlinNoise(x * 0.15f + 240f, z * 0.15f + 190f) * 6f) * 0.12f;
        return lip + body * (-0.18f + strata + ledge) - 0.028f * depth * depth;
    }

    /// <param name="cullInside">Küplerin altında kalan (d &lt; -cullInside) iç kısım atlanır.</param>
    /// <param name="isletRadius">&gt; 0 ise uçurum bir noktaya doğru daralan yüzen kaya profili alır.</param>
    static Mesh BuildBodyMesh(Grid g, float cullInside, float isletRadius, string name)
    {
        var verts = new List<Vector3>();
        var cols = new List<Color>();
        var tris = new List<int>();
        int n = g.nx * g.nz;
        var corner = new int[n];
        var hEdge = new int[n];
        var vEdge = new int[n];
        for (int k = 0; k < n; k++) corner[k] = hEdge[k] = vEdge[k] = -1;
        var next = new Dictionary<int, int>();
        var topColor = new Color(1f, 1f, 0f, 1f);

        int Corner(int i, int j)
        {
            int k = j * g.nx + i;
            if (corner[k] < 0)
            {
                corner[k] = verts.Count;
                verts.Add(new Vector3(g.X(i), g.h[k], g.Z(j)));
                cols.Add(topColor);
            }
            return corner[k];
        }

        int Cross(int ia, int ja, int ib, int jb)
        {
            int ka = ja * g.nx + ia, kb = jb * g.nx + ib;
            int[] store = ja == jb ? hEdge : vEdge;
            int key = Mathf.Min(ka, kb);
            if (store[key] < 0)
            {
                float fa = g.f[ka], fb = g.f[kb];
                float t = Mathf.Clamp01(fa / (fa - fb));
                store[key] = verts.Count;
                verts.Add(new Vector3(Mathf.Lerp(g.X(ia), g.X(ib), t), Mathf.Lerp(g.h[ka], g.h[kb], t), Mathf.Lerp(g.Z(ja), g.Z(jb), t)));
                cols.Add(topColor);
            }
            return store[key];
        }

        var poly = new List<int>(8);
        var kind = new List<int>(8);
        var ci = new int[4];
        var cj = new int[4];
        for (int j = 0; j < g.nz - 1; j++)
            for (int i = 0; i < g.nx - 1; i++)
            {
                // yukarıdan bakınca saat yönünde
                ci[0] = i; cj[0] = j; ci[1] = i; cj[1] = j + 1; ci[2] = i + 1; cj[2] = j + 1; ci[3] = i + 1; cj[3] = j;
                bool any = false, allDeep = true;
                for (int c = 0; c < 4; c++)
                {
                    int k = cj[c] * g.nx + ci[c];
                    if (g.f[k] > 0f) any = true;
                    if (g.d[k] > -cullInside) allDeep = false;
                }
                if (!any || allDeep) continue;
                poly.Clear(); kind.Clear();
                for (int c = 0; c < 4; c++)
                {
                    int b = (c + 1) & 3;
                    bool ina = g.f[cj[c] * g.nx + ci[c]] > 0f, inb = g.f[cj[b] * g.nx + ci[b]] > 0f;
                    if (ina) { poly.Add(Corner(ci[c], cj[c])); kind.Add(0); }
                    if (ina != inb) { poly.Add(Cross(ci[c], cj[c], ci[b], cj[b])); kind.Add(ina ? 1 : 2); }
                }
                for (int p = 1; p < poly.Count - 1; p++)
                {
                    tris.Add(poly[0]); tris.Add(poly[p]); tris.Add(poly[p + 1]);
                }
                for (int p = 0; p < poly.Count; p++)
                {
                    int q = (p + 1) % poly.Count;
                    if (kind[p] == 1 && kind[q] == 2) next[poly[p]] = poly[q];
                }
            }

        // --- dış kenar halkaları -> uçurum perdesi
        var depths = IslandDepths;
        if (isletRadius > 0f)
        {
            float total = isletRadius * 1.9f + 1.2f;
            depths = new float[10];
            for (int r = 0; r < depths.Length; r++)
            {
                float u = r / (float)(depths.Length - 1);
                depths[r] = total * Mathf.Pow(u, 1.5f);
            }
            depths[1] = Mathf.Min(depths[1], 0.2f);
        }
        float totalDepth = depths[depths.Length - 1];

        var seen = new HashSet<int>();
        var loop = new List<int>();
        foreach (var start in new List<int>(next.Keys))
        {
            if (seen.Contains(start)) continue;
            loop.Clear();
            int cur = start;
            while (seen.Add(cur))
            {
                loop.Add(cur);
                if (!next.TryGetValue(cur, out cur)) break;
            }
            int m = loop.Count;
            if (m < 3 || cur != start) continue;

            var outward = new Vector2[m];
            Vector2 centroid = Vector2.zero;
            for (int a = 0; a < m; a++)
            {
                Vector3 p = verts[loop[a]];
                centroid += new Vector2(p.x, p.z);
                Vector2 gr = -g.Grad(g.f, p.x, p.z);
                if (gr.sqrMagnitude < 1e-6f)
                {
                    Vector3 pa = verts[loop[(a + m - 1) % m]], pb = verts[loop[(a + 1) % m]];
                    gr = new Vector2(-(pb.z - pa.z), pb.x - pa.x);
                }
                outward[a] = gr.normalized;
            }
            centroid /= m;
            for (int pass = 0; pass < 2; pass++)
            {
                var sm = new Vector2[m];
                for (int a = 0; a < m; a++)
                    sm[a] = (outward[(a + m - 1) % m] + outward[a] * 2f + outward[(a + 1) % m]).normalized;
                outward = sm;
            }

            var prev = loop.ToArray();
            for (int r = 1; r < depths.Length; r++)
            {
                var row = new int[m];
                float depth = depths[r];
                for (int a = 0; a < m; a++)
                {
                    Vector3 top = verts[loop[a]];
                    float y = top.y - depth;
                    Vector2 xz = new Vector2(top.x, top.z);
                    Vector2 q;
                    float u = depth / totalDepth;
                    if (isletRadius > 0f)
                    {
                        // dibe doğru merkeze toplanan damla biçimli kaya
                        float pull = Mathf.Pow(u, 1.35f) * 0.96f;
                        float wob = (Mathf.PerlinNoise(top.x * 0.5f + y * 0.33f + 300f, top.z * 0.5f - y * 0.29f + 500f) - 0.5f) * 0.9f * Smooth(u * 4f) * (1f - u);
                        q = Vector2.Lerp(xz, centroid, pull) + outward[a] * (wob + 0.10f * Mathf.Clamp01(depth / 0.2f) * (1f - u));
                    }
                    else
                    {
                        float off = CliffOffset(top.x, top.z, y, depth);
                        q = xz + outward[a] * off;
                        if (g.island && y > -4.4f)
                            for (int it = 0; it < 5 && g.Bil(g.d, q.x, q.y) < 0.14f; it++)
                            {
                                off = off * 0.5f + 0.07f;
                                q = xz + outward[a] * off;
                            }
                    }
                    row[a] = verts.Count;
                    verts.Add(new Vector3(q.x, y, q.y));
                    float grass = Mathf.Clamp01(1.25f - (depth + (N(top.x, top.z, 1.7f, 88f) - 0.5f) * 0.35f) / 0.5f);
                    float rock = Smooth(Mathf.InverseLerp(0.8f, 1.7f, depth + (N(top.x, top.z, 0.6f, 44f) - 0.5f) * 0.9f));
                    float shade = Mathf.Lerp(1f, 0.86f, Smooth(depth / 4f));
                    cols.Add(new Color(grass, rock, 1f, shade));
                }
                for (int a = 0; a < m; a++)
                {
                    int b = (a + 1) % m;
                    tris.Add(prev[b]); tris.Add(prev[a]); tris.Add(row[a]);
                    tris.Add(prev[b]); tris.Add(row[a]); tris.Add(row[b]);
                }
                prev = row;
            }
        }

        var mesh = new Mesh { name = name };
        if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
