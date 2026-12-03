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
    /// タッチ（スマホ）の操作（JS: index.html の pointerdown・pointermove・endPointer の pointerType === 'touch' のところ）。
    /// 指を置いた場所で役目が決まる（JS と同じ）：
    ///  - 右下の4つのボタン：攻撃・ジャンプ・ダッシュ・ため（ためは押している間）
    ///  - 画面の上のほう（drawZoneY より上）：線を描く。離すと見分けて技を出す。ちょんと触るだけなら攻撃（空中ならチョーク弾）
    ///  - それより下の左 40%：スティック（指を置いたところが中心）
    ///  - それより下の右：カメラを回す。動かさずに 0.3 秒より早く離したら攻撃
    /// 指は何本でも同時に使える（スティックで動きながらボタンを押す、など）。
    /// 指の読み取りは EnhancedTouch（TouchOverlay が有効にする）。有効でなければ何もしない。
    /// NOTE: カメラの指で回す向きは、マウスと同じ向きにそろえた（JS も rotateCam に同じ向きでわたしている。
    ///       世界が鏡写しなので、OrbitCamera が camYaw += dx にしてある）。
    /// NOTE: 線の点の間かく（JS: 3 CSS ピクセル）と、スティックの遊び・カメラの「動かした」の判定・回す量は、
    ///       TouchLayout.CssPx で CSS ピクセルにそろえる（マウスは README のとおり画面のピクセルのまま）。
    /// </summary>
    public sealed partial class InputReader
    {
        private const int NoTouch = int.MinValue;

        /// <summary>
        /// タッチで遊んでいる（JS: touchUI）。スマホ（Application.isMobilePlatform）ならはじめから、そうでなければ指でふれたら true。
        /// true の間はカーソルを固定しない。GameGui は十字の点やマウスの説明をかくすのに使う。
        /// </summary>
        public static bool TouchUI { get; private set; }

        private int joyId = NoTouch;           // JS: joy
        private Vector2 joyOrigin, joyPos;
        private int camId = NoTouch;           // JS: camTouch
        private Vector2 camPos, camStart;
        private float camT;
        private bool camMoved;
        private int chargeTouchId = NoTouch;   // JS: chargeHold
        private int strokeTouchId = NoTouch;   // JS: stroke.id（指で描いている線）
        private double lastTouchPoll;

        /// <summary>スティックの指がある（TouchOverlay が描く）</summary>
        public bool JoyActive { get { return joyId != NoTouch; } }
        /// <summary>スティックの中心（指を置いたところ。左上が原点のピクセル）</summary>
        public Vector2 JoyOrigin { get { return joyOrigin; } }
        /// <summary>スティックの指のいまの位置</summary>
        public Vector2 JoyPos { get { return joyPos; } }
        /// <summary>「ため」のボタンを押している（JS: chargeHold !== null）</summary>
        public bool ChargeHeld { get { return chargeTouchId != NoTouch; } }
        /// <summary>
        /// カメラの指でカメラを持っている（動かした、または 0.3 秒より長く置いている）。
        /// JS の aimAssistStep はこの間 markManualCam('touch') を呼んでエイム補助を止める。Unity 版ではまだ OrbitCamera に伝えていない。
        /// </summary>
        public bool CamTouchHeld
        {
            get { return camId != NoTouch && (camMoved || Time.unscaledTime - camT > TouchLayout.TAP_SEC); }
        }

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

        /// <summary>指の状態をすべて捨てる（JS: openMenu の joy = null; chargeHold = null; camTouch = null）。置いたままの指は、離すまで何もしない</summary>
        private void ResetTouch()
        {
            joyId = NoTouch;
            camId = NoTouch;
            chargeTouchId = NoTouch;
        }

        private bool Tracked(int id)
        {
            return id == joyId || id == camId || id == chargeTouchId || id == strokeTouchId;
        }

        /// <summary>指を読む。指が1本でも画面にふれていれば true（そのコマはマウスのボタンを読まない）</summary>
        private bool PollTouch(OrbitCamera cam, float sw, float sh)
        {
            if (!EnhancedTouchSupport.enabled) return false;
            var touches = ETouch.activeTouches;
            double now = InputState.currentTime;
            int n = touches.Count;
            if (n == 0)
            {
                lastTouchPoll = now;
                return false;
            }
            float k = TouchLayout.CssPx;
            for (int i = 0; i < n; i++)
            {
                ETouch t = touches[i];
                int id = t.touchId;
                Vector2 sp = t.screenPosition;
                Vector2 p = new Vector2(sp.x, sh - sp.y); // 左上が原点にする
                TouchPhase ph = t.phase;
                if (ph == TouchPhase.Began)
                {
                    TouchDown(id, p, sw, sh);
                }
                else if (ph == TouchPhase.Moved || ph == TouchPhase.Stationary)
                {
                    TouchMove(id, p, cam, k);
                }
                else if (ph == TouchPhase.Ended || ph == TouchPhase.Canceled)
                {
                    // 前に読んだあとに置いて、もう離した指（Began を見ていない）は、置いてすぐ離したとみなす
                    if (!Tracked(id) && t.startTime > lastTouchPoll) TouchDown(id, p, sw, sh);
                    TouchMove(id, p, cam, k);
                    TouchUp(id);
                }
            }
            lastTouchPoll = now;
            return true;
        }

        /// <summary>JS: pointerdown（touch）</summary>
        private void TouchDown(int id, Vector2 p, float sw, float sh)
        {
            TouchRole role = TouchDownRole(id, p, sw, sh);
            if (LogSink != null) LogSink.TouchRoleDecided(id, role, p); // 記録するだけ（役目の決め方は変えない）
        }

        /// <summary>指の役目を決めて、その役目を返す（決め方は JS: pointerdown と同じ）</summary>
        private TouchRole TouchDownRole(int id, Vector2 p, float sw, float sh)
        {
            MarkTouchUsed();
            // 画面の上のボタン（≡ メニュー）は GameGui が受ける（JS: canvas の上の HTML のボタン）
            if (GameGui.PointerOverUi(p)) return TouchRole.Ui;
            if (TouchLayout.HitButton(TouchLayout.Jump, p, sw, sh))
            {
                pendJump = true;
                return TouchRole.Jump;
            }
            if (TouchLayout.HitButton(TouchLayout.Attack, p, sw, sh))
            {
                pendAttack = true;
                return TouchRole.Attack;
            }
            if (TouchLayout.HitButton(TouchLayout.Dash, p, sw, sh))
            {
                pendDash = true;
                return TouchRole.Dash;
            }
            if (TouchLayout.HitButton(TouchLayout.Charge, p, sw, sh))
            {
                chargeTouchId = id;
                return TouchRole.Charge;
            }
            // 上のほうから動かしはじめたら描く（ちょんと触るだけなら攻撃になる）
            if (p.y < TouchLayout.DrawZoneY(sh))
            {
                if (!StrokeActive)
                {
                    BeginStroke(p, false);
                    strokeTouchId = id;
                    return TouchRole.Draw;
                }
                return TouchRole.DrawBusy;
            }
            if (p.x < sw * TouchLayout.STICK_ZONE && joyId == NoTouch)
            {
                joyId = id;
                joyOrigin = p;
                joyPos = p;
                return TouchRole.Stick;
            }
            if (camId == NoTouch)
            {
                camId = id;
                camPos = p;
                camStart = p;
                camT = Time.unscaledTime;
                camMoved = false;
                return TouchRole.Cam;
            }
            return TouchRole.None;
        }

        /// <summary>JS: pointermove（touch）</summary>
        private void TouchMove(int id, Vector2 p, OrbitCamera cam, float k)
        {
            if (id == joyId) joyPos = p;
            if (id == strokeTouchId && StrokeActive) AddPoint(p, GestureConfig.STROKE_MIN_STEP * k);
            if (id == camId)
            {
                float dx = p.x - camPos.x, dy = p.y - camPos.y;
                camPos = p;
                if ((p - camStart).magnitude > TouchLayout.CAM_MOVED * k) camMoved = true;
                if (dx != 0f || dy != 0f) cam.RotateCam(dx / k * TouchLayout.CAM_X, dy / k * TouchLayout.CAM_Y, camMoved);
            }
        }

        /// <summary>JS: endPointer（touch）</summary>
        private void TouchUp(int id)
        {
            if (id == joyId) joyId = NoTouch;
            if (id == chargeTouchId) chargeTouchId = NoTouch;
            if (id == strokeTouchId && StrokeActive) FinishStroke();
            if (id == camId)
            {
                bool tap = !camMoved && Time.unscaledTime - camT < TouchLayout.TAP_SEC;
                if (tap) pendAttack = true;
                camId = NoTouch;
                if (LogSink != null) LogSink.CamTouchEnded(id, tap, camMoved);
            }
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
