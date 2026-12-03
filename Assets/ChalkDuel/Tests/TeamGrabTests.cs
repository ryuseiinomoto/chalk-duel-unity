using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// 2対2 のつかみ（Combat/Sim.Grab.cs と Sim/Sim.cs・Sim.Fighter.cs。JS にない）のテスト。
    /// 自分（0）が相手チームの 2 人目（3）をつかむ。味方（2）と相手の 1 人目（1）は CPU。
    /// 1対1 のつかみは GrabTests が見る。
    /// </summary>
    public class TeamGrabTests
    {
        private Sim sim;
        private readonly List<SimEvent> log = new List<SimEvent>();

        private Fighter Me { get { return sim.Fighters[0]; } }
        private Fighter Foe1 { get { return sim.Fighters[1]; } }
        private Fighter Ally { get { return sim.Fighters[2]; } }
        private Fighter Foe3 { get { return sim.Fighters[3]; } }

        /// <summary>
        /// 「ラウンド 1」を終えて、自分を (0,0,0)（前 = +z）、3 を前 2 の所に置く。1 と 2 は遠くに置く。
        /// CPU（1・2・3）は考える時間を長くして、その場で止まっているようにする
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            sim = new Sim(1, CharaId.Ken, 11u, 2);
            for (int i = 0; i < 600 && sim.RoundTimer > 0f; i++) sim.Step(FrameInput.Idle);
            Assert.LessOrEqual(sim.RoundTimer, 0f);
            Put(Me, new Vec3(0f, 0f, 0f), 0f);
            Put(Foe3, new Vec3(0f, 0f, 2f), M.PI);
            Put(Foe1, new Vec3(6f, 0f, -6f), M.PI);
            Put(Ally, new Vec3(-6f, 0f, -6f), 0f);
            sim.Bullets.Clear();
            sim.Bolts.Clear();
            log.Clear();
        }

        private static void Put(Fighter f, Vec3 pos, float yaw)
        {
            f.Pos = pos;
            f.Vel = Vec3.Zero;
            f.Yaw = yaw;
            f.Inv = 0f;
            f.Stun = 0f;
            f.AtkCd = 0f;
            f.DashT = 0f;
            f.Shield = 0f;
            f.OnGround = true;
            f.Ai.T = 100f; // この間は考え直さない
            f.Ai.Mx = 0f;
            f.Ai.Mz = 0f;
            f.Ai.ChargeT = 0f;
        }

        private void Step(FrameInput a)
        {
            sim.Step(a);
            log.AddRange(sim.Events);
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

        private SimEvent First(SimEventType t)
        {
            foreach (SimEvent e in log) if (e.Type == t) return e;
            Assert.Fail("できごと " + t + " がない");
            return default(SimEvent);
        }

        /// <summary>3 をつかんで、ヒットストップが終わるまで進める</summary>
        private void GrabFoe3AndSettle()
        {
            Step(Try());
            Assert.IsTrue(Me.Holding, "つかめた");
            Assert.IsTrue(Foe3.Held, "3 がつかまれた");
            Assert.AreEqual(3, First(SimEventType.GrabHit).Other);
            Steps(Rules.GRAB_HITSTOP_FRAMES, FrameInput.Idle);
            Assert.LessOrEqual(sim.HitStop, 0f);
        }

        /// <summary>3 が自分の前 GRAB_HOLD_DIST に置かれている</summary>
        private void AssertFoe3Pinned(string why)
        {
            float x = Me.Pos.x + M.Sin(Me.Yaw) * Rules.GRAB_HOLD_DIST;
            float z = Me.Pos.z + M.Cos(Me.Yaw) * Rules.GRAB_HOLD_DIST;
            Assert.AreEqual(x, Foe3.Pos.x, 1e-3f, why + "（x）");
            Assert.AreEqual(z, Foe3.Pos.z, 1e-3f, why + "（z）");
        }

        [Test]
        public void TeamGrab_HoldFoe3_DoesNotCrash()
        {
            // 直す前は、持っている間の時間を減らすところ（autoInput[3]）で配列の外を読んで落ちていた
            GrabFoe3AndSettle();
            float left = Me.HoldLeft;
            Steps(10, FrameInput.Idle);
            Assert.IsTrue(Me.Holding);
            Assert.IsTrue(Foe3.Held);
            Assert.Less(Me.HoldLeft, left, "持っていられる時間が減っていく");
            AssertFoe3Pinned("3 は自分の前");
        }

        [Test]
        public void TeamGrab_PartnerStays3_WhenOthersAreNearer()
        {
            GrabFoe3AndSettle();
            AssertFoe3Pinned("つかんだ直後");
            // 相手の 1 人目（1）を、3 より自分に近いところへ。味方（2）を、自分より 3 に近いところへ
            Put(Foe1, new Vec3(-0.8f, 0f, 0.6f), M.PI);
            Put(Ally, new Vec3(0.5f, 0f, 2.0f), 0f);
            Assert.Less(Vec3.DistXZ(Me.Pos, Foe1.Pos), Vec3.DistXZ(Me.Pos, Foe3.Pos), "1 のほうが自分に近い");
            Assert.Less(Vec3.DistXZ(Foe3.Pos, Ally.Pos), Vec3.DistXZ(Foe3.Pos, Me.Pos), "2 のほうが 3 に近い");
            Vec3 foe1Before = Foe1.Pos;
            Steps(5, FrameInput.Idle);
            Assert.IsTrue(Me.Holding, "つかみは続いている");
            Assert.IsTrue(Foe3.Held, "3 はつかまれたまま");
            Assert.IsFalse(Foe1.Held, "1 はつかまれていない");
            Assert.IsFalse(Ally.Holding, "味方は何も持っていない");
            Assert.AreEqual(0f, Foe1.HoldLeft, "1 に持たれている時間は入らない");
            AssertFoe3Pinned("3 は自分の前のまま");
            Assert.Greater(Vec3.DistXZ(Foe1.Pos, Foe3.Pos), 0.1f, "1 が 3 の場所へ動かされていない");
            Assert.Less(Vec3.DistXZ(Foe1.Pos, foe1Before), 0.6f, "1 は押し合いで少し動くだけ");
            foreach (SimEvent e in log) Assert.AreNotEqual(SimEventType.GrabBreak, e.Type, "つかみが勝手に終わらない");
        }

        [Test]
        public void TeamGrab_HeldCpu3_DoesNotThink()
        {
            // 3 の CPU は、つかまれている間は考えない（0・1 と同じ）。考えると Ai.T が新しい値に変わる
            Foe3.Ai.T = 0f;
            Foe3.Ki = Rules.KI_MAX;
            Step(Try());
            Assert.IsTrue(Foe3.Held);
            int n = 0;
            while (Me.Holding && n < 300)
            {
                Step(FrameInput.Idle);
                n++;
                if (!Me.Holding) break; // ふりほどいた回は、もう考えてよい
                Assert.AreEqual(0f, Foe3.Ai.T, "つかまれている間は考えない（" + n + " 回目）");
                foreach (SimEvent e in sim.Events)
                {
                    if (e.Who != 3) continue;
                    Assert.AreNotEqual(SimEventType.Cast, e.Type, "つかまれた 3 は技を出さない");
                    Assert.AreNotEqual(SimEventType.Shot, e.Type);
                    Assert.AreNotEqual(SimEventType.Swing, e.Type);
                    Assert.AreNotEqual(SimEventType.GroundMove, e.Type);
                    Assert.AreNotEqual(SimEventType.Jump, e.Type);
                    Assert.AreNotEqual(SimEventType.Dash, e.Type);
                    Assert.AreNotEqual(SimEventType.EscapeInput, e.Type, "CPU はガチャガチャしない（一定の速さでふりほどく）");
                }
            }
            Assert.IsFalse(Me.Holding, "時間が来たらふりほどく");
            Assert.Greater(n, 30, "すぐには終わらない");
            Assert.AreEqual(GrabEndReason.Escaped, Me.LastGrabEnd);
        }

        [Test]
        public void TeamGrab_Throw_HitsFoe3()
        {
            GrabFoe3AndSettle();
            float hp3 = Foe3.Hp, hp1 = Foe1.Hp;
            Step(Stick(0f, 1f));
            SimEvent t = First(SimEventType.Throw);
            Assert.AreEqual(0, t.Who);
            Assert.AreEqual(3, t.Other, "投げたのは 3");
            Assert.AreEqual(ThrowDir.Forward, t.Throw);
            Assert.IsFalse(Me.Holding);
            Assert.IsFalse(Foe3.Held);
            Assert.IsTrue(Foe3.Thrown, "3 が飛ぶ");
            Assert.Less(Foe3.Hp, hp3, "3 にダメージ");
            Assert.AreEqual(hp1, Foe1.Hp, "1 にはダメージなし");
            Assert.Greater(Foe3.Vel.z, 5f, "前へ押す");
        }

        [Test]
        public void TeamGrab_GrabAttack_HitsFoe3()
        {
            GrabFoe3AndSettle();
            float hp3 = Foe3.Hp, hp1 = Foe1.Hp;
            Step(Tap());
            SimEvent a = First(SimEventType.GrabAttack);
            Assert.AreEqual(0, a.Who);
            Assert.AreEqual(3, a.Other, "つかみ攻撃は 3 に");
            Assert.AreEqual(Rules.GRAB_ATTACK_DMG, hp3 - Foe3.Hp, 1e-4f);
            Assert.AreEqual(hp1, Foe1.Hp, "1 にはダメージなし");
            Assert.IsTrue(Me.Holding, "つかみ攻撃のあとも持っている");
        }

        [Test]
        public void TeamGrab_KoByGrabAttack_EndsHoldCleanly()
        {
            GrabFoe3AndSettle();
            Foe3.Hp = 1f;
            Step(Tap());
            Assert.IsTrue(Foe3.Ko, "3 が倒れた");
            Assert.IsFalse(Me.Holding);
            Assert.IsFalse(Foe3.Held);
            Assert.AreEqual(GrabEndReason.Ko, Me.LastGrabEnd);
            Assert.IsFalse(sim.RoundOver, "相手チームにまだ 1 が立っているので、ラウンドは続く");
            Steps(30, FrameInput.Idle); // 落ちない
            Assert.IsFalse(Me.Holding);
        }
    }
}
