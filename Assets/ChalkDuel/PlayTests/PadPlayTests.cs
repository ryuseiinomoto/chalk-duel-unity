using System.Collections;
using ChalkDuel.Core;
using ChalkDuel.Game;
using ChalkDuel.Game.Feel;
using ChalkDuel.Game.Inputs;
using ChalkDuel.Game.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace ChalkDuel.PlayTests
{
    /// <summary>
    /// 技パッドとロックオンを、にせのタッチで確かめる（PlayMode。docs/thumb-pad-design.md の表の行）。
    /// 指のできごとは EnhancedTouch → InputReader（ThumbPad で見分ける）→ Core と、ゲームと同じ道を通る。
    /// 指の速さは、できごとの時刻（TouchState の time）をテストが決めて作る（コマの長さに左右されないように）。
    /// 本物の指ではない。手ざわり（本物の iPhone で思いどおりに見分けるか）はこのテストでは分からない。
    /// </summary>
    public class PadPlayTests
    {
        private Touchscreen ts;
        private GameRoot root;
        private float sw, sh, k;
        private double last;
        private InputSettings.BackgroundBehavior oldBg;
        private InputSettings.EditorInputBehaviorInPlayMode oldEd;
        private bool oldLock;
        private ControlMode oldMode;

        private Sim Sim { get { return root.Match; } }

        /// <summary>指のできごとを1つ流す。p は左上が原点のピクセル。at は時刻（前のできごとより後にする）</summary>
        private void Send(int id, TouchPhase ph, Vector2 p, double at)
        {
            if (at <= last) at = last + 0.001;
            last = at;
            TouchState st = new TouchState();
            st.touchId = id;
            st.phase = ph;
            st.position = new Vector2(p.x, sh - p.y);
            st.pressure = 0.5f;
            st.radius = new Vector2(12f, 12f);
            InputSystem.QueueStateEvent(ts, st, at);
        }

        private double Now() { return System.Math.Max(InputState.currentTime + 0.001, last + 0.001); }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>技パッドのまん中あたり（左上が原点のピクセル）</summary>
        private Vector2 PadPos { get { return new Vector2(sw * 0.68f, sh * 0.5f); } }

        /// <summary>CSS ピクセルのずれ → 画面のピクセル（上は -y）</summary>
        private Vector2 Css(float dx, float dy) { return new Vector2(dx * k, dy * k); }

        private IEnumerator Setup(bool practice = false, ControlMode mode = ControlMode.Gesture)
        {
            oldMode = PadSettings.Mode;
            PadSettings.SetMode(mode, false); // 端末には書かない
            InputSettings set = InputSystem.settings;
            oldBg = set.backgroundBehavior;
            oldEd = set.editorInputBehaviorInPlayMode;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            ts = InputSystem.AddDevice<Touchscreen>();
            yield return Frames(2);
            root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot がない");
            sw = Screen.width;
            sh = Screen.height;
            k = TouchLayout.CssPx;
            Assert.Greater(sw, 100f, "画面の大きさ");
            last = InputState.currentTime;
            // 調整の値は、はじめの値で（端末に覚えた値は書きかえない）
            PadSettings.Load();
            PadSettings.Cfg.Reset();
            PadSettings.LockRate = CamConfig.LOCK_RATE;
            oldLock = root.CamRig.LockOn;
            if (!oldLock) root.CamRig.SetLockOn(true);

            root.SetChara(CharaId.Ken);
            if (practice)
            {
                root.StartPractice();
                root.PracticeCfg.Dummy = DummyMode.Stand; // 入ったときは「相手なし」なので、相手を立たせて試す
            }
            else root.StartMatch(0);
            float until = Time.realtimeSinceStartup + 10f;
            while (Sim.RoundTimer > 0f && Time.realtimeSinceStartup < until) yield return null;
            Assert.LessOrEqual(Sim.RoundTimer, 0f, "「ラウンド 1」が終わらない");
            // スティックをちょんと触って、タッチで遊んでいることにする
            Vector2 s = new Vector2(sw * 0.15f, sh * 0.75f);
            Send(90, TouchPhase.Began, s, Now());
            yield return null;
            Send(90, TouchPhase.Ended, s, Now());
            yield return Frames(2);
            Assert.IsTrue(InputReader.TouchUI);
        }

        private void Teardown()
        {
            if (root != null && root.Match != null) root.QuitMatch();
            if (ts != null) InputSystem.RemoveDevice(ts);
            ts = null;
            InputSettings set = InputSystem.settings;
            set.backgroundBehavior = oldBg;
            set.editorInputBehaviorInPlayMode = oldEd;
            if (root != null && !oldLock) root.CamRig.SetLockOn(false);
            PadSettings.SetMode(oldMode, false);
        }

        /// <summary>まるを描く点（中心 c、半径 r の画面のピクセル。n 点で1周と少し）</summary>
        private static Vector2[] CirclePts(Vector2 c, float r, int n)
        {
            Vector2[] pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2.15f;
                pts[i] = c + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return pts;
        }

        /// <summary>点をなぞる（1コマに1点、0.016 秒ずつ）</summary>
        private IEnumerator Trace(int id, Vector2[] pts)
        {
            double t0 = Now();
            Send(id, TouchPhase.Began, pts[0], t0);
            yield return null;
            for (int i = 1; i < pts.Length; i++)
            {
                Send(id, TouchPhase.Moved, pts[i], t0 + 0.016 * i);
                yield return null;
            }
            Send(id, TouchPhase.Ended, pts[pts.Length - 1], Now());
            yield return Frames(4);
        }

        private Vector2 BtnPos(int i)
        {
            Vector2 c;
            float r;
            TouchLayout.Button(i, sw, sh, out c, out r);
            Assert.Greater(r, 0f, "ボタン " + i + " がある");
            return c;
        }

        /// <summary>ジェスチャー：長押しせずに、まるを描いてもシールドが出る（iPhone で「丸を描いても出えへん」の手直し）</summary>
        [UnityTest]
        public IEnumerator Gesture_CircleWithoutHold_CastsShield()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Sim.P1.Ki = Rules.KI_MAX;
                yield return Trace(300, CirclePts(new Vector2(sw * 0.7f, sh * 0.5f), Mathf.Min(sw, sh) * 0.15f, 28));
                yield return Frames(3);
                Assert.Greater(Sim.P1.Shield, 0f, "シールドが出た" + State());
                Assert.LessOrEqual(Sim.P1.Ki, Rules.KI_MAX - Rules.SKILL_COST + 5f, "技に気を使った");
                Assert.AreEqual(GroundMove.None, Sim.P1.SmashMove, "スマッシュのためは残らない");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>気が足りないときに描くと、画面の下に「気が足りへん」と出る</summary>
        [UnityTest]
        public IEnumerator Gesture_NoKi_TellsYou()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Sim.P1.Ki = 0f;
                yield return Trace(310, CirclePts(new Vector2(sw * 0.7f, sh * 0.5f), Mathf.Min(sw, sh) * 0.15f, 28));
                yield return Frames(3);
                StringAssert.Contains("気が足りへん", PadToast.Text);
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>ボタン操作：攻撃ボタン（タップ＝弱・長く押しても弱）、ダッシュ、ため（押している間）、右側をなぞると描く技、ちょんと触ると攻撃</summary>
        [UnityTest]
        public IEnumerator Buttons_EveryButtonWorks()
        {
            try
            {
                yield return Setup(false, ControlMode.Button);
                Assert.AreEqual(4, TouchLayout.ButtonCount);

                // 攻撃ボタンのタップ → 弱
                // 弱は今の攻撃（3連コンボ）なので LastMove には残らない。文字と振りで見る（EveryRow と同じ）
                yield return Ready();
                yield return Tap(400, BtnPos(TouchLayout.Attack));
                Assert.AreEqual("弱", PadToast.Text, "攻撃ボタン → 弱" + State());
                Assert.Greater(Sim.P1.Swing + Sim.P1.AtkCd, 0f, "弱を振った");

                // 攻撃ボタンを長く押しても気ためにならず、離すと弱
                yield return Ready();
                yield return NotMashing();
                Vector2 ap = BtnPos(TouchLayout.Attack);
                Send(401, TouchPhase.Began, ap, Now());
                yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.2f);
                Assert.IsFalse(Sim.P1.Charging, "攻撃ボタンでは気をためない");
                int toasts = PadToast.Count;
                Send(401, TouchPhase.Ended, ap, Now());
                yield return Frames(4);
                Assert.Greater(PadToast.Count, toasts, "離したら文字が出る");
                Assert.AreEqual("弱", PadToast.Text, "長く押しても弱");

                // ダッシュ
                yield return Ready();
                Vector2 dp = BtnPos(TouchLayout.Dash);
                int dashes = Sim.P1.DashesThisRound;
                Send(402, TouchPhase.Began, dp, Now());
                yield return Frames(3);
                Assert.Greater(Sim.P1.DashesThisRound, dashes, "ダッシュボタン" + State());
                Send(402, TouchPhase.Ended, dp, Now());
                yield return Frames(2);

                // ため（押している間）
                yield return Ready();
                Sim.P1.Ki = 0f;
                Vector2 cp = BtnPos(TouchLayout.Charge);
                Send(403, TouchPhase.Began, cp, Now());
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.IsTrue(Sim.P1.Charging, "ためボタンを押している間はためる" + State());
                Assert.Greater(Sim.P1.Ki, 0f, "気がたまった");
                Send(403, TouchPhase.Ended, cp, Now());
                yield return Frames(3);
                Assert.IsFalse(Sim.P1.Charging, "離したらやめる");

                // 右側をなぞる（長押しはいらない）→ まる＝シールド
                yield return Ready();
                Sim.P1.Ki = Rules.KI_MAX;
                yield return Trace(404, CirclePts(new Vector2(sw * 0.62f, sh * 0.4f), Mathf.Min(sw, sh) * 0.15f, 28));
                yield return Frames(3);
                Assert.Greater(Sim.P1.Shield, 0f, "なぞったまるでシールド" + State());
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>試しの前に：自分をまん中、相手を前 5 に置いて止めておく（相手は動かない）</summary>
        private IEnumerator Ready()
        {
            for (int i = 0; i < 120; i++)
            {
                Fighter p = Sim.P1;
                if (p.Lag <= 0f && p.AtkCd <= 0f && p.SmashMove == GroundMove.None && p.OnGround && p.DashT <= 0f && p.DashAtkT <= 0f && Sim.HitStop <= 0f && Sim.RoundTimer <= 0f) break;
                yield return null;
            }
            Fighter a = Sim.P1, b = Sim.P2;
            a.Pos = new Vec3(0f, 0f, 0f);
            a.Vel = Vec3.Zero;
            a.Stun = 0f;
            a.Yaw = 0f;
            a.LastMove = GroundMove.None;
            a.LastMoveStage = 0;
            a.Hp = a.MaxHp;
            b.Pos = new Vec3(0f, 0f, 5f);
            b.Vel = Vec3.Zero;
            b.Hp = b.MaxHp;
            b.Stun = 10f; // 相手は止めておく
            // 前に相手が出した弾・いなずまが、あとの行の最中に自分に当たらないように消す
            // （当たるとひるみ 0.22 秒で気ためが始まらず、EveryRow がときどき落ちた。2026-12-03 Mac で1回）
            Sim.Bullets.Clear();
            Sim.Bolts.Clear();
            yield return Frames(2);
        }

        /// <summary>連打の間（前のタップから MashWindow 秒・弱のコンボ）が過ぎるのを待つ</summary>
        private IEnumerator NotMashing()
        {
            yield return new WaitForSecondsRealtime(PadSettings.Cfg.MashWindow + 0.05f);
            for (int i = 0; i < 120 && Sim.P1.ComboT > 0f; i++) yield return null;
        }

        /// <summary>失敗したときに見るための、いまの様子</summary>
        private string State()
        {
            Fighter p = Sim.P1;
            return "（技 " + p.SmashMove + "、入力の段 " + root.Reader.PadStage + "、指 " + root.Reader.PadPhase + "、気ための指 " + root.Reader.PadCharging
                + "、ひるみ " + p.Stun + "、すき " + p.Lag + "、地面 " + p.OnGround + "、ダッシュ " + p.DashT + "、気 " + p.Ki
                + "、ラウンドの残り " + Sim.RoundTimer + "、ラウンド終わり " + Sim.RoundOver + "、相手の体力 " + Sim.P2.Hp + "）";
        }

        private IEnumerator Tap(int id, Vector2 p)
        {
            double t0 = Now();
            Send(id, TouchPhase.Began, p, t0);
            yield return null;
            Send(id, TouchPhase.Ended, p, t0 + 0.08);
            yield return Frames(4);
        }

        /// <summary>なでる：60 CSS px を 0.24 秒で（250 px/秒）。1コマに1点</summary>
        private IEnumerator Stroke(int id, Vector2 dir)
        {
            Vector2 a = PadPos;
            double t0 = Now();
            Send(id, TouchPhase.Began, a, t0);
            yield return null;
            for (int i = 1; i <= 6; i++)
            {
                Send(id, TouchPhase.Moved, a + Css(dir.x * 10f * i, dir.y * 10f * i), t0 + 0.04 * i);
                yield return null;
            }
            Send(id, TouchPhase.Ended, a + Css(dir.x * 60f, dir.y * 60f), Now());
            yield return Frames(4);
        }

        /// <summary>はじく：50 CSS px を 0.03 秒で。hold 秒止めてから離す。back なら置いた点の近くに戻してから離す</summary>
        private IEnumerator Flick(int id, Vector2 dir, float hold, bool back)
        {
            Vector2 a = PadPos;
            double t0 = Now();
            Send(id, TouchPhase.Began, a, t0);
            yield return null;
            Vector2 b = a + Css(dir.x * 50f, dir.y * 50f);
            Send(id, TouchPhase.Moved, b, t0 + 0.03);
            yield return null;
            Assert.AreEqual(PadPhase.Smash, root.Reader.PadPhase, "はじいたと見分けた");
            if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
            Vector2 end = back ? a + Css(dir.x * 5f, dir.y * 5f) : b;
            if (back)
            {
                Send(id, TouchPhase.Moved, a + Css(dir.x * 25f, dir.y * 25f), Now());
                yield return null;
            }
            Send(id, TouchPhase.Ended, end, Now());
            yield return Frames(4);
        }

        private static readonly Vector2 Side = new Vector2(1f, 0f), Up = new Vector2(0f, -1f), Down = new Vector2(0f, 1f);

        [UnityTest]
        public IEnumerator EveryRow_GivesTheMove()
        {
            try
            {
            yield return Setup();
            // 弱（タップ）
            yield return Ready();
            int toasts = PadToast.Count;
            yield return Tap(1, PadPos);
            Assert.AreEqual("弱", PadToast.Text);
            Assert.Greater(PadToast.Count, toasts);
            Assert.Greater(Sim.P1.Swing + Sim.P1.AtkCd, 0f, "弱を振った");

            // 連打中に置いた指は、HoldTime をこえても MashTapMax（0.45 秒）までは長押し（気ため）にならず、離したらタップ（10.H）
            Send(2, TouchPhase.Began, PadPos, Now());
            yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.08f);
            Assert.AreNotEqual(PadPhase.Hold, root.Reader.PadPhase, "連打中は MashTapMax まで長押しにしない");
            Assert.IsFalse(Sim.P1.Charging);
            toasts = PadToast.Count;
            Send(2, TouchPhase.Ended, PadPos, Now());
            yield return Frames(2);
            Assert.AreEqual("弱", PadToast.Text, "離したらタップ");
            Assert.Greater(PadToast.Count, toasts);

            // 強（なでる）3つ
            Vector2[] dirs = { Side, Up, Down };
            GroundMove[] tilts = { GroundMove.TiltSide, GroundMove.TiltUp, GroundMove.TiltDown };
            for (int i = 0; i < 3; i++)
            {
                yield return Ready();
                yield return Stroke(10 + i, dirs[i]);
                Assert.AreEqual(tilts[i], Sim.P1.LastMove, "なでる " + tilts[i]);
                Assert.AreEqual(PadToast.Label(tilts[i], 0), PadToast.Text);
            }

            // スマッシュ（はじく・止めてためる・離す）3つ。ため中は足元の輪が大きくなる
            GroundMove[] smashes = { GroundMove.SmashSide, GroundMove.SmashUp, GroundMove.SmashDown };
            for (int i = 0; i < 3; i++)
            {
                yield return Ready();
                Vector2 a = PadPos;
                double t0 = Now();
                Send(20 + i, TouchPhase.Began, a, t0);
                yield return null;
                Vector2 b = a + Css(dirs[i].x * 50f, dirs[i].y * 50f);
                Send(20 + i, TouchPhase.Moved, b, t0 + 0.03);
                yield return Frames(3);
                Assert.AreEqual(smashes[i], Sim.P1.SmashMove, "ためはじめた " + smashes[i]);
                float ring0 = root.Fx.RingScale(0);
                Assert.Greater(ring0, 0f, "ため中の輪");
                int hap0 = Haptics.Count;
                yield return new WaitForSecondsRealtime(PadConfig.STAGE2_TIME + 0.1f);
                Assert.AreEqual(2, Sim.P1.SmashStage, "はじいてから 0.6 秒で 2 段（" + i + " 回目）" + State());
                Assert.Greater(root.Fx.RingScale(0), ring0 * 1.5f, "段が上がると輪が大きくなる");
                if (Haptics.Enabled) Assert.AreEqual(hap0 + 2, Haptics.Count, "段が上がるたびに振動（エディタでは数えるだけ）");
                Send(20 + i, TouchPhase.Ended, b, Now());
                yield return Frames(4);
                Assert.AreEqual(smashes[i], Sim.P1.LastMove, "はじく " + smashes[i]);
                Assert.AreEqual(2, Sim.P1.LastMoveStage, "離したときの段");
                StringAssert.Contains("ため2段", PadToast.Text);
                Assert.Greater(root.Fx.ArcScale(0), 0f, "振りの線");
            }

            // 取り消しの距離を 0 にしたとき：はじいて、置いた点の近くに戻して離しても、取り消しにならずに出る
            // （はじめの値は 15px。「調整」で 0 にした人の動きを確かめる）
            PadSettings.Cfg.CancelDist = 0f;
            yield return Ready();
            yield return Flick(30, Side, 0.2f, true);
            Assert.AreEqual(GroundMove.SmashSide, Sim.P1.LastMove, "戻して離しても出る");
            Assert.AreEqual(GroundMove.None, Sim.P1.SmashMove, "ためは終わった");
            Assert.AreNotEqual("取り消し", PadToast.Text);
            PadSettings.Cfg.CancelDist = PadConfig.CANCEL_DIST;

            // ダッシュ攻撃（スティックをはじいて、すぐタップ）
            yield return Ready();
            Sim.P2.Pos = new Vec3(0f, 0f, 3f);
            float r0 = TouchLayout.StickRadius(sw, sh);
            Vector2 s0 = new Vector2(sw * 0.15f, sh * 0.7f);
            double ts0 = Now();
            Send(40, TouchPhase.Began, s0, ts0);
            yield return null;
            Send(40, TouchPhase.Moved, s0 + new Vector2(0f, -r0), ts0 + 0.05);
            yield return null;
            Send(41, TouchPhase.Began, PadPos, Now());
            Send(41, TouchPhase.Ended, PadPos, Now());
            yield return Frames(4);
            Send(40, TouchPhase.Ended, s0 + new Vector2(0f, -r0), Now());
            yield return Frames(2);
            Assert.AreEqual(GroundMove.DashAttack, Sim.P1.LastMove, "ダッシュ攻撃");

            // ため（長押し）。連打の間が過ぎてから置く
            yield return Ready();
            yield return NotMashing();
            Send(50, TouchPhase.Began, PadPos, Now());
            yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.25f);
            Assert.AreEqual(PadPhase.Hold, root.Reader.PadPhase);
            Assert.IsTrue(Sim.P1.Charging, "気をためている" + State());
            Assert.GreaterOrEqual(Sim.P1.ChargeStage, 1, "気ためも段がある");
            Assert.Greater(root.Fx.RingScale(0), 0f, "気ため中も輪が出る");
            Send(50, TouchPhase.Ended, PadPos, Now());
            yield return Frames(3);
            Assert.IsFalse(Sim.P1.Charging);

            // 長押しして描く（まっすぐ＝チョーク砲。気が半分いる）
            yield return Ready();
            yield return NotMashing();
            Sim.P1.Ki = Rules.KI_MAX;
            Vector2 h0 = new Vector2(sw * 0.55f, sh * 0.4f), h1 = new Vector2(sw * 0.95f, sh * 0.4f);
            Send(60, TouchPhase.Began, h0, Now());
            yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.15f);
            for (int f = 1; f <= 10; f++)
            {
                Send(60, TouchPhase.Moved, Vector2.Lerp(h0, h1, f / 10f), Now());
                yield return null;
            }
            Send(60, TouchPhase.Ended, h1, Now());
            yield return Frames(4);
            Assert.LessOrEqual(Sim.P1.Ki, Rules.KI_MAX - Rules.SKILL_COST + 5f, "技に気を使った");

            // 空中でタップ → チョーク弾
            yield return Ready();
            Vector2 jc;
            float jr;
            TouchLayout.Button(TouchLayout.Jump, sw, sh, out jc, out jr);
            Send(70, TouchPhase.Began, jc, Now());
            yield return null;
            Send(70, TouchPhase.Ended, jc, Now());
            for (int i = 0; i < 60 && Sim.P1.OnGround; i++) yield return null;
            Assert.IsFalse(Sim.P1.OnGround, "ジャンプした");
            yield return Frames(3);
            int bullets = Sim.Bullets.Count;
            Send(71, TouchPhase.Began, PadPos, Now());
            Send(71, TouchPhase.Ended, PadPos, Now());
            int most = bullets;
            for (int i = 0; i < 6; i++)
            {
                yield return null;
                most = Mathf.Max(most, Sim.Bullets.Count);
            }
            Assert.Greater(most, bullets, "チョーク弾が出た");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>相手を置いたまま n コマ進める（相手は止めておく）。毎コマ、カメラの左右の回りの最大を返す</summary>
        private IEnumerator HoldOther(System.Func<int, Vec3> pos, int n, float[] maxTurn, float[] total)
        {
            float prev = root.CamRig.CamYaw;
            maxTurn[0] = 0f;
            total[0] = 0f;
            for (int i = 0; i < n; i++)
            {
                Sim.P2.Pos = pos(i);
                Sim.P2.Vel = Vec3.Zero;
                Sim.P2.Stun = 10f;
                Sim.P1.Pos = new Vec3(0f, 0f, 0f);
                Sim.P1.Vel = Vec3.Zero;
                yield return null;
                float y = root.CamRig.CamYaw;
                float d = Mathf.Abs(Mathf.DeltaAngle(prev * Mathf.Rad2Deg, y * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                maxTurn[0] = Mathf.Max(maxTurn[0], d);
                total[0] += d;
                prev = y;
            }
        }

        private bool OnScreen(Vec3 p, out Vector3 vp)
        {
            vp = root.CamRig.Cam.WorldToViewportPoint(new Vector3(p.x, p.y + 1f, p.z));
            return vp.z > 0f && vp.x >= 0f && vp.x <= 1f && vp.y >= 0f && vp.y <= 1f;
        }

        [UnityTest]
        public IEnumerator LockOn_KeepsOpponentOnScreen_AndDoesNotSpin()
        {
            try
            {
            yield return Setup();
            Assert.IsTrue(root.CamRig.LockOnActive, "タッチでロックオンが効いている");
            yield return Ready();
            float[] mt = new float[1], tot = new float[1];
            float maxStep = CamConfig.LOCK_MAX_SPD * 0.034f + 1e-3f;

            // 真後ろ（カメラの向きの反対）に置く → 回ってきて画面に入る
            float yaw = root.CamRig.CamYaw;
            Vec3 behind = new Vec3(-Mathf.Sin(yaw) * 6f, 0f, -Mathf.Cos(yaw) * 6f);
            yield return HoldOther(i => behind, 150, mt, tot);
            Vector3 vp;
            Assert.IsTrue(OnScreen(behind, out vp), "真後ろの相手が画面に入る（" + vp + "）");
            Assert.LessOrEqual(mt[0], maxStep, "回る速さに上限");

            // 横に動き回る相手 → ずっと画面の中
            int outFrames = 0;
            yaw = root.CamRig.CamYaw;
            for (int i = 0; i < 180; i++)
            {
                float a = yaw + Mathf.Sin(i * 0.05f) * 1.2f;
                Vec3 q = new Vec3(Mathf.Sin(a) * 6f, 0f, Mathf.Cos(a) * 6f);
                Sim.P2.Pos = q;
                Sim.P2.Stun = 10f;
                Sim.P1.Pos = new Vec3(0f, 0f, 0f);
                yield return null;
                if (!OnScreen(q, out vp)) outFrames++;
            }
            Assert.LessOrEqual(outFrames, 5, "動き回る相手が画面の外にいたコマ");

            // 真上（少しずつずれる）→ 暴れない
            yield return HoldOther(i => new Vec3(0.05f * Mathf.Sin(i * 0.7f), 6f, 0.05f * Mathf.Cos(i * 0.9f)), 120, mt, tot);
            Assert.Less(tot[0], 0.15f, "真上の相手で、カメラがほとんど回らない（合計 " + tot[0] + " rad）");

            // すぐ近くをぐるぐる回る相手 → 暴れない
            yield return HoldOther(i => new Vec3(0.4f * Mathf.Sin(i * 0.2f), 0f, 0.4f * Mathf.Cos(i * 0.2f)), 120, mt, tot);
            // NOTE: 押し合い（Rules.PUSH_DIST）で本当の距離は 1.2 くらいまで離れるので、少しは回る（はじめの版で合計 0.75 rad / 2 秒を見た）。
            //       「暴れない」は1コマの回りが小さいことで見る
            Assert.Less(mt[0], CamConfig.LOCK_MAX_SPD * 0.034f * 0.5f, "すぐ近くの相手で、1コマに大きく回らない（いちばん大きい回り " + mt[0] + " rad、合計 " + tot[0] + " rad）");

            // 真後ろで左右にふらつく → 回る向きが毎コマ入れかわらない（行ったり来たりしない）
            yaw = root.CamRig.CamYaw;
            float sgnChanges = 0f, lastD = 0f, prevYaw = yaw;
            for (int i = 0; i < 20; i++)
            {
                float a = yaw + Mathf.PI + (i % 2 == 0 ? 0.03f : -0.03f);
                Sim.P2.Pos = new Vec3(Mathf.Sin(a) * 6f, 0f, Mathf.Cos(a) * 6f);
                Sim.P2.Stun = 10f;
                Sim.P1.Pos = new Vec3(0f, 0f, 0f);
                yield return null;
                float d = Mathf.DeltaAngle(prevYaw * Mathf.Rad2Deg, root.CamRig.CamYaw * Mathf.Rad2Deg);
                if (lastD != 0f && d != 0f && Mathf.Sign(d) != Mathf.Sign(lastD)) sgnChanges++;
                if (d != 0f) lastD = d;
                prevYaw = root.CamRig.CamYaw;
            }
            Assert.LessOrEqual(sgnChanges, 1f, "真後ろで回る向きがころころ変わらない");

            // 真上の相手：見る点が上へ寄る（高いところの相手が画面に入りやすい）
            Vec3 high = new Vec3(Mathf.Sin(root.CamRig.CamYaw) * 4f, 5f, Mathf.Cos(root.CamRig.CamYaw) * 4f);
            yield return HoldOther(i => high, 90, mt, tot);
            Assert.IsTrue(OnScreen(high, out vp), "前の高いところの相手が画面に入る（" + vp + "）");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>練習モード：相手は立っているだけ。タップの弱を何回当てても体力は 0 にならず、少しして満タンに戻る</summary>
        [UnityTest]
        public IEnumerator Practice_DummyStands_HpComesBack()
        {
            try
            {
                yield return Setup(true);
                Assert.IsNotNull(Sim.Practice, "練習モード");
                Fighter c = Sim.P2;
                // 相手の前に立つ
                Sim.P1.Pos = new Vec3(c.Pos.x - 1.6f, 0f, c.Pos.z);
                Sim.P1.Yaw = Mathf.PI / 2f;
                float lowest = c.MaxHp;
                for (int n = 0; n < 12; n++)
                {
                    yield return Ready2();
                    Sim.P1.Pos = new Vec3(c.Pos.x - 1.6f, 0f, c.Pos.z);
                    yield return Tap(200 + n, PadPos);
                    yield return Frames(6);
                    lowest = Mathf.Min(lowest, c.Hp);
                    Assert.IsFalse(c.Ko, "KO しない");
                }
                Assert.Less(lowest, c.MaxHp, "弱が当たって体力が減った");
                Assert.GreaterOrEqual(lowest, Rules.PRACTICE_MIN_HP, "0 にならない");
                Assert.IsFalse(Sim.RoundOver);
                yield return new WaitForSecondsRealtime(Rules.PRACTICE_HEAL_WAIT + 0.4f);
                Assert.AreEqual(c.MaxHp, c.Hp, "少し当てなければ満タン");
                Assert.AreEqual(0, Sim.Score[0] + Sim.Score[1], "点数はない");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>はじいてスマッシュをため始める（指は置いたまま）。はじいた先の点を返す</summary>
        private IEnumerator StartSmashHold(int id, System.Action<Vector2> at)
        {
            Vector2 a = PadPos;
            double t0 = Now();
            Send(id, TouchPhase.Began, a, t0);
            yield return null;
            Vector2 b = a + Css(50f, 0f);
            Send(id, TouchPhase.Moved, b, t0 + 0.03);
            yield return Frames(3);
            Assert.AreEqual(GroundMove.SmashSide, Sim.P1.SmashMove, "ためはじめた" + State());
            at(b);
        }

        /// <summary>スマッシュをためている間にメニューを開いて閉じると、ためは取り消し（技は出ない・すきもない）。そのあと指を離しても出ない</summary>
        [UnityTest]
        public IEnumerator Menu_OpenClose_CancelsHeldSmash()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Vector2 b = Vector2.zero;
                yield return StartSmashHold(400, v => b = v);
                float hp2 = Sim.P2.Hp;
                root.OpenMenu();
                Assert.IsTrue(root.Paused);
                Assert.AreEqual(GroundMove.None, Sim.P1.SmashMove, "メニューを開いたら取り消し" + State());
                yield return Frames(3);
                root.CloseMenu();
                yield return Frames(10);
                Assert.AreEqual(GroundMove.None, Sim.P1.SmashMove, "閉じても、ためは戻らない" + State());
                Assert.AreEqual(GroundMove.None, Sim.P1.LastMove, "スマッシュは出ていない" + State());
                Assert.AreEqual(0f, Sim.P1.Lag, "すきはない" + State());
                Send(400, TouchPhase.Ended, b, Now());
                yield return Frames(6);
                Assert.AreEqual(GroundMove.None, Sim.P1.LastMove, "あとで指を離しても出ない" + State());
                Assert.AreEqual(hp2, Sim.P2.Hp, "相手にダメージなし");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>OS が取り消した指（TouchPhase.Canceled）：ためているスマッシュは取り消し。技は出ない・すきもない</summary>
        [UnityTest]
        public IEnumerator Canceled_SmashFinger_NoSmash()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Vector2 b = Vector2.zero;
                yield return StartSmashHold(410, v => b = v);
                Send(410, TouchPhase.Canceled, b, Now());
                yield return Frames(10);
                Assert.AreEqual(GroundMove.None, Sim.P1.SmashMove, "ためは取り消し" + State());
                Assert.AreEqual(GroundMove.None, Sim.P1.LastMove, "スマッシュは出ていない" + State());
                Assert.AreEqual(0f, Sim.P1.Lag, "すきはない" + State());
                Assert.AreEqual(PadPhase.Idle, root.Reader.PadPhase);
                Assert.AreEqual(0, root.Reader.PadStage, "段は残らない");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>OS が取り消した指：置いてすぐ取り消されても弱は出ない。気ための長押しもやめる</summary>
        [UnityTest]
        public IEnumerator Canceled_TapAndHoldFinger_NoJab_NoCharge()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Send(420, TouchPhase.Began, PadPos, Now());
                yield return null;
                Send(420, TouchPhase.Canceled, PadPos, Now());
                yield return Frames(6);
                Assert.AreEqual(0f, Sim.P1.Swing + Sim.P1.AtkCd, "弱は出ない" + State());
                Assert.AreEqual(PadPhase.Idle, root.Reader.PadPhase);

                // 長押し（気ため）の指
                yield return NotMashing();
                Send(421, TouchPhase.Began, PadPos, Now());
                yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.25f);
                Assert.IsTrue(root.Reader.PadCharging, "長押しで気ため" + State());
                Send(421, TouchPhase.Canceled, PadPos, Now());
                yield return Frames(4);
                Assert.IsFalse(root.Reader.PadCharging, "気ためはやめる");
                Assert.IsFalse(Sim.P1.Charging, "Core も気ためをやめる");
                Assert.AreEqual(0f, Sim.P1.Swing + Sim.P1.AtkCd, "弱は出ない" + State());
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>OS が取り消した指：長押しから描きかけの線は捨てる（描く技は出ない）</summary>
        [UnityTest]
        public IEnumerator Canceled_DrawingFinger_DropsStroke()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Sim.P1.Ki = Rules.KI_MAX;
                Vector2 a = PadPos;
                Send(430, TouchPhase.Began, a, Now());
                yield return new WaitForSecondsRealtime(PadConfig.HOLD_TIME + 0.1f);
                Assert.AreEqual(PadPhase.Hold, root.Reader.PadPhase, "長押し" + State());
                for (int i = 1; i <= 8; i++)
                {
                    Send(430, TouchPhase.Moved, a + Css(8f * i, (i % 2 == 0 ? 1f : -1f) * 6f * i), Now());
                    yield return null;
                }
                Assert.IsTrue(root.Reader.StrokeActive, "描いている" + State());
                float ki = Sim.P1.Ki;
                Send(430, TouchPhase.Canceled, a + Css(64f, 0f), Now());
                yield return Frames(6);
                Assert.IsFalse(root.Reader.StrokeActive, "描きかけの線は捨てる");
                Assert.AreEqual(PadPhase.Idle, root.Reader.PadPhase);
                Assert.GreaterOrEqual(Sim.P1.Ki, ki, "描く技に気を使っていない");
                Assert.AreEqual(0f, Sim.P1.Shield, "シールドは出ない");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>OS が取り消した指：左のスティックはまん中に戻る</summary>
        [UnityTest]
        public IEnumerator Canceled_StickFinger_Recenters()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                float r0 = TouchLayout.StickRadius(sw, sh);
                Vector2 s0 = new Vector2(sw * 0.15f, sh * 0.7f);
                Send(440, TouchPhase.Began, s0, Now());
                yield return new WaitForSecondsRealtime(0.2f);
                Send(440, TouchPhase.Moved, s0 + new Vector2(r0 * 0.3f, 0f), Now());
                yield return new WaitForSecondsRealtime(0.2f);
                Send(440, TouchPhase.Moved, s0 + new Vector2(r0 * 0.8f, 0f), Now());
                yield return Frames(3);
                Assert.IsTrue(root.Reader.JoyActive, "スティックの指");
                Assert.Greater(Mathf.Abs(root.Reader.LastMoveX) + Mathf.Abs(root.Reader.LastMoveZ), 0.3f, "倒している");
                Send(440, TouchPhase.Canceled, s0 + new Vector2(r0 * 0.8f, 0f), Now());
                yield return Frames(3);
                Assert.IsFalse(root.Reader.JoyActive, "スティックの指はなくなる");
                Assert.AreEqual(0f, root.Reader.LastMoveX, 1e-4f, "まん中");
                Assert.AreEqual(0f, root.Reader.LastMoveZ, 1e-4f, "まん中");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>OS が取り消した指：つかみの構えは解く。取り消しのすき（GrabCancel）は付けない。残った指を離しても何も出ない</summary>
        [UnityTest]
        public IEnumerator Canceled_GrabStanceFinger_EndsStance_NoLag()
        {
            try
            {
                yield return Setup();
                yield return Ready();
                yield return NotMashing();
                Send(450, TouchPhase.Began, PadPos, Now());
                yield return Frames(2);
                Send(451, TouchPhase.Began, PadPos + Css(120f, 0f), Now());
                yield return Frames(3);
                Assert.IsTrue(root.Reader.GrabStanceActive, "2本目で構え" + State());
                Assert.IsTrue(Sim.P1.GrabStance, "Core も構え" + State());
                Send(451, TouchPhase.Canceled, PadPos + Css(120f, 0f), Now());
                yield return Frames(3);
                Assert.IsFalse(root.Reader.GrabStanceActive, "構えは解く");
                Assert.IsFalse(Sim.P1.GrabStance, "Core も構えを解く");
                Assert.AreEqual(0f, Sim.P1.Lag, "取り消しのすきはない" + State());
                Assert.IsFalse(Sim.P1.Holding, "つかんでいない");
                Send(450, TouchPhase.Ended, PadPos, Now());
                yield return Frames(4);
                Assert.AreEqual(0f, Sim.P1.Swing + Sim.P1.AtkCd, "残った指を離しても弱は出ない" + State());
                Assert.AreEqual(0f, Sim.P1.Lag, "すきはない");
            }
            finally
            {
                Teardown();
            }
        }

        /// <summary>練習用：動ける状態になるまで待つ（Ready と同じだが、相手の場所は変えない）</summary>
        private IEnumerator Ready2()
        {
            for (int i = 0; i < 120; i++)
            {
                Fighter p = Sim.P1;
                if (p.Lag <= 0f && p.AtkCd <= 0f && p.OnGround && Sim.HitStop <= 0f) break;
                yield return null;
            }
        }
    }
}
