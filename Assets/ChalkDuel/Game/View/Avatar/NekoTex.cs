using UnityEngine;

namespace ChalkDuel.Game.View.Avatar
{
    /// <summary>
    /// 小さな絵描き（Web 版の canvas 2D の代わり）。座標は canvas と同じ（左上が 0、y は下へ）。
    /// translate・scale・rotate と、凸の多角形・四角・円を、すみを少しなめらかにして塗る。
    /// ToTexture で Unity の絵にする（行を上下逆にするので、three の CanvasTexture（flipY）と同じ uv になる）。
    /// </summary>
    internal sealed class Canvas2D
    {
        public readonly int W, H;
        private readonly Color32[] px;
        // いまの変換（x' = a x + c y + e, y' = b x + d y + f）
        private float a = 1f, b, c, d = 1f, e, f;
        private readonly float[] stack = new float[6 * 8];
        private int depth;
        private readonly Vector2[] tmp = new Vector2[64];

        public Color32 Fill = new Color32(0, 0, 0, 255);

        public Canvas2D(int w, int h)
        {
            W = w;
            H = h;
            px = new Color32[w * h];
        }

        public void Save()
        {
            int o = depth * 6;
            stack[o] = a; stack[o + 1] = b; stack[o + 2] = c; stack[o + 3] = d; stack[o + 4] = e; stack[o + 5] = f;
            depth++;
        }

        public void Restore()
        {
            depth--;
            int o = depth * 6;
            a = stack[o]; b = stack[o + 1]; c = stack[o + 2]; d = stack[o + 3]; e = stack[o + 4]; f = stack[o + 5];
        }

        public void Translate(float x, float y)
        {
            e += a * x + c * y;
            f += b * x + d * y;
        }

        public void Scale(float sx, float sy)
        {
            a *= sx; b *= sx;
            c *= sy; d *= sy;
        }

        public void Rotate(float ang)
        {
            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            float na = a * cs + c * sn, nb = b * cs + d * sn;
            float nc = -a * sn + c * cs, nd = -b * sn + d * cs;
            a = na; b = nb; c = nc; d = nd;
        }

        private Vector2 Tf(float x, float y)
        {
            return new Vector2(a * x + c * y + e, b * x + d * y + f);
        }

        /// <summary>四角を塗る（変換なし。canvas の fillRect と同じく、変換は使わない前提で使う）</summary>
        public void FillRect(float x, float y, float w, float h)
        {
            Vector2 p0 = Tf(x, y), p1 = Tf(x + w, y), p2 = Tf(x + w, y + h), p3 = Tf(x, y + h);
            tmp[0] = p0; tmp[1] = p1; tmp[2] = p2; tmp[3] = p3;
            FillConvexRaw(4);
        }

        /// <summary>凸の多角形（いまの変換をかける）</summary>
        public void FillPoly(Vector2[] pts, int n)
        {
            for (int i = 0; i < n; i++) tmp[i] = Tf(pts[i].x, pts[i].y);
            FillConvexRaw(n);
        }

