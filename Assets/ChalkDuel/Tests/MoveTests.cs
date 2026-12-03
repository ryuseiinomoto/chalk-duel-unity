using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// 技パッドの技（強攻撃・スマッシュ・ダッシュ攻撃）の Core のテスト（docs/thumb-pad-design.md）。
    /// ため・強さ・取り消し・先入れ（覚えておく）を見る。新しい入力を使わないときに変わらないことは JsParityTests が見る。
    /// </summary>
    public class MoveTests
    {
        private Sim sim;
        private readonly List<SimEvent> log = new List<SimEvent>();

        /// <summary>「ラウンド 1」を終えて、自分を (0,0,0)、相手を前 2 の所に置く。相手は動かさない</summary>
        [SetUp]
        public void SetUp()
        {
            sim = new Sim(1, CharaId.Ken, CharaId.Ken, 7u, false);
            for (int i = 0; i < 600 && sim.RoundTimer > 0f; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            Assert.LessOrEqual(sim.RoundTimer, 0f);
            Place(new Vec3(0f, 0f, 2f));
            log.Clear();
        }

        private void Place(Vec3 other)
        {
            Fighter p = sim.P1, o = sim.P2;
            p.Pos = new Vec3(0f, 0f, 0f);
            o.Pos = other;
            p.Vel = Vec3.Zero;
            o.Vel = Vec3.Zero;
            p.Yaw = 0f;
            p.Inv = o.Inv = 0f;
            p.Stun = o.Stun = 0f;
            p.AtkCd = 0f;
            p.OnGround = o.OnGround = true;
        }

        private void Step(FrameInput f)
        {
            sim.Step(f, FrameInput.Idle);
            log.AddRange(sim.Events);
        }

        private void Steps(int n, FrameInput f)
        {
            for (int i = 0; i < n; i++) Step(f);
        }

        private static FrameInput In(GroundMove m, bool hold = false)
        {
            FrameInput f = new FrameInput();
            f.Move = m;
            f.SmashHold = hold;
            return f;
        }

        /// <summary>スマッシュの振りかぶりが終わるまで進める（指はもう離している）</summary>
        private void Windup()
        {
            Steps(Rules.SMASH_WINDUP_FRAMES, FrameInput.Idle);
        }

        private static FrameInput Hold(int stage = 0)
        {
            FrameInput f = new FrameInput();
            f.SmashHold = true;
            f.Stage = stage;
            return f;
        }

        private int Count(SimEventType t)
        {
            int n = 0;
            foreach (SimEvent e in log) if (e.Type == t) n++;
            return n;
        }

        private SimEvent First(SimEventType t)
        {
            foreach (SimEvent e in log) if (e.Type == t) return e;
            Assert.Fail("できごと " + t + " がない");
            return default(SimEvent);
        }

        // ---------------- 表の行：出る・当たる ----------------

        [TestCase(GroundMove.TiltSide)]
        [TestCase(GroundMove.TiltUp)]
        [TestCase(GroundMove.TiltDown)]
        [TestCase(GroundMove.SmashSide)]
        [TestCase(GroundMove.SmashUp)]
        [TestCase(GroundMove.SmashDown)]
        public void Move_FiresAndHits(GroundMove m)
        {
            float hp0 = sim.P2.Hp;
            Step(In(m)); // SmashHold なし → ためずに出る（スマッシュは振りかぶりの SMASH_WINDUP_FRAMES 回のあと）
            if (Rules.IsSmash(m)) Windup();
            SimEvent e = First(SimEventType.GroundMove);
            Assert.AreEqual(m, e.Move);
            Assert.AreEqual(0f, e.Value);
            Assert.AreEqual(Rules.Move(m).Kind, e.Kind);
            Assert.AreEqual(m, sim.P1.LastMove);
            Assert.AreEqual(Rules.Move(m).Dmg, hp0 - sim.P2.Hp, 1e-4f, "ダメージ");
            Assert.Greater(sim.P1.Lag, 0f, "すきがある");
            Assert.GreaterOrEqual(sim.P2.Stun, Rules.Move(m).Stun - Rules.STEP_DT - 1e-4f);
        }

        [Test]
        public void Smash_HasMoreLagThanTilt()
        {
            Assert.Greater(Rules.Move(GroundMove.SmashSide).Lag, Rules.Move(GroundMove.TiltSide).Lag);
            Assert.Greater(Rules.Move(GroundMove.SmashUp).Lag, Rules.Move(GroundMove.TiltUp).Lag);
            Assert.Greater(Rules.Move(GroundMove.SmashDown).Lag, Rules.Move(GroundMove.TiltDown).Lag);
            Assert.Greater(Rules.Move(GroundMove.SmashSide).Dmg, Rules.Move(GroundMove.TiltSide).Dmg);
        }

        [Test]
        public void SmashDown_HitsBehind_AndPushesAway()
        {
            Place(new Vec3(0f, 0f, -2f)); // うしろ
            sim.P1.Yaw = 0f;
            Step(In(GroundMove.SmashDown));
            Windup();
            Assert.AreEqual(1, Count(SimEventType.Hit));
            Assert.Less(sim.P2.Vel.z, 0f, "うしろへ押される");
        }

        [Test]
        public void TiltUp_Launches()
        {
            Step(In(GroundMove.TiltUp));
            Assert.Greater(sim.P2.Vel.y, 0f);
            Assert.IsFalse(sim.P2.OnGround);
        }

        [Test]
        public void Jab_IsTheOldAttack()
        {
            Step(In(GroundMove.Jab));
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "弱は今の攻撃（技のできごとは出さない）");
            SimEvent sw = First(SimEventType.Swing);
            Assert.AreEqual(HitKind.Slash, sw.Kind);
            Assert.AreEqual(0f, sw.Value, "剣士の1段目");
            Assert.AreEqual(1, Count(SimEventType.Hit));
        }

        [Test]
        public void DashThenTap_IsDashAttack()
        {
            Place(new Vec3(0f, 0f, 4f));
            FrameInput d = new FrameInput();
            d.Dash = true;
            d.Mz = 1f;
            Step(d);
            Assert.Greater(sim.P1.DashT, 0f);
            Step(In(GroundMove.Jab));
            SimEvent e = First(SimEventType.GroundMove);
            Assert.AreEqual(GroundMove.DashAttack, e.Move);
            Assert.AreEqual(0f, sim.P1.DashT, "ダッシュはここで終わる");
        }

        [Test]
        public void TapRightAfterDash_IsDashAttack_ButNotLater()
        {
            Place(new Vec3(0f, 0f, 6f));
            FrameInput d = new FrameInput();
            d.Dash = true;
            d.Mz = 1f;
            Step(d);
            int dashFrames = (int)(Rules.DASH_TIME / Rules.STEP_DT) + 2;
            Steps(dashFrames, FrameInput.Idle);
            Assert.LessOrEqual(sim.P1.DashT, 0f, "ダッシュは終わった");
            Step(In(GroundMove.Jab));
            Assert.AreEqual(GroundMove.DashAttack, First(SimEventType.GroundMove).Move, "終わってすぐ（DASH_ATK_AFTER 秒の中）");

            SetUp();
            Place(new Vec3(0f, 0f, 6f));
            Step(d);
            Steps((int)((Rules.DASH_TIME + Rules.DASH_ATK_AFTER) / Rules.STEP_DT) + 30, FrameInput.Idle);
            Place(new Vec3(0f, 0f, 2f));
            log.Clear();
            Step(In(GroundMove.Jab));
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "時間がたてば ふつうの弱");
        }

        [Test]
        public void InAir_AnyMoveIsAirShot()
        {
            sim.P1.OnGround = false;
            sim.P1.Pos = new Vec3(0f, 2f, 0f);
            sim.P1.Vel = new Vec3(0f, 3f, 0f);
            int b0 = sim.Bullets.Count;
            Step(In(GroundMove.SmashUp));
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Assert.AreEqual(b0 + 1, sim.Bullets.Count, "チョーク弾");
        }

        // ---------------- ため ----------------

        /// <summary>段を決めるのは入力の側（時間から）。Core はわたされた段をそのまま使う</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SmashCharge_PowerBy_Stage(int stage)
        {
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide, true));
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ためている");
            Assert.IsTrue(sim.P1.ChargePose);
            Steps(Rules.SMASH_WINDUP_FRAMES + 3, Hold(stage)); // 振りかぶりより長く置く
            Assert.AreEqual(stage, sim.P1.SmashStage);
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "離すまで出ない");
            Step(FrameInput.Idle); // 離した
            SimEvent e = First(SimEventType.GroundMove);
            Assert.AreEqual(stage, (int)e.Value);
            Assert.AreEqual(stage, sim.P1.LastMoveStage);
            Assert.AreEqual(Rules.Move(GroundMove.SmashSide).Dmg * Rules.SmashMul(stage), hp0 - sim.P2.Hp, 1e-3f);
        }

        [Test]
        public void SmashMul_Table()
        {
            Assert.AreEqual(1.0f, Rules.SmashMul(0), 1e-6f);
            Assert.AreEqual(1.2f, Rules.SmashMul(1), 1e-6f);
            Assert.AreEqual(1.5f, Rules.SmashMul(2), 1e-6f);
            Assert.AreEqual(1.9f, Rules.SmashMul(3), 1e-6f);
            Assert.AreEqual(1.9f, Rules.SmashMul(9), 1e-6f, "3 より上は 3");
            Assert.AreEqual(1.0f, Rules.SmashMul(-1), 1e-6f);
        }

        [Test]
        public void SmashCharge_StageOnReleaseFrame_Counts()
        {
            // 離したコマで入力の側が「ちょうど 2 段に届いた」とわたしたとき
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide, true));
            Steps(Rules.SMASH_WINDUP_FRAMES, Hold(1));
            FrameInput up = new FrameInput();
            up.Stage = 2;
            Step(up);
            Assert.AreEqual(2, (int)First(SimEventType.GroundMove).Value);
            Assert.AreEqual(Rules.Move(GroundMove.SmashSide).Dmg * Rules.SmashMul(2), hp0 - sim.P2.Hp, 1e-3f);
        }

        [Test]
        public void SmashCharge_StageNeverGoesDown()
        {
            Step(In(GroundMove.SmashSide, true));
            Steps(3, Hold(2));
            Steps(3, Hold(1));
            Assert.AreEqual(2, sim.P1.SmashStage);
        }

        [Test]
        public void SmashCharge_Full_HoldsALittle_ThenAutoFires()
        {
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashUp, true));
            Steps(5, Hold(1));
            Steps(5, Hold(2));
            Steps(Rules.SMASH_FULL_HOLD_FRAMES - 1, Hold(3));
            Assert.AreEqual(GroundMove.SmashUp, sim.P1.SmashMove, "満タンのあと少しは持てる");
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Step(Hold(3));
            SimEvent e = First(SimEventType.GroundMove);
            Assert.AreEqual(3, (int)e.Value, "満タンで勝手に出る");
            Assert.AreEqual(Rules.Move(GroundMove.SmashUp).Dmg * Rules.SmashMul(3), hp0 - sim.P2.Hp, 1e-3f);
            // 段が上がるたびにできごと（ためはじめの 0 と 1・2・3 で 4 回）
            List<float> vs = new List<float>();
            foreach (SimEvent x in log) if (x.Type == SimEventType.SmashCharge) vs.Add(x.Value);
            CollectionAssert.AreEqual(new[] { 0f, 1f, 2f, 3f }, vs);
        }

        [Test]
        public void SmashCharge_NeverFull_FiresAtMax()
        {
            Step(In(GroundMove.SmashSide, true));
            Steps(Rules.SMASH_MAX_FRAMES - 1, Hold(2));
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Step(Hold(2));
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "長く持ちすぎたら出る");
            Assert.AreEqual(2, (int)First(SimEventType.GroundMove).Value);
        }

        [Test]
        public void SmashCharge_BiggerKnockback()
        {
            Step(In(GroundMove.SmashSide));
            Windup();
            float v0 = sim.P2.Vel.z;
            SetUp();
            Step(In(GroundMove.SmashSide, true));
            Steps(Rules.SMASH_WINDUP_FRAMES + 3, Hold(3));
            Step(FrameInput.Idle);
            Assert.Greater(sim.P2.Vel.z, v0 * 1.3f);
        }

        [Test]
        public void StageSurvivesHitstop_ViaPending()
        {
            // 止まっている（ヒットストップ）間にわたされた段も、なくならない
            Fighter p = sim.P1;
            Step(In(GroundMove.SmashSide)); // 当てて止める
            Windup();
            Assert.Greater(sim.HitStop, 0f, "止まっている");
            Step(Hold(2));
            Assert.Greater(sim.HitStop, 0f, "まだ止まっている");
            Assert.AreEqual(2, p.PendingStage, "止まっている間の段を覚える");
        }

        [Test]
        public void KiCharge_StageEvents_OnlyGoUp()
        {
            FrameInput f = new FrameInput();
            f.Charge = true;
            f.Stage = 1;
            Steps(3, f);
            f.Stage = 2;
            Steps(3, f);
            f.Stage = 3;
            Steps(3, f);
            Assert.AreEqual(3, sim.P1.ChargeStage);
            List<float> vs = new List<float>();
            foreach (SimEvent x in log) if (x.Type == SimEventType.ChargeStage) vs.Add(x.Value);
            CollectionAssert.AreEqual(new[] { 1f, 2f, 3f }, vs);
            Step(FrameInput.Idle);
            Assert.AreEqual(0, sim.P1.ChargeStage, "やめたら 0");
        }

        [Test]
        public void KiCharge_Gain_DoesNotDependOnStage()
        {
            // 気のたまる速さは今のまま（段は見た目と手ごたえだけ）
            float k0 = sim.P1.Ki;
            FrameInput f = new FrameInput();
            f.Charge = true;
            Steps(20, f);
            float g0 = sim.P1.Ki - k0;
            SetUp();
            k0 = sim.P1.Ki;
            f.Stage = 3;
            Steps(20, f);
            Assert.AreEqual(g0, sim.P1.Ki - k0, 1e-4f);
        }

        [Test]
        public void SmashCharge_NoMovementWhileCharging()
        {
            Step(In(GroundMove.SmashSide, true));
            FrameInput f = Hold();
            f.Mx = 1f;
            Steps(30, f);
            Assert.AreEqual(0f, sim.P1.Pos.x, 0.05f, "ため中は動かない");
        }

        // ---------------- 取り消し ----------------

        [Test]
        public void Cancel_WhileCharging_NoMoveNoLag()
        {
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide, true));
            Steps(20, Hold());
            FrameInput c = new FrameInput();
            c.SmashCancel = true;
            Step(c);
            Assert.AreEqual(1, Count(SimEventType.SmashCancel));
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
            Assert.AreEqual(0f, sim.P1.Lag, "すきはない");
            Steps(10, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Assert.AreEqual(hp0, sim.P2.Hp);
        }

        [Test]
        public void Cancel_WhileBuffered_DropsIt()
        {
            sim.P1.AtkCd = 0.1f; // まだ出せない
            Step(In(GroundMove.SmashDown, true));
            Assert.AreEqual(GroundMove.SmashDown, sim.P1.BufMove, "覚えている");
            FrameInput c = new FrameInput();
            c.SmashCancel = true;
            Step(c);
            Assert.AreEqual(GroundMove.None, sim.P1.BufMove);
            Steps(20, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
        }

        // メニューを開いた・閉じた・操作を切りかえた（GameRoot が Sim.CancelHeldSmash を呼ぶ）

        [Test]
        public void CancelHeldSmash_WhileCharging_NoMoveNoLag()
        {
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide, true));
            Steps(20, Hold());
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ためている");
            sim.CancelHeldSmash(0);
            Assert.IsTrue(sim.Events.Exists(e => e.Type == SimEventType.SmashCancel), "取り消しのできごと");
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
            Assert.AreEqual(0f, sim.P1.Lag, "すきはない");
            // InputReader.Reset のあとは、指を離した入力（SmashHold なし）が来る
            Steps(60, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "スマッシュは出ない");
            Assert.AreEqual(hp0, sim.P2.Hp);
            Assert.AreEqual(0f, sim.P1.Lag, "すきはない");
        }

        [Test]
        public void CancelHeldSmash_WhileBuffered_DropsIt()
        {
            sim.P1.AtkCd = 0.1f; // まだ出せない
            Step(In(GroundMove.SmashUp, true));
            Assert.AreEqual(GroundMove.SmashUp, sim.P1.BufMove, "覚えている");
            sim.CancelHeldSmash(0);
            Assert.AreEqual(GroundMove.None, sim.P1.BufMove);
            Steps(30, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove));
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
        }

        [Test]
        public void CancelHeldSmash_AfterRelease_StillFires()
        {
            // 指を離したあとの振りかぶりは止めない（指を戻して離す「取り消し」と同じ扱い）
            Step(In(GroundMove.SmashSide)); // 指を置かずに出す → 振りかぶりに入る
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove);
            Step(FrameInput.Idle); // 離した扱いになる
            sim.CancelHeldSmash(0);
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "振りかぶりは続く");
            Windup();
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "出る");
        }

        [Test]
        public void CancelHeldSmash_NothingHeld_ChangesNothing()
        {
            Step(In(GroundMove.TiltSide));
            Assert.AreEqual(1, Count(SimEventType.GroundMove));
            ulong h = sim.StateHash();
            sim.CancelHeldSmash(0);
            Assert.AreEqual(h, sim.StateHash(), "強攻撃のすきなどは変えない");
        }

        [Test]
        public void HitWhileCharging_CancelsTheSmash()
        {
            Step(In(GroundMove.SmashSide, true));
            Steps(10, Hold());
            // 強攻撃はアーマーではじけない（弱い当たりは SmashArmorTests で見る）
            Assert.IsTrue(sim.Damage(0, 1, 5f, false, Vec3.Zero, HitKind.Tilt));
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
            Assert.IsTrue(sim.Events.Exists(e => e.Type == SimEventType.SmashCancel), "取り消しのできごと");
        }

        // ---------------- 先入れ（覚えておく）----------------

        [Test]
        public void Buffer_FiresWhenReady()
        {
            sim.P1.AtkCd = 0.1f;
            Step(In(GroundMove.TiltSide));
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "まだ出せない");
            int n = 0;
            while (Count(SimEventType.GroundMove) == 0 && n < 30)
            {
                Step(FrameInput.Idle);
                n++;
            }
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "出せるようになったら出る");
            Assert.LessOrEqual(n * Rules.STEP_DT, Rules.MOVE_BUFFER + 1e-4f);
            Assert.AreEqual(0, Count(SimEventType.MoveDropped));
        }

        [Test]
        public void Buffer_ExpiresAfter0_15s()
        {
            sim.P1.AtkCd = 0.5f;
            Step(In(GroundMove.TiltUp));
            Steps(40, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "時間切れの技は出ない");
            Assert.AreEqual(1, Count(SimEventType.MoveDropped));
            Assert.AreEqual(GroundMove.TiltUp, First(SimEventType.MoveDropped).Move);
        }

        [Test]
        public void Buffer_DuringLag_FiresAfterLag()
        {
            Step(In(GroundMove.TiltDown)); // すき 0.22 秒
            Assert.AreEqual(1, Count(SimEventType.GroundMove));
            Steps((int)(0.12f / Rules.STEP_DT), FrameInput.Idle);
            Step(In(GroundMove.TiltSide)); // すきの残り 0.1 秒くらいで入れる
            Steps(15, FrameInput.Idle);
            Assert.AreEqual(2, Count(SimEventType.GroundMove), "すきが終わってから出る");
        }

        // ---------------- 同じ入力なら同じ結果（ネット対戦のため）----------------

        [Test]
        public void SameInputs_SameHash()
        {
            ulong Run()
            {
                Sim s = new Sim(1, CharaId.Ken, CharaId.Ken, 11u, false);
                for (int i = 0; i < 600 && s.RoundTimer > 0f; i++) s.Step(FrameInput.Idle, FrameInput.Idle);
                FrameInput a = In(GroundMove.SmashSide, true);
                FrameInput h = Hold();
                FrameInput w = new FrameInput();
                w.Mz = 1f;
                for (int i = 0; i < 200; i++) s.Step(i % 50 == 0 ? a : i % 50 < 30 ? h : w, FrameInput.Idle);
                return s.StateHash();
            }
            Assert.AreEqual(Run(), Run());
        }

        [Test]
        public void NewInputsUnused_HashUnchangedByNewFields()
        {
            // 新しい入力を使わなければ、新しい値はずっとはじめのまま（JS と同じ動き。JsParityTests も見る）
            Sim s = new Sim(1, CharaId.Ken, 3u);
            FrameInput f = new FrameInput();
            for (int i = 0; i < 900; i++)
            {
                f.Mx = (i / 40) % 2 == 0 ? 1f : -1f;
                f.Attack = i % 23 == 0;
                f.Dash = i % 97 == 0;
                s.Step(f);
                Assert.AreEqual(GroundMove.None, s.P1.BufMove);
                Assert.AreEqual(GroundMove.None, s.P1.SmashMove);
                Assert.AreEqual(0f, s.P1.Lag);
            }
        }
    }
}
