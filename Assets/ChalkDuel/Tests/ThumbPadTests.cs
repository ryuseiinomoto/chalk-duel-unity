using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// 技パッドの見分け（ThumbPad・StickFlick）のテスト（docs/thumb-pad-design.md の表の行と、まちがえやすい境目）。
    /// 点は CSS ピクセル、時刻は秒。指の点は 1/120 秒ごと（iPhone のタッチの間かく）に流す。
    /// </summary>
    public class ThumbPadTests
    {
        private const double Dt = 1.0 / 120.0;
        private static readonly Vec2 O = new Vec2(500f, 300f);

        private ThumbPad pad;
        private PadConfig cfg;
        private double t;
        private PadEvent seen; // Move の途中で起きたできごと（SmashStart・HoldStart・DrawStart）のうち最後のもの

        [SetUp]
        public void SetUp()
        {
            cfg = new PadConfig();
            pad = new ThumbPad(cfg);
            t = 10.0;
            seen = PadEvent.None;
        }

        private static Vec2 P(float dx, float dy) { return new Vec2(O.x + dx, O.y + dy); }

        private void Down(Vec2 p)
        {
            pad.Down(t, p);
        }

        private void Note(PadEvent e)
        {
            if (e != PadEvent.None) seen = e;
        }

        /// <summary>a から b へ、speed px/秒 のまっすぐな速さで動かす</summary>
        private void Slide(Vec2 a, Vec2 b, float speed)
        {
            float dx = b.x - a.x, dy = b.y - a.y;
            double dur = System.Math.Sqrt(dx * dx + dy * dy) / speed;
            int n = System.Math.Max(1, (int)System.Math.Ceiling(dur / Dt));
            double t0 = t;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                t = t0 + dur * u;
                Note(pad.Move(t, new Vec2(a.x + dx * u, a.y + dy * u)));
            }
        }

        /// <summary>動かさずに sec 秒（毎コマ Tick と、同じ点の Move）</summary>
        private void Stay(Vec2 p, double sec)
        {
            double end = t + sec;
            while (t + Dt <= end + 1e-9)
            {
                t += Dt;
                Note(pad.Tick(t));
                Note(pad.Move(t, p));
            }
        }

        private PadEvent Up(Vec2 p, double after = Dt)
        {
            t += after;
            return pad.Up(t, p);
        }

        // ---------------- 表の行 ----------------

        [Test]
        public void Tap_IsJab()
        {
            Down(O);
            Slide(O, P(4f, 2f), 100f);
            Assert.AreEqual(PadEvent.Jab, Up(P(4f, 2f), 0.05));
            Assert.AreEqual(PadPhase.Idle, pad.Phase);
        }

        [Test]
        public void TapSameFrame_IsJab()
        {
            Down(O);
            Assert.AreEqual(PadEvent.Jab, pad.Up(t, O));
        }

        [TestCase(60f, 0f, PadDir.Side)]
        [TestCase(-60f, 0f, PadDir.Side)]
        [TestCase(0f, -60f, PadDir.Up)]
        [TestCase(0f, 60f, PadDir.Down)]
        public void Stroke_IsTilt(float dx, float dy, PadDir dir)
        {
            Down(O);
            Slide(O, P(dx, dy), 250f);
            Assert.AreEqual(PadEvent.None, seen, "なでる途中で何も決まらない");
            Assert.AreEqual(PadEvent.Tilt, Up(P(dx, dy)));
            Assert.AreEqual(dir, pad.Dir);
        }

        [TestCase(60f, 0f, PadDir.Side, GroundMove.SmashSide)]
        [TestCase(-60f, 0f, PadDir.Side, GroundMove.SmashSide)]
        [TestCase(0f, -60f, PadDir.Up, GroundMove.SmashUp)]
        [TestCase(0f, 60f, PadDir.Down, GroundMove.SmashDown)]
        public void Flick_IsSmash(float dx, float dy, PadDir dir, GroundMove move)
        {
            Down(O);
            Slide(O, P(dx, dy), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Assert.AreEqual(PadPhase.Smash, pad.Phase);
            Assert.AreEqual(dir, pad.Dir);
            Assert.AreEqual(move, ThumbPad.MoveOf(pad.Dir, true));
            Stay(P(dx, dy), 0.5);
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(dx, dy)));
            Assert.AreEqual(0.5f, pad.StillSec, 0.03f, "はじいたあと止めていた時間");
        }

        [Test]
        public void Flick_ReleasedAtOnce_StartsAndReleases()
        {
            // 置いてすぐ払って離した（点は置いた点と離した点の2つだけ）
            Down(O);
            t += 0.03;
            Assert.AreEqual(PadEvent.SmashRelease, pad.Up(t, P(45f, 0f)));
            Assert.IsTrue(pad.UpStartedSmash);
            Assert.AreEqual(PadDir.Side, pad.Dir);
        }

        [Test]
        public void Flick_BackToStart_StillReleases()
        {
            // CancelDist を 0 にしたとき：引っ張って元のところへ戻してから離しても、そのまま出す
            // （手元の確認用：はじめの値はカワリュウ側の 15 に合わせたので、ここで 0 を入れて確かめる。利用者の指示 2026-12-03）
            cfg.CancelDist = 0f;
            Down(O);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Stay(P(60f, 0f), 0.2);
            Slide(P(60f, 0f), P(2f, 0f), 400f);
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(2f, 0f)));
            Assert.AreEqual(PadDir.Side, pad.Dir, "向きははじいたときのまま");
        }

        [Test]
        public void Flick_ReleasedFar_Releases()
        {
            // 引っ張ったまま離す（指を戻さない）→ 出す
            Down(O);
            Slide(O, P(0f, -70f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Stay(P(0f, -70f), 0.3);
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(0f, -70f)));
            Assert.AreEqual(PadDir.Up, pad.Dir);
        }

        [Test]
        public void Flick_BackToStart_Cancels_WhenCancelDistSet()
        {
            // 調整で取り消しの距離を入れたときだけ、戻して離すと取り消し
            cfg.CancelDist = 30f;
            Down(O);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Stay(P(60f, 0f), 0.2);
            Slide(P(60f, 0f), P(8f, 0f), 400f);
            Assert.AreEqual(PadEvent.SmashCancel, Up(P(8f, 0f)));
        }

        [Test]
        public void ShortFlick_EndingNearStart_DoesNotCancel()
        {
            // 短いはじき（取り消しの距離の 1.5 倍まで行っていない）は、離した点が近くても取り消しにしない
            cfg.CancelDist = 30f;
            Down(O);
            Slide(O, P(25f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(25f, 0f)));
        }

        [Test]
        public void StillLongPress_IsHold()
        {
            Down(O);
            Stay(O, cfg.HoldTime - 0.02);
            Assert.AreEqual(PadPhase.Pending, pad.Phase);
            Stay(O, 0.05);
            Assert.AreEqual(PadEvent.HoldStart, seen);
            Assert.AreEqual(PadPhase.Hold, pad.Phase);
            Stay(O, 0.5);
            Assert.AreEqual(PadEvent.HoldEnd, Up(O));
        }

        [Test]
        public void LongPressWithSmallJitter_IsHold()
        {
            Down(O);
            for (int i = 0; i < 50; i++)
            {
                t += Dt;
                Note(pad.Move(t, P((i % 4) * 2.5f, (i % 3) * 2f)));
                Note(pad.Tick(t));
            }
            Assert.AreEqual(PadEvent.HoldStart, seen, "ふるえ（タップの長さより小さい）は長押しのまま");
        }

        [Test]
        public void LongPressThenDraw_IsDraw()
        {
            Down(O);
            Stay(O, cfg.HoldTime + 0.05);
            Assert.AreEqual(PadEvent.HoldStart, seen);
            Slide(O, P(cfg.DrawStart + 2f, 0f), 300f);
            Assert.AreEqual(PadEvent.DrawStart, seen);
            Assert.AreEqual(PadPhase.Draw, pad.Phase);
            Slide(P(cfg.DrawStart + 2f, 0f), P(200f, 0f), 3000f); // 描く間は速くてもスマッシュにしない
            Assert.AreEqual(PadPhase.Draw, pad.Phase);
            Assert.AreEqual(PadEvent.DrawEnd, Up(P(200f, 0f)));
        }

        [Test]
        public void StillReleaseBetweenTapAndHold_IsMiss()
        {
            // はじめの数字ではタップの時間 = 長押しの時間（0.30 秒）で「なし」の間がない。間をあけて見る
            cfg.HoldTime = 0.4f;
            Down(O);
            Stay(O, (cfg.TapTime + cfg.HoldTime) / 2f);
            Assert.AreEqual(PadEvent.Miss, Up(O, 0.0));
        }

        // ---------------- まちがえやすい境目 ----------------

        [Test]
        public void Boundary_TapVsStroke_ByDistance()
        {
            Down(O);
            Slide(O, P(cfg.TapDist - 1f, 0f), 150f);
            Assert.AreEqual(PadEvent.Jab, Up(P(cfg.TapDist - 1f, 0f)), "タップの長さより1px短い");
            SetUp();
            Down(O);
            Slide(O, P(cfg.TapDist + 1f, 0f), 150f);
            Assert.AreEqual(PadEvent.Tilt, Up(P(cfg.TapDist + 1f, 0f)), "タップの長さより1px長い");
        }

        [Test]
        public void Boundary_StrokeVsFlick_BySpeed()
        {
            Down(O);
            Slide(O, P(60f, 0f), cfg.FlickSpeed * 0.92f);
            Assert.AreEqual(PadEvent.None, seen, "はじきの速さの 92%");
            Assert.AreEqual(PadEvent.Tilt, Up(P(60f, 0f)));
            SetUp();
            Down(O);
            Slide(O, P(60f, 0f), cfg.FlickSpeed * 1.08f);
            Assert.AreEqual(PadEvent.SmashStart, seen, "はじきの速さの 108%");
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(60f, 0f)));
        }

        [Test]
        public void Boundary_LongPressVsStroke()
        {
            // 長押しの時間になる前に、ゆっくりタップの長さを越えた → なでる（長押しにならない）
            Down(O);
            Slide(O, P(0f, -(cfg.TapDist + 6f)), (cfg.TapDist + 6f) / (cfg.HoldTime * 0.8f));
            Stay(P(0f, -(cfg.TapDist + 6f)), 0.3);
            Assert.AreNotEqual(PadEvent.HoldStart, seen);
            Assert.AreEqual(PadEvent.Tilt, Up(P(0f, -(cfg.TapDist + 6f))));
            Assert.AreEqual(PadDir.Up, pad.Dir);
            // 長押しになったあとに同じだけ動かした → 描きはじめ（なでるではない）
            SetUp();
            Down(O);
            Stay(O, cfg.HoldTime + 0.02);
            Slide(O, P(0f, -(cfg.TapDist + 6f)), 100f);
            Assert.AreEqual(PadEvent.DrawStart, seen);
        }

        [Test]
        public void Boundary_TapTime()
        {
            // はじめの数字では タップの時間 = 長押しの時間。「なし」を見るため長押しの時間をのばす
            cfg.HoldTime = 0.4f;
            Down(O);
            Assert.AreEqual(PadEvent.Jab, Up(O, cfg.TapTime - 0.01));
            SetUp();
            cfg.HoldTime = 0.4f;
            Down(O);
            Assert.AreEqual(PadEvent.Miss, Up(O, cfg.TapTime + 0.01));
            // はじめの数字のまま（タップの時間 = 長押しの時間）なら、タップの時間を過ぎて離したのは長押し
            SetUp();
            Down(O);
            Assert.AreEqual(PadEvent.HoldEnd, Up(O, cfg.TapTime + 0.01));
        }

        [Test]
        public void Diagonal_RoundsToSide()
        {
            Assert.AreEqual(PadDir.Side, ThumbPad.DirOf(10f, 10f));
            Assert.AreEqual(PadDir.Side, ThumbPad.DirOf(-10f, -10f));
            Assert.AreEqual(PadDir.Up, ThumbPad.DirOf(9f, -10f));
            Assert.AreEqual(PadDir.Down, ThumbPad.DirOf(-9f, 10f));
        }

        [Test]
        public void Settings_ChangeTheThresholds()
        {
            cfg.FlickSpeed = 2000f;
            Down(O);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.Tilt, Up(P(60f, 0f)), "はじきの速さを上げると、同じ速さでも なでる");
            cfg.Reset();
            Assert.AreEqual(PadConfig.FLICK_SPEED, cfg.FlickSpeed);
            Assert.AreEqual(1400f, PadConfig.FLICK_SPEED, "2026-12-03 に 650 から（強攻撃が出なかったため）");
        }

        [Test]
        public void StillSec_CountsGapsWithoutPoints()
        {
            // 止まった指は点が来ない（iPhone も）。Tick だけで長押しになり、0.4 秒後に1点だけ来た
            Down(O);
            double end = t + cfg.HoldTime + 0.4;
            while (t + Dt <= end) { t += Dt; Note(pad.Tick(t)); }
            Assert.AreEqual(PadEvent.HoldStart, seen);
            double holdAt = pad.PhaseT;
            Note(pad.Move(t, P(2f, 0f)));
            Assert.AreEqual((float)(t - holdAt), pad.StillSec, 0.02f, "長押しになってからの、点のない間は止まっていた");
            Assert.Less(pad.StillSec, (float)(t - 10.0), "長押しになる前の分は数えない");
        }

        // ---------------- 連打中は長押しにしない ----------------

        /// <summary>タップ（弱）を1回して、離してから gap 秒あける</summary>
        private void TapThenWait(double gap)
        {
            Down(O);
            Assert.AreEqual(PadEvent.Jab, Up(O, 0.05));
            t += gap;
        }

        [Test]
        public void Mash_Press0_3s_IsTap()
        {
            TapThenWait(0.1);
            Down(O);
            Assert.IsTrue(pad.Mash, "前のタップを離してから 0.1 秒 → 連打中");
            Stay(O, 0.3);
            Assert.AreEqual(PadEvent.None, seen, "長押しにならない");
            Assert.AreEqual(PadEvent.Jab, Up(O, 0.0), "動かさずに離したら、押していた長さに関係なくタップ");
        }

        [Test]
        public void AfterMashExpired_Press0_3s_IsHold()
        {
            TapThenWait(cfg.MashWindow + 0.05);
            Down(O);
            Assert.IsFalse(pad.Mash, "連打の間を過ぎた");
            Stay(O, 0.3);
            Assert.AreEqual(PadEvent.HoldStart, seen, "長押し");
            Assert.AreEqual(PadEvent.HoldEnd, Up(O));
        }

        [Test]
        public void Mash_FingerHeldPastMashTapMax_BecomesHold()
        {
            // 設計の直し（2026-12-03）：連打中の指も MashTapMax（0.45 秒）をこえて置いていたら長押し。前はずっとタップだった
            TapThenWait(0.2);
            Down(O);
            Assert.IsTrue(pad.Mash);
            Stay(O, cfg.MashTapMax - 0.02);
            Assert.AreEqual(PadEvent.None, seen, "MashTapMax まではまだ長押しにならない");
            Stay(O, 0.03);
            Assert.AreEqual(PadEvent.HoldStart, seen, "MashTapMax をこえたら長押し");
            Assert.IsTrue(pad.MashHold, "連打中の指が長押しになった（ログ用）");
            Assert.AreEqual(PadEvent.HoldEnd, Up(O, 0.0));
        }

        [TestCase(0.2, true)]
        [TestCase(0.44, true)]
        [TestCase(0.6, false)]
        public void Mash_Then_PressFor(double sec, bool tap)
        {
            // 連打の直後に sec 秒置いて離す：0.45 秒までならタップ、こえたら長押し（0.45 秒の時点から）
            TapThenWait(0.1);
            Down(O);
            double t0 = t;
            double holdAt = -1;
            double end = t + sec;
            while (t + Dt <= end + 1e-9)
            {
                t += Dt;
                PadEvent e = pad.Tick(t);
                if (e == PadEvent.HoldStart) holdAt = t - t0;
                pad.Move(t, O);
            }
            PadEvent r = Up(O, 0.0);
            if (tap)
            {
                Assert.AreEqual(PadEvent.Jab, r);
                Assert.Less(holdAt, 0.0);
            }
            else
            {
                Assert.AreEqual(PadEvent.HoldEnd, r);
                Assert.AreEqual(PadConfig.MASH_TAP_MAX, holdAt, Dt + 1e-6, "0.45 秒の時点から長押し");
            }
        }

        [Test]
        public void MashTapMax_IsInTheTuning()
        {
            Assert.AreEqual(0.45f, PadConfig.MASH_TAP_MAX);
            cfg.MashTapMax = 0.7f;
            TapThenWait(0.1);
            Down(O);
            Stay(O, 0.6);
            Assert.AreEqual(PadEvent.None, seen, "調整で 0.7 にしたら 0.6 秒ではまだタップ");
            cfg.Reset();
            Assert.AreEqual(PadConfig.MASH_TAP_MAX, cfg.MashTapMax);
        }

        [TestCase(20f, false)]
        [TestCase(10f, true)]
        public void Charge_ReleaseNearStart_CancelOnlyInside15(float endX, bool cancel)
        {
            // J（2026-12-03）：取り消しの距離 30 → 15。はじいて 0.4 秒置き、はじめの点から endX の所で離す
            Assert.AreEqual(15f, PadConfig.CANCEL_DIST);
            Down(O);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Stay(P(60f, 0f), 0.4);
            Slide(P(60f, 0f), P(endX, 0f), 400f);
            PadEvent r = Up(P(endX, 0f));
            Assert.AreEqual(cancel ? PadEvent.SmashCancel : PadEvent.SmashRelease, r);
            Assert.AreEqual(endX, pad.EndDist, 0.01f, "離した点と置いた点の間（ログ用）");
            Assert.AreEqual(1, cfg.StageOf(0.4 + 60.0 / 1500.0), "0.4 秒置いたので段 1");
        }

        [Test]
        public void Mash_ComboActive_IsMash()
        {
            // 前のタップから時間がたっていても、弱のコンボが続いていれば連打中
            Down(O);
            Assert.IsFalse(pad.Mash);
            Up(O, 0.05);
            t += 2.0;
            pad.Down(t, O, true);
            Assert.IsTrue(pad.Mash);
            Stay(O, 0.4);
            Assert.AreEqual(PadEvent.None, seen);
            Stay(O, 0.1);
            Assert.AreEqual(PadEvent.HoldStart, seen, "弱のコンボが続いている間でも、MashTapMax をこえたら長押し");
        }

        [Test]
        public void Mash_StrokeAndFlick_StillWork()
        {
            TapThenWait(0.1);
            Down(O);
            Slide(O, P(60f, 0f), cfg.FlickSpeed * 1.5f);
            Assert.AreEqual(PadEvent.SmashStart, seen, "連打中でもはじきはスマッシュ");
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(60f, 0f)));
            seen = PadEvent.None;
            TapThenWait(0.1);
            Down(O);
            Slide(O, P(0f, -40f), 150f);
            Assert.AreEqual(PadEvent.Tilt, Up(P(0f, -40f)), "連打中でもなでるは強攻撃");
            Assert.AreEqual(PadDir.Up, pad.Dir);
        }

        [Test]
        public void Mash_OnlyAfterJab()
        {
            // 前の指が強攻撃（なでる）なら連打にしない
            Down(O);
            Slide(O, P(40f, 0f), 150f);
            Assert.AreEqual(PadEvent.Tilt, Up(P(40f, 0f)));
            t += 0.1;
            Down(O);
            Assert.IsFalse(pad.Mash);
        }

        // ---------------- ための段 ----------------

        [Test]
        public void StageOf_Defaults()
        {
            Assert.AreEqual(0, cfg.StageOf(0.0));
            Assert.AreEqual(0, cfg.StageOf(0.19));
            Assert.AreEqual(1, cfg.StageOf(0.2));
            Assert.AreEqual(1, cfg.StageOf(0.49));
            Assert.AreEqual(2, cfg.StageOf(0.5));
            Assert.AreEqual(2, cfg.StageOf(0.99));
            Assert.AreEqual(3, cfg.StageOf(1.0));
            Assert.AreEqual(3, cfg.StageOf(5.0), "満タンのあとも 3");
        }

        [Test]
        public void StageOf_FollowsSettings_AndStaysInOrder()
        {
            cfg.Stage1Time = 0.1f;
            cfg.Stage2Time = 0.2f;
            cfg.StageFullTime = 0.3f;
            Assert.AreEqual(1, cfg.StageOf(0.15));
            Assert.AreEqual(3, cfg.StageOf(0.31));
            // 2段の時間を1段より短くしても、段は 0→1→2→3 の順にしか上がらない
            cfg.Stage1Time = 0.5f;
            cfg.Stage2Time = 0.2f;
            cfg.StageFullTime = 1.0f;
            Assert.AreEqual(0, cfg.StageOf(0.3));
            Assert.AreEqual(2, cfg.StageOf(0.5));
            cfg.Reset();
            Assert.AreEqual(PadConfig.STAGE1_TIME, cfg.Stage1Time);
            Assert.AreEqual(PadConfig.MASH_WINDOW, cfg.MashWindow);
        }

        // ---------------- つかみの構えで指を捨てる（Abort） ----------------

        [Test]
        public void Abort_DuringHold_NoMoreCharge()
        {
            Down(O);
            Stay(O, cfg.HoldTime + 0.05);
            Assert.AreEqual(PadEvent.HoldStart, seen);
            Assert.AreEqual(PadPhase.Hold, pad.Abort(), "捨てる前の段階を返す");
            Assert.AreEqual(PadPhase.Idle, pad.Phase);
            Assert.IsFalse(pad.Active, "気ためを続けない（Game は Phase == Hold を見て段を出す）");
            seen = PadEvent.None;
            Stay(O, 0.5);
            Assert.AreEqual(PadEvent.None, seen, "捨てたあとは Tick・Move で何も起きない");
            Assert.AreEqual(PadEvent.None, Up(O), "離しても HoldEnd を出さない");
        }

        [Test]
        public void Abort_DuringSmashHold_NoRelease()
        {
            Down(O);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen);
            Stay(P(60f, 0f), 0.3);
            Assert.AreEqual(PadPhase.Smash, pad.Abort());
            Assert.AreEqual(PadPhase.Idle, pad.Phase, "スマッシュのためをやめる");
            seen = PadEvent.None;
            Slide(P(60f, 0f), P(120f, 0f), 1500f);
            Assert.AreEqual(PadEvent.None, seen);
            Assert.AreEqual(PadEvent.None, Up(P(120f, 0f)), "離してもスマッシュを出さない");
            Assert.IsFalse(pad.UpStartedSmash);
        }

        [Test]
        public void Abort_DuringDraw_NoStroke()
        {
            Down(O);
            Stay(O, cfg.HoldTime + 0.05);
            Slide(O, P(cfg.DrawStart + 2f, 0f), 300f);
            Assert.AreEqual(PadEvent.DrawStart, seen);
            Assert.AreEqual(PadPhase.Draw, pad.Abort());
            seen = PadEvent.None;
            Slide(P(cfg.DrawStart + 2f, 0f), P(200f, 0f), 600f);
            Assert.AreEqual(PadEvent.None, seen);
            Assert.AreEqual(PadEvent.None, Up(P(200f, 0f)), "離しても線を見分けない（DrawEnd を出さない）");
            Assert.IsFalse(pad.UpStartedDraw);
        }

        [Test]
        public void Abort_DuringPending_NoJab()
        {
            Down(O);
            Slide(O, P(4f, 0f), 100f);
            Assert.AreEqual(PadPhase.Pending, pad.Abort());
            Assert.AreEqual(PadEvent.None, Up(P(4f, 0f), 0.05), "タップの途中で捨てたら弱を出さない");
        }

        [Test]
        public void Abort_ClearsUpStartedFlags()
        {
            // 前の指が「離す点ではじいた」で終わっていても、捨てたあとに古い印が残らない
            Down(O);
            t += 0.03;
            Assert.AreEqual(PadEvent.SmashRelease, pad.Up(t, P(45f, 0f)));
            Assert.IsTrue(pad.UpStartedSmash);
            t += 0.5;
            Down(O);
            pad.Abort();
            Assert.IsFalse(pad.UpStartedSmash);
            Assert.IsFalse(pad.UpStartedDraw);
        }

        [Test]
        public void Abort_WhenIdle_DoesNothing()
        {
            Assert.AreEqual(PadPhase.Idle, pad.Abort());
            Assert.AreEqual(PadPhase.Idle, pad.Phase);
            Down(O);
            Assert.AreEqual(PadEvent.Jab, Up(O, 0.05));
        }

        [Test]
        public void Abort_NextDown_StartsFresh()
        {
            Down(O);
            Stay(O, cfg.HoldTime + 0.05);
            pad.Abort();
            t += 0.2;
            seen = PadEvent.None;
            Down(P(10f, 10f));
            Assert.AreEqual(PadPhase.Pending, pad.Phase);
            Assert.AreEqual(0f, pad.MaxDist);
            Assert.AreEqual(-1.0, pad.PhaseT);
            Slide(P(10f, 10f), P(70f, 10f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen, "次の指はふつうに見分ける");
            Assert.AreEqual(PadEvent.SmashRelease, Up(P(70f, 10f)));
            Assert.AreEqual(PadDir.Side, pad.Dir);
        }

        [Test]
        public void Abort_KeepsMash()
        {
            // 連打中に置いた指を捨てても、前のタップの時刻は残る（次の指も連打中）
            TapThenWait(0.1);
            Down(O);
            Assert.IsTrue(pad.Mash);
            pad.Abort();
            Assert.IsTrue(pad.Mash, "Mash はそのまま");
            t += 0.1;
            Down(O);
            Assert.IsTrue(pad.Mash, "前のタップから 0.2 秒 → 連打中");
            Stay(O, 0.4);
            Assert.AreEqual(PadEvent.None, seen, "MashTapMax（0.45 秒）まで長押しにならない");
            Assert.AreEqual(PadEvent.Jab, Up(O, 0.0));
        }

        [Test]
        public void WithoutAbort_SameAsBefore()
        {
            // 指がないときに Abort を呼んだ pad と、呼ばない pad に同じ指の動きを流すと、答えは同じ
            ThumbPad other = new ThumbPad(cfg);
            System.Collections.Generic.List<PadEvent> a = new System.Collections.Generic.List<PadEvent>();
            System.Collections.Generic.List<PadEvent> b = new System.Collections.Generic.List<PadEvent>();
            double tt = 20.0;
            System.Action<double, Vec2> down = (x, p) => { pad.Down(x, p); other.Down(x, p); other.Abort(); other.Down(x, p); };
            System.Action<double, Vec2> move = (x, p) => { a.Add(pad.Move(x, p)); b.Add(other.Move(x, p)); a.Add(pad.Tick(x)); b.Add(other.Tick(x)); };
            System.Action<double, Vec2> up = (x, p) => { a.Add(pad.Up(x, p)); b.Add(other.Up(x, p)); other.Abort(); };
            // タップ
            down(tt, O); up(tt += 0.05, O);
            // はじいてためて離す
            tt += 0.5;
            down(tt, O);
            for (int i = 1; i <= 6; i++) move(tt += Dt, P(i * 12f, 0f));
            for (int i = 0; i < 40; i++) move(tt += Dt, P(72f, 0f));
            up(tt += Dt, P(72f, 0f));
            // 長押しして描く
            tt += 0.5;
            down(tt, O);
            for (int i = 0; i < 45; i++) move(tt += Dt, O);
            for (int i = 1; i <= 20; i++) move(tt += Dt, P(0f, i * 3f));
            up(tt += Dt, P(0f, 60f));
            Assert.AreEqual(a, b);
            CollectionAssert.Contains(a, PadEvent.Jab);
            CollectionAssert.Contains(a, PadEvent.SmashRelease);
            CollectionAssert.Contains(a, PadEvent.HoldStart);
            CollectionAssert.Contains(a, PadEvent.DrawEnd);
        }

        // ---------------- ボタン操作の攻撃ボタン（NoHold） ----------------

        [Test]
        public void NoHold_LongPressIsJab_NotHold()
        {
            pad.Down(t, O, false, true);
            Stay(O, PadConfig.HOLD_TIME + 0.4);
            Assert.AreEqual(PadPhase.Pending, pad.Phase, "攻撃ボタンでは長押しにならない");
            Assert.AreEqual(PadEvent.Jab, Up(O), "長く押しても離せば弱");
        }

        [Test]
        public void NoHold_StillTiltsAndSmashes()
        {
            pad.Down(t, O, false, true);
            Slide(O, P(60f, 0f), 250f);
            Assert.AreEqual(PadEvent.Tilt, Up(P(60f, 0f)), "なでる → 強");
            pad.Down(t, O, false, true);
            Slide(O, P(60f, 0f), 1500f);
            Assert.AreEqual(PadEvent.SmashStart, seen, "はじく → スマッシュ");
        }

        // ---------------- スティックをはじく ----------------

        [Test]
        public void StickFlick_FastIsDash_SlowIsNot_NoRepeat()
        {
            StickFlick sf = new StickFlick(cfg);
            sf.Reset(0.0);
            Assert.IsFalse(sf.Update(0.03, 0.4f));
            Assert.IsTrue(sf.Update(0.08, 0.95f), "0.08 秒で 95% まで倒した");
            Assert.IsFalse(sf.Update(0.2, 1f), "倒したままでは2回目は出ない");
            Assert.IsFalse(sf.Update(0.3, 0.2f));
            Assert.IsTrue(sf.Update(0.35, 0.9f), "内に戻してからなら、もう一回");

            sf.Reset(1.0);
            Assert.IsFalse(sf.Update(1.1, 0.5f));
            Assert.IsFalse(sf.Update(1.2, 0.7f));
            Assert.IsFalse(sf.Update(1.3, 0.9f), "ゆっくり倒したのはダッシュにならない");
        }

        [Test]
        public void StickFlick_EasierThanBefore()
        {
            // iPhone で「ダッシュがしづらい」(2026-12-03)：0.15 秒で 8 割まで倒しても出る（前は 0.12 秒で 85% が要った）
            StickFlick sf = new StickFlick(cfg);
            sf.Reset(0.0);
            Assert.IsFalse(sf.Update(0.05, 0.3f));
            Assert.IsTrue(sf.Update(0.2, 0.8f), "0.15 秒で 80%");
            // 歩いている途中（4 割ちょっとまで戻す）からでも、またはじける
            Assert.IsFalse(sf.Update(0.5, 0.44f));
            Assert.IsTrue(sf.Update(0.6, 0.8f), "半分くらいまで戻せば、またはじける");
        }
    }
}
