using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// キャラ「墨」（重い一撃・遅い・刀が長い）の Core のテスト（docs/chara-moves-design.md の 6 章）。
    /// 体の数字・「出るまで」・技の表の全部の行・弱の 2 連・剣士と弓使いが変わっていないことを見る。
    /// 剣士・弓使いの JS と同じ動きは JsParityTests が見る。
    /// </summary>
    public class SumiTests
    {
        private Sim sim;
        private readonly List<SimEvent> log = new List<SimEvent>();

        /// <summary>P1 を墨（相手は剣士・動かない）にして「ラウンド 1」を終え、自分を (0,0,0)、相手を前 2 の所に置く</summary>
        private void Setup(CharaId p1, CharaId p2, float dist = 2f)
        {
            sim = new Sim(1, p1, p2, 7u, false);
            for (int i = 0; i < 600 && sim.RoundTimer > 0f; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            Assert.LessOrEqual(sim.RoundTimer, 0f);
            Fighter p = sim.P1, o = sim.P2;
            p.Pos = new Vec3(0f, 0f, 0f);
            o.Pos = new Vec3(0f, 0f, dist);
            p.Vel = o.Vel = Vec3.Zero;
            p.Yaw = 0f;
            o.Yaw = M.PI;
            p.Inv = o.Inv = 0f;
            p.Stun = o.Stun = 0f;
            p.OnGround = o.OnGround = true;
            log.Clear();
        }

        private void Step(FrameInput a, FrameInput b)
        {
            sim.Step(a, b);
            log.AddRange(sim.Events);
        }

        private void Step(FrameInput a) { Step(a, FrameInput.Idle); }

        private void Steps(int n, FrameInput a)
        {
            for (int i = 0; i < n; i++) Step(a);
        }

        private static FrameInput In(GroundMove m)
        {
            FrameInput f = new FrameInput();
            f.Move = m;
            return f;
        }

        private static FrameInput Atk()
        {
            FrameInput f = new FrameInput();
            f.Attack = true;
            return f;
        }

        private int Count(SimEventType t, int who = -1)
        {
            int n = 0;
            foreach (SimEvent e in log) if (e.Type == t && (who < 0 || e.Who == who)) n++;
            return n;
        }

        // ---------------- 体の数字 ----------------

        [Test]
        public void Body_Numbers()
        {
            Assert.AreEqual(210f, CharaTable.Hp(CharaId.Sumi));
            Assert.AreEqual(0.85f, CharaTable.WalkMul(CharaId.Sumi));
            Assert.AreEqual(0.8f, CharaTable.KbTakenMul(CharaId.Sumi));
            Assert.AreEqual(3, CharaTable.ArmorHits(CharaId.Sumi));
            Assert.AreEqual(18, CharaTable.WindupFrames(CharaId.Sumi));
            Assert.AreEqual(2, CharaTable.JabHits(CharaId.Sumi));
            Assert.AreEqual("墨", CharaTable.Name(CharaId.Sumi));
            Assert.AreEqual("sumi", CharaTable.Key(CharaId.Sumi));
            Assert.AreEqual(CharaId.Sumi, CharaTable.FromKey("sumi"));
            // 剣士・弓使いは今のまま
            Assert.AreEqual(180f, CharaTable.Hp(CharaId.Ken));
            Assert.AreEqual(150f, CharaTable.Hp(CharaId.Yumi));
            foreach (CharaId c in new[] { CharaId.Ken, CharaId.Yumi })
            {
                Assert.AreEqual(1f, CharaTable.WalkMul(c));
                Assert.AreEqual(1f, CharaTable.KbTakenMul(c));
                Assert.AreEqual(2, CharaTable.ArmorHits(c));
                Assert.AreEqual(12, CharaTable.WindupFrames(c));
            }
            Setup(CharaId.Sumi, CharaId.Ken);
            Assert.AreEqual(210f, sim.P1.MaxHp);
            Assert.AreEqual(210f, sim.P1.Hp);
        }

        [Test]
        public void Walk_Is085OfKen()
        {
            float[] v = new float[2];
            for (int k = 0; k < 2; k++)
            {
                Setup(k == 0 ? CharaId.Ken : CharaId.Sumi, CharaId.Ken, 10f);
                FrameInput f = new FrameInput();
                f.Mx = 1f;
                Steps(60, f);
                v[k] = sim.P1.Vel.x;
            }
            Assert.AreEqual(Rules.MOVE, v[0], 1e-3f);
            Assert.AreEqual(Rules.MOVE * 0.85f, v[1], 1e-3f);
        }

        [Test]
        public void Knockback_Taken_Is08()
        {
            // 剣士の横強を、剣士と墨に当てて、押された速さをくらべる
            float[] vz = new float[2];
            for (int k = 0; k < 2; k++)
            {
                Setup(CharaId.Ken, k == 0 ? CharaId.Ken : CharaId.Sumi);
                Step(In(GroundMove.TiltSide));
                Assert.AreEqual(1, Count(SimEventType.Hit));
                vz[k] = sim.P2.Vel.z;
            }
            Assert.AreEqual(vz[0] * 0.8f, vz[1], 0.05f, "墨は 0.8 倍しか押されない");
        }

        // ---------------- 「出るまで」 ----------------

        [Test]
        public void Startup_TiltSide_HitsAfter8Frames()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            Assert.AreEqual(8, Rules.StartupFrames(0.13f));
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.TiltSide));
            Assert.AreEqual(1, Count(SimEventType.MoveWindup), "合図は出しはじめた回");
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "当たりはまだ");
            Assert.AreEqual(GroundMove.TiltSide, sim.P1.PendMove);
            for (int i = 1; i < 8; i++)
            {
                Step(FrameInput.Idle);
                Assert.AreEqual(hp0, sim.P2.Hp, i + " 回目はまだ当たらない");
            }
            Step(FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "8 回目に出る");
            Assert.AreEqual(14f, hp0 - sim.P2.Hp, 1e-4f);
            Assert.AreEqual(GroundMove.None, sim.P1.PendMove);
            Assert.Greater(sim.P1.Lag, 0f, "出たあとにすき");
        }

        [Test]
        public void Startup_CannotMoveDuringIt()
        {
            Setup(CharaId.Sumi, CharaId.Ken, 6f);
            FrameInput f = In(GroundMove.TiltDown);
            f.Mx = 1f;
            Step(f);
            FrameInput walk = new FrameInput();
            walk.Mx = 1f;
            for (int i = 1; i < Rules.StartupFrames(0.10f); i++)
            {
                Step(walk);
                Assert.Less(sim.P1.Vel.x, 1f, "出るまでの間は歩けない");
            }
        }

        [Test]
        public void Startup_HitDuringIt_MoveDoesNotComeOut()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.TiltSide));
            Assert.AreEqual(GroundMove.TiltSide, sim.P1.PendMove);
            // 相手（剣士）が斬る
            Step(FrameInput.Idle, Atk());
            Assert.AreEqual(1, Count(SimEventType.Hit, 0), "墨が受けた");
            Assert.AreEqual(1, Count(SimEventType.MoveInterrupted, 0));
            Assert.AreEqual(GroundMove.None, sim.P1.PendMove);
            Steps(30, FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove, 0), "技は出ない");
            Assert.AreEqual(hp0, sim.P2.Hp);
        }

        [Test]
        public void Ken_AllStartupZero_FiresSameStep()
        {
            foreach (GroundMove m in new[] { GroundMove.TiltSide, GroundMove.TiltUp, GroundMove.TiltDown, GroundMove.DashAttack })
            {
                Assert.AreEqual(0f, Rules.Move(CharaId.Ken, m).Startup, m.ToString());
                Assert.AreEqual(0f, Rules.Move(CharaId.Yumi, m).Startup, m.ToString());
            }
            Setup(CharaId.Ken, CharaId.Ken);
            Step(In(GroundMove.TiltSide));
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "剣士は出した回に出る");
            Assert.AreEqual(0, Count(SimEventType.MoveWindup));
            Assert.AreEqual(GroundMove.None, sim.P1.PendMove);
            // 剣士の弱も出した回に当たる
            Setup(CharaId.Ken, CharaId.Ken);
            Step(Atk());
            Assert.AreEqual(1, Count(SimEventType.Hit));
        }

        // ---------------- 技の表 ----------------

        [TestCase(GroundMove.TiltSide, 14f, 3.4f, 0.13f, 0.40f, 11f, 2f)]
        [TestCase(GroundMove.TiltUp, 12f, 2.8f, 0.12f, 0.40f, 2f, 12f)]
        [TestCase(GroundMove.TiltDown, 10f, 3.1f, 0.10f, 0.32f, 6f, 0f)]
        [TestCase(GroundMove.SmashSide, 24f, 3.6f, 0f, 0.70f, 19f, 6f)]
        [TestCase(GroundMove.SmashUp, 21f, 3.0f, 0f, 0.70f, 3f, 17f)]
        [TestCase(GroundMove.SmashDown, 19f, 3.3f, 0f, 0.75f, 14f, 4f)]
        [TestCase(GroundMove.DashAttack, 14f, 3.2f, 0.10f, 0.50f, 13f, 5f)]
        public void Table_Row(GroundMove m, float dmg, float reach, float startup, float lag, float kb, float up)
        {
            MoveSpec s = Rules.Move(CharaId.Sumi, m);
            MoveSpec k = Rules.Move(CharaId.Ken, m);
            Assert.AreEqual(dmg, s.Dmg);
            Assert.AreEqual(reach, s.Reach);
            Assert.AreEqual(startup, s.Startup);
            Assert.AreEqual(lag, s.Lag);
            Assert.AreEqual(kb, s.Kb);
            Assert.AreEqual(up, s.Up);
            Assert.AreEqual(k.Name, s.Name, "技の名前は共通");
            Assert.AreEqual(k.Kind, s.Kind);
            Assert.AreEqual(k.Angle, s.Angle, "角度は剣士と同じ");
            Assert.Greater(s.Dmg, k.Dmg, "剣士より重い");
            Assert.Greater(s.Reach, k.Reach, "剣士より長い");
            Assert.GreaterOrEqual(s.Lag, k.Lag, "すきは剣士以上");
        }

        [TestCase(GroundMove.TiltSide)]
        [TestCase(GroundMove.TiltUp)]
        [TestCase(GroundMove.TiltDown)]
        [TestCase(GroundMove.SmashSide)]
        [TestCase(GroundMove.SmashUp)]
        [TestCase(GroundMove.SmashDown)]
        public void Table_Row_HitsAtTheEdgeOfReach(GroundMove m)
        {
            // 剣士では届かない距離（剣士の届く距離 + 0.15）でも、墨は当たる
            float d = Rules.Move(CharaId.Ken, m).Reach + 0.15f;
            Assert.Less(d, Rules.Move(CharaId.Sumi, m).Reach);
            Setup(CharaId.Sumi, CharaId.Ken, d);
            float hp0 = sim.P2.Hp;
            Step(In(m));
            Steps(30, FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove));
            Assert.AreEqual(Rules.Move(CharaId.Sumi, m).Dmg, hp0 - sim.P2.Hp, 1e-3f);
        }

        [Test]
        public void DashAttack_StartsAfterDash()
        {
            Setup(CharaId.Sumi, CharaId.Ken, 6f);
            FrameInput d = new FrameInput();
            d.Dash = true;
            d.Mz = 1f;
            Step(d);
            Assert.Greater(sim.P1.DashT, 0f);
            Step(In(GroundMove.Jab));
            Assert.AreEqual(GroundMove.DashAttack, sim.P1.PendMove, "ダッシュ中のタップはダッシュ攻撃（出るまでの間）");
            Assert.AreEqual(0f, sim.P1.DashT, "ダッシュ（無敵）は出しはじめた回に終わる");
            Steps(Rules.StartupFrames(0.10f), FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove));
            Assert.AreEqual(GroundMove.DashAttack, sim.P1.LastMove);
        }

        // ---------------- スマッシュ：振りかぶり 18 回・アーマー 3 回 ----------------

        [Test]
        public void Smash_Windup18_Armor3()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide)); // 指はもう離している
            Assert.AreEqual(3, sim.P1.ArmorLeft);
            for (int i = 1; i < 18; i++) Step(FrameInput.Idle);
            Assert.AreEqual(0, Count(SimEventType.GroundMove), "17 回目まで出ない");
            Step(FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "18 回目に出る");
            Assert.AreEqual(24f, hp0 - sim.P2.Hp, 1e-3f);
        }

        [Test]
        public void Smash_ArmorTakesThreeWeakHits()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            FrameInput hold = new FrameInput();
            hold.SmashHold = true;
            FrameInput go = In(GroundMove.SmashSide);
            go.SmashHold = true;
            Step(go);
            float hp = sim.P1.Hp;
            int blocked = 0;
            // 相手の斬り 1・2 段目（弱い当たり）を 3 回
            for (int n = 0; n < 3; n++)
            {
                sim.P2.Combo = 1; // 次は 1 段目に戻る（(1+1)%3 = 2 にならないよう、ComboT を切る）
                sim.P2.ComboT = 0f;
                sim.P2.AtkCd = 0f;
                Step(hold, Atk());
                foreach (SimEvent e in sim.Events) if (e.Type == SimEventType.Blocked && e.Reason == BlockReason.Armor) blocked++;
            }
            Assert.AreEqual(3, blocked, "3 回まではじく");
            Assert.AreEqual(hp, sim.P1.Hp);
            Assert.AreNotEqual(GroundMove.None, sim.P1.SmashMove, "ためは続く");
        }

        // ---------------- 弱：2 連 ----------------

        [Test]
        public void Jab_TwoHitsThenBack()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            float[] dmg = new float[3];
            int[] combo = new int[3];
            for (int n = 0; n < 3; n++)
            {
                float hp0 = sim.P2.Hp;
                sim.P2.Pos = new Vec3(0f, 0f, 2f);
                sim.P2.Vel = Vec3.Zero;
                sim.P2.OnGround = true;
                sim.P2.Pos.y = 0f;
                Step(Atk());
                combo[n] = sim.P1.Combo;
                Assert.AreEqual(GroundMove.Jab, sim.P1.PendMove, "弱にも「出るまで」がある");
                Steps(Rules.StartupFrames(Rules.SUMI_JAB_STARTUP), FrameInput.Idle);
                dmg[n] = hp0 - sim.P2.Hp;
                // 次の弱まで待つ（間かく 0.34 / 0.55 秒。つながる時間 0.65 秒の中）
                while (sim.P1.AtkCd > 0f) Step(FrameInput.Idle);
                sim.P2.Stun = 0f;
            }
            Assert.AreEqual(new[] { 0, 1, 0 }, combo, "2 連で 1 段目に戻る");
            Assert.AreEqual(8f, dmg[0], 1e-3f);
            Assert.AreEqual(14f, dmg[1], 1e-3f);
            Assert.AreEqual(8f, dmg[2], 1e-3f);
        }

        [Test]
        public void Jab_SecondHit_LaunchesAndIsNotArmorable()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            Step(Atk());
            Steps(Rules.StartupFrames(Rules.SUMI_JAB_STARTUP), FrameInput.Idle);
            while (sim.P1.AtkCd > 0f) Step(FrameInput.Idle);
            sim.P2.Pos = new Vec3(0f, 0f, 2f);
            sim.P2.Vel = Vec3.Zero;
            sim.P2.Stun = 0f;
            Step(Atk());
            Assert.AreEqual(1, sim.P1.Combo);
            Steps(Rules.StartupFrames(Rules.SUMI_JAB_STARTUP), FrameInput.Idle);
            Assert.IsFalse(sim.P2.OnGround, "2 段目で浮く");
            Assert.Greater(sim.P2.Vel.y, 0f);
        }

        [Test]
        public void Jab_SameNumbers_WithPadRules()
        {
            Setup(CharaId.Sumi, CharaId.Ken);
            sim.PadRules = true;
            float hp0 = sim.P2.Hp;
            Step(Atk());
            Steps(Rules.StartupFrames(Rules.SUMI_JAB_STARTUP), FrameInput.Idle);
            Assert.AreEqual(8f, hp0 - sim.P2.Hp, 1e-3f, "技パッドの決まりでも 8（剣士の 5 は使わない）");
        }
    }
}
