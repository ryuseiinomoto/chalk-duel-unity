using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>レア武器のドロップ（RareDrop）の数と選び方</summary>
    public class RareDropTests
    {
        private static readonly bool[] None = { false, false, false };

        [Test]
        public void TablesHaveSameLength()
        {
            Assert.AreEqual(RareDrop.IDS.Length, RareDrop.WEIGHTS.Length);
            for (int i = 0; i < RareDrop.WEIGHTS.Length; i++) Assert.Greater(RareDrop.WEIGHTS[i], 0);
        }

        [Test]
        public void RateIsLowAndWinIsHigher()
        {
            Assert.Greater(RareDrop.RATE_WIN, RareDrop.RATE_LOSE);
            Assert.Greater(RareDrop.RATE_LOSE, 0f);
            Assert.LessOrEqual(RareDrop.RATE_WIN, 0.05f);
        }

        [Test]
        public void DropsOnlyBelowRate()
        {
            Assert.AreEqual(-1, RareDrop.Roll(true, None, RareDrop.RATE_WIN, 0f));
            Assert.AreEqual(-1, RareDrop.Roll(true, None, 0.5f, 0f));
            Assert.AreEqual(0, RareDrop.Roll(true, None, RareDrop.RATE_WIN - 0.001f, 0f));
            // 負けたときは確率が低い：勝ちなら落ちる数でも落ちない
            Assert.AreEqual(-1, RareDrop.Roll(false, None, RareDrop.RATE_WIN - 0.001f, 0f));
            Assert.AreEqual(0, RareDrop.Roll(false, None, RareDrop.RATE_LOSE - 0.001f, 0f));
        }

        [Test]
        public void PickFollowsWeights()
        {
            // 重み 50・35・15（合計 100）
            Assert.AreEqual(0, RareDrop.Pick(None, 0f));
            Assert.AreEqual(0, RareDrop.Pick(None, 0.49f));
            Assert.AreEqual(1, RareDrop.Pick(None, 0.51f));
            Assert.AreEqual(1, RareDrop.Pick(None, 0.84f));
            Assert.AreEqual(2, RareDrop.Pick(None, 0.86f));
            Assert.AreEqual(2, RareDrop.Pick(None, 0.999f));
            Assert.AreEqual(2, RareDrop.Pick(None, 1f));
        }

        [Test]
        public void NeverPicksOwned()
        {
            bool[] owned = { true, false, true };
            for (int i = 0; i < 100; i++) Assert.AreEqual(1, RareDrop.Pick(owned, i / 100f));
            bool[] owned2 = { false, true, false };
            for (int i = 0; i < 100; i++) Assert.AreNotEqual(1, RareDrop.Pick(owned2, i / 100f));
        }

        [Test]
        public void NothingDropsWhenAllOwned()
        {
            bool[] all = { true, true, true };
            Assert.AreEqual(-1, RareDrop.Pick(all, 0.3f));
            Assert.AreEqual(-1, RareDrop.Roll(true, all, 0f, 0.3f));
        }

        [Test]
        public void ManyBattlesGiveAboutTheRate()
        {
            // 種つきの乱数で 20000 試合：勝ちの 3% 前後で落ちる
            Rng rng = new Rng(12345u);
            int drops = 0;
            const int N = 20000;
            for (int i = 0; i < N; i++)
            {
                if (RareDrop.Roll(true, None, rng.Next01(), rng.Next01()) >= 0) drops++;
            }
            float rate = (float)drops / N;
            Assert.That(rate, Is.InRange(RareDrop.RATE_WIN * 0.8f, RareDrop.RATE_WIN * 1.2f));
        }
    }
}
