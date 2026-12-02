using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>ルール（Sim）のテスト</summary>
    public class SimTests
    {
        private static bool HasEvent(List<SimEvent> events, SimEventType type)
        {
            foreach (SimEvent e in events) if (e.Type == type) return true;
            return false;
        }

        /// <summary>KO するまでダメージを与える（無敵を消してから）</summary>
        private static void KnockOutTarget(Sim sim, int target)
        {
            sim.Fighters[target].Inv = 0f;
            sim.Fighters[target].DashT = 0f;
            sim.Fighters[target].Shield = 0f;
            bool hit = sim.Damage(target, 1 - target, 999f, false, Vec3.Zero, HitKind.Slash);
            Assert.IsTrue(hit, "ダメージが入らなかった");
        }

        /// <summary>次のラウンドが始まるか試合が終わるまで進める（何もしない入力）</summary>
        private static void StepUntilNextRoundOrEnd(Sim sim)
        {
            int startRound = sim.RoundNo;
            for (int i = 0; i < 1000; i++)
            {
                sim.Step(FrameInput.Idle);
                if (sim.MatchOver || sim.RoundNo != startRound) return;
            }
            Assert.Fail("次のラウンドにならなかった");
        }

        [Test]
        public void Config_IsSane()
        {
            Assert.AreEqual(15f, Rules.R);
            Assert.AreEqual(3, Rules.WIN_POINTS);
            Assert.AreEqual(180f, Rules.MAX_HP);
            Assert.AreEqual(100f, Rules.KI_MAX);
            Assert.AreEqual(50f, Rules.SKILL_COST);
            Assert.AreEqual(20f, Rules.BIG_JUMP_COST);
            Assert.LessOrEqual(Rules.SKILL_COST, Rules.KI_MAX);
            Assert.LessOrEqual(Rules.ROUND_START_KI, Rules.KI_MAX);
            Assert.AreEqual(1f / 60f, Rules.STEP_DT, 1e-7f);
            Assert.AreEqual(3, AiTable.AI.Length);
            Assert.AreEqual(3, Rules.SLASH_DMG.Length);
            Assert.AreEqual(8f + 9f + 15f, Rules.SLASH_DMG[0] + Rules.SLASH_DMG[1] + Rules.SLASH_DMG[2]);
            Assert.AreEqual(3, Rules.CPU_AIR_CD.Length);
            Assert.AreEqual(3, Rules.CPU_AIM_ERR.Length);
            Assert.AreEqual(3, Rules.CPU_AIM_ERR_AIR.Length);
            // つよいほど早く考え直し、よくよける
            Assert.Greater(AiTable.AI[0].React, AiTable.AI[2].React);
            Assert.Less(AiTable.AI[0].Guard, AiTable.AI[2].Guard);
            // はじめの位置はアリーナの中
            Assert.Less(Rules.START_X, Rules.R - Rules.ARENA_MARGIN);
        }

        [Test]
        public void NewMatch_StartsRoundOne()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            Assert.AreEqual(1, sim.RoundNo);
            Assert.AreEqual("ラウンド 1", sim.RoundMsg);
            Assert.AreEqual(Rules.ROUND_INTRO_TIME, sim.RoundTimer, 1e-6f);
            Assert.AreEqual(-Rules.START_X, sim.P1.Pos.x);
            Assert.AreEqual(Rules.START_X, sim.P2.Pos.x);
            Assert.AreEqual(Rules.ROUND_START_KI, sim.P1.Ki);
            Assert.AreEqual(Rules.ROUND_START_INV, sim.P1.Inv);
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.RoundStart));
        }

        [Test]
        public void Archer_Has150MaxHp()
        {
            Sim sim = new Sim(1, CharaId.Yumi, 1u);
            Assert.AreEqual(150f, sim.P1.MaxHp);
            Assert.AreEqual(150f, sim.P1.Hp);
            Assert.AreEqual(150f, CharaTable.Hp(CharaId.Yumi));
            // 1人用の CPU はいつも剣士
            Assert.AreEqual(CharaId.Ken, sim.P2.Chara);
            Assert.AreEqual(180f, sim.P2.MaxHp);
        }

        [Test]
        public void Invincible_BlocksDamage()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            // ラウンドのはじめは無敵 1.2 秒
            Assert.IsFalse(sim.Damage(1, 0, 10f, false, Vec3.Zero, HitKind.Slash));
            Assert.AreEqual(180f, sim.P2.Hp);
        }

        [Test]
        public void Damage_ToZero_GivesKoAndPointToOpponent()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            KnockOutTarget(sim, 1);
            Assert.IsTrue(sim.P2.Ko);
            Assert.AreEqual(0f, sim.P2.Hp);
            Assert.AreEqual(1, sim.Score[0]);
            Assert.AreEqual(0, sim.Score[1]);
            Assert.IsTrue(sim.RoundOver);
            Assert.AreEqual("一本！", sim.RoundMsg);
            Assert.AreEqual(Rules.KO_TIME_SCALE, sim.TimeScale, 1e-6f);
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.Hit));
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.Ko));
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.RoundEnd));
            // KO のあとはダメージが入らない
            Assert.IsFalse(sim.Damage(0, 1, 10f, false, Vec3.Zero, HitKind.Slash));
        }

        [Test]
        public void Damage_GivesAttackerKiAndHitStop()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            sim.P2.Inv = 0f;
            float ki = sim.P1.Ki;
            Assert.IsTrue(sim.Damage(1, 0, 8f, true, new Vec3(0f, 7f, 0f), HitKind.Slash));
            Assert.AreEqual(172f, sim.P2.Hp);
            Assert.AreEqual(ki + Rules.KI_ON_HIT, sim.P1.Ki, 1e-5f);
            Assert.AreEqual(Rules.HIT_STOP, sim.HitStop, 1e-6f);
            Assert.AreEqual(Rules.HIT_STUN, sim.P2.Stun, 1e-6f);
            Assert.IsFalse(sim.P2.OnGround);
            Assert.AreEqual(7f, sim.P2.Vel.y);
        }

        [Test]
        public void ThreePoints_EndsMatch()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            for (int round = 1; round <= 3; round++)
            {
                Assert.AreEqual(round, sim.RoundNo);
                KnockOutTarget(sim, 1);
                Assert.AreEqual(round, sim.Score[0]);
                Assert.IsFalse(sim.MatchOver);
                StepUntilNextRoundOrEnd(sim);
            }
            Assert.IsTrue(sim.MatchOver);
            Assert.AreEqual(0, sim.Winner);
            Assert.AreEqual(3, sim.Score[0]);
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.MatchEnd));
            // 終わったあとは進まない
            long before = sim.StepCount;
            sim.Step(FrameInput.Idle);
            Assert.AreEqual(before + 1, sim.StepCount);
            Assert.AreEqual(0, sim.Events.Count);
        }

        [Test]
        public void LosingThreeRounds_CpuWins()
        {
            Sim sim = new Sim(0, CharaId.Yumi, 7u);
            for (int round = 1; round <= 3; round++)
            {
                KnockOutTarget(sim, 0);
                Assert.AreEqual("一本とられた…", sim.RoundMsg);
                StepUntilNextRoundOrEnd(sim);
            }
            Assert.IsTrue(sim.MatchOver);
            Assert.AreEqual(1, sim.Winner);
        }

        [Test]
        public void Cast_DeductsKi()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            sim.P1.Ki = 80f;
            sim.Cast(0, GestureType.Circle);
            Assert.AreEqual(30f, sim.P1.Ki, 1e-5f);
            Assert.AreEqual(Rules.SHIELD_TIME, sim.P1.Shield, 1e-6f);

            sim.P1.Ki = 60f;
            sim.Cast(0, GestureType.Line);
            Assert.AreEqual(10f, sim.P1.Ki, 1e-5f);
            Assert.AreEqual(1, sim.Bullets.Count);
            Assert.AreEqual(HitKind.Line, sim.Bullets[0].Kind);

            sim.P1.Ki = 50f;
            sim.Cast(0, GestureType.Zigzag);
            Assert.AreEqual(0f, sim.P1.Ki, 1e-5f);
            Assert.AreEqual(1, sim.Bolts.Count);
        }

        [Test]
        public void Stroke_ChecksKiThroughStep()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            sim.P1.Ki = 49f;
            FrameInput inp = new FrameInput();
            inp.HasStroke = true;
            inp.StrokeType = GestureType.Line;
            sim.Step(inp);
            Assert.AreEqual(0, sim.Bullets.Count);
            Assert.IsTrue(HasEvent(sim.Events, SimEventType.Fizzle));
            Assert.Less(sim.P1.Ki, Rules.SKILL_COST);

            sim.P1.Ki = 75f;
            sim.Step(inp);
            Assert.AreEqual(1, sim.Bullets.Count);
            // 50 使ったあと、この1回ぶんの自然回復（ゆっくり再生がかかる）だけ増える
            Assert.AreEqual(25f, sim.P1.Ki, 0.2f);
        }

        [Test]
        public void SameSeedAndInputs_GiveSameState()
        {
            Sim a = new Sim(2, CharaId.Ken, 12345u);
            Sim b = new Sim(2, CharaId.Ken, 12345u);
            for (int i = 0; i < 3600; i++)
            {
                FrameInput inp = ScriptedInput(i);
                a.Step(inp);
                b.Step(inp);
                if (i % 60 == 0) Assert.AreEqual(a.StateHash(), b.StateHash(), "ずれた step " + i);
            }
            Assert.AreEqual(a.StateHash(), b.StateHash());
            Assert.AreEqual(a.Score[0], b.Score[0]);
            Assert.AreEqual(a.Score[1], b.Score[1]);
            Assert.AreEqual(a.P1.Pos.x, b.P1.Pos.x);
            Assert.AreEqual(a.P2.Pos.z, b.P2.Pos.z);
        }

        [Test]
        public void Cpu_ActsDuringMatch()
        {
            // CPU が動いて、何かをする（弾・技・攻撃・移動）
            Sim sim = new Sim(2, CharaId.Ken, 99u);
            float startX = sim.P2.Pos.x;
            bool acted = false;
            for (int i = 0; i < 600 && !acted; i++)
            {
                sim.Step(FrameInput.Idle);
                foreach (SimEvent e in sim.Events)
                    if (e.Who == 1 && (e.Type == SimEventType.Swing || e.Type == SimEventType.Shot || e.Type == SimEventType.Cast || e.Type == SimEventType.Dash || e.Type == SimEventType.Jump)) acted = true;
            }
            Assert.IsTrue(acted || sim.P2.Pos.x != startX);
        }

        [Test]
        public void SlashCombo_DealsEightNineFifteen()
        {
            // 動かない相手（CPU なし）を3連コンボで斬ると 8・9・15
            Sim sim = new Sim(1, CharaId.Ken, CharaId.Ken, 1u, false);
            // 「ラウンド N」が終わるまで待つ
            for (int i = 0; i < 200; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            sim.P2.Inv = 0f;
            sim.P1.Pos = new Vec3(-1f, 0f, 0f);
            sim.P2.Pos = new Vec3(1f, 0f, 0f);
            sim.P1.Yaw = M.PI / 2f;
            float[] expect = { 8f, 9f, 15f };
            float hp = sim.P2.Hp;
            for (int hit = 0; hit < 3; hit++)
            {
                // 前の当たりで押し返されたぶんを戻す（届く距離に置き直す）
                sim.P2.Pos = new Vec3(sim.P1.Pos.x + 2f, 0f, sim.P1.Pos.z);
                sim.P2.Vel = Vec3.Zero;
                sim.P2.OnGround = true;
                FrameInput atk = new FrameInput();
                atk.Attack = true;
                sim.Step(atk, FrameInput.Idle);
                Assert.AreEqual(hp - expect[hit], sim.P2.Hp, 1e-4f, "コンボ " + (hit + 1) + " 段目");
                hp = sim.P2.Hp;
                // 次に攻撃できるまで進める（ATK_CD 0.24 秒より長く、コンボがつながる 0.65 秒より短く）。
                // ヒットストップ（0.05 秒＝3〜4回）の間も含めて 24 回＝0.4 秒
                for (int i = 0; i < 24; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            }
        }

        /// <summary>決まった入力の並び（乱数を使わない）</summary>
        private static FrameInput ScriptedInput(int i)
        {
            FrameInput f = new FrameInput();
            float a = i * 0.013f;
            f.Mx = M.Cos(a);
            f.Mz = M.Sin(a * 1.7f);
            f.Attack = i % 23 == 0;
            f.Jump = i % 97 == 0 || i % 97 == 12;
            f.Dash = i % 131 == 0;
            f.Charge = (i / 200) % 5 == 4;
            f.Drawing = (i / 300) % 4 == 3;
            if (i % 450 == 449)
            {
                f.HasStroke = true;
                f.StrokeType = (i / 450) % 2 == 0 ? GestureType.Line : GestureType.Zigzag;
            }
            return f;
        }
    }
}
