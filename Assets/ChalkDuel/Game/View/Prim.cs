using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 形を作る道具。GameObject.CreatePrimitive で作り、当たり（Collider）は消す（当たりは Core が決める）。
    /// 色は、はじめに作った形の既定の材質（Built-in でも URP でもその描き方の既定）を写して、色だけ変える。
    /// Shader.Find は使わない。同じ色の材質は使い回す。
    /// </summary>
    public static class Prim
    {
        private static Material baseMat;
        private static readonly Dictionary<uint, Material> cache = new Dictionary<uint, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            baseMat = null;
            cache.Clear();
        }

        /// <summary>0xRRGGBB を色にする</summary>
        public static Color Hex(uint hex, float alpha = 1f)
        {
            return new Color(((hex >> 16) & 0xff) / 255f, ((hex >> 8) & 0xff) / 255f, (hex & 0xff) / 255f, alpha);
        }

        /// <summary>a と b を t でまぜる（透明のかわりに、うすい色を黒板の色とまぜて作る）</summary>
        public static Color Mix(uint a, uint b, float t)
        {
            return Color.Lerp(Hex(a), Hex(b), t);
        }

        /// <summary>形を1つ作る。parent の中に置く（位置・大きさはあとで決める）</summary>
        public static GameObject Make(PrimitiveType type, Transform parent, Color color, string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (baseMat == null) baseMat = r.sharedMaterial;
            r.sharedMaterial = Mat(color);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>この色の材質（使い回し）。はじめて呼ぶ前に Make を1回呼んでおくこと</summary>
        public static Material Mat(Color color)
        {
            Color32 c32 = color;
            uint key = ((uint)c32.r << 24) | ((uint)c32.g << 16) | ((uint)c32.b << 8) | c32.a;
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            if (baseMat == null)
            {
                // まだ形を1つも作っていない：既定の材質を取るために1つ作って消す
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            m = new Material(baseMat);
            m.color = color;
            cache[key] = m;
            return m;
        }

        /// <summary>自分だけの材質（色を毎コマ変えるもの）</summary>
        public static Material OwnMat(Renderer r)
        {
            // renderer.material で、その形だけの材質の写しを作る
            return r.material;
        }

        /// <summary>a から b へ、太さ thick の細長い箱（線のかわり）を置く</summary>
        public static void PlaceBeam(Transform t, Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            t.position = (a + b) * 0.5f;
            if (len > 1e-5f) t.rotation = Quaternion.LookRotation(d / len, Mathf.Abs(d.y) > 0.99f * len ? Vector3.forward : Vector3.up);
            t.localScale = new Vector3(thick, thick, Mathf.Max(len, 1e-4f));
        }

        /// <summary>
        /// 輪を小さな箱で作る（トーラスのかわり。透明を使わずに輪に見せる）。
        /// axis = 0 なら横（XZ 面）、1 なら縦（XY 面）、2 なら縦（YZ 面）。
        /// </summary>
        public static Transform Ring(Transform parent, string name, float radius, float thick, int count, Color color, int axis)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            float seg = 2f * Mathf.PI * radius / count * 1.05f;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                float a2 = (i + 1) * Mathf.PI * 2f / count;
                Vector3 p0 = RingPoint(radius, a, axis), p1 = RingPoint(radius, a2, axis);
                GameObject c = Make(PrimitiveType.Cube, g.transform, color, "seg");
                Vector3 d = p1 - p0;
                c.transform.localPosition = (p0 + p1) * 0.5f;
                c.transform.localRotation = Quaternion.LookRotation(d.normalized, axis == 0 ? Vector3.up : (axis == 1 ? Vector3.forward : Vector3.right));
                c.transform.localScale = new Vector3(thick, thick, seg);
            }
            return g.transform;
        }

        private static Vector3 RingPoint(float r, float a, int axis)
        {
            float c = Mathf.Cos(a) * r, s = Mathf.Sin(a) * r;
            if (axis == 0) return new Vector3(c, 0f, s);
            if (axis == 1) return new Vector3(c, s, 0f);
            return new Vector3(0f, s, c);
        }
    }
}
