using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// 塗料がのる表面の絵（体・頭・マフラー・袴・笠など、ろくろの形 1 つにつき 1 つ）。
    /// - 色の絵（RGBA。A はなめらかさ。塗料のところはつやつや）と、でこぼこの絵（法線）を持つ
    /// - 高さ（でこぼこのもと）を CPU に持っていて、塗料をのせると高さも上げ（ふちが丸く盛り上がる）、そこだけ法線を作り直す
    /// - 絵を GPU に送るのは、そのコマの最後に1回（Flush）。毎コマの新しいメモリは使わない
    /// - Clear で元の絵（チョーク・布）に戻す
    /// </summary>
    public sealed class PaintSurface
    {
        public readonly int W, H;
        public readonly Texture2D Albedo;
        public readonly Texture2D Normal;
        private readonly Color32[] baseCol;
        private readonly float[] baseH;
        private readonly Color32[] col;
        private readonly float[] h;
        private readonly Color32[] nrm;
        private readonly float strength;
        private bool dirty;
        private bool painted; // 塗料がのっているか（Clear で元の絵に戻すのは、のっているときだけ）

        // 形（しずく・たれ）を並べる場所（使い回し）
        private const int MaxShapes = 28;
        private readonly int[] shType = new int[MaxShapes];      // 0 = 円（ふちがゆらぐ）、1 = だ円、2 = 線（たれ）
        private readonly Vector2[] shA = new Vector2[MaxShapes]; // まん中 / はじめ
        private readonly Vector2[] shB = new Vector2[MaxShapes]; // だ円の向き / 線の終わり
        private readonly float[] shR = new float[MaxShapes];     // 半径
        private readonly float[] shE = new float[MaxShapes];     // だ円の細さ（短い半径 / 長い半径）
        private readonly float[] shP = new float[MaxShapes * 3]; // ふちのゆらぎの位相
        private readonly Vector2[] shC = new Vector2[MaxShapes]; // 外の円のまん中（遠い形を飛ばすため）
        private readonly float[] shBR = new float[MaxShapes];    // 外の円の半径
        private int shN;

        /// <summary>
        /// 元の絵（baseCol と baseH）は写して持つ。strength = でこぼこの強さ（高さ 1 が何ピクセルの傾きか）
        /// </summary>
        public PaintSurface(int w, int hgt, Color32[] baseColor, float[] baseHeight, float strength)
        {
            W = w;
            H = hgt;
            this.strength = strength;
            baseCol = baseColor;
            baseH = baseHeight;
            col = (Color32[])baseColor.Clone();
            h = (float[])baseHeight.Clone();
            nrm = new Color32[w * hgt];
            Albedo = new Texture2D(w, hgt, TextureFormat.RGBA32, true, false);
            Albedo.wrapModeU = TextureWrapMode.Repeat;
            Albedo.wrapModeV = TextureWrapMode.Clamp;
            Albedo.filterMode = FilterMode.Trilinear;
            Albedo.anisoLevel = 4;
            Albedo.name = "PaintAlbedo";
            Normal = new Texture2D(w, hgt, TextureFormat.RGBA32, true, true);
            Normal.wrapModeU = TextureWrapMode.Repeat;
            Normal.wrapModeV = TextureWrapMode.Clamp;
            Normal.filterMode = FilterMode.Trilinear;
            Normal.anisoLevel = 4;
            Normal.name = "PaintNormal";
            FigTex.HeightToNormal(h, w, hgt, strength, true, nrm, 0, w - 1, 0, hgt - 1);
            dirty = true;
            Flush();
        }

        /// <summary>塗料を全部消す（元の絵に戻す）</summary>
        public void Clear()
        {
            // 塗っていないなら何もしない（試合のはじめに全部の部品のでこぼこを計算し直すと、止まって見える）
            if (!painted) return;
            painted = false;
            System.Array.Copy(baseCol, col, col.Length);
            System.Array.Copy(baseH, h, h.Length);
            FigTex.HeightToNormal(h, W, H, strength, true, nrm, 0, W - 1, 0, H - 1);
            dirty = true;
        }

        /// <summary>変えた絵を GPU に送る（変えたときだけ）</summary>
        public void Flush()
        {
            if (!dirty) return;
            dirty = false;
            Albedo.SetPixelData(col, 0);
            Albedo.Apply(true, false);
            Normal.SetPixelData(nrm, 0);
            Normal.Apply(true, false);
        }

        private static float Rand(System.Random r, float a, float b)
        {
            return a + (float)r.NextDouble() * (b - a);
        }

        /// <summary>
        /// 塗料を1つのせる。
        /// u, v = まん中の UV。pxU, pxV = 1 単位（ローカル）あたりのピクセル数。R = 半径（ローカルの単位）。
        /// dir = 飛んできた向き（表面にそった2次元。x が u の向き、y が v の向き）。しぶきはこの向きに飛ぶ。
        /// drips = たれを付けるか（下＝v の小さい向きへ流れる）
        /// </summary>
        public void Splat(float u, float v, float pxU, float pxV, float R, Vector2 dir, Color paint, System.Random rng, bool drips)
        {
            painted = true;
            shN = 0;
            if (dir.sqrMagnitude < 1e-6f) dir = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
            if (dir.sqrMagnitude < 1e-6f) dir = Vector2.right;
            dir.Normalize();
            Vector2 side = new Vector2(-dir.y, dir.x);

            // まん中の大きなしみ（ふちがゆらぐ円）
            AddShape(0, Vector2.zero, Vector2.zero, R, 1f, rng);
            // 飛んできた向きへ少しずれた2つめのしみ（形をいびつにする）
            AddShape(0, dir * R * Rand(rng, 0.35f, 0.6f) + side * R * Rand(rng, -0.3f, 0.3f), Vector2.zero, R * Rand(rng, 0.45f, 0.65f), 1f, rng);
            // ふちのこぶ（形を自然にする）
            int lobes = 2 + rng.Next(3);
            for (int i = 0; i < lobes; i++)
            {
                Vector2 d = Rotate(dir, (float)rng.NextDouble() * 6.283f);
                AddShape(0, d * R * Rand(rng, 0.55f, 0.85f), Vector2.zero, R * Rand(rng, 0.22f, 0.4f), 1f, rng);
            }
            // しぶき：飛んできた向きに細長いしずく
            int spray = 5 + rng.Next(5);
            for (int i = 0; i < spray && shN < MaxShapes - 4; i++)
            {
                float ang = Rand(rng, -0.9f, 0.9f);
                if (rng.NextDouble() < 0.25) ang += Mathf.PI * Rand(rng, 0.6f, 1.4f); // まわりにも少し
                Vector2 d = Rotate(dir, ang);
                float dist = R * Rand(rng, 1.05f, 2.3f);
                float rr = R * Rand(rng, 0.07f, 0.2f) * (1.4f - dist / (R * 2.6f));
                AddShape(1, d * dist, d, rr, Rand(rng, 0.35f, 0.7f), rng);
                // しみとしずくをつなぐ細い筋
                if (rng.NextDouble() < 0.5) AddShape(2, d * R * 0.8f, d * dist, rr * 0.35f, 1f, rng);
            }
            // たれ（下へ流れる）
            if (drips)
            {
                int nd = 1 + rng.Next(2);
                for (int i = 0; i < nd && shN < MaxShapes - 2; i++)
                {
                    float x = R * Rand(rng, -0.55f, 0.55f);
                    float len = R * Rand(rng, 0.9f, 2.0f);
                    float w = R * Rand(rng, 0.09f, 0.16f);
                    Vector2 a = new Vector2(x, -R * 0.5f), b = new Vector2(x + R * Rand(rng, -0.08f, 0.08f), -R * 0.5f - len);
                    AddShape(2, a, b, w, 1f, rng);
                    AddShape(1, b, Vector2.up, w * Rand(rng, 1.4f, 1.9f), 0.8f, rng); // 先のしずく
                }
            }

            // 絵の上の範囲
            float ext = R * 2.7f;
            int cx = Mathf.FloorToInt(Mathf.Repeat(u, 1f) * W), cy = Mathf.FloorToInt(Mathf.Clamp01(v) * H);
            if (drips) ext = Mathf.Max(ext, R * 2.7f);
            int hx = Mathf.Min(W / 2 - 1, Mathf.CeilToInt(ext * pxU));
            int y0 = Mathf.Max(0, cy - Mathf.CeilToInt((drips ? R * 3.0f : ext) * pxV));
            int y1 = Mathf.Min(H - 1, cy + Mathf.CeilToInt(ext * pxV));
            float aa = 1f / Mathf.Min(pxU, pxV); // 1 ピクセルの大きさ（ふちをなめらかに）
            Color32 pc = paint;
            float edgeW = R * 0.14f, ringW = R * 0.07f;
            const float Thick = 0.9f;

            for (int y = y0; y <= y1; y++)
            {
                float my = (y - cy) / pxV;
                int row = y * W;
                for (int xo = -hx; xo <= hx; xo++)
                {
                    float mx = xo / pxU;
                    float d = Dist(mx, my, R);
                    float a = Mathf.Clamp01(0.5f - d / aa);
                    if (a <= 0f) continue;
                    int x = cx + xo;
                    if (x < 0) x += W; else if (x >= W) x -= W;
                    int k = row + x;
                    float depth = Mathf.Max(0f, -d);
                    float thick = Thick * (1f - Mathf.Exp(-depth / edgeW));
                    float ring = Mathf.Exp(-depth / ringW);
                    float tone = (1f - 0.22f * ring) * (0.96f + 0.08f * FNoise.Hash(x, y, 7));
                    Color32 c = col[k];
                    byte r = (byte)Mathf.Clamp(pc.r * tone, 0f, 255f);
                    byte g = (byte)Mathf.Clamp(pc.g * tone, 0f, 255f);
                    byte b = (byte)Mathf.Clamp(pc.b * tone, 0f, 255f);
                    c.r = (byte)(c.r + (r - c.r) * a);
                    c.g = (byte)(c.g + (g - c.g) * a);
                    c.b = (byte)(c.b + (b - c.b) * a);
                    c.a = (byte)(c.a + (232 - c.a) * a); // ぬれたつや
                    col[k] = c;
                    float target = 0.5f + thick + (h[k] - 0.5f) * 0.2f;
                    h[k] = h[k] + (Mathf.Max(target, h[k] * 0.3f + target * 0.7f) - h[k]) * a;
                }
            }
            int xa = cx - hx - 1, xb = cx + hx + 1;
            if (xb - xa >= W - 1) { xa = 0; xb = W - 1; }
            FigTex.HeightToNormal(h, W, H, strength, true, nrm, xa, xb, Mathf.Max(0, y0 - 1), Mathf.Min(H - 1, y1 + 1));
            dirty = true;
        }

        private static Vector2 Rotate(Vector2 v, float a)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private void AddShape(int type, Vector2 a, Vector2 b, float r, float e, System.Random rng)
        {
            if (shN >= MaxShapes) return;
            shType[shN] = type;
            shA[shN] = a;
            shB[shN] = b;
            shR[shN] = Mathf.Max(1e-4f, r);
            shE[shN] = e;
            shP[shN * 3] = (float)rng.NextDouble() * 6.283f;
            shP[shN * 3 + 1] = (float)rng.NextDouble() * 6.283f;
            shP[shN * 3 + 2] = (float)rng.NextDouble() * 6.283f;
            if (type == 2)
            {
                shC[shN] = (a + b) * 0.5f;
                shBR[shN] = (b - a).magnitude * 0.5f + shR[shN];
            }
            else
            {
                shC[shN] = a;
                shBR[shN] = shR[shN] * 1.3f;
            }
            shN++;
        }

        /// <summary>塗料の形までの距離（中なら負）。形どうしはなめらかにつなぐ</summary>
        private float Dist(float x, float y, float R)
        {
            float best = 1e9f;
            float k = R * 0.12f;
            Vector2 q = new Vector2(x, y);
            for (int i = 0; i < shN; i++)
            {
                // 遠い形は計算しない（いちばん近い形よりはっきり遠いとき）
                float far = (q - shC[i]).magnitude - shBR[i];
                if (far > best + k) continue;
                float d;
                Vector2 p = q - shA[i];
                if (shType[i] == 0)
                {
                    float l = p.magnitude;
                    float th = Mathf.Atan2(p.y, p.x);
                    float rr = shR[i] * (1f + 0.13f * Mathf.Sin(3f * th + shP[i * 3]) + 0.08f * Mathf.Sin(5f * th + shP[i * 3 + 1]) + 0.05f * Mathf.Sin(9f * th + shP[i * 3 + 2]));
                    d = l - rr;
                }
                else if (shType[i] == 1)
                {
                    Vector2 ax = shB[i];
                    float qa = Vector2.Dot(p, ax) / shR[i];
                    float qb = (p.x * -ax.y + p.y * ax.x) / (shR[i] * shE[i]);
                    d = (Mathf.Sqrt(qa * qa + qb * qb) - 1f) * shR[i] * shE[i];
                }
                else
                {
                    Vector2 ab = shB[i] - shA[i];
                    float t = Mathf.Clamp01(Vector2.Dot(p, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                    // たれは先へ行くほど少し細い
                    d = (p - ab * t).magnitude - shR[i] * (1f - 0.35f * t);
                }
                // なめらかな和（smooth min）
                float hh = Mathf.Max(k - Mathf.Abs(best - d), 0f) / k;
                best = Mathf.Min(best, d) - hh * hh * k * 0.25f;
            }
            return best;
        }
    }
}
