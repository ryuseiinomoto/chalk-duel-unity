using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>称号（通算の勝ち数 10・100・1000）のテスト</summary>
    public class TitleTests
    {
        [Test]
        public void Table_IsSane()
        {
            Assert.AreEqual(new[] { 10, 100, 1000 }, Titles.WINS);
            Assert.AreEqual(Titles.WINS.Length, Titles.NAMES.Length);
            for (int i = 1; i < Titles.WINS.Length; i++) Assert.Greater(Titles.WINS[i], Titles.WINS[i - 1]);
            foreach (string n in Titles.NAMES) Assert.IsFalse(string.IsNullOrEmpty(n));
        }

        [TestCase(0, 0)]
        [TestCase(9, 0)]
        [TestCase(10, 1)]
        [TestCase(99, 1)]
        [TestCase(100, 2)]
        [TestCase(999, 2)]
        [TestCase(1000, 3)]
        [TestCase(123456, 3)]
        [TestCase(-5, 0)]
        public void Rank_ByWins(int wins, int rank)
        {
            Assert.AreEqual(rank, Titles.Rank(wins));
            Assert.AreEqual(rank == 0 ? null : Titles.NAMES[rank - 1], Titles.Name(wins));
        }

        [TestCase(0, 10)]
        [TestCase(9, 10)]
        [TestCase(10, 100)]
        [TestCase(100, 1000)]
        [TestCase(999, 1000)]
        [TestCase(1000, 0)]
        public void NextAt_ByWins(int wins, int next)
        {
            Assert.AreEqual(next, Titles.NextAt(wins));
        }

        [Test]
        public void Earned_OnlyWhenCrossing()
        {
            Assert.IsNull(Titles.Earned(0, 1));
            Assert.IsNull(Titles.Earned(8, 9));
            Assert.AreEqual(Titles.NAMES[0], Titles.Earned(9, 10));
            Assert.IsNull(Titles.Earned(10, 11));
            Assert.AreEqual(Titles.NAMES[1], Titles.Earned(99, 100));
            Assert.AreEqual(Titles.NAMES[2], Titles.Earned(999, 1000));
            Assert.IsNull(Titles.Earned(1000, 1001));
        }

        [Test]
        public void CountingUp_GivesEachTitleOnce()
        {
            int got = 0;
            for (int w = 0; w < 1200; w++) if (Titles.Earned(w, w + 1) != null) got++;
            Assert.AreEqual(3, got);
        }
    }
}
