using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// JS（Web 版 v0.12.6）と同じ場面を動かして、JS で出した数と比べるテスト。
    /// 場面は JsScenario。答えは index.html のルールの関数をそのまま node で動かした値（double）。
    /// Core は float なので、少しの差（1e-3 まで）は許す。
    /// </summary>
    public class JsParityTests
    {
        private const float Tol = 1e-3f;

        private static void Near(float expected, float actual, string what)
        {
            float tol = Tol * System.Math.Max(1f, System.Math.Abs(expected));
            Assert.AreEqual(expected, actual, tol, what);
        }

        [Test]
        public void JumpAndBigLand_MatchesJs()
        {
            float[] r = JsScenario.JumpAndBigLand();
            Near(1.52166667f, r[0], "10 回目の高さ");
            Assert.AreEqual(85f, r[1], "着地した回");
            Near(47.1666667f, r[2], "着地したときの気（50 − 大ジャンプ 20 ＋ 当たり 10 ＋ 自然回復）");
            Assert.AreEqual(166f, r[3], "着地のダメージ 14");
            Near(5.52f, r[4], "相手の横の速さ（押し返し 6 を 0.92 倍）");
            Near(5.46666667f, r[5], "相手の上向きの速さ（6 から重力 1 回）");
            Near(-8f, r[6], "自分の位置（まっすぐ上に跳んだ）");
        }

        [Test]
        public void SlashCombo_MatchesJs()
        {
            float[] r = JsScenario.SlashCombo();
            Assert.AreEqual(172f, r[0], "1 段目 8");
            Assert.AreEqual(163f, r[1], "2 段目 9");
            Assert.AreEqual(148f, r[2], "3 段目 15");
            Near(4.44495245f, r[3], "相手の位置 x");
            Near(0.466666667f, r[4], "相手の高さ（3 段目で浮く）");
            Near(2.98505893f, r[5], "相手の速さ x");
            Near(0.195334532f, r[6], "自分の位置 x（前へ出る）");
            Near(85f, r[7], "自分の気（当たり 3 回で +30）");
        }

        [Test]
        public void ArrowLead_MatchesJs()
        {
            float[] r = JsScenario.ArrowLead();
            Near(37.8707203f, r[0], "矢の速さ x");
            Near(-1.89353602f, r[1], "矢の速さ y");
            Near(2.49460718f, r[2], "矢の速さ z（相手の動きを 50% 先読み）");
            Near(-2.4f, r[3], "撃った反動で後ろへ下がる");
            Assert.AreEqual(7f, r[4], "当たった回");
            Assert.AreEqual(171f, r[5], "矢 9");
        }

        [Test]
        public void Bash_MatchesJs()
        {
            float[] r = JsScenario.Bash();
            Assert.AreEqual(175f, r[0], "はたき 5");
            Near(13.8f, r[1], "押し返し 15 を 0.92 倍");
            Near(4.46666667f, r[2], "上向き 5 から重力 1 回");
            Near(0f, r[3], "奥の向きは 0");
            Near(1.57079633f, r[4], "自動で相手を向く");
            Near(0.5f, r[5], "はたきの間かく");
        }

        [Test]
        public void ShieldReflect_MatchesJs()
        {
            float[] r = JsScenario.ShieldReflect();
            Assert.AreEqual(23f, r[0], "はね返った弾が当たった回");
            Assert.AreEqual(152f, r[1], "チョーク砲 28 が自分に");
            Near(57.5f, r[2], "自分の気（100 − 50 ＋ 自然回復）");
            Near(67.5f, r[3], "はね返した側の気（当たり +10）");
            Near(-7.2875395f, r[4], "押し返された自分の位置");
            Assert.AreEqual(0f, r[5], 1e-3f, "自分の速さはほぼ 0 にもどる");
        }

        [Test]
        public void Bolt_MatchesJs()
        {
            float[] r = JsScenario.Bolt();
            // 0.8 秒はちょうど 48 回。float と double で 1 回ずれる（JS は 47 回目、Core は 48 回目）
            Assert.That(r[0], Is.EqualTo(47f).Or.EqualTo(48f), "いなずまが落ちた回");
            Assert.AreEqual(156f, r[1], "いなずま 24");
            Near(65.8333333f, r[2], "自分の気（100 − 50 ＋ 当たり 10 ＋ 自然回復）");
            Assert.AreEqual(0f, r[3], "光り終わったいなずまは消える");
        }

        [Test]
        public void ChargeThenDraw_MatchesJs()
        {
            float[] r = JsScenario.ChargeThenDraw();
            Near(60f, r[0], "ため 1 秒で 0 → 60（55 ＋ 自然回復 5）");
            Near(61.040438f, r[1], "描いている間はゆっくり（気の回復もゆっくり）");
            Near(0.302948904f, r[2], "ゆっくり再生の倍率（0.3 へ近づく）");
            Near(-4.9482073f, r[3], "歩いた位置");
            Near(6.9565118f, r[4], "歩く速さ");
        }

        [Test]
        public void AirShot_MatchesJs()
        {
            float[] r = JsScenario.AirShot();
            Near(24.6876289f, r[0], "弾の速さ x");
            Near(-5.33184208f, r[1], "弾の速さ y");
            Near(6.17190723f, r[2], "弾の速さ z");
            Assert.AreEqual(26f, r[3], "当たった回");
            Assert.AreEqual(171f, r[4], "空中のチョーク弾 9");
            Near(1.32581766f, r[5], "撃つときに相手を向く");
        }

        /// <summary>
        /// CPU の判断（乱数を引く順番・回数もふくめて）が JS と同じか。乱数の状態は1つでもずれると変わるので、そのまま比べる。
        /// 種は、気がちょうど 50 になる回（float と double で ≥ 50 の答えが分かれる）を通らないものを選んだ。
        /// </summary>
        [TestCase(0, 2024u, -9.06922753f, -1.12602199f, 65f, 132f, 306603342u)]
        [TestCase(1, 99u, -9.8556656f, -0.904464304f, 75f, 119f, 483348603u)]
        [TestCase(2, 12345u, -12.2893298f, 1.38605738f, 44.3333333f, 64f, 970905670u)]
        [TestCase(2, 2u, -10.6976624f, -2.42722281f, 51.6666667f, 106f, 2681230723u)]
        public void CpuTrace_MatchesJs(int difficulty, uint seed, float x, float z, float ki, float p1Hp, uint rng)
        {
            uint rs;
            float[] r = JsScenario.CpuTrace(difficulty, seed, 300, out rs);
            Assert.AreEqual(rng, rs, "乱数の状態（引いた回数）");
            Near(x, r[0], "CPU の位置 x");
            Near(z, r[1], "CPU の位置 z");
            Near(ki, r[2], "CPU の気");
            Assert.AreEqual(p1Hp, r[3], "自分の体力");
        }
    }
}
