namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        /// <summary>
        /// CPU の入力を作る（JS: cpu.js の cpuInput）。Math.random はすべて Rng にした。
        /// 乱数を引く順番と、引くかどうか（&amp;&amp; の短絡）も JS と同じにしてある。
        /// 技は入力ではなく Cast を直接呼ぶ（線は描かない）。
        /// </summary>
        private FighterInput CpuInput(Fighter f, Fighter o, float dt)
        {
            AiParams P = AiTable.AI[CpuLevelOf(f)]; // ふだんは Difficulty。測る道具だけ 2 人別々にできる（Sim.CpuLevel.cs）
            AiState s = f.Ai;
            FighterInput inp = new FighterInput();
            inp.Mx = s.Mx;
            inp.Mz = s.Mz;
            s.T -= dt;
            if (s.ChargeT > 0f)
            {
                s.ChargeT -= dt;
                inp.Charge = true;
                inp.Mx = 0f;
                inp.Mz = 0f;
                if (Vec3.DistXZ(f.Pos, o.Pos) < AiTable.CHARGE_CANCEL_DIST) s.ChargeT = 0f;
                return inp;
            }
            if (s.T > 0f) return inp;
            s.T = P.React * Rng.Range(AiTable.REACT_MIN, AiTable.REACT_MAX);

            float d = Vec3.DistXZ(f.Pos, o.Pos);
            float dd = d != 0f ? d : 1f;
            float dx = (o.Pos.x - f.Pos.x) / dd;
            float dz = (o.Pos.z - f.Pos.z) / dd;

            // 飛んでくる弾（相手チームの弾で、近くて、こっちに向かっている）
            Bullet threat = null;
            for (int i = 0; i < Bullets.Count; i++)
            {
                Bullet b = Bullets[i];
                if (TeamOf(b.Owner) != TeamOf(f.Id) && Vec3.Distance(b.Pos, f.Pos) < AiTable.THREAT_DIST
                    && ((f.Pos.x - b.Pos.x) * b.V.x + (f.Pos.z - b.Pos.z) * b.V.z) > 0f)
                {
                    threat = b;
                    break;
                }
            }
            if (threat != null)
            {
                if (f.Ki >= Rules.SKILL_COST && Rng.Next01() < P.Guard)
                {
                    Cast(f.Id, GestureType.Circle);
                    return inp;
                }
                if (Rng.Next01() < P.Guard)
                {
                    if (Rng.Next01() < AiTable.THREAT_JUMP_CHANCE)
                    {
                        inp.Jump = true;
                    }
                    else
                    {
                        inp.Dash = true;
                        inp.Mx = -threat.V.z;
                        inp.Mz = threat.V.x;
                        float m0 = M.Hypot(inp.Mx, inp.Mz);
                        if (m0 == 0f) m0 = 1f;
                        inp.Mx /= m0;
                        inp.Mz /= m0;
                    }
                    return inp;
                }
            }

            // いなずまの輪からにげる（落ちたあと光っている間のいなずまも数える。JS と同じ）
            bool boltNear = false;
            for (int i = 0; i < Bolts.Count; i++)
            {
                Bolt b = Bolts[i];
                if (TeamOf(b.Owner) != TeamOf(f.Id) && M.Hypot(b.X - f.Pos.x, b.Z - f.Pos.z) < AiTable.BOLT_DODGE_DIST)
                {
                    boltNear = true;
                    break;
                }
            }
            if (boltNear && Rng.Next01() < P.Guard)
            {
                inp.Dash = true;
                inp.Mx = -dx;
                inp.Mz = -dz;
                return inp;
            }

            if (!f.OnGround && d > AiTable.AIR_ATTACK_DIST && Rng.Next01() < P.Aggro) inp.Attack = true;
            if (f.Ki >= Rules.SKILL_COST && Rng.Next01() < P.Skill * AiTable.SKILL_MUL)
            {
                if (d > AiTable.LINE_DIST)
                {
                    Cast(f.Id, GestureType.Line);
                    return inp;
                }
                if (Rng.Next01() < AiTable.ZIGZAG_CHANCE)
                {
                    Cast(f.Id, GestureType.Zigzag);
                    return inp;
                }
            }
            if (d > AiTable.CHARGE_DIST && f.Ki < Rules.SKILL_COST && Rng.Next01() < AiTable.CHARGE_CHANCE)
            {
                s.ChargeT = Rng.Range(AiTable.CHARGE_MIN, AiTable.CHARGE_MAX);
                return inp;
            }
            if (Rng.Next01() < AiTable.STRAFE_FLIP) s.Strafe *= -1f;
            if (Rng.Next01() < P.Jump * AiTable.JUMP_MUL) inp.Jump = true;
            if (d > AiTable.CLOSE_DIST)
            {
                s.Mx = dx * P.Speed - dz * AiTable.STRAFE * s.Strafe;
                s.Mz = dz * P.Speed + dx * AiTable.STRAFE * s.Strafe;
                if (d > AiTable.DASH_DIST && Rng.Next01() < AiTable.DASH_MUL * P.Aggro) inp.Dash = true;
            }
            else
            {
                s.Mx = -dz * AiTable.CLOSE_STRAFE * s.Strafe;
                s.Mz = dx * AiTable.CLOSE_STRAFE * s.Strafe;
                if (Rng.Next01() < P.Aggro)
                {
                    inp.Attack = true;
                }
                else if (Rng.Next01() < AiTable.BACK_OFF_CHANCE)
                {
                    s.Mx = -dx;
                    s.Mz = -dz;
                }
            }
            float m = M.Hypot(s.Mx, s.Mz);
            if (m > 1f)
            {
                s.Mx /= m;
                s.Mz /= m;
            }
            inp.Mx = s.Mx;
            inp.Mz = s.Mz;
            return inp;
        }
    }
}
