using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// CreatePrimitive にない形を作る（Web 版の three.js の Geometry の写し）。作った形は使い回す。
    /// 向きは three.js と同じ決まりで作る（JS の rotation をそのまま写せるように）。
    /// </summary>
    public static class MeshGen
    {
        private static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cache.Clear();
        }

        private static bool TryGet(string key, out Mesh m)
        {
            return cache.TryGetValue(key, out m) && m != null;
        }

        private static Mesh Done(string key, Mesh m, string name)
        {
            m.name = name;
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>
        /// ドーナツ（JS: TorusGeometry(radius, tube, radialSegments, tubularSegments, arc)）。
        /// three.js と同じく XY 面の輪（Z が穴の向き）。arc は輪の角度（2π で一周）
        /// </summary>
        public static Mesh Torus(float radius, float tube, int radialSeg, int tubularSeg, float arc = Mathf.PI * 2f)
        {
            string key = "torus:" + radius + ":" + tube + ":" + radialSeg + ":" + tubularSeg + ":" + arc;
            Mesh m;
            if (TryGet(key, out m)) return m;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int j = 0; j <= radialSeg; j++)
            {
                for (int i = 0; i <= tubularSeg; i++)
                {
                    float u = i / (float)tubularSeg * arc;
                    float w = j / (float)radialSeg * Mathf.PI * 2f;
                    Vector3 p = new Vector3((radius + tube * Mathf.Cos(w)) * Mathf.Cos(u), (radius + tube * Mathf.Cos(w)) * Mathf.Sin(u), tube * Mathf.Sin(w));
                    Vector3 c = new Vector3(radius * Mathf.Cos(u), radius * Mathf.Sin(u), 0f);
                    v.Add(p);
                    n.Add((p - c).normalized);
                    uv.Add(new Vector2(i / (float)tubularSeg, j / (float)radialSeg));
                }
            }
            for (int j = 1; j <= radialSeg; j++)
            {
                for (int i = 1; i <= tubularSeg; i++)
                {
                    int a = (tubularSeg + 1) * j + i - 1;
                    int b = (tubularSeg + 1) * (j - 1) + i - 1;
                    int c = (tubularSeg + 1) * (j - 1) + i;
                    int d = (tubularSeg + 1) * j + i;
                    // Unity は時計回りが表
                    t.Add(a); t.Add(d); t.Add(b);
                    t.Add(b); t.Add(d); t.Add(c);
                }
            }
            m = new Mesh();
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            return Done(key, m, "Torus");
        }

        /// <summary>
        /// 平たい輪（JS: RingGeometry(inner, outer, seg) を rotation.x = -π/2 で寝かせたもの）。XZ 面、上（+Y）が表。
        /// UV は外側の正方形に合わせる（u = x / (2 outer) + 0.5、v = z / (2 outer) + 0.5）
        /// </summary>
        public static Mesh FlatRing(float inner, float outer, int seg)
        {
            string key = "fring:" + inner + ":" + outer + ":" + seg;
            Mesh m;
            if (TryGet(key, out m)) return m;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * inner, 0f, s * inner));
                v.Add(new Vector3(c * outer, 0f, s * outer));
                uv.Add(new Vector2(c * inner / (2f * outer) + 0.5f, s * inner / (2f * outer) + 0.5f));
                uv.Add(new Vector2(c * 0.5f + 0.5f, s * 0.5f + 0.5f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                t.Add(a); t.Add(c); t.Add(b);
                t.Add(b); t.Add(c); t.Add(d);
            }
            m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return Done(key, m, "FlatRing");
        }

        /// <summary>平たい円（JS: CircleGeometry(radius, seg) を寝かせたもの）。XZ 面、上（+Y）が表</summary>
        public static Mesh Disc(float radius, int seg)
        {
            string key = "disc:" + radius + ":" + seg;
            Mesh m;
            if (TryGet(key, out m)) return m;
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
            }
            for (int i = 1; i <= seg; i++)
            {
                t.Add(0); t.Add(i + 1); t.Add(i);
            }
            m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return Done(key, m, "Disc");
        }

        /// <summary>
        /// 筒（JS: CylinderGeometry(top, bottom, height, seg, 1, openEnded)）。真ん中が原点、Y が高さ。
        /// inside = true で内側を表にする（JS の side: BackSide。大きな壁を内側から見る）。
        /// UV の u は一周で 0→1（JS と同じく角度 0 から）
        /// </summary>
        public static Mesh Cylinder(float top, float bottom, float height, int seg, bool openEnded, bool inside = false)
        {
            string key = "cyl:" + top + ":" + bottom + ":" + height + ":" + seg + ":" + openEnded + ":" + inside;
            Mesh m;
            if (TryGet(key, out m)) return m;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float h = height * 0.5f;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                // three.js：theta = u * 2π、x = r sin θ、z = r cos θ
                float th = u * Mathf.PI * 2f;
                float s = Mathf.Sin(th), c = Mathf.Cos(th);
                v.Add(new Vector3(top * s, h, top * c));
                v.Add(new Vector3(bottom * s, -h, bottom * c));
                uv.Add(new Vector2(u, 1f));
                uv.Add(new Vector2(u, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                if (!inside) { t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
            }
            if (!openEnded)
            {
                AddCap(v, uv, t, top, h, seg, true, inside);
                AddCap(v, uv, t, bottom, -h, seg, false, inside);
            }
            m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            return Done(key, m, "Cylinder");
        }

        /// <summary>とんがり（JS: ConeGeometry(radius, height, seg, 1, openEnded)）。真ん中が原点、先が +Y</summary>
        public static Mesh Cone(float radius, float height, int seg, bool openEnded)
        {
            return Cylinder(0f, radius, height, seg, openEnded);
        }

        private static void AddCap(List<Vector3> v, List<Vector2> uv, List<int> t, float r, float y, int seg, bool top, bool inside)
        {
            if (r <= 0f) return;
            int center = v.Count;
            v.Add(new Vector3(0f, y, 0f));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= seg; i++)
            {
                float th = i / (float)seg * Mathf.PI * 2f;
                v.Add(new Vector3(r * Mathf.Sin(th), y, r * Mathf.Cos(th)));
                uv.Add(new Vector2(Mathf.Sin(th) * 0.5f + 0.5f, Mathf.Cos(th) * 0.5f + 0.5f));
            }
            bool flip = top ^ inside;
            for (int i = 0; i < seg; i++)
            {
                int a = center + 1 + i, b = center + 2 + i;
                if (flip) { t.Add(center); t.Add(a); t.Add(b); }
                else { t.Add(center); t.Add(b); t.Add(a); }
            }
        }
    }
}
