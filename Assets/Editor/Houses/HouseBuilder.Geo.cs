using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class HouseBuilder
{
    /// <summary>Tek mesh olacak parça. İsimsiz olan binanın sabit gövdesi, isimliler hareketli parçalardır.</summary>
    class Part
    {
        public string name;
        public Vector3 position, axis;
        public Quaternion rotation = Quaternion.identity;
        public MovingPart.Motion motion;
        public float speed, amplitude;
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int>[] tris = new List<int>[(int)Mat.Count];

        public Part() { for (int i = 0; i < tris.Length; i++) tris[i] = new List<int>(); }

        public int TriangleCount { get { int n = 0; foreach (var t in tris) n += t.Count / 3; return n; } }

        public List<Mat> Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            var used = new List<Mat>();
            for (int i = 0; i < tris.Length; i++) if (tris[i].Count > 0) used.Add((Mat)i);
            mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) mesh.SetTriangles(tris[(int)used[i]], i);
            mesh.RecalculateNormals(); // köşeler paylaşılmadığı için düz gölgeleme
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return used;
        }
    }

    class Geo
    {
        public Matrix4x4 At = Matrix4x4.identity;
        public readonly List<Part> Parts = new List<Part> { new Part() };
        public readonly List<Bounds> Colliders = new List<Bounds>();
        /// <summary>Şu an çizilen şeyin ait olduğu aşama: 0 temel+karkas, 1 duvar, 2 çatı+eşya.</summary>
        public int Stage;
        /// <summary>Çatının üstünde duran kısımlar için: buradaki her şey en erken bu aşamada görünür.</summary>
        public int MinStage;
        /// <summary>Kapı eşiğinin yeri ve dışarı bakan yönü.</summary>
        public Vector3 DoorAt, DoorOut;
        public void Entrance(Vector3 p) { DoorAt = At.MultiplyPoint3x4(p); DoorOut = At.MultiplyVector(Vector3.back); }
        readonly int maxStage;
        readonly System.Random rng;
        Part current;

        public Geo(int seed, int maxStage)
        {
            rng = new System.Random(seed);
            this.maxStage = maxStage;
            current = Parts[0];
        }

        public bool UnderConstruction => maxStage < 2;
        public float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public Mat Pick(params Mat[] m) => m[rng.Next(m.Length)];

        // ---- yerleştirme

        public void In(Vector3 pos, float yaw, Action draw) => In(pos, Quaternion.Euler(0, yaw, 0), draw);

        public void In(Vector3 pos, Quaternion rot, Action draw)
        {
            Matrix4x4 was = At;
            At = was * Matrix4x4.TRS(pos, rot, Vector3.one);
            draw();
            At = was;
        }

        /// <summary>Hareketli parça. İçindeki her şey pivota göre çizilir ve ayrı bir obje olur.</summary>
        public void Moving(string name, Vector3 pivot, MovingPart.Motion motion, Vector3 axis, float speed, float amplitude, Action draw)
        {
            var part = new Part { name = name, position = At.MultiplyPoint3x4(pivot), rotation = At.rotation, motion = motion, axis = axis, speed = speed, amplitude = amplitude };
            Parts.Add(part);
            Part was = current;
            Matrix4x4 at = At;
            int stage = Stage;
            current = part; At = Matrix4x4.identity; Stage = 2;
            draw();
            current = was; At = at; Stage = stage;
        }

        public void Collider(Vector3 center, Vector3 size)
        {
            Vector3 s = At.MultiplyVector(size); // yalnızca 90 derecelik dönüşlerde kullanılır
            Colliders.Add(new Bounds(At.MultiplyPoint3x4(center), new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))));
        }

        // ---- yüzeyler

        /// <summary>Dışbükey yüz; sarım yönü 'outward' ipucuna göre düzeltilir.</summary>
        void Face(Mat m, Vector3 outward, Vector3[] p, Vector2[] uv)
        {
            if (Mathf.Max(Stage, MinStage) > maxStage) return;
            bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), outward) < 0;
            int start = current.verts.Count;
            for (int i = 0; i < p.Length; i++) { current.verts.Add(At.MultiplyPoint3x4(p[i])); current.uvs.Add(uv[i]); }
            List<int> t = current.tris[(int)m];
            for (int i = 1; i < p.Length - 1; i++)
            {
                t.Add(start);
                t.Add(start + (flip ? i + 1 : i));
                t.Add(start + (flip ? i : i + 1));
            }
        }

        // KUBIKOS dokuları küp açılımıdır; temiz desen yalnızca bu dikey şeritte bulunur (1 m = 0.25 V).
        const float U0 = 0.31f, UW = 0.16f;

        public void Beam(Mat m, Vector3 a, Vector3 b, float thick, float extra = 0.04f)
        {
            Box(m, (a + b) / 2, new Vector3(thick, Vector3.Distance(a, b) + extra, thick), thick * 0.18f,
                Quaternion.FromToRotation(Vector3.up, b - a));
        }

        public void Box(Mat m, Vector3 c, Vector3 size, float bevel) => Box(m, c, size, bevel, Quaternion.identity);

        /// <summary>Pahlı kutu. taper: üst yüzün alt yüze oranı. noBottom: görünmeyen alt yüzü çizme.</summary>
        public void Box(Mat m, Vector3 c, Vector3 size, float bevel, Quaternion rot, float taper = 1f, bool noBottom = false)
        {
            Vector3 h = size / 2;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            bool sharp = bevel < 0.012f; // gözle seçilmeyen pahları çizme
            if (sharp) bevel = 0;
            float vOff = Range(0, Mathf.Max(0, 1 - Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * 0.25f));

            Vector3 Corner(Vector3 s, int axis) // 'axis' yüzündeki köşe
            {
                Vector3 p = Vector3.zero;
                for (int i = 0; i < 3; i++) p[i] = s[i] * (h[i] - (i == axis ? 0 : bevel));
                return p;
            }
            void Emit(int axis, Vector3 outward, params Vector3[] p)
            {
                if (noBottom && outward.y < -0.1f) return;
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                if (size[u] > size[v]) { int t = u; u = v; v = t; } // damar uzun kenar boyunca
                var uv = new Vector2[p.Length];
                for (int i = 0; i < p.Length; i++)
                {
                    float a = (p[i][u] + h[u]) / Mathf.Max(1f, size[u]);
                    float b = (p[i][v] + h[v]) * 0.25f * Mathf.Min(1f, 4f / size[v]);
                    uv[i] = new Vector2(U0 + UW * a, vOff + b);
                    float k = Mathf.Lerp(1, taper, (p[i].y / h.y + 1) / 2);
                    p[i] = c + rot * new Vector3(p[i].x * k, p[i].y, p[i].z * k);
                }
                Face(m, rot * outward, p, uv);
            }

            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3, d = (a + 2) % 3;
                for (int sa = -1; sa <= 1; sa += 2)
                {
                    Vector3 S(int sb, int sd) { Vector3 s = Vector3.zero; s[a] = sa; s[b] = sb; s[d] = sd; return s; }
                    Vector3 n = Vector3.zero; n[a] = sa;
                    Emit(a, n, Corner(S(-1, -1), a), Corner(S(1, -1), a), Corner(S(1, 1), a), Corner(S(-1, 1), a));
                    if (sharp) continue;
                    for (int sb = -1; sb <= 1; sb += 2) // a-b kenar pahı
                    {
                        Vector3 e = n; e[b] = sb;
                        Emit(a, e, Corner(S(sb, -1), a), Corner(S(sb, 1), a), Corner(S(sb, 1), b), Corner(S(sb, -1), b));
                    }
                }
            }
            if (sharp) return;
            for (int i = 0; i < 8; i++)
            {
                Vector3 s = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
                Emit(0, s, Corner(s, 0), Corner(s, 1), Corner(s, 2));
            }
        }

        /// <summary>n kenarlı kesik koni / silindir. c: alt yüzün merkezi, eksen: rot * yukarı. Bir yüzü tam +X'e bakar.</summary>
        public void Round(Mat side, Mat cap, Vector3 c, float r0, float r1, float height, int n, Quaternion rot)
        {
            Vector3 P(float a, float r, float y) => c + rot * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            float step = Mathf.PI * 2 / n, vLen = Mathf.Min(1f, height * 0.25f), v0 = Range(0, 1 - vLen);
            float uLen = UW * Mathf.Min(1f, step * Mathf.Max(r0, r1));
            for (int i = 0; i < n; i++)
            {
                float a = (i - 0.5f) * step, b = (i + 0.5f) * step, u = U0 + (UW - uLen) * ((i * 7 % n) / (float)n);
                Vector3 outward = rot * new Vector3(Mathf.Cos(i * step), (r0 - r1) / Mathf.Max(0.01f, height), Mathf.Sin(i * step));
                Face(side, outward, new[] { P(a, r0, 0), P(b, r0, 0), P(b, r1, height), P(a, r1, height) },
                     new[] { new Vector2(u, v0), new Vector2(u + uLen, v0), new Vector2(u + uLen, v0 + vLen), new Vector2(u, v0 + vLen) });
            }
            for (int k = 0; k < 2; k++)
            {
                float r = k == 0 ? r0 : r1;
                if (r < 0.03f) continue;
                var p = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    float a = (i - 0.5f) * step;
                    p[i] = P(a, r, k * height);
                    uv[i] = new Vector2(U0 + UW * (0.5f + 0.5f * Mathf.Cos(a)), 0.625f + 0.1f * Mathf.Sin(a));
                }
                Face(cap, rot * (k == 0 ? Vector3.down : Vector3.up), p, uv);
            }
        }

        public void Round(Mat m, Vector3 c, float r0, float r1, float height, int n) => Round(m, m, c, r0, r1, height, n, Quaternion.identity);

        /// <summary>XY çokgenini Z boyunca uzatır. 'hub' noktasından bütün kenarlar görünmelidir.</summary>
        public void Prism(Mat m, Mat topMat, List<Vector2> poly, Vector2 hub, float z0, float z1)
        {
            Vector2 min = poly[0], max = poly[0];
            foreach (Vector2 p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            Vector2 UV(float a, float b) => new Vector2(U0 + UW * a, 0.52f + 0.21f * b); // tek küp yüzüne sığdır
            Vector2 Cap(Vector2 p) => UV((p.x - min.x) / (max.x - min.x), (p.y - min.y) / (max.y - min.y));
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                foreach (float z in new[] { z0, z1 })
                    if (Mathf.Abs((a.x - hub.x) * (b.y - hub.y) - (b.x - hub.x) * (a.y - hub.y)) > 1e-5f)
                        Face(m, Vector3.forward * (z - (z0 + z1) / 2),
                             new[] { new Vector3(hub.x, hub.y, z), new Vector3(a.x, a.y, z), new Vector3(b.x, b.y, z) },
                             new[] { Cap(hub), Cap(a), Cap(b) });
                Vector2 e = (a + b) / 2, d = b - a, nrm = new Vector2(d.y, -d.x).normalized;
                if (Vector2.Dot(nrm, e - (min + max) / 2) < 0) nrm = -nrm;
                float va = (a.y - min.y) / (max.y - min.y), vb = (b.y - min.y) / (max.y - min.y);
                Face(nrm.y > 0.3f ? topMat : m, nrm,
                     new[] { new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0), new Vector3(b.x, b.y, z1), new Vector3(a.x, a.y, z1) },
                     new[] { UV(0, va), UV(0, vb), UV(1, vb), UV(1, va) });
            }
        }
    }
}
