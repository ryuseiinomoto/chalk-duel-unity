using ChalkDuel.Core;

namespace ChalkDuel.Tests
{
    /// <summary>
    /// JS（Web 版 v0.12.6 の index.html）と同じ場面を Core で動かす道具。
    /// 答えの数は、index.html の updateFighter・damage・cpuInput・update などをそのまま node で動かして出した（1コマ 1/60 秒）。
    /// node 側の台本（見た目・音・記録を止めて、Math.random を Rng と同じ xorshift32 にしたもの）は、このファイルと同じ手順で動かした。
    /// 台本はリポジトリに入れていない（2026-12-03 の作業用の一時ファイル）。
    ///
    /// ずれを生まないための決まり：
    ///  - 「ラウンド N」の終わり（1.3 秒 = 78 回ちょうど）とヒットストップの終わり（0.05 秒 = 3 回ちょうど）は、
    ///    float（C#）と double（JS）で 1 回ずれることがある。なので、
    ///    ・ラウンドの表示が終わってから2人の状態をそろえ直す（AfterIntro・Place）
    ///    ・入力は「ヒットストップで止まっていない回」だけを数えてわたす（StepActive）
    /// </summary>
    internal static class JsScenario
    {
        public const float HALF_PI = M.PI / 2f;

        /// <summary>「ラウンド N」の表示が終わるまで、何もしない入力で進める</summary>
        public static Sim AfterIntro(int difficulty, CharaId p1Chara, uint seed, bool cpuP2)
        {
            Sim sim = new Sim(difficulty, p1Chara, CharaId.Ken, seed, cpuP2);
            for (int i = 0; i < 200 && sim.RoundTimer > 0f; i++) sim.Step(FrameInput.Idle);
            // 表示が終わった回に CPU が技を出していることがあるので消す（JS: clearShots）
            sim.Bullets.Clear();
            sim.Bolts.Clear();
            return sim;
        }

        /// <summary>キャラを決まった状態にする（速さ 0、気 50、無敵なし、地面の上）</summary>
        public static void Place(Fighter f, float x, float z, float yaw)
        {
            f.Pos = new Vec3(x, 0f, z);
            f.Vel = Vec3.Zero;
            f.Yaw = yaw;
            f.Ki = 50f;
            f.Inv = 0f;
            f.OnGround = true;
            f.UsedBig = false;
            f.BigJump = false;
            f.AtkCd = 0f;
            f.Combo = 0;
            f.ComboT = 0f;
            f.Swing = 0f;
            f.DashT = 0f;
            f.DashCd = 0f;
            f.Stun = 0f;
            f.Shield = 0f;
            f.AirCd = 0f;
            f.Charging = false;
        }

        /// <summary>CPU の考えを、はじめの状態にもどす</summary>
        public static void ResetAi(Fighter f)
        {
            f.Ai.T = 0f;
            f.Ai.Mx = 0f;
            f.Ai.Mz = 0f;
            f.Ai.ChargeT = 0f;
            f.Ai.Strafe = 1f;
        }

        /// <summary>ヒットストップの間は何もしない入力で進め、止まっていない回に入力をわたす</summary>
        public static void StepActive(Sim sim, FrameInput fi)
        {
            for (int i = 0; i < 20 && sim.HitStop > 0f; i++) sim.Step(FrameInput.Idle);
            sim.Step(fi);
        }

        public static FrameInput Press(bool attack = false, bool jump = false, bool dash = false)
        {
            FrameInput fi = new FrameInput();
            fi.Attack = attack;
            fi.Jump = jump;
            fi.Dash = dash;
            return fi;
        }

        public static FrameInput Stroke(GestureType type)
        {
            FrameInput fi = new FrameInput();
            fi.HasStroke = true;
            fi.StrokeType = type;
            return fi;
        }

