using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// ろくろで作れない形：曲がった管（弓・弦）・刀の刃・床に置く四角。
    /// 三角形の向き：Unity は (A, B, C) の Cross(B - A, C - A) の向きが表。
    /// </summary>
    public static class FigMesh
    {
        /// <summary>
        /// 道にそった管。path = 中心の点、radius = 点ごとの半径、side = 横の向きの目安（管の断面の x）、flat = 横の太さの倍率。
        /// caps = 両はしをふさぐ。UV：u = まわり、v = 長さの割合
        /// </summary>
        public static Mesh Tube(Vector3[] path, float[] radius, int radial, Vector3 side, float flat, bool caps, string name)
        {
            int n = path.Length;
            int cols = radial + 1;
            var v = new List<Vector3>(n * cols + 2);
            var nr = new List<Vector3>(n * cols + 2);
            var uv = new List<Vector2>(n * cols + 2);
            var t = new List<int>();
            float total = 0f;
            var len = new float[n];
            for (int i = 1; i < n; i++)
            {
                total += Vector3.Distance(path[i - 1], path[i]);
                len[i] = total;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                Vector3 s = (side - tan * Vector3.Dot(side, tan)).normalized;
                Vector3 b = Vector3.Cross(tan, s);
                for (int j = 0; j <= radial; j++)
                {
                    float a = 2f * Mathf.PI * j / radial;
                    Vector3 o = s * (Mathf.Cos(a) * flat) + b * Mathf.Sin(a);
                    v.Add(path[i] + o * radius[i]);
                    nr.Add((s * (Mathf.Cos(a) / flat) + b * Mathf.Sin(a)).normalized);
                    uv.Add(new Vector2(j / (float)radial, total > 0f ? len[i] / total : 0f));
                }
            }
            for (int i = 0; i < n - 1; i++)
            {
                for (int j = 0; j < radial; j++)
                {
                    int a = i * cols + j, bb = a + 1, c = a + cols, d = c + 1;
                    AddQuad(t, v, nr, a, bb, c, d);
                }
            }
            if (caps)
            {
                for (int e = 0; e < 2; e++)
                {
                    int i = e == 0 ? 0 : n - 1;
                    Vector3 tan = (path[Mathf.Min(n - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized * (e == 0 ? -1f : 1f);
                    int center = v.Count;
                    v.Add(path[i]);
                    nr.Add(tan);
                    uv.Add(new Vector2(0.5f, e));
                    int start = v.Count;
                    for (int j = 0; j <= radial; j++)
                    {
                        v.Add(v[i * cols + j]);
                        nr.Add(tan);
                        uv.Add(uv[i * cols + j]);
                    }
                    for (int j = 0; j < radial; j++) AddTri(t, v, nr, center, start + j, start + j + 1);
                }
            }
            return Finish(v, nr, uv, t, name);
        }

        /// <summary>三角形を、法線（頂点の法線の平均）の側が表になる向きで足す</summary>
        public static void AddTri(List<int> t, List<Vector3> v, List<Vector3> n, int a, int b, int c)
        {
            Vector3 f = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            Vector3 want = n[a] + n[b] + n[c];
            if (Vector3.Dot(f, want) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
            else { t.Add(a); t.Add(c); t.Add(b); }
        }

        /// <summary>四角（a b / c d の並び）を2つの三角形で足す</summary>
        public static void AddQuad(List<int> t, List<Vector3> v, List<Vector3> n, int a, int b, int c, int d)
        {
            AddTri(t, v, n, a, b, c);
            AddTri(t, v, n, b, d, c);
        }

        public static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// 刀の刃（根元が原点、先が +z、峰が +y、刃が -y）。少し反って、先は切っ先になる。
        /// UV：u = 峰 0 → 刃 1、v = 根元 0 → 先 1。面ごとに法線を分ける（しのぎの角が光る）
        /// </summary>
        public static Mesh Blade(float len, float width, float thick, float sori, string name)
        {
            // 断面：峰の上（左右）・しのぎ（左右）・刃
            Vector2[] sec =
            {
                new Vector2(thick * 0.36f, width * 0.5f),
                new Vector2(thick * 0.5f, width * 0.12f),
                new Vector2(0f, -width * 0.5f),
                new Vector2(-thick * 0.5f, width * 0.12f),
                new Vector2(-thick * 0.36f, width * 0.5f),
            };
            float[] secU = { 0f, 0.35f, 1f, 0.35f, 0f };
            const int st = 26;
            var ring = new Vector3[st + 1, sec.Length];
            for (int i = 0; i <= st; i++)
            {
                float f = i / (float)st;
                float z = f * len;
                float y0 = sori * f * f;
                float taper = Mathf.Lerp(1f, 0.72f, f);
                // 切っ先：最後の 1 割で刃の線が峰へ上がる
                float k = Mathf.Clamp01((f - 0.88f) / 0.12f);
                float kk = Mathf.Pow(k, 1.6f);
                for (int s = 0; s < sec.Length; s++)
                {
                    Vector2 q = sec[s];
                    float yy = q.y * taper;
                    if (s == 2) yy = Mathf.Lerp(yy, width * 0.45f * taper, kk);
                    else if (s == 1 || s == 3) yy = Mathf.Lerp(yy, width * 0.47f * taper, kk);
                    float xx = q.x * taper * (1f - 0.85f * kk);
                    if (i == st) { xx = 0f; yy = width * 0.48f * taper; }
                    ring[i, s] = new Vector3(xx, yy + y0, z);
                }
            }
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            // 面ごと（断面の辺ごと）に頂点を分ける
            for (int s = 0; s < sec.Length; s++)
            {
                int s2 = (s + 1) % sec.Length;
                int baseIdx = v.Count;
                for (int i = 0; i <= st; i++)
                {
                    Vector3 a = ring[i, s], b = ring[i, s2];
                    Vector3 along = ring[Mathf.Min(st, i + 1), s] - ring[Mathf.Max(0, i - 1), s];
                    Vector3 across = b - a;
                    Vector3 nn = Vector3.Cross(along, across).normalized;
                    // 外向きにそろえる（断面のまん中から離れる向き）
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 c = new Vector3(0f, ring[i, 1].y * 0.5f + ring[i, 2].y * 0.25f + ring[i, 0].y * 0.25f, mid.z);
                    if (Vector3.Dot(nn, mid - c) < 0f) nn = -nn;
                    if (nn.sqrMagnitude < 0.5f) nn = Vector3.up;
                    v.Add(a); n.Add(nn); uv.Add(new Vector2(secU[s], i / (float)st));
                    v.Add(b); n.Add(nn); uv.Add(new Vector2(secU[s2], i / (float)st));
                }
                for (int i = 0; i < st; i++)
                {
                    int a = baseIdx + i * 2, b = a + 1, c = a + 2, d = a + 3;
                    AddQuad(t, v, n, a, b, c, d);
                }
            }
            // 根元のふた
            int cb = v.Count;
            for (int s = 0; s < sec.Length; s++)
            {
                v.Add(ring[0, s]); n.Add(Vector3.back); uv.Add(new Vector2(secU[s], 0f));
            }
            for (int s = 1; s < sec.Length - 1; s++) AddTri(t, v, n, cb, cb + s, cb + s + 1);
            return Finish(v, n, uv, t, name);
        }

        /// <summary>床に置く四角（XZ 面、上が表、1 × 1、まん中が原点）</summary>
        public static Mesh Quad(string name)
        {
            var v = new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            var n = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            var t = new List<int>();
            AddQuad(t, v, n, 0, 1, 2, 3);
            return Finish(v, n, uv, t, name);
        }
    }
}
