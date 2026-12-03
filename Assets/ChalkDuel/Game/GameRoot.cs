using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Feel;
using ChalkDuel.Game.Cameras;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.Log;
using ChalkDuel.Game.Sounds;
using ChalkDuel.Game.Ui;
using ChalkDuel.Game.View;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChalkDuel.Game
{
    /// <summary>画面（JS: state = 'title' / 'play' / 'result'）</summary>
    public enum AppState
    {
        Title,
        Play,
        Result,
    }

    /// <summary>
    /// ゲーム全体（JS: main.js の loop、match.js の startMatch、menu.js、screens.js の Unity 版）。
    /// Core（Sim）を 1/60 秒ごとに進め、起きたこと（Events）から音・粒・ゆれ・文字を出し、見た目を Core の状態に合わせる。
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const string CharaPrefKey = "chalkduel-chara";
        /// <summary>モード（"1v1" か "2v2"）を覚える PlayerPrefs のキー（JS にない）</summary>
        public const string ModePrefKey = "chalkduel-mode";
        /// <summary>キャラの見た目の数の上限（2対2 の 4人）</summary>
        private const int MaxFighters = Rules.TEAM_SIZE_MAX * 2;
        /// <summary>
        /// 1コマで進める Core の回数の上限（これより遅い画面ではゲームがゆっくりになる）。Unity 版の決まり。
        /// NOTE: JS は1コマの時間を 0.033 秒で頭打ちにする（30 fps より遅いとゆっくり）。Unity 版は 5 回（12 fps）まで追いつく
        /// </summary>
        private const int MaxStepsPerFrame = 5;

        public AppState State { get; private set; }
        /// <summary>いまの試合（まだ1回もしていなければ null）</summary>
        public Sim Match { get; private set; }
        public int Difficulty { get; private set; }
        public CharaId MyChara { get; private set; }
        /// <summary>
        /// 次の試合の1チームの人数（1 = 1対1、2 = 2対2：自分＋味方の CPU 対 相手の CPU 2人）。タイトルで選ぶ。
        /// NOTE: 2対2 は JS にない
        /// </summary>
        public int TeamSize { get; private set; }
        /// <summary>メニューで止めている（JS: paused）</summary>
        public bool Paused { get; private set; }
        /// <summary>技の表を出す（JS: showCmd。H で切りかえ）</summary>
        public bool ShowCmd { get; private set; }
        /// <summary>いまの試合の勝ちを通算の勝ち数に数えたか（結果の画面で「通算 N 勝」を出す）</summary>
        public bool WinCounted { get; private set; }
        /// <summary>いまの試合の勝ちで新しくもらった称号（なければ null）</summary>
        public string NewTitle { get; private set; }
        /// <summary>いま終わった試合で手に入れたレア武器の id（落ちなければ null。結果の画面が読む）</summary>
        public string LastDrop { get; private set; }
        /// <summary>いま終わった試合でもらったポイント（記録しない試合・まだ終わっていないときは 0）</summary>
        public int LastReward { get; private set; }

        public OrbitCamera CamRig { get; private set; }
        public InputReader Reader { get; private set; }
        public Popups PopupList { get; private set; }
        /// <summary>タッチのプレイログ（docs/touch-log-design.md）。開いていなければ何もしない</summary>
        public PlayLog Log { get; private set; }

        private ArenaView arena;
        private EffectsView fx;
        private FloorPaint paint;
        private ImpactFx impact;
        private CameraJuice camJuice;
        private PostKick post;
        private MangaLook manga;
        private HitFeel feel;
        private ElementFx elem;
        private MoveFx moveFx;
        /// <summary>技の見た目（テストで輪・線の大きさを見る）</summary>
        public MoveFx Fx { get { return moveFx; } }
        /// <summary>続けて当てた数（JS にない。「〇ヒット！」の文字用）と、最後に当てた時刻（本当の時間）</summary>
        private readonly int[] comboN = new int[MaxFighters];
        private readonly float[] lastHitAt = new float[MaxFighters];
        /// <summary>最後に当てた相手（チーム戦では相手が2人いるので覚えておく）</summary>
        private readonly int[] comboVictim = new int[MaxFighters];
        private FighterView[] fviews;
        /// <summary>集中線（決めの瞬間だけ）</summary>
        private SpeedLines lines;
        /// <summary>練習の「相手：なし」のときに、相手が立つはずだった場所の床に出すチョークの「×」（体も当たりもない）</summary>
        private GameObject soloMark;
        /// <summary>床の塗料（確かめ用）</summary>
        public FloorPaint Paint { get { return paint; } }
        public MangaLook Manga { get { return manga; } }
        /// <summary>当たったときの粒（確かめ用）</summary>
        public ImpactFx Impact { get { return impact; } }
        /// <summary>剣の属性のエフェクト（確かめ用）</summary>
        public ElementFx Elem { get { return elem; } }
        /// <summary>キャラの見た目（当たったところに色を塗るなど、ほかの見た目から使う）</summary>
        public FighterView ViewOf(int id) { return fviews[id]; }
        /// <summary>集中線（確かめ用）</summary>
        public SpeedLines Lines { get { return lines; } }
        private SfxPlayer sfx;
        private GameGui gui;
        /// <summary>起動画面の舞台（タイトルの一閃とロゴ・ホームのキャラ。docs/home-screen.md）</summary>
        private HomeStage home;
        public HomeStage Home { get { return home; } }
        private float acc;
        private float loggedTempo = -1f;
        private bool wasLocked;
        private uint matchCounter;
        private readonly System.Random viewRnd = new System.Random();

        private void Awake()
        {
            // iPhone は何も決めないと 30 fps になる。60 fps で動かし、遊んでいる間は画面を消さない
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Camera cam = StageRig.Setup(transform); // カメラ・光・空気（見た目の舞台は StageRig と ArenaView）
            arena = new ArenaView(transform);
            fx = new EffectsView(transform);
            // 3人目・4人目（2対2 の味方と相手の2人目）の見た目は、はじめて 2対2 を始めるときに作る（EnsureViews）
            fviews = new FighterView[MaxFighters];
            fviews[0] = new FighterView(transform, 0);
            fviews[1] = new FighterView(transform, 1);
            fviews[0].SetVisible(false);
            fviews[1].SetVisible(false);
            soloMark = BuildSoloMark(transform);
            paint = new FloorPaint(transform);
            impact = new ImpactFx(transform, paint);
            camJuice = new CameraJuice();
            post = new PostKick(transform);
            manga = new MangaLook(); // 見た目「マンガ」（画面の効果のあとにかける）
            feel = new HitFeel(paint, impact, camJuice, post, fviews);
            elem = new ElementFx(impact, camJuice, fviews);
            moveFx = new MoveFx(transform);
            PadSettings.Load(); // 技パッドとロックオンの「調整」の値
            loggedTempo = PadSettings.Tempo; // はじめの値は session_start に書く（変えたときだけ tempo の行）
            CamRig = new OrbitCamera(cam);
            lines = new SpeedLines(this); // 集中線（マンガの見た目のあとにかける。GameRoot が消えたら自分で外れる）
            Reader = new InputReader();
            Log = new PlayLog();
            Reader.LogSink = Log; // 記録するだけ（入力の動きは変えない）
            if (PlayLog.AutoEnabled()) Log.Open(PlayLog.DefaultRoot());
            PopupList = new Popups();
            sfx = new SfxPlayer(gameObject);
            gui = new GameGui(this);
            MyChara = CharaTable.FromKey(PlayerPrefs.GetString(CharaPrefKey, "ken"));
            home = new HomeStage(this, fviews, CamRig, lines, impact, paint, sfx); // タイトル（一閃とロゴ）から始まる
            TeamSize = PlayerPrefs.GetString(ModePrefKey, "1v1") == "2v2" ? 2 : 1;
            Difficulty = 1;
            ShowCmd = true;
            State = AppState.Title;
            // アプリを開いたら、タイトル（一閃とロゴ）を出し、タップでホームへ。遊び方・キャラ・設定はホームで選ぶ
            // （オーナーの指示 2026-12-04。docs/home-screen.md）
            OpenDevScreen(System.Environment.GetEnvironmentVariable("CHALKDUEL_SCREEN"));
        }

        /// <summary>
        /// 開発用：起動したときに開く画面（シミュレータで画面の収まりを撮るため。環境変数 CHALKDUEL_SCREEN。ふだんは何もしない）。
        /// intro = タイトル（一閃とロゴ）、title = ホーム、fight = 「たたかう」の強さ選び、chara = 「キャラ」の画面、settings = ホームの「設定」、practice = ひとりの練習、match = 試合のはじめ（「ラウンド 1」）、menu = メニュー、tune = 「調整」。
        /// シミュレータでは SIMCTL_CHILD_CHALKDUEL_SCREEN=tune xcrun simctl launch … でわたす
        /// </summary>
        private void OpenDevScreen(string screen)
        {
            switch (screen)
            {
                case "intro": break;
                case "title": home.Enter(false); break;
                case "fight": home.Enter(false); gui.OpenHomeView(1); break;
                case "chara": home.Enter(false); gui.OpenHomeView(2); break;
                case "settings": home.Enter(false); gui.OpenHomeSettings(); break;
                case "practice": StartPractice(); break;
                case "match": StartMatch(1); break;
                case "menu": StartPractice(); OpenMenu(); break;
                case "tune": StartPractice(); OpenMenu(); gui.OpenTune(); break;
            }
        }

        // ================= 画面の切りかえ（JS: match.js・menu.js・screens.js）=================

        /// <summary>キャラの見た目を n 人ぶん用意する（足りない分だけ作る）</summary>
        private void EnsureViews(int n)
        {
            for (int i = 0; i < n && i < fviews.Length; i++)
            {
                if (fviews[i] != null) continue;
                fviews[i] = new FighterView(transform, i);
                fviews[i].SetVisible(false);
            }
        }

        /// <summary>練習モードの決まり（メニューで変える。試合をまたいで覚えておく）</summary>
        public readonly PracticeConfig PracticeCfg = new PracticeConfig();

        /// <summary>
        /// 練習モードで始める（タイトルの「れんしゅう（ひとり）」）。メニューから出るまで続く。
        /// 入ったときの相手はいつも「なし」（ひとりの闘技場。オーナーの指示 2026-12-03）。メニューで 立つ・シールド・ため に切りかえられる
        /// </summary>
        public void StartPractice()
        {
            PracticeCfg.Dummy = DummyMode.None;
            StartMatch(1, true);
        }

        /// <summary>JS: startMatch（1人用。相手は CPU の剣士）。TeamSize が 2 なら 2対2（味方と相手の2人目も CPU の剣士）</summary>
        public void StartMatch(int difficulty)
        {
            StartMatch(difficulty, false);
        }

        private void StartMatch(int difficulty, bool practice)
        {
            if (!practice) Difficulty = difficulty;
            matchCounter++;
            uint seed = unchecked((uint)System.Environment.TickCount * 2654435761u + matchCounter);
            // 練習モードは 1対1 だけ（相手が動かない決まりは2人用）
            Match = TeamSize > 1 && !practice ? new Sim(difficulty, MyChara, seed, TeamSize) : new Sim(difficulty, MyChara, seed);
            EnsureViews(Match.Fighters.Length);
            WinCounted = false;
            NewTitle = null;
            LastDrop = null;
            // 装備している武器の段（ポイントで解放したもの）。CPU は 1 段目のまま
            Match.SetWeaponLevel(0, Progress.Equipped(ProfileStore.Current, MyChara));
            LastReward = 0;
            Match.PadRules = true; // 技パッドの決まり（斬りのダメージと増える気。docs/thumb-pad-design.md の 10.I）
            if (practice) Match.StartPractice(PracticeCfg);
            Log.MatchStarted(Match, difficulty, MyChara);
            fx.Clear();
            moveFx.Clear();
            paint.Clear();
            impact.Clear();
            elem.Clear();
            camJuice.Reset();
            post.Reset();
            for (int i = 0; i < fviews.Length; i++)
            {
                if (fviews[i] == null) continue;
                fviews[i].ClearPaint();
                fviews[i].SetVisible(i < Match.Fighters.Length); // 1対1 にもどったら、3人目・4人目はかくす
            }
            ResetCombo();
            ResetPracticeStats();
            PopupList.Clear();
            Reader.Reset();
            CamRig.Shake = 0f;
            Paused = false;
            State = AppState.Play;
            acc = 0f;
            HandleEvents(Match.Events); // 1ラウンド目の RoundStart（カメラを戻す）
            Log.OnStep(Match);
            InputReader.Lock();
            wasLocked = false;
        }

        /// <summary>
        /// 練習の相手なしのときのロックオンの的：床のチョークの「×」と、その真ん中に立てた細いチョークの柱。
        /// Core の相手の元の場所（Sim.PracticeHome）に置く。見た目だけで、当たりはない（Prim.Make がコライダーを消す）。
        /// 柱は、ロックオンのカメラで床の「×」が自分の体のうしろに隠れるため（設計の返事 2026-12-03）
        /// </summary>
        private static GameObject BuildSoloMark(Transform parent)
        {
            GameObject g = new GameObject("SoloMark");
            g.transform.SetParent(parent, false);
            Vec3 h = Sim.PracticeHome;
            g.transform.localPosition = new Vector3(h.x, SoloMarkY, h.z);
            Material m = Prim.Unlit(Prim.Hex(ViewConfig.C_CHALK, 0.9f), null, true, false, true);
            for (int k = 0; k < 2; k++)
            {
                GameObject bar = Prim.Make(PrimitiveType.Cube, g.transform, m, "Stroke" + k);
                bar.transform.localRotation = Quaternion.Euler(0f, k == 0 ? 45f : -45f, 0f);
                bar.transform.localScale = new Vector3(SoloMarkLen, 0.01f, SoloMarkW);
            }
            // 柱（円柱の高さは scale.y の 2 倍なので、半分をわたして、床から立つように半分の高さに置く）
            GameObject post = Prim.Make(PrimitiveType.Cylinder, g.transform, m, "Post");
            post.transform.localPosition = new Vector3(0f, SoloPostH / 2f, 0f);
            post.transform.localScale = new Vector3(SoloPostW, SoloPostH / 2f, SoloPostW);
            g.SetActive(false);
            return g;
        }

        // 床の「×」と柱の大きさ（見た目だけ。数字は仮）
        private const float SoloMarkLen = 1.3f, SoloMarkW = 0.12f, SoloMarkY = 0.015f;
        private const float SoloPostH = 1.8f, SoloPostW = 0.08f;

        public void SetChara(CharaId c)
        {
            MyChara = c;
            PlayerPrefs.SetString(CharaPrefKey, CharaTable.Key(c));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// タイトルで武器の段のボタンを押した。解放ずみの段なら装備する。次の段なら、ポイントを使って解放する（そして装備する）。
        /// それより上の段は順番がまだなので何もしない。ポイントが足りなかったときだけ false
        /// </summary>
        public bool PickWeapon(int lv)
        {
            Profile p = ProfileStore.Current;
            int unlocked = Progress.Unlocked(p, MyChara);
            if (lv <= unlocked)
            {
                if (lv == Progress.Equipped(p, MyChara) || !Progress.Equip(p, MyChara, lv)) return true;
            }
            else if (lv == unlocked + 1)
            {
                if (Progress.UnlockNext(p, MyChara) != UnlockResult.Ok) return false;
                sfx.Play("point");
            }
            else return true;
            ProfileStore.Save();
            return true;
        }

        /// <summary>モードを選ぶ（1 = 1対1、2 = 2対2）。次に始める試合から変わる</summary>
        public void SetTeamSize(int n)
        {
            TeamSize = n >= 2 ? 2 : 1;
            PlayerPrefs.SetString(ModePrefKey, TeamSize == 2 ? "2v2" : "1v1");
            PlayerPrefs.Save();
        }

        public void ToggleAim()
        {
            CamRig.SetAimAssist(!CamRig.AimAssist);
        }

        /// <summary>ロックオン（タッチのときだけ効く）の ON／OFF</summary>
        /// <summary>ための段が上がった合図：段ごとに高さのちがう短い音、自分なら振動（iPhone）。見た目は MoveFx がキャラの状態から描く</summary>
        private void StageFeedback(SimEvent e)
        {
            int st = Mathf.RoundToInt(e.Value);
            if (st <= 0) return;
            float pitch = st == 1 ? 1f : st == 2 ? 1.26f : 1.6f; // ド・ミ・高いソのくらい
            sfx.Play("stage", pitch, e.Who == 0 ? 0.9f : 0.5f);
            if (st >= Rules.CHARGE_STAGES) sfx.Play("cast", 1.3f, e.Who == 0 ? 0.5f : 0.3f); // 満タン
            if (e.Who == 0) Haptics.Stage(st);
            moveFx.StageUp(e.Who, st);
        }

        private float holdPulseT;

        /// <summary>
        /// つかみの手ごたえ（音・振動・カメラ・文字）。振動は自分（0）にかかわるときだけ。ヒットストップは Core がかける。
        /// 振動の中身は Haptics の表（HapticCue）。エディタでは振動はなく、音と見た目だけ。
        /// </summary>
        private void GrabFeedback(SimEvent e)
        {
            bool me = e.Who == 0, onMe = e.Other == 0;
            switch (e.Type)
            {
                case SimEventType.GrabStance:
                    if (me && e.Value > 0.5f) Haptics.Play(HapticCue.StanceEnter);
                    break;
                case SimEventType.GrabMiss:
                    sfx.Play("swing", 0.8f, me ? 1f : 0.6f); // 空を切る音だけ（振動なし）
                    if (me) PadToast.Show("つかみ（はずれ）");
                    break;
                case SimEventType.GrabHit:
                {
                    sfx.Play("grab", Pitch(), 1f);
                    Fighter g = Match.Fighters[e.Who];
                    Fighter h = e.Other >= 0 ? Match.Fighters[e.Other] : null;
                    if (h != null) fx.Dust(V(h.Pos, 1.1f), ViewConfig.C_CHALK, 6, 3f, 1f);
                    if (me)
                    {
                        Haptics.Play(HapticCue.GrabHit);
                        camJuice.Zoom(ViewConfig.GRAB_ZOOM_DEG); // ほんの少し寄る
                        if (h != null) camJuice.Punch(new Vector3(h.Pos.x - g.Pos.x, 0f, h.Pos.z - g.Pos.z), ViewConfig.GRAB_PUNCH);
                        PadToast.Show("つかんだ");
                    }
                    if (onMe)
                    {
                        Haptics.Play(HapticCue.GrabbedHit);
                        PadToast.Show("つかまれた！");
                    }
                    holdPulseT = Haptics.HoldPulseInterval(1f); // つかんだ振動と重ならないように、1回目の脈は少しあと
                    break;
                }
                case SimEventType.GrabAttack:
                    // 1回ごとに：持つ側のなぐる動き・つかまれた側ののけぞり・軽い振動（自分がなぐったとき）。
                    // 当たった音・ダメージの数字・点滅・体力バーは Hit のできごとで出る
                    if (me) Haptics.Play(HapticCue.GrabAttack);
                    if (e.Who >= 0 && e.Who < 2) fviews[e.Who].GrabPunch();
                    if (e.Other >= 0 && e.Other < 2) fviews[e.Other].GrabRecoil();
                    break;
                case SimEventType.Throw:
                    sfx.Play("throw", Pitch(), 1f);
                    if (me)
                    {
                        Haptics.Play(HapticCue.ThrowStart);
                        PadToast.Show(ThrowLabel(e.Throw));
                    }
                    break;
                case SimEventType.ThrowLand:
                    sfx.Play("land", 0.9f, 1f);
                    CamRig.Shake = Mathf.Max(CamRig.Shake, ViewConfig.SHAKE_BIG_LAND);
                    fx.Dust(V(e.Pos), ColorOf(e.Who), 18, 7f, 3f);
                    if (onMe || me) Haptics.Play(HapticCue.ThrowLand); // 投げた側（Other）は相手が落ちたとき。投げられた側も同じ重さで知らせる
                    break;
                case SimEventType.GrabBreak:
                    sfx.Play("dash", 0.8f, 0.8f);
                    if (me) PadToast.Show(e.GrabEnd == GrabEndReason.Timeout ? "はなした（時間切れ）" : "ふりほどかれた");
                    if (onMe) PadToast.Show("ふりほどいた");
                    break;
                case SimEventType.EscapeInput:
                    if (me) Haptics.Play(HapticCue.EscapeTick);
                    break;
                case SimEventType.GrabCancel:
                    break;
                case SimEventType.GrabDropped:
                    if (me) PadToast.Show("つかみ（出せなかった）");
                    break;
            }
        }

        /// <summary>スマホの右手の操作を ボタン ⇔ ジェスチャー で切りかえる（端末に覚えさせる）</summary>
        public void ToggleControlMode()
        {
            PadSettings.SetMode(PadSettings.Mode == ControlMode.Button ? ControlMode.Gesture : ControlMode.Button);
            CancelHeldSmash();
            Reader.Reset();
        }

        /// <summary>
        /// ためているスマッシュを取り消す（技は出ない。すきもない）。メニューを開いた・閉じた・操作を切りかえたときに、
        /// Reader.Reset で指を離した扱いになってスマッシュが勝手に出ないようにする
        /// </summary>
        private void CancelHeldSmash()
        {
            if (Match != null && !Match.CpuP1) Match.CancelHeldSmash(0);
        }

        // ---- 練習（サンドバッグ）のダメージの記録（見た目だけ。Core は変えない）----
        /// <summary>続けて当てたダメージの合計（相手の体力が満タンに戻るまで＝PRACTICE_HEAL_WAIT 秒 当てなかったら 0 から）</summary>
        public float PracticeSum { get; private set; }
        /// <summary>その合計の当てた数</summary>
        public int PracticeHits { get; private set; }
        /// <summary>最後に当てたダメージ</summary>
        public float PracticeLast { get; private set; }
        /// <summary>いちばん大きかった合計（練習を始めてから）</summary>
        public float PracticeBest { get; private set; }
        private float practiceHitAt = -99f;

        private void ResetPracticeStats()
        {
            PracticeSum = 0f;
            PracticeHits = 0;
            PracticeLast = 0f;
            PracticeBest = 0f;
            practiceHitAt = -99f;
        }

        private void CountPracticeHit(SimEvent e)
        {
            if (Match == null || Match.Practice == null || e.Who != 1 || e.Other != 0) return;
            float t = Time.unscaledTime;
            if (t - practiceHitAt > Rules.PRACTICE_HEAL_WAIT)
            {
                PracticeSum = 0f;
                PracticeHits = 0;
            }
            practiceHitAt = t;
            PracticeSum += e.Value;
            PracticeHits++;
            PracticeLast = e.Value;
            if (PracticeSum > PracticeBest) PracticeBest = PracticeSum;
        }

        /// <summary>描く技の結果を、技パッドの文字と同じ場所に出す（気が足りないときに何も分からなかったので）</summary>
        private static void StrokeToast(SimEvent e)
        {
            switch (e.Outcome)
            {
                case StrokeOutcome.Cast:
                    PadToast.Show(e.Skill == GestureType.Circle ? "まる → シールド" : e.Skill == GestureType.Line ? "まっすぐ → チョーク砲" : "ジグザグ → いなずま");
                    break;
                case StrokeOutcome.NoKi:
                    PadToast.Show(PadSettings.Mode == ControlMode.Button ? "気が足りへん！「ため」ボタンでためてな" : "気が足りへん！ 長押しでためてな", 1.8f);
                    break;
                case StrokeOutcome.Fail:
                    PadToast.Show("形が分からへんかった（まる・まっすぐ・ジグザグ）", 1.4f);
                    break;
            }
        }

        private static string ThrowLabel(ThrowDir d)
        {
            switch (d)
            {
                case ThrowDir.Forward: return "前投げ";
                case ThrowDir.Back: return "後ろ投げ";
                case ThrowDir.Left: return "左投げ";
                case ThrowDir.Right: return "右投げ";
            }
            return "投げ";
        }

        /// <summary>自分が持っている間の脈（低くて弱い振動）。ふりほどかれる時間が近いほど間がつまる</summary>
        private void HoldPulse(float dt)
        {
            Fighter p = Match.P1;
            if (!p.Holding || dt <= 0f) return;
            holdPulseT -= dt;
            if (holdPulseT > 0f) return;
            float frac = p.HoldFrac;
            Haptics.Play(HapticCue.HoldPulse, 1f - frac);
            holdPulseT = Haptics.HoldPulseInterval(frac);
        }

        /// <summary>練習モード：気を減らさない／ふつう</summary>
        public void TogglePracticeKi()
        {
            PracticeCfg.KeepKi = !PracticeCfg.KeepKi;
        }

        /// <summary>練習モード：相手のようすを なし → 立っているだけ → シールド → ため → なし … と切りかえる</summary>
        public void CyclePracticeDummy()
        {
            DummyMode d = PracticeCfg.Dummy;
            PracticeCfg.Dummy = d == DummyMode.None ? DummyMode.Stand : d == DummyMode.Stand ? DummyMode.Shield : d == DummyMode.Shield ? DummyMode.Charge : DummyMode.None;
            if (Match != null && Match.Practice != null && PracticeCfg.Dummy != DummyMode.Shield) Match.P2.Shield = 0f;
        }

        public void ToggleHaptics()
        {
            Haptics.SetEnabled(!Haptics.Enabled);
        }

        public void ToggleLockOn()
        {
            CamRig.SetLockOn(!CamRig.LockOn);
        }

        /// <summary>JS: openMenu</summary>
        public void OpenMenu()
        {
            if (State != AppState.Play) return;
            Paused = true;
            InputReader.Unlock();
            CancelHeldSmash();
            Reader.Reset();
        }

        /// <summary>JS: closeMenu（止めている間に押したキーで動き出さない）</summary>
        public void CloseMenu()
        {
            PadSettings.Save();
            Paused = false;
            CancelHeldSmash();
            Reader.Reset();
            if (Match != null) Match.ClearPending(0);
            acc = 0f;
            InputReader.Lock();
            wasLocked = false;
        }

        /// <summary>JS: quitMatch（タイトルへ。キャラはそのまま止まって見えている）</summary>
        public void QuitMatch()
        {
            Log.MatchQuit();
            Paused = false;
            State = AppState.Title;
            // KO のゆっくり再生の途中でやめても、寄ったカメラや暗い画面がタイトルに残らないようにする
            camJuice.Reset();
            post.Reset();
            Reader.Reset();
            InputReader.Unlock();
            EnterHome();
        }

        /// <summary>試合からホームへ戻る：試合の見た目（弾・技の輪・塗料・粒）を片づけて、ホームの舞台にする</summary>
        private void EnterHome()
        {
            fx.Clear();
            moveFx.Clear();
            paint.Clear();
            impact.Clear();
            lines.Reset();
            CamRig.Shake = 0f;
            if (soloMark.activeSelf) soloMark.SetActive(false);
            home.Enter(false);
        }

        /// <summary>ボタンを押した音（GameGui から）</summary>
        public void UiClick()
        {
            sfx.Play("tap");
        }

        /// <summary>結果の画面の「もう一回」</summary>
        public void Again()
        {
            StartMatch(Difficulty);
        }

        /// <summary>結果の画面の「タイトルへ」</summary>
        public void BackToTitle()
        {
            State = AppState.Title;
            InputReader.Unlock();
            camJuice.Reset();
            post.Reset();
            EnterHome();
        }

        public void ToggleCommands()
        {
            ShowCmd = !ShowCmd;
        }

        // ================= 毎コマ（JS: main.js の loop）=================

        private void Update()
        {
            float raw = Time.unscaledDeltaTime;
            float dt = Mathf.Min(CamConfig.VIEW_DT_CAP, raw); // 見た目の1コマ（JS と同じく 0.033 で頭打ち）
            float nowMs = Time.unscaledTime * 1000f;
            sfx.Update();
            HandleGlobalKeys();
            if (PadSettings.Tempo != loggedTempo)
            {
                // テンポを変えたら、その行をログに残す
                loggedTempo = PadSettings.Tempo;
                Log.TempoChanged(loggedTempo);
            }

            bool running = State == AppState.Play && Match != null && !Paused;
            if (running)
            {
                Reader.ComboActive = Match.P1.ComboT > 0f; // 弱のコンボが続いている間は、技パッドの長押しにしない
                Reader.Holding = Match.P1.Holding;         // 持っている間は、右側の2本目を構えにしない
                Reader.Poll(CamRig);
                // テンポ（「調整」の全体の速さ）をかけた時間ぶん Core を進める。Core の中身は変わらない（StepClock）
                acc = StepClock.Accumulate(acc, raw, PadSettings.Tempo, MaxStepsPerFrame);
                int n = 0;
                while (acc >= Rules.STEP_DT && n < MaxStepsPerFrame)
                {
                    FrameInput fi = Reader.BuildFrameInput(CamRig.CamYaw);
                    Match.Step(fi);
                    HandleEvents(Match.Events);
                    Log.OnStep(Match);
                    acc -= Rules.STEP_DT;
                    n++;
                    if (State != AppState.Play) break;
                }
            }
            else
            {
                acc = 0f;
            }

            // 文字・粒・ゆれは止めている間も動く（JS: update のはじめ）
            PopupList.Update(dt);
            fx.UpdateDust(dt);
            CamRig.Shake = Mathf.Max(0f, CamRig.Shake - dt * ViewConfig.SHAKE_DECAY);

            if (State == AppState.Title)
            {
                // 起動画面：キャラとカメラは HomeStage が動かす（試合の Sim は見ない）
                home.Update(dt, nowMs);
            }
            else if (Match != null)
            {
                bool stepping = State == AppState.Play && !Paused;
                // 練習の相手なし：相手の体を出さず、床の印を出す（「立つ」などに切りかえたら、その場で体が出る）
                bool absent = Match.FoeAbsent;
                if (soloMark.activeSelf != absent) soloMark.SetActive(absent);
                for (int i = 0; i < Match.Fighters.Length; i++)
                {
                    Fighter f = Match.Fighters[i];
                    bool show = !Match.IsAbsent(f);
                    if (fviews[i].Visible != show) fviews[i].SetVisible(show);
                    if (!show) continue;
                    fviews[i].Sync(f, nowMs, dt);
                    // ため中の粒（JS: updateFighter の Math.random() < 0.4）
                    if (stepping && f.Charging && viewRnd.NextDouble() < ViewConfig.CHARGE_DUST_CHANCE)
                    {
                        Vector3 p = new Vector3(f.Pos.x + RandS(0.8f), 0.1f, f.Pos.z + RandS(0.8f)); // JS: rand(-0.8, 0.8)、0.1
                        fx.Dust(p, ColorOf(i), 1, 0.5f, 5f); // JS: dust(..., 1, 0.5, 5)
                    }
                }
                fx.SyncShots(Match, nowMs, stepping);
                bool assist = State == AppState.Play && !Paused && !Reader.StrokeActive;
                // タッチ：ロックオン（メニューで OFF にしたときはエイム補助をタッチ用の数値で）
                CamRig.TouchDevice = InputReader.TouchUI;
                moveFx.Update(Match, stepping ? dt * Match.TimeScale : 0f);
                HoldPulse(stepping ? raw : 0f);
                CamRig.UpdatePlay(Match, dt, assist, Reader.LastMoveX, Reader.LastMoveZ, viewRnd);
                camJuice.Apply(CamRig.Cam, Match, dt);
            }
            else
            {
                CamRig.UpdateTitle();
            }
            post.Update(State == AppState.Play ? Match : null, dt); // タイトルにもどったら KO の画面の効果は消す
            lines.Update(State == AppState.Play && !Paused ? Match : null, dt);

            // 当たったときの粒は、止めている間は止まり、KO のゆっくり再生ではゆっくり動く
            float fxScale = 1f;
            if (State == AppState.Play && Match != null) fxScale = Paused ? 0f : Match.TimeScale;
            elem.Update(State == AppState.Play ? Match : null, dt * fxScale); // 剣の属性：振っている間と、当たったあと体に残る粒
            impact.Update(dt * fxScale, CamRig.Cam);
            // 床の塗料：このコマにたまったしぶきを1回で書きこむ
            paint.Flush();
            // ログ：離した指を書き、ときどき書き出し用のスレッドにわたす
            Log.Frame();
        }

        // ================= ログを書き切る（アプリが裏に回る・閉じる）=================

        private void OnApplicationPause(bool paused)
        {
            if (Log != null) Log.AppPause(paused);
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && Log != null) Log.FlushNow();
        }

        private void OnApplicationQuit()
        {
            if (Log != null) Log.Close();
        }

        /// <summary>Esc・P・M でメニュー、H で技の表（JS: menu.js・hud.js のキー）</summary>
        private void HandleGlobalKeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) ToggleCommands();
            if (State != AppState.Play)
            {
                wasLocked = false;
                return;
            }
            // Esc でカーソルの固定が外れたら、そのままメニューを開く（エディタでは Esc で外れる）
            bool locked = InputReader.IsLocked;
            if (wasLocked && !locked && !Paused) OpenMenu();
            wasLocked = locked;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame && !Paused) OpenMenu();
            if (kb.pKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame)
            {
                if (Paused) CloseMenu();
                else OpenMenu();
            }
            if (kb.tKey.wasPressedThisFrame && !Paused) CycleElement();
        }

        /// <summary>
        /// 試合中に T で剣の属性を切りかえる（なし → 炎 → 氷 → 雷。仮の選び方。見た目だけ）。
        /// NOTE: 将来は武器のレベルで決まる（Elements.ForFighter）。そのときはこのキーをなくす
        /// </summary>
        private void CycleElement()
        {
            Element e = Elements.Next(Elements.Current);
            Elements.Current = e;
            if (Match == null) return;
            Color c = e == Element.None ? Popups.ColorOf(PopupColor.Chalk) : Elements.Hot(e);
            PopupList.Add(new Vector3(Match.P1.Pos.x, Match.P1.Pos.y + 3f, Match.P1.Pos.z), "剣の属性：" + Elements.Label(e), c, 1.2f, 22f);
        }

        /// <summary>
        /// 試合が終わったとき：低い確率でレア武器が落ちる（確率は Core の RareDrop）。
        /// 自分も CPU の試合（確かめ用の Sim.CpuP1）では落とさない
        /// </summary>
        private void RollRareDrop()
        {
            LastDrop = null;
            if (Match == null || Match.CpuP1) return;
            LastDrop = RareWeapons.RollAfterMatch(Match.Score[0] > Match.Score[1], viewRnd);
            if (LastDrop != null) sfx.PlayLater("cast", 1.0f); // 結果の文字のあとに鳴らす
        }

        private float RandS(float s)
        {
            return ((float)viewRnd.NextDouble() * 2f - 1f) * s;
        }

        /// <summary>同じ音が続いても単調にならないよう、高さを少しずらす</summary>
        private float Pitch()
        {
            return 1f + RandS(0.06f);
        }

        private void ResetCombo()
        {
            for (int i = 0; i < comboN.Length; i++)
            {
                comboN[i] = 0;
                lastHitAt[i] = -99f;
                comboVictim[i] = -1;
            }
        }

        /// <summary>
        /// 続けて当てた数を数える（受けた側の続きは切れる）。「N HIT!」の文字は GameGui が ComboCount・ComboLastHit を読んで出す
        /// </summary>
        private void CountCombo(SimEvent e)
        {
            comboN[e.Who] = 0;
            int a = e.Other;
            if (a < 0) return;
            float now = Time.unscaledTime;
            comboN[a] = now - lastHitAt[a] < FxConfig.COMBO_GAP ? comboN[a] + 1 : 1;
            lastHitAt[a] = now;
            comboVictim[a] = e.Who;
        }

        /// <summary>a が最後に当てた相手（まだ当てていなければ -1）</summary>
        public int ComboVictim(int a) { return comboVictim[a]; }

        /// <summary>a が続けて当てた数（1 なら続いていない）</summary>
        public int ComboCount(int a) { return comboN[a]; }

        /// <summary>a が最後に当てた時刻（Time.unscaledTime）</summary>
        public float ComboLastHit(int a) { return lastHitAt[a]; }

        private static uint ColorOf(int id)
        {
            return Sim.TeamOf(id) == 0 ? ViewConfig.C_P1 : ViewConfig.C_P2; // 色はチームで決まる（味方は自分と同じ色）
        }

        private static Vector3 V(Vec3 v, float y)
        {
            return new Vector3(v.x, y, v.z);
        }

        private static Vector3 V(Vec3 v)
        {
            return new Vector3(v.x, v.y, v.z);
        }

        /// <summary>Core で起きたことから、音・粒・ゆれ・文字を出す（JS ではルールの関数の中に直接書いてあった）</summary>
        private void HandleEvents(List<SimEvent> events)
        {
            // 自分の描く技の結果がこの回にあれば、「取り消し」は出さない（長押しせずに描いた線で、はじいたスマッシュを取り消したとき）
            bool myStroke = false;
            for (int i = 0; i < events.Count; i++)
                if (events[i].Type == SimEventType.Stroke && events[i].Who == 0) myStroke = true;
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent e = events[i];
                switch (e.Type)
                {
                    case SimEventType.RoundStart:
                        CamRig.ResetForRound(Match.P1.Pos);
                        Reader.CancelStroke();
                        camJuice.Reset();
                        ResetCombo();
                        elem.Clear();
                        break;
                    case SimEventType.Hit:
                    {
                        // Who = 受けた側、Other = 当てた側。剣士の3つ目（Combo == 2）は「しめ」で強くする
                        Fighter atk = e.Other >= 0 ? Match.Fighters[e.Other] : null;
                        bool finisher = e.Kind == HitKind.Slash && atk != null && atk.Combo == CharaTable.JabHits(atk.Chara) - 1;
                        // 墨の当たりは、剣士より一段重くする（ゆれ 1.35 倍・音を一段上の重さで低く。docs/chara-moves-design.md の 3 章）
                        bool heavy = atk != null && atk.Chara == CharaId.Sumi;
                        float shake = Mathf.Min(ViewConfig.SHAKE_HIT_MAX, ViewConfig.SHAKE_HIT_BASE + e.Value * ViewConfig.SHAKE_HIT_PER_DMG);
                        if (heavy) shake = Mathf.Min(ViewConfig.SHAKE_HIT_MAX * 1.35f, shake * 1.35f);
                        CamRig.Shake = Mathf.Max(CamRig.Shake, shake);
                        string hs = "hit";
                        if (e.Kind == HitKind.Slash && atk != null) hs = finisher ? "hit3" : atk.Combo == 1 ? "hit2" : "hit";
                        else if (e.Value >= 20f) hs = "hit3";
                        if (heavy) hs = hs == "hit" ? "hit2" : "hit3";
                        sfx.Play(hs, Pitch() * (heavy ? 0.85f : 1f), 1f);
                        if (heavy && !finisher && e.Value >= 12f) finisher = true; // 振動も「しめ」と同じ重さ
                        fx.Dust(V(e.Pos, 1.2f), ColorOf(e.Who), 12, 8f); // JS: dust(t.pos.setY(1.2), t.color, 12, 8)（受けた側のチョークのかけら）
                        feel.Hit(Match, e, finisher);
                        // 剣の属性（炎・氷・雷）：剣とはたきが当たったときだけ。当てた側に属性がなければ何も出ない
                        if (e.Kind == HitKind.Slash || e.Kind == HitKind.Bash) elem.Hit(Match, e, finisher);
                        float dsize = ViewConfig.DMG_POPUP_SIZE * (1f + Mathf.Max(0f, e.Value - 9f) / 40f); // 大きいダメージほど大きい数字（JS にない）
                        PopupList.Add(new Vector3(e.Pos.x + RandS(ViewConfig.DMG_POPUP_JITTER), e.Pos.y + ViewConfig.DMG_POPUP_Y, e.Pos.z),
                            "-" + Mathf.RoundToInt(e.Value), Popups.ColorOf(PopupColor.Chalk), ViewConfig.DMG_POPUP_LIFE, dsize);
                        CountCombo(e);
                        CountPracticeHit(e);
                        break;
                    }
                    case SimEventType.Blocked:
                        if (e.Reason == BlockReason.Armor)
                        {
                            // スマッシュのアーマーではじいた：固い音・白い火花・軽い振動（自分がはじいたときだけ）。ポップ「こらえた」は Core が出す
                            sfx.Play("block", 1.35f, 0.9f);
                            fx.Dust(V(e.Pos, 1.2f), ViewConfig.C_CHALK, 10, 9f, 2f);
                            if (e.Who == 0) Haptics.Play(HapticCue.ArmorBlock);
                        }
                        else if (e.Reason == BlockReason.Shield)
                        {
                            sfx.Play("block", Pitch(), 1f);
                            fx.Dust(V(e.Pos, 1.2f), ViewConfig.C_SHIELD, 6); // JS: dust(t.pos.setY(1.2), C.shield, 6)
                            feel.ShieldBlock(Match, e);
                        }
                        break;
                    case SimEventType.Reflect:
                        sfx.Play("block", Pitch(), 1f);
                        feel.Reflect(e);
                        break;
                    case SimEventType.Ko:
                        CamRig.Shake = Mathf.Max(CamRig.Shake, ViewConfig.SHAKE_KO);
                        sfx.Play("ko");
                        fx.Dust(V(e.Pos, 1f), ColorOf(e.Who), 40, 12f, 8f); // JS: dust(t.pos.setY(1), t.color, 40, 12, 8)
                        feel.Ko(Match, e);
                        break;
                    case SimEventType.RoundEnd:
                        sfx.PlayLater("point", 0.3f); // JS: setTimeout(() => sfx('point'), 300)
                        break;
                    case SimEventType.MatchEnd:
                        // 通算の勝ち数と称号（Who = 勝った側）。自分も CPU の試合（見本・自動撮影）は数えない。途中でやめた試合はここに来ない
                        // 称号は「この試合の前と後の勝ち数」から決めるので、勝ち数をどこに保存していても同じ
                        if (e.Who == 0 && !Match.CpuP1)
                        {
                            int winsBefore = WinRecord.Wins;
                            WinRecord.AddWin();
                            NewTitle = Titles.Earned(winsBefore, WinRecord.Wins);
                            WinCounted = true;
                        }
                        // 記録（勝ち負け・ポイント）。自分も CPU の試合（見本・自動撮影）は記録しない
                        LastReward = Match.CpuP1 ? 0 : ProfileStore.RecordMatch(MatchResult.From(Match));
                        State = AppState.Result;
                        Reader.Reset();
                        InputReader.Unlock();
                        RollRareDrop();
                        break;
                    case SimEventType.Cast:
                        sfx.Play("cast");
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 14, 7f); // JS: dust(f.pos.setY(1), f.color, 14, 7)
                        feel.Cast(e);
                        break;
                    case SimEventType.Shot:
                        if (e.Kind == HitKind.Air || e.Kind == HitKind.Arrow) sfx.Play("shot", Pitch(), 1f);
                        feel.Shot(e);
                        break;
                    case SimEventType.Swing:
                        sfx.Play("swing", Pitch(), 1f);
                        break;
                    case SimEventType.Jump:
                        sfx.Play("jump", Pitch(), 1f);
                        break;
                    case SimEventType.BigJump:
                        sfx.Play("cast");
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 18, 6f, 2f); // JS: dust(f.pos, f.color, 18, 6, 2)
                        break;
                    case SimEventType.Dash:
                        sfx.Play("dash", Pitch(), 1f);
                        fx.Dust(V(e.Pos, 0.2f), ViewConfig.C_CHALK, 6, 3f, 1f); // JS: dust(f.pos.setY(0.2), C.chalk, 6, 3, 1)
                        break;
                    case SimEventType.Land:
                        sfx.Play("land", Pitch(), 1f);
                        break;
                    case SimEventType.BigLand:
                        CamRig.Shake = Mathf.Max(CamRig.Shake, ViewConfig.SHAKE_BIG_LAND);
                        fx.Dust(V(e.Pos), ColorOf(e.Who), 30, 10f, 4f); // JS: dust(f.pos, f.color, 30, 10, 4)
                        feel.BigLand(e);
                        break;
                    case SimEventType.BulletGone:
                        if (e.End == BulletEnd.Ground || e.End == BulletEnd.Out)
                            fx.Dust(V(e.Pos), ColorOf(e.Who), 6, 3f); // JS: dust(bp, color, 6, 3)
                        if (e.End == BulletEnd.Ground) feel.BulletGround(e);
                        break;
                    case SimEventType.BoltStrike:
                        sfx.Play("zap");
                        CamRig.Shake = Mathf.Max(CamRig.Shake, ViewConfig.SHAKE_BOLT);
                        fx.Dust(V(e.Pos, 0.2f), ViewConfig.C_BOLT, 22, 10f, 6f); // JS: dust((b.x, 0.2, b.z), C.bolt, 22, 10, 6)
                        feel.BoltStrike(e);
                        break;
                    case SimEventType.Popup:
                        PopupList.Add(new Vector3(e.Pos.x, e.Pos.y + ViewConfig.POPUP_Y, e.Pos.z), e.Text, Popups.ColorOf(e.Color), ViewConfig.POPUP_LIFE, e.Size);
                        break;
                    case SimEventType.Fizzle:
                        sfx.Play("fizzle");
                        break;
                    // ---- 技パッドの技（JS にない）----
                    case SimEventType.GroundMove:
                    {
                        Fighter mf = Match.Fighters[e.Who];
                        bool wound = !Rules.IsSmash(e.Move) && Rules.Move(mf.Chara, e.Move).Startup > 0f; // 「出るまで」のある技は、出しはじめ（MoveWindup）で知らせ済み
                        sfx.Play("swing", Pitch() * (1f - 0.05f * e.Value) * (mf.Chara == CharaId.Sumi ? 0.8f : 1f), 1f);
                        moveFx.Fire(e, mf);
                        if (e.Who == 0 && !wound) PadToast.Show(PadToast.Label(e.Move, Mathf.RoundToInt(e.Value)));
                        break;
                    }
                    case SimEventType.MoveWindup:
                        // 「出るまで」のある技（墨）を出しはじめた：低い音で知らせる。振りの線と当たりは出るまでが過ぎた回（GroundMove・Swing）
                        sfx.Play("dash", Pitch() * 0.6f, 0.7f);
                        if (e.Who == 0 && e.Move != GroundMove.Jab) PadToast.Show(PadToast.Label(e.Move, 0));
                        break;
                    case SimEventType.MoveInterrupted:
                        if (e.Who == 0) PadToast.Show((e.Move == GroundMove.Jab ? "弱" : PadToast.Label(e.Move, 0)) + "（つぶされた）");
                        break;
                    case SimEventType.SmashCharge: // スマッシュのための段が上がった（Value = 段。0 はためはじめ）
                    case SimEventType.ChargeStage: // 長押しの気ための段が上がった
                        StageFeedback(e);
                        break;
                    case SimEventType.SmashCancel:
                        if (e.Who == 0 && !myStroke) PadToast.Show("取り消し");
                        break;
                    case SimEventType.Stroke:
                        if (e.Who == 0) StrokeToast(e);
                        break;
                    case SimEventType.MoveDropped:
                        if (e.Who == 0) PadToast.Show(PadToast.Label(e.Move, 0) + "（出せなかった）");
                        break;
                    // ---- つかみ（JS にない。docs/thumb-pad-design.md の 9 章）----
                    case SimEventType.GrabStance:
                    case SimEventType.GrabMiss:
                    case SimEventType.GrabHit:
                    case SimEventType.GrabAttack:
                    case SimEventType.Throw:
                    case SimEventType.ThrowLand:
                    case SimEventType.GrabBreak:
                    case SimEventType.EscapeInput:
                    case SimEventType.GrabCancel:
                    case SimEventType.GrabDropped:
                        GrabFeedback(e);
                        break;
                }
            }
            lines.React(Match, events); // 集中線（一本・大きい当たり・自分の技やダッシュ）
        }

        private void OnDestroy()
        {
            if (Log != null) Log.Close();
            if (manga != null) manga.Dispose();
        }

        private void OnGUI()
        {
            gui.Draw();
        }
    }
}
