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
        private const float ZONE_LINE_W = 1.5f;    // 描くエリアの線の太さ
        private const float DASH = 6f, GAP = 8f;   // setLineDash([6, 8])
        private const float ZONE_A_DRAWING = 0.2f, ZONE_A_READY = 0.55f, ZONE_A_NOT = 0.3f;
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

        /// <summary>JS: drawTouch</summary>
        private void Draw(InputReader rd, Sim sim)
        {
            float sw = Screen.width, sh = Screen.height;
            float k = TouchLayout.CssPx;
            // drawUI の s（CSS ピクセルで計算して、画面のピクセルにもどす）
            float cw = sw / k, ch = sh / k;
            float s = Mathf.Clamp(Mathf.Min(cw, ch * ViewConfig.HUD_ASPECT) / ViewConfig.HUD_BASE, ViewConfig.HUD_MIN, ViewConfig.HUD_MAX) * k;
            float lw = LINE_W * k;

            // ボタン
            for (int i = 0; i < TouchLayout.ButtonCount; i++)
            {
                Vector2 c;
                float r;
                TouchLayout.Button(i, sw, sh, out c, out r);
                Ring(c, r, lw, A(cChalk, ALPHA));
                if (i == TouchLayout.Charge && rd.ChargeHeld) Disc(c, r, A(cCharge, ALPHA));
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
                Txt("ここで移動", sw * 0.18f, sh * 0.78f, 16f * s, A(cDim, ALPHA), TextAnchor.MiddleCenter);
            }

            // 描くエリアの境目（この線より上に指で描くと技）
            float zy = TouchLayout.DrawZoneY(sh);
            bool ready = sim.P1.Ki >= Rules.SKILL_COST;
            float za = rd.StrokeActive ? ZONE_A_DRAWING : ready ? ZONE_A_READY : ZONE_A_NOT;
            Color zc = A(ready ? cP1 : cChalk, za);
            float zw = Mathf.Max(1f, ZONE_LINE_W * k), dash = DASH * k, step = (DASH + GAP) * k;
            for (float x = 0f; x < sw; x += step) Fill(new Rect(x, zy - zw / 2f, Mathf.Min(dash, sw - x), zw), zc);
            if (!rd.StrokeActive)
            {
                Txt(ready ? "↑ ここより上に指で描くと技！" : "↑ ここより上に描くと技（気が半分いる）",
                    sw - 10f * k, zy - 11f * k, Mathf.Max(10f * k, 13f * s), zc, TextAnchor.MiddleRight);
            }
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
