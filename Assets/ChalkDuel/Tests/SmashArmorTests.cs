using System.Collections.Generic;
using ChalkDuel.Core;
using NUnit.Framework;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// iPhone で触ったあと（2026-12-03）に足した決まりのテスト（docs/thumb-pad-design.md の 10 章）。
    /// A. スマッシュのアーマー、B. 振りかぶり・倍率・指を置いている間は捨てない、C. つかみの数字と練習の相手、D. テンポ。
    /// 新しい入力を使わないときに変わらないことは JsParityTests が見る。
    /// </summary>
    public class SmashArmorTests
    {
        private Sim sim;
        private readonly List<SimEvent> log = new List<SimEvent>();

        /// <summary>「ラウンド 1」を終えて、自分を (0,0,0)（前 = +z）、相手を前 2 の所に置く。相手は外から入力をもらう（何もしない）</summary>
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
            o.Yaw = M.PI;
            p.Inv = o.Inv = 0f;
            p.Stun = o.Stun = 0f;
            p.AtkCd = o.AtkCd = 0f;
            p.Lag = o.Lag = 0f;
            p.OnGround = o.OnGround = true;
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

        private static FrameInput In(GroundMove m, bool hold)
        {
            FrameInput f = new FrameInput();
            f.Move = m;
            f.SmashHold = hold;
            return f;
        }

        private static FrameInput Hold(int stage)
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

        /// <summary>相手（P2）から自分への当たり。combo は剣士の斬りの何段目か（0・1・2）</summary>
        private bool HitMe(HitKind kind, int combo = 0, float dmg = 5f)
        {
            sim.P2.Combo = combo;
            return sim.Damage(0, 1, dmg, false, Vec3.Zero, kind);
        }

        /// <summary>スマッシュをためはじめて、振りかぶりの途中まで進める</summary>
        private void StartCharge()
        {
            Step(In(GroundMove.SmashSide, true));
            Steps(3, Hold(0));
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ためている");
            Assert.AreEqual(Rules.SMASH_ARMOR_HITS, sim.P1.ArmorLeft);
            log.Clear();
        }

        // ---------------- A. アーマー ----------------

        [Test]
        public void Armor_FirstTwoWeakHits_DoNothing_ThirdCancels()
        {
            StartCharge();
            float hp = sim.P1.Hp, ki2 = sim.P2.Ki;
            Assert.IsFalse(HitMe(HitKind.Slash, 0), "斬り1段目");
            Assert.IsFalse(HitMe(HitKind.Slash, 1), "斬り2段目");
            Assert.AreEqual(hp, sim.P1.Hp, "体力は減らない");
            Assert.AreEqual(0f, sim.P1.Stun, "ひるまない");
            Assert.AreEqual(ki2, sim.P2.Ki, "当てた側の気も増えない");
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ためは続く");
            Assert.AreEqual(0, sim.P1.ArmorLeft);
            List<SimEvent> armor = sim.Events.FindAll(e => e.Type == SimEventType.Blocked && e.Reason == BlockReason.Armor);
            Assert.AreEqual(2, armor.Count, "はじいたことを知らせる");
            Assert.AreEqual(1, armor[0].Count, "残りの数");
            Assert.AreEqual(0, armor[1].Count);
            Assert.IsTrue(HitMe(HitKind.Slash, 0), "3回目は当たる");
            Assert.Less(sim.P1.Hp, hp);
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove, "ためが消える");
        }

        [TestCase(HitKind.Bash)]
        [TestCase(HitKind.Air)]
        [TestCase(HitKind.Arrow)]
        public void Armor_OtherWeakHits_AreStopped(HitKind k)
        {
            StartCharge();
            Assert.IsFalse(HitMe(k));
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove);
        }

        [TestCase(HitKind.Tilt, 0)]
        [TestCase(HitKind.Smash, 0)]
        [TestCase(HitKind.DashAttack, 0)]
        [TestCase(HitKind.Line, 0)]
        [TestCase(HitKind.Zigzag, 0)]
        [TestCase(HitKind.Land, 0)]
        [TestCase(HitKind.Slash, 2)]
        public void Armor_StrongHits_CancelAtOnce(HitKind k, int combo)
        {
            StartCharge();
            Assert.IsTrue(HitMe(k, combo), "1 回で当たる");
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove, "ためが消える");
        }

        [Test]
        public void Armor_GrabStillGoesThrough()
        {
            StartCharge();
            FrameInput g = new FrameInput();
            g.GrabStance = true;
            g.GrabTry = true;
            Step(Hold(0), g);
            Assert.IsTrue(sim.P2.Holding, "つかみはアーマーで止まらない");
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
        }

        [Test]
        public void Armor_ResetsEachCharge_AndIsOffAfterTheMoveFires()
        {
            StartCharge();
            Assert.IsFalse(HitMe(HitKind.Slash, 0));
            Assert.AreEqual(1, sim.P1.ArmorLeft);
            // 離して出す
            Steps(Rules.SMASH_WINDUP_FRAMES, FrameInput.Idle);
            Assert.AreNotEqual(GroundMove.None, sim.P1.LastMove);
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
            Assert.Greater(sim.P1.Lag, 0f, "すき");
            Assert.IsTrue(HitMe(HitKind.Slash, 0), "すきの間はアーマーなし");
            // 次のため：また 2 に戻る
            for (int i = 0; i < 300 && (sim.P1.Lag > 0f || sim.P1.AtkCd > 0f || sim.HitStop > 0f || sim.P1.Stun > 0f); i++) Step(FrameInput.Idle);
            Place(new Vec3(0f, 0f, 2f));
            StartCharge();
            Assert.AreEqual(Rules.SMASH_ARMOR_HITS, sim.P1.ArmorLeft);
        }

        // ---------------- B. 振りかぶり・倍率・指を置いている間は捨てない ----------------

        [Test]
        public void Windup_QuickRelease_NoHitUntilFrame12_ThenStage0()
        {
            float hp0 = sim.P2.Hp;
            Step(In(GroundMove.SmashSide, false)); // はじいてすぐ離した
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "すぐ振りかぶりの形に入る");
            for (int i = 1; i < Rules.SMASH_WINDUP_FRAMES; i++)
            {
                Step(FrameInput.Idle);
                Assert.AreEqual(0, Count(SimEventType.GroundMove), i + " 回目にはまだ出ない");
                Assert.AreEqual(hp0, sim.P2.Hp);
            }
            Step(FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove), Rules.SMASH_WINDUP_FRAMES + " 回目に出る");
            Assert.AreEqual(0, sim.P1.LastMoveStage, "段 0");
            Assert.AreEqual(Rules.Move(GroundMove.SmashSide).Dmg, hp0 - sim.P2.Hp, 1e-3f);
        }

        [Test]
        public void Windup_CancelOnlyWhileTheFingerIsDown()
        {
            // 置いている間は取り消せる
            Step(In(GroundMove.SmashSide, true));
            Steps(2, Hold(0));
            FrameInput c = new FrameInput();
            c.SmashCancel = true;
            Step(c);
            Assert.AreEqual(GroundMove.None, sim.P1.SmashMove);
            Assert.AreEqual(1, Count(SimEventType.SmashCancel));
            // 離したあとの振りかぶりは取り消せない
            SetUp();
            Step(In(GroundMove.SmashSide, false));
            Step(FrameInput.Idle);
            Step(c);
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "取り消せない");
            Steps(Rules.SMASH_WINDUP_FRAMES, FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.GroundMove));
        }

        [Test]
        public void StageMul_Table()
        {
            CollectionAssert.AreEqual(new[] { 1.0f, 1.2f, 1.5f, 1.9f }, Rules.SMASH_STAGE_MUL);
            Assert.AreEqual(12, Rules.SMASH_WINDUP_FRAMES);
            Assert.AreEqual(2, Rules.SMASH_ARMOR_HITS);
        }

        [Test]
        public void HeldSmash_DuringLag_IsKept_AndStartsWhenLagEnds()
        {
            sim.P1.Lag = 0.5f; // 前の技のすき
            Step(In(GroundMove.SmashUp, true));
            Assert.AreEqual(GroundMove.SmashUp, sim.P1.BufMove, "覚えている");
            int n = 0;
            while (sim.P1.SmashMove == GroundMove.None && n < 120)
            {
                Step(Hold(0));
                n++;
            }
            Assert.AreEqual(0, Count(SimEventType.MoveDropped), "指を置いている間は捨てない");
            Assert.AreEqual(GroundMove.SmashUp, sim.P1.SmashMove, "すきが終わった回にためはじめる");
            Assert.Greater(n * Rules.STEP_DT, Rules.MOVE_BUFFER, "MOVE_BUFFER より長く待った");
        }

        [Test]
        public void ReleasedSmash_DuringLag_IsDroppedAsBefore()
        {
            sim.P1.Lag = 0.5f;
            Step(In(GroundMove.SmashUp, false));
            Steps((int)(Rules.MOVE_BUFFER / Rules.STEP_DT) + 2, FrameInput.Idle);
            Assert.AreEqual(1, Count(SimEventType.MoveDropped), "離した入力は今までどおり捨てる");
            Assert.AreEqual(GroundMove.None, sim.P1.BufMove);
        }

        [Test]
        public void HeldSmash_DuringStun_IsKept_AndStartsWhenFree_ThenFires()
        {
            // B-4（言い直し）：ひるみ・ほかの技の途中でも、指を置いている間のスマッシュは捨てない
            sim.P1.Stun = 0.5f;
            Step(In(GroundMove.SmashSide, true));
            int n = 0;
            while (sim.P1.SmashMove == GroundMove.None && n < 120)
            {
                Step(Hold(0));
                n++;
            }
            Assert.AreEqual(0, Count(SimEventType.MoveDropped), "ひるみの間も捨てない");
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ひるみが終わった回にためはじめる");
            Assert.Greater(n * Rules.STEP_DT, Rules.MOVE_BUFFER, "MOVE_BUFFER より長く待った");
            Steps(Rules.SMASH_WINDUP_FRAMES, Hold(1));
            Step(FrameInput.Idle); // 離す
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "離したら出る");
            Assert.AreEqual(1, sim.P1.LastMoveStage);
        }

        [Test]
        public void Scenario_A_TwoFoeSlashesDuringCharge_ChargeGoesOn_ThenFires()
        {
            // 通しの確認 (a)：ためている間に相手の斬りを 2 回もらっても、ためは続き、離すと出る（相手は本当に斬る）
            sim.PadRules = true;
            StartCharge();
            float hp = sim.P1.Hp;
            FrameInput atk = new FrameInput();
            atk.Attack = true;
            int slashes = 0;
            for (int i = 0; i < 120 && slashes < 2; i++)
            {
                bool ready = sim.P2.AtkCd <= 0f && sim.HitStop <= 0f;
                sim.P2.Pos = new Vec3(0f, 0f, 2f);
                sim.P2.Vel = Vec3.Zero;
                sim.P2.Yaw = M.PI;
                Step(Hold(2), ready ? atk : FrameInput.Idle);
                if (ready && log.Exists(e => e.Type == SimEventType.Swing && e.Who == 1 && e.Value == slashes)) slashes++;
            }
            Assert.AreEqual(2, slashes, "相手が 2 回斬った");
            Assert.AreEqual(2, log.FindAll(e => e.Type == SimEventType.Blocked && e.Reason == BlockReason.Armor).Count, "2 回ともこらえた");
            Assert.AreEqual(hp, sim.P1.Hp);
            Assert.AreEqual(GroundMove.SmashSide, sim.P1.SmashMove, "ためは続く");
            Step(FrameInput.Idle); // 離す
            Assert.AreEqual(1, Count(SimEventType.GroundMove), "離したら出る");
            Assert.AreEqual(2, sim.P1.LastMoveStage);
        }

        // ---------------- I. 技パッドの決まりでの斬りの数字 ----------------

        [TestCase(true)]
        [TestCase(false)]
        public void PadRules_SlashDamageAndKi(bool padRules)
        {
            sim.PadRules = padRules;
            sim.P1.Ki = 0f;
            FrameInput atk = new FrameInput();
            atk.Attack = true;
            var dmg = new List<float>();
            var ki = new List<float>();
            for (int i = 0; i < 300 && dmg.Count < 3; i++)
            {
                sim.P2.Pos = new Vec3(0f, 0f, 2f);
                sim.P2.Vel = Vec3.Zero;
                sim.P1.Pos = Vec3.Zero;
                sim.P1.Vel = Vec3.Zero;
                sim.P1.Yaw = 0f;
                sim.P2.Inv = 0f;
                bool ready = sim.P1.AtkCd <= 0f && sim.HitStop <= 0f;
                float k0 = sim.P1.Ki;
                Step(ready ? atk : FrameInput.Idle);
                foreach (SimEvent e in sim.Events)
                {
                    if (e.Type != SimEventType.Hit || e.Who != 1) continue;
                    dmg.Add(e.Value);
                    ki.Add(sim.P1.Ki - k0);
                }
            }
            Assert.AreEqual(3, dmg.Count, "3 段とも当たった");
            if (padRules)
            {
                CollectionAssert.AreEqual(new[] { 5f, 5f, 10f }, dmg);
                AreAbout(new[] { 3f, 3f, 6f }, ki);
            }
            else
            {
                CollectionAssert.AreEqual(new[] { 8f, 9f, 15f }, dmg, "決まりを切ると JS のまま");
                AreAbout(new[] { 10f, 10f, 10f }, ki);
            }
        }

        /// <summary>当てた回の気の増え方。その回にひとりでにたまる気（1 回 1/60 秒ぶん）が少し入るので、0.2 までのずれは見ない</summary>
        private static void AreAbout(float[] want, List<float> got)
        {
            Assert.AreEqual(want.Length, got.Count);
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(want[i], got[i], 0.2f, (i + 1) + " 段目の気");
        }

        [Test]
        public void PadRules_OtherHitsStillGive10Ki()
        {
            sim.PadRules = true;
            sim.P2.Ki = 0f;
            Assert.IsTrue(HitMe(HitKind.Tilt));
            Assert.AreEqual(Rules.KI_ON_HIT, sim.P2.Ki);
        }

        [Test]
        public void PadRules_FullSideSmash_BeatsThreeSlashes()
        {
            float smash = Rules.Move(GroundMove.SmashSide).Dmg * Rules.SmashMul(3);
            float slashes = Rules.PAD_SLASH_DMG[0] + Rules.PAD_SLASH_DMG[1] + Rules.PAD_SLASH_DMG[2];
            Assert.AreEqual(32.3f, smash, 1e-3f);
            Assert.AreEqual(20f, slashes);
            Assert.Greater(smash, slashes);
            Assert.IsFalse(new Sim(1, CharaId.Ken, 3u).PadRules, "Core のはじめは切れている（JS と同じ）。Game が入れる");
        }

        // ---------------- C. つかみの数字・練習の相手 ----------------

        [Test]
        public void GrabNumbers()
        {
            Assert.AreEqual(3f, Rules.GRAB_ATTACK_DMG);
            Assert.AreEqual(0.25f, Rules.GRAB_ATTACK_INTERVAL);
            Assert.AreEqual(1.6f, Rules.GRAB_HOLD_MAX);
            Assert.AreEqual(1.0f, Rules.GRAB_CPU_ESCAPE_MUL);
            Assert.AreEqual("0.12.6+pad2+grab2", Rules.VERSION);
        }

        [Test]
        public void PracticeDummy_DoesNotHealWhileHeld_ThenHealsAfter()
        {
            Sim s = new Sim(1, CharaId.Ken, 3u);
            PracticeConfig cfg = new PracticeConfig();
            cfg.Dummy = DummyMode.Stand;
            s.StartPractice(cfg);
            int k = (int)System.Math.Ceiling((Rules.ROUND_INTRO_TIME + 1.3f) / Rules.STEP_DT);
            for (int i = 0; i < k; i++) s.Step(FrameInput.Idle);
            Fighter p = s.P1, o = s.P2;
            p.Pos = Vec3.Zero;
            o.Pos = new Vec3(0f, 0f, 2f);
            p.Yaw = 0f;
            p.Lag = p.AtkCd = 0f;
            FrameInput g = new FrameInput();
            g.GrabStance = true;
            g.GrabTry = true;
            s.Step(g);
            Assert.IsTrue(p.Holding);
            o.Hp = o.MaxHp - 20f;
            // 持っている間（PRACTICE_HEAL_WAIT より長い）：体力は戻らない
            int n = 0;
            while (p.Holding && n < 200)
            {
                s.Step(FrameInput.Idle);
                n++;
                if (p.Holding) Assert.AreEqual(o.MaxHp - 20f, o.Hp, "つかまれている間は戻さない（" + n + " 回目）");
            }
            Assert.Greater(n * Rules.STEP_DT, Rules.PRACTICE_HEAL_WAIT, "PRACTICE_HEAL_WAIT より長く持った");
            // 離れてから PRACTICE_HEAL_WAIT で戻る
            for (int i = 0; i < (int)((Rules.PRACTICE_HEAL_WAIT + 0.1f) / Rules.STEP_DT); i++) s.Step(FrameInput.Idle);
            Assert.AreEqual(o.MaxHp, o.Hp);
        }

        // ---------------- D. テンポ ----------------

        [Test]
        public void Tempo_OnlyChangesHowManySteps_NotTheAnswer()
        {
            // 本当の 1 秒（60 コマ × 1/60 秒）で進む回数：テンポ 1.0 なら 60 回、0.8 なら 48 回
            Assert.AreEqual(60, StepsIn(1.0f, 60));
            Assert.AreEqual(48, StepsIn(0.8f, 60));
            Assert.AreEqual(36, StepsIn(0.6f, 60));
            Assert.AreEqual(StepClock.TEMPO_MIN, StepClock.Clamp(0.1f));
            Assert.AreEqual(StepClock.TEMPO_MAX, StepClock.Clamp(2f));
            Assert.AreEqual(0.8f, StepClock.TEMPO_DEFAULT);

            // 同じ入力を同じ回数だけ進めれば、テンポが何でも Core の答えは同じ（Core はテンポを知らない）
            ulong a = Run(1.0f, 240), b = Run(0.8f, 240);
            Assert.AreEqual(a, b);
        }

        /// <summary>本当の時間 1/60 秒のコマを frames 回まわしたときに Core を進める回数（GameRoot.Update と同じ式）</summary>
        private static int StepsIn(float tempo, int frames)
        {
            float acc = 0f;
            int n = 0;
            for (int i = 0; i < frames; i++)
            {
                acc = StepClock.Accumulate(acc, Rules.STEP_DT, tempo, 5);
                while (acc >= Rules.STEP_DT - 1e-6f)
                {
                    acc -= Rules.STEP_DT;
                    n++;
                }
            }
            return n;
        }

        /// <summary>テンポ tempo の時計で、Core を steps 回進めた答え（ハッシュ）</summary>
        private static ulong Run(float tempo, int steps)
        {
            Sim s = new Sim(1, CharaId.Ken, 11u);
            float acc = 0f;
            int n = 0, guard = 0;
            while (n < steps && guard++ < 10000)
            {
                acc = StepClock.Accumulate(acc, Rules.STEP_DT, tempo, 5);
                while (acc >= Rules.STEP_DT - 1e-6f && n < steps)
                {
                    acc -= Rules.STEP_DT;
                    FrameInput f = new FrameInput();
                    f.Mx = (n / 30) % 2 == 0 ? 0.7f : -0.4f;
                    f.Mz = 0.5f;
                    f.Attack = n % 17 == 0;
                    s.Step(f);
                    n++;
                }
            }
            return s.StateHash();
        }
    }
}
