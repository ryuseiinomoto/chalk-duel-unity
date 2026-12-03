using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// つかみ（Combat/Sim.Grab.cs。JS にない）の Core のテスト。
    /// 新しい入力を使わないときに変わらないことは JsParityTests も見る。
    /// </summary>
    public class GrabTests
    {
        private Sim sim;
        private readonly List<SimEvent> log = new List<SimEvent>();

        /// <summary>「ラウンド 1」を終えて、自分を (0,0,0)（前 = +z）、相手を前 2 の所に置く。相手は外から入力をもらう（何もしない）</summary>
        [SetUp]
        public void SetUp()
        {
            sim = new Sim(1, CharaId.Ken, CharaId.Ken, 7u, false);
            for (int i = 0; i < 600 && sim.RoundTimer > 0f; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            Assert.LessOrEqual(sim.RoundTimer, 0f);
            Place(sim, new Vec3(0f, 0f, 2f));
            log.Clear();
        }

        private static void Place(Sim s, Vec3 other)
        {
            Fighter p = s.P1, o = s.P2;
            p.Pos = new Vec3(0f, 0f, 0f);
            o.Pos = other;
            p.Vel = Vec3.Zero;
            o.Vel = Vec3.Zero;
            p.Yaw = 0f;
            o.Yaw = M.PI;
            p.Inv = o.Inv = 0f;
            p.Stun = o.Stun = 0f;
            p.AtkCd = o.AtkCd = 0f;
            p.OnGround = o.OnGround = true;
        }

        private void Step(FrameInput a, FrameInput b)
        {
            sim.Step(a, b);
            log.AddRange(sim.Events);
        }

        private void Step(FrameInput a)
        {
            Step(a, FrameInput.Idle);
        }

        private void Steps(int n, FrameInput a)
        {
            for (int i = 0; i < n; i++) Step(a);
        }

        private static FrameInput Try()
        {
            FrameInput f = new FrameInput();
            f.GrabStance = true;
            f.GrabTry = true;
            return f;
        }

        private static FrameInput Stick(float mx, float mz)
        {
            FrameInput f = new FrameInput();
            f.Mx = mx;
            f.Mz = mz;
            return f;
        }

        private static FrameInput Tap()
        {
            FrameInput f = new FrameInput();
            f.Attack = true;
            return f;
        }

        private int Count(SimEventType t)
        {
            int n = 0;
            foreach (SimEvent e in log) if (e.Type == t) n++;
            return n;
        }

        private SimEvent First(SimEventType t)
        {
            foreach (SimEvent e in log) if (e.Type == t) return e;
            Assert.Fail("できごと " + t + " がない");
            return default(SimEvent);
        }

        /// <summary>つかんで、ヒットストップが終わるまで進める</summary>
        private void GrabAndSettle()
        {
            Step(Try());
            Assert.IsTrue(sim.P1.Holding, "つかめた");
            Assert.IsTrue(sim.P2.Held);
            Steps(Rules.GRAB_HITSTOP_FRAMES, FrameInput.Idle);
            Assert.LessOrEqual(sim.HitStop, 0f);
        }

        // ---------------- 当たる・外れる ----------------

        [Test]
        public void Grab_Hits_Instantly_WithHitStop()
        {
            Step(Try());
            SimEvent e = First(SimEventType.GrabHit);
            Assert.AreEqual(0, e.Who);
            Assert.AreEqual(1, e.Other);
            Assert.IsTrue(sim.P1.Holding);
            Assert.IsTrue(sim.P2.Held);
            Assert.AreEqual(1f, sim.P1.HoldFrac, 1e-4f);
            Assert.AreEqual(1f, sim.P2.HoldFrac, 1e-4f);
            Assert.AreEqual(Rules.GRAB_HOLD_DIST, sim.P2.Pos.z, 1e-4f, "自分の前に置く");
            // ヒットストップ：ちょうど GRAB_HITSTOP_FRAMES 回止まる
            Vec3 p2 = sim.P2.Pos;
            float left = sim.P1.HoldLeft;
            for (int i = 0; i < Rules.GRAB_HITSTOP_FRAMES; i++)
            {
                Assert.Greater(sim.HitStop, 0f, "止まっている " + i);
                Step(FrameInput.Idle);
            }
            Assert.LessOrEqual(sim.HitStop, 0f);
            Assert.AreEqual(left, sim.P1.HoldLeft, "ヒットストップの間は減らない");
            Step(FrameInput.Idle);
            Assert.Less(sim.P1.HoldLeft, left, "ここから減る");
            Assert.AreEqual(p2.z, sim.P2.Pos.z, 1e-4f, "持たれている側は動かない");
        }

        [Test]
        public void Grab_GoesThroughShield()
        {
            sim.P2.Shield = Rules.SHIELD_TIME;
            Step(Try());
            Assert.AreEqual(1, Count(SimEventType.GrabHit));
            Assert.AreEqual(0, Count(SimEventType.Blocked));
            Assert.AreEqual(0f, sim.P2.Shield, "シールドは消える");
        }

        [Test]
        public void Grab_GoesThroughCharging_AndCancelsIt()
        {
            FrameInput ch = new FrameInput();
            ch.Charge = true;
            Step(FrameInput.Idle, ch);
            Assert.IsTrue(sim.P2.Charging);
            Step(Try(), ch);
            Assert.AreEqual(1, Count(SimEventType.GrabHit));
            Assert.IsFalse(sim.P2.Charging);
            Steps(Rules.GRAB_HITSTOP_FRAMES + 5, FrameInput.Idle);
            Assert.IsFalse(sim.P2.Charging, "持たれている間はためられない");
        }

        [Test]
        public void Grab_GoesThroughSmashCharge_AndCancelsIt()
        {
            FrameInput s = new FrameInput();
            s.Move = GroundMove.SmashSide;
            s.SmashHold = true;
            sim.P2.Pos = new Vec3(0f, 0f, 2f);
            Step(FrameInput.Idle, s);
            Assert.AreEqual(GroundMove.SmashSide, sim.P2.SmashMove);
            Step(Try());
            Assert.AreEqual(1, Count(SimEventType.GrabHit));
            Assert.AreEqual(GroundMove.None, sim.P2.SmashMove);
            Assert.AreEqual(1, Count(SimEventType.SmashCancel));
        }

        [Test]
        public void Grab_MissesDash()
        {
            sim.P2.DashT = 0.1f;
            Step(Try());
            Assert.AreEqual(0, Count(SimEventType.GrabHit));
            SimEvent e = First(SimEventType.GrabMiss);
            Assert.AreEqual(BlockReason.Dash, e.Reason);
            Assert.IsFalse(sim.P1.Holding);
        }

        [Test]
        public void Grab_MissesAirborne()
        {
            sim.P2.Pos = new Vec3(0f, 0.5f, 2f);
            sim.P2.OnGround = false;
            Step(Try());
            Assert.AreEqual(BlockReason.Airborne, First(SimEventType.GrabMiss).Reason);
            Assert.IsFalse(sim.P1.Holding);
        }

        [Test]
        public void Grab_MissesInvincible()
        {
            sim.P2.Inv = 0.5f;
            Step(Try());
            Assert.AreEqual(BlockReason.Invincible, First(SimEventType.GrabMiss).Reason);
        }

        [Test]
        public void Grab_OutOfRange_Misses_WithBigLag()
        {
            Place(sim, new Vec3(0f, 0f, Rules.GRAB_REACH + 0.1f));
            Step(Try());
            SimEvent e = First(SimEventType.GrabMiss);
            Assert.AreEqual(BlockReason.OutOfReach, e.Reason);
            Assert.AreEqual(Rules.GRAB_MISS_LAG, sim.P1.Lag, 1e-4f, "外したら大きなすき");
            // すきの間は攻撃も歩きもできない
            Steps(10, Tap());
            Assert.AreEqual(0, Count(SimEventType.Swing));
            int n = (int)(Rules.GRAB_MISS_LAG / Rules.STEP_DT);
            Steps(n, FrameInput.Idle);
            Assert.AreEqual(0f, sim.P1.Lag);
        }

        [Test]
        public void Grab_Behind_Misses()
        {
            Place(sim, new Vec3(0f, 0f, -2f));
            Step(Try());
            Assert.AreEqual(BlockReason.OutOfReach, First(SimEventType.GrabMiss).Reason);
            Assert.AreEqual(Rules.GRAB_MISS_LAG, sim.P1.Lag, 1e-4f);
        }

        [Test]
        public void Grab_ReachIsShorterThanSlash()
        {
            Assert.Less(Rules.GRAB_REACH, Rules.SLASH_REACH);
            Place(sim, new Vec3(0f, 0f, Rules.GRAB_REACH - 0.1f));
            Step(Try());
            Assert.AreEqual(1, Count(SimEventType.GrabHit));
        }

        [Test]
        public void Grab_WhileBusy_IsRemembered_ThenDropped()
        {
            sim.P1.Lag = 0.05f;
            Step(Try());
            Assert.AreEqual(0, Count(SimEventType.GrabHit));
            Steps(4, FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GrabHit), "すきが終わったら出る");

            SetUp();
            sim.P1.Lag = 1f;
            Step(Try());
            Steps(20, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GrabHit));
            Assert.AreEqual(1, Count(SimEventType.GrabDropped));
        }

        // ---------------- 構え・取り消し ----------------

        [Test]
        public void Cancel_ShortLag()
        {
            FrameInput st = new FrameInput();
            st.GrabStance = true;
            Step(st);
            Assert.IsTrue(sim.P1.GrabStance);
            Assert.AreEqual(1f, First(SimEventType.GrabStance).Value);
            FrameInput c = new FrameInput();
            c.GrabCancel = true;
            Step(c);
            Assert.IsFalse(sim.P1.GrabStance);
            Assert.AreEqual(1, Count(SimEventType.GrabCancel));
            Assert.AreEqual(Rules.GRAB_CANCEL_LAG, sim.P1.Lag, 1e-4f);
            Assert.Less(Rules.GRAB_CANCEL_LAG, Rules.GRAB_MISS_LAG);
        }

        [Test]
        public void Stance_SlowsWalking_AndBlocksAttacks()
        {
            Place(sim, new Vec3(8f, 0f, 8f)); // 遠くに置く
            FrameInput w = Stick(1f, 0f);
            Steps(60, w);
            float normal = M.Hypot(sim.P1.Vel.x, sim.P1.Vel.z);

            SetUp();
            Place(sim, new Vec3(8f, 0f, 8f));
            FrameInput sw = Stick(1f, 0f);
            sw.GrabStance = true;
            Steps(60, sw);
            float slow = M.Hypot(sim.P1.Vel.x, sim.P1.Vel.z);
            Assert.AreEqual(normal * Rules.GRAB_STANCE_SPEED_MUL, slow, 0.05f, "構えの間は遅い");
            Assert.IsTrue(sim.P1.GrabStance);

            sw.Attack = true;
            sw.Charge = true;
            Steps(5, sw);
            Assert.AreEqual(0, Count(SimEventType.Swing), "構えの間は攻撃が出ない");
            Assert.IsFalse(sim.P1.Charging, "構えの間はためない");
        }

        // ---------------- 投げ ----------------

        [Test]
        public void StickHeldAtGrab_DoesNotThrow()
        {
            FrameInput t = Try();
            t.Mz = 1f;
            Step(t);
            Assert.IsTrue(sim.P1.Holding);
            Assert.IsFalse(sim.P1.GrabStickArmed);
            Steps(30, Stick(0f, 1f));
            Assert.AreEqual(0, Count(SimEventType.Throw), "つかんだときに倒していた向きでは投げない");
            Assert.IsTrue(sim.P1.Holding);
            Assert.AreEqual(-1f, sim.P1.GrabRecenterTime);
        }

        [Test]
        public void Recenter_ThenTilt_Throws()
        {
            FrameInput t = Try();
            t.Mz = 1f;
            Step(t);
            Steps(Rules.GRAB_HITSTOP_FRAMES + 3, Stick(0f, 1f));
            Step(FrameInput.Idle); // 指を離した（入力 0）＝まん中
            Assert.IsTrue(sim.P1.GrabStickArmed);
            float rc = sim.P1.GrabRecenterTime;
            Assert.AreEqual((Rules.GRAB_HITSTOP_FRAMES + 4) * Rules.STEP_DT, rc, 1e-4f, "まん中に戻すまでの秒（本当の時間）");
            Steps(2, FrameInput.Idle);
            Step(Stick(0f, 1f));
            SimEvent e = First(SimEventType.Throw);
            Assert.AreEqual(ThrowDir.Forward, e.Throw);
            Assert.AreEqual(0, e.Who);
            Assert.AreEqual((Rules.GRAB_HITSTOP_FRAMES + 7) * Rules.STEP_DT, e.Value, 1e-4f, "つかんでから投げるまで");
            Assert.AreEqual(e.Value, sim.P1.GrabThrowTime, 1e-6f);
            Assert.AreEqual(ThrowDir.Forward, sim.P1.LastThrow);
            Assert.AreEqual(GrabEndReason.Thrown, sim.P1.LastGrabEnd);
            Assert.IsFalse(sim.P1.Holding);
            Assert.IsFalse(sim.P2.Held);
            Assert.AreEqual(0, Count(SimEventType.GrabBreak), "投げのときは GrabBreak を出さない");
            Assert.AreEqual(Rules.Throw(ThrowDir.Forward).Dmg, sim.P2.MaxHp - sim.P2.Hp, 1e-4f);
        }

        [Test]
        public void SmallTilt_DoesNotThrow()
        {
            GrabAndSettle();
            Steps(10, Stick(0f, Rules.GRAB_THROW_STICK - 0.1f));
            Assert.AreEqual(0, Count(SimEventType.Throw));
        }

        /// <summary>自分は +z を向いている。スティックの世界の向き → 投げの向き</summary>
        [TestCase(0f, 1f, ThrowDir.Forward)]
        [TestCase(0f, -1f, ThrowDir.Back)]
        [TestCase(-1f, 0f, ThrowDir.Left)]
        [TestCase(1f, 0f, ThrowDir.Right)]
        public void Throw_FourDirections(float mx, float mz, ThrowDir want)
        {
            GrabAndSettle();
            Vec3 me0 = sim.P1.Pos;
            Vec3 him0 = sim.P2.Pos;
            Step(Stick(mx, mz));
            Assert.AreEqual(want, First(SimEventType.Throw).Throw);
            Assert.IsTrue(sim.P2.Thrown);
            Assert.IsFalse(sim.P2.OnGround, "浮く");
            Vec3 v = sim.P2.Vel;
            switch (want)
            {
                case ThrowDir.Forward:
                    Assert.Greater(v.z, 5f, "前（向いている方）へ押す");
                    Assert.AreEqual(0f, v.x, 1e-3f);
                    break;
                case ThrowDir.Back:
                    Assert.AreEqual(him0.z, sim.P1.Pos.z, 1e-4f, "位置が入れかわる");
                    Assert.AreEqual(me0.z, sim.P2.Pos.z, 0.5f, "（相手はこの回にもう少し飛んでいる）");
                    Assert.Less(sim.P2.Pos.z, sim.P1.Pos.z, "相手は自分の後ろ側");
                    Assert.Less(v.z, -5f, "後ろへ飛ぶ");
                    break;
                case ThrowDir.Left:
                    Assert.Less(v.x, -5f, "左へ");
                    Assert.AreEqual(0f, v.z, 1e-3f);
                    break;
                case ThrowDir.Right:
                    Assert.Greater(v.x, 5f, "右へ");
                    Assert.AreEqual(0f, v.z, 1e-3f);
                    break;
            }
        }

        [Test]
        public void Throw_IsRelativeToFacing()
        {
            // 自分が +x を向いているとき、スティック +z（世界の奥）は左
            Place(sim, new Vec3(2f, 0f, 0f));
            sim.P1.Yaw = M.PI / 2f;
            GrabAndSettle();
            Step(Stick(0f, 1f));
            Assert.AreEqual(ThrowDir.Left, First(SimEventType.Throw).Throw);
            Assert.Greater(sim.P2.Vel.z, 5f);
        }

        [Test]
        public void ThrowLand_FiresOnce()
        {
            GrabAndSettle();
            Step(Stick(0f, 1f));
            Assert.AreEqual(0, Count(SimEventType.ThrowLand));
            Steps(120, FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.ThrowLand));
            SimEvent e = First(SimEventType.ThrowLand);
            Assert.AreEqual(1, e.Who);
            Assert.AreEqual(0, e.Other);
            Assert.AreEqual(ThrowDir.Forward, e.Throw);
            Assert.IsFalse(sim.P2.Thrown);
            Assert.IsTrue(sim.P2.OnGround);
        }

        // ---------------- つかみ攻撃 ----------------

        [Test]
        public void GrabAttack_Interval()
        {
            // 0.1 秒あけて2回 → 1回だけ
            GrabAndSettle();
            float hp0 = sim.P2.Hp;
            Step(Tap());
            Steps(5, FrameInput.Idle);
            Step(Tap());
            Assert.AreEqual(1, Count(SimEventType.GrabAttack));
            Assert.AreEqual(1, sim.P1.GrabAttacks);
            Assert.AreEqual(Rules.GRAB_ATTACK_DMG, hp0 - sim.P2.Hp, 1e-4f);

            // GRAB_ATTACK_INTERVAL あけて2回 → 2回
            SetUp();
            GrabAndSettle();
            Step(Tap());
            Steps((int)(Rules.GRAB_ATTACK_INTERVAL / Rules.STEP_DT + 0.5f) - 1, FrameInput.Idle);
            Step(Tap());
            Assert.AreEqual(2, Count(SimEventType.GrabAttack));
            Assert.AreEqual(2, sim.P1.GrabAttacks);
            Assert.AreEqual(2f, First(SimEventType.GrabAttack).Value + 1f, "1回目の Value は 1");
        }

        [Test]
        public void GrabAttack_PadJab_AlsoCounts()
        {
            GrabAndSettle();
            FrameInput j = new FrameInput();
            j.Move = GroundMove.Jab;
            Step(j);
            Assert.AreEqual(1, Count(SimEventType.GrabAttack));
            Assert.AreEqual(0, Count(SimEventType.Swing), "斬りは出ない");
        }

        [Test]
        public void GrabAttack_DoesNotExtendHold()
        {
            int Run(bool attack)
            {
                SetUp();
                Step(Try());
                for (int i = 1; i < 200; i++)
                {
                    Step(attack && i % 12 == 6 ? Tap() : FrameInput.Idle);
                    if (!sim.P1.Holding) return i;
                }
                return -1;
            }
            int plain = Run(false);
            int withAtk = Run(true);
            Assert.Greater(plain, 0);
            Assert.AreEqual(plain, withAtk, 1, "つかみ攻撃をしても、終わる回は同じ");
            Assert.Greater(sim.P1.GrabAttacks, 2);
        }

        [Test]
        public void GrabAttack_HasSmallHitStop()
        {
            GrabAndSettle();
            Step(Tap());
            Assert.AreEqual(Rules.HitStopFrames(Rules.GRAB_ATTACK_HITSTOP_FRAMES), sim.HitStop, 1e-5f);
            Assert.Less(sim.HitStop, Rules.HitStopFrames(Rules.GRAB_HITSTOP_FRAMES));
        }

        // ---------------- 時間切れ・ふりほどき ----------------

        [Test]
        public void Timeout_BreaksAtHoldMax()
        {
            GrabAndSettle();
            int n = 0;
            while (sim.P1.Holding && n < 200)
            {
                Step(FrameInput.Idle);
                n++;
            }
            int want = (int)(Rules.GRAB_HOLD_MAX / Rules.STEP_DT + 0.5f);
            Assert.AreEqual(want, n, 1, "GRAB_HOLD_MAX 秒で終わる");
            SimEvent e = First(SimEventType.GrabBreak);
            Assert.AreEqual(GrabEndReason.Timeout, e.GrabEnd);
            Assert.AreEqual(0, e.Who);
            Assert.AreEqual(1, e.Other);
            Assert.AreEqual(GrabEndReason.Timeout, sim.P1.LastGrabEnd);
            Assert.Greater(sim.P1.GrabHoldTime, Rules.GRAB_HOLD_MAX);
            Assert.IsFalse(sim.P2.Held);
            Assert.AreEqual(Rules.GRAB_BREAK_LAG, sim.P1.Lag, 1e-4f, "持っていた側にすき");
            Assert.Greater(sim.P2.Vel.z, 0f, "少し離れる");
            Assert.AreEqual(0f, sim.P2.HoldFrac);
        }

        [Test]
        public void HoldFrac_GoesDown()
        {
            GrabAndSettle();
            Steps((int)(Rules.GRAB_HOLD_MAX / 2f / Rules.STEP_DT + 0.5f), FrameInput.Idle);
            Assert.AreEqual(0.5f, sim.P1.HoldFrac, 0.03f);
            Assert.AreEqual(sim.P1.HoldFrac, sim.P2.HoldFrac, 1e-6f, "両方に同じ値");
        }

        [Test]
        public void HumanMash_BreaksEarlier()
        {
            Step(Try());
            int n = 0;
            while (sim.P1.Holding && n < 200)
            {
                // 相手（人）がスティックを左右にガチャガチャ動かす
                Step(FrameInput.Idle, Stick(n % 2 == 0 ? 1f : -1f, 0f));
                n++;
            }
            int full = Rules.GRAB_HITSTOP_FRAMES + (int)(Rules.GRAB_HOLD_MAX / Rules.STEP_DT);
            Assert.Less(n, full / 2, "ずっと早くふりほどける");
            Assert.Greater(Count(SimEventType.EscapeInput), 3);
            Assert.AreEqual(GrabEndReason.Escaped, First(SimEventType.GrabBreak).GrabEnd);
            Assert.Greater(sim.P2.EscapeInputs, 3);
            SimEvent esc = First(SimEventType.EscapeInput);
            Assert.AreEqual(1, esc.Who);
            Assert.AreEqual(0, esc.Other);
        }

        [Test]
        public void HumanMash_StickHeldAtGrab_IsNotCounted()
        {
            FrameInput r = Stick(1f, 0f);
            Step(Try(), r);
            for (int i = 0; i < 20; i++) Step(FrameInput.Idle, r); // つかまれる前から倒したまま
            Assert.AreEqual(0, Count(SimEventType.EscapeInput));
        }

        [Test]
        public void HumanTapMash_Counts()
        {
            GrabAndSettle();
            float left = sim.P1.HoldLeft;
            Step(FrameInput.Idle, Tap());
            Assert.AreEqual(1, Count(SimEventType.EscapeInput));
            Assert.AreEqual(left - Rules.STEP_DT - Rules.GRAB_ESCAPE_STEP, sim.P1.HoldLeft, 1e-4f);
        }

        [Test]
        public void Cpu_EscapesAtFixedRate()
        {
            Sim s = new Sim(1, CharaId.Ken, 5u); // 相手は CPU
            for (int i = 0; i < 600 && s.RoundTimer > 0f; i++) s.Step(FrameInput.Idle);
            Place(s, new Vec3(0f, 0f, 2f));
            s.P2.DashT = 0f;
            s.P2.Ai.T = 10f; // この回は考えない
            s.Bullets.Clear(); // 前に撃った弾が自分に当たると、つかみが終わる（Interrupted）
            s.Bolts.Clear();
            s.Step(Try());
            Assert.IsTrue(s.P1.Holding);
            int n = 0;
            while (s.P1.Holding && n < 200)
            {
                s.Step(FrameInput.Idle);
                n++;
                foreach (SimEvent e in s.Events)
                {
                    Assert.AreNotEqual(SimEventType.Cast, e.Type, "つかまれた CPU は技を出さない");
                    Assert.AreNotEqual(SimEventType.EscapeInput, e.Type);
                }
            }
            int want = Rules.GRAB_HITSTOP_FRAMES + (int)(Rules.GRAB_HOLD_MAX / Rules.GRAB_CPU_ESCAPE_MUL / Rules.STEP_DT + 0.5f);
            Assert.AreEqual(want, n, 1, "一定の速さでふりほどく");
            Assert.AreEqual(GrabEndReason.Escaped, s.P1.LastGrabEnd);
        }

        [Test]
        public void PracticeDummy_EscapesAtFixedRate_AndHpFloorHolds()
        {
            Sim s = new Sim(1, CharaId.Ken, 3u);
            s.StartPractice(new PracticeConfig());
            int k = (int)System.Math.Ceiling((Rules.ROUND_INTRO_TIME + 1.3f) / Rules.STEP_DT);
            for (int i = 0; i < k; i++) s.Step(FrameInput.Idle);
            Place(s, new Vec3(0f, 0f, 2f));
            s.Step(Try());
            Assert.IsTrue(s.P1.Holding);
            s.P2.Hp = Rules.PRACTICE_MIN_HP + 1f; // つかんだ回のあとに減らす（しばらく当たっていないと満タンに戻るため）
            int n = 0;
            bool tap = true;
            while (s.P1.Holding && n < 200)
            {
                s.Step(tap ? Tap() : FrameInput.Idle);
                tap = !tap;
                n++;
            }
            int want = Rules.GRAB_HITSTOP_FRAMES + (int)(Rules.GRAB_HOLD_MAX / Rules.GRAB_CPU_ESCAPE_MUL / Rules.STEP_DT + 0.5f);
            Assert.Greater(s.P1.GrabAttacks, 1);
            Assert.AreEqual(GrabEndReason.Escaped, s.P1.LastGrabEnd);
            Assert.LessOrEqual(n, want + s.P1.GrabAttacks * Rules.GRAB_ATTACK_HITSTOP_FRAMES + 1);
            Assert.AreEqual(Rules.PRACTICE_MIN_HP, s.P2.Hp, "練習では体力 1 で止まる");
            Assert.IsFalse(s.P2.Ko);

            // 投げでも止まる（最後のつかみ攻撃のヒットストップが残っていれば、終わるまで待つ）
            for (int i = 0; i < 30 && s.HitStop > 0f; i++) s.Step(FrameInput.Idle);
            Place(s, new Vec3(0f, 0f, 2f));
            s.P1.Lag = 0f;
            s.Step(Try());
            Assert.IsTrue(s.P1.Holding);
            for (int i = 0; i < Rules.GRAB_HITSTOP_FRAMES; i++) s.Step(FrameInput.Idle);
            s.Step(Stick(0f, 1f));
            Assert.AreEqual(ThrowDir.Forward, s.P1.LastThrow);
            Assert.AreEqual(Rules.PRACTICE_MIN_HP, s.P2.Hp);
            Assert.IsFalse(s.P2.Ko);
        }

        [Test]
        public void PracticeShieldDummy_CanBeGrabbedAndHit()
        {
            Sim s = new Sim(1, CharaId.Ken, 3u);
            PracticeConfig c = new PracticeConfig();
            c.Dummy = DummyMode.Shield;
            s.StartPractice(c);
            int k = (int)System.Math.Ceiling((Rules.ROUND_INTRO_TIME + 1.3f) / Rules.STEP_DT);
            for (int i = 0; i < k; i++) s.Step(FrameInput.Idle);
            Place(s, new Vec3(0f, 0f, 2f));
            Assert.Greater(s.P2.Shield, 0f);
            s.Step(Try());
            Assert.IsTrue(s.P1.Holding);
            for (int i = 0; i < Rules.GRAB_HITSTOP_FRAMES; i++) s.Step(FrameInput.Idle);
            float hp = s.P2.Hp;
            s.Step(Tap());
            Assert.AreEqual(Rules.GRAB_ATTACK_DMG, hp - s.P2.Hp, 1e-4f, "つかみ攻撃はシールドに止められない");
        }

        // ---------------- KO ----------------

        [Test]
        public void Ko_ByGrabAttack_EndsHoldCleanly()
        {
            GrabAndSettle();
            sim.P2.Hp = 1f;
            Step(Tap());
            Assert.IsTrue(sim.P2.Ko);
            Assert.IsTrue(sim.RoundOver);
            Assert.IsFalse(sim.P1.Holding);
            Assert.IsFalse(sim.P2.Held);
            Assert.AreEqual(GrabEndReason.Ko, First(SimEventType.GrabBreak).GrabEnd);
            Assert.AreEqual(1, sim.Score[0]);
            // 次のラウンドまで進めても変なことにならない
            for (int i = 0; i < 600 && sim.RoundNo < 2; i++) Step(FrameInput.Idle);
            Assert.AreEqual(2, sim.RoundNo);
            Assert.IsFalse(sim.P1.InGrab);
            Assert.IsFalse(sim.P2.InGrab);
        }

        [Test]
        public void Ko_ByThrow_EndsCleanly()
        {
            GrabAndSettle();
            sim.P2.Hp = 1f;
            Step(Stick(0f, -1f));
            Assert.IsTrue(sim.P2.Ko);
            Assert.IsFalse(sim.P2.Thrown, "KO なら ThrowLand は出さない");
            Assert.AreEqual(ThrowDir.Back, sim.P1.LastThrow);
            Steps(200, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.ThrowLand));
            Assert.AreEqual(2, sim.RoundNo);
        }

        // ---------------- 同じ入力なら同じ結果・新しい入力を使わないとき ----------------

        [Test]
        public void SameInputs_SameHash()
        {
            ulong Run()
            {
                Sim s = new Sim(1, CharaId.Ken, CharaId.Ken, 11u, false);
                for (int i = 0; i < 600 && s.RoundTimer > 0f; i++) s.Step(FrameInput.Idle, FrameInput.Idle);
                for (int i = 0; i < 400; i++)
                {
                    FrameInput a = new FrameInput();
                    a.Mx = (i / 30) % 2 == 0 ? 1f : -0.2f;
                    a.Mz = 1f;
                    a.GrabStance = i % 60 < 20;
                    a.GrabTry = i % 60 == 19;
                    a.Attack = i % 7 == 0;
                    FrameInput b = Stick(i % 3 == 0 ? 1f : -1f, 0f);
                    s.Step(a, b);
                }
                return s.StateHash();
            }
            Assert.AreEqual(Run(), Run());
        }

        [Test]
        public void NewInputsUnused_GrabStateStaysInitial()
        {
            Sim s = new Sim(1, CharaId.Ken, 3u);
            FrameInput f = new FrameInput();
            for (int i = 0; i < 900; i++)
            {
                f.Mx = (i / 40) % 2 == 0 ? 1f : -1f;
                f.Attack = i % 23 == 0;
                f.Dash = i % 97 == 0;
                s.Step(f);
                foreach (SimEvent e in s.Events) Assert.Less((int)e.Type, (int)SimEventType.GrabStance, "つかみのできごとは出ない");
                for (int k = 0; k < 2; k++)
                {
                    Fighter x = s.Fighters[k];
                    Assert.IsFalse(x.GrabStance || x.Holding || x.Held || x.Thrown);
                    Assert.AreEqual(0f, x.HoldLeft);
                    Assert.AreEqual(0f, x.GrabBufT);
                }
            }
        }
    }
}
