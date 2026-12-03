using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// 練習モード（Sim.Practice.cs。JS にない）のテスト。ふつうの試合が変わらないことは JsParityTests が見る。
    /// </summary>
    public class PracticeTests
    {
        private Sim sim;

        private void Make(DummyMode m = DummyMode.Stand, bool keepKi = true)
        {
            sim = new Sim(1, CharaId.Ken, 3u);
            PracticeConfig c = new PracticeConfig();
            c.Dummy = m;
            c.KeepKi = keepKi;
            sim.StartPractice(c);
            Steps(Rules.ROUND_INTRO_TIME + 1.3f); // 「れんしゅう」の表示とはじめの無敵が終わるまで
        }

        private void Steps(float sec)
        {
            int n = (int)System.Math.Ceiling(sec / Rules.STEP_DT);
            for (int i = 0; i < n; i++) sim.Step(FrameInput.Idle);
        }

        [Test]
        public void NoKo_HpStopsAt1()
        {
            Make();
            Assert.IsTrue(sim.Damage(1, 0, 9999f, false, Vec3.Zero, HitKind.Slash));
            Assert.AreEqual(Rules.PRACTICE_MIN_HP, sim.P2.Hp);
            Assert.IsFalse(sim.P2.Ko);
            Assert.IsFalse(sim.RoundOver);
            Assert.AreEqual(0, sim.Score[0]);
            Steps(5f);
            Assert.IsFalse(sim.MatchOver);
        }

        [Test]
        public void Hp_ComesBack_AfterQuiet()
        {
            Make();
            sim.Damage(1, 0, 30f, false, Vec3.Zero, HitKind.Slash);
            float low = sim.P2.Hp;
            Assert.Less(low, sim.P2.MaxHp);
            Steps(Rules.PRACTICE_HEAL_WAIT - 0.2f);
            Assert.AreEqual(low, sim.P2.Hp, "まだ戻らない");
            Steps(0.3f);
            Assert.AreEqual(sim.P2.MaxHp, sim.P2.Hp, "少し当たらなければ満タン");
        }

        [Test]
        public void Dummy_DoesNotMoveOrAttack()
        {
            Make();
            Vec3 p0 = sim.P2.Pos;
            for (int i = 0; i < 600; i++)
            {
                sim.Step(FrameInput.Idle);
                foreach (SimEvent e in sim.Events)
                {
                    if (e.Who != 1) continue;
                    Assert.AreNotEqual(SimEventType.Swing, e.Type);
                    Assert.AreNotEqual(SimEventType.Shot, e.Type);
                    Assert.AreNotEqual(SimEventType.Cast, e.Type);
                    Assert.AreNotEqual(SimEventType.Dash, e.Type);
                }
            }
            Assert.AreEqual(p0.x, sim.P2.Pos.x, 1e-4f);
            Assert.AreEqual(p0.z, sim.P2.Pos.z, 1e-4f);
        }

        [Test]
        public void Dummy_ReturnsHome_AfterBeingKnockedAway()
        {
            Make();
            sim.P2.Pos = new Vec3(Rules.START_X - 6f, 0f, 3f);
            Steps(Rules.PRACTICE_RETURN_WAIT - 0.2f);
            Assert.Greater(Vec3.Distance(sim.P2.Pos, Sim.PracticeHome), 1f, "まだ戻らない");
            Steps(0.3f);
            Assert.AreEqual(0f, Vec3.Distance(sim.P2.Pos, Sim.PracticeHome), 1e-3f, "元の場所に立ち直る");
        }

        [Test]
        public void KeepKi_RefillsAfterUse()
        {
            Make();
            sim.P1.Ki = 10f;
            Steps(Rules.PRACTICE_KI_WAIT + 0.05f);
            Assert.AreEqual(Rules.KI_MAX, sim.P1.Ki);
        }

        [Test]
        public void NormalKi_DoesNotRefill()
        {
            Make(DummyMode.Stand, false);
            sim.P1.Ki = 10f;
            Steps(Rules.PRACTICE_KI_WAIT + 0.5f);
            Assert.Less(sim.P1.Ki, Rules.KI_MAX);
        }

        [Test]
        public void ShieldDummy_KeepsShield_AndBlocks()
        {
            Make(DummyMode.Shield);
            Steps(4f);
            Assert.Greater(sim.P2.Shield, 0f);
            float hp = sim.P2.Hp;
            Assert.IsFalse(sim.Damage(1, 0, 10f, false, Vec3.Zero, HitKind.Slash), "シールドで止まる");
            Assert.AreEqual(hp, sim.P2.Hp);
        }

        [Test]
        public void ChargeDummy_KeepsCharging()
        {
            Make(DummyMode.Charge);
            Steps(0.5f);
            Assert.IsTrue(sim.P2.Charging);
        }

        [Test]
        public void NormalMatch_StillKos()
        {
            sim = new Sim(1, CharaId.Ken, 3u);
            Steps(Rules.ROUND_INTRO_TIME + 1.3f);
            sim.Damage(1, 0, 9999f, false, Vec3.Zero, HitKind.Slash);
            Assert.IsTrue(sim.P2.Ko, "ふつうの試合は今のまま");
            Assert.IsNull(sim.Practice);
        }
    }
}
