namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        // ================= つかみ（JS にない）=================
        // 新しい入力（FrameInput.GrabStance・GrabTry・GrabCancel）を使わなければ、ここは呼ばれない（つかみの状態もずっと初めの値のまま）。
        //
        // 決まり（数字は Rules の GRAB_* と THROWS。全部仮）:
        //  - 構え：GrabStance の間。歩きが遅くなり（GRAB_STANCE_SPEED_MUL）、相手の方を向く。攻撃・ため・技パッドの技は出ない
        //  - つかむ：GrabTry の回にすぐ当たりを決める（出るまでの間はない）。正面の近い相手（GRAB_REACH・GRAB_ANGLE・MELEE_DY）。
        //    構えの間は相手を向くが、当たりはその回の向きで見る（向きを変える前に決める）。
        //    シールド・ため中の相手にも通る（シールドは消え、ためは取り消し）。ダッシュ中・空中・無敵中の相手には当たらない
        //  - 動けないとき（ひるみ・すき・空中・ダッシュ中・スマッシュのため中・攻撃の間）につまんだら Rules.MOVE_BUFFER 秒まで覚えておく
        //  - 外したら GRAB_MISS_LAG のすき。構えの取り消しは GRAB_CANCEL_LAG のすき
        //  - 持っている間：持っている側は歩かない。持たれている側は動けない（自分の前 GRAB_HOLD_DIST に置く）
        //  - 持っていられるのは GRAB_HOLD_MAX 秒（ヒットストップの間は減らない。つかみ攻撃のヒットストップのぶんは先に減らす）
        //  - 投げ：つかんだあとスティックが一度まん中（GRAB_STICK_CENTER より小さい）に戻ってから、GRAB_THROW_STICK 以上に倒した向き。
        //    持っている側の向き（相手の方）から見て前・後ろ・左・右に丸める。後ろ投げは2人の位置を入れかえてから投げる
        //  - つかみ攻撃：タップ（Attack か技パッドの Jab）。GRAB_ATTACK_INTERVAL 秒（本当の時間）に1回まで
        //  - ふりほどき：人が動かす側は、タップ1回・スティックの向きが変わった1回ごとに GRAB_ESCAPE_STEP 秒へらす。
        //    CPU・練習の相手（外から入力をもらっていない側）は、時間が GRAB_CPU_ESCAPE_MUL 倍の速さで減る

        /// <summary>
        /// 外から入力をもらっていない側か（CPU・練習の相手・止まったままの相手）。つかまれたとき一定の速さでふりほどく。
        /// 戦う人数（Fighters.Length）ぶん。コンストラクタで作り、StepCore のはじめに決める（2対2 の番号 2・3 はいつも CPU なので true）
        /// </summary>
        private readonly bool[] autoInput;

        /// <summary>
        /// UpdateFighter から、つかみに関係する入力・状態があるときだけ呼ぶ。
        /// true なら、このキャラのこの回の動きはここで終わり（UpdateFighter はすぐ戻る）。
        /// </summary>
        private bool UpdateGrab(Fighter f, Fighter o, ref FighterInput inp, bool busy, float dt)
        {
            if (f.Holding)
            {
                UpdateHolding(f, o, inp, dt);
                return true;
            }
            if (f.Held)
            {
                UpdateHeld(f, o, inp);
                return true;
            }

            // 構え
            bool stance = inp.GrabStance && !RoundOver;
            if (stance != f.GrabStance)
            {
                f.GrabStance = stance;
                SimEvent e = SimEvent.Make(SimEventType.GrabStance, f.Id, f.Pos);
                e.Value = stance ? 1f : 0f;
                Emit(e);
                if (stance && f.SmashMove != GroundMove.None) CancelSmash(f);
            }
            if (f.GrabStance)
            {
                // 構えの間は攻撃・ため・技を出さない
                inp.Attack = false;
                inp.Charge = false;
                inp.SmashHold = false;
                f.BufMove = GroundMove.None;
                f.BufT = 0f;
            }

            // つまむ（動けなければ少し覚えておく）
            if (inp.GrabTry) f.GrabBufT = Rules.MOVE_BUFFER;
            if (f.GrabBufT > 0f)
            {
                if (CanGrab(f, busy))
                {
                    f.GrabBufT = 0f;
                    if (TryGrab(f, o, inp)) return true;
                }
                else
                {
                    f.GrabBufT -= dt;
                    if (f.GrabBufT <= 0f)
                    {
                        f.GrabBufT = 0f;
                        Emit(SimEvent.Make(SimEventType.GrabDropped, f.Id, f.Pos));
                    }
                }
            }
            else if (inp.GrabCancel)
            {
                f.Lag = M.Max(f.Lag, Rules.GRAB_CANCEL_LAG);
                f.AtkCd = M.Max(f.AtkCd, Rules.GRAB_CANCEL_LAG);
                Emit(SimEvent.Make(SimEventType.GrabCancel, f.Id, f.Pos));
            }
            return false;
        }

        /// <summary>いまつかみを出せるか</summary>
        private bool CanGrab(Fighter f, bool busy)
        {
            return !busy && !RoundOver && f.Lag <= 0f && f.AtkCd <= 0f && f.OnGround && f.DashT <= 0f && f.SmashMove == GroundMove.None && f.PendMove == GroundMove.None;
        }

        /// <summary>つかみの当たりを決める。つかめたら true</summary>
        private bool TryGrab(Fighter f, Fighter o, FighterInput inp)
        {
            float toO = M.Atan2(o.Pos.x - f.Pos.x, o.Pos.z - f.Pos.z);
            float dO = Vec3.Distance(f.Pos, o.Pos);
            float da = M.Abs(M.WrapAngle(toO - f.Yaw));
            BlockReason why = BlockReason.None;
            bool hit = false;
            if (IsAbsent(o)) why = BlockReason.NoTarget; // 練習の相手なし（JS にない）：必ず外れる
            else if (!(dO < Rules.GRAB_REACH && da < Rules.GRAB_ANGLE && M.Abs(o.Pos.y - f.Pos.y) < Rules.MELEE_DY)) why = BlockReason.OutOfReach;
            else if (o.Ko || o.InGrab) why = BlockReason.None;
            else if (o.Inv > 0f) why = BlockReason.Invincible;
            else if (o.DashT > 0f) why = BlockReason.Dash;
            else if (!o.OnGround) why = BlockReason.Airborne;
            else hit = true;

            if (!hit)
            {
                f.Lag = M.Max(f.Lag, Rules.GRAB_MISS_LAG);
                f.AtkCd = M.Max(f.AtkCd, Rules.GRAB_MISS_LAG);
                f.Combo = 0;
                f.ComboT = 0f;
                SimEvent e = SimEvent.Make(SimEventType.GrabMiss, f.Id, f.Pos);
                e.Other = o.Id;
                e.Reason = why;
                e.Value = dO;
                Emit(e);
                return false;
            }
            StartHold(f, o, inp, toO, dO);
            return true;
        }

        /// <summary>つかめた：2人を「持っている・持たれている」にする</summary>
        private void StartHold(Fighter f, Fighter o, FighterInput inp, float toO, float dO)
        {
            f.Holding = true;
            o.Held = true;
            f.HoldLeft = Rules.GRAB_HOLD_MAX;
            o.HoldLeft = Rules.GRAB_HOLD_MAX;
            // このつかみの記録（ログ用）
            f.GrabStep = StepCount;
            f.GrabAtkStep = 0;
            f.GrabAttacks = 0;
            f.LastThrow = ThrowDir.None;
            f.GrabThrowTime = -1f;
            f.GrabHoldTime = -1f;
            f.LastGrabEnd = GrabEndReason.None;
            // つかんだ瞬間に倒していた向きでは投げない。まん中なら、もう投げられる
            f.GrabStickArmed = M.Hypot(inp.Mx, inp.Mz) < Rules.GRAB_STICK_CENTER;
            f.GrabRecenterTime = f.GrabStickArmed ? 0f : -1f;
            // 持っている側
            f.GrabStance = false;
            f.GrabBufT = 0f;
            f.Yaw = toO;
            f.Vel = Vec3.Zero;
            f.Swing = 0f;
            f.Combo = 0;
            f.ComboT = 0f;
            f.Charging = false;
            f.ChargeStage = 0;
            f.BufMove = GroundMove.None;
            f.BufT = 0f;
            // 持たれている側：シールドは消え、ため・スマッシュのため・先に入れた技は取り消し
            if (o.SmashMove != GroundMove.None) CancelSmash(o);
            InterruptPending(o); // 「出るまで」の間の技は出ない（墨）
            o.Charging = false;
            o.ChargeStage = 0;
            o.Shield = 0f;
            o.Swing = 0f;
            o.Combo = 0;
            o.ComboT = 0f;
            o.DashAtkT = 0f;
            o.BufMove = GroundMove.None;
            o.BufT = 0f;
            o.PendingAttack = false;
            o.PendingGrab = false;
            o.PendingGrabCancel = false;
            o.GrabBufT = 0f;
            o.GrabStance = false;
            o.EscapeInputs = 0;
            o.EscSector = -2;
            PinHeld(f, o);
            HitStop = M.Max(HitStop, Rules.HitStopFrames(Rules.GRAB_HITSTOP_FRAMES));
            SimEvent e = SimEvent.Make(SimEventType.GrabHit, f.Id, f.Pos);
            e.Other = o.Id;
            e.Value = dO;
            Emit(e);
        }

        /// <summary>持っている側の1回</summary>
        private void UpdateHolding(Fighter f, Fighter o, FighterInput inp, float dt)
        {
            f.Charging = false;
            f.ChargeStage = 0;
            f.GrabStance = false;
            f.GrabBufT = 0f;
            bool tap = inp.Attack || f.BufMove == GroundMove.Jab;
            f.BufMove = GroundMove.None; // 持っている間はタップのつかみ攻撃だけ。ほかの技は捨てる
            f.BufT = 0f;
            f.HoldLeft -= dt * (autoInput[o.Id] ? Rules.GRAB_CPU_ESCAPE_MUL : 1f);

            // 投げ：一度まん中に戻してから倒した向き
            float mag = M.Hypot(inp.Mx, inp.Mz);
            if (!f.GrabStickArmed)
            {
                if (mag < Rules.GRAB_STICK_CENTER)
                {
                    f.GrabStickArmed = true;
                    f.GrabRecenterTime = GrabSecs(f);
                }
            }
            else if (mag >= Rules.GRAB_THROW_STICK)
            {
                DoThrow(f, o, ThrowDirOf(f, inp.Mx, inp.Mz));
                return;
            }

            if (tap) GrabAttack(f, o);
            if (!f.Holding) return; // KO で終わった
            if (f.HoldLeft <= 0f)
            {
                EndHold(f, o, BreakReason(o));
                return;
            }
            o.HoldLeft = f.HoldLeft;
            f.Vel = Vec3.Zero;
            PinHeld(f, o);
        }

        /// <summary>持たれている側の1回（動けない。ふりほどきの操作だけ見る）</summary>
        private void UpdateHeld(Fighter f, Fighter o, FighterInput inp)
        {
            f.Charging = false;
            f.ChargeStage = 0;
            f.GrabStance = false;
            f.GrabBufT = 0f;
            bool tap = inp.Attack || f.BufMove == GroundMove.Jab;
            f.BufMove = GroundMove.None;
            f.BufT = 0f;
            if (!autoInput[f.Id])
            {
                // ガチャガチャ：スティックを4つの向きに分け、倒した向きが変わったら1回（まん中から倒したのも1回）。
                // つかまれた瞬間に倒していた向きは数えない（はじめの1回は向きを覚えるだけ）
                int sec = EscapeSector(inp.Mx, inp.Mz, f.EscSector);
                bool turned = f.EscSector != -2 && sec >= 0 && sec != f.EscSector;
                f.EscSector = sec;
                if (tap) EscapeInput(f, o);
                if (turned) EscapeInput(f, o);
            }
            f.HoldLeft = o.HoldLeft;
            if (o.HoldLeft <= 0f)
            {
                EndHold(o, f, BreakReason(f));
                return;
            }
            PinHeld(o, f);
        }

        /// <summary>ふりほどきの操作1回</summary>
        private void EscapeInput(Fighter f, Fighter o)
        {
            o.HoldLeft -= Rules.GRAB_ESCAPE_STEP;
            f.HoldLeft = o.HoldLeft;
            f.EscapeInputs++;
            SimEvent e = SimEvent.Make(SimEventType.EscapeInput, f.Id, f.Pos);
            e.Other = o.Id;
            e.Value = f.HoldFrac;
            Emit(e);
        }

        /// <summary>スティックの向き（4つ）。まん中は -1、あいだ（まん中とも倒したとも言えない）は前のまま</summary>
        private static int EscapeSector(float mx, float mz, int prev)
        {
            float m = M.Hypot(mx, mz);
            if (m >= Rules.GRAB_ESCAPE_STICK)
            {
                float a = M.Atan2(mx, mz);
                int s = (int)M.Floor((a + M.PI / 4f) / (M.PI / 2f));
                return ((s % 4) + 4) % 4;
            }
            if (m < Rules.GRAB_STICK_CENTER) return -1;
            return prev == -2 ? -1 : prev;
        }

        /// <summary>時間が来て終わったときのわけ</summary>
        private GrabEndReason BreakReason(Fighter held)
        {
            return held.EscapeInputs > 0 || autoInput[held.Id] ? GrabEndReason.Escaped : GrabEndReason.Timeout;
        }

        /// <summary>つかみ攻撃（GRAB_ATTACK_INTERVAL より短い間のタップは何もしない）</summary>
        private void GrabAttack(Fighter f, Fighter o)
        {
            int need = (int)(Rules.GRAB_ATTACK_INTERVAL / Rules.STEP_DT + 0.5f);
            if (f.GrabAttacks > 0 && StepCount - f.GrabAtkStep < need) return;
            f.GrabAtkStep = StepCount;
            f.GrabAttacks++;
            // ヒットストップで止まるぶん、持っていられる時間を先に減らす（つかみ攻撃で持つ時間がのびないように）
            f.HoldLeft -= Rules.GRAB_ATTACK_HITSTOP_FRAMES * Rules.STEP_DT;
            o.HoldLeft = f.HoldLeft;
            SimEvent e = SimEvent.Make(SimEventType.GrabAttack, f.Id, o.Pos);
            e.Other = o.Id;
            e.Value = f.GrabAttacks;
            Emit(e);
            if (Damage(o.Id, f.Id, Rules.GRAB_ATTACK_DMG, false, Vec3.Zero, HitKind.GrabAttack))
                HitStop = Rules.HitStopFrames(Rules.GRAB_ATTACK_HITSTOP_FRAMES);
        }

        /// <summary>スティック（世界の向き）→ 持っている側の向きから見た前・後ろ・左・右</summary>
        private static ThrowDir ThrowDirOf(Fighter f, float mx, float mz)
        {
            float fx = M.Sin(f.Yaw), fz = M.Cos(f.Yaw);
            float fwd = mx * fx + mz * fz;
            float right = mx * fz - mz * fx; // 前が +z のとき右は +x
            if (M.Abs(fwd) >= M.Abs(right)) return fwd >= 0f ? ThrowDir.Forward : ThrowDir.Back;
            return right > 0f ? ThrowDir.Right : ThrowDir.Left;
        }

        /// <summary>投げる</summary>
        private void DoThrow(Fighter f, Fighter o, ThrowDir d)
        {
            float fx = M.Sin(f.Yaw), fz = M.Cos(f.Yaw);
            float dx, dz;
            switch (d)
            {
                case ThrowDir.Back:
                    {
                        // 2人の位置を入れかえ、持っていた側は振り向く。相手は元の自分の場所の向こうへ飛ぶ
                        Vec3 a = f.Pos;
                        f.Pos = new Vec3(o.Pos.x, f.Pos.y, o.Pos.z);
                        o.Pos = new Vec3(a.x, o.Pos.y, a.z);
                        f.Yaw = M.WrapAngle(f.Yaw + M.PI);
                        dx = -fx;
                        dz = -fz;
                        break;
                    }
                case ThrowDir.Right:
                    dx = fz;
                    dz = -fx;
                    break;
                case ThrowDir.Left:
                    dx = -fz;
                    dz = fx;
                    break;
                default:
                    dx = fx;
                    dz = fz;
                    break;
            }
            f.LastThrow = d;
            f.GrabThrowTime = GrabSecs(f);
            EndHold(f, o, GrabEndReason.Thrown);
            f.Vel = Vec3.Zero;
            f.Lag = M.Max(f.Lag, Rules.GRAB_THROW_LAG);
            f.AtkCd = M.Max(f.AtkCd, Rules.GRAB_THROW_LAG);
            SimEvent e = SimEvent.Make(SimEventType.Throw, f.Id, f.Pos);
            e.Other = o.Id;
            e.Throw = d;
            e.Value = f.GrabThrowTime;
            Emit(e);
            o.Vel = Vec3.Zero;
            o.Yaw = M.Atan2(-dx, -dz);
            ThrowSpec s = Rules.Throw(d);
            Vec3 kb = new Vec3(dx * s.Kb, s.Up, dz * s.Kb);
            if (Damage(o.Id, f.Id, s.Dmg, true, kb, HitKind.Throw) && !o.Ko && !o.OnGround) o.ThrownDir = d;
        }

        /// <summary>つかみを終える（投げ・時間切れ・ふりほどき・KO・攻撃を受けた）</summary>
        private void EndHold(Fighter holder, Fighter held, GrabEndReason reason)
        {
            holder.Holding = false;
            held.Held = false;
            holder.HoldLeft = 0f;
            held.HoldLeft = 0f;
            held.EscSector = -2;
            holder.LastGrabEnd = reason;
            holder.GrabHoldTime = GrabSecs(holder);
            if (reason == GrabEndReason.Thrown) return;
            held.Stun = 0f; // つかみ攻撃のひるみは残さない（ふりほどいたらすぐ動ける）
            if (reason == GrabEndReason.Timeout || reason == GrabEndReason.Escaped)
            {
                // 少し離す。持っていた側にはすき
                float fx = M.Sin(holder.Yaw), fz = M.Cos(holder.Yaw);
                held.Vel = new Vec3(fx * Rules.GRAB_BREAK_PUSH, 0f, fz * Rules.GRAB_BREAK_PUSH);
                holder.Vel = new Vec3(-fx * Rules.GRAB_BREAK_PUSH * 0.5f, 0f, -fz * Rules.GRAB_BREAK_PUSH * 0.5f);
                holder.Lag = M.Max(holder.Lag, Rules.GRAB_BREAK_LAG);
                holder.AtkCd = M.Max(holder.AtkCd, Rules.GRAB_BREAK_LAG);
            }
            SimEvent e = SimEvent.Make(SimEventType.GrabBreak, holder.Id, held.Pos);
            e.Other = held.Id;
            e.GrabEnd = reason;
            e.Value = holder.GrabHoldTime;
            Emit(e);
        }

        /// <summary>持たれている側を、持っている側の前に置く（アリーナの外には出さない）</summary>
        private static void PinHeld(Fighter holder, Fighter held)
        {
            float x = holder.Pos.x + M.Sin(holder.Yaw) * Rules.GRAB_HOLD_DIST;
            float z = holder.Pos.z + M.Cos(holder.Yaw) * Rules.GRAB_HOLD_DIST;
            float r = M.Hypot(x, z);
            float lim = Rules.R - Rules.ARENA_MARGIN;
            if (r > lim)
            {
                x *= lim / r;
                z *= lim / r;
            }
            held.Pos = new Vec3(x, 0f, z);
            held.Vel = Vec3.Zero;
            held.OnGround = true;
            held.Yaw = M.WrapAngle(holder.Yaw + M.PI);
        }

        /// <summary>つかんでからの本当の秒（ヒットストップもふくむ）</summary>
        private float GrabSecs(Fighter holder)
        {
            return (StepCount - holder.GrabStep) * Rules.STEP_DT;
        }

        /// <summary>
        /// つかみの相手。手元の確認用（local/try-all）で足した：2対2 では相手が「1 - 自分」と決まらないので、
        /// 相手チームでつかみの中にいるキャラをさがす（いなければ、ねらっている相手）。1対1 では今までと同じ相手になる
        /// </summary>
        private Fighter GrabPartner(Fighter t)
        {
            if (TeamSize == 1) return Fighters[1 - t.Id];
            for (int i = 0; i < Fighters.Length; i++)
            {
                Fighter g = Fighters[i];
                if (g != t && TeamOf(g.Id) != TeamOf(t.Id) && g.InGrab) return g;
            }
            return FoeOf(t);
        }

        /// <summary>KO されたキャラのつかみの状態を片づける（KnockOut から）</summary>
        private void GrabOnKo(Fighter t)
        {
            Fighter o = GrabPartner(t);
            t.GrabStance = false;
            t.ThrownDir = ThrowDir.None; // KO されたキャラは地面に落ちない（JS と同じく浮いたまま）ので ThrowLand は出さない
            if (t.Holding) EndHold(t, o, GrabEndReason.Ko);
            else if (t.Held) EndHold(o, t, GrabEndReason.Ko);
        }

        /// <summary>持っている側が攻撃を受けた（Damage から）。つかみは終わる</summary>
        private void GrabOnDamaged(Fighter t)
        {
            if (t.Holding) EndHold(t, GrabPartner(t), GrabEndReason.Interrupted);
        }

        /// <summary>投げられた側が地面に落ちた（UpdateFighter の着地から）</summary>
        private void ThrowLanded(Fighter f)
        {
            SimEvent e = SimEvent.Make(SimEventType.ThrowLand, f.Id, f.Pos);
            e.Other = FoeOf(f).Id;
            e.Throw = f.ThrownDir;
            Emit(e);
            f.ThrownDir = ThrowDir.None;
        }

        /// <summary>つかみ攻撃・投げ（シールドに止められない）</summary>
        private static bool IsGrabKind(HitKind k)
        {
            return k == HitKind.GrabAttack || k == HitKind.Throw;
        }
    }
}
