namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        // ================= 技パッドの技（JS にない。docs/thumb-pad-design.md）=================
        // 新しい入力（FrameInput.Move・SmashHold・SmashCancel）を使わなければ、ここは呼ばれない。

        /// <summary>
        /// 先に入れた技を出す・スマッシュをためる（UpdateFighter から、BufMove か SmashMove があるときだけ呼ぶ）。
        /// 出せない間は Rules.MOVE_BUFFER 秒まで覚えておき、過ぎたら捨てる。
        /// </summary>
        private void UpdateMoves(Fighter f, Fighter o, FighterInput inp, bool busy, float toO, float dO, float dt)
        {
            if (f.SmashMove != GroundMove.None)
            {
                if (busy) return; // 「ラウンド N」の間など。攻撃を受けたときは Damage が取り消す
                // 取り消しは、指を置いている間だけ（指を離したあとの振りかぶりは取り消せない）
                if (inp.SmashCancel && !f.SmashReleased)
                {
                    CancelSmash(f);
                    return;
                }
                if (!inp.SmashHold) f.SmashReleased = true;
                f.SmashFrames++;
                int st = Rules.ClampStage(inp.Stage);
                if (st > f.SmashStage)
                {
                    f.SmashStage = st;
                    SimEvent e = SimEvent.Make(SimEventType.SmashCharge, f.Id, f.Pos);
                    e.Move = f.SmashMove;
                    e.Value = st;
                    Emit(e);
                }
                if (f.SmashStage >= Rules.CHARGE_STAGES) f.SmashFullFrames++;
                // 振りかぶり（剣士 SMASH_WINDUP_FRAMES。キャラごとに CharaTable.WindupFrames）が終わるまでは、指を離していても出さない
                bool windupDone = f.SmashFrames >= CharaTable.WindupFrames(f.Chara);
                if ((f.SmashReleased && windupDone) || f.SmashFullFrames >= Rules.SMASH_FULL_HOLD_FRAMES || f.SmashFrames >= Rules.SMASH_MAX_FRAMES)
                {
                    GroundMove m = f.SmashMove;
                    int c = f.SmashStage;
                    f.SmashMove = GroundMove.None;
                    f.SmashFrames = 0;
                    f.SmashStage = 0;
                    f.SmashFullFrames = 0;
                    f.SmashReleased = false;
                    f.ArmorLeft = 0; // 技が出たあとのすきの間は、アーマーなし
                    FireMove(f, o, m, c, toO, dO);
                }
                return;
            }

            if (TryStartMove(f, o, inp, busy, toO, dO))
            {
                f.BufMove = GroundMove.None;
                f.BufT = 0f;
                return;
            }
            // 指を置いて待っている間は、先に入れたスマッシュを捨てない（すきが終わった回にためはじめる）。指を離した入力は今までどおり捨てる
            if (!(Rules.IsSmash(f.BufMove) && inp.SmashHold)) f.BufT -= dt;
            if (f.BufT <= 0f)
            {
                SimEvent e = SimEvent.Make(SimEventType.MoveDropped, f.Id, f.Pos);
                e.Move = f.BufMove;
                Emit(e);
                f.BufMove = GroundMove.None;
                f.BufT = 0f;
            }
        }

        /// <summary>覚えている技（BufMove）をいま出せるなら出して true。出せなければ false（覚えたまま）</summary>
        private bool TryStartMove(Fighter f, Fighter o, FighterInput inp, bool busy, float toO, float dO)
        {
            if (busy || f.Charging || f.Lag > 0f || f.PendMove != GroundMove.None) return false;
            GroundMove m = f.BufMove;
            if (!f.OnGround)
            {
                // 空中ではどの技も今の攻撃（チョーク弾）
                if (f.AirCd > 0f) return false;
                Attack(f, o, toO, dO);
                return true;
            }
            if (f.AtkCd > 0f) return false;
            if (m == GroundMove.Jab)
            {
                if (f.DashAtkT > 0f) StartMove(f, o, GroundMove.DashAttack, 0, toO, dO);
                else Attack(f, o, toO, dO); // 今の攻撃（剣士は3連コンボ、弓使いは矢・はたき）
                return true;
            }
            if (Rules.IsSmash(m))
            {
                // 振りかぶりに入る（指を置いたままなら、そのままためる。もう離していても、振りかぶりが終わるまで出さない）
                f.SmashMove = m;
                f.SmashFrames = 0;
                f.SmashStage = 0;
                f.SmashFullFrames = 0;
                f.SmashReleased = !inp.SmashHold;
                f.ArmorLeft = CharaTable.ArmorHits(f.Chara); // ためはじめるたびに戻す
                f.Combo = 0;
                f.ComboT = 0f;
                if (dO < Rules.AUTO_FACE_RANGE) f.Yaw = toO;
                SimEvent e = SimEvent.Make(SimEventType.SmashCharge, f.Id, f.Pos);
                e.Move = m;
                e.Value = 0f;
                Emit(e);
                return true;
            }
            StartMove(f, o, m, 0, toO, dO);
            return true;
        }

        /// <summary>
        /// 強攻撃・ダッシュ攻撃を出しはじめる。「出るまで」（MoveSpec.Startup）が 0 ならすぐ FireMove。
        /// 0 より大きければ（墨）、その間は動けず、過ぎた回（UpdatePending）に当たりを決める。合図（MoveWindup）は出しはじめた回に出す
        /// </summary>
        private void StartMove(Fighter f, Fighter o, GroundMove m, int stage, float toO, float dO)
        {
            MoveSpec s = Rules.Move(f.Chara, m);
            int frames = Rules.IsSmash(m) ? 0 : Rules.StartupFrames(s.Startup); // スマッシュの「出るまで」は振りかぶり
            if (frames <= 0)
            {
                FireMove(f, o, m, stage, toO, dO);
                return;
            }
            f.Shot = false;
            f.Combo = 0;
            f.ComboT = 0f;
            if (dO < Rules.AUTO_FACE_RANGE) f.Yaw = toO; // 向くのは出しはじめた回だけ（出るまでの間に横へよけられる）
            if (m == GroundMove.DashAttack)
            {
                // ダッシュ（無敵）は出しはじめた回に終わる
                f.DashT = 0f;
                f.DashAtkT = 0f;
            }
            BeginPending(f, m, stage, frames, s.Startup, -1);
        }

        /// <summary>「出るまで」の間に入る（弱・強攻撃・ダッシュ攻撃）</summary>
        private void BeginPending(Fighter f, GroundMove m, int stage, int frames, float sec, int jabIndex)
        {
            f.PendMove = m;
            f.PendFrames = frames;
            f.PendStage = stage;
            SimEvent e = SimEvent.Make(SimEventType.MoveWindup, f.Id, f.Pos);
            e.Move = m;
            e.Value = sec;
            e.Count = jabIndex;
            Emit(e);
        }

        /// <summary>「出るまで」を 1 回進め、過ぎたら当たりを決める（UpdateFighter から毎回）</summary>
        private void UpdatePending(Fighter f, Fighter o, float toO, float dO)
        {
            if (f.PendMove == GroundMove.None) return;
            f.PendFrames--;
            if (f.PendFrames > 0) return;
            GroundMove m = f.PendMove;
            int stage = f.PendStage;
            f.PendMove = GroundMove.None;
            f.PendFrames = 0;
            f.PendStage = 0;
            if (m == GroundMove.Jab) SumiJabFire(f, o, toO, dO);
            else FireMove(f, o, m, stage, toO, dO, false);
        }

        /// <summary>「出るまで」の間に攻撃を受けた・つかまれた：技は出ない</summary>
        private void InterruptPending(Fighter f)
        {
            if (f.PendMove == GroundMove.None) return;
            SimEvent e = SimEvent.Make(SimEventType.MoveInterrupted, f.Id, f.Pos);
            e.Move = f.PendMove;
            Emit(e);
            f.PendMove = GroundMove.None;
            f.PendFrames = 0;
            f.PendStage = 0;
        }

        /// <summary>
        /// 外の都合（メニューを開いた・閉じた・操作を切りかえた）で、ためているスマッシュを取り消す。
        /// 技は出ない。取り消しのすきもない（指を戻して離す「取り消し」と同じ扱い）。
        /// 指を置いたままためているスマッシュと、先に入れて待っているスマッシュが対象。
        /// 指を離したあとの振りかぶりは、「取り消し」と同じく止めない。
        /// このあとの入力（指を離した扱い）でスマッシュが出ないようにするため、入力をすべて捨てる前（InputReader.Reset のとき）に呼ぶ。
        /// ステップの外で呼ぶので、SmashCancel のできごとは次の Step のはじめに消え、見た目・ログには届かない。
        /// </summary>
        public void CancelHeldSmash(int who)
        {
            Fighter f = Fighters[who];
            if (Rules.IsSmash(f.BufMove))
            {
                f.BufMove = GroundMove.None;
                f.BufT = 0f;
            }
            f.PendingCancel = false;
            if (f.SmashMove != GroundMove.None && !f.SmashReleased) CancelSmash(f);
        }

        /// <summary>スマッシュのためをやめる（何も出さない。すきもない）</summary>
        private void CancelSmash(Fighter f)
        {
            SimEvent e = SimEvent.Make(SimEventType.SmashCancel, f.Id, f.Pos);
            e.Move = f.SmashMove;
            e.Value = f.SmashStage;
            Emit(e);
            f.SmashMove = GroundMove.None;
            f.SmashFrames = 0;
            f.SmashStage = 0;
            f.SmashFullFrames = 0;
            f.SmashReleased = false;
            f.ArmorLeft = 0;
        }

        /// <summary>
        /// 強攻撃・スマッシュ・ダッシュ攻撃を出す。当たりは出した瞬間に決める（今の斬りと同じ）。
        /// stage（ための段 0〜3）でダメージと押す強さが Rules.SmashMul 倍になる。
        /// </summary>
        private void FireMove(Fighter f, Fighter o, GroundMove m, int stage, float toO, float dO)
        {
            FireMove(f, o, m, stage, toO, dO, true);
        }

        /// <summary>face = false なら向きを変えない（「出るまで」のあと。向きは出しはじめた回に決めた）</summary>
        private void FireMove(Fighter f, Fighter o, GroundMove m, int stage, float toO, float dO, bool face)
        {
            MoveSpec s = Rules.Move(f.Chara, m);
            f.Shot = false;
            f.Combo = 0;
            f.ComboT = 0f;
            if (face && dO < Rules.AUTO_FACE_RANGE) f.Yaw = toO;
            f.Swing = Rules.SWING_TIME;
            f.Lag = s.Lag;
            f.AtkCd = M.Max(f.AtkCd, s.Lag);
            f.LastMove = m;
            f.LastMoveStage = stage;
            float fx = M.Sin(f.Yaw), fz = M.Cos(f.Yaw);
            if (m == GroundMove.DashAttack)
            {
                // ダッシュの勢いのまま出る。ダッシュ（無敵）はここで終わる
                f.DashT = 0f;
                f.DashAtkT = 0f;
                f.Vel.x = fx * s.Lunge;
                f.Vel.z = fz * s.Lunge;
            }
            else
            {
                f.Vel.x += fx * s.Lunge;
                f.Vel.z += fz * s.Lunge;
            }
            SimEvent e = SimEvent.Make(SimEventType.GroundMove, f.Id, f.Pos);
            e.Move = m;
            e.Value = stage;
            e.Kind = s.Kind;
            Emit(e);

            bool all = s.Angle >= M.PI;
            float da = M.Abs(M.WrapAngle(toO - f.Yaw));
            bool inReach = dO < s.Reach && (all || da < s.Angle) && M.Abs(o.Pos.y - f.Pos.y) < s.Dy;
            if (!inReach) return;
            float mul = Rules.IsSmash(m) ? Rules.SmashMul(stage) : 1f;
            float kx = fx, kz = fz;
            if (all)
            {
                // まわり全部：自分から相手への向きに押す
                float dxz = Vec3.DistXZ(f.Pos, o.Pos);
                if (dxz > 1e-4f)
                {
                    kx = (o.Pos.x - f.Pos.x) / dxz;
                    kz = (o.Pos.z - f.Pos.z) / dxz;
                }
            }
            Vec3 kb = new Vec3(kx * s.Kb * mul, s.Up * mul, kz * s.Kb * mul);
            if (Damage(o.Id, f.Id, s.Dmg * mul, true, kb, s.Kind)) o.Stun = M.Max(o.Stun, s.Stun);
        }
    }
}