        public void FillCircle(float cx, float cy, float r)
        {
            const int N = 40;
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)N * Mathf.PI * 2f;
                tmp[i] = Tf(cx + Mathf.Cos(t) * r, cy + Mathf.Sin(t) * r);
            }
            FillConvexRaw(N);
        }

        /// <summary>太さ w の線（両はしは四角）</summary>
        public void Line(Vector2 p, Vector2 q, float w)
        {
            Vector2 dir = (q - p).normalized;
            Vector2 nrm = new Vector2(-dir.y, dir.x) * (w * 0.5f);
            tmp[0] = Tf(p.x + nrm.x, p.y + nrm.y);
            tmp[1] = Tf(q.x + nrm.x, q.y + nrm.y);
            tmp[2] = Tf(q.x - nrm.x, q.y - nrm.y);
            tmp[3] = Tf(p.x - nrm.x, p.y - nrm.y);
            FillConvexRaw(4);
        }

        // 画面の座標の凸の多角形を塗る（1 ピクセルを 4 点で調べて、すみをなめらかに）
        private void FillConvexRaw(int n)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 p = tmp[i], q = tmp[(i + 1) % n];
                area += p.x * q.y - q.x * p.y;
                if (p.x < minX) minX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.x > maxX) maxX = p.x;
                if (p.y > maxY) maxY = p.y;
            }
            float sgn = area >= 0f ? 1f : -1f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(maxX));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(maxY));
            Color32 col = Fill;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int hit = 0;
                    for (int s = 0; s < 4; s++)
                    {
                        float sx = x + ((s & 1) == 0 ? 0.25f : 0.75f);
                        float sy = y + ((s & 2) == 0 ? 0.25f : 0.75f);
                        bool inside = true;
                        for (int i = 0; i < n; i++)
                        {
                            Vector2 p = tmp[i], q = tmp[(i + 1) % n];
                            if (((q.x - p.x) * (sy - p.y) - (q.y - p.y) * (sx - p.x)) * sgn < 0f) { inside = false; break; }
                        }
                        if (inside) hit++;
                    }
                    if (hit == 0) continue;
                    int k = (H - 1 - y) * W + x; // 行を上下逆に（Unity の絵は下の行から）
                    if (hit == 4) px[k] = col;
                    else
                    {
                        float t = hit * 0.25f;
                        Color32 o = px[k];
                        px[k] = new Color32((byte)(o.r + (col.r - o.r) * t), (byte)(o.g + (col.g - o.g) * t), (byte)(o.b + (col.b - o.b) * t), 255);
                    }
                }
            }
        }

        public Texture2D ToTexture(string name, bool repeatU)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = name };
            t.SetPixels32(px);
            t.wrapModeU = repeatU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.wrapModeV = TextureWrapMode.Clamp;
            t.anisoLevel = 4;
            t.Apply(true, true); // CPU の写しは捨てる（メモリを減らす）
            return t;
        }
    }

    /// <summary>色の計算（Web 版の three.js の Color と同じく、まぜるのはリニアの値で）</summary>
    internal static class NekoColor
    {
        public static Color Hex(uint hex)
        {
            return new Color(((hex >> 16) & 0xff) / 255f, ((hex >> 8) & 0xff) / 255f, (hex & 0xff) / 255f, 1f);
        }

        /// <summary>outfit.js の lighten：リニアの値で白へ k だけ寄せる</summary>
        public static Color Lighten(Color c, float k) { return Color.Lerp(c.linear, Color.white, k).gamma; }

        /// <summary>outfit.js の darken：リニアの値で黒へ k だけ寄せる</summary>
        public static Color Darken(Color c, float k) { return Color.Lerp(c.linear, Color.black, k).gamma; }

        public static Color32 C32(Color c)
        {
            return new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), 255);
        }
    }

    /// <summary>パーカーの絵（outfit.js の emblem・stud・cloth・rib・torsoTexture・sleeveTexture）</summary>
    internal static class NekoTex
    {
        private static readonly Vector2[] quad = new Vector2[4];

        /// <summary>しるし：短剣の星。4本の刃（下が長い）、その間の短いとげ、まんなかの輪。ky でたてにのばす（絵が正方形でない面でまっすぐ見えるように）</summary>
        private static void Emblem(Canvas2D g, float cx, float cy, float s, Color32 col, Color32 bas, float ky)
        {
            g.Save();
            g.Translate(cx, cy);
            g.Scale(1f, ky);
            g.Fill = col;
            Blade(g, 0f, s * 0.95f, s * 0.17f);
            Blade(g, Mathf.PI, s * 1.7f, s * 0.17f);
            Blade(g, Mathf.PI / 2f, s * 0.8f, s * 0.15f);
            Blade(g, -Mathf.PI / 2f, s * 0.8f, s * 0.15f);
            foreach (float k in new[] { 0.25f, 0.75f, 1.25f, 1.75f }) Blade(g, k * Mathf.PI, s * 0.42f, s * 0.07f);
            g.FillCircle(0f, 0f, s * 0.27f);
            g.Fill = bas;
            g.FillCircle(0f, 0f, s * 0.15f);
            g.Restore();
        }

        private static void Blade(Canvas2D g, float ang, float len, float w)
        {
            g.Save();
            g.Rotate(ang);
            quad[0] = new Vector2(0f, 0f);
            quad[1] = new Vector2(w, -len * 0.3f);
            quad[2] = new Vector2(0f, -len);
            quad[3] = new Vector2(-w, -len * 0.3f);
            // 凸でない（矢じりの形）ので、2つの三角に分けて塗る
            var t1 = new[] { quad[0], quad[1], quad[2] };
            var t2 = new[] { quad[0], quad[2], quad[3] };
            g.FillPoly(t1, 3);
            g.FillPoly(t2, 3);
            g.Restore();
        }

        private static void Stud(Canvas2D g, float x, float y, float r, Color32 col, float ky)
        {
            g.Save();
            g.Translate(x, y);
            g.Scale(1f, ky);
            g.Fill = col;
            quad[0] = new Vector2(0f, -r);
            quad[1] = new Vector2(r, 0f);
            quad[2] = new Vector2(0f, r);
            quad[3] = new Vector2(-r, 0f);
            g.FillPoly(quad, 4);
            g.Restore();
        }

        private static void Cloth(Canvas2D g, int w, int h, Color bas)
        {
            g.Fill = NekoColor.C32(bas);
            g.FillRect(0, 0, w, h);
            // 少しだけ織り目（広い面がのっぺりしないように）。Web 版と同じ乱数
            uint s = 99173;
            g.Fill = NekoColor.C32(NekoColor.Lighten(bas, 0.07f));
            int n = w * h / 90;
            for (int i = 0; i < n; i++)
            {
                s = s * 1664525u + 1013904223u;
                float rx = s / 4294967296f * w;
                s = s * 1664525u + 1013904223u;
                float ry = s / 4294967296f * h;
                g.FillRect(rx, ry, 1.5f, 1.5f);
            }
        }

        private static void Rib(Canvas2D g, float x, float y, float w, float h, Color bas)
        {
            g.Fill = NekoColor.C32(NekoColor.Darken(bas, 0.18f));
            g.FillRect(x, y, w, h);
            g.Fill = NekoColor.C32(NekoColor.Lighten(bas, 0.1f));
            for (float i = 0; i < w; i += 7f) g.FillRect(x + i, y, 2.5f, h);
        }

        /// <summary>胴：前は胸のしるしとおなかのポケット、背中（つなぎ目をまたいで）は大きなしるしと鋲の輪</summary>
        public static Texture2D Torso(Color bas, Color mark, float ky)
        {
            const int W = 1024, H = 1024;
            var g = new Canvas2D(W, H);
            Color32 mk = NekoColor.C32(mark), bs = NekoColor.C32(bas);
            Cloth(g, W, H, bas);
            Rib(g, 0, H * 0.93f, W, H * 0.07f, bas);
            Emblem(g, W * 0.5f, H * 0.33f, 40f, mk, bs, ky);
            g.Fill = NekoColor.C32(NekoColor.Lighten(bas, 0.22f));
            var pocket = new[]
            {
                new Vector2(W * 0.5f - 86, H * 0.64f), new Vector2(W * 0.5f + 86, H * 0.64f), new Vector2(W * 0.5f + 118, H * 0.76f),
                new Vector2(W * 0.5f + 118, H * 0.9f), new Vector2(W * 0.5f - 118, H * 0.9f), new Vector2(W * 0.5f - 118, H * 0.76f),
            };
            for (int i = 0; i < pocket.Length; i++) g.Line(pocket[i], pocket[(i + 1) % pocket.Length], 3f);
            foreach (float x in new[] { 0f, W })
            {
                Emblem(g, x, H * 0.4f, 78f, mk, bs, ky);
                for (int i = 0; i < 16; i++)
                {
                    float a = i / 16f * Mathf.PI * 2f;
                    Stud(g, x + Mathf.Cos(a) * 150f, H * 0.43f + Mathf.Sin(a) * 150f * ky, 7f, mk, ky);
                }
            }
            return g.ToTexture("NekoHoodieTorso", true);
        }

        /// <summary>そで：しるしを両側に（どちらかがいつも外を向く）と鋲</summary>
        public static Texture2D Sleeve(Color bas, Color mark, float ky)
        {
            const int W = 256, H = 512;
            var g = new Canvas2D(W, H);
            Color32 mk = NekoColor.C32(mark), bs = NekoColor.C32(bas);
            Cloth(g, W, H, bas);
            foreach (float x in new[] { W * 0.25f, W * 0.75f })
                foreach (float y in new[] { 0.3f, 0.7f })
                    Emblem(g, x, H * y, 15f, mk, bs, ky);
            foreach (float x in new[] { 0f, W * 0.5f, W })
                foreach (float y in new[] { 0.1f, 0.5f, 0.9f })
                    Stud(g, x, H * y, 4.5f, mk, ky);
            return g.ToTexture("NekoHoodieSleeve", true);
        }

        /// <summary>
        /// 絵を別の色に塗りかえる（avatar.js の recolor）。元の明るい・暗いはそのまま、新しい色の濃淡にする。
        /// モデルの絵は CPU から読めないので、GPU で写してから読む。Web 版と同じく、色の値は three.js の Color の値（リニア）を
        /// そのまま 0〜255 にしている（Web 版の見た目に合わせるため）。
        /// </summary>
        public static Texture2D Recolor(Texture src, Color hex, float dark)
        {
            if (src == null || src.width == 0) return null;
            float k = Mathf.Min(1f, 512f / Mathf.Max(src.width, src.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            read.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] p = read.GetPixels32();
            Object.Destroy(read);

            float lo = 255f, hi = 0f;
            for (int i = 0; i < p.Length; i++)
            {
                if (p[i].a < 8) continue;
                float l = 0.299f * p[i].r + 0.587f * p[i].g + 0.114f * p[i].b;
                if (l < lo) lo = l;
                if (l > hi) hi = l;
            }
            float span = Mathf.Max(110f, hi - lo);
            Color lin = hex.linear;
            float ar = lin.r * 255f, ag = lin.g * 255f, ab = lin.b * 255f;
            for (int i = 0; i < p.Length; i++)
            {
                float l = Mathf.Clamp01(1f - (hi - (0.299f * p[i].r + 0.587f * p[i].g + 0.114f * p[i].b)) / span);
                p[i].r = Shade(ar, dark, l);
                p[i].g = Shade(ag, dark, l);
                p[i].b = Shade(ab, dark, l);
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = src.name + "_recolor" };
            t.SetPixels32(p);
            t.wrapMode = src.wrapMode;
            t.anisoLevel = 2;
            t.Apply(true, true);
            return t;
        }

        private static byte Shade(float A, float dark, float l)
        {
            float light = A + (255f - A) * 0.16f;
            return (byte)Mathf.Clamp(Mathf.RoundToInt(A * dark + (light - A * dark) * l), 0, 255);
        }

        /// <summary>1色の小さな絵（色は材質の色で決めるので白）</summary>
        public static Texture2D White()
        {
            if (white == null)
            {
                white = new Texture2D(4, 4, TextureFormat.RGBA32, false, false) { name = "NekoWhite" };
                var c = new Color32[16];
                for (int i = 0; i < 16; i++) c[i] = new Color32(255, 255, 255, 255);
                white.SetPixels32(c);
                white.Apply(false, true);
            }
            return white;
        }

        private static Texture2D white;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { white = null; }
    }
}
