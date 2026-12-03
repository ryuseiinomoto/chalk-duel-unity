using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>チーム戦（2対2。JS にない）のテスト</summary>
    public class TeamTests
    {
        private static Sim New2v2(uint seed = 1u, int difficulty = 1)
        {
            return new Sim(difficulty, CharaId.Ken, seed, 2);
        }

        private static int Count(List<SimEvent> events, SimEventType type)
        {
            int n = 0;
            foreach (SimEvent e in events) if (e.Type == type) n++;
            return n;
        }

        /// <summary>無敵を消して、KO するまでダメージを与える</summary>
        private static void Kill(Sim sim, int target, int src)
        {
            Fighter t = sim.Fighters[target];
            t.Inv = 0f;
            t.DashT = 0f;
            t.Shield = 0f;
            Assert.IsTrue(sim.Damage(target, src, 999f, false, Vec3.Zero, HitKind.Slash), "ダメージが入らなかった");
        }

        private static long RunToEnd(Sim sim, int maxSteps)
        {
            for (int i = 0; i < maxSteps; i++)
            {
                sim.Step(FrameInput.Idle);
                if (sim.MatchOver) return sim.StepCount;
            }
            return -1;
        }

        [Test]
        public void TeamSize1_IsTheSameAsOneOnOne()
        {
            // 人数 1 のチーム戦は、今までの1対1とまったく同じ試合になる
            Sim a = new Sim(2, CharaId.Yumi, 77u) { CpuP1 = true };
            Sim b = new Sim(2, CharaId.Yumi, 77u, 1) { CpuP1 = true };
            Assert.AreEqual(1, a.TeamSize);
            Assert.AreEqual(2, b.Fighters.Length);
            for (int i = 0; i < 3600; i++)
            {
                a.Step(FrameInput.Idle);
                b.Step(FrameInput.Idle);
            }
            Assert.AreEqual(a.StateHash(), b.StateHash());
        }

        [Test]
        public void Start_FourFighters_TwoTeams()
        {
            Sim sim = New2v2();
            Assert.AreEqual(2, sim.TeamSize);
            Assert.AreEqual(4, sim.Fighters.Length);
            for (int i = 0; i < 4; i++)
            {
                Fighter f = sim.Fighters[i];
                Assert.AreEqual(i, f.Id);
                Assert.AreEqual(i % 2, Sim.TeamOf(i));
                // 自分のチームは左（-8）、相手のチームは右（+8）。同じチームの2人は奥行きで離れる
                Assert.AreEqual(i % 2 == 0 ? -Rules.START_X : Rules.START_X, f.Pos.x);
                Assert.AreEqual(i < 2 ? -Rules.TEAM_GAP_Z / 2f : Rules.TEAM_GAP_Z / 2f, f.Pos.z, 1e-6f);
                Assert.Less(M.Hypot(f.Pos.x, f.Pos.z), Rules.R - Rules.ARENA_MARGIN, "はじめの位置はアリーナの中");
                Assert.AreEqual(f.MaxHp, f.Hp);
                if (i > 0) Assert.AreEqual(CharaId.Ken, f.Chara, "CPU はいつも剣士");
            }
            // 人数は 2 まで
            Assert.AreEqual(2, new Sim(1, CharaId.Ken, 1u, 9).TeamSize);
            Assert.AreEqual(1, new Sim(1, CharaId.Ken, 1u, 0).TeamSize);
        }

        [Test]
        public void FoeOf_IsNearestStandingEnemy()
        {
            Sim sim = New2v2();
            sim.Fighters[0].Pos = new Vec3(0f, 0f, 0f);
            sim.Fighters[1].Pos = new Vec3(6f, 0f, 0f);
            sim.Fighters[3].Pos = new Vec3(0f, 0f, 2f);
            Assert.AreSame(sim.Fighters[3], sim.FoeOf(sim.Fighters[0]), "近い方をねらう");
            sim.Fighters[3].Ko = true;
            Assert.AreSame(sim.Fighters[1], sim.FoeOf(sim.Fighters[0]), "倒れた相手はねらわない");
            // 相手チームから見た相手は、自分のチーム
            Assert.AreEqual(0, Sim.TeamOf(sim.FoeOf(sim.Fighters[1]).Id));
        }

        [Test]
        public void OneKo_DoesNotEndRound_BothKo_Does()
        {
            Sim sim = New2v2();
            Kill(sim, 1, 0);
            Assert.IsTrue(sim.Fighters[1].Ko);
            Assert.IsFalse(sim.RoundOver, "相手が1人残っているのでラウンドは続く");
            Assert.AreEqual(0, sim.Score[0]);
            Assert.AreEqual(1, Count(sim.Events, SimEventType.Ko));
            Assert.AreEqual(0, Count(sim.Events, SimEventType.RoundEnd));
            foreach (SimEvent e in sim.Events)
                if (e.Type == SimEventType.Ko) Assert.AreEqual(0, e.Other, "Ko の Other は KO した側");

            // 倒れたキャラは、ラウンドが続いていても動かない・何もしない
            Vec3 pos = sim.Fighters[1].Pos;
            for (int i = 0; i < 300; i++)
            {
                sim.Step(FrameInput.Idle);
                foreach (SimEvent e in sim.Events)
                    if (e.Who == 1 && (e.Type == SimEventType.Swing || e.Type == SimEventType.Shot || e.Type == SimEventType.Cast || e.Type == SimEventType.Dash || e.Type == SimEventType.Jump))
                        Assert.Fail("倒れたキャラが動いた: " + e);
                if (sim.RoundOver) break;
            }
            Assert.AreEqual(pos.x, sim.Fighters[1].Pos.x, 1e-4f);
            Assert.AreEqual(pos.z, sim.Fighters[1].Pos.z, 1e-4f);

            if (!sim.RoundOver)
            {
                Kill(sim, 3, 2);
                Assert.IsTrue(sim.RoundOver, "相手が2人とも倒れたらラウンドが終わる");
                Assert.AreEqual(1, sim.Score[0]);
                Assert.AreEqual(0, sim.Score[1]);
                Assert.AreEqual("一本！", sim.RoundMsg);
                Assert.AreEqual(1, Count(sim.Events, SimEventType.RoundEnd));
            }
        }

        [Test]
        public void NextRound_EveryoneStandsUpAgain()
        {
            Sim sim = New2v2();
            Kill(sim, 0, 1);
            Kill(sim, 2, 3);
            Assert.IsTrue(sim.RoundOver);
            Assert.AreEqual(1, sim.Score[1]);
            Assert.AreEqual("一本とられた…", sim.RoundMsg);
            int round = sim.RoundNo;
            for (int i = 0; i < 1000 && sim.RoundNo == round; i++) sim.Step(FrameInput.Idle);
            Assert.AreEqual(round + 1, sim.RoundNo);
            for (int i = 0; i < 4; i++)
            {
                Assert.IsFalse(sim.Fighters[i].Ko);
                Assert.AreEqual(sim.Fighters[i].MaxHp, sim.Fighters[i].Hp);
            }
        }

        [Test]
        public void ThreeRounds_WinsMatch()
        {
            Sim sim = New2v2();
            for (int r = 0; r < Rules.WIN_POINTS; r++)
            {
                Kill(sim, 1, 0);
                Kill(sim, 3, 0);
                Assert.AreEqual(r + 1, sim.Score[0]);
                int round = sim.RoundNo;
                for (int i = 0; i < 1000 && !sim.MatchOver && sim.RoundNo == round; i++) sim.Step(FrameInput.Idle);
            }
            Assert.IsTrue(sim.MatchOver);
            Assert.AreEqual(0, sim.Winner);
        }

        [Test]
        public void Bullet_PassesAlly_HitsEnemy()
        {
            Sim sim = New2v2();
            for (int i = 0; i < 4; i++) sim.Fighters[i].Inv = 0f;
            // 自分 → 味方 → 相手 が一直線。チョーク砲は味方をすり抜けて相手に当たる
            sim.Fighters[0].Pos = new Vec3(-6f, 0f, 0f);
            sim.Fighters[2].Pos = new Vec3(-3f, 0f, 0f);
            sim.Fighters[1].Pos = new Vec3(0f, 0f, 0f);
            sim.Fighters[3].Pos = new Vec3(9f, 0f, 9f);
            sim.Fighters[0].Ki = 100f;
            float allyHp = sim.Fighters[2].Hp, foeHp = sim.Fighters[1].Hp;
            sim.Cast(0, GestureType.Line);
            Assert.AreEqual(1, sim.Bullets.Count);
            // ラウンドのはじめの表示中は CPU が動かないので、位置は変わらない
            for (int i = 0; i < 60 && sim.Fighters[1].Hp == foeHp; i++) sim.Step(FrameInput.Idle);
            Assert.AreEqual(allyHp, sim.Fighters[2].Hp, "味方には当たらない");
            Assert.AreEqual(foeHp - Rules.CANNON_DMG, sim.Fighters[1].Hp, 1e-4f, "相手に当たる");
        }

        [Test]
        public void Bolt_HitsEveryEnemyInRing_NotAllies()
        {
            Sim sim = New2v2();
            for (int i = 0; i < 4; i++) sim.Fighters[i].Inv = 0f;
            sim.Fighters[0].Pos = new Vec3(-8f, 0f, 0f);
            sim.Fighters[1].Pos = new Vec3(4f, 0f, 0f);
            sim.Fighters[3].Pos = new Vec3(4.5f, 0f, 0f);
            sim.Fighters[2].Pos = new Vec3(4f, 0f, 0.5f); // 味方も輪の中
            sim.Fighters[0].Ki = 100f;
            float hp = sim.Fighters[1].MaxHp;
            sim.Cast(0, GestureType.Zigzag);
            for (int i = 0; i < 120 && sim.Fighters[1].Hp == hp; i++) sim.Step(FrameInput.Idle);
            Assert.AreEqual(hp - Rules.BOLT_DMG, sim.Fighters[1].Hp, 1e-4f);
            Assert.AreEqual(hp - Rules.BOLT_DMG, sim.Fighters[3].Hp, 1e-4f);
            Assert.AreEqual(sim.Fighters[2].MaxHp, sim.Fighters[2].Hp, "味方には当たらない");
        }

        [Test]
        public void Slash_HitsBothEnemiesInReach()
        {
            Sim sim = New2v2();
            // ラウンドのはじめの表示（1.3 秒）が終わるまで待つ。CPU が動くので、そのあと位置を置き直す
            for (int i = 0; i < 90; i++) sim.Step(FrameInput.Idle);
            for (int i = 0; i < 4; i++)
            {
                Fighter f = sim.Fighters[i];
                f.Inv = 0f; f.DashT = 0f; f.Shield = 0f; f.Stun = 0f; f.Vel = Vec3.Zero; f.OnGround = true;
                f.Hp = f.MaxHp;
            }
            sim.Fighters[0].Pos = new Vec3(0f, 0f, 0f);
            sim.Fighters[0].Yaw = M.PI / 2f;
            sim.Fighters[0].AtkCd = 0f;
            sim.Fighters[0].ComboT = 0f;
            sim.Fighters[1].Pos = new Vec3(1.6f, 0f, 0.3f);
            sim.Fighters[3].Pos = new Vec3(1.6f, 0f, -0.3f);
            sim.Fighters[2].Pos = new Vec3(-9f, 0f, 9f);
            FrameInput atk = FrameInput.Idle;
            atk.Attack = true;
            sim.Step(atk);
            int hits = 0;
            foreach (SimEvent e in sim.Events)
                if (e.Type == SimEventType.Hit && e.Other == 0 && e.Kind == HitKind.Slash) hits++;
            Assert.AreEqual(2, hits, "前にいる相手2人に当たる");
        }

        [TestCase(0, 3u)]
        [TestCase(1, 11u)]
        [TestCase(2, 2024u)]
        public void CpuOnly2v2_FinishesAndIsDeterministic(int difficulty, uint seed)
        {
            const int MaxSteps = 60 * 60 * 20;
            Sim a = New2v2(seed, difficulty);
            Sim b = New2v2(seed, difficulty);
            a.CpuP1 = true;
            b.CpuP1 = true;
            long endA = RunToEnd(a, MaxSteps);
            long endB = RunToEnd(b, MaxSteps);
            Assert.Greater(endA, 0, "試合が終わらなかった");
            Assert.IsTrue(a.Score[0] == Rules.WIN_POINTS || a.Score[1] == Rules.WIN_POINTS);
            Assert.AreEqual(endA, endB);
            Assert.AreEqual(a.StateHash(), b.StateHash());
        }

        [Test]
        public void PlayerDown_AllyKeepsFighting()
        {
            // 自分は何もしない。自分が倒れても、味方が立っていればラウンドは続く
            Sim sim = New2v2(5u, 2);
            Kill(sim, 0, 1);
            Assert.IsFalse(sim.RoundOver);
            bool allyActed = false;
            for (int i = 0; i < 60 * 30 && !sim.RoundOver; i++)
            {
                sim.Step(FrameInput.Idle);
                foreach (SimEvent e in sim.Events)
                    if (e.Who == 2 && (e.Type == SimEventType.Swing || e.Type == SimEventType.Dash || e.Type == SimEventType.Cast || e.Type == SimEventType.Jump)) allyActed = true;
            }
            Assert.IsTrue(allyActed, "味方の CPU が動く");
        }
    }
}
