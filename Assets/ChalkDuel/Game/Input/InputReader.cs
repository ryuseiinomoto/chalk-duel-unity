using System.Collections.Generic;
using ChalkDuel.Core;
using ChalkDuel.Game.Cameras;
using ChalkDuel.Game.Ui;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// キーボードとマウスを読んで、Core にわたす FrameInput を作る（JS: input.js と cpu.js の playerInput）。
    /// Input System（Keyboard.current・Mouse.current）を使う。
    ///  - WASD／矢印：移動（カメラの向きに合わせる）
    ///  - マウス：カメラを回す（マウス操作モード＝カーソルを固定している間）。ホイールで寄る・引く
    ///  - 左クリック：攻撃（固定していなければ、まず固定する。そのクリックも攻撃になる。JS と同じ）。J でも攻撃
    ///  - Space：ジャンプ（空中でもう一回＝大ジャンプ）　Shift／K：ダッシュ　E／C／L 長押し：ため
    ///  - Q を押したままマウスを動かす、または右ドラッグ：線を描く。離すと見分けて技を出す
    /// 画面の点は canvas と同じ「左上が原点、下が +y」にそろえる（線の見分けと IMGUI の描画で使う）。
    /// タッチ（スマホ）は InputReader.Touch.cs（JS: index.html の pointerdown／pointermove／endPointer の touch のところ）。
    /// TODO: トラックパッドの二本指で回す・ピンチで寄る（JS: wheel の pad）はまだ。いまはホイールは寄る・引くだけ。
    /// NOTE: JS はカーソルを固定できなかったとき、左ボタンを押したまま動かすとカメラが回る（movement × 0.005／0.004）。
    ///       Unity ではクリックですぐ固定されるので、この「固定していないときのドラッグ」は写していない。
    /// NOTE: ホイールはトラックパッドと見分けられないので、寄る・引くを WHEEL_MIN_GAP 秒に1回に間引く（JS にない）。
    /// NOTE: 線の点の間かく（3 ピクセル）は Unity の画面のピクセル。高解像度の画面では JS（CSS ピクセル）より細かくなる。
    /// </summary>
    public sealed partial class InputReader
    {
        /// <summary>いま描いている線の点（左上が原点のピクセル）</summary>
        public readonly List<Vec2> Stroke = new List<Vec2>();
        /// <summary>線を描いている最中（JS: stroke != null）</summary>
        public bool StrokeActive { get; private set; }

        /// <summary>最後に作った動く向き（エイム補助が使う）（JS: lastPInp）</summary>
        public float LastMoveX { get; private set; }
        public float LastMoveZ { get; private set; }

        private bool strokeFromKey;
        private Vector2 virt;          // マウス操作モードで線を描くときの見えないカーソル（JS: virt）
        private Vector2 lastMouse;     // JS: lastMouse
        private bool hasLastMouse;
        private bool pendAttack, pendDash, pendJump;
        private bool hasFinished;
        private GestureType finishedType;
        private bool finishedFromKey;
        private bool lockClick;        // カーソルを固定したクリック（離したら攻撃）
        private float lastWheel = -1e9f;
        // 記録用：線の点を読んだ時刻（Time.unscaledTimeAsDouble。Stroke と同じ数だけ）と、描きはじめた時刻
        private readonly List<double> strokeTimes = new List<double>();
        private double strokeT0;

        /// <summary>
        /// 入力の記録の相手（プレイログ。null なら何もしない）。
        /// 知らせるだけで、入力の動き（役目の決め方・しきい値）は変えない。
        /// </summary>
        public IInputLogSink LogSink { get; set; }

        /// <summary>
        /// Input System が使えるか（古い入力だけの設定だと null になる）。
        /// iPhone にはマウスもキーボードもないので、タッチの画面があれば使えるとみなす。
        /// </summary>
        public static bool Available
        {
            get { return (Keyboard.current != null && Mouse.current != null) || Touchscreen.current != null; }
        }

        public static bool IsLocked { get { return Cursor.lockState == CursorLockMode.Locked; } }

        /// <summary>カーソルを固定する。タッチで遊んでいるときは固定しない（JS: closeMenu の if (!touchUI) requestPointerLock）</summary>
        public static void Lock()
        {
            if (TouchUI) return;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void Unlock()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>押した1回分・描いている線をすべて捨てる（JS: openMenu・closeMenu）</summary>
        public void Reset()
        {
            pendAttack = false;
            pendDash = false;
            pendJump = false;
            hasFinished = false;
            lockClick = false;
            ResetTouch();
            CancelStroke();
            if (LogSink != null) LogSink.InputReset();
        }

        public void CancelStroke()
        {
            StrokeActive = false;
            strokeTouchId = NoTouch;
            strokeFromPad = false;
            Stroke.Clear();
            strokeTimes.Clear();
        }

        private void BeginStroke(Vector2 start, bool fromKey)
        {
            Stroke.Clear();
            Stroke.Add(new Vec2(start.x, start.y));
            strokeT0 = Time.unscaledTimeAsDouble;
            strokeTimes.Clear();
            strokeTimes.Add(strokeT0);
            StrokeActive = true;
            strokeFromKey = fromKey;
            strokeTouchId = NoTouch;
            strokeFromPad = false;
        }

        /// <summary>前の点から 3 ピクセルより動いたときだけ足す（JS: addStrokePt）</summary>
        private void AddPoint(Vector2 p)
        {
            AddPoint(p, GestureConfig.STROKE_MIN_STEP);
        }

        private void AddPoint(Vector2 p, float minStep)
        {
            Vec2 l = Stroke[Stroke.Count - 1];
            float dx = p.x - l.x, dy = p.y - l.y;
            if (Mathf.Sqrt(dx * dx + dy * dy) > minStep)
            {
                Stroke.Add(new Vec2(p.x, p.y));
                strokeTimes.Add(Time.unscaledTimeAsDouble);
            }
        }

        /// <summary>描き終えた：形を見分けて、次の FrameInput でわたす（JS: finishStroke の recognize まで）</summary>
        private void FinishStroke()
        {
            GestureResult g = ChalkDuel.Core.Gesture.Recognize(Stroke, Screen.width, Screen.height);
            // 技パッドの長押しから描いた線が「タップ」なら、攻撃にせず「しっぱい」にする（ためたいだけの指で攻撃が出ないように）
            if (strokeFromPad && g.Type == GestureType.Tap) g.Type = GestureType.None;
            if (hasFinished && LogSink != null) LogSink.StrokeDropped(); // 前の線がまだ Core にわたっていない
            hasFinished = true;
            finishedType = g.Type;
            finishedFromKey = strokeFromKey;
            if (LogSink != null)
            {
                StrokeLogInfo info = new StrokeLogInfo();
                info.Src = strokeFromKey ? "q-key" : strokeTouchId != NoTouch ? "touch" : "right-drag";
                info.TouchId = strokeTouchId != NoTouch ? strokeTouchId : -1;
                info.Result = g;
                info.Points = Stroke;
                info.Times = strokeTimes;
                info.T0 = strokeT0;
                info.TEnd = Time.unscaledTimeAsDouble;
                info.ScreenW = Screen.width;
                info.ScreenH = Screen.height;
                LogSink.StrokeFinished(info);
            }
            CancelStroke();
        }

        /// <summary>試合中（止めていない）に毎コマ呼ぶ。押したボタンをためておき、カメラを回す</summary>
        public void Poll(OrbitCamera cam)
        {
            float sw = Screen.width, sh = Screen.height;
            // タッチを先に読む（JS ではタッチとマウスは別のイベント。マウスの処理とは混ぜない）
            bool touching = PollTouch(cam, sw, sh);

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Vector2 center = new Vector2(sw / 2f, sh / 2f);
            Vector2 p = Vector2.zero, delta = Vector2.zero;
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                p = new Vector2(mp.x, sh - mp.y);   // Unity は左下が原点なので、上下を反転する
                delta = mouse.delta.ReadValue();     // 右と上が +
            }
            bool locked = IsLocked;
            bool touchStroke = strokeTouchId != NoTouch;

            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) pendJump = true;
                if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame) pendDash = true;
                if (kb.jKey.wasPressedThisFrame) pendAttack = true;

                // Q を押したら描きはじめる（マウス操作モードなら画面のまん中から）
                if (kb.qKey.wasPressedThisFrame && !StrokeActive)
                {
                    virt = center;
                    if (!locked && hasLastMouse) virt = lastMouse;
                    BeginStroke(virt, true);
                    touchStroke = false;
                }
            }

            // 指が画面にふれている間は、マウスのボタンを読まない（エディタの Device Simulator などで、同じ操作が二重にならないように）
            if (mouse != null && !touching)
            {
                // 右ボタンを押したら描きはじめる
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    BeginStroke(locked ? center : p, false);
                    virt = center;
                    touchStroke = false;
                }
                // 左ボタン：固定中なら攻撃。固定していなければ固定する（離したときに攻撃）
                // 画面の上のボタン（≡ メニュー）の上で押したときは、ゲームの操作にしない（JS: ボタンは canvas の上の HTML）
                if (mouse.leftButton.wasPressedThisFrame && !(!locked && GameGui.PointerOverUi(p)))
                {
                    if (locked)
                    {
                        pendAttack = true;
                    }
                    else
                    {
                        Lock();
                        lockClick = true;
                    }
                }
                if (mouse.leftButton.wasReleasedThisFrame && lockClick)
                {
                    lockClick = false;
                    pendAttack = true;
                }
            }

            if (mouse != null)
            {
                if (locked)
                {
                    if (StrokeActive)
                    {
                        if (!touchStroke)
                        {
                            // 見えないカーソルで描く（JS: movementY は下が +、Unity の delta は上が +）
                            virt.x = Mathf.Clamp(virt.x + delta.x, 0f, sw);
                            virt.y = Mathf.Clamp(virt.y - delta.y, 0f, sh);
                            AddPoint(virt);
                        }
                    }
                    else if (delta.x != 0f || delta.y != 0f)
                    {
                        cam.RotateCam(delta.x * CamConfig.MOUSE_LOCK_X, -delta.y * CamConfig.MOUSE_LOCK_Y, true);
                    }
                }
                else
                {
                    lastMouse = p;
                    hasLastMouse = true;
                    if (StrokeActive && !touchStroke) AddPoint(p);
                }
            }

            // 描き終わり：Q を離した（Q で描いた線だけ）、または右ボタンを離した（指で描いている線はのぞく）
            if (StrokeActive && strokeFromKey && kb != null && kb.qKey.wasReleasedThisFrame) FinishStroke();
            if (StrokeActive && !touchStroke && mouse != null && mouse.rightButton.wasReleasedThisFrame) FinishStroke();

            // ホイールで寄る・引く（JS: deltaY が + ＝下に回す＝引く。Unity の scroll.y は上に回すと +）
            float wy = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            if (wy != 0f && Time.unscaledTime - lastWheel > CamConfig.WHEEL_MIN_GAP)
            {
                cam.Zoom(-Mathf.Sign(wy));
                lastWheel = Time.unscaledTime;
            }
        }

        /// <summary>
        /// Core にわたす1回ぶんの入力を作る（JS: playerInput）。押した1回分はここで使い切る。
        /// NOTE: 右の向きは Unity の画面の右（rx = cos yaw, rz = -sin yaw）。JS は rx = -fz, rz = fx。
        ///       Core の座標をそのまま Unity に写すと鏡写しになるので、ここで合わせて「D で画面の右へ」動くようにした。
        /// </summary>
        public FrameInput BuildFrameInput(float camYaw)
        {
            Keyboard kb = Keyboard.current;
            float ix = 0f, iy = 0f;
            bool charge = false;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) ix -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) ix += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) iy += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) iy -= 1f;
                charge = kb.eKey.isPressed || kb.cKey.isPressed || kb.lKey.isPressed;
            }
            // 指のスティック（JS: playerInput の joy。ずれが 6 より大きいときだけ、キーの入力を置きかえる）
            float jx, jy;
            if (StickInput(out jx, out jy))
            {
                ix = jx;
                iy = jy;
            }
            // 技パッドのための段（スマッシュははじいたときから、長押しは指を置いたときから。docs/thumb-pad-design.md）
            int stage = PadStageNow();
            // 技パッドの長押し：1段目に入るまでは気をためない（JS: chargeHold !== null）
            if (padCharge && stage >= 1) charge = true;
            // ボタン操作の「ため」ボタン（押している間すぐ。Web 版と同じ）
            if (chargeBtnId != NoTouch) charge = true;
            float fx = Mathf.Sin(camYaw), fz = Mathf.Cos(camYaw);
            float rx = fz, rz = -fx;
            float mx = fx * iy + rx * ix, mz = fz * iy + rz * ix;
            float m = Mathf.Sqrt(mx * mx + mz * mz);
            if (m > 1f)
            {
                mx /= m;
                mz /= m;
            }
            LastMoveX = mx;
            LastMoveZ = mz;

            FrameInput f = new FrameInput();
            f.Mx = mx;
            f.Mz = mz;
            f.Attack = pendAttack;
            f.Dash = pendDash;
            f.Jump = pendJump;
            f.Charge = charge;
            f.Drawing = StrokeActive && Stroke.Count > GestureConfig.DRAWING_MIN_POINTS;
            // 技パッド（JS にない）
            f.Move = pendMove;
            f.SmashHold = smashHeld;
            f.SmashCancel = pendCancel;
            f.Stage = stage;
            // つかみ（JS にない）
            f.GrabStance = pinch != null && pinch.Stance;
            f.GrabTry = pendGrabTry;
            f.GrabCancel = pendGrabCancel;
            pendGrabTry = false;
            pendGrabCancel = false;
            pendMove = GroundMove.None;
            pendCancel = false;
            pendStage = 0;
            if (hasFinished)
            {
                f.HasStroke = true;
                f.StrokeType = finishedType;
                f.StrokeFromKey = finishedFromKey;
                hasFinished = false;
            }
            pendAttack = false;
            pendDash = false;
            pendJump = false;
            return f;
        }
    }
}
