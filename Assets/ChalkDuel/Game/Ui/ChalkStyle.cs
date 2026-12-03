using System.Collections.Generic;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>
    /// 画面の見た目の道具（JS: index.html の CSS と hud.js の txt）。
    /// フォント・文字の GUIStyle・その場で作る絵（角の丸い枠、点線の丸い枠、丸、三角）を持つ。
    /// 絵は大きさ（画面のピクセル）ごとに1回だけ作って取っておく（毎コマ作らない）。
    /// </summary>
    public sealed class ChalkStyle
    {
        // Assets/ChalkDuel/Resources/Fonts/MPLUSRounded1c-Medium.ttf（M PLUS Rounded 1c、SIL Open Font License 1.1）
        private const string FontPath = "Fonts/MPLUSRounded1c-Medium";

        private static readonly string[] JpFonts =
        {
            "Hiragino Maru Gothic ProN", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic", "Meiryo", "MS Gothic", "Noto Sans CJK JP", "Noto Sans JP",
        };

        /// <summary>CSS の 1px が、ふつうの画面で何ピクセルか（見た目だけ。下の CssPx を見る）</summary>
        private const float DesktopRefHeight = 800f, MobileDpi = 160f;

        /// <summary>点線の長さとすき間（線の太さの何倍か。見た目だけ）</summary>
        private const float DashLen = 3f, DashGap = 2f;

        /// <summary>この数より多く点線の枠の絵がたまったら捨てて作り直す（画面の大きさを何度も変えたとき用）</summary>
        private const int MaxPills = 24;

        public Font Font { get; private set; }
        /// <summary>太字の文字（JS: txt の weight = 'bold'）</summary>
        public GUIStyle Bold { get; private set; }
        /// <summary>ふつうの太さの文字（JS: txt の weight = 'normal'）</summary>
        public GUIStyle Normal { get; private set; }
        /// <summary>折り返す文字（HTML の .how）。&lt;color&gt; と &lt;b&gt; が使える</summary>
        public GUIStyle Wrap { get; private set; }

        private readonly GUIContent tmp = new GUIContent();
        private readonly Dictionary<int, GUIStyle> slices = new Dictionary<int, GUIStyle>();
        private readonly Dictionary<long, Texture2D> pills = new Dictionary<long, Texture2D>();
        private Texture2D disc, tri;

        public ChalkStyle()
        {
            // 日本語が出るように、プロジェクトに入れたフォント（Resources/Fonts）を使う。
            // OS のフォントを名前で探す方法は、Unity 6.3 の Mac で「Hiragino … の Regular が見つからない」となり文字が出なかった。
            // iPhone でも同じフォントで出るように、ファイルを持っておく。見つからないときだけ OS のフォントを探す。
            Font = Resources.Load<Font>(FontPath);
            if (Font == null) Font = Font.CreateDynamicFontFromOSFont(JpFonts, 32);
            Bold = MakeLabel(FontStyle.Bold);
            Normal = MakeLabel(FontStyle.Normal);
            Wrap = MakeLabel(FontStyle.Normal);
            Wrap.wordWrap = true;
            Wrap.richText = true;
            Wrap.alignment = TextAnchor.MiddleCenter;
        }

        private GUIStyle MakeLabel(FontStyle fs)
        {
            GUIStyle st = new GUIStyle();
            st.font = Font;
            st.fontStyle = fs;
            st.normal.textColor = Color.white;
            st.wordWrap = false;
            st.richText = false;
            st.clipping = TextClipping.Overflow;
            st.padding = new RectOffset(0, 0, 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            return st;
        }

        /// <summary>
        /// CSS の 1px が画面の何ピクセルか（ブラウザの devicePixelRatio のかわり）。HUD もタッチの操作もこれを使う。
        /// - スマホ：Screen.dpi / 160（iPhone 約 460 dpi → 約 2.9）。dpi がわからないときは 1
        /// - パソコン：窓の高さ / 800（800 ピクセルの高さで Web 版と同じ大きさ。1〜3）。
        ///   NOTE: Mac の Retina では Screen.dpi が高く出るのに、窓のピクセルは小さいことがあり、dpi で決めると文字が大きすぎた（2026-12-03）
        /// </summary>
        public static float CssPx()
        {
            if (Application.isMobilePlatform)
            {
                float dpi = Screen.dpi;
                return dpi > 0f ? Mathf.Clamp(dpi / MobileDpi, 1f, 4f) : 1f;
            }
            return Mathf.Clamp(Screen.height / DesktopRefHeight, 1f, 3f);
        }

        // ================= 文字の大きさをはかる =================

        public float Width(string t, float size, bool bold)
        {
            GUIStyle st = bold ? Bold : Normal;
            st.fontSize = FontSize(size);
            tmp.text = t;
            return st.CalcSize(tmp).x;
        }

        /// <summary>折り返したときの行の数（Wrap の文字）</summary>
        public int WrapLines(string t, float size, float width)
        {
            Wrap.fontSize = FontSize(size);
            tmp.text = "あ";
            float one = Wrap.CalcHeight(tmp, 10000f);
            tmp.text = t;
            float h = Wrap.CalcHeight(tmp, width);
            return Mathf.Max(1, Mathf.RoundToInt(h / Mathf.Max(1f, one)));
        }

        public static int FontSize(float size)
        {
            return Mathf.Max(1, Mathf.RoundToInt(size));
        }

        // ================= 枠・丸・三角 =================

        /// <summary>角の丸い枠（CSS: border と border-radius）。r の外がわに太さ border の線</summary>
        public void Frame(Rect r, float radius, float border, Color c)
        {
            int rad = Mathf.Max(0, Mathf.RoundToInt(radius));
            int bw = Mathf.Max(1, Mathf.RoundToInt(border));
            DrawSlice(r, rad, bw, c);
        }

        /// <summary>角の丸い四角のぬりつぶし（CSS: background と border-radius）</summary>
        public void FillRound(Rect r, float radius, Color c)
        {
            DrawSlice(r, Mathf.Max(0, Mathf.RoundToInt(radius)), 0, c);
        }

        /// <summary>丸い端の点線の枠（CSS: border-radius: 999px; border-style: dashed）</summary>
        public void DashedPill(Rect r, float border, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            int w = Mathf.Max(4, Mathf.RoundToInt(r.width)), h = Mathf.Max(4, Mathf.RoundToInt(r.height));
            int bw = Mathf.Max(1, Mathf.RoundToInt(border));
            long key = ((long)w << 32) | ((long)h << 8) | (long)bw;
            Texture2D tex;
            if (!pills.TryGetValue(key, out tex) || tex == null)
            {
                if (pills.Count >= MaxPills) ClearPills();
                tex = MakePill(w, h, bw);
                pills[key] = tex;
            }
            Color old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTexture(new Rect(r.x, r.y, w, h), tex);
            GUI.color = old;
        }

        /// <summary>丸（ぬりつぶし）。JS: arc(...); fill()</summary>
        public void Disc(Vector2 center, float radius, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (disc == null) disc = MakeDisc(64);
            Color old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), disc);
            GUI.color = old;
        }

        /// <summary>
        /// 相手の方向の三角（JS: moveTo(16, 0) lineTo(-8, -10) lineTo(-8, 10) を ang だけ回す）。unit は CSS の 1px のピクセル数
        /// </summary>
        public void Arrow(Vector2 at, float ang, float unit, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (tri == null) tri = MakeTriangle(4);
            Matrix4x4 m = GUI.matrix;
            Color old = GUI.color;
            GUIUtility.RotateAroundPivot(ang * Mathf.Rad2Deg, at);
            GUI.color = old * c;
            GUI.DrawTexture(new Rect(at.x - 8f * unit, at.y - 10f * unit, 24f * unit, 20f * unit), tri);
            GUI.color = old;
            GUI.matrix = m;
        }

        private void DrawSlice(Rect r, int rad, int bw, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            int key = rad * 1024 + bw;
            GUIStyle st;
            if (!slices.TryGetValue(key, out st) || st.normal.background == null)
            {
                int k = Mathf.Max(rad, bw) + 1;
                st = new GUIStyle();
                st.normal.background = MakeRoundRect(k * 2 + 2, rad, bw);
                st.border = new RectOffset(k, k, k, k);
                slices[key] = st;
            }
            Color old = GUI.color;
            GUI.color = old * c;
            st.Draw(r, false, false, false, false);
            GUI.color = old;
        }

        private void ClearPills()
        {
            foreach (KeyValuePair<long, Texture2D> kv in pills)
            {
                if (kv.Value != null) Object.Destroy(kv.Value);
            }
            pills.Clear();
        }

        // ================= 絵を作る =================

        private static Texture2D NewTex(int w, int h)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        /// <summary>角の丸い四角までの距離（中が負）。p は真ん中から、hw・hh は半分の幅・高さ</summary>
        private static float RoundRectDist(float px, float py, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(px) - (hw - r), qy = Mathf.Abs(py) - (hh - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>9つに分けて引きのばす絵（四すみは丸く、まん中の 2 ピクセルを引きのばす）。bw = 0 ならぬりつぶし</summary>
        private static Texture2D MakeRoundRect(int size, int rad, int bw)
        {
            Texture2D t = NewTex(size, size);
            Color32[] px = new Color32[size * size];
            float hs = size / 2f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = RoundRectDist(x + 0.5f - hs, y + 0.5f - hs, hs, hs, rad);
                    float outer = Mathf.Clamp01(0.5f - d);
                    float a = bw > 0 ? outer - Mathf.Clamp01(0.5f - (d + bw)) : outer;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>丸い端の点線の枠。点線は枠のまわりの長さにそって数え、ちょうど割り切れる数にする</summary>
        private static Texture2D MakePill(int w, int h, int bw)
        {
            Texture2D t = NewTex(w, h);
            Color32[] px = new Color32[w * h];
            float hw = w / 2f, hh = h / 2f, r = Mathf.Min(hw, hh);
            float L = Mathf.Max(0f, w - 2f * r);
            float rm = r - bw / 2f; // 線のまん中の半径
            float per = 2f * L + 2f * Mathf.PI * rm;
            int n = Mathf.Max(4, Mathf.RoundToInt(per / (bw * (DashLen + DashGap))));
            float period = per / n, on = period * DashLen / (DashLen + DashGap);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float qx = x + 0.5f - hw, qy = y + 0.5f - hh;
                    float d = RoundRectDist(qx, qy, hw, hh, r);
                    float a = Mathf.Clamp01(0.5f - d) - Mathf.Clamp01(0.5f - (d + bw));
                    if (a > 0f)
                    {
                        // 枠のまわりの長さで、どこにいるか（上の辺 → 右の丸 → 下の辺 → 左の丸）
                        float tpos;
                        if (qx >= -L / 2f && qx <= L / 2f) tpos = qy < 0f ? qx + L / 2f : L + Mathf.PI * rm + (L / 2f - qx);
                        else if (qx > L / 2f) tpos = L + (Mathf.Atan2(qy, qx - L / 2f) + Mathf.PI / 2f) * rm;
                        else
                        {
                            float ang = Mathf.Atan2(qy, qx + L / 2f);
                            if (ang < 0f) ang += Mathf.PI * 2f;
                            tpos = 2f * L + Mathf.PI * rm + (ang - Mathf.PI / 2f) * rm;
                        }
                        float m = Mathf.Repeat(tpos, period);
                        // 点の両はしを 1 ピクセルでぼかす
                        float edge = Mathf.Min(m, on - m);
                        a *= Mathf.Clamp01(edge + 0.5f);
                    }
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        private static Texture2D MakeDisc(int size)
        {
            Texture2D t = NewTex(size, size);
            Color32[] px = new Color32[size * size];
            float c = size / 2f, r = c - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float a = Mathf.Clamp01(r + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>JS の矢印の三角（(16, 0)・(-8, -10)・(-8, 10)）を、1px を k ピクセルにして描いた絵。箱は x -8〜16、y -10〜10</summary>
        private static Texture2D MakeTriangle(int k)
        {
            int w = 24 * k, h = 20 * k;
            Texture2D t = NewTex(w, h);
            Color32[] px = new Color32[w * h];
            Vector2 a = new Vector2(16f, 0f), b = new Vector2(-8f, -10f), c = new Vector2(-8f, 10f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // 絵の y は下から。三角は上下対称なので、そのままでよい
                    Vector2 p = new Vector2(-8f + (x + 0.5f) / k, -10f + (y + 0.5f) / k);
                    float d = Mathf.Min(EdgeDist(a, b, p), Mathf.Min(EdgeDist(b, c, p), EdgeDist(c, a, p)));
                    float al = Mathf.Clamp01(d * k + 0.5f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(al * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>辺 a→b から点 p までの距離（三角の内がわが正。a・b・c は時計回り）</summary>
        private static float EdgeDist(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 e = b - a;
            float cross = e.x * (p.y - a.y) - e.y * (p.x - a.x);
            return -cross / e.magnitude;
        }
    }
}
