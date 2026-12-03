using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Cameras;
using ChalkDuel.Game.Ui;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.LowLevel;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// タッチ（スマホ）の操作。カメラは自動のロックオン、右親指は技だけ（docs/thumb-pad-design.md）。
    /// 指を置いた場所で役目が決まる：
    ///  - 画面の上の「≡ メニュー」：GameGui が受ける
    ///  - 右下のボタン：ジャンプ（ボタン操作のときは 攻撃・ダッシュ・ため も）
    ///  - 左 40%：スティック（指を置いたところが中心）。はじくとダッシュ
    ///  - のこりの右側：
    ///    - ジェスチャー：技パッド（タップ＝弱、なでる＝強、はじく＝スマッシュ、長押し＝ため、長押しから描く＝描く技。
    ///      長押しせずに「まる」「ジグザグ」を描いても描く技になる）
    ///    - ボタン操作：なぞると描く技（ちょんと触ると攻撃）。攻撃ボタンの指はタップ＝弱、なでる＝強、はじく＝スマッシュ（長押しはない）
    ///  どちらにするかは PadSettings.Mode（メニューの「操作」で切りかえる）。
    ///  - 右側に2本目の指（ジェスチャーのときだけ）：つかみの構え（2本の間をちぢめるとつかむ。docs/thumb-pad-design.md の 9 章）
    /// 指は何本でも同時に使える。技パッドは指1本だけ。右側の2本目はつかみの構えだけに使い、3本目は何もしない。
    /// 技パッドの見分けは Core の ThumbPad（UnityEngine を使わないので EditMode でテストできる）。
    /// 長さ・速さは TouchLayout.CssPx で CSS ピクセルにそろえてから ThumbPad にわたす。時刻は指のできごとの時刻（InputState の秒）。
    /// 指の読み取りは EnhancedTouch（TouchOverlay が有効にする）。有効でなければ何もしない。
    /// </summary>
    public sealed partial class InputReader
    {
        private const int NoTouch = int.MinValue;
        /// <summary>技パッドの指の通った線を残す秒（見た目だけ）</summary>
        public const float TrailLife = 0.5f;

        /// <summary>
        /// タッチで遊んでいる（JS: touchUI）。スマホ（Application.isMobilePlatform）ならはじめから、そうでなければ指でふれたら true。
        /// true の間はカーソルを固定しない。GameGui は十字の点やマウスの説明をかくすのに使う。OrbitCamera はロックオンに使う。
        /// </summary>
        public static bool TouchUI { get; private set; }

        private int joyId = NoTouch;           // JS: joy
        private Vector2 joyOrigin, joyPos;
        private int padId = NoTouch;           // 技パッドの指（ボタン操作では攻撃ボタンの指）
        private int chargeBtnId = NoTouch;     // ボタン操作の「ため」ボタンの指
        // 技パッドの指の通った点（画面のピクセル、左上が原点）と時刻（Time.unscaledTimeAsDouble）。長押しせずに描いた線を見分けるのに使う
        private readonly List<Vec2> padPts = new List<Vec2>(256);
        private readonly List<double> padPtsT = new List<double>(256);
        private const int PadPtsMax = 600;
        private int strokeTouchId = NoTouch;   // 技パッドで描いている線の指（= padId）
        private bool strokeFromPad;
        private double lastTouchPoll;
        private ThumbPad pad;
        private StickFlick stickFlick;
        // 技パッドから Core へ（次の FrameInput でわたす）
        private GroundMove pendMove, padSent;
        private bool smashHeld, pendCancel, padCharge;
        private double padSmashT = -1;
        /// <summary>スマッシュを離したときの段（離したコマの次の FrameInput で1回わたす）</summary>
        private int pendStage;
        // つかみ（右側の2本指。Core の Pinch で見分ける）
        private Pinch pinch;
        private int grabA = NoTouch, grabB = NoTouch; // 構えの2本の指（A は前から置いていた技パッドの指）
        private Vector2 grabPosA, grabPosB, padPos;
        private bool pendGrabTry, pendGrabCancel;

        /// <summary>自分が相手をつかんで持っている（GameRoot が毎コマ Core の Fighter.Holding から入れる）。持っている間、右側の2本目は構えにしない</summary>
        public bool Holding;

        /// <summary>弱のコンボが続いている（GameRoot が毎コマ Core の Fighter.ComboT から入れる）。連打中の見分けに使う</summary>
        public bool ComboActive;

        /// <summary>技パッドの指の通った点（画面のピクセル、左上が原点）と時刻（Time.unscaledTime）。TouchOverlay が描く</summary>
        public readonly List<Vector3> PadTrail = new List<Vector3>(128);

        /// <summary>スティックの指がある（TouchOverlay が描く）</summary>
        public bool JoyActive { get { return joyId != NoTouch; } }
        /// <summary>スティックの中心（指を置いたところ。左上が原点のピクセル）</summary>
        public Vector2 JoyOrigin { get { return joyOrigin; } }
        /// <summary>スティックの指のいまの位置</summary>
        public Vector2 JoyPos { get { return joyPos; } }
        /// <summary>技パッドで気をためている（長押し）</summary>
        public bool PadCharging { get { return padCharge; } }
        /// <summary>ボタン操作の「ため」ボタンを押している</summary>
        public bool ChargeButtonHeld { get { return chargeBtnId != NoTouch; } }
        /// <summary>技パッドのいまの段階（TouchOverlay・テスト用）</summary>
        public PadPhase PadPhase { get { return pad != null ? pad.Phase : PadPhase.Idle; } }

        /// <summary>Play のはじめに1回（TouchOverlay から）。スマホならはじめからタッチの表示にする（JS: matchMedia('(pointer: coarse)')）</summary>
        internal static void InitTouchUI()
        {
            TouchUI = Application.isMobilePlatform;
        }

        /// <summary>指でふれた（JS: pointerdown の touchUI = true）</summary>
        internal static void MarkTouchUsed()
        {
            TouchUI = true;
        }

        private void EnsurePad()
        {
            if (pad != null) return;
            PadSettings.Load();
            pad = new ThumbPad(PadSettings.Cfg);
            stickFlick = new StickFlick(PadSettings.Cfg);
            pinch = new Pinch(PadSettings.Cfg);
        }

        /// <summary>指の状態をすべて捨てる（JS: openMenu の joy = null など）。置いたままの指は、離すまで何もしない</summary>
        private void ResetTouch()
        {
            joyId = NoTouch;
            padId = NoTouch;
            chargeBtnId = NoTouch;
            padPts.Clear();
            padPtsT.Clear();
            if (pad != null) pad.Cancel();
            grabA = NoTouch;
            grabB = NoTouch;
            if (pinch != null) pinch.Reset();
            pendGrabTry = false;
            pendGrabCancel = false;
            pendMove = GroundMove.None;
            smashHeld = false;
            pendCancel = false;
            padCharge = false;
            padSmashT = -1;
            pendStage = 0;
            strokeFromPad = false;
        }

        /// <summary>いまの技パッドのための段（0〜3）。スマッシュのため中、長押しの気ため中、離したばかりのスマッシュ</summary>
        private int PadStageNow()
        {
            int st = pendStage;
            if (pad == null) return st;
            double now = InputState.currentTime;
            if (smashHeld && padSmashT >= 0) st = Mathf.Max(st, pad.Cfg.StageOf(now - padSmashT));
            else if (padId != NoTouch && pad.Phase == PadPhase.Hold) st = Mathf.Max(st, pad.Cfg.StageOf(now - pad.T0));
            return st;
        }

        /// <summary>技パッドのいまの段（TouchOverlay・テスト用）</summary>
        public int PadStage { get { return PadStageNow(); } }

        private bool Tracked(int id)
        {
            return id == joyId || id == padId || id == strokeTouchId || id == chargeBtnId || id == grabA || id == grabB;
        }

        /// <summary>指を読む。指が1本でも画面にふれていれば true（そのコマはマウスのボタンを読まない）</summary>
        private bool PollTouch(OrbitCamera cam, float sw, float sh)
        {
            if (!EnhancedTouchSupport.enabled) return false;
            EnsurePad();
            var touches = ETouch.activeTouches;
            double now = InputState.currentTime;
            int n = touches.Count;
            float k = TouchLayout.CssPx;
            for (int i = 0; i < n; i++)
            {
                ETouch t = touches[i];
                int id = t.touchId;
                Vector2 sp = t.screenPosition;
                Vector2 p = new Vector2(sp.x, sh - sp.y); // 左上が原点にする
                TouchPhase ph = t.phase;
                double tt = t.time;
                if (ph == TouchPhase.Began)
                {
                    TouchDown(id, p, t.startTime, sw, sh, k);
                }
                else if (ph == TouchPhase.Moved)
                {
                    TouchMove(id, p, tt, k);
                }
                else if (ph == TouchPhase.Ended)
                {
                    // 前に読んだあとに置いて、もう離した指（Began を見ていない）は、置いてすぐ離したとみなす
                    if (!Tracked(id) && t.startTime > lastTouchPoll) TouchDown(id, p, t.startTime, sw, sh, k);
                    TouchMove(id, p, tt, k);
                    TouchUp(id, p, tt, k);
                }
                else if (ph == TouchPhase.Canceled)
                {
                    // OS が取り消した指（電話・通知・画面の端からのジェスチャーなど）からは何も出さない。
                    // Began を見ていない指は、はじめから無かったことにする
                    if (Tracked(id)) TouchCancel(id);
                }
            }
            // 動いていないコマでも時間は進む（動かさずに置いていると長押しになる）
            if (padId != NoTouch && pad.Phase == PadPhase.Pending) HandlePad(pad.Tick(now), Vector2.zero, k);
            lastTouchPoll = now;
            TrimTrail();
            return n > 0;
        }

        /// <summary>指を置いた（JS: pointerdown）</summary>
        private void TouchDown(int id, Vector2 p, double t, float sw, float sh, float k)
        {
            TouchRole role = TouchDownRole(id, p, t, sw, sh, k);
            if (LogSink != null) LogSink.TouchRoleDecided(id, role, p); // 記録するだけ（役目の決め方は変えない）
        }

        /// <summary>指の役目を決めて、その役目を返す</summary>
        private TouchRole TouchDownRole(int id, Vector2 p, double t, float sw, float sh, float k)
        {
            MarkTouchUsed();
            // 画面の上のボタン（≡ メニュー）は GameGui が受ける（JS: canvas の上の HTML のボタン）
            if (GameGui.PointerOverUi(p)) return TouchRole.Ui;
            if (TouchLayout.HitButton(TouchLayout.Jump, p, sw, sh))
            {
                pendJump = true;
                return TouchRole.Jump;
            }
            bool buttons = PadSettings.Mode == ControlMode.Button;
            if (buttons)
            {
                if (TouchLayout.HitButton(TouchLayout.Attack, p, sw, sh))
                {
                    if (padId != NoTouch) return TouchRole.None;
                    StartPad(id, p, t, k, true);
                    return TouchRole.Attack;
                }
                if (TouchLayout.HitButton(TouchLayout.Dash, p, sw, sh))
                {
                    pendDash = true;
                    return TouchRole.Dash;
                }
                if (TouchLayout.HitButton(TouchLayout.Charge, p, sw, sh))
                {
                    if (chargeBtnId == NoTouch) chargeBtnId = id;
                    return TouchRole.Charge;
                }
            }
            if (!TouchLayout.InPad(p, sw))
            {
                if (joyId != NoTouch) return TouchRole.None;
                joyId = id;
                joyOrigin = p;
                joyPos = p;
                stickFlick.Reset(t);
                return TouchRole.Stick;
            }
            if (buttons)
            {
                // ボタン操作：右側はなぞると描く技（ちょんと触るだけなら攻撃。Web 版の描くエリアと同じ）
                if (StrokeActive) return TouchRole.DrawBusy;
                BeginStroke(p, false);
                strokeTouchId = id;
                return TouchRole.Draw;
            }
            // ジェスチャー：構えの2本がまだ置いてある間は、右側のほかの指は何もしない（右側の2本指は、ほかの操作に使わない）
            if (grabA != NoTouch || grabB != NoTouch)
            {
                GrabStray("extra");
                return TouchRole.None;
            }
            // 右側に2本目：つかみの構え
            if (padId != NoTouch) return GrabDown(id, p, t, k);
            if (StrokeActive) return TouchRole.None;
            StartPad(id, p, t, k, false);
            return TouchRole.Pad;
        }

        /// <summary>技パッドの指にする。noHold = 長押し（気ため・描く）にしない（ボタン操作の攻撃ボタン）</summary>
        private void StartPad(int id, Vector2 p, double t, float k, bool noHold)
        {
            padId = id;
            padPos = p;
            pad.Down(t, Css(p, k), ComboActive, noHold);
            padSent = GroundMove.None;
            PadTrail.Clear();
            AddTrail(p);
            padPts.Clear();
            padPtsT.Clear();
            AddPadPt(p, k);
        }

        /// <summary>技パッドの指の点をためる（前の点から 3 CSS ピクセルより動いたときだけ。描く線と同じ）</summary>
        private void AddPadPt(Vector2 p, float k)
        {
            if (padPts.Count >= PadPtsMax) return;
            if (padPts.Count > 0)
            {
                Vec2 l = padPts[padPts.Count - 1];
                float dx = p.x - l.x, dy = p.y - l.y;
                float min = GestureConfig.STROKE_MIN_STEP * k;
                if (dx * dx + dy * dy <= min * min) return;
            }
            padPts.Add(new Vec2(p.x, p.y));
            padPtsT.Add(Time.unscaledTimeAsDouble);
        }

        /// <summary>
        /// 長押しせずに描いた線か（ジェスチャーのとき、なでる・はじくと見分けた指を離したときに見る）。
        /// 「まる」と、角が2つ以上の「ジグザグ」だけ（まっすぐは強攻撃・スマッシュと区別できないので、長押ししてから描く）。
        /// 角1つのジグザグは、はじいて戻した指と見分けられないので入れない。
        /// </summary>
        private bool IsDirectDraw(PadEvent r)
        {
            if (pad.NoHold) return false;
            if (r != PadEvent.Tilt && r != PadEvent.SmashRelease && r != PadEvent.SmashCancel) return false;
            if (padPts.Count < 6) return false;
            GestureResult g = ChalkDuel.Core.Gesture.Recognize(padPts, Screen.width, Screen.height);
            return g.Type == GestureType.Circle || (g.Type == GestureType.Zigzag && g.Corners >= GestureConfig.ZIG_MIN_CORNERS);
        }

        /// <summary>長押しせずに描いた線を、描く技としてわたす。はじいてスマッシュをためていたら取り消す</summary>
        private void DirectDraw(int id, PadEvent r)
        {
            if (r != PadEvent.Tilt && !pad.UpStartedSmash)
            {
                // はじいた（SmashStart）ときにわたした技がまだ Core に届いていなければ、わたすのをやめるだけ。届いていれば取り消す
                if (pendMove != GroundMove.None && pendMove == padSent) pendMove = GroundMove.None;
                else pendCancel = true;
            }
            smashHeld = false;
            padSmashT = -1;
            pendStage = 0;
            padCharge = false;
            Stroke.Clear();
            strokeTimes.Clear();
            for (int i = 0; i < padPts.Count; i++)
            {
                Stroke.Add(padPts[i]);
                strokeTimes.Add(padPtsT[i]);
            }
            strokeT0 = padPtsT.Count > 0 ? padPtsT[0] : Time.unscaledTimeAsDouble;
            StrokeActive = true;
            strokeFromKey = false;
            strokeFromPad = false;
            strokeTouchId = id;
            FinishStroke();
        }

        private static Vec2 Css(Vector2 p, float k)
        {
            return new Vec2(p.x / k, p.y / k);
        }

        /// <summary>指が動いた（JS: pointermove）</summary>
        private void TouchMove(int id, Vector2 p, double t, float k)
        {
            if (id == joyId)
            {
                joyPos = p;
                float r0 = TouchLayout.StickRadius(Screen.width, Screen.height);
                if (r0 > 0f && stickFlick.Update(t, (joyPos - joyOrigin).magnitude / r0)) pendDash = true;
            }
            if (id == strokeTouchId && StrokeActive) AddPoint(p, GestureConfig.STROKE_MIN_STEP * k);
            if (id == padId)
            {
                padPos = p;
                AddTrail(p);
                AddPadPt(p, k);
                HandlePad(pad.Move(t, Css(p, k)), p, k);
            }
            if (id == grabA || id == grabB)
            {
                if (id == grabA) grabPosA = p;
                else grabPosB = p;
                if (pinch.Active && pinch.Move(t, Css(grabPosA, k), Css(grabPosB, k)))
                {
                    pendGrabTry = true;
                    LogGrab(false);
                }
            }
        }

        /// <summary>指を離した（JS: endPointer）</summary>
        private void TouchUp(int id, Vector2 p, double t, float k)
        {
            if (id == joyId) joyId = NoTouch;
            if (id == chargeBtnId) chargeBtnId = NoTouch;
            if (id == grabA || id == grabB)
            {
                // どちらかを離したら構えは終わり。もう1本は離すまで何もしない
                PinchResult r = pinch.Up(t);
                if (r != PinchResult.Fired)
                {
                    pendGrabCancel = true;
                    PadToast.Show("つかみ やめた");
                    LogGrab(true);
                }
                grabA = NoTouch;
                grabB = NoTouch;
            }
            else if (id == padId)
            {
                PadEvent r = pad.Up(t, Css(p, k));
                AddPadPt(p, k);
                if (IsDirectDraw(r))
                {
                    DirectDraw(id, r);
                    LogPad(id, PadEvent.DrawEnd, GroundMove.None, t);
                    padId = NoTouch;
                    return;
                }
                if (pad.UpStartedSmash) HandlePad(PadEvent.SmashStart, p, k);
                if (pad.UpStartedDraw) HandlePad(PadEvent.DrawStart, p, k);
                HandlePad(r, p, k);
                LogPad(id, r, padSent, t);
                padId = NoTouch;
            }
            else if (id == strokeTouchId && StrokeActive) FinishStroke();
        }

        /// <summary>
        /// OS が取り消した指（TouchPhase.Canceled）。その指からは何も出さずに、役目を終える。
        ///  - 技パッドの指：弱・強・スマッシュを出さない。ためているスマッシュは取り消す。気ためはやめる。描きかけの線は捨てる
        ///  - つかみの構えの指：構えを解く。GrabCancel のすきは付けない。もう1本は離すまで何もしない
        ///  - 左のスティックの指：まん中に戻す（ダッシュも出さない）
        ///  - ボタン操作の「ため」ボタンの指：はなした扱い。なぞっていた線（ボタン操作の右側）は捨てる
        /// 指の記録（pad・grab の行）は書かない（ログの決まりにない答えになるため）。
        /// </summary>
        private void TouchCancel(int id)
        {
            if (id == joyId) joyId = NoTouch; // 指が無ければ StickInput は 0（まん中）を返す
            if (id == chargeBtnId) chargeBtnId = NoTouch;
            if (id == grabA || id == grabB)
            {
                pinch.Reset(); // 構え（Stance）が false になる。pendGrabCancel は立てない
                grabA = NoTouch;
                grabB = NoTouch;
            }
            else if (id == padId)
            {
                if (smashHeld)
                {
                    // はじいた（SmashStart）ときにわたした技がまだ Core に届いていなければ、わたすのをやめるだけ。届いていれば取り消す
                    if (pendMove != GroundMove.None && pendMove == padSent) pendMove = GroundMove.None;
                    else pendCancel = true;
                }
                pad.Abort(); // Up を呼ばないので、弱・強・スマッシュは出ない
                smashHeld = false;
                padSmashT = -1;
                padCharge = false;
                pendStage = 0;
                if (StrokeActive && strokeFromPad && strokeTouchId == id) CancelStroke();
                PadTrail.Clear();
                padId = NoTouch;
            }
            else if (id == strokeTouchId && StrokeActive) CancelStroke();
        }

        /// <summary>技パッドのできごとを、Core にわたす入力にする</summary>
        private void HandlePad(PadEvent ev, Vector2 p, float k)
        {
            switch (ev)
            {
                case PadEvent.Jab:
                    pendMove = padSent = GroundMove.Jab;
                    PadToast.Show(Holding ? "つかみ攻撃" : "弱"); // ダッシュ攻撃になったときは Core の GroundMove で上書きされる
                    break;
                case PadEvent.Tilt:
                    pendMove = padSent = ThumbPad.MoveOf(pad.Dir, false);
                    break;
                case PadEvent.SmashStart:
                    pendMove = padSent = ThumbPad.MoveOf(pad.Dir, true);
                    smashHeld = true;
                    padSmashT = pad.PhaseT;
                    break;
                case PadEvent.SmashRelease:
                    smashHeld = false;
                    pendStage = padSmashT >= 0 ? pad.Cfg.StageOf(pad.LastT - padSmashT) : 0;
                    break;
                case PadEvent.SmashCancel:
                    smashHeld = false;
                    pendCancel = true;
                    PadToast.Show("取り消し");
                    break;
                case PadEvent.HoldStart:
                    padCharge = true;
                    PadToast.Show("ため（気）");
                    break;
                case PadEvent.DrawStart:
                {
                    padCharge = false;
                    // 長押しした点から描きはじめる（画面のピクセルにもどす）
                    Vec2 h = pad.HoldPos;
                    BeginStroke(new Vector2(h.x * k, h.y * k), false);
                    strokeTouchId = padId;
                    strokeFromPad = true;
                    AddPoint(p, GestureConfig.STROKE_MIN_STEP * k);
                    break;
                }
                case PadEvent.HoldEnd:
                    padCharge = false;
                    break;
                case PadEvent.DrawEnd:
                    if (StrokeActive && strokeTouchId == padId) FinishStroke();
                    break;
                case PadEvent.Miss:
                    PadToast.Show("なし");
                    break;
            }
        }

        /// <summary>
        /// 右側に2本目の指を置いた。構えに入れば、右親指でやっていたこと（ため・長押し・描きかけ）は捨てる。
        /// 持っている間・2本が近すぎるときは構えにしない（その指は離すまで何もしない）。
        /// </summary>
        private TouchRole GrabDown(int id, Vector2 p, double t, float k)
        {
            if (Holding)
            {
                GrabStray("holding");
                return TouchRole.None;
            }
            if (!pinch.Begin(t, Css(padPos, k), Css(p, k)))
            {
                GrabStray("too-close");
                return TouchRole.None;
            }
            int a = padId;
            AbortThumb(a, t);
            grabA = a;
            grabB = id;
            grabPosA = padPos;
            grabPosB = p;
            PadTrail.Clear();
            PadToast.Show("つかみの構え");
            return TouchRole.Grab;
        }

        /// <summary>右親指でやっていたことを、技を出さずに捨てる（つかみの構えに入ったとき）</summary>
        private void AbortThumb(int id, double t)
        {
            PadPhase ph = pad.Abort();
            if (LogSink != null && ph != PadPhase.Idle)
            {
                PadLogInfo info = new PadLogInfo();
                info.TouchId = id;
                info.Result = "grab";
                info.Move = GroundMove.None;
                info.PeakSpeed = pad.PeakSpeed;
                info.DecideSpeed = pad.DecideSpeed;
                info.MaxDist = pad.MaxDist;
                info.PathLen = pad.PathLen;
                info.Ms = (t - pad.T0) * 1000.0;
                info.PhaseMs = pad.PhaseT >= 0 ? (t - pad.PhaseT) * 1000.0 : -1;
                info.StillMs = pad.StillSec * 1000.0;
                info.Stage = -1;
                info.Mash = pad.Mash;
                info.MashHold = pad.MashHold;
                info.EndDist = pad.EndDist;
                info.Canceled = true;
                LogSink.PadFinished(info);
            }
            // スマッシュのためは Core が構えで取り消す（SmashHold を送らなくなる）
            smashHeld = false;
            padSmashT = -1;
            padCharge = false;
            pendStage = 0;
            if (StrokeActive && strokeFromPad && strokeTouchId == id) CancelStroke();
            padId = NoTouch;
        }

        /// <summary>つかみの指の記録（fired = つまんで出した、でなければ取り消し）</summary>
        private void LogGrab(bool up)
        {
            if (LogSink == null) return;
            GrabPinchInfo g = new GrabPinchInfo();
            g.Result = pinch.Fired ? "fired" : pinch.Result == PinchResult.TooSlow ? "too-slow" : "cancel";
            g.StartDist = pinch.StartDist;
            g.Shrink = pinch.MaxShrink;
            g.Ms = pinch.Elapsed * 1000.0;
            g.LateShrink = pinch.LateShrink;
            LogSink.GrabPinch(g);
        }

        private void GrabStray(string why)
        {
            if (LogSink != null) LogSink.GrabStray(why);
        }

        /// <summary>つかみの構えの指が2本置いてある（TouchOverlay・テスト用）</summary>
        public bool GrabStanceActive { get { return pinch != null && pinch.Stance; } }

        private void LogPad(int id, PadEvent r, GroundMove sent, double t)
        {
            if (LogSink == null) return;
            PadLogInfo info = new PadLogInfo();
            info.TouchId = id;
            info.Result = ResultName(r);
            info.Dir = pad.Dir == PadDir.None || (r != PadEvent.Tilt && r != PadEvent.SmashRelease && r != PadEvent.SmashCancel) ? null : DirName(pad.Dir);
            info.Move = r == PadEvent.SmashCancel || r == PadEvent.HoldEnd || r == PadEvent.DrawEnd || r == PadEvent.Miss ? GroundMove.None : sent;
            info.PeakSpeed = pad.PeakSpeed;
            info.DecideSpeed = pad.DecideSpeed;
            info.MaxDist = pad.MaxDist;
            info.PathLen = pad.PathLen;
            info.Ms = (t - pad.T0) * 1000.0;
            info.PhaseMs = pad.PhaseT >= 0 ? (t - pad.PhaseT) * 1000.0 : -1;
            info.StillMs = pad.StillSec * 1000.0;
            // ための段：スマッシュははじいたときから、長押しは置いたときから数える。段に入った時刻は「調整」の段の時間から出す
            double baseT = -1;
            if ((r == PadEvent.SmashRelease || r == PadEvent.SmashCancel) && pad.PhaseT >= 0) baseT = pad.PhaseT;
            else if (r == PadEvent.HoldEnd) baseT = pad.T0;
            info.Stage = -1;
            info.StageMs = null;
            if (baseT >= 0)
            {
                info.Stage = pad.Cfg.StageOf(t - baseT);
                info.StageMs = new float[info.Stage];
                for (int n = 1; n <= info.Stage; n++) info.StageMs[n - 1] = (float)((baseT - pad.T0 + pad.Cfg.StageTime(n)) * 1000.0);
            }
            info.Mash = pad.Mash;
            info.MashHold = pad.MashHold;
            info.EndDist = pad.EndDist;
            info.Canceled = r == PadEvent.SmashCancel;
            LogSink.PadFinished(info);
        }

        public static string ResultName(PadEvent r)
        {
            switch (r)
            {
                case PadEvent.Jab: return "jab";
                case PadEvent.Tilt: return "tilt";
                case PadEvent.SmashRelease: return "smash";
                case PadEvent.SmashCancel: return "cancel";
                case PadEvent.HoldEnd: return "hold";
                case PadEvent.DrawEnd: return "draw";
                default: return "none";
            }
        }

        public static string DirName(PadDir d)
        {
            switch (d)
            {
                case PadDir.Side: return "side";
                case PadDir.Up: return "up";
                case PadDir.Down: return "down";
                default: return null;
            }
        }

        private void AddTrail(Vector2 p)
        {
            PadTrail.Add(new Vector3(p.x, p.y, Time.unscaledTime));
            if (PadTrail.Count > 120) PadTrail.RemoveAt(0);
        }

        private void TrimTrail()
        {
            float now = Time.unscaledTime;
            int cut = 0;
            while (cut < PadTrail.Count && now - PadTrail[cut].z > TrailLife) cut++;
            if (cut > 0) PadTrail.RemoveRange(0, cut);
        }

        /// <summary>
        /// スティックの入力（JS: playerInput の joy）。ix は画面の右が +、iy は画面の上（前）が +。
        /// 遊び（6 CSS ピクセル）より動かしていなければ false（キーの入力を使う）。
        /// </summary>
        private bool StickInput(out float ix, out float iy)
        {
            ix = 0f;
            iy = 0f;
            if (joyId == NoTouch) return false;
            float r0 = TouchLayout.StickRadius(Screen.width, Screen.height);
            float jx = joyPos.x - joyOrigin.x, jy = joyPos.y - joyOrigin.y;
            float m = Mathf.Sqrt(jx * jx + jy * jy);
            if (m <= TouchLayout.STICK_DEAD * TouchLayout.CssPx) return false;
            float d = Mathf.Max(m, r0);
            ix = jx / d;
            iy = -jy / d;
            return true;
        }
    }
}
