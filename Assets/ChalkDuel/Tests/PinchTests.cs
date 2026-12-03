using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// つかみの2本指（Pinch）の見分けのテスト（つかみの仕様の 1 と 5：ちぢむ割合の境目、遅すぎ、取り消し）。
    /// 点は CSS ピクセル、時刻は秒。指 A は止めておき、指 B を横に動かして2本の間をちぢめる。
    /// </summary>
    public class PinchTests
    {
        private const double Dt = 1.0 / 120.0;
        private static readonly Vec2 A = new Vec2(500f, 300f);

        private Pinch pinch;
        private PadConfig cfg;
        private double t;
        private double t0;

        [SetUp]
        public void SetUp()
        {
            cfg = new PadConfig();
            pinch = new Pinch(cfg);
            t = 10.0;
            t0 = t;
        }

        /// <summary>A から横に d px はなれた点</summary>
        private static Vec2 B(float d) { return new Vec2(A.x + d, A.y); }

        private bool Begin(float d)
        {
            t0 = t;
            return pinch.Begin(t, A, B(d));
        }

        /// <summary>2本目を置いてから sec 秒の時刻で、2本の間を d px にする</summary>
        private bool MoveAt(double sec, float d)
        {
            t = t0 + sec;
            return pinch.Move(t, A, B(d));
        }

        /// <summary>from から to へ、sec 秒かけて 1/120 秒ごとに動かす。出した回数を返す</summary>
        private int Squeeze(float from, float to, double sec)
        {
            int n = System.Math.Max(1, (int)System.Math.Ceiling(sec / Dt));
            double ts = t;
            int fired = 0;
            for (int i = 1; i <= n; i++)
            {
                float u = i / (float)n;
                t = ts + sec * u;
                if (pinch.Move(t, A, B(from + (to - from) * u))) fired++;
            }
            return fired;
        }

        // ---------------- ちぢむ割合の境目（はじめの値 35%） ----------------

        [Test]
        public void Boundary_JustUnder35Percent_DoesNotFire()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.2, 132f), "34% ちぢんだ");
            Assert.IsFalse(MoveAt(0.25, 130.2f), "34.9% ちぢんだ");
            Assert.IsTrue(pinch.Stance);
        }

        [Test]
        public void Boundary_Exactly35Percent_Fires()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsTrue(MoveAt(0.2, 130f), "ちょうど 35%（距離 = はじめ × 0.65）で出す");
            Assert.IsTrue(pinch.Fired);
            Assert.IsFalse(pinch.Stance, "出したら構えは終わり");
            Assert.IsTrue(pinch.Active, "指を離すまでは Active");
        }

        [Test]
        public void Boundary_JustOver35Percent_Fires()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsTrue(MoveAt(0.2, 128f), "36% ちぢんだ");
        }

        [Test]
        public void Ratio_NotPixels_SameAtOtherSizes()
        {
            // 割合で見る：はじめが 400px なら 260px（35%）で出し、270px（130px ちぢめた。200px のときの 70px よりずっと多い）では出さない
            Assert.IsTrue(Begin(400f));
            Assert.IsFalse(MoveAt(0.1, 270f));
            Assert.IsTrue(MoveAt(0.2, 260f));
            SetUp();
            Assert.IsTrue(Begin(100f));
            Assert.IsFalse(MoveAt(0.1, 66f));
            Assert.IsTrue(MoveAt(0.2, 65f));
        }

        [Test]
        public void SmoothSqueeze_FiresOnce()
        {
            Assert.IsTrue(Begin(200f));
            Assert.AreEqual(1, Squeeze(200f, 60f, 0.3), "なめらかにちぢめると、1回だけ出す");
            Assert.IsFalse(MoveAt(0.4, 40f), "出したあとは、もっとちぢめても出さない");
            Assert.IsFalse(MoveAt(0.45, 200f), "ひろげてから");
            Assert.IsFalse(MoveAt(0.5, 50f), "またちぢめても出さない");
            Assert.AreEqual(PinchResult.Fired, pinch.Up(t + 0.1));
            Assert.IsFalse(pinch.Active);
        }

        // ---------------- 遅すぎ ----------------

        [Test]
        public void Timeout_ShrinkAtExactlyTimeout_Fires()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.3, 190f));
            Assert.IsTrue(MoveAt(0.6, 120f), "ちょうど 0.6 秒なら出す（0.6f は 0.6 より少し大きいが、ゆとりで出す）");
        }

        [Test]
        public void TooSlow_ShrinkAfterTimeout_DoesNotFire()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.3, 195f));
            Assert.IsFalse(MoveAt(0.59, 190f));
            Assert.IsFalse(pinch.TooSlow);
            Assert.IsFalse(MoveAt(0.61, 120f), "0.6 秒を過ぎてからちぢめても出さない");
            Assert.IsTrue(pinch.TooSlow);
            Assert.IsTrue(pinch.LateShrink, "遅すぎたが、ちぢめてはいた");
            Assert.IsTrue(pinch.Stance, "指を離すまで構えのまま");
            Assert.IsFalse(MoveAt(1.0, 60f));
            Assert.AreEqual(PinchResult.TooSlow, pinch.Up(t0 + 1.2));
            Assert.IsTrue(pinch.Cancelled);
            Assert.IsFalse(pinch.Fired);
            Assert.AreEqual(1.2f, pinch.Elapsed, 1e-4f);
            Assert.AreEqual(0.3f, pinch.MinRatio, 1e-4f, "遅すぎたあとも、ちぢんだ割合はログ用に数える");
        }

        [Test]
        public void TooSlow_HeldWithoutShrink_UpIsTooSlow()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.3, 198f));
            Assert.AreEqual(PinchResult.TooSlow, pinch.Up(t0 + 0.8), "ちぢめないまま 0.6 秒を過ぎて離した");
            Assert.IsFalse(pinch.LateShrink);
            Assert.IsTrue(pinch.Cancelled);
        }

        // ---------------- 取り消し ----------------

        [Test]
        public void Cancel_UpWithoutShrink()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.2, 180f));
            Assert.AreEqual(PinchResult.Cancel, pinch.Up(t0 + 0.3));
            Assert.IsTrue(pinch.Cancelled);
            Assert.IsFalse(pinch.TooSlow);
            Assert.IsFalse(pinch.Fired);
            Assert.IsFalse(pinch.Active);
            Assert.IsFalse(pinch.Stance);
            Assert.AreEqual(0.3f, pinch.Elapsed, 1e-4f);
            Assert.AreEqual(0.9f, pinch.MinRatio, 1e-4f);
            Assert.AreEqual(0.1f, pinch.MaxShrink, 1e-4f);
            Assert.AreEqual(PinchResult.None, pinch.Up(t0 + 0.4), "2本目の指を離しても、もう何もない");
            Assert.IsFalse(pinch.Move(t0 + 0.4, A, B(10f)), "構えが終わったあとは出さない");
        }

        [Test]
        public void Cancel_SameFrame()
        {
            Assert.IsTrue(Begin(200f));
            Assert.AreEqual(PinchResult.Cancel, pinch.Up(t));
            Assert.AreEqual(0f, pinch.Elapsed);
            Assert.AreEqual(0f, pinch.MaxShrink);
        }

        // ---------------- 近すぎて構えにしない ----------------

        [Test]
        public void MinStart_TooClose_IsNotStance()
        {
            Assert.IsFalse(Begin(30f), "2本がほとんどくっついている");
            Assert.AreEqual(PinchResult.TooClose, pinch.Result);
            Assert.AreEqual(1, pinch.TooCloseCount);
            Assert.IsFalse(pinch.Active);
            Assert.IsFalse(pinch.Stance);
            Assert.IsFalse(MoveAt(0.1, 5f), "構えていないので出さない");
            Assert.AreEqual(PinchResult.None, pinch.Up(t0 + 0.2));
            Assert.IsFalse(Begin(cfg.PinchMinStart - 0.5f));
            Assert.AreEqual(2, pinch.TooCloseCount);
            Assert.IsTrue(Begin(cfg.PinchMinStart), "ちょうど PinchMinStart なら構える");
            Assert.AreEqual(2, pinch.TooCloseCount);
            Assert.AreEqual(PinchResult.None, pinch.Result, "構えたら答えは None にもどる");
            pinch.Reset();
            Assert.AreEqual(0, pinch.TooCloseCount);
            Assert.IsFalse(pinch.Active);
        }

        // ---------------- ログ用の値 ----------------

        [Test]
        public void Readout_AfterFire()
        {
            Assert.IsTrue(Begin(200f));
            Assert.AreEqual(200f, pinch.StartDist, 1e-4f);
            Assert.AreEqual(0f, pinch.MaxShrink);
            Assert.IsFalse(MoveAt(0.1, 170f));
            Assert.AreEqual(0.85f, pinch.MinRatio, 1e-4f);
            Assert.AreEqual(0.1f, pinch.Elapsed, 1e-4f);
            Assert.IsTrue(MoveAt(0.25, 120f));
            Assert.AreEqual(0.6f, pinch.MinRatio, 1e-4f);
            Assert.AreEqual(0.4f, pinch.MaxShrink, 1e-4f);
            Assert.AreEqual(0.25f, pinch.Elapsed, 1e-4f, "出すまでの時間");
            Assert.AreEqual(120f, pinch.Dist, 1e-4f);
            Assert.IsFalse(MoveAt(0.4, 50f));
            Assert.AreEqual(0.6f, pinch.MinRatio, 1e-4f, "出したあとは止める");
            Assert.AreEqual(0.25f, pinch.Elapsed, 1e-4f, "出したあとは止める");
            Assert.AreEqual(PinchResult.Fired, pinch.Up(t0 + 0.9));
            Assert.AreEqual(0.25f, pinch.Elapsed, 1e-4f, "離しても、出すまでの時間のまま");
            Assert.IsTrue(pinch.Fired);
            Assert.IsFalse(pinch.Cancelled);
            Assert.IsFalse(pinch.TooSlow, "出したあとの時間切れは数えない");
        }

        [Test]
        public void Readout_DiagonalDistance()
        {
            t0 = t;
            Assert.IsTrue(pinch.Begin(t, new Vec2(100f, 100f), new Vec2(160f, 180f)), "3:4:5 の斜め（100px）");
            Assert.AreEqual(100f, pinch.StartDist, 1e-4f);
            Assert.IsTrue(pinch.Move(t + 0.1, new Vec2(100f, 100f), new Vec2(139f, 152f)), "65px（39, 52）");
        }

        [Test]
        public void Begin_Again_StartsOver()
        {
            Assert.IsTrue(Begin(200f));
            Assert.IsTrue(MoveAt(0.1, 100f));
            Assert.IsTrue(Begin(150f), "構えの最中・出したあとに呼ぶと、はじめから");
            Assert.IsFalse(pinch.Fired);
            Assert.AreEqual(1f, pinch.MinRatio);
            Assert.IsFalse(MoveAt(0.1, 100f), "はじめの距離は 150px になった（33% ちぢんだだけ）");
            Assert.IsTrue(MoveAt(0.2, 97f));
        }

        // ---------------- 調整で境目が動く ----------------

        [Test]
        public void Settings_MoveTheBoundaries()
        {
            cfg.PinchShrink = 0.5f;
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.1, 130f), "50% にすると 35% では出さない");
            Assert.IsTrue(MoveAt(0.2, 100f), "ちょうど 50%");

            SetUp();
            cfg.PinchTimeout = 1.0f;
            Assert.IsTrue(Begin(200f));
            Assert.IsTrue(MoveAt(0.8, 120f), "1.0 秒にすると 0.8 秒でも出す");

            SetUp();
            cfg.PinchTimeout = 0.3f;
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.4, 120f), "0.3 秒にすると 0.4 秒では出さない");
            Assert.AreEqual(PinchResult.TooSlow, pinch.Up(t0 + 0.5));

            SetUp();
            cfg.PinchMinStart = 100f;
            Assert.IsFalse(Begin(80f), "近すぎの境目を 100px にすると 80px は構えない");
            Assert.IsTrue(Begin(100f));

            cfg.Reset();
            Assert.AreEqual(PadConfig.PINCH_SHRINK, cfg.PinchShrink);
            Assert.AreEqual(PadConfig.PINCH_TIMEOUT, cfg.PinchTimeout);
            Assert.AreEqual(PadConfig.PINCH_MIN_START, cfg.PinchMinStart);
            Assert.AreEqual(0.35f, PadConfig.PINCH_SHRINK);
            Assert.AreEqual(0.6f, PadConfig.PINCH_TIMEOUT);
            Assert.AreEqual(40f, PadConfig.PINCH_MIN_START);
        }

        [Test]
        public void Settings_ChangedDuringStance_UsedAtOnce()
        {
            // 分け目はそのときの Cfg を見る（ThumbPad と同じ）
            Assert.IsTrue(Begin(200f));
            Assert.IsFalse(MoveAt(0.1, 150f));
            cfg.PinchShrink = 0.2f;
            Assert.IsTrue(MoveAt(0.15, 150f), "25% ちぢんだところで、分け目を 20% に下げた");
        }
    }
}
