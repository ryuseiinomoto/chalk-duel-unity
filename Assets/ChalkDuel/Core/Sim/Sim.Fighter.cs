namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        /// <summary>
        /// キャラを1回ぶん動かす（JS: update.js の updateFighter）。攻撃のところは Combat/Sim.Combat.cs の Attack。
        /// 「1コマごとに何割」の式（0.9・0.8・0.92）は、Core の1回（1/60 秒）ごとに同じ倍率をかける。
        /// JS を 60 fps で動かしたときと同じ効き方になる。
        /// </summary>
        private void UpdateFighter(Fighter f, FighterInput inp, float dt)
        {
            // つかみの最中（つかんでいる・つかまれている）は、つかみの相手を相手にする。2対2 で近くにほかの人がいても入れかわらない。
            // 1対1 ではどちらも「1 - 自分」なので今までと同じ。GrabPartner は null を返さない（いなければ FoeOf）
            Fighter o = f.InGrab ? GrabPartner(f) : FoeOf(f);
            f.AtkCd = M.Max(0f, f.AtkCd - dt);
            f.ComboT = M.Max(0f, f.ComboT - dt);
            f.Swing = M.Max(0f, f.Swing - dt);
            f.DashT = M.Max(0f, f.DashT - dt);
            f.DashCd = M.Max(0f, f.DashCd - dt);
            f.Stun = M.Max(0f, f.Stun - dt);
            f.Inv = M.Max(0f, f.Inv - dt);
            f.Shield = M.Max(0f, f.Shield - dt);
            f.Flash = M.Max(0f, f.Flash - dt);
            f.AirCd = M.Max(0f, f.AirCd - dt);
            // 技パッド（JS にない）。新しい入力を使わなければずっと 0 のまま
            f.Lag = M.Max(0f, f.Lag - dt);
            f.DashAtkT = M.Max(0f, f.DashAtkT - dt);

            // KO されたキャラ：重力なし。速さは高さの向きもふくめて 1 回ごとに 0.9 倍
            if (f.Ko)
            {
                f.Vel = f.Vel * Rules.KO_DAMP;
                f.Pos = f.Pos + f.Vel * dt;
                f.Pos.y = M.Max(0f, f.Pos.y);
                return;
            }

            // 気の自然回復（KO のあとの間は止まる）
            if (!RoundOver) f.Ki = M.Min(Rules.KI_MAX, f.Ki + Rules.KI_REGEN * dt);
            // 動けない：ひるみ中、または「ラウンド N」の表示中
            bool busy = f.Stun > 0f || (RoundTimer > 0f && !RoundOver);
            // つかみ（JS にない。Combat/Sim.Grab.cs）。新しい入力を使わなければ、ここには入らない
            if (f.InGrab || f.GrabStance || f.GrabBufT > 0f || inp.GrabStance || inp.GrabTry || inp.GrabCancel)
            {
                if (UpdateGrab(f, o, ref inp, busy, dt)) return;
            }
            // 技のすき・スマッシュのため中（JS にない。新しい入力を使わなければいつも false）
            bool moveLock = f.Lag > 0f || f.SmashMove != GroundMove.None || f.PendMove != GroundMove.None;
            f.Charging = !busy && !moveLock && inp.Charge && f.OnGround && f.DashT <= 0f;
            if (f.Charging) f.Ki = M.Min(Rules.KI_MAX, f.Ki + Rules.CHARGE_RATE * dt);
            // 気ための段（技パッドの長押し。見た目と手ごたえだけ。JS にない。入力の段が 0 ならいつも 0）
            int ks = f.Charging ? inp.Stage : 0;
            if (ks > f.ChargeStage)
            {
                SimEvent se = SimEvent.Make(SimEventType.ChargeStage, f.Id, f.Pos);
                se.Value = ks;
                Emit(se);
            }
            f.ChargeStage = ks;

            float toO = M.Atan2(o.Pos.x - f.Pos.x, o.Pos.z - f.Pos.z);
            float dO = Vec3.Distance(f.Pos, o.Pos);

            // 「出るまで」の間の技（墨。JS にない。剣士・弓使いはずっと None）
            if (f.PendMove != GroundMove.None)
            {
                UpdatePending(f, o, toO, dO);
                moveLock = f.Lag > 0f || f.SmashMove != GroundMove.None || f.PendMove != GroundMove.None;
            }

            if (f.SmashMove != GroundMove.None || f.BufMove != GroundMove.None)
            {
                UpdateMoves(f, o, inp, busy, toO, dO, dt);
                moveLock = f.Lag > 0f || f.SmashMove != GroundMove.None || f.PendMove != GroundMove.None;
            }

            if (!busy && !f.Charging && !moveLock)
            {
                if (inp.Jump)
                {
                    if (f.OnGround)
                    {
                        f.Vel.y = Rules.JUMP_V;
                        f.OnGround = false;
                        f.UsedBig = false;
                        Emit(SimEvent.Make(SimEventType.Jump, f.Id, f.Pos));
                    }
                    else if (!f.UsedBig && f.Ki >= Rules.BIG_JUMP_COST)
                    {
                        f.Vel.y = Rules.BIG_JUMP_V;
                        f.UsedBig = true;
                        f.BigJump = true;
                        f.Ki -= Rules.BIG_JUMP_COST;
                        Emit(SimEvent.Make(SimEventType.BigJump, f.Id, f.Pos));
                        Popup(f, "大ジャンプ！", ColorOf(f), 22f);
                    }
                }
                if (inp.Dash && f.DashCd <= 0f)
                {
                    float dx = inp.Mx, dz = inp.Mz;
                    if (dx == 0f && dz == 0f)
                    {
                        dx = M.Sin(f.Yaw);
                        dz = M.Cos(f.Yaw);
                    }
                    float m = M.Hypot(dx, dz);
                    f.Vel.x = dx / m * Rules.DASH;
                    f.Vel.z = dz / m * Rules.DASH;
                    f.DashT = Rules.DASH_TIME;
                    f.DashCd = Rules.DASH_CD;
                    f.DashesThisRound++;
                    f.DashAtkT = Rules.DASH_TIME + Rules.DASH_ATK_AFTER; // JS にない（技パッドのダッシュ攻撃）
                    Emit(SimEvent.Make(SimEventType.Dash, f.Id, f.Pos));
                    if (f.Id == 0 && !CpuP1 && f.DashesThisRound <= Rules.DASH_POPUP_COUNT) Popup(f, "ダッシュ！（一瞬むてき）", ColorOf(f), 20f);
                }
                if (inp.Attack) Attack(f, o, toO, dO);
                if (f.DashT <= 0f)
                {
                    float spd = f.Swing > 0f ? Rules.SWING_MOVE : Rules.MOVE;
                    float wm = CharaTable.WalkMul(f.Chara); // 墨は遅い（ほかは 1 で変わらない）
                    if (wm != 1f) spd *= wm;
                    if (f.GrabStance) spd *= Rules.GRAB_STANCE_SPEED_MUL; // つかみの構えは遅い（JS にない）
                    float ctrl = f.OnGround ? Rules.CTRL_GROUND : Rules.CTRL_AIR;
                    float k = M.Min(1f, dt * ctrl);
                    f.Vel.x += (inp.Mx * spd - f.Vel.x) * k;
                    f.Vel.z += (inp.Mz * spd - f.Vel.z) * k;
                    if (f.GrabStance)
                    {
                        // つかみの構えの間は相手の方を向く（JS にない）
                        f.Yaw += M.WrapAngle(toO - f.Yaw) * M.Min(1f, dt * Rules.TURN_RATE);
                    }
                    else if (M.Hypot(inp.Mx, inp.Mz) > Rules.TURN_MIN_INPUT && f.Swing <= 0f)
                    {
                        float want = M.Atan2(inp.Mx, inp.Mz);
                        float dy = M.WrapAngle(want - f.Yaw);
                        // yaw そのものは -π〜π に戻さない（JS と同じ）
                        f.Yaw += dy * M.Min(1f, dt * Rules.TURN_RATE);
                    }
                }
            }
            else if (f.Charging || (!busy && f.SmashMove != GroundMove.None))
            {
                // ため中（スマッシュのため中も同じ。JS にない）
                f.Vel.x *= Rules.CHARGE_DAMP;
                f.Vel.z *= Rules.CHARGE_DAMP;
            }
            else
            {
                f.Vel.x *= Rules.BUSY_DAMP;
                f.Vel.z *= Rules.BUSY_DAMP;
            }

            if (!f.OnGround) f.Vel.y -= Rules.GRAV * dt;
            f.Pos = f.Pos + f.Vel * dt;
            if (f.Pos.y <= 0f)
            {
                if (!f.OnGround)
                {
                    f.OnGround = true;
                    f.Vel.y = 0f;
                    f.Pos.y = 0f;
                    Emit(SimEvent.Make(SimEventType.Land, f.Id, f.Pos));
                    if (f.Thrown) ThrowLanded(f); // 投げられた側が落ちた（JS にない）
                    if (f.BigJump)
                    {
                        // 大ジャンプの着地：横と奥で 3.6 より近く、相手が低いと 14 ダメージ
                        f.BigJump = false;
                        Emit(SimEvent.Make(SimEventType.BigLand, f.Id, f.Pos));
                        // 相手チームで近くにいる全員に当たる（1対1 では相手は1人）
                        for (int k = 0; k < Fighters.Length; k++)
                        {
                            Fighter g = Fighters[k];
                            if (TeamOf(g.Id) == TeamOf(f.Id)) continue;
                            if (Vec3.DistXZ(f.Pos, g.Pos) < Rules.BIG_LAND_RANGE && g.Pos.y < Rules.BIG_LAND_MAX_Y)
                            {
                                Vec3 kb = new Vec3((g.Pos.x - f.Pos.x) * Rules.BIG_LAND_KB, Rules.BIG_LAND_UP, (g.Pos.z - f.Pos.z) * Rules.BIG_LAND_KB);
                                Damage(g.Id, f.Id, Rules.BIG_LAND_DMG, true, kb, HitKind.Land);
                            }
                        }
                    }
                }
                f.Pos.y = 0f;
            }

            // アリーナの外に出さない
            float r = M.Hypot(f.Pos.x, f.Pos.z);
            float lim = Rules.R - Rules.ARENA_MARGIN;
            if (r > lim)
            {
                f.Pos.x *= lim / r;
                f.Pos.z *= lim / r;
            }
            // 押し合い（自分だけ半分動く。相手は相手の番で動く）。チーム戦では味方とも押し合う
            for (int k = 0; k < Fighters.Length; k++)
            {
                Fighter g = Fighters[k];
                if (g == f) continue;
                float sep = Vec3.DistXZ(f.Pos, g.Pos);
                if (sep < Rules.PUSH_DIST && sep > 0f && !g.Ko && !IsAbsent(g) && !IsAbsent(f) && M.Abs(f.Pos.y - g.Pos.y) < Rules.PUSH_MAX_DY)
                {
                    float p = (Rules.PUSH_DIST - sep) / 2f;
                    f.Pos.x -= (g.Pos.x - f.Pos.x) / sep * p;
                    f.Pos.z -= (g.Pos.z - f.Pos.z) / sep * p;
                }
            }
            f.Walk += M.Hypot(f.Vel.x, f.Vel.z) * dt * Rules.WALK_RATE;
        }
    }
}