        /// <summary>A：ジャンプ → 空中でもう一回（大ジャンプ）→ 着地で近くの相手に 14</summary>
        public static float[] JumpAndBigLand()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -8f, 0f, HALF_PI);
            Place(sim.P2, -6f, 0f, -HALF_PI);
            float y10 = 0f;
            int land = -1;
            for (int i = 0; i < 300; i++)
            {
                StepActive(sim, Press(jump: i == 0 || i == 20));
                if (i == 10) y10 = sim.P1.Pos.y;
                if (i > 0 && sim.P1.OnGround) { land = i; break; }
            }
            return new[] { y10, land, sim.P1.Ki, sim.P2.Hp, sim.P2.Vel.x, sim.P2.Vel.y, sim.P1.Pos.x };
        }

        /// <summary>B：剣士の3連コンボ（20 回ごとに攻撃）</summary>
        public static float[] SlashCombo()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -1f, 0f, HALF_PI);
            Place(sim.P2, 1f, 0f, -HALF_PI);
            float[] r = new float[8];
            for (int i = 0; i < 60; i++)
            {
                StepActive(sim, Press(attack: i == 0 || i == 20 || i == 40));
                if (i == 0) r[0] = sim.P2.Hp;
                if (i == 20) r[1] = sim.P2.Hp;
                if (i == 40) r[2] = sim.P2.Hp;
            }
            r[3] = sim.P2.Pos.x;
            r[4] = sim.P2.Pos.y;
            r[5] = sim.P2.Vel.x;
            r[6] = sim.P1.Pos.x;
            r[7] = sim.P1.Ki;
            return r;
        }

        /// <summary>C：弓使いの矢（相手の動きを 50% 先読み）。撃った直後の矢の速さと、当たった回</summary>
        public static float[] ArrowLead()
        {
            Sim sim = AfterIntro(1, CharaId.Yumi, 1u, false);
            Place(sim.P1, -6f, 0f, HALF_PI);
            Place(sim.P2, 0f, 0f, -HALF_PI);
            sim.P2.Vel = new Vec3(0f, 0f, 5f);
            StepActive(sim, Press(attack: true));
            Bullet b = sim.Bullets[0];
            float[] r = { b.V.x, b.V.y, b.V.z, sim.P1.Vel.x, -1f, 0f };
            for (int i = 1; i < 60; i++)
            {
                StepActive(sim, FrameInput.Idle);
                if (sim.P2.Hp < sim.P2.MaxHp) { r[4] = i; break; }
            }
            r[5] = sim.P2.Hp;
            return r;
        }

        /// <summary>D：弓使いのはたき（近いとき）。はたいた直後の相手の速さ</summary>
        public static float[] Bash()
        {
            Sim sim = AfterIntro(1, CharaId.Yumi, 1u, false);
            Place(sim.P1, -1f, 0f, 0f);
            Place(sim.P2, 1f, 0f, -HALF_PI);
            StepActive(sim, Press(attack: true));
            return new[] { sim.P2.Hp, sim.P2.Vel.x, sim.P2.Vel.y, sim.P2.Vel.z, sim.P1.Yaw, sim.P1.AtkCd };
        }

        /// <summary>E：チョーク砲を相手のシールドがはね返して、自分に当たる</summary>
        public static float[] ShieldReflect()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -6f, 0f, HALF_PI);
            Place(sim.P2, 2f, 0f, -HALF_PI);
            sim.P1.Ki = 100f;
            sim.P2.Shield = Rules.SHIELD_TIME;
            int hitAt = -1;
            for (int i = 0; i < 90; i++)
            {
                StepActive(sim, i == 0 ? Stroke(GestureType.Line) : FrameInput.Idle);
                if (hitAt < 0 && sim.P1.Hp < sim.P1.MaxHp) hitAt = i;
            }
            return new[] { hitAt, sim.P1.Hp, sim.P1.Ki, sim.P2.Ki, sim.P1.Pos.x, sim.P1.Vel.x };
        }

        /// <summary>F：いなずま（出した瞬間の相手の位置に落ちる）</summary>
        public static float[] Bolt()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -6f, 0f, HALF_PI);
            Place(sim.P2, 2f, 3f, -HALF_PI);
            sim.P1.Ki = 100f;
            int hitAt = -1;
            for (int i = 0; i < 70; i++)
            {
                StepActive(sim, i == 0 ? Stroke(GestureType.Zigzag) : FrameInput.Idle);
                if (hitAt < 0 && sim.P2.Hp < sim.P2.MaxHp) hitAt = i;
            }
            return new[] { hitAt, sim.P2.Hp, sim.P1.Ki, sim.Bolts.Count };
        }

        /// <summary>G：ため 60 回（気 0 から）→ 描きながら右へ歩く 30 回（ゆっくり再生）</summary>
        public static float[] ChargeThenDraw()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -6f, 0f, HALF_PI);
            Place(sim.P2, 6f, 0f, -HALF_PI);
            sim.P1.Ki = 0f;
            float kiAfterCharge = 0f;
            for (int i = 0; i < 90; i++)
            {
                FrameInput fi = new FrameInput();
                if (i < 60) fi.Charge = true;
                else
                {
                    fi.Mx = 1f;
                    fi.Drawing = true;
                }
                StepActive(sim, fi);
                if (i == 59) kiAfterCharge = sim.P1.Ki;
            }
            return new[] { kiAfterCharge, sim.P1.Ki, sim.TimeScale, sim.P1.Pos.x, sim.P1.Vel.x };
        }

        /// <summary>I：空中のチョーク弾（ジャンプして 10 回目に攻撃）。撃った直後の弾の速さと、当たった回</summary>
        public static float[] AirShot()
        {
            Sim sim = AfterIntro(1, CharaId.Ken, 1u, false);
            Place(sim.P1, -5f, 0f, HALF_PI);
            Place(sim.P2, 3f, 2f, -HALF_PI);
            float[] r = { 0f, 0f, 0f, -1f, 0f, 0f };
            for (int i = 0; i < 60; i++)
            {
                StepActive(sim, Press(jump: i == 0, attack: i == 10));
                if (i == 10)
                {
                    Bullet b = sim.Bullets[0];
                    r[0] = b.V.x;
                    r[1] = b.V.y;
                    r[2] = b.V.z;
                    r[5] = sim.P1.Yaw;
                }
                if (r[3] < 0f && sim.P2.Hp < sim.P2.MaxHp) r[3] = i;
            }
            r[4] = sim.P2.Hp;
            return r;
        }

        /// <summary>H：CPU（何もしない自分を相手に）。乱数の状態・CPU の位置・気・自分の体力</summary>
        public static float[] CpuTrace(int difficulty, uint seed, int steps, out uint rngState)
        {
            Sim sim = AfterIntro(difficulty, CharaId.Ken, seed, true);
            Place(sim.P1, -8f, 0f, HALF_PI);
            Place(sim.P2, 8f, 0f, -HALF_PI);
            ResetAi(sim.P2);
            for (int i = 0; i < steps; i++) StepActive(sim, FrameInput.Idle);
            rngState = sim.Rng.State;
            return new[] { sim.P2.Pos.x, sim.P2.Pos.z, sim.P2.Ki, sim.P1.Hp, sim.Score[1] };
        }
    }
}
