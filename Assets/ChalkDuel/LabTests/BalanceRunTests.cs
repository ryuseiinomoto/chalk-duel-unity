using System.Collections.Generic;
using System.Linq;
using ChalkDuel.Core;
using ChalkDuel.Lab;
using NUnit.Framework;
using MatchResult = ChalkDuel.Lab.MatchResult; // 手元の確認用：Core にも同じ名前（ポイントの記録用）があるので、測る道具のほうを指す

namespace ChalkDuel.LabTests
{
    /// <summary>測る道具（Assets/ChalkDuel/Lab）のテスト（docs/cpu-lab-design.md の 6 章）</summary>
    public class BalanceRunTests
    {
        private static List<Matchup> Small()
        {
            return BalanceRun.RoundRobin(new[] { Entry.Parse("cpu1:ken"), Entry.Parse("cpu2:ken"), Entry.Parse("cpu2:yumi") });
        }

        [Test]
        public void SameSeed_SameResults_AnyThreadCount()
        {
            RunOptions opt = new RunOptions();
            MatchResult[] a = BalanceRun.RunAll(Small(), 4, 5u, opt, 1, null);
            MatchResult[] b = BalanceRun.RunAll(Small(), 4, 5u, opt, 4, null);
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i++)
            {
                Assert.AreEqual(a[i].Matchup, b[i].Matchup, "試合 " + i);
                Assert.AreEqual(a[i].Seed, b[i].Seed, "試合 " + i);
                Assert.AreEqual(a[i].Winner, b[i].Winner, "試合 " + i);
                Assert.AreEqual(a[i].Steps, b[i].Steps, "試合 " + i);
                Assert.AreEqual(a[i].ScoreA, b[i].ScoreA, "試合 " + i);
                Assert.AreEqual(a[i].Sides[0].DamageDealt, b[i].Sides[0].DamageDealt, "試合 " + i);
                Assert.Greater(a[i].Steps, 0);
            }
            // 種を変えると、少なくともどこかは変わる
            MatchResult[] c = BalanceRun.RunAll(Small(), 4, 6u, opt, 1, null);
            Assert.IsTrue(Enumerable.Range(0, a.Length).Any(i => a[i].Steps != c[i].Steps));
        }

        [Test]
        public void SidesAreSwappedEvenly_WithSameSeeds()
        {
            List<Matchup> ms = Small();
            const int games = 6;
            MatchResult[] r = BalanceRun.RunAll(ms, games, 9u, new RunOptions(), 0, null);
            Assert.AreEqual(ms.Count * games, r.Length);
            foreach (Matchup m in ms)
            {
                MatchResult[] mine = r.Where(x => x.Matchup == m.Key).ToArray();
                Assert.AreEqual(games, mine.Length);
                Assert.AreEqual(games / 2, mine.Count(x => x.AOnLeft), m.Key);
                Assert.AreEqual(games / 2, mine.Count(x => !x.AOnLeft), m.Key);
                // 左右の組は同じ種を使う
                CollectionAssert.AreEquivalent(mine.Where(x => x.AOnLeft).Select(x => x.Seed).ToArray(), mine.Where(x => !x.AOnLeft).Select(x => x.Seed).ToArray());
            }
            List<MatchupSummary> sums = BalanceRun.Summarize(ms, r);
            foreach (MatchupSummary s in sums)
            {
                Assert.AreEqual(games, s.Games);
                Assert.AreEqual(games, s.WinsA + s.WinsB + s.Draws);
            }
        }

        [Test]
        public void MirrorMatch_WithSwappedSides_IsExactlyMirrored()
        {
            // 同じもの同士で左右を入れかえると、同じ種なら試合がそっくり入れかわる（A と B の名前が同じなので勝率はちょうど 50%）
            Entry e = Entry.Parse("cpu2:ken");
            MatchResult l = MatchRunner.Run(e, e, true, 77u, new RunOptions());
            MatchResult rr = MatchRunner.Run(e, e, false, 77u, new RunOptions());
            Assert.AreEqual(l.Steps, rr.Steps);
            Assert.AreEqual(l.ScoreA, rr.ScoreB);
            Assert.AreEqual(l.ScoreB, rr.ScoreA);
            Assert.AreEqual(l.Winner, 1 - rr.Winner);
        }

