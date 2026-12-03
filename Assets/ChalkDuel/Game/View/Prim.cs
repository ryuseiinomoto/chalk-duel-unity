using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 形と材質を作る道具。GameObject.CreatePrimitive で作り、当たり（Collider）は消す（当たりは Core が決める）。
    /// 描き方は URP。同じ色の材質は使い回す。
    /// - Pbr：本物らしい質感（URP/Lit。Resources/Materials/BaseLit を写す）。Mat と Make の既定
    /// - Toon：Web 版の MeshToonMaterial（3段階の明るさ。Resources/Shaders/ChalkToon）
    /// - Lambert：Web 版の MeshLambertMaterial（床など。絵を貼れる）
    /// - Unlit：Web 版の MeshBasicMaterial（光を当てない。a &lt; 1 なら透明）
    /// - AddOutline：Web 版の withOutline（少し大きい同じ形の裏側を黒で描く）
    /// </summary>
    public static class Prim
    {
        /// <summary>ふち線の色（JS: OUTLINE 0x0b1610）</summary>
        public const uint OUTLINE_DARK = 0x0b1610;
        /// <summary>ふち線の大きさ（JS: withOutline の s = 1.08）</summary>
        public const float OUTLINE_SCALE = 1.08f;

        private static Shader toonShader, outlineShader, unlitShader;
        private static Material baseLit;
        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cache.Clear();
            matFast.Clear();
        }

        private static Shader Load(ref Shader s, string name)
        {
            if (s == null) s = Resources.Load<Shader>("Shaders/" + name);
            if (s == null) Debug.LogError("[ChalkDuel] シェーダーがない: Resources/Shaders/" + name);
            return s;
        }

        private static string Key(string kind, Color c, Texture tex)
        {
            Color32 c32 = c;
            return kind + ":" + c32.r + "," + c32.g + "," + c32.b + "," + c32.a + ":" + (tex != null ? tex.GetInstanceID() : 0);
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

        /// <summary>形を1つ作る（本物らしい材質 Pbr）。parent の中に置く（位置・大きさはあとで決める）</summary>
        public static GameObject Make(PrimitiveType type, Transform parent, Color color, string name)
        {
            return Make(type, parent, Pbr(color), name);
        }

        /// <summary>形を1つ作る（材質を指定）</summary>
        public static GameObject Make(PrimitiveType type, Transform parent, Material mat, string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            SetShadows(r, mat);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>影：Pbr の不透明なものだけ影を落とし・受ける（光を当てない材質や透明なものは影なし）</summary>
        private static void SetShadows(Renderer r, Material mat)
        {
            bool lit = mat != null && baseLit != null && mat.shader == baseLit.shader && mat.renderQueue < 2500;
            r.shadowCastingMode = lit ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = lit;
        }

        private static readonly Dictionary<uint, Material> matFast = new Dictionary<uint, Material>();

        /// <summary>この色の材質（使い回し）。Pbr の既定と同じ。毎コマ呼んでもごみ（GC）が出ないよう、色だけで引く</summary>
        public static Material Mat(Color color)
        {
            Color32 c = color;
            uint k = ((uint)c.r << 24) | ((uint)c.g << 16) | ((uint)c.b << 8) | c.a;
            Material m;
            if (matFast.TryGetValue(k, out m) && m != null) return m;
            m = Pbr(color);
            matFast[k] = m;
            return m;
        }

        /// <summary>
        /// 本物らしい材質（URP/Lit）。smooth = なめらかさ（0 ざらざら〜1 つるつる）、metal = 金属らしさ。
        /// tex = 色の絵、normal = でこぼこの絵（なくてよい）。emission = 自分で光る色（黒なら光らない。HDR で 1 より大きくてよい）
        /// 使い回す。色や光りを毎コマ変えるものは NewPbr を使う
        /// </summary>
        public static Material Pbr(Color color, float smooth = 0.35f, float metal = 0f, Texture tex = null, Texture normal = null, Color emission = default)
        {
            string key = Key("pbr" + smooth.ToString("0.00") + ":" + metal.ToString("0.00") + ":" + (normal != null ? normal.GetInstanceID() : 0) + ":" + emission, color, tex);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = NewPbr(color, smooth, metal, tex, normal, emission);
            cache[key] = m;
            return m;
        }

        /// <summary>Pbr と同じだが使い回さない（色・透明さ・光りを毎コマ変えるもの）。color.a &lt; 1 なら透明</summary>
        public static Material NewPbr(Color color, float smooth = 0.35f, float metal = 0f, Texture tex = null, Texture normal = null, Color emission = default)
        {
            if (baseLit == null) baseLit = Resources.Load<Material>("Materials/BaseLit");
            if (baseLit == null)
            {
                Debug.LogError("[ChalkDuel] Resources/Materials/BaseLit がない（ChalkDuel > 開発 > URP の設定を作る）");
                return Toon(color);
            }
            Material m = new Material(baseLit);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            if (emission.maxColorComponent > 0f)
            {
                m.SetColor("_EmissionColor", emission);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (color.a < 0.999f) SetPbrTransparent(m, true);
            return m;
        }

        /// <summary>Pbr の材質を透明にする・やめる</summary>
        public static void SetPbrTransparent(Material m, bool on)
        {
            m.SetFloat("_Surface", on ? 1f : 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", on ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", on ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_ZWrite", on ? 0f : 1f);
            if (on) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = on ? (int)UnityEngine.Rendering.RenderQueue.Transparent : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            m.SetOverrideTag("RenderType", on ? "Transparent" : "Opaque");
        }

        /// <summary>トゥーン調の材質（JS: toon(color)）</summary>
        public static Material Toon(Color color)
        {
            return Lit("toon", color, null, 1f);
        }

        /// <summary>なめらかな明るさの材質（JS: MeshLambertMaterial）。tex は貼る絵（なくてもよい）</summary>
        public static Material Lambert(Color color, Texture tex = null)
        {
            return Lit("lambert", color, tex, 0f);
        }

        private static Material Lit(string kind, Color color, Texture tex, float steps)
        {
            string key = Key(kind, color, tex);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Load(ref toonShader, "ChalkToon"));
            m.color = color;
            if (tex != null) m.mainTexture = tex;
            m.SetFloat("_Steps", steps);
            cache[key] = m;
            return m;
        }

        /// <summary>
        /// 光を当てない材質（JS: MeshBasicMaterial）。color.a &lt; 1 なら透明（奥行きを書かない、JS の transparent: true）。
        /// tex は貼る絵、fog = false で霧をかけない、doubleSide で両面、behind で床にめりこまないよう手前にずらす（JS: polygonOffset）
        /// </summary>
        public static Material Unlit(Color color, Texture tex = null, bool fog = true, bool doubleSide = false, bool behind = false)
        {
            string key = Key("unlit" + (fog ? "f" : "") + (doubleSide ? "d" : "") + (behind ? "b" : ""), color, tex);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = NewUnlit(color, tex, fog, doubleSide, behind);
            cache[key] = m;
            return m;
        }

        /// <summary>Unlit と同じだが使い回さない（色や透明さを毎コマ変えるもの）</summary>
        public static Material NewUnlit(Color color, Texture tex = null, bool fog = true, bool doubleSide = false, bool behind = false)
        {
            Material m = new Material(Load(ref unlitShader, "ChalkUnlit"));
            m.color = color;
            if (tex != null) m.mainTexture = tex;
            m.SetFloat("_Fog", fog ? 1f : 0f);
            m.SetFloat("_Cull", doubleSide ? 0f : 2f);
            if (behind)
            {
                m.SetFloat("_OffsetF", -2f);
                m.SetFloat("_OffsetU", -2f);
            }
            SetTransparent(m, color.a < 0.999f);
            return m;
        }

        /// <summary>Unlit の材質を透明にする・やめる（あとから a を変えるとき）</summary>
        public static void SetTransparent(Material m, bool on)
        {
            m.SetFloat("_SrcBlend", on ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", on ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : (float)UnityEngine.Rendering.BlendMode.Zero);
            m.SetFloat("_ZWrite", on ? 0f : 1f);
            m.renderQueue = on ? (int)UnityEngine.Rendering.RenderQueue.Transparent : -1;
            m.SetOverrideTag("RenderType", on ? "Transparent" : "Opaque");
        }

        /// <summary>ふち線の材質（使い回し）</summary>
        public static Material OutlineMat(uint hex = OUTLINE_DARK)
        {
            Color c = Hex(hex);
            string key = Key("outline", c, null);
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Load(ref outlineShader, "ChalkOutline"));
            m.color = c;
            cache[key] = m;
            return m;
        }

        /// <summary>
        /// ふち線を付ける（JS: withOutline(mesh, s)）。go と同じ形を scale 倍にした子を作り、裏側だけ hex の色で描く。
        /// 返すのはふち線の GameObject（go を隠すと一緒に隠れる）
        /// </summary>
        public static GameObject AddOutline(GameObject go, float scale = OUTLINE_SCALE, uint hex = OUTLINE_DARK)
        {
            MeshFilter mf = go.GetComponent<MeshFilter>();
            GameObject o = new GameObject("outline");
            o.transform.SetParent(go.transform, false);
            o.transform.localScale = Vector3.one * scale;
            o.AddComponent<MeshFilter>().sharedMesh = mf != null ? mf.sharedMesh : null;
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = OutlineMat(hex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return o;
        }

        /// <summary>メッシュから形を作る（Collider なし）。MeshGen などで作った形に使う</summary>
        public static GameObject FromMesh(Mesh mesh, Transform parent, Material mat, string name)
        {
            GameObject go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            SetShadows(r, mat);
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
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
