using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>ポイント・セーブ・武器のレベル（Core/Progress）のテスト</summary>
    public class ProgressTests
    {
        private static MatchResult Result(bool won, int my, int foe, int difficulty, CharaId chara)
        {
            MatchResult r = new MatchResult();
            r.Won = won;
            r.MyRounds = my;
            r.FoeRounds = foe;
            r.Difficulty = difficulty;
            r.Chara = chara;
            return r;
        }

        /// <summary>「ラウンド N」が終わり、無敵が消えた、動かない相手との試合を作る（自分の武器は lv 段）</summary>
        private static Sim ReadySim(CharaId chara, int lv)
        {
            Sim sim = new Sim(1, chara, CharaId.Ken, 1u, false);
            sim.SetWeaponLevel(0, lv);
            for (int i = 0; i < 200; i++) sim.Step(FrameInput.Idle, FrameInput.Idle);
            sim.P2.Inv = 0f;
            sim.P1.Yaw = M.PI / 2f;
            return sim;
        }

        private static void AttackOnce(Sim sim)
        {
            FrameInput atk = new FrameInput();
            atk.Attack = true;
            sim.Step(atk, FrameInput.Idle);
        }

        // ================= 記録（Profile）=================

        [Test]
        public void Profile_EmptyIsAllZero()
        {
            Profile p = new Profile();
            Assert.AreEqual(0, p.Points);
            Assert.AreEqual(0, p.Wins);
            Assert.AreEqual(0, p.Get("なにもない名前"));
            Assert.IsFalse(p.Has("skin.gold"));
            Assert.AreEqual(1, Progress.Unlocked(p, CharaId.Ken));
            Assert.AreEqual(1, Progress.Equipped(p, CharaId.Yumi));
        }

        [Test]
        public void Profile_TextRoundTrip_KeepsEverything()
        {
            Profile p = new Profile();
            p.AddPoints(1234);
            p.Add(Profile.K_WINS, 7);
            p.Set("title.win10", 1);
            p.Set("skin.gold", 1);
            p.Set(Progress.KeyUnlocked(CharaId.Yumi), 3);
            string text = p.ToText();
            Profile q = Profile.FromText(text);
            Assert.AreEqual(1234, q.Points);
            Assert.AreEqual(1234, q.PointsTotal);
            Assert.AreEqual(7, q.Wins);
            Assert.IsTrue(q.Has("title.win10"));
            Assert.IsTrue(q.Has("skin.gold"));
            Assert.AreEqual(3, Progress.Unlocked(q, CharaId.Yumi));
            // 同じ中身なら同じ文字
            Assert.AreEqual(text, q.ToText());
        }

        [Test]
        public void Profile_FromBrokenText_DoesNotThrow()
        {
            Assert.AreEqual(0, Profile.FromText(null).Points);
            Assert.AreEqual(0, Profile.FromText("").Points);
            Assert.AreEqual(0, Profile.FromText("ぜんぜんちがう文字\npoints=50\n").Points, "印がちがえば空");
            Profile p = Profile.FromText(Profile.HEADER + "\r\npoints=50\r\nこわれた行\n=3\nwins=abc\nlosses=2\n");
            Assert.AreEqual(50, p.Points);
            Assert.AreEqual(0, p.Wins);
            Assert.AreEqual(2, p.Losses);
        }

        [Test]
        public void Profile_ValuesStayInRange()
        {
            Profile p = new Profile();
            p.Set("a", -5);
            Assert.AreEqual(0, p.Get("a"));
            p.Set("a", Profile.MAX_VALUE);
            Assert.AreEqual(Profile.MAX_VALUE, p.Add("a", int.MaxValue));
            Assert.AreEqual(0, p.Add("a", int.MinValue));
            // 名前に = や改行は使えない（保存の形がこわれるので、入れない）
            p.Set("x=y", 3);
            p.Set("x\ny", 3);
            p.Set("", 3);
            Assert.AreEqual(Profile.HEADER + "\na=0\n", p.ToText());
        }

        [Test]
        public void Profile_Spend_OnlyWhenEnough()
        {
            Profile p = new Profile();
            p.AddPoints(100);
            Assert.IsFalse(p.Spend(101));
            Assert.AreEqual(100, p.Points);
            Assert.IsTrue(p.Spend(60));
            Assert.AreEqual(40, p.Points);
            Assert.AreEqual(100, p.PointsTotal, "使っても合計は減らない");
            Assert.IsFalse(p.Spend(-1));
        }

        // ================= ポイント =================

        [Test]
        public void Reward_ByResultAndDifficulty()
        {
            Assert.AreEqual(100 + 60, Progress.RewardPoints(Result(true, 3, 0, 0, CharaId.Ken)));
            Assert.AreEqual(150 + 60, Progress.RewardPoints(Result(true, 3, 2, 1, CharaId.Ken)));
            Assert.AreEqual(200 + 60, Progress.RewardPoints(Result(true, 3, 1, 2, CharaId.Yumi)));
            Assert.AreEqual(30, Progress.RewardPoints(Result(false, 0, 3, 2, CharaId.Ken)));
            Assert.AreEqual(30 + 40, Progress.RewardPoints(Result(false, 2, 3, 0, CharaId.Ken)));
            // 外の数でも落ちない
            Assert.AreEqual(200 + 60, Progress.RewardPoints(Result(true, 3, 0, 99, CharaId.Ken)));
            Assert.AreEqual(30, Progress.RewardPoints(Result(false, -4, 3, -1, CharaId.Ken)));
        }

        [Test]
        public void ApplyMatch_CountsAndGivesPoints()
        {
            Profile p = new Profile();
            Assert.AreEqual(210, Progress.ApplyMatch(p, Result(true, 3, 1, 1, CharaId.Yumi)));
            Assert.AreEqual(50, Progress.ApplyMatch(p, Result(false, 1, 3, 1, CharaId.Ken)));
            Assert.AreEqual(2, p.Matches);
            Assert.AreEqual(1, p.Wins);
            Assert.AreEqual(1, p.Losses);
            Assert.AreEqual(1, p.Get(Progress.KeyWins(CharaId.Yumi)));
            Assert.AreEqual(0, p.Get(Progress.KeyWins(CharaId.Ken)));
            Assert.AreEqual(260, p.Points);
            Assert.AreEqual(260, p.PointsTotal);
        }

        [Test]
        public void MatchResult_FromSim()
        {
            Sim sim = new Sim(2, CharaId.Yumi, 5u);
            for (int round = 0; round < 3; round++)
            {
                sim.P2.Inv = 0f;
                Assert.IsTrue(sim.Damage(1, 0, 999f, false, Vec3.Zero, HitKind.Arrow));
                for (int i = 0; i < 1000 && !sim.MatchOver && sim.RoundOver; i++) sim.Step(FrameInput.Idle);
            }
            Assert.IsTrue(sim.MatchOver);
            MatchResult r = MatchResult.From(sim);
            Assert.IsTrue(r.Won);
            Assert.AreEqual(3, r.MyRounds);
            Assert.AreEqual(0, r.FoeRounds);
            Assert.AreEqual(2, r.Difficulty);
            Assert.AreEqual(CharaId.Yumi, r.Chara);
        }

        // ================= 武器の表 =================

        [Test]
        public void WeaponTable_IsSane()
        {
            Assert.AreEqual(5, WeaponTable.MAX_LV);
            foreach (CharaId c in new[] { CharaId.Ken, CharaId.Yumi })
            {
                WeaponLevel first = WeaponTable.Get(c, 1);
                // 1段目は Web 版と同じ強さで、はじめから使える
                Assert.AreEqual(0, first.Cost);
                Assert.AreEqual(1f, first.DmgMul);
                Assert.AreEqual(0f, first.ReachAdd);
                Assert.AreEqual(1f, first.SpeedMul);
                for (int lv = 2; lv <= WeaponTable.MAX_LV; lv++)
                {
                    WeaponLevel a = WeaponTable.Get(c, lv - 1), b = WeaponTable.Get(c, lv);
                    Assert.Greater(b.Cost, a.Cost, c + " の " + lv + " 段目のポイント");
                    Assert.Greater(b.DmgMul, a.DmgMul, c + " の " + lv + " 段目のダメージ");
                    Assert.GreaterOrEqual(b.ReachAdd, a.ReachAdd);
                    Assert.GreaterOrEqual(b.SpeedMul, a.SpeedMul);
                    Assert.AreNotEqual(a.Name, b.Name);
                }
                // 外の数は収める
                Assert.AreEqual(first.Name, WeaponTable.Get(c, 0).Name);
                Assert.AreEqual(WeaponTable.Get(c, 5).Name, WeaponTable.Get(c, 99).Name);
            }
            // 弓は届く距離を変えない、剣は矢の速さを変えない
            Assert.AreEqual(0f, WeaponTable.Get(CharaId.Yumi, 5).ReachAdd);
            Assert.AreEqual(1f, WeaponTable.Get(CharaId.Ken, 5).SpeedMul);
            Assert.AreEqual("ふつうの強さ", WeaponTable.Describe(CharaId.Ken, 1));
            Assert.AreEqual("斬りのダメージ +16%・届く距離 +0.2", WeaponTable.Describe(CharaId.Ken, 3));
            Assert.AreEqual("矢のダメージ +32%・矢の速さ +20%", WeaponTable.Describe(CharaId.Yumi, 5));
        }

        // ================= 解放と装備 =================

        [Test]
        public void Unlock_GoesInOrder_AndSpendsPoints()
        {
            Profile p = new Profile();
            Assert.AreEqual(300, Progress.NextCost(p, CharaId.Ken));
            Assert.AreEqual(UnlockResult.NotEnoughPoints, Progress.UnlockNext(p, CharaId.Ken));
            Assert.AreEqual(1, Progress.Unlocked(p, CharaId.Ken));

            p.AddPoints(299);
            Assert.AreEqual(UnlockResult.NotEnoughPoints, Progress.UnlockNext(p, CharaId.Ken));
            Assert.AreEqual(299, p.Points, "足りないときは減らない");

            p.AddPoints(1);
            Assert.AreEqual(UnlockResult.Ok, Progress.UnlockNext(p, CharaId.Ken));
            Assert.AreEqual(0, p.Points);
            Assert.AreEqual(2, Progress.Unlocked(p, CharaId.Ken));
            Assert.AreEqual(2, Progress.Equipped(p, CharaId.Ken), "解放したら装備する");
            // 弓は別
            Assert.AreEqual(1, Progress.Unlocked(p, CharaId.Yumi));
            Assert.AreEqual(800, Progress.NextCost(p, CharaId.Ken));
        }

        [Test]
        public void Unlock_AllFive_ThenMax()
        {
            Profile p = new Profile();
            p.AddPoints(300 + 800 + 2000 + 5000);
            for (int lv = 2; lv <= 5; lv++) Assert.AreEqual(UnlockResult.Ok, Progress.UnlockNext(p, CharaId.Yumi));
            Assert.AreEqual(0, p.Points);
            Assert.AreEqual(5, Progress.Unlocked(p, CharaId.Yumi));
            Assert.AreEqual(-1, Progress.NextCost(p, CharaId.Yumi));
            p.AddPoints(99999);
            Assert.AreEqual(UnlockResult.MaxLevel, Progress.UnlockNext(p, CharaId.Yumi));
            Assert.AreEqual(99999, p.Points);
        }

        [Test]
        public void Equip_OnlyUnlockedLevels()
        {
            Profile p = new Profile();
            p.AddPoints(300 + 800);
            Progress.UnlockNext(p, CharaId.Ken);
            Progress.UnlockNext(p, CharaId.Ken);
            Assert.AreEqual(3, Progress.Equipped(p, CharaId.Ken));
            Assert.IsTrue(Progress.Equip(p, CharaId.Ken, 1));
            Assert.AreEqual(1, Progress.Equipped(p, CharaId.Ken));
            Assert.IsFalse(Progress.Equip(p, CharaId.Ken, 4));
            Assert.IsFalse(Progress.Equip(p, CharaId.Ken, 0));
            Assert.AreEqual(1, Progress.Equipped(p, CharaId.Ken));
            // 保存した文字を書きかえて、解放していない段を装備にしても、解放した段までに収まる
            p.Set(Progress.KeyEquipped(CharaId.Ken), 5);
            Assert.AreEqual(3, Progress.Equipped(p, CharaId.Ken));
            p.Set(Progress.KeyUnlocked(CharaId.Ken), 42);
            Assert.AreEqual(5, Progress.Unlocked(p, CharaId.Ken));
        }

        // ================= 試合の中での効き方 =================

        [TestCase(1, 8f)]
        [TestCase(3, 8f * 1.16f)]
        [TestCase(5, 8f * 1.32f)]
        public void Sword_DamageGrowsWithLevel(int lv, float expect)
        {
            Sim sim = ReadySim(CharaId.Ken, lv);
            sim.P1.Pos = new Vec3(-1f, 0f, 0f);
            sim.P2.Pos = new Vec3(1f, 0f, 0f);
            float hp = sim.P2.Hp;
            AttackOnce(sim);
            Assert.AreEqual(expect, hp - sim.P2.Hp, 1e-4f);
        }

        [Test]
        public void Sword_ReachGrowsWithLevel()
        {
            // 2.8 はなれた相手：1段目（届く距離 2.6）は届かない、5段目（3.0）は届く
            foreach (int lv in new[] { 1, 5 })
            {
                Sim sim = ReadySim(CharaId.Ken, lv);
                sim.P1.Pos = new Vec3(-1.4f, 0f, 0f);
                sim.P2.Pos = new Vec3(1.4f, 0f, 0f);
                float hp = sim.P2.Hp;
                AttackOnce(sim);
                if (lv == 1) Assert.AreEqual(hp, sim.P2.Hp, "1段目は届かない");
                else Assert.Less(sim.P2.Hp, hp, "5段目は届く");
            }
        }

        [TestCase(1, 9f, 38f)]
        [TestCase(5, 9f * 1.32f, 38f * 1.2f)]
        public void Bow_ArrowDamageAndSpeedGrowWithLevel(int lv, float dmg, float speed)
        {
            Sim sim = ReadySim(CharaId.Yumi, lv);
            sim.P1.Pos = new Vec3(-6f, 0f, 0f);
            sim.P2.Pos = new Vec3(6f, 0f, 0f);
            AttackOnce(sim);
            Assert.AreEqual(1, sim.Bullets.Count);
            Bullet b = sim.Bullets[0];
            Assert.AreEqual(HitKind.Arrow, b.Kind);
            Assert.AreEqual(dmg, b.Dmg, 1e-4f);
            Assert.AreEqual(speed, b.V.Length, 1e-3f);
        }

        [Test]
        public void Level_DoesNotChangeBashOrAirShot()
        {
            // はたき（近い相手）は 5 のまま
            Sim sim = ReadySim(CharaId.Yumi, 5);
            sim.P1.Pos = new Vec3(-1f, 0f, 0f);
            sim.P2.Pos = new Vec3(1f, 0f, 0f);
            float hp = sim.P2.Hp;
            AttackOnce(sim);
            Assert.AreEqual(Rules.BASH_DMG, hp - sim.P2.Hp, 1e-4f);

            // 空中のチョーク弾は 9 のまま
            Sim air = ReadySim(CharaId.Ken, 5);
            air.P1.Pos = new Vec3(-6f, 3f, 0f);
            air.P1.OnGround = false;
            air.P2.Pos = new Vec3(6f, 0f, 0f);
            AttackOnce(air);
            Assert.AreEqual(1, air.Bullets.Count);
            Assert.AreEqual(Rules.AIR_DMG, air.Bullets[0].Dmg);
            Assert.AreEqual(Rules.AIR_SPEED, air.Bullets[0].V.Length, 1e-3f);
        }

        [Test]
        public void Level_OutOfRange_IsClamped_AndCpuStaysLevelOne()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            sim.SetWeaponLevel(0, 99);
            Assert.AreEqual(5, sim.P1.WeaponLv);
            sim.SetWeaponLevel(0, -3);
            Assert.AreEqual(1, sim.P1.WeaponLv);
            Assert.AreEqual(1, sim.P2.WeaponLv);
        }

        [Test]
        public void Level_SurvivesRoundChange()
        {
            Sim sim = new Sim(1, CharaId.Ken, 1u);
            sim.SetWeaponLevel(0, 4);
            sim.P2.Inv = 0f;
            sim.Damage(1, 0, 999f, false, Vec3.Zero, HitKind.Slash);
            int round = sim.RoundNo;
            for (int i = 0; i < 1000 && sim.RoundNo == round; i++) sim.Step(FrameInput.Idle);
            Assert.AreNotEqual(round, sim.RoundNo);
            Assert.AreEqual(4, sim.P1.WeaponLv);
        }
    }
}
