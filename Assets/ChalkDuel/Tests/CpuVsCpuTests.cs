using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>自分も CPU にする（Sim.CpuP1）のテスト</summary>
    public class CpuVsCpuTests
    {
        /// <summary>試合が終わるまで進める。終わった Step の回数を返す（終わらなければ -1）</summary>
        private static long RunToEnd(Sim sim, int maxSteps)
        {
            for (int i = 0; i < maxSteps; i++)
            {
                sim.Step(FrameInput.Idle);
                if (sim.MatchOver) return sim.StepCount;
            }
            return -1;
        }

        [TestCase(0, 1u, CharaId.Ken)]
        [TestCase(1, 7u, CharaId.Ken)]
        [TestCase(2, 42u, CharaId.Ken)]
        [TestCase(1, 12345u, CharaId.Yumi)]
        public void CpuVsCpu_FinishesAndIsDeterministic(int difficulty, uint seed, CharaId p1Chara)
        {
            // 1 試合は長くても 3 分ほど（3つの強さ × 8 つの種で 24 試合動かして、いちばん長いもので 9000 回ほど）。10 分ぶんで打ち切る
            const int MaxSteps = 60 * 60 * 10;
            Sim a = new Sim(difficulty, p1Chara, seed) { CpuP1 = true };
            Sim b = new Sim(difficulty, p1Chara, seed) { CpuP1 = true };
            long endA = RunToEnd(a, MaxSteps);
            long endB = RunToEnd(b, MaxSteps);
            Assert.Greater(endA, 0, "試合が終わらなかった");
            Assert.IsTrue(a.Score[0] == Rules.WIN_POINTS || a.Score[1] == Rules.WIN_POINTS, "どちらかが 3 点");
            Assert.AreEqual(a.Score[0] > a.Score[1] ? 0 : 1, a.Winner);
            // 同じ種なら同じ試合
            Assert.AreEqual(endA, endB);
            Assert.AreEqual(a.Score[0], b.Score[0]);
            Assert.AreEqual(a.Score[1], b.Score[1]);
            Assert.AreEqual(a.StateHash(), b.StateHash());
        }

        [Test]
        public void CpuP1_IgnoresPassedInput()
        {
            Sim a = new Sim(1, CharaId.Ken, 3u) { CpuP1 = true };
            Sim b = new Sim(1, CharaId.Ken, 3u) { CpuP1 = true };
            FrameInput noisy = new FrameInput();
            noisy.Mx = 1f;
            noisy.Attack = true;
            noisy.Jump = true;
            noisy.Dash = true;
            noisy.Charge = true;
            noisy.Drawing = true;
            noisy.HasStroke = true;
            noisy.StrokeType = GestureType.Line;
            for (int i = 0; i < 1200; i++)
            {
                a.Step(FrameInput.Idle);
                b.Step(noisy);
                Assert.AreEqual(a.StateHash(), b.StateHash(), "Step " + i);
            }
            // 自分の CPU も動いている（その場に立ったままではない）
            Assert.AreNotEqual(-Rules.START_X, a.P1.Pos.x);
        }

        [Test]
        public void CpuP1_DefaultIsOff()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            Assert.IsFalse(sim.CpuP1);
            // 自分は入力どおりにしか動かない（何もしなければ、はじめの位置のまま）
            for (int i = 0; i < 100; i++) sim.Step(FrameInput.Idle);
            Assert.AreEqual(-Rules.START_X, sim.P1.Pos.x, 1e-6f);
        }
    }
}
