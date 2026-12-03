using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>レアスキンのドロップ（SkinDrop）の数と選び方</summary>
    public class SkinDropTests
    {
        private static readonly bool[] None = { false, false, false };

        [Test]
        public void TablesHaveSameLength()
        {
            Assert.AreEqual(SkinDrop.IDS.Length, SkinDrop.WEIGHTS.Length);
            for (int i = 0; i < SkinDrop.WEIGHTS.Length; i++) Assert.Greater(SkinDrop.WEIGHTS[i], 0);
        }

        [Test]
        public void RateIsLowAndWinIsHigher()
        {
            Assert.Greater(SkinDrop.RATE_WIN, SkinDrop.RATE_LOSE);
            Assert.Greater(SkinDrop.RATE_LOSE, 0f);
            Assert.LessOrEqual(SkinDrop.RATE_WIN, 0.05f);
        }

        [Test]
        public void DropsOnlyBelowRate()
        {
            Assert.AreEqual(-1, SkinDrop.Roll(true, None, SkinDrop.RATE_WIN, 0f));
            Assert.AreEqual(-1, SkinDrop.Roll(true, None, 0.5f, 0f));
            Assert.AreEqual(0, SkinDrop.Roll(true, None, SkinDrop.RATE_WIN - 0.001f, 0f));
            // 負けたときは確率が低い：勝ちなら落ちる数でも落ちない
            Assert.AreEqual(-1, SkinDrop.Roll(false, None, SkinDrop.RATE_WIN - 0.001f, 0f));
            Assert.AreEqual(0, SkinDrop.Roll(false, None, SkinDrop.RATE_LOSE - 0.001f, 0f));
        }

        [Test]
        public void PickFollowsWeights()
        {
            // 重み 50・35・15（合計 100）
            Assert.AreEqual(0, SkinDrop.Pick(None, 0f));
            Assert.AreEqual(0, SkinDrop.Pick(None, 0.49f));
            Assert.AreEqual(1, SkinDrop.Pick(None, 0.51f));
            Assert.AreEqual(1, SkinDrop.Pick(None, 0.84f));
            Assert.AreEqual(2, SkinDrop.Pick(None, 0.86f));
            Assert.AreEqual(2, SkinDrop.Pick(None, 0.999f));
            Assert.AreEqual(2, SkinDrop.Pick(None, 1f));
        }

        [Test]
        public void NeverPicksOwned()
        {
            bool[] owned = { true, false, true };
            for (int i = 0; i < 100; i++) Assert.AreEqual(1, SkinDrop.Pick(owned, i / 100f));
            bool[] owned2 = { false, true, false };
            for (int i = 0; i < 100; i++) Assert.AreNotEqual(1, SkinDrop.Pick(owned2, i / 100f));
        }

        [Test]
        public void NothingDropsWhenAllOwned()
        {
            bool[] all = { true, true, true };
            Assert.AreEqual(-1, SkinDrop.Pick(all, 0.3f));
            Assert.AreEqual(-1, SkinDrop.Roll(true, all, 0f, 0.3f));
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
                if (SkinDrop.Roll(true, None, rng.Next01(), rng.Next01()) >= 0) drops++;
            }
            float rate = (float)drops / N;
            Assert.That(rate, Is.InRange(SkinDrop.RATE_WIN * 0.8f, SkinDrop.RATE_WIN * 1.2f));
        }
    }
}
