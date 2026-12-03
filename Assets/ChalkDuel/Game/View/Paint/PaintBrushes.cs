using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 塗料のしぶきの形（ブラシ）と、粒の絵を、はじめに1回だけプログラムで作る。絵のファイルは使わない。
    /// - Brushes：床に押す形。4×4 のます目（1ます 128 ピクセル）。R だけ（濃さ＝塗料の厚さ）
    ///   0〜7 = しぶきの本体（右＝当たった向きに指のようなすじが伸びる）、8〜11 = 細長いすじ（左が根元・右が先）、12〜15 = しずく
    /// - Sprites：飛ぶ粒の絵。4×2 のます目（1ます 64 ピクセル）。R だけ（不透明さ）
    ///   0 = やわらかい光、1 = 星形の光、2 = 輪、3 = もやもやの煙、4 = 丸いしずく、5 = 細長い火花
    /// 形は「メタボール」（丸の影響を足し合わせ、しきい値でふちを決める）で、くっついた丸が自然な塗料のかたまりになる。
    /// 乱数の種は決まっているので、毎回同じ形になる。
    /// </summary>
    public static class PaintBrushes
    {
        public const int BRUSH_GRID = 4;
        public const int BRUSH_CELL = 128;
        public const int BLOB0 = 0, BLOB_N = 8;
        public const int STREAK0 = 8, STREAK_N = 4;
        public const int DROP0 = 12, DROP_N = 4;

        public const int SPRITE_COLS = 4, SPRITE_ROWS = 2;
        public const int SPRITE_CELL = 64;
        public const int SP_GLOW = 0, SP_STAR = 1, SP_RING = 2, SP_PUFF = 3, SP_DROP = 4, SP_SPARK = 5;
        /// <summary>横にまっすぐな光の線（はしだけ少しうすい。いなずま・氷のとげ用）</summary>
        public const int SP_BEAM = 6;

        private static Texture2D brushes, sprites;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            brushes = null;
            sprites = null;
        }

        public static Texture2D Brushes
        {
            get
            {
                if (brushes == null) brushes = MakeBrushes();
                return brushes;
            }
        }

        public static Texture2D Sprites
        {
            get
            {
                if (sprites == null) sprites = MakeSprites();
                return sprites;
            }
        }

        /// <summary>ブラシのます目の uv（xMin, yMin, xMax, yMax）</summary>
        public static Vector4 BrushUv(int cell)
        {
            int cx = cell % BRUSH_GRID, cy = cell / BRUSH_GRID;
            float s = 1f / BRUSH_GRID;
            return new Vector4(cx * s, cy * s, (cx + 1) * s, (cy + 1) * s);
        }

        /// <summary>粒の絵のます目の uv（xMin, yMin, xMax, yMax）</summary>
        public static Vector4 SpriteUv(int cell)
        {
            int cx = cell % SPRITE_COLS, cy = cell / SPRITE_COLS;
            float sx = 1f / SPRITE_COLS, sy = 1f / SPRITE_ROWS;
            return new Vector4(cx * sx, cy * sy, (cx + 1) * sx, (cy + 1) * sy);
        }

        // ================= ブラシ（床に押す形）=================

        private struct Ball
        {
            public float X, Y, R;
            public Ball(float x, float y, float r)
            {
                X = x;
                Y = y;
                R = r;
            }
        }

        private static Texture2D MakeBrushes()
        {
            int size = BRUSH_GRID * BRUSH_CELL;
            byte[] px = new byte[size * size];
            System.Random rnd = new System.Random(20261203);
            List<Ball> balls = new List<Ball>();
            List<Ball> drops = new List<Ball>();
            for (int cell = 0; cell < BRUSH_GRID * BRUSH_GRID; cell++)
            {
                balls.Clear();
                drops.Clear();
                if (cell < BLOB0 + BLOB_N) BuildBlob(rnd, balls, drops);
                else if (cell < STREAK0 + STREAK_N) BuildStreak(rnd, balls, drops);
                else BuildDrop(rnd, balls, drops);
                RasterCell(px, size, cell, balls, drops);
            }
            Texture2D t = new Texture2D(size, size, TextureFormat.R8, false, true);
            t.name = "PaintBrushes";
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.LoadRawTextureData(px);
            t.Apply(false, true);
            return t;
        }

        private static float R(System.Random r, float a, float b)
        {
            return a + (float)r.NextDouble() * (b - a);
        }

        /// <summary>ふつうの乱数を2つ足して、まん中に寄った乱数（-1〜1）</summary>
        private static float Tri(System.Random r)
        {
            return (float)(r.NextDouble() + r.NextDouble()) - 1f;
        }

        /// <summary>しぶきの本体：まん中のかたまり＋前（+x）に多く伸びる指＋まわりに飛んだしずく</summary>
        private static void BuildBlob(System.Random rnd, List<Ball> balls, List<Ball> drops)
        {
            float cx = R(rnd, -0.1f, -0.04f), cy = R(rnd, -0.03f, 0.03f);
            int core = rnd.Next(5, 9);
            for (int i = 0; i < core; i++)
                balls.Add(new Ball(cx + R(rnd, -0.1f, 0.1f), cy + R(rnd, -0.1f, 0.1f), R(rnd, 0.07f, 0.13f)));
            int fingers = rnd.Next(6, 11);
            for (int i = 0; i < fingers; i++)
            {
                // 7 割は前（+x）向き、残りはどこでも
                float a = rnd.NextDouble() < 0.7 ? Tri(rnd) * 1.3f : R(rnd, -Mathf.PI, Mathf.PI);
                float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                float d = R(rnd, 0.1f, 0.16f);
                float r = R(rnd, 0.045f, 0.065f);
                float reach = (Mathf.Abs(a) < 1f ? R(rnd, 0.3f, 0.42f) : R(rnd, 0.18f, 0.3f));
                while (d < reach && r > 0.012f)
                {
                    balls.Add(new Ball(cx + dx * d, cy + dy * d, r));
                    d += r * 1.1f;
                    r *= R(rnd, 0.8f, 0.92f);
                    dx += R(rnd, -0.08f, 0.08f);
                    dy += R(rnd, -0.08f, 0.08f);
                }
                // 指の先の丸いしずく（少しはなれる）
                if (rnd.NextDouble() < 0.7) drops.Add(new Ball(cx + dx * (d + 0.03f), cy + dy * (d + 0.03f), R(rnd, 0.016f, 0.03f)));
            }
            int sat = rnd.Next(8, 16);
            for (int i = 0; i < sat; i++)
            {
                float a = rnd.NextDouble() < 0.75 ? Tri(rnd) * 1.1f : R(rnd, -Mathf.PI, Mathf.PI);
                float d = R(rnd, 0.28f, 0.46f);
                drops.Add(new Ball(cx + Mathf.Cos(a) * d, cy + Mathf.Sin(a) * d, R(rnd, 0.006f, 0.022f)));
            }
        }

        /// <summary>細長いすじ：左（根元）が太く、右へ細くなって、先に丸いしずく</summary>
        private static void BuildStreak(System.Random rnd, List<Ball> balls, List<Ball> drops)
        {
            float x = -0.42f, y = R(rnd, -0.02f, 0.02f), r = R(rnd, 0.06f, 0.08f), wob = R(rnd, -0.02f, 0.02f);
            while (x < 0.3f && r > 0.01f)
            {
                balls.Add(new Ball(x, y, r));
                x += r * 0.9f;
                y += wob + R(rnd, -0.006f, 0.006f);
                wob *= 0.85f;
                r *= R(rnd, 0.9f, 0.97f);
            }
            drops.Add(new Ball(Mathf.Min(0.42f, x + 0.06f), y, R(rnd, 0.03f, 0.045f)));
            int n = rnd.Next(2, 6);
            for (int i = 0; i < n; i++)
                drops.Add(new Ball(R(rnd, -0.2f, 0.4f), y + R(rnd, -0.12f, 0.12f), R(rnd, 0.006f, 0.016f)));
        }

        /// <summary>しずく：丸い本体に小さい丸が1〜3個くっつく</summary>
        private static void BuildDrop(System.Random rnd, List<Ball> balls, List<Ball> drops)
        {
            balls.Add(new Ball(0f, 0f, R(rnd, 0.24f, 0.3f)));
            int n = rnd.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                float a = R(rnd, -Mathf.PI, Mathf.PI), d = R(rnd, 0.18f, 0.26f);
                balls.Add(new Ball(Mathf.Cos(a) * d, Mathf.Sin(a) * d, R(rnd, 0.07f, 0.12f)));
            }
            int s = rnd.Next(2, 5);
            for (int i = 0; i < s; i++)
            {
                float a = R(rnd, -Mathf.PI, Mathf.PI), d = R(rnd, 0.36f, 0.46f);
                drops.Add(new Ball(Mathf.Cos(a) * d, Mathf.Sin(a) * d, R(rnd, 0.015f, 0.03f)));
            }
        }

        /// <summary>
        /// ます目1つを塗る。balls はメタボール（足し合わせて 1 を超えたところが塗料）、drops は1つずつの丸。
        /// 中ほど厚く（値が大きく）、ふちは 2〜3 ピクセルでなめらかに 0 へ。
        /// </summary>
        private static void RasterCell(byte[] px, int size, int cell, List<Ball> balls, List<Ball> drops)
        {
            int ox = (cell % BRUSH_GRID) * BRUSH_CELL, oy = (cell / BRUSH_GRID) * BRUSH_CELL;
            float inv = 1f / BRUSH_CELL;
            for (int y = 0; y < BRUSH_CELL; y++)
            {
                float py = (y + 0.5f) * inv - 0.5f;
                for (int x = 0; x < BRUSH_CELL; x++)
                {
                    float pxx = (x + 0.5f) * inv - 0.5f;
                    float f = 0f;
                    for (int i = 0; i < balls.Count; i++)
                    {
                        Ball b = balls[i];
                        float dx = pxx - b.X, dy = py - b.Y;
                        f += b.R * b.R / (dx * dx + dy * dy + 1e-6f);
                    }
                    float v = Mathf.Clamp01((f - 0.9f) / 0.2f);
                    v = v * v * (3f - 2f * v);
                    // 中ほど厚い（f が大きいほど）
                    v *= 0.78f + 0.22f * Mathf.Clamp01((f - 1f) / 4f);
                    for (int i = 0; i < drops.Count; i++)
                    {
                        Ball b = drops[i];
                        float dx = pxx - b.X, dy = py - b.Y;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float e = Mathf.Clamp01((b.R - d) / (1.5f * inv) + 0.5f);
                        if (e > v) v = e * 0.9f;
                    }
                    // ます目のふちは必ず 0（となりのます目ににじまない）
                    float edge = Mathf.Min(Mathf.Min(x, BRUSH_CELL - 1 - x), Mathf.Min(y, BRUSH_CELL - 1 - y));
                    if (edge < 2f) v = 0f;
                    px[(oy + y) * size + ox + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);
                }
            }
        }

        // ================= 飛ぶ粒の絵 =================

        private static Texture2D MakeSprites()
        {
            int w = SPRITE_COLS * SPRITE_CELL, h = SPRITE_ROWS * SPRITE_CELL;
            byte[] px = new byte[w * h];
            System.Random rnd = new System.Random(7);
            float[] puffPhase = new float[8];
            for (int i = 0; i < puffPhase.Length; i++) puffPhase[i] = (float)rnd.NextDouble() * 6.283f;
            for (int cell = 0; cell < SPRITE_COLS * SPRITE_ROWS; cell++)
            {
                int ox = (cell % SPRITE_COLS) * SPRITE_CELL, oy = (cell / SPRITE_COLS) * SPRITE_CELL;
                for (int y = 0; y < SPRITE_CELL; y++)
                {
                    for (int x = 0; x < SPRITE_CELL; x++)
                    {
                        float u = (x + 0.5f) / SPRITE_CELL * 2f - 1f, v = (y + 0.5f) / SPRITE_CELL * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float a = 0f;
                        switch (cell)
                        {
                            case SP_GLOW:
                                a = Mathf.Exp(-r * r * 5f) * Mathf.Clamp01(1f - r);
                                break;
                            case SP_STAR:
                            {
                                float ang = Mathf.Atan2(v, u);
                                float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2f)), 40f) + 0.6f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 2f + 0.785f)), 60f);
                                a = Mathf.Clamp01(Mathf.Exp(-r * r * 14f) + rays * Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r));
                                break;
                            }
                            case SP_RING:
                            {
                                float d = (r - 0.82f) / 0.08f;
                                a = Mathf.Exp(-d * d) + 0.15f * Mathf.Clamp01(1f - r) * Mathf.Clamp01(r / 0.82f);
                                if (r > 1f) a = 0f;
                                break;
                            }
                            case SP_PUFF:
                            {
                                float ang = Mathf.Atan2(v, u);
                                float n = 0f;
                                for (int k = 0; k < 4; k++) n += Mathf.Sin(ang * (k + 2) + puffPhase[k]) * Mathf.Sin(r * (5f + k * 3f) + puffPhase[k + 4]) / (k + 1);
                                float edge = 0.78f + 0.12f * n;
                                a = Mathf.Clamp01((edge - r) / 0.35f);
                                a = a * a * (0.8f + 0.2f * Mathf.Sin(u * 9f + v * 7f + puffPhase[1]));
                                break;
                            }
                            case SP_DROP:
                                a = Mathf.Clamp01((0.86f - r) / 0.08f);
                                break;
                            case SP_SPARK:
                                a = Mathf.Exp(-(u * u * 3f + v * v * 60f)) * Mathf.Clamp01(1f - Mathf.Abs(u));
                                break;
                            case SP_BEAM:
                                a = (Mathf.Exp(-v * v * 45f) * 0.6f + Mathf.Exp(-v * v * 400f) * 0.4f) * Mathf.Clamp01((1f - Mathf.Abs(u)) / 0.12f);
                                break;
                        }
                        if (x == 0 || y == 0 || x == SPRITE_CELL - 1 || y == SPRITE_CELL - 1) a = 0f;
                        px[(oy + y) * w + ox + x] = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    }
                }
            }
            Texture2D t = new Texture2D(w, h, TextureFormat.R8, false, true);
            t.name = "PaintFxSprites";
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.LoadRawTextureData(px);
            t.Apply(false, true);
            return t;
        }
    }
}
