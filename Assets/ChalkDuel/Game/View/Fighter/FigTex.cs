using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// キャラの絵をその場で作る（ダウンロードした素材は使わない）。
    /// 色の絵の A はなめらかさ（0 ざらざら〜255 つるつる）。高さ（0〜1、まん中 0.5）から法線の絵を作る。
    /// ろくろの形（LatheShape）の絵は、表面の点の3次元の位置で模様を引く（つなぎ目が出ない）。
    /// 作った絵のうち、キャラで同じものは使い回す（2人で同じチョークの体など）。
    /// </summary>
    public static class FigTex
    {
        private static readonly Dictionary<string, object> cache = new Dictionary<string, object>();
        private static Material litBase;
        private static bool litTried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cache.Clear();
            litBase = null;
            litTried = false;
            glyphTried = false;
            glyph = null;
        }

        public static Color32 C(uint hex, byte a = 255)
        {
            return new Color32((byte)((hex >> 16) & 0xff), (byte)((hex >> 8) & 0xff), (byte)(hex & 0xff), a);
        }

        private static byte B(float v)
        {
            return (byte)Mathf.Clamp(v, 0f, 255f);
        }

        private static Color32 Mul(Color32 c, float k, float smooth01)
        {
            return new Color32(B(c.r * k), B(c.g * k), B(c.b * k), B(smooth01 * 255f));
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ================= 材質 =================

        /// <summary>
        /// キャラ用の材質（URP/Lit。法線の絵・自分で光る・なめらかさを色の絵の A から読む、を入れてある）。
        /// Resources/Fighter/FighterLit を写す（ビルドでこの組み合わせのシェーダーが消されないように、材質の素を置いてある）
        /// </summary>
        public static Material NewLit(Color tint, Texture albedo, Texture normal, float metal, float bump, float smooth = 1f)
        {
            if (!litTried)
            {
                litTried = true;
                litBase = Resources.Load<Material>("Fighter/FighterLit");
            }
            Material m;
            if (litBase != null) m = new Material(litBase);
            else
            {
                m = Prim.NewPbr(tint, 1f, metal, albedo, normal, new Color(0.0001f, 0.0001f, 0.0001f));
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_BumpScale", bump);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            if (normal != null) m.SetTexture("_BumpMap", normal);
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        /// <summary>同じ絵・同じ色の材質を使い回す（色を毎コマ変えないもの）</summary>
        public static Material SharedLit(string key, Color tint, Tex2 t, float metal, float bump)
        {
            Color32 c = tint;
            string k = "mat:" + key + ":" + c.r + "," + c.g + "," + c.b + ":" + metal.ToString("0.00");
            object o;
            if (cache.TryGetValue(k, out o) && o as Material != null) return (Material)o;
            Material m = NewLit(tint, t.Albedo, t.Normal, metal, bump);
            cache[k] = m;
            return m;
        }

        /// <summary>色の絵と法線の絵の組</summary>
        public sealed class Tex2
        {
            public Texture2D Albedo;
            public Texture2D Normal;
        }

        /// <summary>色と高さから、変えない絵の組を作る（GPU に送ったら CPU の写しは捨てる）</summary>
        public static Tex2 MakeStatic(string name, int w, int h, Color32[] col, float[] hgt, float strength, bool wrapX)
        {
            var n = new Color32[w * h];
            HeightToNormal(hgt, w, h, strength, wrapX, n, 0, w - 1, 0, h - 1);
            var t = new Tex2();
            t.Albedo = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
            t.Albedo.name = name;
            t.Albedo.wrapModeU = wrapX ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.Albedo.wrapModeV = TextureWrapMode.Clamp;
            t.Albedo.filterMode = FilterMode.Trilinear;
            t.Albedo.anisoLevel = 4;
            t.Albedo.SetPixelData(col, 0);
            t.Albedo.Apply(true, true);
            t.Normal = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            t.Normal.name = name + "N";
            t.Normal.wrapModeU = t.Albedo.wrapModeU;
            t.Normal.wrapModeV = TextureWrapMode.Clamp;
            t.Normal.filterMode = FilterMode.Trilinear;
            t.Normal.anisoLevel = 4;
            t.Normal.SetPixelData(n, 0);
            t.Normal.Apply(true, true);
            return t;
        }

        /// <summary>
        /// 高さから法線の絵（x0..x1, y0..y1 の範囲だけ）。x は wrapX ならくり返す（範囲は 0 より小さくても W 以上でもよい）。
        /// 法線は (R, G, B) = (x, y, z)、A = 255 で書く（URP の法線の読み方の AG と RGB のどちらでも同じになる）
        /// </summary>
        public static void HeightToNormal(float[] h, int w, int hh, float strength, bool wrapX, Color32[] o, int x0, int x1, int y0, int y1)
        {
            if (y1 - y0 >= 48 && (x1 - x0) * (y1 - y0) > 20000)
                System.Threading.Tasks.Parallel.For(y0, y1 + 1, y => NormalRow(h, w, hh, strength, wrapX, o, x0, x1, y));
            else
                for (int y = y0; y <= y1; y++) NormalRow(h, w, hh, strength, wrapX, o, x0, x1, y);
        }

        private static void NormalRow(float[] h, int w, int hh, float strength, bool wrapX, Color32[] o, int x0, int x1, int y)
        {
            int yu = Mathf.Min(hh - 1, y + 1), yd = Mathf.Max(0, y - 1);
            for (int xi = x0; xi <= x1; xi++)
            {
                int x = xi;
                if (wrapX) { x %= w; if (x < 0) x += w; }
                else if (x < 0 || x >= w) continue;
                int xr = x + 1, xl = x - 1;
                if (wrapX) { if (xr >= w) xr -= w; if (xl < 0) xl += w; }
                else { xr = Mathf.Min(w - 1, xr); xl = Mathf.Max(0, xl); }
                float dx = (h[y * w + xr] - h[y * w + xl]) * 0.5f * strength;
                float dy = (h[yu * w + x] - h[yd * w + x]) * 0.5f * strength;
                float il = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                o[y * w + x] = new Color32(B((-dx * il * 0.5f + 0.5f) * 255f), B((-dy * il * 0.5f + 0.5f) * 255f), B((il * 0.5f + 0.5f) * 255f), 255);
            }
        }

        // ================= ろくろの形の絵 =================

        public delegate void LathePixel(int x, int y, float u, float v, Vector3 p, ref Color32 c, ref float h);

        /// <summary>ろくろの形の絵を1ピクセルずつ作る（p は表面の点のローカルの位置）。f はいくつかのスレッドから同時に呼ばれる</summary>
        public static void LatheBake(LatheShape s, int w, int hh, Color32[] col, float[] h, LathePixel f)
        {
            var sa = new float[w];
            var ca = new float[w];
            for (int x = 0; x < w; x++)
            {
                float a = 2f * Mathf.PI * ((x + 0.5f) / w - 0.5f);
                sa[x] = Mathf.Sin(a);
                ca[x] = Mathf.Cos(a);
            }
            // 行ごとに別のスレッドで作る（行どうしは関係しない。f は Unity の API を使わないこと）
            System.Threading.Tasks.Parallel.For(0, hh, y =>
            {
                float v = (y + 0.5f) / hh;
                Vector2 t;
                Vector2 q = s.PointAt(v, out t);
                for (int x = 0; x < w; x++)
                {
                    int k = y * w + x;
                    Vector3 p = new Vector3(-q.x * sa[x], q.y, -q.x * ca[x]);
                    Color32 c = col[k];
                    float hv = h[k];
                    f(x, y, (x + 0.5f) / w, v, p, ref c, ref hv);
                    col[k] = c;
                    h[k] = hv;
                }
            });
        }

        /// <summary>
        /// チョークの表面（白い石こうの粉を固めたもの）：細かい粒・小さな穴・ほんの少しの色むら・ほかの色のチョークの粉。
        /// ao(p) = 影になるところの暗さ（1 で明るいまま）。board = 下のほうに付いた黒板の汚れの高さ（0 でなし）
        /// </summary>
        public static void ChalkPixel(int x, int y, Vector3 p, Color32 baseCol, float ao, float board, int seed, ref Color32 c, ref float h)
        {
            float grain = FNoise.Fbm3(p * 70f, 3, seed);
            float fine = FNoise.Value3(p.x * 190f, p.y * 190f, p.z * 190f, seed + 5);
            float tone = FNoise.Fbm3(p * 2.2f, 2, seed + 9);
            float pitN = FNoise.Value3(p.x * 95f + 3.1f, p.y * 95f, p.z * 95f, seed + 13);
            float pit = Smooth(0.76f, 0.88f, pitN);
            // 欠け（大きめの浅いへこみ）
            float chipN = FNoise.Fbm3(p * 7f + new Vector3(5f, 1f, 2f), 2, seed + 17);
            float chip = Smooth(0.7f, 0.75f, chipN);
            h = 0.5f + (grain - 0.5f) * 0.6f + (fine - 0.5f) * 0.25f - pit * 0.35f - chip * 0.3f;
            float k = (0.985f + (tone - 0.5f) * 0.06f) * (1f - 0.06f * pit) * (1f - 0.03f * chip) * ao;
            float r = baseCol.r * k, g = baseCol.g * k, b = baseCol.b * k;
            // 下の黒板の汚れ（緑がかった灰色）
            if (board > 0f && p.y < board)
            {
                float t = (1f - p.y / board);
                t = t * t * (0.55f + 0.45f * FNoise.Fbm3(p * 9f, 2, seed + 21));
                r = Mathf.Lerp(r, 120f, t * 0.55f);
                g = Mathf.Lerp(g, 140f, t * 0.55f);
                b = Mathf.Lerp(b, 128f, t * 0.55f);
            }
            float sp = FNoise.Hash(x, y, seed + 40);
            if (sp < 0.0025f) { r *= 0.72f; g *= 0.72f; b *= 0.7f; } // ほこりの点
            else if (sp > 0.9985f)
            {
                // ほかの色のチョークの粉（黄・ピンク・水色）
                int which = (int)(FNoise.Hash(x, y, seed + 41) * 3f);
                Color32 fl = which == 0 ? C(0xffe36b) : (which == 1 ? C(0xff8fb8) : C(0x9fd8ff));
                r = Mathf.Lerp(r, fl.r, 0.6f); g = Mathf.Lerp(g, fl.g, 0.6f); b = Mathf.Lerp(b, fl.b, 0.6f);
            }
            c = new Color32(B(r), B(g), B(b), B((0.16f + 0.08f * grain - 0.08f * pit) * 255f));
        }

        /// <summary>
        /// 毛糸の編み目（メリヤス編み。V の字が u の向きに並ぶ）。cols = 一周の目の数、rows = 管のまわりの目の数
        /// </summary>
        public static void KnitPixel(float u, float v, Vector3 p, Color32 yarn, int cols, int rows, int seed, ref Color32 c, ref float h)
        {
            float fu = u * cols, fv = v * rows;
            int iu = Mathf.FloorToInt(fu), iv = Mathf.FloorToInt(fv);
            float fx = fu - iu, fy = fv - iv;
            // V の字の2本の足（< の向き）
            float d1 = SegDist(fx, fy, 0.95f, 0.08f, 0.12f, 0.5f);
            float d2 = SegDist(fx, fy, 0.95f, 0.92f, 0.12f, 0.5f);
            // となりの目の足（つなぎ目をなめらかに）
            float d3 = SegDist(fx + 1f, fy, 0.95f, 0.08f, 0.12f, 0.5f);
            float d4 = SegDist(fx + 1f, fy, 0.95f, 0.92f, 0.12f, 0.5f);
            float d = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
            float leg = Mathf.Clamp01(1f - (d / 0.26f) * (d / 0.26f));
            leg = Mathf.Sqrt(leg);
            float fuzz = FNoise.Fbm3(p * 90f, 2, seed);
            float stitchTone = 0.94f + 0.12f * FNoise.Hash(iu, iv, seed + 3);
            h = 0.18f + leg * 0.7f + (fuzz - 0.5f) * 0.25f;
            float k = (0.55f + 0.45f * leg) * stitchTone * (0.92f + 0.16f * fuzz);
            c = Mul(yarn, k, 0.1f + 0.12f * leg);
        }

        private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float abx = bx - ax, aby = by - ay;
            float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
            float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>布（綾織りの細かい斜めの筋と、糸の太さのむら）</summary>
        public static void ClothPixel(int x, int y, Vector3 p, Color32 cloth, float smooth, int seed, ref Color32 c, ref float h)
        {
            float tw = 0.5f * Mathf.Sin((x + y) * (2f * Mathf.PI / 3f));
            float slub = FNoise.Fbm3(new Vector3(p.x * 30f, p.y * 140f, p.z * 30f), 2, seed);
            float tone = FNoise.Fbm3(p * 3f, 2, seed + 7);
            h = 0.5f + tw * 0.12f + (slub - 0.5f) * 0.3f;
            float k = (0.9f + 0.1f * tw) * (0.93f + 0.14f * tone) * (0.95f + 0.1f * slub);
            c = Mul(cloth, k, smooth + 0.05f * tw);
        }

        // ================= 細長いもの（u = まわり／はば、v = 長さ）=================

        /// <summary>色チョークの棒（白で作り、材質の色でプレイヤーの色にする）</summary>
        public static Tex2 StickChalk()
        {
            object o;
            if (cache.TryGetValue("stick", out o)) return (Tex2)o;
            const int W = 128, H = 256;
            var col = new Color32[W * H];
            var h = new float[W * H];
            // まわり 2π×0.13 ≒ 0.82、長さ 1.6
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float a = u * 2f * Mathf.PI;
                    Vector3 p = new Vector3(Mathf.Cos(a) * 0.13f, v * 1.6f, Mathf.Sin(a) * 0.13f);
                    Color32 c = new Color32();
                    float hv = 0f;
                    ChalkPixel(x, y, p, new Color32(255, 255, 255, 255), 1f, 0f, 77, ref c, ref hv);
                    // 長さの向きの細い筋（押し出して作ったチョークのあと）
                    float st = Mathf.Sin(u * 2f * Mathf.PI * 22f + FNoise.Fbm3(p * 4f, 2, 9) * 6f);
                    hv += st * 0.06f;
                    col[y * W + x] = c;
                    h[y * W + x] = hv;
                }
            }
            Tex2 t = MakeStatic("StickChalk", W, H, col, h, 1.8f, true);
            cache["stick"] = t;
            return t;
        }

        /// <summary>チョークに巻いた紙（持つところ）。白い紙と、細い2本の線</summary>
        public static Tex2 Paper()
        {
            object o;
            if (cache.TryGetValue("paper", out o)) return (Tex2)o;
            const int W = 128, H = 64;
            var col = new Color32[W * H];
            var h = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float fib = FNoise.Fbm(u * 64f, v * 16f, 64, 3, 4);
                    float wr = FNoise.Fbm(u * 6f, v * 3f, 6, 2, 8); // しわ
                    float line = (Mathf.Abs(v - 0.2f) < 0.035f || Mathf.Abs(v - 0.8f) < 0.035f) ? 1f : 0f;
                    float k = (0.93f + 0.07f * fib) * (1f - 0.04f * wr);
                    Color32 c = line > 0f ? new Color32(B(60 * k), B(98 * k), B(80 * k), 60) : new Color32(B(240 * k), B(236 * k), B(224 * k), 50);
                    col[y * W + x] = c;
                    h[y * W + x] = 0.5f + (fib - 0.5f) * 0.2f + (wr - 0.5f) * 0.9f + line * 0.05f;
                }
            }
            Tex2 t = MakeStatic("Paper", W, H, col, h, 3f, true);
            cache["paper"] = t;
            return t;
        }

        /// <summary>弓の木（長さの向きの木目、ニスのつや）</summary>
        public static Tex2 Wood()
        {
            object o;
            if (cache.TryGetValue("wood", out o)) return (Tex2)o;
            const int W = 64, H = 512;
            var col = new Color32[W * H];
            var h = new float[W * H];
            Color32 dark = C(0x5a361c), light = C(0xb07a45);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float warp = FNoise.Fbm(u * 4f, v * 6f, 4, 3, 21);
                    float g = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u * 7f + warp * 2.2f));
                    g = Mathf.Pow(g, 3f);
                    float fine = FNoise.Fbm(u * 32f, v * 220f, 32, 2, 23);
                    float t = Mathf.Clamp01(0.25f + 0.55f * (1f - g) + 0.25f * (fine - 0.5f));
                    Color32 c = Color32.Lerp(dark, light, t);
                    c.a = B((0.52f + 0.1f * fine) * 255f);
                    col[y * W + x] = c;
                    h[y * W + x] = 0.5f - g * 0.2f + (fine - 0.5f) * 0.25f;
                }
            }
            Tex2 tt = MakeStatic("Wood", W, H, col, h, 2.5f, true);
            cache["wood"] = tt;
            return tt;
        }

        /// <summary>布を巻いたところ（弓の握り・弓の先）。白で作り、材質の色で染める</summary>
        public static Tex2 Wrap()
        {
            object o;
            if (cache.TryGetValue("wrap", out o)) return (Tex2)o;
            const int W = 64, H = 64;
            var col = new Color32[W * H];
            var h = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    // ななめに巻いた紐
                    float s = Mathf.Repeat(v * 22f + u * 1f, 1f);
                    float band = Mathf.Sin(s * Mathf.PI);
                    float fib = FNoise.Fbm(u * 32f, v * 32f, 32, 2, 31);
                    float k = (0.6f + 0.4f * band) * (0.92f + 0.16f * fib);
                    col[y * W + x] = new Color32(B(255 * k), B(255 * k), B(255 * k), B((0.12f + 0.1f * band) * 255f));
                    h[y * W + x] = band * 0.8f + (fib - 0.5f) * 0.2f;
                }
            }
            Tex2 t = MakeStatic("Wrap", W, H, col, h, 4f, true);
            cache["wrap"] = t;
            return t;
        }

        /// <summary>刀の刃（u = 峰 0 → 刃 1、v = 根元 0 → 先 1）。刃のほうに白くかすんだ刃文</summary>
        public static Tex2 Blade()
        {
            object o;
            if (cache.TryGetValue("blade", out o)) return (Tex2)o;
            const int W = 64, H = 256;
            var col = new Color32[W * H];
            var h = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float b = 0.66f + 0.05f * Mathf.Sin(v * 38f) + 0.03f * Mathf.Sin(v * 97f + 1f) + 0.03f * (FNoise.Fbm(u * 8f, v * 40f, 0, 2, 41) - 0.5f);
                    float hamon = Smooth(b - 0.025f, b + 0.025f, u);
                    float nie = FNoise.Hash(x, y, 43);
                    float scratch = FNoise.Fbm(u * 3f, v * 300f, 0, 2, 45);
                    Color32 steel = new Color32(186, 194, 200, 0);
                    Color32 frost = new Color32(232, 236, 238, 0);
                    Color32 c = Color32.Lerp(steel, frost, hamon);
                    if (hamon > 0.1f && hamon < 0.9f && nie > 0.93f) c = new Color32(250, 250, 252, 0); // 刃文のきらめき
                    float sm = Mathf.Lerp(0.93f, 0.62f, hamon) - 0.05f * scratch;
                    c.a = B(sm * 255f);
                    col[y * W + x] = c;
                    h[y * W + x] = 0.5f + (scratch - 0.5f) * 0.08f;
                }
            }
            Tex2 t = MakeStatic("Blade", W, H, col, h, 2f, false);
            cache["blade"] = t;
            return t;
        }

        /// <summary>刀の柄（黒い糸の菱巻きと、すき間の白い鮫皮）</summary>
        public static Tex2 Tsuka()
        {
            object o;
            if (cache.TryGetValue("tsuka", out o)) return (Tex2)o;
            const int W = 64, H = 128;
            var col = new Color32[W * H];
            var h = new float[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float fx = Mathf.Repeat(u * 4f, 1f), fy = Mathf.Repeat(v * 6f, 1f);
                    float dia = Mathf.Abs(fx - 0.5f) + Mathf.Abs(fy - 0.5f);
                    float win = Smooth(0.3f, 0.26f, dia); // 菱の窓（鮫皮）
                    float bump = FNoise.Value(u * 160f, v * 160f, 160, 51);
                    float silk = Mathf.Sin((fx + fy) * 2f * Mathf.PI * 3f);
                    Color32 ito = new Color32(B(22 + 6 * silk), B(22 + 6 * silk), B(28 + 6 * silk), 120);
                    Color32 same = new Color32(B(228 + 20 * (bump - 0.5f)), B(222 + 20 * (bump - 0.5f)), B(205 + 20 * (bump - 0.5f)), 70);
                    col[y * W + x] = Color32.Lerp(ito, same, win);
                    h[y * W + x] = Mathf.Lerp(0.75f + 0.08f * silk, 0.3f + bump * 0.2f, win);
                }
            }
            Tex2 t = MakeStatic("Tsuka", W, H, col, h, 4f, true);
            cache["tsuka"] = t;
            return t;
        }

        // ================= 字（墨の背中の印）=================

        private static bool glyphTried;
        private static float[] glyph; // GlyphSize × GlyphSize の濃さ（0〜1、下の行から）
        public const int GlyphSize = 96;

        /// <summary>
        /// 「墨」の字の形（濃さの表）。明朝のフォント（なければ入れてある丸ゴシック）の字を、フォントの絵から読みとる。
        /// 読みとれなかったら null（印は字なしの赤い四角になる）
        /// </summary>
        public static float[] InkGlyph()
        {
            if (glyphTried) return glyph;
            glyphTried = true;
            const string ch = "墨";
            const int size = 96;
            Font f = null;
            CharacterInfo ci;
            try
            {
                f = Font.CreateDynamicFontFromOSFont(new[] { "Hiragino Mincho ProN", "Hiragino Mincho Pro", "Yu Mincho", "YuMincho", "MS Mincho" }, size);
                if (f != null)
                {
                    f.RequestCharactersInTexture(ch, size, FontStyle.Normal);
                    if (!f.GetCharacterInfo(ch[0], out ci, size, FontStyle.Normal) || ci.glyphWidth <= 0) f = null;
                }
                if (f == null)
                {
                    f = Resources.Load<Font>("Fonts/MPLUSRounded1c-Medium");
                    if (f == null) return null;
                    f.RequestCharactersInTexture(ch, size, FontStyle.Normal);
                }
                if (!f.GetCharacterInfo(ch[0], out ci, size, FontStyle.Normal) || ci.glyphWidth <= 0) return null;
                Texture src = f.material != null ? f.material.mainTexture : null;
                if (src == null) return null;
                RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(src, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                var read = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true);
                read.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                read.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Color32[] px = read.GetPixels32();
                int tw = read.width, th = read.height;
                Object.Destroy(read);
                // A に字があるか、R にあるか（フォントの絵の形式による）
                float sumA = 0f, sumR = 0f;
                var g = new float[GlyphSize * GlyphSize];
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int y = 0; y < GlyphSize; y++)
                    {
                        for (int x = 0; x < GlyphSize; x++)
                        {
                            float s = (x + 0.5f) / GlyphSize, t = (y + 0.5f) / GlyphSize;
                            Vector2 uvb = Vector2.Lerp(ci.uvBottomLeft, ci.uvBottomRight, s);
                            Vector2 uvt = Vector2.Lerp(ci.uvTopLeft, ci.uvTopRight, s);
                            Vector2 uv = Vector2.Lerp(uvb, uvt, t);
                            int ix = Mathf.Clamp((int)(uv.x * tw), 0, tw - 1), iy = Mathf.Clamp((int)(uv.y * th), 0, th - 1);
                            Color32 c = px[iy * tw + ix];
                            if (pass == 0) { sumA += c.a; sumR += c.r; }
                            else g[y * GlyphSize + x] = (useR ? c.r : c.a) / 255f;
                        }
                    }
                    if (pass == 0)
                    {
                        float n = GlyphSize * GlyphSize * 255f;
                        float ma = sumA / n, mr = sumR / n;
                        // 字なら全体の 1〜6 割くらいが濃い。全部 1 や全部 0 の方は使わない
                        bool aOk = ma > 0.03f && ma < 0.8f, rOk = mr > 0.03f && mr < 0.8f;
                        if (!aOk && !rOk) return null;
                        useR = !aOk;
                    }
                }
                glyph = g;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ChalkDuel] 墨の字を作れなかった: " + e.Message);
                glyph = null;
            }
            return glyph;
        }

        private static bool useR;

        /// <summary>字の濃さ（s, t は 0〜1。外は 0）</summary>
        public static float GlyphAt(float[] g, float s, float t)
        {
            if (g == null || s < 0f || s >= 1f || t < 0f || t >= 1f) return 0f;
            float fx = s * GlyphSize - 0.5f, fy = t * GlyphSize - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, GlyphSize - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, GlyphSize - 1);
            int x1 = Mathf.Min(GlyphSize - 1, x0 + 1), y1 = Mathf.Min(GlyphSize - 1, y0 + 1);
            float ax = Mathf.Clamp01(fx - x0), ay = Mathf.Clamp01(fy - y0);
            float a = Mathf.Lerp(g[y0 * GlyphSize + x0], g[y0 * GlyphSize + x1], ax);
            float b = Mathf.Lerp(g[y1 * GlyphSize + x0], g[y1 * GlyphSize + x1], ax);
            return Mathf.Lerp(a, b, ay);
        }

        /// <summary>使い回しの表（キャラの部品を作るところから使う）</summary>
        public static bool TryGet<T>(string key, out T v) where T : class
        {
            object o;
            if (cache.TryGetValue(key, out o) && o is T t) { v = t; return true; }
            v = null;
            return false;
        }

        public static void Put(string key, object v)
        {
            cache[key] = v;
        }
    }
}
