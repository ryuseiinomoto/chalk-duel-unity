using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// 軸（ローカルの Y）のまわりに断面の線を回した形（ろくろの形）。体・頭・マフラー・袴・笠など。
    /// 断面の線 P は (r = 軸からの距離, y = 高さ) の点の列。下の端から外側を通って上の端へ（反時計回り）並べる。
    /// 同じ点を2つ続けると、そこは角（法線を分ける）になる。
    ///
    /// UV：u は軸のまわりの角度（背中のまん中が 0.5、正面がつなぎ目の 0/1）、v は断面の線にそった長さの割合（下が 0）。
    /// 形と UV が式で決まっているので、体のどこに当たったかを UV（塗料の絵の場所）に直せる（Locate）。
    /// </summary>
    public sealed class LatheShape
    {
        public readonly Vector2[] P;
        /// <summary>断面の線のはじめから各点までの長さ</summary>
        public readonly float[] S;
        /// <summary>断面の線の全部の長さ</summary>
        public readonly float Len;
        /// <summary>u の向きの大きさの目安（いちばん太いところの一周の長さ）</summary>
        public readonly float MaxCirc;

        public LatheShape(Vector2[] pts)
        {
            P = pts;
            S = new float[pts.Length];
            float maxR = 0f;
            for (int i = 1; i < pts.Length; i++) S[i] = S[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            for (int i = 0; i < pts.Length; i++) maxR = Mathf.Max(maxR, pts[i].x);
            Len = Mathf.Max(1e-4f, S[pts.Length - 1]);
            MaxCirc = 2f * Mathf.PI * maxR;
        }

        // ---- 形を作る道具（断面の線）----

        /// <summary>カプセル（下の半球のまん中 y0、上の半球のまん中 y1、半径 r）。n は半球の分け数</summary>
        public static Vector2[] Capsule(float r, float y0, float y1, int n)
        {
            var l = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.PI / 2f + Mathf.PI / 2f * i / n;
                l.Add(new Vector2(Mathf.Cos(a) * r, y0 + Mathf.Sin(a) * r));
            }
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI / 2f * i / n;
                l.Add(new Vector2(Mathf.Cos(a) * r, y1 + Mathf.Sin(a) * r));
            }
            l[0] = new Vector2(0f, l[0].y);
            l[l.Count - 1] = new Vector2(0f, l[l.Count - 1].y);
            return l.ToArray();
        }

        /// <summary>球（まん中の高さ cy、半径 r）。n は下から上までの分け数</summary>
        public static Vector2[] Sphere(float r, float cy, int n)
        {
            var p = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.PI / 2f + Mathf.PI * i / n;
                p[i] = new Vector2(Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            p[0].x = 0f;
            p[n].x = 0f;
            return p;
        }

        /// <summary>ドーナツの断面（輪の半径 R、管の半径 t、たての つぶれ sy）。内側からはじめて一周</summary>
        public static Vector2[] Ring(float R, float t, float sy, float cy, int n)
        {
            var p = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float w = -Mathf.PI + 2f * Mathf.PI * i / n;
                p[i] = new Vector2(R + t * Mathf.Cos(w), cy + t * sy * Mathf.Sin(w));
            }
            return p;
        }

        /// <summary>角を丸めた筒（半径 r、下 y0・上 y1、角の丸み b）。上下はふさぐ</summary>
        public static Vector2[] RoundedCylinder(float r, float y0, float y1, float b, int n)
        {
            var l = new List<Vector2> { new Vector2(0f, y0) };
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.PI / 2f + Mathf.PI / 2f * i / n;
                l.Add(new Vector2(r - b + Mathf.Cos(a) * b, y0 + b + Mathf.Sin(a) * b));
            }
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI / 2f * i / n;
                l.Add(new Vector2(r - b + Mathf.Cos(a) * b, y1 - b + Mathf.Sin(a) * b));
            }
            l.Add(new Vector2(0f, y1));
            return l.ToArray();
        }

        // ---- 形（メッシュ）----

        /// <summary>
        /// メッシュを作る。seg = まわりの分け数。radial(u, v) を渡すと半径をその倍率でゆがめる（袴のひだ・手作りのゆがみ）。
        /// 法線は断面の線から求める（ゆがみは小さいとみなす）
        /// </summary>
        public Mesh Build(int seg, System.Func<float, float, float> radial, string name)
        {
            int n = P.Length;
            int cols = seg + 1;
            var v = new Vector3[n * cols];
            var nr = new Vector3[n * cols];
            var uv = new Vector2[n * cols];
            var tris = new List<int>((n - 1) * seg * 6);
            for (int i = 0; i < n; i++)
            {
                Vector2 n2 = ProfileNormal(i);
                float vv = S[i] / Len;
                for (int j = 0; j <= seg; j++)
                {
                    float u = j / (float)seg;
                    float a = 2f * Mathf.PI * (u - 0.5f);
                    float sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                    float r = P[i].x;
                    if (radial != null && r > 1e-5f) r *= radial(u, vv);
                    int k = i * cols + j;
                    v[k] = new Vector3(-r * sa, P[i].y, -r * ca);
                    nr[k] = new Vector3(n2.x * -sa, n2.y, n2.x * -ca);
                    uv[k] = new Vector2(u, vv);
                }
            }
            for (int i = 0; i < n - 1; i++)
            {
                if ((P[i] - P[i + 1]).sqrMagnitude < 1e-12f) continue; // 角のための同じ点
                for (int j = 0; j < seg; j++)
                {
                    int a = i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            Mesh m = new Mesh();
            m.name = name;
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v;
            m.normals = nr;
            m.uv = uv;
            m.SetTriangles(tris, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private Vector2 SegNormal(int k)
        {
            Vector2 d = P[k + 1] - P[k];
            float l = d.magnitude;
            if (l < 1e-6f) return Vector2.zero;
            return new Vector2(d.y / l, -d.x / l);
        }

        private Vector2 ProfileNormal(int i)
        {
            int n = P.Length;
            bool closed = (P[0] - P[n - 1]).sqrMagnitude < 1e-10f;
            Vector2 prev = Vector2.zero, next = Vector2.zero;
            if (i > 0) prev = SegNormal(i - 1);
            else if (closed) prev = SegNormal(n - 2);
            if (i < n - 1) next = SegNormal(i);
            else if (closed) next = SegNormal(0);
            // 角：同じ点が続くところは、片側の法線だけ使う
            if (i < n - 1 && (P[i] - P[i + 1]).sqrMagnitude < 1e-12f) next = Vector2.zero;
            if (i > 0 && (P[i] - P[i - 1]).sqrMagnitude < 1e-12f) prev = Vector2.zero;
            if (i > 0 && prev == Vector2.zero && (P[i] - P[i - 1]).sqrMagnitude < 1e-12f && i > 1) prev = Vector2.zero;
            Vector2 s = prev + next;
            if (s.sqrMagnitude < 1e-10f) s = prev != Vector2.zero ? prev : (next != Vector2.zero ? next : Vector2.up);
            // 軸の上の点（はじめと終わりの r = 0）は、まっすぐ上か下
            if (P[i].x < 1e-5f && (i == 0 || i == n - 1)) s = new Vector2(0f, i == 0 ? -1f : 1f);
            return s.normalized;
        }

        // ---- 場所を UV に直す（塗料）----

        /// <summary>断面の線の上で、v（長さの割合）のところの (r, y) と、線の向き（単位）</summary>
        public Vector2 PointAt(float v, out Vector2 tangent)
        {
            float s = Mathf.Clamp01(v) * Len;
            for (int i = 0; i < P.Length - 1; i++)
            {
                float l = S[i + 1] - S[i];
                if (s <= S[i + 1] || i == P.Length - 2)
                {
                    float t = l > 1e-6f ? Mathf.Clamp01((s - S[i]) / l) : 0f;
                    Vector2 d = P[i + 1] - P[i];
                    tangent = d.sqrMagnitude > 1e-12f ? d.normalized : Vector2.up;
                    return P[i] + d * t;
                }
            }
            tangent = Vector2.up;
            return P[P.Length - 1];
        }

        /// <summary>(u, v) の場所のローカルの点（ゆがみなし）</summary>
        public Vector3 Point3(float u, float v)
        {
            Vector2 t;
            Vector2 q = PointAt(v, out t);
            float a = 2f * Mathf.PI * (u - 0.5f);
            return new Vector3(-q.x * Mathf.Sin(a), q.y, -q.x * Mathf.Cos(a));
        }

        /// <summary>
        /// ローカルの点 p に いちばん近い表面の場所。返り値は表面からの距離（中なら負）。
        /// u, v は UV、rho はその表面の点の軸からの距離、tan2 はその場所の断面の線の向き
        /// </summary>
        public float Locate(Vector3 p, out float u, out float v, out float rho, out Vector2 tan2)
        {
            float pr = Mathf.Sqrt(p.x * p.x + p.z * p.z);
            Vector2 q = new Vector2(pr, p.y);
            float best = float.MaxValue, bestS = 0f, sign = 1f;
            Vector2 bestC = q, bestT = Vector2.up;
            for (int k = 0; k < P.Length - 1; k++)
            {
                Vector2 a = P[k], ab = P[k + 1] - a;
                float l2 = ab.sqrMagnitude;
                if (l2 < 1e-12f) continue;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / l2);
                Vector2 c = a + ab * t;
                float d = (q - c).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    bestS = S[k] + Mathf.Sqrt(l2) * t;
                    bestC = c;
                    bestT = ab / Mathf.Sqrt(l2);
                    Vector2 n2 = new Vector2(ab.y, -ab.x);
                    sign = Vector2.Dot(q - c, n2) < 0f ? -1f : 1f;
                }
            }
            u = Mathf.Atan2(-p.x, -p.z) / (2f * Mathf.PI) + 0.5f;
            v = bestS / Len;
            rho = bestC.x;
            tan2 = bestT;
            return Mathf.Sqrt(best) * sign;
        }
    }
}
