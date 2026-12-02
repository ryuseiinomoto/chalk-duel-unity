using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.View;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>
    /// 画面の表示を IMGUI（OnGUI）で描く（JS: hud.js の drawUI・paintCommands、index.html のタイトル・メニュー・結果の画面）。
    /// 文字は JS・HTML と同じ言い方。大きさは JS と同じく s = clamp(min(SW, SH × 1.6) / 900, 0.55, 1.4) をかける。
    /// 位置の数値（22 * s など）は hud.js の drawUI のまま。ボタンの大きさなど HTML にないものは「見た目だけ」。
    /// IMGUI の呼び出しは、ここ（GameRoot.OnGUI から呼ばれる Draw）だけで行う。
    /// </summary>
    public sealed class GameGui
    {
        private enum UiAction { None, Start0, Start1, Start2, CharaKen, CharaYumi, ToggleAim, Resume, Quit, Again, Title }

        // Assets/ChalkDuel/Resources/Fonts/MPLUSRounded1c-Medium.ttf（M PLUS Rounded 1c、SIL Open Font License 1.1）
        private const string FontPath = "Fonts/MPLUSRounded1c-Medium";

        private static readonly string[] JpFonts =
        {
            "Hiragino Maru Gothic ProN", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Yu Gothic", "Meiryo", "MS Gothic", "Noto Sans CJK JP", "Noto Sans JP",
        };

        private readonly GameRoot root;
        private Font font;
        private GUIStyle label;
        private GUIStyle wrap;
        private GUIStyle button;
        private float SW, SH, s;
        private UiAction action;

        private Color cChalk, cP1, cP2, cDim, cShield, cBolt;

        public GameGui(GameRoot root)
        {
            this.root = root;
            cChalk = Prim.Hex(ViewConfig.C_CHALK);
            cP1 = Prim.Hex(ViewConfig.C_P1);
            cP2 = Prim.Hex(ViewConfig.C_P2);
            cDim = Prim.Hex(ViewConfig.C_CHALK, ViewConfig.DIM_ALPHA);
            cShield = Prim.Hex(ViewConfig.C_SHIELD);
            cBolt = Prim.Hex(ViewConfig.C_BOLT);
        }

        private void EnsureStyles()
        {
            if (label != null) return;
            // 日本語が出るように、プロジェクトに入れたフォント（Resources/Fonts）を使う。
            // OS のフォントを名前で探す方法は、Unity 6.3 の Mac で「Hiragino … の Regular が見つからない」となり文字が出なかった。
            // iPhone でも同じフォントで出るように、ファイルを持っておく。見つからないときだけ OS のフォントを探す。
            font = Resources.Load<Font>(FontPath);
            if (font == null) font = Font.CreateDynamicFontFromOSFont(JpFonts, 32);
            label = new GUIStyle(GUI.skin.label);
            label.font = font;
            label.fontStyle = FontStyle.Bold;
            label.normal.textColor = Color.white;
            label.wordWrap = false;
            label.clipping = TextClipping.Overflow;
            label.padding = new RectOffset(0, 0, 0, 0);
            label.margin = new RectOffset(0, 0, 0, 0);
            wrap = new GUIStyle(label);
            wrap.wordWrap = true;
            wrap.fontStyle = FontStyle.Normal;
            wrap.alignment = TextAnchor.UpperCenter;
            button = new GUIStyle(GUI.skin.button);
            button.font = font;
            button.fontStyle = FontStyle.Bold;
        }

        public void Draw()
        {
            EnsureStyles();
            SW = Screen.width;
            SH = Screen.height;
            s = Mathf.Clamp(Mathf.Min(SW, SH * ViewConfig.HUD_ASPECT) / ViewConfig.HUD_BASE, ViewConfig.HUD_MIN, ViewConfig.HUD_MAX);
            action = UiAction.None;

            Sim sim = root.Match;
            if (root.State != AppState.Title && sim != null) DrawHud(sim);
            if (root.State == AppState.Title) DrawTitle();
            else if (root.State == AppState.Play && root.Paused) DrawMenu();
            else if (root.State == AppState.Result && sim != null) DrawResult(sim);

            if (!InputReader.Available)
            {
                Txt("Input System が使えへん：Project Settings > Player > Active Input Handling を「Input System Package (New)」か「Both」にしてな",
                    SW / 2f, SH - 40f * s, 14f * s, cP2, TextAnchor.MiddleCenter);
            }

            // ボタンの結果は描き終えてから反映する（描いている途中で画面が変わると IMGUI のならびがくずれるため）
            UiAction a = action;
            action = UiAction.None;
            switch (a)
            {
                case UiAction.Start0: root.StartMatch(0); break;
                case UiAction.Start1: root.StartMatch(1); break;
                case UiAction.Start2: root.StartMatch(2); break;
                case UiAction.CharaKen: root.SetChara(CharaId.Ken); break;
                case UiAction.CharaYumi: root.SetChara(CharaId.Yumi); break;
                case UiAction.ToggleAim: root.ToggleAim(); break;
                case UiAction.Resume: root.CloseMenu(); break;
                case UiAction.Quit: root.QuitMatch(); break;
                case UiAction.Again: root.Again(); break;
                case UiAction.Title: root.BackToTitle(); break;
            }
        }

        // ================= 描く道具（JS: txt・bar）=================

        /// <summary>文字（JS: txt）。y は文字のまん中</summary>
        private void Txt(string t, float x, float y, float size, Color c, TextAnchor align)
        {
            label.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            label.alignment = align;
            float h = size * 1.6f, w = 4000f; // 見た目だけ（文字が入る箱の大きさ）
            Rect r;
            if (align == TextAnchor.MiddleLeft) r = new Rect(x, y - h / 2f, w, h);
            else if (align == TextAnchor.MiddleRight) r = new Rect(x - w, y - h / 2f, w, h);
            else r = new Rect(x - w / 2f, y - h / 2f, w, h);
            Color old = GUI.color;
            // 読みやすいように黒いかげを付ける（見た目だけ）
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.6f);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), t, label);
            GUI.color = c;
            GUI.Label(r, t, label);
            GUI.color = old;
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>バー（JS: bar）。ふちはチョークの白、right なら右から減る</summary>
        private void Bar(float x, float y, float w, float h, float v, Color color, bool right)
        {
            const float lw = 2f; // JS: u.lineWidth = 2
            Fill(new Rect(x - lw / 2f, y - lw / 2f, w + lw, lw), cChalk);
            Fill(new Rect(x - lw / 2f, y + h - lw / 2f, w + lw, lw), cChalk);
            Fill(new Rect(x - lw / 2f, y - lw / 2f, lw, h + lw), cChalk);
            Fill(new Rect(x + w - lw / 2f, y - lw / 2f, lw, h + lw), cChalk);
            float fw = w * Mathf.Clamp01(v);
            Fill(new Rect(right ? x + w - fw : x, y, fw, h), color);
        }

        /// <summary>線を1本（回した細い四角で描く）</summary>
        private static void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - width / 2f, len, width), c);
            GUI.matrix = m;
        }

        private bool Button(Rect r, string text, float size, bool on)
        {
            button.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            Color old = GUI.backgroundColor;
            if (on) GUI.backgroundColor = cP1;
            bool hit = GUI.Button(r, text, button);
            GUI.backgroundColor = old;
            return hit;
        }

        // ================= ゲーム中の表示（JS: drawUI）=================

        private void DrawHud(Sim sim)
        {
            Fighter p = sim.P1, c = sim.P2;
            float pad = ViewConfig.HUD_PAD, bw = Mathf.Min(SW * ViewConfig.HUD_BAR_W_RATIO, ViewConfig.HUD_BAR_W_MAX);
            Txt("あなた（" + CharaTable.Name(p.Chara) + "）", pad, 22f * s, 20f * s, cP1, TextAnchor.MiddleLeft);
            Txt("CPU（" + AiTable.DIFFICULTY_NAMES[sim.Difficulty] + "）", SW - pad, 22f * s, 20f * s, cP2, TextAnchor.MiddleRight);
            Bar(pad, 38f * s, bw, 16f * s, p.Hp / p.MaxHp, cP1, false);
            Bar(SW - pad - bw, 38f * s, bw, 16f * s, c.Hp / c.MaxHp, cP2, true);
            float kw = bw * ViewConfig.HUD_KI_W;
            Bar(pad, 60f * s, kw, 8f * s, p.Ki / Rules.KI_MAX, p.Ki >= Rules.SKILL_COST ? cShield : cDim, false);
            Bar(SW - pad - kw, 60f * s, kw, 8f * s, c.Ki / Rules.KI_MAX, c.Ki >= Rules.SKILL_COST ? cShield : cDim, true);
            // 気 50 のしるし（JS と同じく自分のバーだけ）
            Fill(new Rect(pad + kw * (Rules.SKILL_COST / Rules.KI_MAX), 57f * s, 2f, 14f * s), cChalk);
            Txt("気", pad + kw + 8f, 64f * s, 14f * s, cChalk, TextAnchor.MiddleLeft);
            for (int i = 0; i < Rules.WIN_POINTS; i++)
            {
                Txt(i < sim.Score[0] ? "★" : "☆", SW / 2f - 40f * s - i * 26f * s, 46f * s, 22f * s, cP1, TextAnchor.MiddleCenter);
                Txt(i < sim.Score[1] ? "★" : "☆", SW / 2f + 40f * s + i * 26f * s, 46f * s, 22f * s, cP2, TextAnchor.MiddleCenter);
            }
            Txt("VS", SW / 2f, 46f * s, 18f * s, cChalk, TextAnchor.MiddleCenter);

            Camera cam = root.CamRig.Cam;
            // 相手が画面の外なら矢印で知らせる
            if (!c.Ko)
            {
                Vector3 vp = cam.WorldToViewportPoint(new Vector3(c.Pos.x, c.Pos.y + 1.2f, c.Pos.z)); // JS: c.pos.y + 1.2
                float nx = vp.x * 2f - 1f, ny = vp.y * 2f - 1f;
                bool behind = vp.z < 0f;
                if (behind || Mathf.Abs(nx) > 1f || Mathf.Abs(ny) > 1f)
                {
                    if (behind)
                    {
                        nx = -nx;
                        ny = -ny;
                    }
                    float ang = Mathf.Atan2(-ny, nx);
                    float ex = SW / 2f + Mathf.Cos(ang) * SW * 0.4f, ey = SH / 2f + Mathf.Sin(ang) * SH * 0.38f; // JS: SW * 0.4, SH * 0.38
                    Matrix4x4 m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(ang * Mathf.Rad2Deg, new Vector2(ex, ey));
                    Txt("▶", ex, ey, 24f, cP2, TextAnchor.MiddleCenter); // 大きさは見た目だけ
                    GUI.matrix = m;
                }
            }

            // ポップアップ
            List<Popups.Item> items = root.PopupList.Items;
            for (int i = 0; i < items.Count; i++)
            {
                Popups.Item it = items[i];
                Vector3 sp = cam.WorldToScreenPoint(it.P);
                if (sp.z < 0f) continue;
                Color col = it.Color;
                col.a *= Mathf.Min(1f, it.Life * 2f);
                Txt(it.Text, sp.x, SH - sp.y, it.Size * s, col, TextAnchor.MiddleCenter);
            }

            // 描いている線
            InputReader rd = root.Reader;
            if (rd.StrokeActive && rd.Stroke.Count > 1)
            {
                Color lc = p.Ki >= Rules.SKILL_COST ? cP1 : cDim;
                lc.a *= ViewConfig.STROKE_ALPHA;
                for (int i = 1; i < rd.Stroke.Count; i++)
                {
                    Vec2 a = rd.Stroke[i - 1], b = rd.Stroke[i];
                    Line(new Vector2(a.x, a.y), new Vector2(b.x, b.y), ViewConfig.STROKE_WIDTH, lc);
                }
            }
            if (rd.StrokeActive && rd.Stroke.Count > GestureConfig.DRAWING_MIN_POINTS)
                Txt("まっすぐ＝砲　まる＝シールド　ジグザグ＝いなずま", SW / 2f, SH * 0.2f, 16f * s, cP1, TextAnchor.MiddleCenter);

            DrawCommands(p, pad);

            // よけ方のヒント：いなずまの輪の中にいる／チョーク砲がこっちに向かってきているとき
            if (!sim.RoundOver && !p.Ko)
            {
                bool inBolt = false;
                for (int i = 0; i < sim.Bolts.Count; i++)
                {
                    Bolt b = sim.Bolts[i];
                    if (b.Owner != 0 && !b.Struck && Mathf.Sqrt((b.X - p.Pos.x) * (b.X - p.Pos.x) + (b.Z - p.Pos.z) * (b.Z - p.Pos.z)) < ViewConfig.HINT_BOLT_R) inBolt = true;
                }
                bool shot = false;
                for (int i = 0; i < sim.Bullets.Count; i++)
                {
                    Bullet b = sim.Bullets[i];
                    if (b.Owner == 0 || b.Kind != HitKind.Line) continue;
                    float dx = p.Pos.x - b.Pos.x, dz = p.Pos.z - b.Pos.z;
                    if (dx * dx + dz * dz < ViewConfig.HINT_SHOT_R2 && dx * b.V.x + dz * b.V.z > 0f) shot = true;
                }
                if ((inBolt || shot) && Mathf.Sin(Time.unscaledTime * 1000f / ViewConfig.HINT_BLINK_MS) > ViewConfig.HINT_BLINK_TH)
                    Txt("Shift（ダッシュ）でよけろ！", SW / 2f, SH * 0.72f, 24f * s, cBolt, TextAnchor.MiddleCenter);
            }

            // 照準の点
            Fill(new Rect(SW / 2f - 2.5f, SH / 2f - 2.5f, 5f, 5f), new Color(cChalk.r, cChalk.g, cChalk.b, 0.6f)); // JS: arc(SW/2, SH/2, 2.5)
            if (root.State == AppState.Play && !root.Paused && !InputReader.IsLocked)
                Txt("クリックでマウス操作（Escでメニュー）　Q押しながら描く", SW / 2f, SH - 22f, 14f * s, cDim, TextAnchor.MiddleCenter);

            // 「ラウンド N」「一本！」
            if (sim.RoundTimer > 0f)
            {
                Fill(new Rect(0f, SH / 2f - 50f * s, SW, 100f * s), new Color(0f, 0f, 0f, 0.3f));
                Txt(sim.RoundMsg, SW / 2f, SH / 2f, 56f * s, sim.RoundMsg == "一本とられた…" ? cP2 : cP1, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>技の表（JS: paintCommands のマウス・キーボード用）</summary>
        private void DrawCommands(Fighter p, float pad)
        {
            float fs = Mathf.Max(11f, 13f * s), lh = fs * 1.55f, x0 = pad, y0 = 84f * s;
            bool canSkill = p.Ki >= Rules.SKILL_COST, canBig = p.Ki >= Rules.BIG_JUMP_COST;
            if (!root.ShowCmd)
            {
                Txt("H：技の表を出す", x0, y0 + lh / 2f, fs, cDim, TextAnchor.MiddleLeft);
                return;
            }
            string[][] skills =
            {
                new[] { "line", "Q押しながら まっすぐ", "チョーク砲" },
                new[] { "circle", "Q押しながら まる", "シールド" },
                new[] { "zigzag", "Q押しながら ジグザグ", "いなずま" },
            };
            List<string[]> basics = new List<string[]>();
            // NOTE: JS は「二本指スワイプ／視界を回す」。Unity 版はトラックパッドの二本指がまだないので、マウスにした
            basics.Add(new[] { "マウス", "視界を回す" });
            if (p.Chara == CharaId.Yumi)
            {
                basics.Add(new[] { "左クリック", "矢を撃つ" });
                basics.Add(new[] { "近くで左クリック", "はたいて押し返す" });
            }
            else
            {
                basics.Add(new[] { "左クリック連打", "3連コンボ" });
            }
            basics.Add(new[] { "空中で左クリック", "チョーク弾" });
            basics.Add(new[] { "Space ×2", "大ジャンプ（気20）" });
            basics.Add(new[] { "Shift", "ダッシュ（むてき）" });
            basics.Add(new[] { "E 長押し", "気をためる" });

            float w = fs * 19f, h = lh * (skills.Length + basics.Count + 2) + 10f;
            Fill(new Rect(x0 - 6f, y0, w, h), new Color(10f / 255f, 22f / 255f, 16f / 255f, 0.55f)); // JS: rgba(10,22,16,0.55)
            Color edge = new Color(cChalk.r, cChalk.g, cChalk.b, 0.35f); // JS: rgba(244,241,230,0.35)
            Fill(new Rect(x0 - 6f, y0, w, 1.5f), edge);
            Fill(new Rect(x0 - 6f, y0 + h - 1.5f, w, 1.5f), edge);
            Fill(new Rect(x0 - 6f, y0, 1.5f, h), edge);
            Fill(new Rect(x0 - 6f + w - 1.5f, y0, 1.5f, h), edge);
            float y = y0 + lh * 0.75f;
            Txt(canSkill ? "◆ 気の技（今出せる！）" : "◆ 気の技（気が半分いる）", x0, y, fs, canSkill ? cP1 : cDim, TextAnchor.MiddleLeft);
            y += lh;
            foreach (string[] k in skills)
            {
                Color col = canSkill ? cChalk : cDim;
                Glyph(k[0], x0 + fs * 0.8f, y, fs * 0.6f, canSkill ? cP1 : cDim);
                Txt(k[1], x0 + fs * 2f, y, fs, col, TextAnchor.MiddleLeft);
                Txt(k[2], x0 + w - 16f, y, fs, col, TextAnchor.MiddleRight);
                y += lh;
            }
            Txt("◆ きほん", x0, y, fs, cDim, TextAnchor.MiddleLeft);
            y += lh;
            foreach (string[] b in basics)
            {
                bool dim = b[1].StartsWith("大ジャンプ") && !canBig;
                Txt(b[0], x0 + fs * 0.4f, y, fs, dim ? cDim : cChalk, TextAnchor.MiddleLeft);
                Txt(b[1], x0 + w - 16f, y, fs, dim ? cDim : cChalk, TextAnchor.MiddleRight);
                y += lh;
            }
            Txt("H：この表をかくす　Esc：メニュー・やめる", x0 + w - 16f, y0 + h + fs, fs * 0.85f, cDim, TextAnchor.MiddleRight);
        }

        /// <summary>技の形の小さな絵（JS: glyph）</summary>
        private static void Glyph(string kind, float x, float y, float r, Color c)
        {
            const float lw = 2.5f; // JS: u.lineWidth = 2.5
            if (kind == "line")
            {
                Line(new Vector2(x - r, y + r * 0.5f), new Vector2(x + r, y - r * 0.5f), lw, c);
            }
            else if (kind == "circle")
            {
                const int segs = 16; // 見た目だけ
                float a0 = 0.3f, a1 = Mathf.PI * 2f + 0.1f; // JS: arc(x, y, r * 0.8, 0.3, Math.PI * 2 + 0.1)
                for (int i = 0; i < segs; i++)
                {
                    float t0 = a0 + (a1 - a0) * i / segs, t1 = a0 + (a1 - a0) * (i + 1) / segs;
                    Line(new Vector2(x + Mathf.Cos(t0) * r * 0.8f, y + Mathf.Sin(t0) * r * 0.8f),
                         new Vector2(x + Mathf.Cos(t1) * r * 0.8f, y + Mathf.Sin(t1) * r * 0.8f), lw, c);
                }
            }
            else
            {
                Vector2 p0 = new Vector2(x - r, y + r * 0.6f), p1 = new Vector2(x - r * 0.4f, y - r * 0.6f);
                Vector2 p2 = new Vector2(x + r * 0.2f, y + r * 0.6f), p3 = new Vector2(x + r, y - r * 0.6f);
                Line(p0, p1, lw, c);
                Line(p1, p2, lw, c);
                Line(p2, p3, lw, c);
            }
        }

        // ================= タイトル・メニュー・結果（JS: index.html の overlay）=================

        private void Overlay()
        {
            Fill(new Rect(0f, 0f, SW, SH), new Color(0.04f, 0.08f, 0.06f, 0.6f)); // 見た目だけ（HTML の overlay の背景）
        }

        private void DrawTitle()
        {
            Overlay();
            float cx = SW / 2f, y = SH * 0.12f;
            Txt("チョーク決闘", cx, y, 64f * s, cChalk, TextAnchor.MiddleCenter);
            y += 52f * s;
            Txt("CHALK DUEL 3D", cx, y, 20f * s, cP1, TextAnchor.MiddleCenter);
            y += 34f * s;

            // NOTE: HTML の説明から、トラックパッド・スマホ・「≡ メニュー」ボタンの話をはずした（Unity 版ではまだない）
            string how =
                "黒板の上で1対1。先に3本とった方の勝ち！\n" +
                "移動 WASD　カメラ マウス（ホイールで寄る・引く）　攻撃 左クリック（連打でコンボ／空中ならチョーク弾）\n" +
                "ジャンプ Space（空中でもう一回＝大ジャンプ、気を使う）　ダッシュ Shift　ため E長押し\n" +
                "Qを押しながらマウスで描く（右ドラッグでもOK）：まっすぐ＝チョーク砲　まる＝シールド　ジグザグ＝いなずま（気を半分使う）\n" +
                "途中でやめる：Escキー（か Pキー）";
            float hw = Mathf.Min(SW * 0.92f, 980f * s); // 見た目だけ
            wrap.fontSize = Mathf.Max(1, Mathf.RoundToInt(14f * s));
            float hh = wrap.CalcHeight(new GUIContent(how), hw);
            Color old = GUI.color;
            GUI.color = cChalk;
            GUI.Label(new Rect(cx - hw / 2f, y, hw, hh), how, wrap);
            GUI.color = old;
            y += hh + 18f * s;

            // 難しさ（押すと始まる）
            float bh = 44f * s, bwid = 150f * s, gap = 12f * s, fsz = 18f * s; // 見た目だけ
            string[] diff = AiTable.DIFFICULTY_NAMES;
            float total = bwid * 3f + gap * 2f;
            for (int i = 0; i < 3; i++)
            {
                if (Button(new Rect(cx - total / 2f + i * (bwid + gap), y, bwid, bh), diff[i], fsz, false))
                    action = i == 0 ? UiAction.Start0 : i == 1 ? UiAction.Start1 : UiAction.Start2;
            }
            y += bh + 16f * s;

            // キャラ
            float cw = 200f * s;
            total = 60f * s + cw * 2f + gap * 2f;
            float x = cx - total / 2f;
            Txt("キャラ", x + 30f * s, y + bh / 2f, 16f * s, cChalk, TextAnchor.MiddleCenter);
            x += 60f * s + gap;
            if (Button(new Rect(x, y, cw, bh), "剣士（近距離）", fsz * 0.9f, root.MyChara == CharaId.Ken)) action = UiAction.CharaKen;
            x += cw + gap;
            if (Button(new Rect(x, y, cw, bh), "弓使い（遠距離）", fsz * 0.9f, root.MyChara == CharaId.Yumi)) action = UiAction.CharaYumi;
            y += bh + 10f * s;
            Txt(CharaTable.Name(root.MyChara) + "：" + CharaTable.Note(root.MyChara), cx, y + 10f * s, 14f * s, cChalk, TextAnchor.MiddleCenter);
            y += 32f * s;

            // エイム補助
            float aw = 220f * s;
            if (Button(new Rect(cx - aw / 2f, y, aw, bh * 0.85f), "エイム補助：" + (root.CamRig.AimAssist ? "ON" : "OFF"), fsz * 0.8f, false))
                action = UiAction.ToggleAim;
            y += bh + 8f * s;
            Txt("Unity 版（ルールは Web 版 v0.12.6）", cx, y, 11f * s, cDim, TextAnchor.MiddleCenter);
        }

        private void DrawMenu()
        {
            Overlay();
            float cx = SW / 2f, y = SH * 0.32f;
            Txt("メニュー", cx, y, 28f * s, cChalk, TextAnchor.MiddleCenter);
            y += 44f * s;
            Txt("ゲームは止まってるで", cx, y, 16f * s, cChalk, TextAnchor.MiddleCenter);
            y += 34f * s;
            float bh = 44f * s, bw = 220f * s, gap = 12f * s, fsz = 18f * s; // 見た目だけ
            if (Button(new Rect(cx - bw - gap / 2f, y, bw, bh), "つづける", fsz, false)) action = UiAction.Resume;
            if (Button(new Rect(cx + gap / 2f, y, bw, bh), "やめてタイトルへ", fsz, false)) action = UiAction.Quit;
            y += bh + 14f * s;
            if (Button(new Rect(cx - bw / 2f, y, bw, bh * 0.85f), "エイム補助：" + (root.CamRig.AimAssist ? "ON" : "OFF"), fsz * 0.8f, false))
                action = UiAction.ToggleAim;
        }

        private void DrawResult(Sim sim)
        {
            Overlay();
            float cx = SW / 2f, y = SH * 0.34f;
            bool win = sim.Score[0] > sim.Score[1];
            Txt(win ? "しょうり！" : "まけ…", cx, y, 72f * s, win ? cP1 : cP2, TextAnchor.MiddleCenter);
            y += 64f * s;
            Txt(sim.Score[0] + " - " + sim.Score[1], cx, y, 28f * s, cChalk, TextAnchor.MiddleCenter);
            y += 40f * s;
            float bh = 44f * s, bw = 200f * s, gap = 12f * s, fsz = 18f * s; // 見た目だけ
            if (Button(new Rect(cx - bw - gap / 2f, y, bw, bh), "もう一回", fsz, false)) action = UiAction.Again;
            if (Button(new Rect(cx + gap / 2f, y, bw, bh), "タイトルへ", fsz, false)) action = UiAction.Title;
        }
    }
}
