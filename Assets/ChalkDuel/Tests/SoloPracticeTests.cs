using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// 練習の「相手：なし」（ひとりの闘技場。オーナーの指示 2026-12-03。docs/thumb-pad-design.md の練習モードの節）のテスト。
    /// 相手なしのとき：技を出しても相手にダメージが入らない／つかみは必ず外れる／試合が終わらない／「立つ」に切りかえると当たる。
    /// </summary>
    public class SoloPracticeTests
    {
        private Sim sim;
        private PracticeConfig cfg;
        private readonly List<SimEvent> log = new List<SimEvent>();

        private void Make(DummyMode m)
        {
            sim = new Sim(1, CharaId.Ken, 3u);
            cfg = new PracticeConfig();
            cfg.Dummy = m;
            sim.StartPractice(cfg);
            Steps(Rules.ROUND_INTRO_TIME + 1.3f); // 「れんしゅう」の表示とはじめの無敵が終わるまで
            log.Clear();
        }

        /// <summary>自分を、相手の元の場所（床の印）の手前 dist に、印のほうを向けて置く</summary>
        private void FaceHome(float dist)
        {
            Vec3 h = Sim.PracticeHome;
            Fighter p = sim.P1;
            p.Pos = new Vec3(h.x - dist, 0f, h.z);
            p.Vel = Vec3.Zero;
            p.Yaw = M.Atan2(h.x - p.Pos.x, h.z - p.Pos.z);
            p.OnGround = true;
            p.Stun = p.Lag = p.AtkCd = p.Inv = 0f;
        }

        private void Step(FrameInput a)
        {
            sim.Step(a);
            log.AddRange(sim.Events);
        }

        private void Steps(float sec)
        {
            int n = (int)System.Math.Ceiling(sec / Rules.STEP_DT);
            for (int i = 0; i < n; i++) Step(FrameInput.Idle);
        }

        private int Count(SimEventType t, int target)
        {
            int n = 0;
            foreach (SimEvent e in log) if (e.Type == t && e.Who == target) n++;
            return n;
        }

        private static FrameInput Attack()
        {
            FrameInput f = new FrameInput();
            f.Attack = true;
            return f;
        }

        private static FrameInput Move(GroundMove m)
        {
            FrameInput f = new FrameInput();
            f.Move = m;
            return f;
        }

        private static FrameInput Grab()
        {
            FrameInput f = new FrameInput();
            f.GrabStance = true;
            f.GrabTry = true;
            return f;
        }

        /// <summary>弱・強・斬り・チョーク砲・いなずまを、印の目の前で順に出す</summary>
        private void SwingEverything()
        {
            FaceHome(1.2f);
            Step(Attack());
            Steps(0.8f);
            FaceHome(1.2f);
            Step(Move(GroundMove.Jab));
            Steps(0.8f);
            FaceHome(1.2f);
            Step(Move(GroundMove.TiltSide));
            Steps(0.8f);
            FaceHome(1.2f);
            Step(Move(GroundMove.TiltUp));
            Steps(0.8f);
            FaceHome(3f);
            sim.Cast(0, GestureType.Line);
            Steps(1.5f);
            FaceHome(3f);
            sim.Cast(0, GestureType.Zigzag);
            Steps(Rules.BOLT_DELAY + 0.5f);
        }

        [Test]
        public void NoFoe_MovesSwing_ButNothingIsHit()
        {
            Make(DummyMode.None);
            Assert.IsTrue(sim.FoeAbsent);
            Assert.IsTrue(sim.IsAbsent(sim.P2));
            Assert.IsFalse(sim.IsAbsent(sim.P1));
            SwingEverything();
            Assert.Greater(Count(SimEventType.Swing, 0) + Count(SimEventType.GroundMove, 0), 0, "技は出ている");
            Assert.AreEqual(0, Count(SimEventType.Hit, 1), "相手に当たっていない");
            Assert.AreEqual(0, Count(SimEventType.Blocked, 1), "止められた、も出さない（何もいない）");
            Assert.AreEqual(sim.P2.MaxHp, sim.P2.Hp);
            Assert.AreEqual(0f, Vec3.Distance(sim.P2.Pos, Sim.PracticeHome), 1e-4f, "相手は印の場所から動かない");
            Assert.IsFalse(sim.Damage(1, 0, 10f, false, Vec3.Zero, HitKind.Slash), "外から呼んでも入らない");
            Assert.IsFalse(sim.Damage(0, 1, 10f, false, Vec3.Zero, HitKind.Slash), "いない相手からも入らない");
        }

        [Test]
        public void Stand_SameMoves_DoHit()
        {
            // くらべるため：同じ動きを「立つ」でやると当たる
            Make(DummyMode.Stand);
            SwingEverything();
            Assert.Greater(Count(SimEventType.Hit, 1), 0);
        }

        [Test]
        public void NoFoe_GrabAlwaysMisses()
        {
            Make(DummyMode.None);
            FaceHome(1.2f);
            Step(Grab());
            Assert.IsFalse(sim.P1.Holding);
            Assert.IsFalse(sim.P2.Held);
            SimEvent miss = default(SimEvent);
            bool found = false;
            foreach (SimEvent e in log)
                if (e.Type == SimEventType.GrabMiss)
                {
                    miss = e;
                    found = true;
                }
            Assert.IsTrue(found, "外した、が出る");
            Assert.AreEqual(BlockReason.NoTarget, miss.Reason);
            Assert.AreEqual(0, Count(SimEventType.GrabHit, 0));
            Assert.Greater(sim.P1.Lag, 0f, "外したすきは今までどおり");
        }

        [Test]
        public void NoFoe_MatchNeverEnds()
        {
            Make(DummyMode.None);
            for (int i = 0; i < 40; i++)
            {
                FaceHome(1.2f);
                Step(Attack());
                Steps(1.5f);
            }
            Assert.IsFalse(sim.RoundOver);
            Assert.IsFalse(sim.MatchOver);
            Assert.IsFalse(sim.P1.Ko);
            Assert.IsFalse(sim.P2.Ko);
            Assert.AreEqual(0, sim.Score[0] + sim.Score[1]);
        }

        [Test]
        public void NoFoe_CanWalkOntoTheMark()
        {
            // 体がないので押し返されない
            Make(DummyMode.None);
            Vec3 h = Sim.PracticeHome;
            sim.P1.Pos = new Vec3(h.x - 0.1f, 0f, h.z);
            sim.P1.Vel = Vec3.Zero;
            Steps(0.3f);
            Assert.Less(Vec3.DistXZ(sim.P1.Pos, h), 0.2f);
        }

        [Test]
        public void SwitchToStand_FoeAppearsAtMark_AndGetsHit()
        {
            Make(DummyMode.None);
            cfg.Dummy = DummyMode.Stand;
            Assert.IsFalse(sim.IsAbsent(sim.P2));
            Assert.AreEqual(0f, Vec3.Distance(sim.P2.Pos, Sim.PracticeHome), 1e-4f, "印の場所に出る");
            FaceHome(1.2f);
            Step(Attack());
            Steps(0.3f);
            Assert.Greater(Count(SimEventType.Hit, 1), 0, "当たるようになる");
            Assert.Less(sim.P2.Hp, sim.P2.MaxHp);

            Steps(3f);
            FaceHome(1.2f);
            sim.P2.Pos = Sim.PracticeHome;
            sim.P2.Stun = sim.P2.Lag = 0f;
            sim.P2.OnGround = true;
            log.Clear();
            Step(Grab());
            Assert.IsTrue(sim.P1.Holding, "つかみも当たる");
        }

        [Test]
        public void SwitchToNone_WhileHolding_LetsGo_AndFoeGoesBackToMark()
        {
            Make(DummyMode.Stand);
            FaceHome(1.2f);
            Step(Grab());
            Assert.IsTrue(sim.P1.Holding);
            cfg.Dummy = DummyMode.None;
            Steps(0.2f);
            Assert.IsFalse(sim.P1.Holding);
            Assert.IsFalse(sim.P2.Held);
            Assert.AreEqual(0f, Vec3.Distance(sim.P2.Pos, Sim.PracticeHome), 1e-4f);
            Assert.AreEqual(sim.P2.MaxHp, sim.P2.Hp);
        }

        [Test]
        public void NormalMatch_HasNoAbsentFoe()
        {
            sim = new Sim(1, CharaId.Ken, 3u);
            Assert.IsFalse(sim.FoeAbsent);
            Assert.IsFalse(sim.IsAbsent(sim.P2));
        }
    }
}
