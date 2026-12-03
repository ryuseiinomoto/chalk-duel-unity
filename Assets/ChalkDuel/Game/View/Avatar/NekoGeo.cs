using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View.Avatar
{
    /// <summary>
    /// three.js の形（CylinderGeometry・SphereGeometry・TorusGeometry・ConeGeometry・BoxGeometry・ExtrudeGeometry）を同じ式で作る。
    /// Web 版の outfit.js・avatar.js の数字をそのまま使うため、形は three.js の座標（右手系、モデルは +z を向き、左手が +x）で作り、
    /// 最後に ToMesh で Unity の座標（x を反転。UniVRM が VRM 1.0 を読むときと同じ）にする。x を反転すると表と裏が入れかわるので、三角の順も逆にする。
    /// 作るのはスキンを選んだときの1回だけ（毎コマは作らない）。
    /// </summary>
    internal sealed class Geo
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public int Count { get { return V.Count; } }

        /// <summary>行列をかける（three の Object3D の matrix。位置・回転・大きさ）</summary>
        public Geo Apply(Matrix4x4 m)
        {
            Matrix4x4 nm = m.inverse.transpose;
            for (int i = 0; i < V.Count; i++) V[i] = m.MultiplyPoint3x4(V[i]);
            for (int i = 0; i < N.Count; i++)
            {
                Vector3 n = nm.MultiplyVector(N[i]);
                N[i] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
            }
            return this;
        }

        /// <summary>three の position・rotation（XYZ の順のオイラー角、ラジアン）・scale と同じ行列</summary>
        public static Matrix4x4 Trs(Vector3 pos, Vector3 eulerXYZ, Vector3 scale)
        {
            return Matrix4x4.TRS(pos, Euler(eulerXYZ), scale);
        }

        /// <summary>three の Euler（順は XYZ。行列は Rx * Ry * Rz）。three の座標のまま使う</summary>
        public static Quaternion Euler(Vector3 r)
        {
            return Quaternion.AngleAxis(r.x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(r.y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(r.z * Mathf.Rad2Deg, Vector3.forward);
        }

        public void Add(Geo g)
        {
            int o = V.Count;
            V.AddRange(g.V);
            N.AddRange(g.N);
            UV.AddRange(g.UV);
            for (int i = 0; i < g.T.Count; i++) T.Add(g.T[i] + o);
        }

        /// <summary>
        /// 面の向きから頂点の向き（法線）を決める。weld = true なら同じ場所の頂点（つなぎ目）をまとめてなめらかにする（three の computeVertexNormals より少しなめらか）
        /// </summary>
        public Geo Normals(bool weld)
        {
            var acc = new Vector3[V.Count];
            for (int i = 0; i + 2 < T.Count; i += 3)
            {
                Vector3 a = V[T[i]], b = V[T[i + 1]], c = V[T[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a); // three の表（反時計回り）の向き。大きさは面積
                acc[T[i]] += n;
                acc[T[i + 1]] += n;
                acc[T[i + 2]] += n;
            }
            if (weld)
            {
                var sum = new Dictionary<Vector3Int, Vector3>();
                for (int i = 0; i < V.Count; i++)
                {
                    Vector3Int k = Key(V[i]);
                    Vector3 s;
                    sum.TryGetValue(k, out s);
                    sum[k] = s + acc[i];
                }
                for (int i = 0; i < V.Count; i++) acc[i] = sum[Key(V[i])];
            }
            N.Clear();
            for (int i = 0; i < V.Count; i++) N.Add(acc[i].sqrMagnitude > 1e-20f ? acc[i].normalized : Vector3.up);
            return this;
        }

        private static Vector3Int Key(Vector3 p)
        {
            return new Vector3Int(Mathf.RoundToInt(p.x * 1e5f), Mathf.RoundToInt(p.y * 1e5f), Mathf.RoundToInt(p.z * 1e5f));
        }

        /// <summary>Unity の形にする（x を反転し、三角の順を逆にする）</summary>
        public Mesh ToMesh(string name)
        {
            var v = new Vector3[V.Count];
            var n = new Vector3[V.Count];
            var uv = new Vector2[V.Count];
            for (int i = 0; i < V.Count; i++)
            {
                v[i] = new Vector3(-V[i].x, V[i].y, V[i].z);
                Vector3 nn = i < N.Count ? N[i] : Vector3.up;
                n[i] = new Vector3(-nn.x, nn.y, nn.z);
                uv[i] = i < UV.Count ? UV[i] : Vector2.zero;
            }
            var t = new int[T.Count];
            for (int i = 0; i + 2 < T.Count; i += 3)
            {
                t[i] = T[i];
                t[i + 1] = T[i + 2];
                t[i + 2] = T[i + 1];
            }
            var m = new Mesh { name = name };
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v;
            m.normals = n;
            m.uv = uv;
            m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        // ================= three.js と同じ形 =================

        /// <summary>CylinderGeometry(radiusTop, radiusBottom, height, radialSegments, 1, openEnded)。y が高さ、中心は真ん中</summary>
        public static Geo Cylinder(float rTop, float rBottom, float h, int seg, bool open)
        {
            var g = new Geo();
            for (int y = 0; y <= 1; y++)
            {
                float r = y * (rBottom - rTop) + rTop;
                for (int x = 0; x <= seg; x++)
                {
                    float u = x / (float)seg;
                    float th = u * Mathf.PI * 2f;
                    g.V.Add(new Vector3(r * Mathf.Sin(th), -y * h + h / 2f, r * Mathf.Cos(th)));
                    g.UV.Add(new Vector2(u, 1f - y));
                }
            }
            for (int x = 0; x < seg; x++)
            {
                int a = x, b = seg + 1 + x, c = seg + 1 + x + 1, d = x + 1;
                g.T.Add(a); g.T.Add(b); g.T.Add(d);
                g.T.Add(b); g.T.Add(c); g.T.Add(d);
            }
            g.Normals(true);
            if (!open)
            {
                if (rTop > 0f) g.Add(Cap(rTop, h / 2f, seg, true));
                if (rBottom > 0f) g.Add(Cap(rBottom, -h / 2f, seg, false));
            }
            return g;
        }

        private static Geo Cap(float r, float y, int seg, bool top)
        {
            var g = new Geo();
            g.V.Add(new Vector3(0f, y, 0f));
            g.UV.Add(new Vector2(0.5f, 0.5f));
            for (int x = 0; x <= seg; x++)
            {
                float th = x / (float)seg * Mathf.PI * 2f;
                g.V.Add(new Vector3(r * Mathf.Sin(th), y, r * Mathf.Cos(th)));
                g.UV.Add(new Vector2(0.5f + 0.5f * Mathf.Sin(th), 0.5f + 0.5f * Mathf.Cos(th)));
            }
            for (int x = 1; x <= seg; x++)
            {
                if (top) { g.T.Add(x); g.T.Add(x + 1); g.T.Add(0); }
                else { g.T.Add(x + 1); g.T.Add(x); g.T.Add(0); }
            }
            for (int i = 0; i < g.V.Count; i++) g.N.Add(top ? Vector3.up : Vector3.down);
            return g;
        }

        /// <summary>ConeGeometry(radius, height, radialSegments)（底のふたつき）</summary>
        public static Geo Cone(float r, float h, int seg)
        {
            return Cylinder(0f, r, h, seg, false);
        }

        /// <summary>SphereGeometry(radius, widthSegments, heightSegments)</summary>
        public static Geo Sphere(float r, int ws, int hs)
        {
            var g = new Geo();
            for (int iy = 0; iy <= hs; iy++)
            {
                float v = iy / (float)hs;
                for (int ix = 0; ix <= ws; ix++)
                {
                    float u = ix / (float)ws;
                    Vector3 p = new Vector3(-Mathf.Cos(u * Mathf.PI * 2f) * Mathf.Sin(v * Mathf.PI), Mathf.Cos(v * Mathf.PI), Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(v * Mathf.PI));
                    g.V.Add(p * r);
                    g.N.Add(p);
                    g.UV.Add(new Vector2(u, 1f - v));
                }
            }
            int w = ws + 1;
            for (int iy = 0; iy < hs; iy++)
            {
                for (int ix = 0; ix < ws; ix++)
                {
                    int a = iy * w + ix + 1, b = iy * w + ix, c = (iy + 1) * w + ix, d = (iy + 1) * w + ix + 1;
                    if (iy != 0) { g.T.Add(a); g.T.Add(b); g.T.Add(d); }
                    if (iy != hs - 1) { g.T.Add(b); g.T.Add(c); g.T.Add(d); }
                }
            }
            return g;
        }

        /// <summary>TorusGeometry(radius, tube, radialSegments, tubularSegments)。xy 平面の輪</summary>
        public static Geo Torus(float R, float tube, int radial, int tubular)
        {
            var g = new Geo();
            for (int j = 0; j <= radial; j++)
            {
                for (int i = 0; i <= tubular; i++)
                {
                    float u = i / (float)tubular * Mathf.PI * 2f;
                    float v = j / (float)radial * Mathf.PI * 2f;
                    Vector3 p = new Vector3((R + tube * Mathf.Cos(v)) * Mathf.Cos(u), (R + tube * Mathf.Cos(v)) * Mathf.Sin(u), tube * Mathf.Sin(v));
                    Vector3 c = new Vector3(R * Mathf.Cos(u), R * Mathf.Sin(u), 0f);
                    g.V.Add(p);
                    g.N.Add((p - c).normalized);
                    g.UV.Add(new Vector2(i / (float)tubular, j / (float)radial));
                }
            }
            for (int j = 1; j <= radial; j++)
            {
                for (int i = 1; i <= tubular; i++)
                {
                    int a = (tubular + 1) * j + i - 1, b = (tubular + 1) * (j - 1) + i - 1, c = (tubular + 1) * (j - 1) + i, d = (tubular + 1) * j + i;
                    g.T.Add(a); g.T.Add(b); g.T.Add(d);
                    g.T.Add(b); g.T.Add(c); g.T.Add(d);
                }
            }
            return g;
        }

        /// <summary>BoxGeometry(width, height, depth)</summary>
        public static Geo Box(float w, float h, float d)
        {
            var g = new Geo();
            Vector3 s = new Vector3(w / 2f, h / 2f, d / 2f);
            Face(g, Vector3.right, Vector3.up, Vector3.forward, s);
            Face(g, Vector3.left, Vector3.up, Vector3.back, s);
            Face(g, Vector3.up, Vector3.forward, Vector3.right, s);
            Face(g, Vector3.down, Vector3.back, Vector3.right, s);
            Face(g, Vector3.forward, Vector3.up, Vector3.left, s);
            Face(g, Vector3.back, Vector3.up, Vector3.right, s);
            return g;
        }

        private static void Face(Geo g, Vector3 n, Vector3 a, Vector3 b, Vector3 s)
        {
            int o = g.V.Count;
            Vector3 c = Vector3.Scale(n, s);
            Vector3 sa = Vector3.Scale(a, s), sb = Vector3.Scale(b, s);
            g.V.Add(c - sa - sb); g.V.Add(c - sa + sb); g.V.Add(c + sa + sb); g.V.Add(c + sa - sb);
            for (int i = 0; i < 4; i++) { g.N.Add(n); g.UV.Add(Vector2.zero); }
            // 反時計回り（n の向きから見て）になる順にする
            bool ccw = Vector3.Dot(Vector3.Cross(g.V[o + 1] - g.V[o], g.V[o + 2] - g.V[o]), n) > 0f;
            if (ccw) { g.T.Add(o); g.T.Add(o + 1); g.T.Add(o + 2); g.T.Add(o); g.T.Add(o + 2); g.T.Add(o + 3); }
            else { g.T.Add(o); g.T.Add(o + 2); g.T.Add(o + 1); g.T.Add(o); g.T.Add(o + 3); g.T.Add(o + 2); }
        }

        /// <summary>
        /// 輪をつないだ筒（outfit.js の ringTube）。rings は [y, 横の半分, 奥行きの半分, 奥行きの中心]。
        /// つなぎ目は背中、u は前から見て左から右、v はすそから上
        /// </summary>
        public static Geo RingTube(float[][] rings, int seg = 40, float power = 2.7f)
        {
            var g = new Geo();
            float y0 = rings[0][0], y1 = rings[rings.Length - 1][0];
            float e = 2f / power;
            foreach (float[] r in rings)
            {
                for (int j = 0; j <= seg; j++)
                {
                    float th = j / (float)seg * Mathf.PI * 2f;
                    float c = Mathf.Cos(th), s = Mathf.Sin(th);
                    g.V.Add(new Vector3(-r[1] * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e), r[0], r[3] - r[2] * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e)));
                    g.UV.Add(new Vector2(j / (float)seg, (r[0] - y0) / (y1 - y0)));
                }
            }
            for (int i = 0; i < rings.Length - 1; i++)
            {
                for (int j = 0; j < seg; j++)
                {
                    int a = i * (seg + 1) + j, b = a + seg + 1;
                    g.T.Add(a); g.T.Add(b); g.T.Add(a + 1);
                    g.T.Add(b); g.T.Add(b + 1); g.T.Add(a + 1);
                }
            }
            return g.Normals(true);
        }

        /// <summary>a から b へ横にした円柱（outfit.js の span。ふたなし）</summary>
        public static Geo Span(Vector3 a, Vector3 b, float r0, float r1, int seg = 20)
        {
            Vector3 d = b - a;
            Geo g = Cylinder(r1, r0, d.magnitude, seg, true);
            return g.Apply(Matrix4x4.TRS((a + b) / 2f, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one));
        }

        /// <summary>
        /// ExtrudeGeometry（形を z へ depth だけのばす。角のまるみ bevel つき）。
        /// three と同じく、形のふちは bevelSize だけ外へふくらみ、厚みは -bevelThickness〜depth+bevelThickness になる。
        /// </summary>
        public static Geo Extrude(List<Vector2> shape, float depth, float bevelSize, float bevelThick, int bevelSeg)
        {
            var pts = new List<Vector2>(shape);
            // 同じ点が続いたら除く
            for (int i = pts.Count - 1; i > 0; i--) if ((pts[i] - pts[i - 1]).sqrMagnitude < 1e-12f) pts.RemoveAt(i);
            if (pts.Count > 2 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 1e-12f) pts.RemoveAt(pts.Count - 1);
            if (Area(pts) < 0f) pts.Reverse(); // 反時計回りにそろえる（three と同じ）
            int n = pts.Count;
            // 角ごとに外へ動かす向き（となりの辺の外向きの平均。角がとがりすぎないよう大きさは 2 まで）
            var move = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = pts[(i + n - 1) % n], p1 = pts[i], p2 = pts[(i + 1) % n];
                Vector2 e0 = (p1 - p0).normalized, e1 = (p2 - p1).normalized;
                Vector2 n0 = new Vector2(e0.y, -e0.x), n1 = new Vector2(e1.y, -e1.x);
                Vector2 m = n0 + n1;
                float k = 1f + Vector2.Dot(n0, n1);
                move[i] = k > 1e-3f ? m / k : n0;
                if (move[i].magnitude > 2f) move[i] = move[i].normalized * 2f;
            }
            // 横の輪：後ろのまるみ → まっすぐ → 前のまるみ
            var layers = new List<Vector2>(); // (z, ふくらみ)
            for (int b = 0; b < bevelSeg; b++)
            {
                float t = b / (float)bevelSeg;
                layers.Add(new Vector2(-bevelThick * Mathf.Cos(t * Mathf.PI / 2f), bevelSize * Mathf.Sin(t * Mathf.PI / 2f)));
            }
            layers.Add(new Vector2(0f, bevelSize));
            layers.Add(new Vector2(depth, bevelSize));
            for (int b = bevelSeg - 1; b >= 0; b--)
            {
                float t = b / (float)bevelSeg;
                layers.Add(new Vector2(depth + bevelThick * Mathf.Cos(t * Mathf.PI / 2f), bevelSize * Mathf.Sin(t * Mathf.PI / 2f)));
            }
            var wall = new Geo();
            for (int l = 0; l < layers.Count; l++)
            {
                for (int i = 0; i <= n; i++)
                {
                    Vector2 p = pts[i % n] + move[i % n] * layers[l].y;
                    wall.V.Add(new Vector3(p.x, p.y, layers[l].x));
                    wall.UV.Add(Vector2.zero);
                }
            }
            for (int l = 0; l < layers.Count - 1; l++)
            {
                for (int i = 0; i < n; i++)
                {
                    int a = l * (n + 1) + i, b = a + 1, c = a + n + 1, d = c + 1;
                    // 外から見て反時計回り：形は反時計回り、z は前へ
                    wall.T.Add(a); wall.T.Add(b); wall.T.Add(d);
                    wall.T.Add(a); wall.T.Add(d); wall.T.Add(c);
                }
            }
            wall.Normals(true);
            var g = new Geo();
            g.Add(wall);
            // ふた（後ろ z = -bevelThick、前 z = depth + bevelThick）
            List<int> tri = Triangulate(pts);
            for (int side = 0; side < 2; side++)
            {
                var cap = new Geo();
                float z = side == 0 ? -bevelThick : depth + bevelThick;
                for (int i = 0; i < n; i++)
                {
                    cap.V.Add(new Vector3(pts[i].x, pts[i].y, z));
                    cap.N.Add(side == 0 ? Vector3.back : Vector3.forward);
                    cap.UV.Add(Vector2.zero);
                }
                for (int i = 0; i + 2 < tri.Count; i += 3)
                {
                    if (side == 1) { cap.T.Add(tri[i]); cap.T.Add(tri[i + 1]); cap.T.Add(tri[i + 2]); }
                    else { cap.T.Add(tri[i]); cap.T.Add(tri[i + 2]); cap.T.Add(tri[i + 1]); }
                }
                g.Add(cap);
            }
            return g;
        }

        private static float Area(List<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 q = p[i], r = p[(i + 1) % p.Count];
                a += q.x * r.y - r.x * q.y;
            }
            return a * 0.5f;
        }

        /// <summary>反時計回りの多角形を三角に分ける（耳を切る方法）</summary>
        private static List<int> Triangulate(List<Vector2> p)
        {
            var idx = new List<int>();
            for (int i = 0; i < p.Count; i++) idx.Add(i);
            var tri = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if (Cross(b - a, c - b) <= 0f) continue; // へこんだ角
                    bool inside = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int k = idx[j];
                        if (k == ia || k == ib || k == ic) continue;
                        if (InTri(p[k], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    tri.Add(ia); tri.Add(ib); tri.Add(ic);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) { tri.Add(idx[0]); tri.Add(idx[1]); tri.Add(idx[2]); }
            return tri;
        }

        private static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }

        private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            return Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;
        }

        /// <summary>three の Shape.absarc（中心 c・半径 r、角 a0 から a1 へ反時計回り）の点を足す</summary>
        public static void Arc(List<Vector2> pts, Vector2 c, float r, float a0, float a1, int seg)
        {
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)seg);
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
        }
    }
}