        [Test]
        public void MakeSim_PutsChosenCharaOnCpuSide()
        {
            Sim sim = MatchRunner.MakeSim(Entry.Parse("cpu1:ken"), Entry.Parse("cpu2:yumi"), 3u, new RunOptions());
            Assert.AreEqual(CharaId.Yumi, sim.P2.Chara);
            Assert.AreEqual(Rules.YUMI_HP, sim.P2.MaxHp);
            Assert.AreEqual(Rules.YUMI_HP, sim.P2.Hp);
            Assert.IsTrue(sim.CpuP1);
            Assert.IsTrue(sim.CpuP2);
            Assert.AreEqual(2, sim.Difficulty);
            Assert.IsTrue(sim.PadRules);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CpuLevels_SameAsDifficulty_DoesNotChangeTheCpu(int d)
        {
            // Sim.CpuLevels を Difficulty と同じにしても、今の CPU の動きは変わらない
            Sim a = new Sim(d, CharaId.Ken, 11u) { CpuP1 = true };
            Sim b = new Sim(d, CharaId.Ken, 11u) { CpuP1 = true };
            b.CpuLevels = new[] { d, d };
            for (int i = 0; i < 3000; i++)
            {
                a.Step(FrameInput.Idle);
                b.Step(FrameInput.Idle);
                Assert.AreEqual(a.StateHash(), b.StateHash(), "Step " + i);
            }
        }

        [Test]
        public void CpuLevels_ChangeOnlyThatSide()
        {
            // 強さを別々にすると、試合が変わる（強さ 2 対 0 なら、たいてい強さ 2 が勝つ）
            int wins2 = 0;
            for (uint s = 1; s <= 10; s++)
            {
                MatchResult r = MatchRunner.Run(Entry.Parse("cpu2:ken"), Entry.Parse("cpu0:ken"), s % 2 == 0, s, new RunOptions());
                if (r.Winner == 0) wins2++;
            }
            Assert.GreaterOrEqual(wins2, 8);
        }

        [Test]
        public void HitsNeverExceedUses()
        {
            // はね返した弾の当たりを、撃っていない側の弾に数えない（当たり ≦ 出した）
            List<Matchup> ms = BalanceRun.RoundRobin(new[] { Entry.Parse("cpu0:ken"), Entry.Parse("cpu2:ken") });
            List<MatchupSummary> sums = BalanceRun.Summarize(ms, BalanceRun.RunAll(ms, 20, 3u, new RunOptions(), 0, null));
            bool sawReflected = false;
            foreach (MatchupSummary s in sums)
                for (int side = 0; side < 2; side++)
                    foreach (KeyValuePair<string, MoveStat> kv in s.Sides[side].Moves)
                    {
                        Assert.LessOrEqual(kv.Value.Hits, kv.Value.Uses, s.M.Key + " " + kv.Key);
                        if (kv.Key == MatchObserver.REFLECTED && kv.Value.Hits > 0) sawReflected = true;
                    }
            Assert.IsTrue(sawReflected, "はね返し弾の当たりが 1 回はある");
        }

        [Test]
        public void Entry_Parse()
        {
            Assert.AreEqual("cpu2:ken", Entry.Parse("cpu2").Name);
            Assert.AreEqual("strong12:yumi", Entry.Parse(" strong12:yumi ").Name);
            Assert.Throws<System.ArgumentException>(() => Entry.Parse("cpu3:ken"));
            Assert.Throws<System.ArgumentException>(() => Entry.Parse("cpu1:nobody"));
        }
    }
}
