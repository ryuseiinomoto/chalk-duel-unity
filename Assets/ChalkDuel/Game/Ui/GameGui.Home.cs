using ChalkDuel.Core;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.View;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>
    /// 起動画面の文字とボタン（JS にない。docs/home-screen.md）。キャラとカメラは HomeStage が動かす。
    /// タイトル（ロゴと「タップしてスタート」）→ ホーム（大きい「たたかう」と 練習・キャラ・設定）
    /// → 「たたかう」の強さ選び ／ 「キャラ」の画面（キャラ・スキン・武器の段・レア武器・剣の属性）。
    /// 横持ちの iPhone で、流さなくても全部入るようにならべる。
    /// </summary>
    public sealed partial class GameGui
    {
        private enum HomeView { Main, Fight, Chara }

        private HomeView homeView;

        /// <summary>開発用：ホームの中の画面を開く（0 = ホーム、1 = 強さ選び、2 = キャラ。GameRoot.OpenDevScreen から）</summary>
        public void OpenHomeView(int v)
        {
            homeView = v == 1 ? HomeView.Fight : v == 2 ? HomeView.Chara : HomeView.Main;
        }

        private const string LogoText = "チョーク決闘", LogoSub = "CHALK DUEL", TapText = "タップしてスタート";
        private const string BackText = "← もどる";
        /// <summary>ロゴが出るときの大きさ（はじめ → 終わりは 1）</summary>
        private const float LogoFrom = 2.6f;
        /// <summary>墨の色（黄色いボタンの字・ロゴのふち）</summary>
        private static readonly Color Ink = new Color(0.07f, 0.09f, 0.08f, 1f);
        /// <summary>ホームの文字のうしろに敷く暗い板（3D の上でも読めるように）</summary>
        private static readonly Color HomePanel = new Color(10f / 255f, 22f / 255f, 16f / 255f, 0.72f);
        /// <summary>ロゴのふちを描く向き（8方向）</summary>
        private static readonly Vector2[] Ring =
        {
            new Vector2(1f, 0f), new Vector2(0.7f, 0.7f), new Vector2(0f, 1f), new Vector2(-0.7f, 0.7f),
            new Vector2(-1f, 0f), new Vector2(-0.7f, -0.7f), new Vector2(0f, -1f), new Vector2(0.7f, -0.7f),
        };
        /// <summary>キャラの一覧に出す短い説明（CharaTable.All の順：剣士・墨・弓使い）</summary>
        private static readonly string[] CharaShort = { "近距離・連打で3連コンボ", "重い一撃・ふっとばされにくい", "遠距離・離れて矢を撃つ" };
        private static readonly string[] ModeNames = { "1対1", "2対2（なかまつき）" };

        // ホームの字（記録・勝ち数・キャラが変わったときだけ作り直す）
        private int homeVer = -1, homeWins = -1, homeChara = -1;
        private string hTitle = "", hNext = "", hPts = "", hLoadout = "";
        private float hBar;
        private string[] rareLabels = new string[0], skinLabels = new string[0];
        private readonly string[] elemLabels = new string[Elements.All.Length];
        private int rareLabelN = -1, skinLabelKey = -1;

        private void DrawTitle()
        {
            HomeStage hs = root.Home;
            if (hs.Now == HomeStage.Phase.Intro)
            {
                DrawIntro(hs);
                return;
            }
            if (homeSettings)
            {
                // ホームの「設定」：エイム補助・見た目・ロックオン・振動・スマホの操作・調整・あそびかた
                Overlay();
                if (tuneOpen)
                {
                    float th = TuneColumn(0f, false);
                    TuneColumn(ColumnTop(th, true), true);
                }
                else
                {
                    float sh = HomeSettingsColumn(0f, false);
                    HomeSettingsColumn(ColumnTop(sh, true), true);
                }
                return;
            }
            HomeTexts();
            if (homeView == HomeView.Fight) DrawHomeFight();
            else if (homeView == HomeView.Chara) DrawHomeChara();
            else DrawHomeMain();
            // ホームに入った瞬間：チョークの白い幕がすっと消える（タイトルからの切りかえ・試合から戻ったとき）
            float wipe = 1f - hs.HomeT / HomeStage.WIPE_TIME;
            if (wipe > 0f) Fill(new Rect(0f, 0f, SW, SH), new Color(cChalk.r, cChalk.g, cChalk.b, wipe * wipe));
        }

        // ================= タイトル（一閃 → ロゴ → タップ待ち）=================

        private void DrawIntro(HomeStage hs)
        {
            float t = hs.IntroT;
            // 映画のような上下の帯（マンガのコマの気分）
            float band = SH * 0.085f;
            Fill(new Rect(0f, 0f, SW, band), new Color(Ink.r, Ink.g, Ink.b, 0.9f));
            Fill(new Rect(0f, SH - band, SW, band), new Color(Ink.r, Ink.g, Ink.b, 0.9f));

            float cx = SW / 2f, cy = SH * 0.44f;
            if (t >= HomeStage.LOGO_AT)
            {
                // ロゴ：大きいところからドンと落ちてくる（はじめ速く、止まる前にゆっくり）
                float k = Mathf.Clamp01((t - HomeStage.LOGO_AT) / HomeStage.LOGO_IN);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                float scale = Mathf.Lerp(LogoFrom, 1f, e);
                float alpha = Mathf.Clamp01(k * 4f);
                float size = Mathf.Min(Vw(48f, 13f, 170f), SafeH * 0.3f);
                float o = size * 0.055f * scale;
                Color ink = new Color(Ink.r, Ink.g, Ink.b, alpha);
                for (int i = 0; i < Ring.Length; i++) TxtScaled(LogoText, cx + Ring[i].x * o, cy + Ring[i].y * o, size, ink, scale, LogoFrom, false);
                TxtScaled(LogoText, cx, cy, size, new Color(cChalk.r, cChalk.g, cChalk.b, alpha), scale, LogoFrom, false);
                if (k >= 1f)
                {
                    float sf = size * 0.2f, sy = cy + size * 0.74f;
                    float a2 = Mathf.Clamp01((t - HomeStage.LOGO_AT - HomeStage.LOGO_IN) * 5f);
                    Txt(LogoSub, cx + P(2f), sy + P(2f), sf, new Color(Ink.r, Ink.g, Ink.b, a2), TextAnchor.MiddleCenter);
                    Txt(LogoSub, cx, sy, sf, new Color(cP1.r, cP1.g, cP1.b, a2), TextAnchor.MiddleCenter);
                }
            }
            if (t >= HomeStage.PROMPT_AT)
            {
                // 「タップしてスタート」：ゆっくり明るくなったり暗くなったりする
                float a = 0.55f + 0.45f * Mathf.Sin((t - HomeStage.PROMPT_AT) * 4f);
                float pf = Vw(15f, 2.4f, 28f), py = SH - band - Mathf.Max(safeB, P(8f)) - pf * 1.4f;
                Txt(TapText, cx + P(2f), py + P(2f), pf, new Color(Ink.r, Ink.g, Ink.b, a), TextAnchor.MiddleCenter);
                Txt(TapText, cx, py, pf, new Color(cChalk.r, cChalk.g, cChalk.b, a), TextAnchor.MiddleCenter);
            }
            // 画面のどこをさわっても進む（ロゴの前なら演出を飛ばす）。キーボードは Space・Enter
            if (GUI.Button(new Rect(0f, 0f, SW, SH), GUIContent.none, GUIStyle.none)) action = UiAction.HomeTap;
            Event ev = Event.current;
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Space || ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter))
            {
                action = UiAction.HomeTap;
                ev.Use();
            }
        }

        // ================= ホームの字 =================

        private void HomeTexts()
        {
            int wins = WinRecord.Wins, ch = (int)root.MyChara;
            if (ProfileStore.Version == homeVer && wins == homeWins && ch == homeChara) return;
            homeVer = ProfileStore.Version;
            homeWins = wins;
            homeChara = ch;
            Profile p = ProfileStore.Current;
            CharaId c = root.MyChara;
            string name = Titles.Name(wins);
            int rank = Titles.Rank(wins), next = Titles.NextAt(wins);
            hTitle = "称号：" + (name ?? "まだなし");
            if (next > 0)
            {
                int prev = rank == 0 ? 0 : Titles.WINS[rank - 1];
                hBar = Mathf.Clamp01((wins - prev) / (float)Mathf.Max(1, next - prev));
                hNext = "次の称号「" + Titles.NAMES[rank] + "」まで あと " + (next - wins) + " 勝";
            }
            else
            {
                hBar = 1f;
                hNext = "称号をぜんぶもらった！ 通算 " + wins + " 勝";
            }
            hPts = "ポイント " + p.Points;
            int lv = Progress.Equipped(p, c);
            hLoadout = CharaTable.Name(c) + "・" + WeaponTable.Get(c, lv).Name + " Lv" + lv;
        }

        /// <summary>かげ付きの字（3D の上でも読めるように、右下に墨のかげ）</summary>
        private void STxt(string t, float x, float y, float size, Color c, TextAnchor align)
        {
            if (!paint) return;
            float o = Mathf.Max(1f, size * 0.07f);
            Txt(t, x + o, y + o, size, new Color(Ink.r, Ink.g, Ink.b, 0.85f * c.a), align);
            Txt(t, x, y, size, c, align);
        }

        /// <summary>左上：ロゴ・称号・次の称号までのバー。右上：ポイント（ptsLeft なら「← もどる」の右どなり）</summary>
        private void HomeHeader(bool withLogo, bool ptsLeft)
        {
            if (!paint) return;
            float pad = P(OverlayPad), x = safeL + pad, y = safeT + pad;
            float lf = Vw(22f, 3.4f, 40f), tf = P(14f), nf = P(12f), barW = P(210f), barH = P(8f), g = P(6f);
            if (withLogo)
            {
                STxt(LogoText, x, y + lf * 0.55f, lf, cChalk, TextAnchor.MiddleLeft);
                y += lf * 1.1f + g;
                float w = Mathf.Max(barW, Mathf.Max(st.Width(hTitle, tf, true), st.Width(hNext, nf, true))) + P(20f);
                float h = tf * LineNormal + g + barH + g + nf * LineNormal + P(14f);
                st.FillRound(new Rect(x - P(10f), y - P(7f), w, h), P(8f), HomePanel);
                Txt(hTitle, x, y + tf * LineNormal / 2f, tf, cP1, TextAnchor.MiddleLeft);
                y += tf * LineNormal + g;
                Fill(new Rect(x, y, barW, barH), new Color(cChalk.r, cChalk.g, cChalk.b, 0.22f));
                Fill(new Rect(x, y, barW * hBar, barH), cP1);
                StrokeRect(x, y, barW, barH, P(1.5f), cChalk);
                y += barH + g;
                Txt(hNext, x, y + nf * LineNormal / 2f, nf, cChalk, TextAnchor.MiddleLeft, false);
            }
            // ポイント（右上）
            float pf = P(16f), pw = st.Width(hPts, pf, true) + P(24f), ph = pf * LineNormal + P(10f);
            float px0 = ptsLeft ? safeL + pad + BackWidth() + P(10f) : SW - safeR - pad - pw;
            Rect pr = new Rect(px0, safeT + pad + (ptsLeft ? (TouchMin(P(40f)) - ph) / 2f : 0f), pw, ph);
            st.FillRound(pr, ph / 2f, HomePanel);
            Txt(hPts, pr.center.x, pr.center.y, pf, cP1, TextAnchor.MiddleCenter);
        }

        /// <summary>キャラの足もとの「剣士・チョークの剣 Lv2」と、キャラをさわる場所。right = 右の列の左はし</summary>
        private void HomeFigure(float right)
        {
            bool tall = SW < SH;
            float pad = P(OverlayPad);
            float bottom = tall ? right : SH - safeB - pad; // 縦持ちでは right に「下の列の上はし」が入る
            float cx = tall ? SW / 2f : safeL + SafeW * (0.5f - HomeStage.HOME_SIDE * 0.5f);
            float f = P(15f);
            STxt(hLoadout, cx, bottom - f, f, cChalk, TextAnchor.MiddleCenter);
            // さわると一振り（ボタンの列・左上の字にはかからない）
            float top = safeT + pad + P(130f);
            Rect r = tall ? new Rect(safeL, top, SafeW, bottom - f * 2f - top) : new Rect(safeL, top, right - P(12f) - safeL, bottom - f * 2f - top);
            if (r.width > 0f && r.height > 0f && GUI.Button(r, GUIContent.none, GUIStyle.none)) action = UiAction.HomePoke;
        }

        /// <summary>黄色くぬった大きいボタン（「たたかう」・強さ）。押したら true</summary>
        private bool FillBtn(Rect r, string text, float fsz)
        {
            bool hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (!paint) return hit;
            bool hover = !InputReader.IsLocked && !InputReader.TouchUI && r.Contains(Event.current.mousePosition);
            float rad = P(10f);
            st.FillRound(new Rect(r.x, r.y + P(5f), r.width, r.height), rad, new Color(Ink.r, Ink.g, Ink.b, 0.75f)); // 下のかげ
            st.FillRound(r, rad, hover ? Color.Lerp(cP1, Color.white, 0.35f) : cP1);
            st.Frame(r, rad, P(3f), Ink);
            Txt(text, r.center.x, r.center.y, fsz, Ink, TextAnchor.MiddleCenter);
            return hit;
        }

        /// <summary>暗い板を敷いたチョークのボタン（3D の上に置く）。on なら黄色いふち</summary>
        private bool PanelBtn(Rect r, string text, float fsz, bool on)
        {
            if (paint) st.FillRound(r, P(BtnRadius), HomePanel);
            return Btn(r, text, fsz, on ? BtnKind.Row : BtnKind.Main, on);
        }

        /// <summary>左上の「← もどる」</summary>
        private void HomeBackBtn()
        {
            float pad = P(OverlayPad), f = P(16f);
            float h = TouchMin(P(40f));
            if (PanelBtn(new Rect(safeL + pad, safeT + pad, BackWidth(), h), BackText, f, false)) action = UiAction.HomeBack;
        }

        private float BackWidth()
        {
            return st.Width(BackText, P(16f), true) + P(36f);
        }

        /// <summary>
        /// ラベルとボタン N 個の行（左にラベル、残りの幅をボタンで等分）。押されたボタンの番号（なければ -1）。
        /// sel = 選んでいるもの。lockFrom より先は、うすく出すだけで押せない（まだ順番が来ていない武器の段）
        /// </summary>
        private int HomeRow(string label, string[] labels, int n, int sel, int lockFrom, float x, float y, float w, float h, float f)
        {
            float lw = P(74f), g = P(6f);
            if (paint) Txt(label, x, y + h / 2f, P(13f), new Color(cChalk.r, cChalk.g, cChalk.b, 0.85f), TextAnchor.MiddleLeft);
            float bw = (w - lw - g * (n - 1)) / n;
            int hit = -1;
            for (int i = 0; i < n; i++)
            {
                Rect r = new Rect(x + lw + (bw + g) * i, y, bw, h);
                bool locked = i >= lockFrom;
                Color old = GUI.color;
                if (locked) GUI.color = new Color(old.r, old.g, old.b, old.a * 0.5f);
                // 字が入りきらないボタンは、字を小さくする
                float tw = st.Width(labels[i], f, true), fit = tw > bw - P(10f) ? f * (bw - P(10f)) / tw : f;
                bool b = Btn(r, labels[i], Mathf.Max(P(9f), fit), BtnKind.Row, i == sel);
                GUI.color = old;
                if (b && !locked) hit = i;
            }
            return hit;
        }

        // ================= ホーム（「たたかう」・練習・キャラ・設定）=================

        private void DrawHomeMain()
        {
            bool tall = SW < SH;
            float pad = P(OverlayPad), g = P(10f);
            float cw = tall ? SafeW - pad * 2f : Mathf.Clamp(SafeW * 0.36f, P(230f), P(400f));
            float x = SW - safeR - pad - cw;
            float bigH = Mathf.Clamp(SafeH * (tall ? 0.13f : 0.3f), P(70f), P(140f)), smallH = TouchMin(P(48f));
            float total = bigH + g + smallH;
            float y = tall ? SH - safeB - pad - total - P(18f) : safeT + (SafeH - total) / 2f + P(12f);

            HomeHeader(true, false);
            if (FillBtn(new Rect(x, y, cw, bigH), "たたかう", Mathf.Min(bigH * 0.42f, cw * 0.19f))) action = UiAction.HomeFight;
            float sw = (cw - g * 2f) / 3f, sy = y + bigH + g, sf = P(17f);
            if (PanelBtn(new Rect(x, sy, sw, smallH), "練習", sf, false)) action = UiAction.Practice;
            if (PanelBtn(new Rect(x + sw + g, sy, sw, smallH), "キャラ", sf, false)) action = UiAction.HomeChara;
            if (PanelBtn(new Rect(x + (sw + g) * 2f, sy, sw, smallH), "設定", sf, false)) action = UiAction.HomeSettingsOpen;
            // 版（右下に小さく）
            float vf = P(10f);
            if (paint) Txt(VerNote, SW - safeR - pad, SH - safeB - vf, vf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.5f), TextAnchor.MiddleRight, false);
            HomeFigure(tall ? y - P(8f) : x);
        }

        // ================= 「たたかう」：相手の強さとモード =================

        private void DrawHomeFight()
        {
            bool tall = SW < SH;
            float pad = P(OverlayPad), g = P(10f);
            float cw = tall ? SafeW - pad * 2f : Mathf.Clamp(SafeW * 0.36f, P(230f), P(400f));
            float x = SW - safeR - pad - cw;
            string[] diff = AiTable.DIFFICULTY_NAMES;
            float lf = P(18f), lh = lf * LineNormal;
            float bh = Mathf.Clamp(SafeH * (tall ? 0.08f : 0.16f), P(50f), P(84f)), mh = TouchMin(P(40f));
            float total = lh + g + (bh + g) * diff.Length + P(6f) + mh;
            float y = tall ? SH - safeB - pad - total : safeT + (SafeH - total) / 2f + P(8f);
            float top = y;

            HomeHeader(false, false);
            HomeBackBtn();
            STxt("相手の強さ", x + cw / 2f, y + lh / 2f, lf, cChalk, TextAnchor.MiddleCenter);
            y += lh + g;
            for (int i = 0; i < diff.Length; i++)
            {
                if (FillBtn(new Rect(x, y, cw, bh), diff[i], Mathf.Min(bh * 0.44f, P(30f))))
                    action = i == 0 ? UiAction.Start0 : i == 1 ? UiAction.Start1 : UiAction.Start2;
                y += bh + g;
            }
            y += P(6f);
            // モード：1対1 か、2対2（自分＋味方の CPU 対 相手の CPU 2人）
            float mw = (cw - g) / 2f, mf = P(13f);
            int two = root.TeamSize > 1 ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                float tw = st.Width(ModeNames[i], mf, true), fit = tw > mw - P(12f) ? mf * (mw - P(12f)) / tw : mf;
                if (PanelBtn(new Rect(x + (mw + g) * i, y, mw, mh), ModeNames[i], fit, i == two)) action = i == 0 ? UiAction.Mode1 : UiAction.Mode2;
            }
            HomeFigure(tall ? top - P(8f) : x);
        }

        // ================= 「キャラ」：キャラ・スキン・武器の段・レア武器・剣の属性 =================

        private void DrawHomeChara()
        {
            bool tall = SW < SH;
            float pad = P(OverlayPad);
            float cw = tall ? SafeW - pad * 2f : Mathf.Clamp(SafeW * 0.48f, P(300f), P(540f));
            float x = SW - safeR - pad - cw;
            CharaId[] all = CharaTable.All;
            string[] rares = RareWeapons.OwnedList;
            int rows = 3 + (rares.Length > 0 ? 1 : 0); // スキン・武器の段・（レア武器）・剣の属性
            float cardH = P(54f), rh = P(40f), g = P(8f), noteH = P(34f), headH = tall ? P(40f) : 0f;
            // 画面の上から下までに全部入れる（ポイントは「← もどる」の右どなりに出すので、右の列は上まで使える）。入りきらないときは、行の高さと間をちぢめる（流さない）
            float avail = (tall ? SafeH * 0.6f : SafeH) - pad * 2f - headH;
            float total = cardH * all.Length + rh * rows + noteH + g * (all.Length + rows);
            if (total > avail)
            {
                float k = Mathf.Max(0.55f, avail / total);
                cardH *= k;
                rh *= k;
                g *= k;
                noteH *= k;
                total = cardH * all.Length + rh * rows + noteH + g * (all.Length + rows);
            }
            float y = tall ? SH - safeB - pad - total : safeT + pad + headH + Mathf.Max(0f, (avail - total) / 2f);
            float top = y;

            HomeHeader(false, !tall);
            HomeBackBtn();
            WeaponTexts();

            // キャラの一覧（えらんだものは黄色くぬる）
            float nf = Mathf.Min(P(18f), cardH * 0.36f), df = Mathf.Min(P(11.5f), cardH * 0.24f);
            for (int i = 0; i < all.Length; i++)
            {
                Rect r = new Rect(x, y, cw, cardH);
                bool on = all[i] == root.MyChara;
                bool hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
                if (paint)
                {
                    st.FillRound(r, P(8f), on ? cP1 : HomePanel);
                    st.Frame(r, P(8f), P(on ? 3f : 2f), on ? Ink : new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f));
                    Color tc = on ? Ink : cChalk;
                    Txt(CharaTable.Name(all[i]), x + P(14f), y + cardH * 0.34f, nf, tc, TextAnchor.MiddleLeft);
                    Txt(CharaShort[i], x + P(14f), y + cardH * 0.73f, df, new Color(tc.r, tc.g, tc.b, 0.9f), TextAnchor.MiddleLeft, false);
                }
                if (hit) action = all[i] == CharaId.Ken ? UiAction.CharaKen : all[i] == CharaId.Sumi ? UiAction.CharaSumi : UiAction.CharaYumi;
                y += cardH + g;
            }

            // 暗い板（行の字が 3D の上でも読めるように）
            if (paint) st.FillRound(new Rect(x - P(8f), y - g * 0.5f, cw + P(16f), rh * rows + g * rows + noteH), P(8f), HomePanel);
            float rf = P(13f);

            // スキン（選べるものはキャラで変わる：墨は墨だけ）
            string[] skins = Skins.For(root.MyChara);
            if (skinLabelKey != (int)root.MyChara || skinLabels.Length != skins.Length)
            {
                skinLabelKey = (int)root.MyChara;
                skinLabels = new string[skins.Length];
                for (int i = 0; i < skins.Length; i++) skinLabels[i] = Skins.Label(skins[i]);
            }
            string curSkin = Skins.ForChara(root.MyChara);
            int skinSel = System.Array.IndexOf(skins, curSkin);
            int sh = HomeRow("スキン", skinLabels, skins.Length, skinSel, skins.Length, x, y, cw, rh, rf);
            if (sh >= 0)
            {
                pendingSkin = skins[sh];
                action = UiAction.Skin;
            }
            y += rh + g;

            // 武器の段：解放ずみは押すと装備、次の段は「Lv3 800pt」で押すと解放、その上はうすく出すだけ
            int wh = HomeRow(WeaponTable.KindName(root.MyChara), weaponBtn, weaponBtn.Length, wEquipped - 1, wUnlocked + 1, x, y, cw, rh, rf);
            if (wh >= 0)
            {
                pendingWeaponLv = wh + 1;
                action = UiAction.Weapon;
            }
            y += rh + g;

            // レア武器（持っているときだけ）：「ふつう」と並べて選ぶ。押したらすぐ付けかえる
            if (rares.Length > 0)
            {
                if (rareLabelN != rares.Length)
                {
                    rareLabelN = rares.Length;
                    rareLabels = new string[rares.Length + 1];
                    rareLabels[0] = RareWeapons.Label(RareWeapons.None);
                    for (int i = 0; i < rares.Length; i++) rareLabels[i + 1] = RareWeapons.Label(rares[i]);
                }
                int rsel = System.Array.IndexOf(rares, RareWeapons.Current) + 1;
                int rhit = HomeRow("レア武器", rareLabels, rareLabels.Length, rsel, rareLabels.Length, x, y, cw, rh, rf);
                if (rhit >= 0) RareWeapons.Current = rhit == 0 ? RareWeapons.None : rares[rhit - 1];
                y += rh + g;
            }

            // 剣の属性（仮の選び方。見た目だけ変わる）
            Element[] els = Elements.All;
            if (elemLabels[0] == null) for (int i = 0; i < els.Length; i++) elemLabels[i] = Elements.Label(els[i]);
            int eh = HomeRow("剣の属性", elemLabels, els.Length, System.Array.IndexOf(els, Elements.Current), els.Length, x, y, cw, rh, rf);
            if (eh >= 0)
            {
                pendingElement = els[eh];
                action = UiAction.SetElement;
            }
            y += rh + g * 0.5f;

            // 装備している段の説明。ポイントが足りなかったときは、少しの間その知らせ
            if (paint)
            {
                bool lack = now - weaponMsgT < WeaponMsgTime;
                st.Wrap.fontSize = ChalkStyle.FontSize(Mathf.Min(P(11.5f), noteH * 0.36f));
                Color old = GUI.color;
                GUI.color = old * (lack ? cP1 : new Color(cChalk.r, cChalk.g, cChalk.b, 0.85f));
                GUI.Label(new Rect(x, y, cw, noteH), lack ? WeaponLack : weaponNote, st.Wrap);
                GUI.color = old;
            }
            HomeFigure(tall ? top - P(8f) : x);
        }
    }
}
