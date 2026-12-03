using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>
    /// 舞台の形を作る道具（箱・回した形・チョークの線の帯）と、動かない形をまとめて1つにする（描く回数を減らす）。
    /// 絵の貼り方は「世界の長さ ÷ tile」なので、大きな箱でも絵がのびない。
    /// </summary>
    public static class StageMesh
    {
        /// <summary>
        /// 箱（真ん中が原点）。UV は面ごとに「長さ ÷ tile」。でこぼこの絵のための接線も作る
        /// </summary>
        public static Mesh Box(Vector3 size, float tile)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3 h = size * 0.5f;
            // 面ごとに (法線, 右, 上)
            Face(v, n, uv, t, Vector3.up, Vector3.right, Vector3.forward, h, size, tile);
            Face(v, n, uv, t, Vector3.down, Vector3.right, Vector3.back, h, size, tile);
            Face(v, n, uv, t, Vector3.forward, Vector3.left, Vector3.up, h, size, tile);
            Face(v, n, uv, t, Vector3.back, Vector3.right, Vector3.up, h, size, tile);
            Face(v, n, uv, t, Vector3.right, Vector3.forward, Vector3.up, h, size, tile);
            Face(v, n, uv, t, Vector3.left, Vector3.back, Vector3.up, h, size, tile);
            return Finish(v, n, uv, t, "StageBox");
        }

        private static void Face(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            Vector3 nrm, Vector3 right, Vector3 up, Vector3 h, Vector3 size, float tile)
        {
            float hw = Mathf.Abs(Vector3.Dot(right, h));
            float hh = Mathf.Abs(Vector3.Dot(up, h));
            float hd = Mathf.Abs(Vector3.Dot(nrm, h));
            Vector3 c = nrm * hd;
            int b = v.Count;
            Vector3[] p =
            {
                c - right * hw - up * hh,
                c + right * hw - up * hh,
                c + right * hw + up * hh,
                c - right * hw + up * hh,
            };
            float w = hw * 2f, ht = hh * 2f;
            Vector2[] q =
            {
                new Vector2(0f, 0f), new Vector2(w / tile, 0f), new Vector2(w / tile, ht / tile), new Vector2(0f, ht / tile),
            };
            for (int i = 0; i < 4; i++) { v.Add(p[i]); n.Add(nrm); uv.Add(q[i]); }
            // 外から見て時計回りが表
            t.Add(b); t.Add(b + 2); t.Add(b + 1);
            t.Add(b); t.Add(b + 3); t.Add(b + 2);
        }

        /// <summary>上向きの四角い板（XZ 面、真ん中が原点）。UV は 0〜1 で、u = +X、v = +Z（上から見て文字が正しく読める向き）</summary>
        public static Mesh FlatQuad(float w, float d, int div = 1)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int j = 0; j <= div; j++)
            {
                for (int i = 0; i <= div; i++)
                {
                    float u = i / (float)div, vv = j / (float)div;
                    v.Add(new Vector3((u - 0.5f) * w, 0f, (vv - 0.5f) * d));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(u, vv));
                }
            }
            for (int j = 0; j < div; j++)
            {
                for (int i = 0; i < div; i++)
                {
                    int a = j * (div + 1) + i, b = a + 1, c = a + div + 1, e = c + 1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(e);
                }
            }
            return Finish(v, n, uv, t, "FlatQuad");
        }

        /// <summary>
        /// 立てた板（XY 面、真ん中が原点、表は -Z 向き = +Z の向きに立つ壁を部屋の中から見る面）。
        /// UV は 0〜1、u = 見る人から見て右、v = 上（文字が正しく読める向き）
        /// </summary>
        public static Mesh WallQuad(float w, float h)
        {
            var v = new List<Vector3>
            {
                new Vector3(-w / 2f, -h / 2f, 0f), new Vector3(w / 2f, -h / 2f, 0f),
                new Vector3(w / 2f, h / 2f, 0f), new Vector3(-w / 2f, h / 2f, 0f),
            };
            var n = new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            var uv = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            var t = new List<int> { 0, 2, 1, 0, 3, 2 };
            return Finish(v, n, uv, t, "WallQuad");
        }

        /// <summary>
        /// 回した形（ろくろ）。profile は下から上への (半径, 高さ)。法線は形の傾きから決める。
        /// 一番上の半径が 0 でなければ平たいふたを付ける。u は一周で uTile、v は高さそのまま
        /// </summary>
        public static Mesh Lathe(Vector2[] profile, int seg, float uTile = 1f)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            int rows = profile.Length;
            for (int j = 0; j < rows; j++)
            {
                Vector2 prev = profile[Mathf.Max(0, j - 1)], next = profile[Mathf.Min(rows - 1, j + 1)];
                Vector2 tan = (next - prev).normalized; // (dr, dy)
                Vector2 pn = new Vector2(tan.y, -tan.x);  // 外向き（半径方向, 高さ方向）
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    v.Add(new Vector3(c * profile[j].x, profile[j].y, s * profile[j].x));
                    n.Add(new Vector3(c * pn.x, pn.y, s * pn.x).normalized);
                    uv.Add(new Vector2(i / (float)seg * uTile, profile[j].y));
                }
            }
            for (int j = 0; j < rows - 1; j++)
            {
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
            }
            Vector2 top = profile[rows - 1];
            if (top.x > 1e-4f)
            {
                int center = v.Count;
                v.Add(new Vector3(0f, top.y, 0f)); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * top.x, top.y, Mathf.Sin(a) * top.x));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
                }
                for (int i = 0; i < seg; i++)
                {
                    t.Add(center); t.Add(center + 2 + i); t.Add(center + 1 + i);
                }
            }
            return Finish(v, n, uv, t, "Lathe");
        }

        /// <summary>
        /// 床に引いた輪の帯（XZ 面、上が表）。u は輪にそって「長さ ÷ uLen」、v は帯の内側 0 → 外側 1。
        /// jitter で半径を少しゆらす（手で引いた線らしく）
        /// </summary>
        public static Mesh RingStrip(float radius, float width, int seg, float uLen, float jitter = 0f, int seed = 1)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float circ = 2f * Mathf.PI * radius;
            for (int i = 0; i <= seg; i++)
            {
                float f = i / (float)seg;
                float a = f * Mathf.PI * 2f;
                // 一周でつながるゆれ
                float wob = jitter * (Mathf.Sin(a * 3f + seed) * 0.5f + Mathf.Sin(a * 7f + seed * 2.1f) * 0.3f + Mathf.Sin(a * 13f + seed * 0.7f) * 0.2f);
                float wv = width * (1f + 0.18f * Mathf.Sin(a * 5f + seed * 1.3f));
                float r0 = radius + wob - wv / 2f, r1 = radius + wob + wv / 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r0, 0f, s * r0)); n.Add(Vector3.up); uv.Add(new Vector2(f * circ / uLen, 0f));
                v.Add(new Vector3(c * r1, 0f, s * r1)); n.Add(Vector3.up); uv.Add(new Vector2(f * circ / uLen, 1f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(b); t.Add(c); t.Add(d);
            }
            return Finish(v, n, uv, t, "RingStrip");
        }

        /// <summary>床に引いたまっすぐの線の帯（XZ 面）。a から b へ。u は線にそって「長さ ÷ uLen」、v は 0〜1</summary>
        public static Mesh LineStrip(Vector3 a, Vector3 b, float width, float uLen, int seg = 16)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3 d = b - a;
            float len = d.magnitude;
            Vector3 dir = d / Mathf.Max(len, 1e-5f);
            Vector3 side = Vector3.Cross(Vector3.up, dir); // 線の右
            for (int i = 0; i <= seg; i++)
            {
                float f = i / (float)seg;
                float wv = width * (1f + 0.15f * Mathf.Sin(f * 9f + a.x));
                Vector3 p = a + d * f;
                v.Add(p - side * wv / 2f); n.Add(Vector3.up); uv.Add(new Vector2(f * len / uLen, 0f));
                v.Add(p + side * wv / 2f); n.Add(Vector3.up); uv.Add(new Vector2(f * len / uLen, 1f));
            }
            for (int i = 0; i < seg; i++)
            {
                int i0 = i * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                t.Add(i0); t.Add(i2); t.Add(i1);
                t.Add(i1); t.Add(i2); t.Add(i3);
            }
            return Finish(v, n, uv, t, "LineStrip");
        }

        private static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, string name)
        {
            Mesh m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>形をメッシュと材質から作る（当たりなし）。影を落とす・受けるを決める</summary>
        public static GameObject Add(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, bool castShadow = true, bool receiveShadow = true)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = receiveShadow;
            return go;
        }

        /// <summary>
        /// root の下の動かない形を、材質と影の決まりごとに1つのメッシュにまとめる（描く回数を減らす。iPhone 向け）。
        /// まとめたあと、もとの形は消す。返すのはまとめた形の数
        /// </summary>
        public static int Combine(Transform root, string name)
        {
            var groups = new Dictionary<string, List<CombineInstance>>();
            var mats = new Dictionary<string, Material>();
            var modes = new Dictionary<string, MeshRenderer>();
            var olds = new List<GameObject>();
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || r.sharedMaterial == null) continue;
                string key = r.sharedMaterial.GetInstanceID() + ":" + (int)r.shadowCastingMode + ":" + r.receiveShadows;
                List<CombineInstance> list;
                if (!groups.TryGetValue(key, out list))
                {
                    list = new List<CombineInstance>();
                    groups[key] = list;
                    mats[key] = r.sharedMaterial;
                    modes[key] = r;
                }
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++)
                    list.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = toRoot * r.transform.localToWorldMatrix });
                olds.Add(r.gameObject);
            }
            int count = 0;
            foreach (var kv in groups)
            {
                int verts = 0;
                foreach (CombineInstance ci in kv.Value) verts += ci.mesh.vertexCount;
                Mesh m = new Mesh { name = name + "-" + mats[kv.Key].name };
                if (verts > 65000) m.indexFormat = IndexFormat.UInt32;
                m.CombineMeshes(kv.Value.ToArray(), true, true);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                MeshRenderer src = modes[kv.Key];
                GameObject go = Add(root, name + "-" + count, m, mats[kv.Key], Vector3.zero, Quaternion.identity,
                    src.shadowCastingMode != ShadowCastingMode.Off, src.receiveShadows);
                go.GetComponent<MeshRenderer>().shadowCastingMode = src.shadowCastingMode;
                go.isStatic = true;
                count++;
            }
            foreach (GameObject g in olds)
            {
                g.SetActive(false);
                Object.Destroy(g);
            }
            return count;
        }
    }
}
