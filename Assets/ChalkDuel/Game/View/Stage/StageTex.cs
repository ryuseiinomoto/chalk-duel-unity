using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>床のチョークの粉・消し跡・置いたものの下のかげ（黒板の絵に焼きこむ）。位置は絵の世界の長さ（左下が 0）</summary>
    public struct Dust
    {
        public float X, Y;
        /// <summary>粉の広がり</summary>
        public float R;
        /// <summary>粉の濃さ（0 で粉なし）</summary>
        public float Amount;
        /// <summary>粉の色（チョークの色）</summary>
        public Color Color;
        /// <summary>置いたものの下のかげの半径（0 でなし）と濃さ</summary>
        public float AoR, Ao;
        /// <summary>かげを細長くする（寝かせたチョーク）。向き（ラジアン）と長さ（0 で丸）</summary>
        public float AoAngle, AoLen;
    }

    /// <summary>黒板の絵の決まり</summary>
    public sealed class SlateSpec
    {
        public int W = 1024, H = 1024;
        /// <summary>絵の世界での大きさ</summary>
        public float UnitsW = 36f, UnitsH = 36f;
        public int Seed = 1;
        /// <summary>黒板の色（sRGB）</summary>
        public Color Base;
        /// <summary>黒板消しで消した跡の数（ひとまとまりの数）</summary>
        public int SwipeGroups = 14;
        /// <summary>消した跡の濃さ</summary>
        public float SwipeStrength = 1f;
        /// <summary>全体にうすく残った粉</summary>
        public float Residue = 1f;
        public List<ChalkText> Notes = new List<ChalkText>();
        public List<Dust> Dusts = new List<Dust>();
        /// <summary>でこぼこの絵も作る</summary>
        public bool MakeNormal = true;
    }

    /// <summary>
    /// 舞台の絵をその場で作る（ダウンロードした素材は使わない）。はじめに1回だけ。
    /// 色の絵の a はなめらかさ（URP/Lit の _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A で読む）。
    /// 重い計算は行ごとに別のスレッドで並べて進める（Unity の API は呼ばない）。
    /// </summary>
    public static class StageTex
    {
        public static Texture2D ToTexture(Color32[] px, int w, int h, bool linear, bool repeat, string name, int aniso = 4)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear);
            t.name = name;
            t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = aniso;
            t.SetPixels32(px);
            t.Apply(true, true); // CPU 側の写しは捨てる（メモリを半分に）
            return t;
        }

        private static byte B(float v)
        {
            int i = (int)(v * 255f + 0.5f);
            return (byte)(i < 0 ? 0 : (i > 255 ? 255 : i));
        }

        public static Color32 C32(float r, float g, float b, float a)
        {
            return new Color32(B(r), B(g), B(b), B(a));
        }

        /// <summary>高さの絵からでこぼこの絵（接線空間の法線）を作る。strength は高さの差の強さ</summary>
        public static Color32[] Normals(float[] hgt, int w, int h, float strength, bool wrap)
        {
            var px = new Color32[w * h];
            ChalkDuel.Game.Par.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    float l = hgt[Idx(i - 1, j, w, h, wrap)], r = hgt[Idx(i + 1, j, w, h, wrap)];
                    float d = hgt[Idx(i, j - 1, w, h, wrap)], u = hgt[Idx(i, j + 1, w, h, wrap)];
                    float nx = (l - r) * strength, ny = (d - u) * strength, nz = 1f;
                    float inv = 1f / Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                    px[j * w + i] = C32(nx * inv * 0.5f + 0.5f, ny * inv * 0.5f + 0.5f, nz * inv * 0.5f + 0.5f, 1f);
                }
            });
            return px;
        }

        private static int Idx(int i, int j, int w, int h, bool wrap)
        {
            if (wrap) { i = (i + w) % w; j = (j + h) % h; }
            else { i = Mathf.Clamp(i, 0, w - 1); j = Mathf.Clamp(j, 0, h - 1); }
            return j * w + i;
        }

        // ================= 黒板 =================

        /// <summary>
        /// 黒板の絵（色＋なめらかさ、でこぼこ）。授業のあとの黒板：うすく残った粉、黒板消しの弧の跡（フェルトの筋）、
        /// うすい落書き、チョークの粉だまり、置いたものの下のかげ
        /// </summary>
        public static void Slate(SlateSpec sp, out Texture2D albedo, out Texture2D normal)
        {
            int w = sp.W, h = sp.H, n = w * h;
            float upx = sp.UnitsW / w; // 1ピクセルの長さ
            var haze = new float[n];
            var hgt = new float[n];
            var tone = new float[n];
            int seed = sp.Seed;

            // 1. 地のむらと、全体にうすく残った粉
            ChalkDuel.Game.Par.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    float x = (i + 0.5f) * upx, y = (j + 0.5f) * upx;
                    float low = Noise.Fbm(x * 0.07f, y * 0.07f, 3, seed);
                    float mid = Noise.Fbm(x * 0.55f, y * 0.55f, 3, seed + 7);
                    float fine = Noise.Hash(i, j, seed + 11) - 0.5f;
                    int k = j * w + i;
                    tone[k] = 0.07f * low + 0.035f * mid + 0.05f * fine;
                    float res = 0.07f + 0.09f * Noise.Fbm(x * 0.12f, y * 0.12f, 4, seed + 3) + 0.03f * mid;
                    haze[k] = Mathf.Clamp01(res * sp.Residue);
                    hgt[k] = mid * 0.25f + fine * 0.12f;
                }
            });

            // 2. 黒板消しの跡（弧を何本か並べたまとまり）
            var rnd = new System.Random(seed * 7 + 1);
            for (int g = 0; g < sp.SwipeGroups; g++)
            {
                float cx = R(rnd, 0f, sp.UnitsW), cy = R(rnd, 0f, sp.UnitsH);
                float rad = R(rnd, 7f, 26f);
                float dirA = R(rnd, 0f, Mathf.PI * 2f);
                int strokes = rnd.Next(2, 6);
                float len = R(rnd, 5f, 13f);
                float st = R(rnd, 0.18f, 0.42f) * sp.SwipeStrength;
                float a0 = R(rnd, 0f, Mathf.PI * 2f);
                // 弧のまん中は (cx, cy) から rad はなれたところ
                float ox = cx - Mathf.Cos(dirA) * rad, oy = cy - Mathf.Sin(dirA) * rad;
                for (int s = 0; s < strokes; s++)
                {
                    float rr = rad + s * R(rnd, 1.0f, 1.35f) + R(rnd, -0.2f, 0.2f);
                    float span = len / rr;
                    float start = dirA - span / 2f + R(rnd, -0.15f, 0.15f);
                    Swipe(haze, w, h, upx, ox, oy, rr, start, span, 1.55f, st * R(rnd, 0.7f, 1.1f), seed + g * 31 + s);
                }
                _ = a0;
            }

            // 3. 粉だまりとかげ
            var dustA = new float[n];
            var dustC = new Color[n];
            var ao = new float[n];
            for (int k = 0; k < n; k++) ao[k] = 1f;
            foreach (Dust d in sp.Dusts) StampDust(d, dustA, dustC, ao, w, h, upx, seed);

            // 4. 文字
            Color32[] text = ChalkWriter.Render(w, h, sp.Notes);

            // 5. まとめる
            Color bas = sp.Base;
            Color film = new Color(0.78f, 0.81f, 0.78f);
            var px = new Color32[n];
            ChalkDuel.Game.Par.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    int k = j * w + i;
                    float t = 1f + tone[k];
                    float r = bas.r * t, g = bas.g * t, b = bas.b * t;
                    float hz = haze[k] * 0.34f;
                    r += (film.r - r) * hz; g += (film.g - g) * hz; b += (film.b - b) * hz;
                    float da = Mathf.Clamp01(dustA[k]);
                    if (da > 0f)
                    {
                        Color dc = dustC[k];
                        r += (dc.r - r) * da; g += (dc.g - g) * da; b += (dc.b - b) * da;
                    }
                    float a = ao[k];
                    r *= a; g *= a; b *= a;
                    float tm = 0f;
                    if (text != null)
                    {
                        Color32 tc = text[k];
                        if (tc.r + tc.g + tc.b > 0)
                        {
                            float x = i * 0.6f, y = j * 0.6f;
                            float grain = Noise.Smooth(0.22f, 0.62f, Noise.Value(x, y, seed + 99) * 0.55f + Noise.Hash(i, j, seed + 5) * 0.45f);
                            grain = 0.35f + 0.65f * grain;
                            float tr = tc.r / 255f * grain, tg = tc.g / 255f * grain, tb = tc.b / 255f * grain;
                            tm = Mathf.Max(tr, Mathf.Max(tg, tb));
                            r = r * (1f - tm) + tr; g = g * (1f - tm) + tg; b = b * (1f - tm) + tb;
                        }
                    }
                    float sm = 0.40f - 0.30f * haze[k] - 0.3f * tm - 0.3f * da + tone[k] * 0.4f;
                    px[k] = C32(r, g, b, Mathf.Clamp(sm, 0.05f, 0.5f));
                    hgt[k] += tm * 0.8f + da * 1.2f + haze[k] * 0.3f;
                }
            });
            albedo = ToTexture(px, w, h, false, false, "Slate", 8);
            normal = sp.MakeNormal ? ToTexture(Normals(hgt, w, h, 0.45f, false), w, h, true, false, "SlateN", 8) : null;
        }

        private static float R(System.Random r, float a, float b)
        {
            return a + (float)r.NextDouble() * (b - a);
        }

        /// <summary>黒板消しの1回分の弧。中心 (ox, oy)、半径 rad、start から span（ラジアン）、幅 width</summary>
        private static void Swipe(float[] haze, int w, int h, float upx, float ox, float oy, float rad, float start, float span, float width, float st, int seed)
        {
            // 弧のまわりの四角（ピクセル）
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int q = 0; q <= 12; q++)
            {
                float a = start + span * q / 12f;
                float x = ox + Mathf.Cos(a) * rad, y = oy + Mathf.Sin(a) * rad;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
            int i0 = Mathf.Max(0, (int)((minX - width) / upx)), i1 = Mathf.Min(w - 1, (int)((maxX + width) / upx));
            int j0 = Mathf.Max(0, (int)((minY - width) / upx)), j1 = Mathf.Min(h - 1, (int)((maxY + width) / upx));
            if (i0 > i1 || j0 > j1) return;
            float len = span * rad, hw = width / 2f;
            ChalkDuel.Game.Par.For(j0, j1 + 1, j =>
            {
                for (int i = i0; i <= i1; i++)
                {
                    float x = (i + 0.5f) * upx - ox, y = (j + 0.5f) * upx - oy;
                    float d = Mathf.Sqrt(x * x + y * y);
                    float across = d - rad;
                    if (across < -hw || across > hw) continue;
                    float ang = Mathf.Atan2(y, x) - start;
                    ang -= Mathf.Floor(ang / (Mathf.PI * 2f)) * Mathf.PI * 2f;
                    if (ang > span) continue;
                    float along = ang * rad;
                    float edge = Noise.Smooth(hw, hw - 0.3f, Mathf.Abs(across));
                    float ends = Noise.Smooth(0f, 1.0f, along) * Noise.Smooth(len, len - 3f, along);
                    // フェルトの筋（弧にそった線）
                    float streak = 0.45f + 0.55f * Noise.Value((across + hw) * 9f, along * 0.3f, seed);
                    float c = st * edge * ends * streak;
                    int k = j * w + i;
                    haze[k] = 1f - (1f - haze[k]) * (1f - c);
                }
            });
        }

        private static void StampDust(Dust d, float[] dustA, Color[] dustC, float[] ao, int w, int h, float upx, int seed)
        {
            float ext = Mathf.Max(d.R, d.AoR + d.AoLen * 0.5f) + 0.2f;
            int i0 = Mathf.Max(0, (int)((d.X - ext) / upx)), i1 = Mathf.Min(w - 1, (int)((d.X + ext) / upx));
            int j0 = Mathf.Max(0, (int)((d.Y - ext) / upx)), j1 = Mathf.Min(h - 1, (int)((d.Y + ext) / upx));
            float ca = Mathf.Cos(d.AoAngle), sa = Mathf.Sin(d.AoAngle);
            for (int j = j0; j <= j1; j++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    float x = (i + 0.5f) * upx - d.X, y = (j + 0.5f) * upx - d.Y;
                    float r = Mathf.Sqrt(x * x + y * y);
                    int k = j * w + i;
                    if (d.Amount > 0f && r < d.R)
                    {
                        float wx = (i + 0.5f) * upx, wy = (j + 0.5f) * upx;
                        float grain = Noise.Value(wx * 7f, wy * 7f, seed + 17) * 0.6f + Noise.Hash(i, j, seed + 23) * 0.4f;
                        float fall = 1f - Noise.Smooth(d.R * 0.15f, d.R, r + Noise.Perlin(wx * 2f, wy * 2f, seed + 29) * d.R * 0.25f);
                        float a = d.Amount * fall * Noise.Smooth(0.15f, 0.75f, grain);
                        if (a > 0f)
                        {
                            float old = dustA[k];
                            float na = 1f - (1f - old) * (1f - a);
                            dustC[k] = old <= 0f ? d.Color : Color.Lerp(dustC[k], d.Color, a / Mathf.Max(na, 1e-4f));
                            dustA[k] = na;
                        }
                    }
                    if (d.Ao > 0f)
                    {
                        // 細長いかげ：向きにそった線分までの距離
                        float along = x * ca + y * sa, across = -x * sa + y * ca;
                        float hl = d.AoLen * 0.5f;
                        float ax = Mathf.Max(Mathf.Abs(along) - hl, 0f);
                        float dist = Mathf.Sqrt(ax * ax + across * across);
                        float o = 1f - d.Ao * (1f - Noise.Smooth(0f, d.AoR, dist));
                        ao[k] = Mathf.Min(ao[k], o);
                    }
                }
            }
        }

        // ================= 木の床 =================

        /// <summary>
        /// 教室の床板（ニス塗り）。tile（世界の長さ）でくり返す。板は X の向きにのびる。
        /// lo・hi は板の色のはば（sRGB）
        /// </summary>
        public static void Wood(int size, float tile, float plankW, int seed, Color lo, Color hi, float gloss, out Texture2D albedo, out Texture2D normal)
        {
            int n = size * size;
            int rows = Mathf.Max(1, Mathf.RoundToInt(tile / plankW));
            float pw = tile / rows;
            var rnd = new System.Random(seed);
            // 列ごとの板のつなぎ目（0〜tile、くり返し）
            var joints = new float[rows][];
            for (int r = 0; r < rows; r++)
            {
                int planks = rnd.NextDouble() < 0.7 ? 1 : 2; // 板は長い（たいていはくり返しの大きさと同じ長さ）
                var js = new float[planks];
                float off = (float)rnd.NextDouble() * tile, acc = 0f;
                var lens = new float[planks];
                float sum = 0f;
                for (int p = 0; p < planks; p++) { lens[p] = 0.75f + (float)rnd.NextDouble() * 0.5f; sum += lens[p]; }
                for (int p = 0; p < planks; p++)
                {
                    js[p] = (off + acc) % tile;
                    acc += lens[p] / sum * tile;
                }
                System.Array.Sort(js);
                joints[r] = js;
            }
            var px = new Color32[n];
            var hgt = new float[n];
            float upx = tile / size;
            int gp = Mathf.Max(1, Mathf.RoundToInt(tile * 0.25f)); // 木目のむらのくり返し（x）
            float gf = gp / tile;
            int fp = Mathf.Max(1, Mathf.RoundToInt(tile * 3f));
            float ff = fp / tile;
            ChalkDuel.Game.Par.For(0, size, j =>
            {
                for (int i = 0; i < size; i++)
                {
                    float x = (i + 0.5f) * upx, y = (j + 0.5f) * upx;
                    int row = Mathf.Min(rows - 1, (int)(y / pw));
                    float yl = y - row * pw;
                    float[] js = joints[row];
                    int pi = 0;
                    float distJ = float.MaxValue;
                    for (int q = 0; q < js.Length; q++)
                    {
                        if (x >= js[q]) pi = q + 1;
                        float dj = Mathf.Abs(x - js[q]);
                        dj = Mathf.Min(dj, tile - dj);
                        distJ = Mathf.Min(distJ, dj);
                    }
                    if (pi >= js.Length) pi = 0; // 右はしを越えたら、左はしの板と同じ（くり返し）
                    int id = row * 16 + pi;
                    float pt = Noise.Hash(id, 7, seed);
                    float pt2 = Noise.Hash(id, 9, seed);
                    Color c = Color.Lerp(lo, hi, pt);
                    float ox = Noise.Hash(id, 3, seed) * 50f;
                    // 木目：板にそってゆれる年輪の線
                    float warp = Noise.Fbm(x * gf + ox, yl * 1.3f + pt * 9f, 3, seed + 5, gp, 0.5f, 0);
                    float ring = 0.5f + 0.5f * Mathf.Sin((yl * (5f + pt2 * 6f) + warp * 2.2f) * Mathf.PI * 2f);
                    ring = ring * ring * ring;
                    float fib = Noise.Value(x * ff + ox, yl * 70f, seed + 8, fp, 0);
                    float big = Noise.Fbm(x * gf * 2f + ox, y * gf * 2f, 2, seed + 13, gp * 2, 0.5f, gp * 2);
                    float shade = (1f - 0.16f * ring) * (0.93f + 0.07f * fib) * (1f + 0.06f * big);
                    float r = c.r * shade, g = c.g * shade, b = c.b * shade;
                    // 板のすきま（溝）
                    float de = Mathf.Min(yl, pw - yl);
                    float seam = Mathf.Min(de, distJ);
                    float groove = Noise.Smooth(0.035f, 0.0f, seam);
                    float bevel = Noise.Smooth(0.09f, 0.0f, seam);
                    float dark = 1f - 0.6f * groove - 0.12f * bevel;
                    r *= dark; g *= dark; b *= dark;
                    // すれた跡（つやが落ちて、少し白っぽい）
                    float wear = Noise.Smooth(0.1f, 0.6f, Noise.Fbm(x * gf * 2f + 3f, y * gf, 3, seed + 21, gp * 2, 0.5f, gp));
                    r += (0.75f - r) * wear * 0.10f; g += (0.62f - g) * wear * 0.10f; b += (0.48f - b) * wear * 0.10f;
                    float sm = gloss - 0.22f * wear - 0.35f * groove + 0.04f * fib;
                    int k = j * size + i;
                    px[k] = C32(r, g, b, Mathf.Clamp(sm, 0.05f, 0.9f));
                    hgt[k] = -1.2f * groove - 0.4f * bevel + 0.08f * ring + 0.05f * fib;
                }
            });
            albedo = ToTexture(px, size, size, false, true, "Wood", 8);
            normal = ToTexture(Normals(hgt, size, size, 1.6f, true), size, size, true, true, "WoodN", 8);
        }

        // ================= しっくいの壁・チョーク・線 =================

        /// <summary>しっくい（白い壁）。くり返す。白に近い色で、色は材質の色でかける</summary>
        public static void Plaster(int size, int seed, out Texture2D albedo, out Texture2D normal)
        {
            int n = size * size;
            var px = new Color32[n];
            var hgt = new float[n];
            int p = 4;
            ChalkDuel.Game.Par.For(0, size, j =>
            {
                for (int i = 0; i < size; i++)
                {
                    float x = i / (float)size * p, y = j / (float)size * p;
                    float low = Noise.Fbm(x, y, 4, seed, p);
                    float fine = Noise.Fbm(x * 8f, y * 8f, 2, seed + 3, p * 8);
                    float v = 0.95f + 0.035f * low + 0.015f * fine;
                    int k = j * size + i;
                    px[k] = C32(v, v * 0.995f, v * 0.985f, 0.18f + 0.05f * low);
                    hgt[k] = fine * 0.25f + low * 0.2f;
                }
            });
            albedo = ToTexture(px, size, size, false, true, "Plaster", 4);
            normal = ToTexture(Normals(hgt, size, size, 0.8f, true), size, size, true, true, "PlasterN", 4);
        }

        /// <summary>チョークの棒の表面（粉っぽいざらざら）。白、色は材質の色でかける</summary>
        public static void Chalk(int size, int seed, out Texture2D albedo, out Texture2D normal)
        {
            int n = size * size;
            var px = new Color32[n];
            var hgt = new float[n];
            int p = 8;
            ChalkDuel.Game.Par.For(0, size, j =>
            {
                for (int i = 0; i < size; i++)
                {
                    float x = i / (float)size * p, y = j / (float)size * p;
                    float a = Noise.Fbm(x, y, 3, seed, p);
                    float pit = Noise.Smooth(0.72f, 0.9f, Noise.Value(x * 3f, y * 3f, seed + 5, p * 3));
                    float v = 0.93f + 0.05f * a - 0.08f * pit;
                    int k = j * size + i;
                    px[k] = C32(v, v, v, 0.06f);
                    hgt[k] = a * 0.5f - pit * 1.2f;
                }
            });
            albedo = ToTexture(px, size, size, false, true, "Chalk", 2);
            normal = ToTexture(Normals(hgt, size, size, 2.5f, true), size, size, true, true, "ChalkN", 2);
        }

        /// <summary>
        /// チョークで引いた線（帯）の絵。u は線にそってくり返し、v は線の幅（0〜1）。
        /// a は「粉がのっているか」（線のふちはかすれる）
        /// </summary>
        public static Texture2D Stroke(int w, int h, int seed)
        {
            var px = new Color32[w * h];
            int p = 6;
            ChalkDuel.Game.Par.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    float u = i / (float)w, v = (j + 0.5f) / h;
                    float press = 0.75f + 0.25f * Noise.Fbm(u * p, 0.5f, 2, seed, p);
                    float across = Mathf.Abs(v - 0.5f) * 2f; // 0 まん中 〜 1 ふち
                    float band = Noise.Smooth(1.0f, 0.45f, across + Noise.Perlin(u * p * 8f, v * 3f, seed + 2, p * 8, 0) * 0.25f);
                    float grain = Noise.Value(u * w * 0.5f, v * h * 0.5f, seed + 4, w / 2, 0) * 0.6f + Noise.Hash(i, j, seed + 6) * 0.4f;
                    // 線のすじ（チョークの先のでこぼこが引いた向きの筋になる）
                    float streak = Noise.Value(u * 3f, v * h * 0.7f, seed + 8, 3, 0);
                    float cov = band * press;
                    float a = Noise.Smooth(0.25f, 0.6f, cov * (0.55f + 0.45f * grain) * (0.75f + 0.35f * streak) * 1.25f);
                    float c = 0.9f + 0.1f * grain;
                    px[j * w + i] = C32(c, c, c * 0.97f, a);
                }
            });
            Texture2D t = ToTexture(px, w, h, false, false, "Stroke", 8);
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>
        /// 窓の外（空と遠くの木）。u は横、v は上。光る色として使う（明るさは材質の色でかける）
        /// </summary>
        public static Texture2D Sky(int w, int h, int seed)
        {
            var px = new Color32[w * h];
            Color top = new Color(0.50f, 0.68f, 0.92f), hor = new Color(0.98f, 0.93f, 0.82f);
            Color tree = new Color(0.20f, 0.27f, 0.17f), treeLit = new Color(0.42f, 0.48f, 0.26f);
            ChalkDuel.Game.Par.For(0, h, j =>
            {
                for (int i = 0; i < w; i++)
                {
                    float u = i / (float)w, v = j / (float)h;
                    float sv = Mathf.Clamp01((v - 0.22f) / 0.78f);
                    Color c = Color.Lerp(hor, top, Mathf.Pow(sv, 0.7f));
                    // 雲
                    float cl = Noise.Smooth(0.1f, 0.55f, Noise.Fbm(u * 6f, v * 14f, 4, seed + 3));
                    c = Color.Lerp(c, new Color(1f, 0.98f, 0.95f), cl * 0.55f * Noise.Smooth(0.25f, 0.5f, v));
                    // 遠くの木（上のふちがもこもこ）
                    float edge = 0.20f + 0.07f * Noise.Fbm(u * 18f, 0.3f, 4, seed + 7) + 0.03f * Mathf.Sin(u * 40f);
                    if (v < edge)
                    {
                        float lit = Noise.Smooth(-0.2f, 0.6f, Noise.Fbm(u * 60f, v * 40f, 3, seed + 9));
                        Color tc = Color.Lerp(tree, treeLit, lit * Noise.Smooth(edge - 0.12f, edge, v));
                        float soft = Noise.Smooth(edge, edge - 0.01f, v);
                        c = Color.Lerp(c, tc, soft);
                    }
                    px[j * w + i] = C32(c.r, c.g, c.b, 1f);
                }
            });
            return ToTexture(px, w, h, false, false, "Sky", 1);
        }

        /// <summary>光の筋の絵（まん中が明るく、ふちと先がうすい）。u は幅、v は光の向き</summary>
        public static Texture2D Shaft(int w, int h)
        {
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
            {
                for (int i = 0; i < w; i++)
                {
                    float u = (i + 0.5f) / w, v = (j + 0.5f) / h;
                    float across = Noise.Smooth(0f, 0.35f, u) * Noise.Smooth(1f, 0.65f, u);
                    float along = Noise.Smooth(0f, 0.15f, v) * Noise.Smooth(1f, 0.5f, v);
                    float dust = 0.8f + 0.2f * Noise.Value(u * 6f, v * 30f, 5);
                    px[j * w + i] = C32(1f, 1f, 1f, across * along * dust);
                }
            }
            return ToTexture(px, w, h, false, false, "Shaft", 1);
        }
    }
}
