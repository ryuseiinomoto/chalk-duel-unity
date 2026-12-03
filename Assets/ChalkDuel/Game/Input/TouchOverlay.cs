using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.View;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// タッチの操作の絵（JS: hud.js の drawTouch）と、指の読み取りの準備（EnhancedTouch を有効にする）。
    /// Bootstrap が GameRoot と同じ物に付ける。GameGui より上に描く（GUI.depth を小さくする）。
    /// 描くのはタッチで遊んでいて（InputReader.TouchUI）、試合中で止めていないときだけ（JS: if (touchUI) drawTouch(s)。メニューは HTML なので上にかぶさる）。
    /// 丸は canvas の arc のかわりに、半径ごとに作ったふちのぼけた輪・円の絵を使う（はじめて使う大きさのときだけ作る）。
    /// </summary>
    public sealed class TouchOverlay : MonoBehaviour
    {
        // 見た目の数値（JS: drawTouch）
        private const float ALPHA = 0.6f;          // u.globalAlpha = 0.6
        private const float LINE_W = 3f;           // u.lineWidth = 3（CSS ピクセル）
        private const float CHARGE_FILL_A = 0.5f;  // rgba(255,227,107,0.5)
        private const int MaxCachedTex = 24;

        private GameRoot root;
        private GUIStyle label;
        private Color cChalk, cP1, cDim, cCharge;
        private readonly Dictionary<int, Texture2D> circles = new Dictionary<int, Texture2D>();

        private void Awake()
        {
            EnhancedTouchSupport.Enable();
            InputReader.InitTouchUI();
            cChalk = Prim.Hex(ViewConfig.C_CHALK);
            cP1 = Prim.Hex(ViewConfig.C_P1);
            cDim = Prim.Hex(ViewConfig.C_CHALK, ViewConfig.DIM_ALPHA);
            cCharge = Prim.Hex(ViewConfig.C_P1, CHARGE_FILL_A);
        }

        private void OnDestroy()
        {
            EnhancedTouchSupport.Disable();
            foreach (KeyValuePair<int, Texture2D> kv in circles) Destroy(kv.Value);
            circles.Clear();
        }

        private void Update()
        {
            // タイトルなど試合の外でも、指でふれたらタッチの表示にする（JS: pointerdown の touchUI = true）
            if (!InputReader.TouchUI && EnhancedTouchSupport.enabled && ETouch.activeTouches.Count > 0) InputReader.MarkTouchUsed();
        }

        private void OnGUI()
        {
            GUI.depth = -10; // GameGui（GameRoot の OnGUI、depth 0）より上
            if (Event.current.type != EventType.Repaint) return;
            if (!InputReader.TouchUI) return;
            if (root == null) root = GetComponent<GameRoot>();
            if (root == null || root.State != AppState.Play || root.Paused || root.Match == null || root.Reader == null) return;
            EnsureStyle();
            Draw(root.Reader, root.Match);
        }

        private void EnsureStyle()
        {
            if (label != null) return;
            Font font = Resources.Load<Font>("Fonts/MPLUSRounded1c-Medium"); // GameGui と同じフォント
            label = new GUIStyle(GUI.skin.label);
            if (font != null) label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.normal.textColor = Color.white;
            label.wordWrap = false;
            label.clipping = TextClipping.Overflow;
            label.padding = new RectOffset(0, 0, 0, 0);
            label.margin = new RectOffset(0, 0, 0, 0);
        }

        /// <summary>タッチの操作の絵（docs/thumb-pad-design.md）。ジャンプのボタン・スティック・技パッドの指の跡</summary>
        private void Draw(InputReader rd, Sim sim)
        {
            float sw = Screen.width, sh = Screen.height;
            float k = TouchLayout.CssPx;
            // drawUI の s（CSS ピクセルで計算して、画面のピクセルにもどす）
            float cw = sw / k, ch = sh / k;
            float s = Mathf.Clamp(Mathf.Min(cw, ch * ViewConfig.HUD_ASPECT) / ViewConfig.HUD_BASE, ViewConfig.HUD_MIN, ViewConfig.HUD_MAX) * k;
            float lw = LINE_W * k;

            bool buttons = PadSettings.Mode == ControlMode.Button;
            // ボタン（ジェスチャーはジャンプだけ。ボタン操作は 攻撃・ジャンプ・ダッシュ・ため）
            for (int i = 0; i < TouchLayout.ButtonCount; i++)
            {
                Vector2 c;
                float r;
                TouchLayout.Button(i, sw, sh, out c, out r);
                bool held = (i == TouchLayout.Charge && rd.ChargeButtonHeld) || (i == TouchLayout.Attack && buttons && rd.PadPhase != PadPhase.Idle);
                if (held) Disc(c, r, A(i == TouchLayout.Charge ? cCharge : cDim, ALPHA)); // 押している間（ためは黄色）
                Ring(c, r, lw, A(cChalk, ALPHA));
                Txt(TouchLayout.Labels[i], c.x, c.y, Mathf.Max(11f * k, r * 0.42f), A(cChalk, ALPHA), TextAnchor.MiddleCenter);
            }

            // スティック
            if (rd.JoyActive)
            {
                float r0 = TouchLayout.StickRadius(sw, sh);
                Vector2 o = rd.JoyOrigin, d = rd.JoyPos - o;
                float m = d.magnitude, kk = m > r0 ? r0 / m : 1f;
                Ring(o, r0, lw, A(cChalk, ALPHA));
                Disc(o + d * kk, r0 * TouchLayout.STICK_KNOB, A(cChalk, ALPHA));
            }
            else
            {
                Txt("ここで移動（はじくとダッシュ）", sw * 0.18f, sh * 0.78f, 14f * s, A(cDim, ALPHA), TextAnchor.MiddleCenter);
            }

            // ボタン操作の案内（描いていないとき）。ボタンより上の、右側のまん中あたり
            if (buttons)
            {
                if (!rd.StrokeActive && rd.PadTrail.Count == 0)
                {
                    float x = sw * (TouchLayout.STICK_ZONE + 1f) * 0.5f;
                    float size = Mathf.Max(10f * k, 12f * s);
                    Color hc = A(cDim, ALPHA);
                    bool ok = sim.P1.Ki >= Rules.SKILL_COST;
                    Txt("右側をなぞると気の技：まっすぐ・まる・ジグザグ", x, sh * 0.30f, size, hc, TextAnchor.MiddleCenter);
                    Txt(ok ? "（今出せる！）" : "（気が半分いる。「ため」を押したままでたまる）", x, sh * 0.30f + size * 1.7f, size, ok ? A(cP1, ALPHA) : hc, TextAnchor.MiddleCenter);
                }
                DrawTrail(rd.PadTrail, k);
                return;
            }

            // 技パッドの案内（指を置いていないとき）
            if (rd.PadPhase == PadPhase.Idle && rd.PadTrail.Count == 0 && !rd.StrokeActive)
            {
                float x = sw * (TouchLayout.STICK_ZONE + 1f) * 0.5f;
                float size = Mathf.Max(10f * k, 12f * s);
                Color hc = A(cDim, ALPHA);
                Txt("タップ＝弱　なでる＝強　はじく＝スマッシュ", x, sh * 0.52f, size, hc, TextAnchor.MiddleCenter);
                Txt(sim.P1.Ki >= Rules.SKILL_COST ? "長押し＝ため　長押しして描く＝技（まる・ジグザグはなぞるだけでも）" : "長押し＝ため（描く技は気が半分いる）", x, sh * 0.52f + size * 1.7f, size, hc, TextAnchor.MiddleCenter);
            }

            // 長押しのため中
            if (rd.PadCharging && rd.PadTrail.Count > 0)
            {
                Vector3 last = rd.PadTrail[rd.PadTrail.Count - 1];
                float pr = 26f * k * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 12f));
                Disc(new Vector2(last.x, last.y), pr, A(cCharge, ALPHA));
            }

            // 指の跡（すぐ消える）
            DrawTrail(rd.PadTrail, k);
        }

        /// <summary>技パッドの指の跡。古いところほどうすく細い</summary>
        private void DrawTrail(List<Vector3> trail, float k)
        {
            int n = trail.Count;
            if (n == 0) return;
            float now = Time.unscaledTime;
            float w0 = 5f * k;
            Matrix4x4 keep = GUI.matrix;
            for (int i = 1; i < n; i++)
            {
                Vector3 a = trail[i - 1], b = trail[i];
                float life = 1f - Mathf.Clamp01((now - b.z) / InputReader.TrailLife);
                if (life <= 0f) continue;
                Vector2 pa = new Vector2(a.x, a.y), pb = new Vector2(b.x, b.y);
                Vector2 d = pb - pa;
                float len = d.magnitude;
                if (len < 0.5f) continue;
                float w = Mathf.Max(1f, w0 * (0.4f + 0.6f * life));
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                GUI.matrix = keep;
                GUIUtility.RotateAroundPivot(ang, pa);
                Fill(new Rect(pa.x, pa.y - w / 2f, len + w * 0.5f, w), A(cChalk, 0.45f * life));
            }
            GUI.matrix = keep;
            Vector3 last = trail[n - 1];
            float ll = 1f - Mathf.Clamp01((now - last.z) / InputReader.TrailLife);
            if (ll > 0f) Disc(new Vector2(last.x, last.y), 6f * k, A(cChalk, 0.5f * ll));
        }

        private static Color A(Color c, float a)
        {
            c.a *= a;
            return c;
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>文字（JS: txt。y は文字のまん中）</summary>
        private void Txt(string t, float x, float y, float size, Color c, TextAnchor align)
        {
            label.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            label.alignment = align;
            float h = size * 1.6f, w = 4000f;
            Rect r;
            if (align == TextAnchor.MiddleRight) r = new Rect(x - w, y - h / 2f, w, h);
            else if (align == TextAnchor.MiddleLeft) r = new Rect(x, y - h / 2f, w, h);
            else r = new Rect(x - w / 2f, y - h / 2f, w, h);
            Color old = GUI.color;
            GUI.color = c;
            GUI.Label(r, t, label);
            GUI.color = old;
        }

        /// <summary>輪（JS: arc + stroke）。width はふちの太さ</summary>
        private void Ring(Vector2 c, float r, float width, Color col)
        {
            DrawCircle(c, r, Mathf.Max(1f, width), col);
        }

        /// <summary>ぬった円（JS: arc + fill）</summary>
        private void Disc(Vector2 c, float r, Color col)
        {
            DrawCircle(c, r, 0f, col);
        }

        private void DrawCircle(Vector2 c, float r, float width, Color col)
        {
            int ri = Mathf.Max(1, Mathf.RoundToInt(r)), wi = Mathf.RoundToInt(width * 2f); // 太さは 0.5 ピクセルきざみ
            int key = ri * 1024 + wi;
            Texture2D tex;
            if (!circles.TryGetValue(key, out tex))
            {
                if (circles.Count >= MaxCachedTex)
                {
                    // 画面の大きさが変わって使わなくなった絵を捨てる
                    foreach (KeyValuePair<int, Texture2D> kv in circles) Destroy(kv.Value);
                    circles.Clear();
                }
                tex = MakeCircle(ri, wi * 0.5f);
                circles[key] = tex;
            }
            Color old = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - tex.width / 2f, c.y - tex.height / 2f, tex.width, tex.height), tex);
            GUI.color = old;
        }

        /// <summary>白い輪（width > 0）か円（width = 0）の絵。ふちは 1 ピクセルでぼかす</summary>
        private static Texture2D MakeCircle(int r, float width)
        {
            float outer = r + width / 2f;
            int size = Mathf.CeilToInt(outer * 2f) + 4;
            float half = size / 2f;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = width > 0f ? Mathf.Clamp01(width / 2f - Mathf.Abs(d - r) + 0.5f) : Mathf.Clamp01(r - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }
    }
}
