using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.View;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>
    /// 画面の表示を IMGUI（OnGUI）で描く（JS: hud.js の drawUI・paintCommands、index.html のタイトル・メニュー・結果の画面と CSS）。
    /// 文字は JS・HTML と同じ言い方。大きさは CSS のピクセル（ChalkStyle.CssPx）で考えて、画面のピクセルに直す。
    /// ゲーム中の表示は JS と同じく s = clamp(min(SW, SH × 1.6) / 900, 0.55, 1.4) をかける（SW・SH は CSS のピクセル）。
    /// タイトル・メニュー・結果は CSS の clamp(最小, vw, 最大) をそのまま写す。
    /// IMGUI の呼び出しは、ここ（GameRoot.OnGUI から呼ばれる Draw）だけで行う。
    /// JS にない「気持ちよさ」の見た目（体力の減った分が遅れて消える・当たったときのゆれと光・○ HIT!・一本の大きな文字）は「見た目だけ」と書いた。
    /// </summary>
    public sealed class GameGui
    {
        private enum UiAction { None, Start0, Start1, Start2, CharaKen, CharaYumi, Skin, Weapon, SetElement, ToggleAim, ToggleLook, Resume, Quit, Again, Title, Menu, Mode1, Mode2, ToggleLockOn, ToggleHaptics, TuneOpen, TuneClose, TuneReset, Practice, PracticeKi, PracticeDummy, ToggleControl, HomeSettingsOpen, HomeSettingsClose, CharaSumi }

        private enum BtnKind { Main, Row, Opt }

        // ---- CSS の値（index.html の style）----
        /// <summary>.overlay の background: rgba(15,29,23,0.82)</summary>
        private static readonly Color OverlayBg = new Color(15f / 255f, 29f / 255f, 23f / 255f, 0.82f);
        /// <summary>#menuBtn の background: rgba(10,22,16,0.55)。技の表の地も同じ色（JS: paintCommands）</summary>
        private static readonly Color PanelBg = new Color(10f / 255f, 22f / 255f, 16f / 255f, 0.55f);
        /// <summary>.optBtn[aria-checked="true"] の background: rgba(255,227,107,0.12)</summary>
        private static readonly Color OptOnBg = new Color(1f, 227f / 255f, 107f / 255f, 0.12f);
        /// <summary>.overlay の padding と gap（CSS px）</summary>
        private const float OverlayPad = 16f, OverlayGap = 14f;
        /// <summary>button の border-radius（CSS px）</summary>
        private const float BtnRadius = 6f;
        /// <summary>line-height: normal のかわり（見た目だけ。ブラウザはフォントで決まる）</summary>
        private const float LineNormal = 1.25f;
        /// <summary>.how の line-height</summary>
        private const float LineHow = 1.7f;

        // ---- JS にない見た目（見た目だけ）----
        /// <summary>体力の減った分（白い所）が消えはじめるまでの秒と、1秒に減る割合（体力の最大に対して）</summary>
        private const float TrailDelay = 0.4f, TrailSpeed = 0.9f;
        /// <summary>当たったときにバーが白く光る秒、ゆれる秒とゆれの大きさ（CSS px）</summary>
        private const float FlashTime = 0.14f, ShakeTime = 0.3f, ShakeAmp = 5f;
        /// <summary>自分が当たったとき、画面のふちが赤くなる秒と太さ（CSS px）</summary>
        private const float EdgeTime = 0.28f, EdgeWidth = 14f;
        /// <summary>続けて当てたと数える間（秒）。これより間があくと 1 から数え直す。消えるまでの秒</summary>
        private const float ComboGap = 1.1f, ComboFade = 0.35f;
        /// <summary>大きな文字が大きいところから縮んで止まるまでの秒と、はじめの倍率</summary>
        private const float BannerIn = 0.22f, BannerPeak = 1.7f, IpponIn = 0.3f, IpponPeak = 2.4f, ResultIn = 0.35f, ResultPeak = 2f, StarIn = 0.3f, StarPeak = 2.2f;
        /// <summary>結果の画面で、レア武器を手に入れた字が出はじめるまでの秒と、はじめの倍率、字の色（金）</summary>
        private const float DropDelay = 0.9f, DropPeak = 1.6f;
        private static readonly Color DropGold = new Color(1f, 0.84f, 0.3f, 1f);
        /// <summary>動かす文字のフォントの大きさの上限（画面のピクセル。これより大きいときは引きのばす）</summary>
        private const float MaxFont = 256f;

        private static readonly string[] TitleGlyphs = Glyphs("チョーク決闘");
        private static readonly string[] SubGlyphs = Glyphs("CHALK DUEL 3D");
        private static readonly string[] MenuGlyphs = Glyphs("メニュー");

        private const string Y = "<color=#ffe36b><b>", E = "</b></color>"; // .how b { color: var(--p1); font-weight: 700 }
        // NOTE: HTML の説明から、トラックパッドとオンライン対戦の話をはずした（Unity 版ではまだない）。カメラは「マウス（ホイールで寄る・引く）」にした。
        // スマホの行は、タッチで遊んでいるとき（InputReader.TouchUI）だけ出す
        private static readonly string[] How =
        {
            "黒板の上で1対1。先に" + Y + "3本" + E + "とった方の勝ち！",
            Y + "移動" + E + " WASD　" + Y + "カメラ" + E + " マウス（ホイールで寄る・引く）　" + Y + "攻撃" + E + " 左クリック（連打でコンボ／空中ならチョーク弾）",
            Y + "ジャンプ" + E + " Space（空中でもう一回＝大ジャンプ、気を使う）　" + Y + "ダッシュ" + E + " Shift　" + Y + "ため" + E + " E長押し",
            Y + "Qを押しながらマウスで描く" + E + "（右ドラッグでもOK）：まっすぐ＝チョーク砲　まる＝シールド　ジグザグ＝いなずま（気を半分使う）",
            Y + "途中でやめる" + E + "：Escキー（か Pキー、画面上の「≡ メニュー」）",
        };
        // 技パッド（docs/thumb-pad-design.md）。カメラは自動で相手を向く
        private const string HowTouch = "スマホ：左でスティック（はじくとダッシュ）。右は技パッド：" + Y + "タップ＝弱　なでる＝強　はじく＝スマッシュ" + E + "（はじいて止めるとため、離すと出る）、" + Y + "長押し＝ため　長押しして描く＝技" + E + "（まる・ジグザグは長押しなしでも出る）。カメラは相手を自動で向く";

        private const string HowTouchBtn = "スマホ：左でスティック（はじくとダッシュ）。右下に" + Y + "攻撃・ジャンプ・ダッシュ・ため" + E + "（ためは押している間）。" + Y + "右側をなぞると気の技" + E + "：まっすぐ＝チョーク砲　まる＝シールド　ジグザグ＝いなずま（気が半分いる）。攻撃ボタンから なでる＝強、はじく＝スマッシュ";
        private const string MenuBtnText = "≡ メニュー（Esc）";
        private const string AimOn = "エイム補助：ON", AimOff = "エイム補助：OFF";
        private const string LookManga = "見た目：マンガ", LookPlain = "見た目：ふつう";
        private const string VerNote = "Unity 版（ルールは Web 版 v0.12.6 ＋ 技パッドの技）";
        private const string LockOnOn = "ロックオン（スマホ）：ON", LockOnOff = "ロックオン（スマホ）：OFF";
        private const string HapticsOn = "振動（iPhone）：ON", HapticsOff = "振動（iPhone）：OFF";

        // ---- 技の表（JS: paintCommands）----
        private static readonly string[] SkillGlyph = { "line", "circle", "zigzag" };
        private static readonly string[] SkillCmd = { "Q押しながら まっすぐ", "Q押しながら まる", "Q押しながら ジグザグ" };
        private static readonly string[] SkillCmdTouch = { "長押しして まっすぐ", "まる（なぞるだけでも）", "ジグザグ（なぞるだけでも）" };
        private static readonly string[] SkillCmdBtn = { "右側に まっすぐ", "右側に まる", "右側に ジグザグ" };
        private static readonly string[] SkillName = { "チョーク砲", "シールド", "いなずま" };
        // NOTE: JS は「二本指スワイプ／視界を回す」。Unity 版はトラックパッドの二本指がまだないので、マウスにした
        private static readonly string[][] BasicsKen =
        {
            new[] { "マウス", "視界を回す" }, new[] { "左クリック連打", "3連コンボ" }, new[] { "空中で左クリック", "チョーク弾" },
            new[] { "Space ×2", "大ジャンプ（気20）" }, new[] { "Shift", "ダッシュ（むてき）" }, new[] { "E 長押し", "気をためる" },
        };
        private static readonly string[][] BasicsYumi =
        {
            new[] { "マウス", "視界を回す" }, new[] { "左クリック", "矢を撃つ" }, new[] { "近くで左クリック", "はたいて押し返す" }, new[] { "空中で左クリック", "チョーク弾" },
            new[] { "Space ×2", "大ジャンプ（気20）" }, new[] { "Shift", "ダッシュ（むてき）" }, new[] { "E 長押し", "気をためる" },
        };
        private static readonly string[][] BasicsKenTouch =
        {
            new[] { "タップ連打", "3連コンボ" }, new[] { "なでる 横・上・下", "強攻撃" }, new[] { "はじく 横・上・下", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中タップ", "ダッシュ攻撃" }, new[] { "空中でタップ", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "スティックをはじく", "ダッシュ（むてき）" }, new[] { "長押し", "気をためる" },
        };
        // ボタン操作（PadSettings.Mode == Button）
        private static readonly string[][] BasicsKenBtn =
        {
            new[] { "攻撃 連打", "3連コンボ" }, new[] { "攻撃から なでる", "強攻撃" }, new[] { "攻撃から はじく", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中に攻撃", "ダッシュ攻撃" }, new[] { "空中で攻撃", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "ダッシュ", "むてき（スティックはじきも）" }, new[] { "ため 押したまま", "気をためる" },
        };
        private static readonly string[][] BasicsYumiBtn =
        {
            new[] { "攻撃", "矢を撃つ" }, new[] { "近くで攻撃", "はたいて押し返す" },
            new[] { "攻撃から なでる", "強攻撃" }, new[] { "攻撃から はじく", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中に攻撃", "ダッシュ攻撃" }, new[] { "空中で攻撃", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "ダッシュ", "むてき（スティックはじきも）" }, new[] { "ため 押したまま", "気をためる" },
        };
        // 墨（弱攻撃は Rules.SUMI_JAB_HITS 段）。ほかの行は剣士と同じ
        private static readonly string SumiCombo = Rules.SUMI_JAB_HITS + "連コンボ";
        private static readonly string[][] BasicsSumi =
        {
            new[] { "マウス", "視界を回す" }, new[] { "左クリック連打", SumiCombo }, new[] { "空中で左クリック", "チョーク弾" },
            new[] { "Space ×2", "大ジャンプ（気20）" }, new[] { "Shift", "ダッシュ（むてき）" }, new[] { "E 長押し", "気をためる" },
        };
        private static readonly string[][] BasicsSumiTouch =
        {
            new[] { "タップ連打", SumiCombo }, new[] { "なでる 横・上・下", "強攻撃" }, new[] { "はじく 横・上・下", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中タップ", "ダッシュ攻撃" }, new[] { "空中でタップ", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "スティックをはじく", "ダッシュ（むてき）" }, new[] { "長押し", "気をためる" },
        };
        private static readonly string[][] BasicsSumiBtn =
        {
            new[] { "攻撃 連打", SumiCombo }, new[] { "攻撃から なでる", "強攻撃" }, new[] { "攻撃から はじく", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中に攻撃", "ダッシュ攻撃" }, new[] { "空中で攻撃", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "ダッシュ", "むてき（スティックはじきも）" }, new[] { "ため 押したまま", "気をためる" },
        };
        private static readonly string[][] BasicsYumiTouch =
        {
            new[] { "タップ", "矢を撃つ" }, new[] { "近くでタップ", "はたいて押し返す" },
            new[] { "なでる 横・上・下", "強攻撃" }, new[] { "はじく 横・上・下", "スマッシュ（止めてため）" },
            new[] { "ダッシュ中タップ", "ダッシュ攻撃" }, new[] { "空中でタップ", "チョーク弾" }, new[] { "空中でジャンプ", "大ジャンプ（気20）" },
            new[] { "スティックをはじく", "ダッシュ（むてき）" }, new[] { "長押し", "気をためる" },
        };

        // ---- 「≡ メニュー」ボタンの場所（InputReader が、ボタンの上を押したときにカーソルを固定しないために読む）----
        private static Rect menuRect;
        private static int menuFrame = -100;

        /// <summary>
        /// p（画面のピクセル、左上が原点）が画面のボタンの上か。いまは「≡ メニュー」ボタンだけ（JS では HTML のボタンが canvas の上にある）。
        /// Update から呼んでよい（前のコマで描いた場所で答える）
        /// </summary>
        public static bool PointerOverUi(Vector2 p)
        {
            return Time.frameCount - menuFrame <= 1 && menuRect.Contains(p);
        }

        private readonly GameRoot root;
        private ChalkStyle st;
        private float SW, SH, px, cssW, cssH, s, now;
        private bool paint;
        private UiAction action;
        private string pendingSkin;
        // レア武器の字（何度も作らないように取っておく）
        private string rareNote, dropText, dropTextId;
        private int rareNoteN = -1;
        private int pendingWeaponLv;
        private Element pendingElement;
        private float titleScroll;
        private bool lastMenu, lastTune;
        /// <summary>メニューの「調整」を開いているか</summary>
        private bool tuneOpen;
        /// <summary>いまドラッグしているスライダー（PadSettings.Items の番号。-1 = なし）</summary>
        private int tuneDrag = -1;

        // 武器の段の行・ポイント（記録かキャラが変わったときだけ文字を作り直す）。Unity 版だけ（JS にない）
        private int weaponKey = -1, wUnlocked = 1, wEquipped = 1;
        private readonly string[] weaponBtn = new string[WeaponTable.MAX_LV];
        private string pointsText = "", weaponNote = "";
        /// <summary>「ポイントが足りへん」を出しはじめた時刻と、出している秒</summary>
        private float weaponMsgT = -100f;
        private const float WeaponMsgTime = 2.5f;
        private const string WeaponLack = "ポイントが足りへん！ 試合をするとたまるで";
        /// <summary>結果の画面に出す「+N ポイント」（記録しない試合なら null）</summary>
        private string resultPts;
        // ゲーム中の自分の名前（キャラと武器の段が変わったときだけ作り直す）
        private int hudNameKey = -1;
        private string hudName = "";

        private readonly Color cChalk, cP1, cP2, cDim, cShield, cBolt;

        // 何度も作らないように取っておく文字
        private readonly string[] p1Names = new string[3];
        private readonly string[] cpuNames = new string[3];
        private readonly string[] charaNotes = new string[3];
        private readonly string[] hitTexts = new string[32];
        private readonly Dictionary<string, string[]> glyphCache = new Dictionary<string, string[]>();
        private readonly string[,] scoreTexts = new string[8, 8];

        // 技の表の幅（文字の大きさ・キャラ・タッチが変わったときだけはかり直す。JS: cmdKey）
        private int cmdKey = -1;
        private float cmdW;

        // コマごとの見た目の記録（JS にない見た目）
        private int frame = -1;
        private Sim lastSim;
        private AppState lastState = AppState.Title;
        // キャラごと（2対2 では 4人。0 = 自分、1 = 相手、2 = 味方、3 = 相手の2人目）
        private const int MaxF = Rules.TEAM_SIZE_MAX * 2;
        private readonly float[] prevHp = new float[MaxF];
        private readonly float[] trail = new float[MaxF];
        private readonly float[] trailHold = new float[MaxF];
        private readonly float[] hitT = { -100f, -100f, -100f, -100f };
        private readonly int[] comboN = new int[MaxF];
        private readonly float[] comboLast = { -100f, -100f, -100f, -100f };
        private readonly float[] comboShow = { -100f, -100f, -100f, -100f };
        // チームごと（0 = 自分のチーム、1 = 相手のチーム）
        private readonly int[] lastScore = new int[2];
        private readonly float[] starT = { -100f, -100f };
        private string lastMsg;
        private float lastRoundTimer, bannerT0 = -100f, resultT0 = -100f;
        // 称号と通算の勝ち数の文字（勝ち数が変わったときだけ作り直す）
        private int recordWins = -1;
        private string recordText, resultRecord, resultTitle;

        public GameGui(GameRoot root)
        {
            this.root = root;
            cChalk = Prim.Hex(ViewConfig.C_CHALK);
            cP1 = Prim.Hex(ViewConfig.C_P1);
            cP2 = Prim.Hex(ViewConfig.C_P2);
            cDim = Prim.Hex(ViewConfig.C_CHALK, ViewConfig.DIM_ALPHA);
            cShield = Prim.Hex(ViewConfig.C_SHIELD);
            cBolt = Prim.Hex(ViewConfig.C_BOLT);
            for (int i = 0; i < 3; i++)
            {
                CharaId c = (CharaId)i;
                p1Names[i] = "あなた（" + CharaTable.Name(c) + "）";
                charaNotes[i] = CharaTable.Name(c) + "：" + CharaTable.Note(c);
            }
            for (int i = 0; i < 3; i++) cpuNames[i] = "CPU（" + AiTable.DIFFICULTY_NAMES[i] + "）";
            for (int i = 0; i < hitTexts.Length; i++) hitTexts[i] = i + " HIT!";
        }

        private static string[] Glyphs(string t)
        {
            string[] g = new string[t.Length];
            for (int i = 0; i < t.Length; i++) g[i] = t[i].ToString();
            return g;
        }

        /// <summary>CSS の px を画面のピクセルに</summary>
        private float P(float v) { return v * px; }

        /// <summary>drawUI の「v * s」を画面のピクセルに</summary>
        private float S(float v) { return v * s * px; }

        /// <summary>CSS の clamp(min px, vw, max px) を画面のピクセルに</summary>
        private float Vw(float min, float vw, float max) { return Mathf.Clamp(cssW * vw / 100f, min, max) * px; }

        /// <summary>CSS の clamp(min px, vh, max px) を画面のピクセルに</summary>
        private float Vh(float min, float vh, float max) { return Mathf.Clamp(cssH * vh / 100f, min, max) * px; }

        /// <summary>「調整」を開く（開発用の入口 GameRoot.OpenDevScreen から）</summary>
        public void OpenTune() { tuneOpen = true; }

        /// <summary>タッチのときは、ボタンの高さを 44pt 以上にする（指で押せる大きさ。2026-12-03 開始画面の収まり）</summary>
        private float TouchMin(float h) { return InputReader.TouchUI ? Mathf.Max(h, P(44f)) : h; }

        /// <summary>セーフエリアのよけ幅（左・右・上・下。画面のピクセル）。Draw のはじめに決める</summary>
        private float safeL, safeR, safeT, safeB;
        /// <summary>セーフエリアの幅・高さ</summary>
        private float SafeW { get { return SW - safeL - safeR; } }
        private float SafeH { get { return SH - safeT - safeB; } }

        public void Draw()
        {
            if (st == null) st = new ChalkStyle();
            paint = Event.current.type == EventType.Repaint;
            SW = Screen.width;
            SH = Screen.height;
            // セーフエリア（切り欠き・ホームバーをよけた所）。左上が原点のピクセルにした、上下左右のよけ幅（2026-12-03 開始画面の収まり）
            Rect sa = Screen.safeArea;
            if (sa.width <= 0f || sa.height <= 0f) sa = new Rect(0f, 0f, SW, SH);
            safeL = Mathf.Clamp(sa.xMin, 0f, SW * 0.25f);
            safeR = Mathf.Clamp(SW - sa.xMax, 0f, SW * 0.25f);
            safeT = Mathf.Clamp(SH - sa.yMax, 0f, SH * 0.25f);
            safeB = Mathf.Clamp(sa.yMin, 0f, SH * 0.25f);
            px = ChalkStyle.CssPx();
            cssW = SW / px;
            cssH = SH / px;
            s = Mathf.Clamp(Mathf.Min(cssW, cssH * ViewConfig.HUD_ASPECT) / ViewConfig.HUD_BASE, ViewConfig.HUD_MIN, ViewConfig.HUD_MAX);
            now = Time.unscaledTime;
            action = UiAction.None;

            Sim sim = root.Match;
            if (Time.frameCount != frame)
            {
                frame = Time.frameCount;
                OnFrame(sim);
            }

            if (root.State != AppState.Title) homeSettings = false;
            bool settingsShown = (root.State == AppState.Play && root.Paused) || (root.State == AppState.Title && homeSettings);
            if (!settingsShown)
            {
                tuneOpen = false;
                tuneDrag = -1;
            }
            if (root.State != AppState.Title && sim != null) DrawHud(sim);
            if (root.State == AppState.Title) DrawTitle();
            else if (root.State == AppState.Play && root.Paused) DrawMenu();
            else if (root.State == AppState.Result && sim != null) DrawResult(sim);

            if (!InputReader.Available && paint)
            {
                Txt("Input System が使えへん：Project Settings > Player > Active Input Handling を「Input System Package (New)」か「Both」にしてな",
                    SW / 2f, SH - safeB - S(40f), S(14f), cP2, TextAnchor.MiddleCenter);
            }

            // ボタンの結果は描き終えてから反映する（描いている途中で画面が変わると IMGUI のならびがくずれるため）
            UiAction a = action;
            action = UiAction.None;
            switch (a)
            {
                case UiAction.Start0: root.StartMatch(0); break;
                case UiAction.Start1: root.StartMatch(1); break;
                case UiAction.Start2: root.StartMatch(2); break;
                case UiAction.Mode1: root.SetTeamSize(1); break;
                case UiAction.Mode2: root.SetTeamSize(2); break;
                case UiAction.CharaKen: root.SetChara(CharaId.Ken); break;
                case UiAction.CharaYumi: root.SetChara(CharaId.Yumi); break;
                case UiAction.CharaSumi: root.SetChara(CharaId.Sumi); break;
                case UiAction.Skin: if (pendingSkin != null) Skins.Current = pendingSkin; break;
                case UiAction.Weapon: if (!root.PickWeapon(pendingWeaponLv)) weaponMsgT = now; break;
                case UiAction.SetElement: Elements.Current = pendingElement; break;
                case UiAction.ToggleAim: root.ToggleAim(); break;
                case UiAction.ToggleLook: MangaLook.On = !MangaLook.On; break;
                case UiAction.Resume: root.CloseMenu(); break;
                case UiAction.Quit: root.QuitMatch(); break;
                case UiAction.Again: root.Again(); break;
                case UiAction.Title: root.BackToTitle(); break;
                case UiAction.Menu: root.OpenMenu(); break;
                case UiAction.ToggleLockOn: root.ToggleLockOn(); break;
                case UiAction.ToggleHaptics: root.ToggleHaptics(); break;
                case UiAction.Practice: root.StartPractice(); break;
                case UiAction.PracticeKi: root.TogglePracticeKi(); break;
                case UiAction.PracticeDummy: root.CyclePracticeDummy(); break;
                case UiAction.TuneOpen: tuneOpen = true; break;
                case UiAction.TuneClose:
                    tuneOpen = false;
                    tuneDrag = -1;
                    PadSettings.Save();
                    break;
                case UiAction.TuneReset: PadSettings.ResetAll(); break;
                case UiAction.ToggleControl: root.ToggleControlMode(); break;
                case UiAction.HomeSettingsOpen:
                    homeSettings = true;
                    titleScroll = 0f;
                    break;
                case UiAction.HomeSettingsClose:
                    homeSettings = false;
                    titleScroll = 0f;
                    PadSettings.Save();
                    break;
            }
        }

        // ================= コマごとの記録（JS にない見た目：減った分・ゆれ・HIT 数・一本の文字）=================

        private void OnFrame(Sim sim)
        {
            AppState state = root.State;
            if (state == AppState.Result && lastState != AppState.Result)
            {
                resultT0 = now;
                // 勝ちを数えた試合だけ、通算の勝ち数と（あれば）新しい称号を出す
                resultRecord = root.WinCounted ? RecordText(WinRecord.Wins, false) : null;
                resultTitle = root.NewTitle != null ? Y + "称号「" + root.NewTitle + "」をもらったで！" + E : null;
                resultPts = root.LastReward > 0 ? "+" + root.LastReward + " ポイント（持っているポイント " + ProfileStore.Current.Points + "）" : null;
            }
            if (state == AppState.Title && lastState != AppState.Title) titleScroll = 0f;
            bool menuNow = state == AppState.Play && root.Paused;
            if (menuNow != lastMenu || tuneOpen != lastTune) titleScroll = 0f; // メニュー・調整を開いたら上から
            lastMenu = menuNow;
            lastTune = tuneOpen;
            lastState = state;
            if (sim == null) return;

            if (sim != lastSim)
            {
                lastSim = sim;
                for (int i = 0; i < MaxF; i++)
                {
                    prevHp[i] = i < sim.Fighters.Length ? sim.Fighters[i].Hp : 0f;
                    trail[i] = prevHp[i];
                    trailHold[i] = 0f;
                    hitT[i] = comboLast[i] = comboShow[i] = -100f;
                    comboN[i] = 0;
                }
                for (int i = 0; i < 2; i++)
                {
                    starT[i] = -100f;
                    lastScore[i] = sim.Score[i];
                }
                lastMsg = null;
                lastRoundTimer = 0f;
            }

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < sim.Fighters.Length && i < MaxF; i++)
            {
                Fighter f = sim.Fighters[i];
                float hp = f.Hp;
                if (hp < prevHp[i] - 0.01f)
                {
                    // i が当たった
                    trail[i] = Mathf.Max(trail[i], prevHp[i]);
                    trailHold[i] = now + TrailDelay;
                    hitT[i] = now;
                }
                else if (hp > prevHp[i] + 0.01f)
                {
                    // ラウンドのはじめで体力が戻った
                    trail[i] = hp;
                }
                if (now >= trailHold[i]) trail[i] = Mathf.MoveTowards(trail[i], hp, f.MaxHp * TrailSpeed * dt);
                if (trail[i] < hp) trail[i] = hp;
                prevHp[i] = hp;
            }
            for (int i = 0; i < 2; i++)
            {
                if (sim.Score[i] > lastScore[i]) starT[i] = now;
                lastScore[i] = sim.Score[i];
            }

            if (sim.RoundTimer > 0f && (sim.RoundMsg != lastMsg || sim.RoundTimer > lastRoundTimer + 0.01f)) bannerT0 = now;
            lastMsg = sim.RoundMsg;
            lastRoundTimer = sim.RoundTimer;
        }

        // ================= 描く道具（JS: txt・bar）=================

        /// <summary>文字（JS: txt）。y は文字のまん中。bold = false は JS の weight = 'normal'</summary>
        private void Txt(string t, float x, float y, float size, Color c, TextAnchor align, bool bold = true)
        {
            if (!paint) return;
            GUIStyle ls = bold ? st.Bold : st.Normal;
            ls.fontSize = ChalkStyle.FontSize(size);
            ls.alignment = align;
            float h = size * 2f, w = 4000f; // 見た目だけ（文字が入る箱の大きさ）
            Rect r;
            if (align == TextAnchor.MiddleLeft) r = new Rect(x, y - h / 2f, w, h);
            else if (align == TextAnchor.MiddleRight) r = new Rect(x - w, y - h / 2f, w, h);
            else r = new Rect(x - w / 2f, y - h / 2f, w, h);
            Color old = GUI.color;
            GUI.color = old * c;
            GUI.Label(r, t, ls);
            GUI.color = old;
        }

        /// <summary>
        /// 大きさの変わる文字（見た目だけ）。k 倍で描く。フォントは大きめ（MaxFont まで）で作って縮めるので、ぼやけにくい。
        /// shadow なら少し右下に暗いかげを付ける
        /// </summary>
        private void TxtScaled(string t, float x, float y, float size, Color c, float k, float peak, bool shadow)
        {
            if (!paint || k <= 0f) return;
            float fsz = Mathf.Min(size * peak, MaxFont);
            Matrix4x4 m = GUI.matrix;
            GUIUtility.ScaleAroundPivot(new Vector2(size * k / fsz, size * k / fsz), new Vector2(x, y));
            if (shadow)
            {
                float o = fsz * 0.05f;
                Txt(t, x + o, y + o, fsz, new Color(0f, 0f, 0f, 0.45f * c.a), TextAnchor.MiddleCenter);
            }
            Txt(t, x, y, fsz, c, TextAnchor.MiddleCenter);
            GUI.matrix = m;
        }

        /// <summary>字と字の間をあけた文字（CSS: letter-spacing。em は文字の大きさに対する割合）。まん中が cx</summary>
        private void SpacedTxt(string[] g, float cx, float cy, float size, Color c, float em)
        {
            if (!paint) return;
            float sp = size * em, total = 0f;
            for (int i = 0; i < g.Length; i++) total += st.Width(g[i], size, true) + sp; // CSS と同じく最後の字のうしろにもあく
            float x = cx - total / 2f;
            for (int i = 0; i < g.Length; i++)
            {
                Txt(g[i], x, cy, size, c, TextAnchor.MiddleLeft);
                x += st.Width(g[i], size, true) + sp;
            }
        }

        private string[] GlyphsOf(string t)
        {
            string[] g;
            if (!glyphCache.TryGetValue(t, out g))
            {
                g = Glyphs(t);
                glyphCache[t] = g;
            }
            return g;
        }

        private static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color old = GUI.color;
            GUI.color = old * c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>枠だけ（JS: strokeRect）。線は四角のふちの上にまたがる</summary>
        private void StrokeRect(float x, float y, float w, float h, float lw, Color c)
        {
            Fill(new Rect(x - lw / 2f, y - lw / 2f, w + lw, lw), c);
            Fill(new Rect(x - lw / 2f, y + h - lw / 2f, w + lw, lw), c);
            Fill(new Rect(x - lw / 2f, y + lw / 2f, lw, h - lw), c);
            Fill(new Rect(x + w - lw / 2f, y + lw / 2f, lw, h - lw), c);
        }

        /// <summary>バー（JS: bar）。ふちはチョークの白、right なら右から減る</summary>
        private void Bar(float x, float y, float w, float h, float v, Color color, bool right)
        {
            StrokeRect(x, y, w, h, P(2f), cChalk); // JS: u.lineWidth = 2
            float fw = w * Mathf.Clamp01(v);
            Fill(new Rect(right ? x + w - fw : x, y, fw, h), color);
        }

        /// <summary>
        /// 体力のバー（JS: bar）。見た目だけ足したもの：減った分が少しの間白く残ってから縮む、当たった直後にバーが白く光る
        /// </summary>
        private void HpBar(float x, float y, float w, float h, Fighter f, int i, Color color, bool right)
        {
            StrokeRect(x, y, w, h, P(2f), cChalk);
            float v = Mathf.Clamp01(f.Hp / f.MaxHp), tv = Mathf.Clamp01(trail[i] / f.MaxHp);
            if (tv > v)
            {
                float tw = w * tv;
                Fill(new Rect(right ? x + w - tw : x, y, tw, h), new Color(1f, 1f, 1f, 0.85f));
            }
            float fl = 1f - (now - hitT[i]) / FlashTime;
            Color c = fl > 0f ? Color.Lerp(color, Color.white, Mathf.Clamp01(fl) * 0.8f) : color;
            float fw = w * v;
            Fill(new Rect(right ? x + w - fw : x, y, fw, h), c);
        }

        /// <summary>当たったときのゆれ（見た目だけ）。i = 当たった側</summary>
        private Vector2 Shake(int i)
        {
            float t = now - hitT[i];
            if (t < 0f || t > ShakeTime) return Vector2.zero;
            float amp = P(ShakeAmp) * (1f - t / ShakeTime);
            return new Vector2(Mathf.Sin(t * 95f) * amp, Mathf.Cos(t * 73f) * amp * 0.6f);
        }

        /// <summary>線を1本（回した細い四角で描く）。round なら両はしを丸くする（JS: lineCap = 'round'）</summary>
        private void Line(Vector2 a, Vector2 b, float width, Color c, bool round)
        {
            if (!paint) return;
            Vector2 d = b - a;
            float len = d.magnitude;
            if (round)
            {
                st.Disc(a, width / 2f, c);
                st.Disc(b, width / 2f, c);
            }
            if (len < 0.01f) return;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - width / 2f, len, width), c);
            GUI.matrix = m;
        }

        /// <summary>
        /// HTML のボタン（CSS: button・#charaRow button・.optBtn）。ふちは角の丸い線、中はすけている。
        /// マウスが上にあると黄色（CSS: button:hover）。押したら true
        /// </summary>
        private bool Btn(Rect r, string text, float fsz, BtnKind kind, bool on)
        {
            bool hit = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (!paint) return hit;
            bool hover = !InputReader.IsLocked && !InputReader.TouchUI && r.Contains(Event.current.mousePosition);
            float op = 1f;
            Color col = hover ? cP1 : cChalk;
            if (kind == BtnKind.Row) op = on ? 1f : 0.6f;
            if (kind == BtnKind.Opt)
            {
                op = on ? 1f : 0.55f;
                if (on) col = cP1;
            }
            Color old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * op);
            if (kind == BtnKind.Opt)
            {
                if (on) st.FillRound(r, Mathf.Floor(r.height / 2f) - 1f, OptOnBg);
                st.DashedPill(r, P(2f), col);
            }
            else
            {
                st.Frame(r, P(BtnRadius), P(3f), col);
                // #charaRow button.on { outline: 3px solid var(--p1) }（ふちの外がわ）
                if (kind == BtnKind.Row && on)
                {
                    float o = P(3f);
                    st.Frame(new Rect(r.x - o, r.y - o, r.width + o * 2f, r.height + o * 2f), P(BtnRadius) + o, o, cP1);
                }
            }
            Txt(text, r.center.x, r.center.y, fsz, col, TextAnchor.MiddleCenter);
            GUI.color = old;
            return hit;
        }

        // ================= ゲーム中の表示（JS: drawUI）=================

        private void DrawHud(Sim sim)
        {
            Fighter p = sim.P1, c = sim.P2;
            bool touch = InputReader.TouchUI;
            if (paint)
            {
                // 左右は切り欠きをよけ、上はセーフエリアの上から（2026-12-03 開始画面の収まり）
                float pad0 = P(ViewConfig.HUD_PAD), pad = safeL + pad0, padR = safeR + pad0, top = safeT;
                float bw = P(Mathf.Min(SafeW / px * ViewConfig.HUD_BAR_W_RATIO, ViewConfig.HUD_BAR_W_MAX));
                float kw = bw * ViewConfig.HUD_KI_W;
                Vector2 o1 = Shake(0), o2 = Shake(1);
                Txt(HudName(p), pad + o1.x, top + S(22f) + o1.y, S(20f), cP1, TextAnchor.MiddleLeft);
                Txt(sim.Practice != null ? "れんしゅう" : cpuNames[Mathf.Clamp(sim.Difficulty, 0, 2)], SW - padR + o2.x, top + S(22f) + o2.y, S(20f), cP2, TextAnchor.MiddleRight);
                HpBar(pad + o1.x, top + S(38f) + o1.y, bw, S(16f), p, 0, cP1, false);
                bool foe = !sim.FoeAbsent; // 練習の相手なし：相手の体力と気は出さない
                if (foe) HpBar(SW - padR - bw + o2.x, top + S(38f) + o2.y, bw, S(16f), c, 1, cP2, true);
                Bar(pad, top + S(60f), kw, S(8f), p.Ki / Rules.KI_MAX, p.Ki >= Rules.SKILL_COST ? cShield : cDim, false);
                if (foe) Bar(SW - padR - kw, top + S(60f), kw, S(8f), c.Ki / Rules.KI_MAX, c.Ki >= Rules.SKILL_COST ? cShield : cDim, true);
                // 気 50 のしるし（JS と同じく自分のバーだけ）
                Fill(new Rect(pad + kw * (Rules.SKILL_COST / Rules.KI_MAX), top + S(57f), P(2f), S(14f)), cChalk);
                Txt("気", pad + kw + P(8f), top + S(64f), S(14f), cChalk, TextAnchor.MiddleLeft);
                for (int i = 0; i < Rules.WIN_POINTS && sim.Practice == null; i++)
                {
                    DrawStar(0, i, i < sim.Score[0], SW / 2f - S(40f) - i * S(26f), cP1);
                    DrawStar(1, i, i < sim.Score[1], SW / 2f + S(40f) + i * S(26f), cP2);
                }
                Txt("VS", SW / 2f, S(46f), S(18f), cChalk, TextAnchor.MiddleCenter);
                if (sim.Practice != null) DrawPracticeStats();

                // チーム戦（JS にない）：味方と、相手の2人目の体力を小さいバーで出す
                bool team = sim.TeamSize > 1;
                if (team)
                {
                    Fighter ally = sim.Fighters[2], c2 = sim.Fighters[3];
                    float sbw = bw * 0.6f, sy = S(76f), sbh = S(10f), nw = S(58f);
                    Vector2 o3 = Shake(2), o4 = Shake(3);
                    Txt("なかま", pad + o3.x, sy + sbh / 2f + o3.y, S(13f), cP1, TextAnchor.MiddleLeft);
                    HpBar(pad + nw + o3.x, sy + o3.y, sbw, sbh, ally, 2, cP1, false);
                    Txt("CPU 2", SW - pad + o4.x, sy + sbh / 2f + o4.y, S(13f), cP2, TextAnchor.MiddleRight);
                    HpBar(SW - pad - nw - sbw + o4.x, sy + o4.y, sbw, sbh, c2, 3, cP2, true);
                    // 自分だけ倒れて、味方がまだ戦っている間
                    if (p.Ko && !sim.RoundOver)
                        Txt("やられた… なかまにまかせるで！", SW / 2f, SH * 0.3f, S(22f), cP2, TextAnchor.MiddleCenter);
                }
                // 持っている間の操作のしるし（練習でも試合でも。2026-12-03）
                if (p.Holding) Txt(HoldHint, SW / 2f, S(92f), S(15f), cChalk, TextAnchor.MiddleCenter);

                // 自分が当たったとき、画面のふちを赤く（見た目だけ）
                float et = now - hitT[0];
                if (et >= 0f && et < EdgeTime)
                {
                    Color ec = cP2;
                    ec.a = 0.4f * (1f - et / EdgeTime);
                    float ew = P(EdgeWidth);
                    Fill(new Rect(0f, 0f, SW, ew), ec);
                    Fill(new Rect(0f, SH - ew, SW, ew), ec);
                    Fill(new Rect(0f, ew, ew, SH - ew * 2f), ec);
                    Fill(new Rect(SW - ew, ew, ew, SH - ew * 2f), ec);
                }

                Camera cam = root.CamRig.Cam;
                DrawEnemyArrow(cam, c);
                if (team) DrawEnemyArrow(cam, sim.Fighters[3]);
                DrawPopups(cam);
                DrawCombos(cam, sim);
                DrawStroke(p);
                DrawCommands(p, pad, touch, team ? S(14f) : 0f); // チーム戦では味方のバーの分だけ下げる
                DrawDodgeHint(sim, p, touch);

                // 照準の点（JS: if (!touchUI) arc(SW/2, SH/2, 2.5)）
                if (!touch) DrawCrosshair();
                if (!touch && !InputReader.IsLocked)
                    Txt("クリックでマウス操作（Escでメニュー）　Q押しながら描く", SW / 2f, SH - safeB - P(22f), S(14f), cDim, TextAnchor.MiddleCenter);

                DrawRoundBanner(sim);
                DrawPadToast();
            }
            DrawMenuButton();
        }

        /// <summary>ゲーム中の自分の名前。武器が 2 段目より上なら段も出す（「あなた（剣士 Lv3）」。JS にない）</summary>
        private string HudName(Fighter p)
        {
            int ci = (int)p.Chara; // 手元の確認用：キャラが3人（剣士・弓使い・墨）になったので番号で引く
            if (p.WeaponLv <= 1) return p1Names[ci];
            int key = ci * 16 + p.WeaponLv;
            if (key != hudNameKey)
            {
                hudNameKey = key;
                hudName = "あなた（" + CharaTable.Name(p.Chara) + " Lv" + p.WeaponLv + "）";
            }
            return hudName;
        }

        /// <summary>
        /// 照準（JS は点 1 つ）。Unity 版は肩ごしのカメラに合わせて、まん中をあけた細い十字（自分の色）と、まん中の小さな点
        /// </summary>
        private void DrawCrosshair()
        {
            float cx = SW / 2f, cy = SH / 2f, gap = P(5f), len = P(9f), th = Mathf.Max(1f, P(2f));
            Color c = new Color(cP1.r, cP1.g, cP1.b, 0.9f);
            Fill(new Rect(cx - gap - len, cy - th / 2f, len, th), c);
            Fill(new Rect(cx + gap, cy - th / 2f, len, th), c);
            Fill(new Rect(cx - th / 2f, cy - gap - len, th, len), c);
            Fill(new Rect(cx - th / 2f, cy + gap, th, len), c);
            st.Disc(new Vector2(cx, cy), P(1.5f), new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f));
        }

        /// <summary>練習（サンドバッグ）：続けて当てたダメージの合計・最後の1発・いちばん大きかった合計を、上のまん中に出す</summary>
        private void DrawPracticeStats()
        {
            float fs = S(16f), y = S(76f);
            string t = root.PracticeHits > 0
                ? "合計 " + Mathf.RoundToInt(root.PracticeSum) + "（" + root.PracticeHits + "ヒット）　最後 " + Mathf.RoundToInt(root.PracticeLast)
                : "サンドバッグ：好きに当ててな";
            float w = st.Width(t, fs, true) + P(20f), h = fs * 1.6f;
            Fill(new Rect(SW / 2f - w / 2f, y - h / 2f, w, h), PanelBg);
            Txt(t, SW / 2f, y, fs, cChalk, TextAnchor.MiddleCenter);
            if (root.PracticeBest > 0f) Txt("最高 " + Mathf.RoundToInt(root.PracticeBest), SW / 2f, y + h * 0.95f, fs * 0.8f, cDim, TextAnchor.MiddleCenter);
        }

        /// <summary>技パッドで何と見分けたか（PadToast）を下のまん中に短く出す。ふわっと消える</summary>
        private void DrawPadToast()
        {
            if (root.State != AppState.Play || root.Paused) return;
            string t = PadToast.Text;
            if (string.IsNullOrEmpty(t)) return;
            float a = now - PadToast.ShownAt;
            if (a < 0f || a > PadToast.Life) return;
            float alpha = a < PadToast.Life * 0.6f ? 1f : 1f - (a - PadToast.Life * 0.6f) / (PadToast.Life * 0.4f);
            float fs = S(20f), y = SH * 0.86f;
            float w = st.Width(t, fs, true) + P(24f), h = fs * 1.6f;
            Fill(new Rect(SW / 2f - w / 2f, y - h / 2f, w, h), new Color(PanelBg.r, PanelBg.g, PanelBg.b, PanelBg.a * alpha));
            Txt(t, SW / 2f, y, fs, new Color(cP1.r, cP1.g, cP1.b, alpha), TextAnchor.MiddleCenter);
        }

        /// <summary>星（JS: txt('★' / '☆')）。とったばかりの星は大きいところから縮む（見た目だけ）</summary>
        private void DrawStar(int side, int i, bool got, float x, Color col)
        {
            string t = got ? "★" : "☆";
            float a = now - starT[side];
            if (got && i == lastScore[side] - 1 && a >= 0f && a < StarIn)
            {
                float e = 1f - a / StarIn;
                TxtScaled(t, x, S(46f), S(22f), col, 1f + (StarPeak - 1f) * e * e * e, StarPeak, false);
                return;
            }
            Txt(t, x, S(46f), S(22f), col, TextAnchor.MiddleCenter);
        }

        /// <summary>「≡ メニュー（Esc）」ボタン（HTML: #menuBtn）。試合中だけ。押したらメニュー（JS: menuBtn の click → openMenu）</summary>
        private void DrawMenuButton()
        {
            if (root.State != AppState.Play) return;
            float fsz = Vw(11f, 1.5f, 15f);
            float w = st.Width(MenuBtnText, fsz, true) + P(12f * 2f + 2f * 2f); // padding: 4px 12px、border 2px
            float h = TouchMin(fsz * LineNormal + P(4f * 2f + 2f * 2f)); // タッチでは 44pt 以上
            Rect r = new Rect(SW / 2f - w / 2f, safeT + Vh(52f, 9f, 84f), w, h);
            if (root.Paused) return;
            menuRect = r;
            menuFrame = Time.frameCount;
            // カーソルを固定する前に開けるように、押した瞬間に開く（離すのを待たない）
            Event ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition))
            {
                action = UiAction.Menu;
                ev.Use();
                return;
            }
            if (!paint) return;
            bool hover = !InputReader.IsLocked && !InputReader.TouchUI && r.Contains(ev.mousePosition);
            Color col = hover ? cP1 : cChalk;
            Color old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * 0.85f); // opacity: 0.85
            st.FillRound(r, P(BtnRadius), PanelBg);
            st.Frame(r, P(BtnRadius), P(2f), col);
            Txt(MenuBtnText, r.center.x, r.center.y, fsz, col, TextAnchor.MiddleCenter);
            GUI.color = old;
        }

        /// <summary>相手が画面の外なら矢印で知らせる（JS: drawUI の三角）</summary>
        private void DrawEnemyArrow(Camera cam, Fighter c)
        {
            if (c.Ko) return;
            Vector3 vp = cam.WorldToViewportPoint(new Vector3(c.Pos.x, c.Pos.y + 1.2f, c.Pos.z)); // JS: c.pos.y + 1.2
            float nx = vp.x * 2f - 1f, ny = vp.y * 2f - 1f;
            bool behind = vp.z < 0f;
            if (!behind && Mathf.Abs(nx) <= 1f && Mathf.Abs(ny) <= 1f) return;
            if (behind)
            {
                nx = -nx;
                ny = -ny;
            }
            float ang = Mathf.Atan2(-ny, nx);
            float ex = SW / 2f + Mathf.Cos(ang) * SW * 0.4f, ey = SH / 2f + Mathf.Sin(ang) * SH * 0.38f; // JS: SW * 0.4, SH * 0.38
            st.Arrow(new Vector2(ex, ey), ang, px, cP2);
        }

        /// <summary>ポップアップ（JS: drawUI の popups。globalAlpha = min(1, life * 2)、大きさ size * s）</summary>
        private void DrawPopups(Camera cam)
        {
            List<Popups.Item> items = root.PopupList.Items;
            for (int i = 0; i < items.Count; i++)
            {
                Popups.Item it = items[i];
                Vector3 sp = cam.WorldToScreenPoint(it.P);
                if (sp.z < 0f) continue;
                Color col = it.Color;
                col.a *= Popups.Alpha(it.Life);
                Txt(it.Text, sp.x, SH - sp.y, S(it.Size), col, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>
        /// 「2 HIT!」「3 HIT!」（見た目だけ。JS にない）。同じ側が続けて当てたとき（FxConfig.COMBO_GAP 秒以内）、当たった側の頭の上に出す。
        /// 出たときは大きく、すぐ縮む
        /// </summary>
        private void DrawCombos(Camera cam, Sim sim)
        {
            for (int atk = 0; atk < sim.Fighters.Length && atk < MaxF; atk++)
            {
                // 数えるのは GameRoot（Core の当たりのイベントから。2つ同時の当たりも、受けた側の続きが切れるのも正しく数える）
                int cn = root.ComboCount(atk);
                if (cn != comboN[atk])
                {
                    comboN[atk] = cn;
                    if (cn >= 2) comboShow[atk] = now;
                }
                comboLast[atk] = root.ComboLastHit(atk);
                if (comboN[atk] < 2) continue;
                float age = now - comboShow[atk], idle = now - comboLast[atk];
                if (age < 0f || idle > ComboGap + ComboFade) continue;
                int vid = root.ComboVictim(atk); // 最後に当てた相手（チーム戦では相手が2人いる）
                if (vid < 0 || vid >= sim.Fighters.Length) continue;
                Fighter v = sim.Fighters[vid];
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(v.Pos.x, v.Pos.y + 3.5f, v.Pos.z));
                if (sp.z < 0f) continue;
                float a = idle > ComboGap ? 1f - (idle - ComboGap) / ComboFade : 1f;
                float e = Mathf.Clamp01(1f - age / 0.15f);
                Color col = Sim.TeamOf(atk) == 0 ? cP1 : cP2;
                col.a *= Mathf.Clamp01(a);
                int n = Mathf.Min(comboN[atk], hitTexts.Length - 1);
                float x = sp.x + S(46f), y = SH - sp.y - S(10f);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-8f, new Vector2(x, y));
                TxtScaled(hitTexts[n], x, y, S(30f), col, 1f + 0.8f * e * e, 1.8f, true);
                GUI.matrix = m;
            }
        }

        /// <summary>描いている線（JS: lineWidth 6、丸いはし、globalAlpha 0.9）と、描き方のヒント</summary>
        private void DrawStroke(Fighter p)
        {
            InputReader rd = root.Reader;
            if (rd.StrokeActive && rd.Stroke.Count > 1)
            {
                Color lc = p.Ki >= Rules.SKILL_COST ? cP1 : cDim;
                lc.a *= ViewConfig.STROKE_ALPHA;
                float w = P(ViewConfig.STROKE_WIDTH);
                for (int i = 1; i < rd.Stroke.Count; i++)
                {
                    Vec2 a = rd.Stroke[i - 1], b = rd.Stroke[i];
                    Line(new Vector2(a.x, a.y), new Vector2(b.x, b.y), w, lc, false);
                    st.Disc(new Vector2(b.x, b.y), w / 2f, lc); // つなぎ目を丸く（JS: lineJoin = 'round'）
                }
                Vec2 f0 = rd.Stroke[0];
                st.Disc(new Vector2(f0.x, f0.y), w / 2f, lc);
            }
            if (rd.StrokeActive && rd.Stroke.Count > GestureConfig.DRAWING_MIN_POINTS)
                Txt("まっすぐ＝砲　まる＝シールド　ジグザグ＝いなずま", SW / 2f, SH * 0.2f, S(16f), cP1, TextAnchor.MiddleCenter);
        }

        /// <summary>よけ方のヒント：いなずまの輪の中にいる／チョーク砲がこっちに向かってきているとき（JS: drawUI）</summary>
        private void DrawDodgeHint(Sim sim, Fighter p, bool touch)
        {
            if (sim.RoundOver || p.Ko) return;
            bool inBolt = false;
            for (int i = 0; i < sim.Bolts.Count; i++)
            {
                Bolt b = sim.Bolts[i];
                if (Sim.TeamOf(b.Owner) != 0 && !b.Struck && Mathf.Sqrt((b.X - p.Pos.x) * (b.X - p.Pos.x) + (b.Z - p.Pos.z) * (b.Z - p.Pos.z)) < ViewConfig.HINT_BOLT_R) inBolt = true;
            }
            bool shot = false;
            for (int i = 0; i < sim.Bullets.Count; i++)
            {
                Bullet b = sim.Bullets[i];
                if (Sim.TeamOf(b.Owner) == 0 || b.Kind != HitKind.Line) continue;
                float dx = p.Pos.x - b.Pos.x, dz = p.Pos.z - b.Pos.z;
                if (dx * dx + dz * dz < ViewConfig.HINT_SHOT_R2 && dx * b.V.x + dz * b.V.z > 0f) shot = true;
            }
            if ((inBolt || shot) && Mathf.Sin(now * 1000f / ViewConfig.HINT_BLINK_MS) > ViewConfig.HINT_BLINK_TH)
            {
                if (touch) Txt("左スティックをはじいてよけろ！", SW / 2f, SH * 0.4f, S(24f), cBolt, TextAnchor.MiddleCenter);
                else Txt("Shift（ダッシュ）でよけろ！", SW / 2f, SH * 0.72f, S(24f), cBolt, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>
        /// 「ラウンド N」「一本！」（JS: roundTimer > 0 のとき、黒い帯 rgba(0,0,0,0.3) と 56 * s の文字）。
        /// 見た目だけ足したもの：帯が開く、文字が大きいところから縮んで止まる、一本のときは帯が一瞬白く光る
        /// </summary>
        private void DrawRoundBanner(Sim sim)
        {
            if (sim.RoundTimer <= 0f) return;
            string msg = sim.RoundMsg;
            bool ippon = msg.StartsWith("一本", System.StringComparison.Ordinal);
            float a = Mathf.Max(0f, now - bannerT0);
            float band = S(100f) * Mathf.SmoothStep(0.2f, 1f, Mathf.Clamp01(a / 0.15f));
            Fill(new Rect(0f, SH / 2f - band / 2f, SW, band), new Color(0f, 0f, 0f, 0.3f));
            if (ippon && a < 0.2f) Fill(new Rect(0f, SH / 2f - band / 2f, SW, band), new Color(1f, 1f, 1f, 0.45f * (1f - a / 0.2f)));
            float dur = ippon ? IpponIn : BannerIn, peak = ippon ? IpponPeak : BannerPeak;
            float e = 1f - Mathf.Clamp01(a / dur);
            Color col = msg == "一本とられた…" ? cP2 : cP1;
            col.a = Mathf.Clamp01(a / 0.08f);
            TxtScaled(msg, SW / 2f, SH / 2f, S(56f), col, 1f + (peak - 1f) * e * e * e, peak, ippon);
        }

        /// <summary>技の表（JS: drawCommands・paintCommands）</summary>
        private void DrawCommands(Fighter p, float pad, bool touch, float yShift)
        {
            float fs = touch ? Mathf.Max(P(9f), S(10f)) : Mathf.Max(P(11f), S(13f));
            float lh = fs * 1.55f, x0 = pad, y0 = safeT + S(84f) + yShift;
            bool canSkill = p.Ki >= Rules.SKILL_COST, canBig = p.Ki >= Rules.BIG_JUMP_COST;
            if (!root.ShowCmd)
            {
                Txt("H：技の表を出す", x0, y0 + lh / 2f, fs, cDim, TextAnchor.MiddleLeft, false);
                return;
            }
            bool yumi = p.Chara == CharaId.Yumi;
            bool sumi = p.Chara == CharaId.Sumi;
            bool btn = touch && PadSettings.Mode == ControlMode.Button;
            string[] cmds = btn ? SkillCmdBtn : touch ? SkillCmdTouch : SkillCmd;
            string[][] basics = btn ? (yumi ? BasicsYumiBtn : sumi ? BasicsSumiBtn : BasicsKenBtn)
                : touch ? (yumi ? BasicsYumiTouch : sumi ? BasicsSumiTouch : BasicsKenTouch)
                : (yumi ? BasicsYumi : sumi ? BasicsSumi : BasicsKen);

            // 幅：JS は fs * 19。Unity のフォントは字がやや広いので、いちばん長い行が入る幅にひろげる（左と右の間を fs だけあける）
            int key = ChalkStyle.FontSize(fs) * 16 + (yumi ? 1 : 0) + (touch ? 2 : 0) + (btn ? 4 : 0) + (sumi ? 8 : 0);
            if (key != cmdKey)
            {
                cmdKey = key;
                float gap = fs, right = P(16f), need = fs * 19f;
                need = Mathf.Max(need, st.Width("◆ 気の技（気が半分いる）", fs, true) + gap + right);
                for (int i = 0; i < 3; i++) need = Mathf.Max(need, fs * 2f + st.Width(cmds[i], fs, false) + gap + st.Width(SkillName[i], fs, true) + right);
                for (int i = 0; i < basics.Length; i++)
                    need = Mathf.Max(need, fs * 0.4f + st.Width(basics[i][0], fs, false) + gap + st.Width(basics[i][1], fs, true) + right);
                cmdW = Mathf.Ceil(need);
            }
            float w = cmdW, h = lh * (3 + basics.Length + 2) + P(10f);
            Fill(new Rect(x0 - P(6f), y0, w, h), PanelBg); // JS: rgba(10,22,16,0.55)
            float lw = P(1.5f);
            Color edge = new Color(cChalk.r, cChalk.g, cChalk.b, 0.35f); // JS: rgba(244,241,230,0.35)、lineWidth 1.5
            StrokeRect(x0 - P(6f), y0, w, h, lw, edge);
            float rx = x0 + w - P(16f);
            float y = y0 + lh * 0.75f;
            Txt(canSkill ? "◆ 気の技（今出せる！）" : "◆ 気の技（気が半分いる）", x0, y, fs, canSkill ? cP1 : cDim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < 3; i++)
            {
                Color col = canSkill ? cChalk : cDim;
                Glyph(SkillGlyph[i], x0 + fs * 0.8f, y, fs * 0.6f, canSkill ? cP1 : cDim);
                Txt(cmds[i], x0 + fs * 2f, y, fs, col, TextAnchor.MiddleLeft, false);
                Txt(SkillName[i], rx, y, fs, col, TextAnchor.MiddleRight);
                y += lh;
            }
            Txt("◆ きほん", x0, y, fs, cDim, TextAnchor.MiddleLeft);
            y += lh;
            for (int i = 0; i < basics.Length; i++)
            {
                bool dim = basics[i][1].StartsWith("大ジャンプ", System.StringComparison.Ordinal) && !canBig;
                Txt(basics[i][0], x0 + fs * 0.4f, y, fs, dim ? cDim : cChalk, TextAnchor.MiddleLeft, false);
                Txt(basics[i][1], rx, y, fs, dim ? cDim : cChalk, TextAnchor.MiddleRight);
                y += lh;
            }
            if (!touch) Txt("H：この表をかくす　Esc：メニュー・やめる", rx, y0 + h + fs, fs * 0.85f, cDim, TextAnchor.MiddleRight, false);
        }

        /// <summary>技の形の小さな絵（JS: glyph。lineWidth 2.5、丸いはし）</summary>
        private void Glyph(string kind, float x, float y, float r, Color c)
        {
            float lw = P(2.5f);
            if (kind == "line")
            {
                Line(new Vector2(x - r, y + r * 0.5f), new Vector2(x + r, y - r * 0.5f), lw, c, true);
            }
            else if (kind == "circle")
            {
                const int segs = 16; // 見た目だけ
                float a0 = 0.3f, a1 = Mathf.PI * 2f + 0.1f; // JS: arc(x, y, r * 0.8, 0.3, Math.PI * 2 + 0.1)
                for (int i = 0; i < segs; i++)
                {
                    float t0 = a0 + (a1 - a0) * i / segs, t1 = a0 + (a1 - a0) * (i + 1) / segs;
                    Line(new Vector2(x + Mathf.Cos(t0) * r * 0.8f, y + Mathf.Sin(t0) * r * 0.8f),
                         new Vector2(x + Mathf.Cos(t1) * r * 0.8f, y + Mathf.Sin(t1) * r * 0.8f), lw, c, i == 0 || i == segs - 1);
                    if (i > 0) st.Disc(new Vector2(x + Mathf.Cos(t0) * r * 0.8f, y + Mathf.Sin(t0) * r * 0.8f), lw / 2f, c);
                }
            }
            else
            {
                Vector2 p0 = new Vector2(x - r, y + r * 0.6f), p1 = new Vector2(x - r * 0.4f, y - r * 0.6f);
                Vector2 p2 = new Vector2(x + r * 0.2f, y + r * 0.6f), p3 = new Vector2(x + r, y - r * 0.6f);
                Line(p0, p1, lw, c, true);
                Line(p1, p2, lw, c, true);
                Line(p2, p3, lw, c, true);
            }
        }

        // ================= タイトル・メニュー・結果（HTML の .overlay）=================

        private void Overlay()
        {
            Fill(new Rect(0f, 0f, SW, SH), OverlayBg);
        }

        /// <summary>.how の幅（max-width: 900px、overlay の padding 16px）</summary>
        private float HowWidth()
        {
            return P(Mathf.Min(SafeW / px - OverlayPad * 2f, 900f));
        }

        /// <summary>.how の文字（行の高さ 1.7、折り返す）。高さを返す。draw = false ならはかるだけ</summary>
        private float HowBlock(string t, float y, float fsz, float alpha, bool draw)
        {
            float w = HowWidth();
            float h = st.WrapLines(t, fsz, w) * fsz * LineHow;
            if (draw && paint)
            {
                st.Wrap.fontSize = ChalkStyle.FontSize(fsz);
                Color old = GUI.color;
                GUI.color = old * new Color(cChalk.r, cChalk.g, cChalk.b, alpha);
                GUI.Label(new Rect(SW / 2f - w / 2f, y, w, h), t, st.Wrap);
                GUI.color = old;
            }
            return h;
        }

        /// <summary>
        /// 上から順にならべる（CSS: .overlay の flex column、gap 14px）。入りきるときは真ん中、入らないときはスクロール（タイトルだけ）
        /// </summary>
        private float ColumnTop(float contentH, bool scroll)
        {
            // セーフエリアの中に収める（2026-12-03 開始画面の収まり）
            float pad = P(OverlayPad);
            float avail = SafeH - pad * 2f;
            if (contentH <= avail)
            {
                titleScroll = 0f;
                return safeT + (SafeH - contentH) / 2f;
            }
            if (!scroll) return safeT + pad;
            Event ev = Event.current;
            float max = contentH - avail;
            if (ev.type == EventType.ScrollWheel)
            {
                titleScroll += ev.delta.y * P(16f);
                ev.Use();
            }
            else if (ev.type == EventType.MouseDrag && tuneDrag < 0) // 調整のスライダーを動かしている間は送らない
            {
                titleScroll -= ev.delta.y;
            }
            titleScroll = Mathf.Clamp(titleScroll, 0f, max);
            return safeT + pad - titleScroll;
        }

        private void DrawTitle()
        {
            Overlay();
            if (homeSettings)
            {
                // ホームの「設定」：エイム補助・ロックオン・振動・調整（オーナーの指示 2026-12-03）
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
            // セーフエリアに入りきらないときは、まず題字を小さくする（半分まで）。それでも入らなければ上下にずらせる
            titleShrink = 1f;
            float h = TitleColumn(0f, false);
            float avail = SafeH - P(OverlayPad) * 2f;
            if (h > avail)
            {
                float tf = Vw(44f, 9f, 110f);
                titleShrink = Mathf.Max(0.5f, 1f - (h - avail) / tf);
                h = TitleColumn(0f, false);
            }
            TitleColumn(ColumnTop(h, true), true);
            HomeSettingsCorner();
        }

        /// <summary>
        /// ホームの右上の「設定」ボタン（エイム補助・ロックオン・振動・調整をまとめた画面を開く）。
        /// タイトルの列の下に置くと横持ちの iPhone では流さないと見えないので、セーフエリアの右上の角に置いて、流しても動かさない
        /// </summary>
        private void HomeSettingsCorner()
        {
            const string T = "設定";
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            float w = st.Width(T, of, true) + P(14f * 2f + 2f * 2f);
            float pad = P(OverlayPad);
            Rect r = new Rect(SW - safeR - pad - w, safeT + pad, w, oh);
            if (Btn(r, T, of, BtnKind.Opt, false)) action = UiAction.HomeSettingsOpen;
        }

        /// <summary>ホームの「設定」を開いているか</summary>
        private bool homeSettings;

        /// <summary>開発用：ホームの「設定」を開く（シミュレータで撮るため）</summary>
        public void OpenHomeSettings() { homeSettings = true; }

        /// <summary>ホームの「設定」の画面。y から下へならべて、全体の高さを返す</summary>
        private float HomeSettingsColumn(float y0, bool draw)
        {
            float gap = P(OverlayGap), y = y0;
            float sf = Vw(18f, 3f, 36f);
            if (draw) SpacedTxt(GlyphsOf("せってい"), SW / 2f, y + sf * LineNormal / 2f, sf, cP1, 0.2f);
            y += sf * LineNormal + gap;
            y += AimButton(y, draw);
            if (InputReader.TouchUI) y += gap + LockOnButton(y, draw);
            y += gap + HapticsButton(y, draw);
            y += gap + OptButton(y, "調整（技パッド・ロックオン・テンポ）", false, UiAction.TuneOpen, draw);
            y += gap;
            float bf = Vw(18f, 2.6f, 28f), bh = TouchMin(bf * LineNormal + P(10f * 2f + 3f * 2f));
            if (draw)
            {
                float w = st.Width("もどる", bf, true) + P(26f * 2f + 3f * 2f);
                if (Btn(new Rect(SW / 2f - w / 2f, y, w, bh), "もどる", bf, BtnKind.Main, false)) action = UiAction.HomeSettingsClose;
            }
            y += bh;
            return y - y0;
        }

        /// <summary>題字（「チョーク決闘」）の大きさにかける数（画面が低いとき 1 より小さくする）</summary>
        private float titleShrink = 1f;

        /// <summary>タイトル（HTML: #titleScreen）。y から下へならべて、全体の高さを返す</summary>
        private float TitleColumn(float y0, bool draw)
        {
            float gap = P(OverlayGap), cx = SW / 2f, y = y0;

            // .title（clamp(44px, 9vw, 110px)、太字、letter-spacing 0.04em、line-height 1）
            float tf = Vw(44f, 9f, 110f) * titleShrink;
            if (draw) SpacedTxt(TitleGlyphs, cx, y + tf / 2f, tf, cChalk, 0.04f);
            y += tf + gap;

            // .sub（clamp(18px, 3vw, 36px)、黄色、letter-spacing 0.2em）
            float sf = Vw(18f, 3f, 36f);
            if (draw) SpacedTxt(SubGlyphs, cx, y + sf * LineNormal / 2f, sf, cP1, 0.2f);
            y += sf * LineNormal + gap;

            // .how（clamp(12px, 1.7vw, 18px)、opacity 0.88）。<br> の行ごとに分けて描く
            float hf = Vw(12f, 1.7f, 18f);
            // 称号と通算の勝ち数（Unity 版で足したもの。HTML にない）
            int wins = WinRecord.Wins;
            if (wins != recordWins)
            {
                recordWins = wins;
                recordText = RecordText(wins, true);
            }
            y += HowBlock(recordText, y, hf, 0.88f, draw) + gap;
            // タッチの端末では、キーボード・マウスの行（How[1] から）を出さず、スマホの行だけにする（画面の収まり。10.F）
            int howN = InputReader.TouchUI ? 1 : How.Length;
            for (int i = 0; i < howN; i++) y += HowBlock(How[i], y, hf, 0.88f, draw);
            if (InputReader.TouchUI) y += HowBlock(PadSettings.Mode == ControlMode.Button ? HowTouchBtn : HowTouch, y, hf, 0.88f, draw);
            y += gap;

            // 遊び方を選ぶ（ホーム。オーナーの指示 2026-12-03「ここで一人でするかどうかを決めたい」）
            // 1 行目：ひとりで練習（相手なしで始まる）。2 行目：CPU と試合（強さを押すと始まる）
            float bf = Vw(18f, 2.6f, 28f), bh = TouchMin(bf * LineNormal + P(10f * 2f + 3f * 2f));
            if (draw)
            {
                float w = st.Width(PracticeLabel, bf, true) + P(26f * 2f + 3f * 2f);
                if (Btn(new Rect(cx - w / 2f, y, w, bh), PracticeLabel, bf, BtnKind.Main, false)) action = UiAction.Practice;
            }
            y += bh + gap;
            const string VsLabel = "CPU と試合";
            float vl = P(16f);
            if (draw)
            {
                string[] diff = AiTable.DIFFICULTY_NAMES;
                float lw = st.Width(VsLabel, vl, true);
                float total = gap * diff.Length + lw;
                for (int i = 0; i < diff.Length; i++) total += st.Width(diff[i], bf, true) + P(26f * 2f + 3f * 2f);
                float x = cx - total / 2f;
                Txt(VsLabel, x, y + bh / 2f, vl, new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft);
                x += lw + gap;
                for (int i = 0; i < diff.Length; i++)
                {
                    float w = st.Width(diff[i], bf, true) + P(26f * 2f + 3f * 2f);
                    if (Btn(new Rect(x, y, w, bh), diff[i], bf, BtnKind.Main, false))
                        action = i == 0 ? UiAction.Start0 : i == 1 ? UiAction.Start1 : UiAction.Start2;
                    x += w + gap;
                }
            }
            y += bh + gap;

            if (InputReader.TouchUI) y += ControlButton(y, draw) + gap;

            // キャラ（#charaRow：ラベル 16px、ボタンの字 0.8em = 12.8px、選んだものは opacity 1 と黄色の outline）
            float rf = P(12.8f), rh = rf * LineNormal + P(10f * 2f + 3f * 2f);

            // モード（JS にない。キャラの行と同じ形）：1対1 か、2対2（自分＋味方の CPU 対 相手の CPU 2人）
            if (draw)
            {
                bool two = root.TeamSize > 1;
                if (RowOfN("モード", ModeLabels, two ? 1 : 0, y, rh, rf, gap, out int mhit)) action = mhit == 0 ? UiAction.Mode1 : UiAction.Mode2;
            }
            y += rh + gap;

            if (draw)
            {
                // 剣士・墨・弓使い（墨は JS にない。docs/chara-moves-design.md）
                int sel = root.MyChara == CharaId.Sumi ? 1 : root.MyChara == CharaId.Yumi ? 2 : 0;
                if (RowOfN("キャラ", CharaLabels, sel, y, rh, rf, gap, out int hit)) action = hit == 0 ? UiAction.CharaKen : hit == 1 ? UiAction.CharaSumi : UiAction.CharaYumi;
            }
            y += rh + gap;

            // #charaNote（.how、clamp(11px, 1.5vw, 15px)、opacity 0.75、margin-top -8px）
            y -= P(8f);
            y += HowBlock(charaNotes[(int)root.MyChara], y, Vw(11f, 1.5f, 15f), 0.75f, draw) + gap;

            // ポイントと武器の段（Unity 版だけ。JS にない）
            y += WeaponBlock(y, rh, rf, gap, draw);

            // スキン（#skinRow）
            if (draw)
            {
                // 選べるスキンはキャラで変わる（墨は墨だけ。剣士・弓使いはチョーク・ねこ耳パーカー）
                string cur = Skins.ForChara(root.MyChara);
                string[] all = Skins.For(root.MyChara);
                float total = st.Width("スキン", P(16f), true) + gap;
                for (int i = 0; i < all.Length; i++) total += st.Width(Skins.Label(all[i]), rf, true) + P(26f * 2f + 3f * 2f) + (i > 0 ? gap : 0f);
                float x = cx - total / 2f;
                float lw = st.Width("スキン", P(16f), true);
                Txt("スキン", x, y + rh / 2f, P(16f), new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft); // .skinLabel
                x += lw + gap;
                for (int i = 0; i < all.Length; i++)
                {
                    string label = Skins.Label(all[i]);
                    float w = st.Width(label, rf, true) + P(26f * 2f + 3f * 2f);
                    if (Btn(new Rect(x, y, w, rh), label, rf, BtnKind.Row, all[i] == cur))
                    {
                        pendingSkin = all[i];
                        action = UiAction.Skin;
                    }
                    x += w + gap;
                }
            }
            y += rh + gap;

            // レア武器（Unity 版だけ）：手に入れたものがあれば、「ふつう」と並べて選ぶ行を出す
            string[] rares = RareWeapons.OwnedList;
            if (rares.Length > 0)
            {
                if (draw) RareWeaponRow(rares, y, rh, rf, gap);
                y += rh + gap;
            }
            // いくつ持っているか（.how と同じ小さい字。margin-top -8px）
            y -= P(8f);
            float nf = Vw(11f, 1.5f, 15f);
            if (draw) Txt(RareNote(rares.Length), cx, y + nf * LineHow / 2f, nf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.75f), TextAnchor.MiddleCenter, false);
            y += nf * LineHow + gap;

            // 剣の属性（Unity 版だけ。仮の選び方。見た目だけ変わる）
            if (draw)
            {
                const string elementLabel = "剣の属性";
                Element cur = Elements.Current;
                Element[] all = Elements.All;
                float lw = st.Width(elementLabel, P(16f), true);
                float total = lw + gap;
                for (int i = 0; i < all.Length; i++) total += st.Width(Elements.Label(all[i]), rf, true) + P(26f * 2f + 3f * 2f) + (i > 0 ? gap : 0f);
                float x = cx - total / 2f;
                Txt(elementLabel, x, y + rh / 2f, P(16f), new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft);
                x += lw + gap;
                for (int i = 0; i < all.Length; i++)
                {
                    string label = Elements.Label(all[i]);
                    float w = st.Width(label, rf, true) + P(26f * 2f + 3f * 2f);
                    if (Btn(new Rect(x, y, w, rh), label, rf, BtnKind.Row, all[i] == cur))
                    {
                        pendingElement = all[i];
                        action = UiAction.SetElement;
                    }
                    x += w + gap;
                }
            }
            y += rh + gap;

            // #verNote（opacity 0.5、11px）
            float vf = P(11f);
            if (draw) Txt(VerNote, cx, y + vf * LineHow / 2f, vf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.5f), TextAnchor.MiddleCenter, false);
            y += vf * LineHow;
            return y - y0;
        }

        /// <summary>
        /// レア武器の行：「ふつう」と、持っているレア武器のボタン。押したらすぐ付けかえる
        /// （画面のならびは変わらないので、描いている途中で反映してよい）
        /// </summary>
        private void RareWeaponRow(string[] ids, float y, float rh, float rf, float gap)
        {
            const string label = "レア武器";
            string cur = RareWeapons.Current;
            float lf = P(16f), lw = st.Width(label, lf, true), bp = P(26f * 2f + 3f * 2f);
            float total = lw + gap + st.Width(RareWeapons.Label(RareWeapons.None), rf, true) + bp;
            for (int i = 0; i < ids.Length; i++) total += gap + st.Width(RareWeapons.Label(ids[i]), rf, true) + bp;
            float x = SW / 2f - total / 2f;
            Txt(label, x, y + rh / 2f, lf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft); // .skinLabel
            x += lw + gap;
            for (int i = -1; i < ids.Length; i++)
            {
                string wid = i < 0 ? RareWeapons.None : ids[i];
                string text = RareWeapons.Label(wid);
                float w = st.Width(text, rf, true) + bp;
                if (Btn(new Rect(x, y, w, rh), text, rf, BtnKind.Row, wid == cur)) RareWeapons.Current = wid;
                x += w + gap;
            }
        }

        /// <summary>「レア武器 1 / 3（…）」の字（数が変わったときだけ作り直す）</summary>
        private string RareNote(int have)
        {
            if (rareNote == null || rareNoteN != have)
            {
                rareNoteN = have;
                int all = RareWeapons.Ids.Length;
                rareNote = "レア武器 " + have + " / " + all + (have >= all ? "（全部そろった！）" : "（試合のあと、ごくまれに手に入る）");
            }
            return rareNote;
        }

        /// <summary>結果の画面の「レア武器を手に入れた」の字（同じものの間は使い回す）</summary>
        private string DropText(string id)
        {
            if (dropTextId != id)
            {
                dropTextId = id;
                dropText = "レア武器「" + RareWeapons.Label(id) + "」を手に入れた！";
            }
            return dropText;
        }

        /// <summary>ポイントと武器の段の文字を、記録かキャラが変わったときだけ作り直す</summary>
        private void WeaponTexts()
        {
            CharaId c = root.MyChara;
            int key = ProfileStore.Version * 2 + (c == CharaId.Yumi ? 1 : 0);
            if (key == weaponKey) return;
            weaponKey = key;
            Profile p = ProfileStore.Current;
            wUnlocked = Progress.Unlocked(p, c);
            wEquipped = Progress.Equipped(p, c);
            pointsText = "ポイント：" + p.Points;
            for (int lv = 1; lv <= WeaponTable.MAX_LV; lv++)
            {
                // 次に解放できる段だけ、使うポイントを書く
                weaponBtn[lv - 1] = lv == wUnlocked + 1 ? "Lv" + lv + " " + WeaponTable.Get(c, lv).Cost + "pt" : "Lv" + lv;
            }
            weaponNote = "Lv" + wEquipped + " " + WeaponTable.Get(c, wEquipped).Name + "：" + WeaponTable.Describe(c, wEquipped)
                + (wUnlocked < WeaponTable.MAX_LV ? "　（ポイントをためて次の段を解放）" : "　（ぜんぶ解放した！）");
        }

        /// <summary>
        /// ポイントと武器の段の行（Unity 版だけ。JS にない）。高さを返す。
        /// 段のボタン 5 つ：解放ずみは押すと装備（装備中は黄色のふち）、次の段は「Lv3 800pt」で押すと解放、その上はうすく出すだけ。
        /// スマホの縦でも1行に入るよう、ボタンの左右の余白と間はキャラの行より小さい
        /// </summary>
        private float WeaponBlock(float y0, float rh, float rf, float gap, bool draw)
        {
            WeaponTexts();
            float y = y0, cx = SW / 2f, lf = P(16f);

            if (draw) Txt(pointsText, cx, y + lf * LineNormal / 2f, lf, cP1, TextAnchor.MiddleCenter);
            y += lf * LineNormal + gap;

            if (draw)
            {
                string label = WeaponTable.KindName(root.MyChara);
                float bpad = P(8f * 2f + 3f * 2f), bgap = P(8f);
                float lw = st.Width(label, lf, true), total = lw;
                for (int i = 0; i < weaponBtn.Length; i++) total += bgap + st.Width(weaponBtn[i], rf, true) + bpad;
                float x = cx - total / 2f;
                Txt(label, x, y + rh / 2f, lf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft);
                x += lw + bgap;
                for (int i = 0; i < weaponBtn.Length; i++)
                {
                    int lv = i + 1;
                    float w = st.Width(weaponBtn[i], rf, true) + bpad;
                    bool locked = lv > wUnlocked + 1;
                    Color old = GUI.color;
                    if (locked) GUI.color = new Color(old.r, old.g, old.b, old.a * 0.5f);
                    bool hit = Btn(new Rect(x, y, w, rh), weaponBtn[i], rf, BtnKind.Row, lv == wEquipped);
                    GUI.color = old;
                    if (hit && !locked)
                    {
                        pendingWeaponLv = lv;
                        action = UiAction.Weapon;
                    }
                    x += w + bgap;
                }
            }
            y += rh + gap;

            // 装備している段の説明（#charaNote と同じ形）。ポイントが足りなかったときは、少しの間その知らせ
            y -= P(8f);
            bool lack = now - weaponMsgT < WeaponMsgTime;
            y += HowBlock(lack ? WeaponLack : weaponNote, y, Vw(11f, 1.5f, 15f), 0.75f, draw) + gap;
            return y - y0;
        }

        /// <summary>ラベルとボタン2つの行（#charaRow）。押したら true と、押したボタン（0 か 1）</summary>
        /// <summary>キャラ選びのボタンの字（CharaTable.All の順ではなく、ボタンの並び：剣士・墨・弓使い）</summary>
        private static readonly string[] CharaLabels = { "剣士（近距離）", "墨（重い一撃）", "弓使い（遠距離）" };

        /// <summary>モードの行のボタンの字（手元の確認用：RowOf2 がなくなったので RowOfN で出す）</summary>
        private static readonly string[] ModeLabels = { "1対1", "2対2（なかまの CPU つき）" };

        /// <summary>ラベルとボタン N 個の行（選んでいるものは sel）。押されたら hit に番号</summary>
        private bool RowOfN(string label, string[] labels, int sel, float y, float rh, float rf, float gap, out int hit)
        {
            hit = -1;
            float lf = P(16f);
            float lw = st.Width(label, lf, true);
            float total = lw;
            for (int i = 0; i < labels.Length; i++) total += gap + st.Width(labels[i], rf, true) + P(26f * 2f + 3f * 2f);
            float x = SW / 2f - total / 2f;
            Txt(label, x, y + rh / 2f, lf, new Color(cChalk.r, cChalk.g, cChalk.b, 0.8f), TextAnchor.MiddleLeft);
            x += lw + gap;
            for (int i = 0; i < labels.Length; i++)
            {
                float w = st.Width(labels[i], rf, true) + P(26f * 2f + 3f * 2f);
                if (Btn(new Rect(x, y, w, rh), labels[i], rf, BtnKind.Row, i == sel)) hit = i;
                x += w + gap;
            }
            return hit >= 0;
        }

        /// <summary>エイム補助のボタン（.optBtn：clamp(13px, 1.8vw, 18px)、点線 2px、丸い端、padding 6px 14px）。高さを返す</summary>
        private float AimButton(float y, bool draw)
        {
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            if (draw)
            {
                bool on = root.CamRig.AimAssist;
                string t = on ? AimOn : AimOff;
                // 見た目（マンガ／ふつう）のボタンを横に並べる
                bool manga = MangaLook.On;
                string t2 = manga ? LookManga : LookPlain;
                float pad = P(14f * 2f + 2f * 2f), g = P(10f);
                float w = st.Width(t, of, true) + pad, w2 = st.Width(t2, of, true) + pad;
                float x = OptCx - (w + g + w2) / 2f;
                if (Btn(new Rect(x, y, w, oh), t, of, BtnKind.Opt, on)) action = UiAction.ToggleAim;
                if (Btn(new Rect(x + w + g, y, w2, oh), t2, of, BtnKind.Opt, manga)) action = UiAction.ToggleLook;
            }
            return oh;
        }

        /// <summary>ロックオンのボタン（エイム補助と同じ形）。スマホで遊ぶときだけ効く。高さを返す</summary>
        private float LockOnButton(float y, bool draw)
        {
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            if (draw)
            {
                bool on = root.CamRig.LockOn;
                string t = on ? LockOnOn : LockOnOff;
                float w = st.Width(t, of, true) + P(14f * 2f + 2f * 2f);
                if (Btn(new Rect(OptCx - w / 2f, y, w, oh), t, of, BtnKind.Opt, on)) action = UiAction.ToggleLockOn;
            }
            return oh;
        }

        private const string PracticeLabel = "れんしゅう（ひとり）";
        private const string ControlBtn = "スマホの操作：ボタン", ControlGesture = "スマホの操作：ジェスチャー";

        /// <summary>スマホの右手の操作（ボタン／ジェスチャー）の切りかえ。高さを返す</summary>
        private float ControlButton(float y, bool draw)
        {
            bool b = PadSettings.Mode == ControlMode.Button;
            return OptButton(y, b ? ControlBtn : ControlGesture, b, UiAction.ToggleControl, draw);
        }
        /// <summary>持っている間に出す操作のしるし</summary>
        public const string HoldHint = "タップ：攻撃　スティックを戻して倒す：投げ";

        /// <summary>エイム補助と同じ形のボタン1つ。高さを返す</summary>
        private float OptButton(float y, string t, bool on, UiAction a, bool draw)
        {
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            if (draw)
            {
                float w = st.Width(t, of, true) + P(14f * 2f + 2f * 2f);
                if (Btn(new Rect(OptCx - w / 2f, y, w, oh), t, of, BtnKind.Opt, on)) action = a;
            }
            return oh;
        }

        private static string DummyLabel(DummyMode m)
        {
            return m == DummyMode.None ? "相手：なし" : m == DummyMode.Shield ? "相手：まるのシールドを張りつづける" : m == DummyMode.Charge ? "相手：ためつづける" : "相手：立っているだけ";
        }

        /// <summary>振動の ON/OFF（ための段が上がったときの振動。iPhone だけ効く）。高さを返す</summary>
        private float HapticsButton(float y, bool draw)
        {
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            if (draw)
            {
                bool on = ChalkDuel.Game.Feel.Haptics.Enabled;
                string t = on ? HapticsOn : HapticsOff;
                float w = st.Width(t, of, true) + P(14f * 2f + 2f * 2f);
                if (Btn(new Rect(OptCx - w / 2f, y, w, oh), t, of, BtnKind.Opt, on)) action = UiAction.ToggleHaptics;
            }
            return oh;
        }

        /// <summary>ボタン2つの行（.btns）</summary>
        private int Buttons2(string a, string b, float y, bool draw, out float h)
        {
            float bf = Vw(18f, 2.6f, 28f), gap = P(OverlayGap);
            h = bf * LineNormal + P(10f * 2f + 3f * 2f);
            if (!draw) return -1;
            float wa = st.Width(a, bf, true) + P(26f * 2f + 3f * 2f), wb = st.Width(b, bf, true) + P(26f * 2f + 3f * 2f);
            float x = SW / 2f - (wa + wb + gap) / 2f;
            int hit = -1;
            if (Btn(new Rect(x, y, wa, h), a, bf, BtnKind.Main, false)) hit = 0;
            if (Btn(new Rect(x + wa + gap, y, wb, h), b, bf, BtnKind.Main, false)) hit = 1;
            return hit;
        }

        private void DrawMenu()
        {
            Overlay();
            if (tuneOpen)
            {
                // 行が多くてセーフエリアに入りきらないときは、たてに流せる（スライダーを動かしている間は流さない）
                float th = TuneColumn(0f, false);
                TuneColumn(ColumnTop(th, true), true); // 画面に入らないときは、ドラッグで送れる（iPhone の横持ちでは入らない）
                return;
            }
            // 入りきらないときは、オプションのボタンを左右 2 列にする（横持ちのスマホ。10.F）。それでも入らなければ、たてに流せる
            menuTwoCols = false;
            float h = MenuColumn(0f, false);
            if (h > SafeH - P(OverlayPad) * 2f && SafeW > P(700f))
            {
                menuTwoCols = true;
                h = MenuColumn(0f, false);
            }
            MenuColumn(ColumnTop(h, true), true);
            optCx = -1f;
        }

        /// <summary>メニューのオプションのボタンを 2 列にならべるか（DrawMenu が決める）</summary>
        private bool menuTwoCols;
        /// <summary>オプションのボタンのまん中の x（負ならまん中 SW / 2）</summary>
        private float optCx = -1f;
        private float OptCx { get { return optCx < 0f ? SW / 2f : optCx; } }

        /// <summary>
        /// 「調整」（技パッドの分け目とロックオンの速さ。docs/thumb-pad-design.md）。
        /// 1行に 名前・値・スライダー・－・＋。値は PadSettings が端末に覚えさせる
        /// </summary>
        private float TuneColumn(float y0, bool draw)
        {
            float gap = P(OverlayGap) * 0.7f, y = y0;
            float sf = Vw(18f, 3f, 36f);
            // 指で押すので、－・＋の高さは 44pt 以上（タッチのとき）
            float lf = Vw(12f, 1.7f, 18f), rowH = Mathf.Max(lf * 2.2f, P(InputReader.TouchUI ? 44f : 34f));
            // 横に広い画面（スマホの横持ち）では 2 列にならべる
            int n = PadSettings.Items.Length;
            float rowStep = rowH + gap * 0.6f;
            int cols = n * rowStep > SafeH - P(OverlayPad) * 2f - sf * 3f && SafeW > P(700f) ? 2 : 1;
            // 2 列のときは「もどる」「はじめにもどす」を題の左右に置く（下に置くとセーフエリアから出るため。10.F）
            bool headBtns = cols >= 2;
            float headH = headBtns ? TouchMin(sf * LineNormal) : sf * LineNormal;
            float availRows = SafeH - P(OverlayPad) * 2f - headH - gap;
            float minStep = TouchMin(0f) + P(2f);
            // 2 列でも 44pt の行が入りきらない（横持ちの iPhone）ときは 3 列にして、スライダーをやめて －・＋だけにする
            if (cols == 2 && (n + 1) / 2 * minStep > availRows) cols = 3;
            int perCol = (n + cols - 1) / cols;
            float colGap = P(24f);
            float colW = cols == 1 ? Mathf.Min(SafeW - P(32f), P(560f)) : Mathf.Min((SafeW - P(32f) - colGap * (cols - 1)) / cols, P(520f));
            float allW = cols * colW + (cols - 1) * colGap;
            float labelW = colW * 0.42f, btnW = rowH, trackW = colW - labelW - btnW * 2f - P(16f);
            if (headBtns && perCol * rowStep > availRows)
            {
                // 下がはみ出すときは、行の間をつめる（行の高さは 44pt より小さくしない）
                rowStep = Mathf.Max(minStep, availRows / perCol);
                rowH = Mathf.Min(rowH, rowStep - P(2f));
                btnW = rowH;
                trackW = colW - labelW - btnW * 2f - P(16f);
            }
            bool slider = cols < 3;
            if (!slider)
            {
                labelW = colW - btnW * 2f - P(12f);
                trackW = 0f;
            }
            if (draw) Txt("調整", SW / 2f, y + headH / 2f, sf, cP1, TextAnchor.MiddleCenter);
            if (draw && headBtns)
            {
                float wa = st.Width("もどる", lf, true) + P(26f * 2f + 3f * 2f), wb = st.Width("はじめにもどす", lf, true) + P(26f * 2f + 3f * 2f);
                float xl = SW / 2f - allW / 2f, xr = SW / 2f + allW / 2f - wb;
                if (Btn(new Rect(xl, y, wa, headH), "もどる", lf, BtnKind.Main, false)) action = UiAction.TuneClose;
                if (Btn(new Rect(xr, y, wb, headH), "はじめにもどす", lf, BtnKind.Main, false)) action = UiAction.TuneReset;
            }
            y += headH + gap;
            float yTop = y;
            Event ev = Event.current;
            if (ev.type == EventType.MouseUp || ev.rawType == EventType.MouseUp) tuneDrag = -1;
            for (int i = 0; i < n; i++)
            {
                PadSettings.Item it = PadSettings.Items[i];
                float v = it.Get();
                int col = i / perCol;
                float x0 = SW / 2f - allW / 2f + col * (colW + colGap);
                y = yTop + (i % perCol) * rowStep;
                if (draw)
                {
                    string vt = it.Step < 0.1f ? v.ToString("0.00") : it.Step < 1f ? v.ToString("0.0") : v.ToString("0");
                    // 名前が長くてスライダーにかかるときは、字を小さくする
                    float nw = st.Width(it.Label, lf, true), nf = nw > labelW - P(8f) ? lf * (labelW - P(8f)) / nw : lf;
                    Txt(it.Label, x0, y + rowH * 0.32f, nf, cChalk, TextAnchor.MiddleLeft);
                    Txt(vt + " " + it.Unit, x0, y + rowH * 0.75f, lf * 0.85f, cP1, TextAnchor.MiddleLeft, false);
                    Rect tr = new Rect(x0 + labelW, y, trackW, rowH);
                    // スライダー（押した所・ドラッグした所の値にする）
                    bool down = slider && ev.type == EventType.MouseDown && tr.Contains(ev.mousePosition);
                    if (down) tuneDrag = i;
                    if (down || (tuneDrag == i && ev.type == EventType.MouseDrag))
                    {
                        float k = Mathf.Clamp01((ev.mousePosition.x - tr.x) / tr.width);
                        PadSettings.SetValue(it, Mathf.Lerp(it.Min, it.Max, k));
                        ev.Use();
                    }
                    if (paint && slider)
                    {
                        float ty = tr.center.y, th = P(4f);
                        Fill(new Rect(tr.x, ty - th / 2f, tr.width, th), new Color(cChalk.r, cChalk.g, cChalk.b, 0.35f));
                        float kx = tr.x + tr.width * Mathf.InverseLerp(it.Min, it.Max, it.Get());
                        Fill(new Rect(tr.x, ty - th / 2f, kx - tr.x, th), cP1);
                        float dx = tr.x + tr.width * Mathf.InverseLerp(it.Min, it.Max, it.Default);
                        Fill(new Rect(dx - P(1f), ty - P(8f), P(2f), P(16f)), new Color(cChalk.r, cChalk.g, cChalk.b, 0.5f)); // はじめの値のしるし
                        st.Disc(new Vector2(kx, ty), P(9f), tuneDrag == i ? cP1 : cChalk);
                    }
                    float bx = x0 + labelW + trackW + P(8f);
                    if (Btn(new Rect(bx, y + P(2f), btnW - P(2f), rowH - P(4f)), "－", lf, BtnKind.Main, false)) PadSettings.SetValue(it, it.Get() - it.Step);
                    if (Btn(new Rect(bx + btnW + P(4f), y + P(2f), btnW - P(2f), rowH - P(4f)), "＋", lf, BtnKind.Main, false)) PadSettings.SetValue(it, it.Get() + it.Step);
                }
            }
            y = yTop + perCol * rowStep + gap;
            if (headBtns) return y - y0;
            int hit = Buttons2("もどる", "はじめにもどす", y, draw, out float bh);
            if (hit == 0) action = UiAction.TuneClose;
            else if (hit == 1) action = UiAction.TuneReset;
            y += bh;
            return y - y0;
        }

        /// <summary>メニュー（HTML: #menuScreen）。「ログをコピー」は Unity 版にログがないので出さない</summary>
        private float MenuColumn(float y0, bool draw)
        {
            float gap = P(OverlayGap), y = y0;
            float sf = Vw(18f, 3f, 36f);
            if (draw) SpacedTxt(MenuGlyphs, SW / 2f, y + sf * LineNormal / 2f, sf, cP1, 0.2f);
            y += sf * LineNormal + gap;
            y += HowBlock("ゲームは止まってるで", y, Vw(12f, 1.7f, 18f), 0.88f, draw) + gap;
            // 練習からは「タイトルへ」（試合・強さ・キャラ選びはタイトルにある）。試合からは今までどおり
            bool practiceMenu = root.Match != null && root.Match.Practice != null;
            int hit = Buttons2("つづける", practiceMenu ? "タイトルへ（試合・キャラ）" : "やめてタイトルへ", y, draw, out float bh);
            if (hit == 0) action = UiAction.Resume;
            else if (hit == 1) action = UiAction.Quit;
            y += bh + gap;
            // 2 列のときは、左にエイム補助・ロックオン・振動、右に練習の 2 つと「調整」
            float colOff = Mathf.Min(SafeW / 4f, P(260f));
            optCx = menuTwoCols ? SW / 2f - colOff : -1f;
            float yCol = y;
            y += AimButton(y, draw);
            y += gap + ControlButton(y, draw);
            y += gap + LockOnButton(y, draw);
            y += gap + HapticsButton(y, draw);
            float yLeft = y;
            if (menuTwoCols)
            {
                optCx = SW / 2f + colOff;
                y = yCol - gap;
            }
            if (root.Match != null && root.Match.Practice != null)
            {
                // 練習モードだけ
                y += gap + OptButton(y, root.PracticeCfg.KeepKi ? "気：減らさない" : "気：ふつう", root.PracticeCfg.KeepKi, UiAction.PracticeKi, draw);
                y += gap + OptButton(y, DummyLabel(root.PracticeCfg.Dummy), root.PracticeCfg.Dummy != DummyMode.None, UiAction.PracticeDummy, draw);
            }
            float of = Vw(13f, 1.8f, 18f), oh = TouchMin(of * LineNormal + P(6f * 2f + 2f * 2f));
            if (draw)
            {
                const string t = "調整（技パッド・ダッシュ・ロックオン）";
                float w = st.Width(t, of, true) + P(14f * 2f + 2f * 2f);
                if (Btn(new Rect(OptCx - w / 2f, y + gap, w, oh), t, of, BtnKind.Opt, false)) action = UiAction.TuneOpen;
            }
            y += gap + oh;
            optCx = -1f;
            if (menuTwoCols) y = Mathf.Max(y, yLeft);
            return y - y0;
        }

        private void DrawResult(Sim sim)
        {
            Overlay();
            float h = ResultColumn(sim, 0f, false);
            ResultColumn(sim, ColumnTop(h, true), true); // 入りきらないときは、たてに流せる
        }

        /// <summary>結果（HTML: #resultScreen）。見た目だけ足したもの：大きな文字が大きいところから縮んで止まる、点数があとから出る</summary>
        private float ResultColumn(Sim sim, float y0, bool draw)
        {
            float gap = P(OverlayGap), y = y0;
            bool win = sim.Score[0] > sim.Score[1];
            float a = Mathf.Max(0f, now - resultT0);

            // .big（clamp(48px, 10vw, 120px)、太字）
            float bf = Vw(48f, 10f, 120f);
            if (draw)
            {
                float e = 1f - Mathf.Clamp01(a / ResultIn);
                Color col = win ? cP1 : cP2;
                col.a = Mathf.Clamp01(a / 0.1f);
                TxtScaled(win ? "しょうり！" : "まけ…", SW / 2f, y + bf * LineNormal / 2f, bf, col, 1f + (ResultPeak - 1f) * e * e * e, ResultPeak, true);
            }
            y += bf * LineNormal + gap;

            // .sub（点数。黄色、letter-spacing 0.2em）
            float sf = Vw(18f, 3f, 36f);
            if (draw)
            {
                Color col = cP1;
                col.a = Mathf.Clamp01((a - ResultIn * 0.6f) / 0.2f);
                SpacedTxt(GlyphsOf(ScoreText(sim.Score[0], sim.Score[1])), SW / 2f, y + sf * LineNormal / 2f, sf, col, 0.2f);
            }
            y += sf * LineNormal + gap;

            // 通算の勝ち数と新しい称号（Unity 版で足したもの。勝ちを数えた試合だけ。点数のあとに出る）
            if (resultTitle != null || resultRecord != null)
            {
                bool show = draw && a >= ResultIn * 0.6f + 0.2f;
                if (resultTitle != null) y += HowBlock(resultTitle, y, Vw(16f, 2.4f, 26f), 1f, show) + gap;
                if (resultRecord != null) y += HowBlock(resultRecord, y, Vw(12f, 1.7f, 18f), 0.88f, show) + gap;
            }

            // レア武器が落ちたとき（Unity 版だけ）：点数のあとに、金色の字がふくらんで出る
            string drop = root.LastDrop;
            if (drop != null)
            {
                float df = Vw(16f, 2.4f, 26f), nf = Vw(11f, 1.5f, 15f);
                if (draw)
                {
                    float t = a - DropDelay;
                    float e = 1f - Mathf.Clamp01(t / ResultIn);
                    Color col = DropGold;
                    col.a = Mathf.Clamp01(t / 0.15f);
                    TxtScaled(DropText(drop), SW / 2f, y + df * LineNormal / 2f, df, col, 1f + (DropPeak - 1f) * e * e * e, DropPeak, true);
                    Txt("タイトルの「レア武器」で付けられるで", SW / 2f, y + df * LineNormal + nf * LineHow / 2f, nf,
                        new Color(cChalk.r, cChalk.g, cChalk.b, 0.75f * col.a), TextAnchor.MiddleCenter, false);
                }
                y += df * LineNormal + nf * LineHow + gap;
            }

            // もらったポイント（Unity 版だけ。JS にない）
            if (resultPts != null)
            {
                float pf = Vw(12f, 1.7f, 18f);
                if (draw)
                {
                    Color col = cChalk;
                    col.a = Mathf.Clamp01((a - ResultIn) / 0.2f);
                    Txt(resultPts, SW / 2f, y + pf * LineNormal / 2f, pf, col, TextAnchor.MiddleCenter);
                }
                y += pf * LineNormal + gap;
            }

            int hit = Buttons2("もう一回", "タイトルへ", y, draw, out float bh);
            if (hit == 0) action = UiAction.Again;
            else if (hit == 1) action = UiAction.Title;
            y += bh;
            return y - y0;
        }

        /// <summary>「称号：〇〇　通算 N 勝（次の称号まであと M 勝）」。withTitle = false は称号の名前をはぶく（結果の画面）</summary>
        private static string RecordText(int wins, bool withTitle)
        {
            string name = Titles.Name(wins);
            int next = Titles.NextAt(wins);
            string t = withTitle ? Y + "称号" + E + " " + (name ?? "まだなし") + "　" : "";
            t += Y + "通算" + E + " " + wins + " 勝";
            if (next > 0) t += "（" + (name == null && withTitle ? "あと " + (next - wins) + " 勝で称号がもらえるで" : "次の称号まであと " + (next - wins) + " 勝") + "）";
            return t;
        }

        private string ScoreText(int a, int b)
        {
            if (a < 0 || b < 0 || a >= 8 || b >= 8) return a + " - " + b;
            if (scoreTexts[a, b] == null) scoreTexts[a, b] = a + " - " + b;
            return scoreTexts[a, b];
        }
    }
}
