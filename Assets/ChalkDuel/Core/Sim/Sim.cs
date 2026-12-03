using System;
using System.Collections.Generic;

namespace ChalkDuel.Core
{
    /// <summary>
    /// 試合1つぶんのルール（JS: state.js の試合の値 + match.js + update.js の update）。
    /// Game が 1/60 秒ごとに Step を呼ぶ。Step の中で起きたことは Events にたまる。
    /// 時間の決まり（JS と同じ）：
    ///  - hitStop の間は Step が丸ごと止まる（roundTimer も止まる）
    ///  - roundTimer（「ラウンド N」と KO のあと）は本当の時間で減る
    ///  - キャラ・弾・いなずまはゆっくり再生（TimeScale）がかかった時間で進む
    /// </summary>
    public sealed partial class Sim
    {
        /// <summary>0 = 自分（p1）、1 = 相手（p2 / CPU）</summary>
        public readonly Fighter[] Fighters = new Fighter[2];
        public readonly List<Bullet> Bullets = new List<Bullet>();
        public readonly List<Bolt> Bolts = new List<Bolt>();
        /// <summary>この Step で起きたこと（次の Step のはじめに消える）</summary>
        public readonly List<SimEvent> Events = new List<SimEvent>();
        /// <summary>点数（JS: score）</summary>
        public readonly int[] Score = new int[2];

        /// <summary>CPU の強さ（0 やさしい、1 ふつう、2 つよい）（JS: difficulty）</summary>
        public readonly int Difficulty;
        /// <summary>相手（fighters[1]）を CPU が動かすか。CPU 用の数値（ねらいのずれ・空中弾の間かく）もこれで決まる</summary>
        public readonly bool CpuP2;
        /// <summary>ルールの乱数（CPU だけが使う）</summary>
        public readonly Rng Rng;
        /// <summary>
        /// 自分（fighters[0]）も CPU が動かすか（JS にはない。見本の動き・絵をとるため）。
        /// true のとき、Step にわたした自分の入力（ボタン・線・描いている）は使わない。
        /// CPU の強さ・ねらいのずれ・空中弾の間かくは相手の CPU と同じ。乱数は同じ Rng を使うので、種が同じなら同じ試合になる。
        /// NOTE: JS にない。自分の CPU には CPU 用の数（ねらいのずれ・空中弾の間かく・弓使いの矢の間かく）を使い、ダッシュのポップアップは出さない
        /// </summary>
        public bool CpuP1 { get; set; }

        /// <summary>何ラウンド目か（JS: telemetry.js の roundNo）</summary>
        public int RoundNo { get; private set; }
        /// <summary>KO のあと、次のラウンドまでの間（JS: roundOver）</summary>
        public bool RoundOver { get; private set; }
        /// <summary>「ラウンド N」の表示・KO のあとののこり（本当の秒）（JS: roundTimer）</summary>
        public float RoundTimer { get; private set; }
        /// <summary>まん中に出す文字（JS: roundMsg）</summary>
        public string RoundMsg { get; private set; }
        /// <summary>ゆっくり再生の倍率（JS: timeScale）</summary>
        public float TimeScale { get; private set; }
        /// <summary>ヒットストップののこり（JS: hitStop）</summary>
        public float HitStop { get; private set; }
        /// <summary>試合が終わった（JS: state = 'result'）</summary>
        public bool MatchOver { get; private set; }
        /// <summary>勝った側（試合が終わったあとだけ意味がある）</summary>
        public int Winner { get; private set; }
        /// <summary>Step を呼んだ回数</summary>
        public long StepCount { get; private set; }

        private int nextShotId = 1;

        /// <summary>1人用（相手は CPU の剣士）</summary>
        public Sim(int difficulty, CharaId p1Chara, uint seed)
            : this(difficulty, p1Chara, CharaId.Ken, seed, true)
        {
        }

        /// <summary>
        /// cpuP2 = true なら相手は CPU。JS と同じく、CPU はいつも剣士にする（p2Chara は見ない）。
        /// </summary>
        public Sim(int difficulty, CharaId p1Chara, CharaId p2Chara, uint seed, bool cpuP2)
        {
            Difficulty = difficulty < 0 ? 0 : difficulty > 2 ? 2 : difficulty;
            CpuP2 = cpuP2;
            Rng = new Rng(seed);
            Fighters[0] = new Fighter(0);
            Fighters[1] = new Fighter(1);
            TimeScale = 1f;
            RoundMsg = "";
            StartMatch(p1Chara, cpuP2 ? CharaId.Ken : p2Chara);
        }

        public Fighter P1 { get { return Fighters[0]; } }
        public Fighter P2 { get { return Fighters[1]; } }

        // ================= 試合とラウンド（JS: match.js）=================

        /// <summary>JS: startMatch（点数を 0 にして1ラウンド目へ）</summary>
        private void StartMatch(CharaId p1Chara, CharaId p2Chara)
        {
            Score[0] = 0;
            Score[1] = 0;
            RoundNo = 0;
            MatchOver = false;
            Fighters[0].ApplyChara(p1Chara);
            Fighters[1].ApplyChara(p2Chara);
            StartRound();
        }

        /// <summary>JS: startRound（2人を -8 と +8 に置き、「ラウンド N」を 1.3 秒出す）</summary>
        private void StartRound()
        {
            Fighters[0].Place(-Rules.START_X);
            Fighters[1].Place(Rules.START_X);
            Fighters[0].DashesThisRound = 0;
            Fighters[1].DashesThisRound = 0;
            // JS: clearShots
            Bullets.Clear();
            Bolts.Clear();
            RoundOver = false;
            RoundMsg = "ラウンド " + (Score[0] + Score[1] + 1);
            RoundTimer = Rules.ROUND_INTRO_TIME;
            // JS: timeScale と hitStop はここでは戻さない
            RoundNo++;
            SimEvent e = SimEvent.Make(SimEventType.RoundStart, RoundNo, Fighters[0].Pos);
            Emit(e);
        }

        /// <summary>JS: menu.js の endMatch の「勝ち負けを決める」ところ</summary>
        private void EndMatch()
        {
            MatchOver = true;
            Winner = Score[0] > Score[1] ? 0 : 1;
            SimEvent e = SimEvent.Make(SimEventType.MatchEnd, Winner, Vec3.Zero);
            Emit(e);
        }

        // ================= 1回ぶん進める（JS: update.js の update）=================

        /// <summary>1人用：相手は CPU（CpuP2 = false なら相手は止まったまま）</summary>
        public void Step(in FrameInput p1)
        {
            StepCore(p1, false, FrameInput.Idle);
        }

        /// <summary>2人とも外から入力をわたす（JS にはない。テストや、あとで2人用にするため）</summary>
        public void Step(in FrameInput p1, in FrameInput p2)
        {
            StepCore(p1, true, p2);
        }

        private void StepCore(FrameInput p1, bool hasP2, FrameInput p2)
        {
            Events.Clear();
            StepCount++;
            if (MatchOver) return;
            float rawDt = Rules.STEP_DT;

            // 自分も CPU のときは、わたされた自分の入力を使わない
            bool cpu1 = CpuP1;
            if (cpu1) p1 = FrameInput.Idle;
            // 押した1回分を持っておく（JS では pendingAttack などがイベントで立つ）
            Latch(Fighters[0], p1);
            if (hasP2) Latch(Fighters[1], p2);
            // つかまれたとき一定の速さでふりほどく側（外から入力をもらっていない側。JS にない）
            autoInput[0] = cpu1;
            autoInput[1] = !hasP2;
            // 描き終えた線（JS では keyup などのイベントで finishStroke が呼ばれる。update より前に起きたものとして扱う）
            if (p1.HasStroke) TryStroke(0, p1.StrokeType, p1.StrokeFromKey);
            if (hasP2 && p2.HasStroke) TryStroke(1, p2.StrokeType, p2.StrokeFromKey);

            if (HitStop > 0f)
            {
                HitStop -= rawDt;
                return;
            }
            bool drawing = p1.Drawing || (hasP2 && p2.Drawing);
            float target = RoundOver ? Rules.KO_TIME_SCALE : drawing ? Rules.DRAW_TIME_SCALE : 1f;
            TimeScale += (target - TimeScale) * M.Min(1f, rawDt * Rules.TIME_SCALE_EASE);
            float dt = rawDt * TimeScale;

            if (RoundTimer > 0f)
            {
                RoundTimer -= rawDt;
                if (RoundTimer <= 0f && RoundOver)
                {
                    if (Score[0] >= Rules.WIN_POINTS || Score[1] >= Rules.WIN_POINTS) EndMatch();
                    else StartRound();
                    return;
                }
            }

            Fighter p = Fighters[0];
            Fighter c = Fighters[1];
            // 自分の CPU も、相手の CPU と同じく「KO のあと・ラウンド N の表示中」は何もしない入力にする。
            // JS の順番（自分の入力を作る → 自分を動かす → 相手の入力を作る → 相手を動かす）に合わせて、自分を動かす直前に考える
            FighterInput pin;
            if (cpu1)
            {
                ClearPending(0);
                pin = (RoundOver || RoundTimer > 0f || p.Held) ? FighterInput.Zero : CpuInput(p, c, dt); // つかまれている間は考えない（JS にない）
            }
            else pin = Consume(p, p1);
            UpdateFighter(p, pin, dt);
            FighterInput cin;
            if (hasP2) cin = Consume(c, p2);
            else if (Practice != null) cin = PracticeInput(c); // 練習モード（JS にない）：CPU は動かさない
            else if (CpuP2) cin = (RoundOver || RoundTimer > 0f || c.Held) ? FighterInput.Zero : CpuInput(c, p, dt); // つかまれている間は考えない（JS にない）
            else cin = FighterInput.Zero;
            UpdateFighter(c, cin, dt);

            UpdateBullets(dt);
            UpdateBolts(dt, rawDt);
            if (Practice != null) UpdatePractice(rawDt);
        }

        private static void Latch(Fighter f, in FrameInput inp)
        {
            if (inp.Attack) f.PendingAttack = true;
            if (inp.Dash) f.PendingDash = true;
            if (inp.Jump) f.PendingJump = true;
            // 技パッドの技（JS にない）。出せるようになるまで Rules.MOVE_BUFFER 秒覚えておく
            if (inp.Move != GroundMove.None && inp.Move != GroundMove.DashAttack)
            {
                f.BufMove = inp.Move;
                f.BufT = Rules.MOVE_BUFFER;
            }
            if (inp.SmashCancel)
            {
                // まだ出ていないスマッシュなら捨てる。ためている最中なら次に動く回で取り消す
                if (Rules.IsSmash(f.BufMove))
                {
                    f.BufMove = GroundMove.None;
                    f.BufT = 0f;
                }
                else f.PendingCancel = true;
            }
            // ための段（ヒットストップの間に入った段も落とさない）
            if (inp.Stage > f.PendingStage) f.PendingStage = Rules.ClampStage(inp.Stage);
            // つかみ（JS にない）。押した1回分
            if (inp.GrabTry) f.PendingGrab = true;
            if (inp.GrabCancel) f.PendingGrabCancel = true;
        }

        /// <summary>JS: playerInput のうしろ半分（押した1回分を使い切る）</summary>
        private static FighterInput Consume(Fighter f, in FrameInput inp)
        {
            float mx = inp.Mx, mz = inp.Mz;
            float m = M.Hypot(mx, mz);
            if (m > 1f)
            {
                mx /= m;
                mz /= m;
            }
            FighterInput r = new FighterInput();
            r.Mx = mx;
            r.Mz = mz;
            r.Attack = f.PendingAttack;
            r.Dash = f.PendingDash;
            r.Jump = f.PendingJump;
            r.Charge = inp.Charge;
            r.SmashHold = inp.SmashHold;
            r.SmashCancel = f.PendingCancel;
            f.PendingCancel = false;
            int st = Rules.ClampStage(inp.Stage);
            r.Stage = st > f.PendingStage ? st : f.PendingStage;
            f.PendingStage = 0;
            f.PendingAttack = false;
            f.PendingDash = false;
            f.PendingJump = false;
            // つかみ（JS にない）
            r.GrabStance = inp.GrabStance;
            r.GrabTry = f.PendingGrab;
            r.GrabCancel = f.PendingGrabCancel;
            f.PendingGrab = false;
            f.PendingGrabCancel = false;
            return r;
        }

        /// <summary>押した1回分を捨てる（JS: closeMenu で pendingAttack などを false にする）</summary>
        public void ClearPending(int who)
        {
            Fighter f = Fighters[who];
            f.PendingAttack = false;
            f.PendingDash = false;
            f.PendingJump = false;
            f.BufMove = GroundMove.None;
            f.BufT = 0f;
            f.PendingCancel = false;
            f.PendingStage = 0;
            f.PendingGrab = false;
            f.PendingGrabCancel = false;
            f.GrabBufT = 0f;
        }

        // ================= 弾といなずま（JS: update の後半）=================

        private void UpdateBullets(float dt)
        {
            for (int i = 0; i < Bullets.Count; i++)
            {
                Bullet b = Bullets[i];
                b.Pos = b.Pos + b.V * dt;
                b.Life -= dt;
                Fighter t = Fighters[1 - b.Owner];
                Vec3 tc = new Vec3(t.Pos.x, t.Pos.y + Rules.BULLET_HIT_Y, t.Pos.z);
                if (!t.Ko && !IsAbsent(t) && Vec3.Distance(b.Pos, tc) < b.R + Rules.BULLET_HIT_PAD)
                {
                    if (t.Shield > 0f)
                    {
                        // シールドではね返す：持ち主が変わり、向きが逆で 1.15 倍。残り時間は戻らない
                        b.Owner = t.Id;
                        b.V = b.V * Rules.REFLECT_MUL;
                        SimEvent e = SimEvent.Make(SimEventType.Reflect, t.Id, b.Pos);
                        e.Kind = b.Kind;
                        Emit(e);
                        Popup(t, "はね返し！", PopupColor.Shield, 24f);
                    }
                    else if (Damage(t.Id, b.Owner, b.Dmg, true, new Vec3(b.V.x * Rules.BULLET_KB, 0f, b.V.z * Rules.BULLET_KB), b.Kind))
                    {
                        b.Life = 0f;
                        b.End = BulletEnd.Hit;
                        b.EndSet = true;
                    }
                    // ダッシュ中・無敵中の相手に当たっても、弾は消えずに飛び続ける（JS と同じ）
                }
                if (b.Pos.y < Rules.BULLET_GROUND_Y || M.Hypot(b.Pos.x, b.Pos.z) > Rules.R + Rules.BULLET_OUT_PAD)
                {
                    b.Life = 0f;
                    if (!b.EndSet)
                    {
                        b.End = b.Pos.y < Rules.BULLET_GROUND_Y ? BulletEnd.Ground : BulletEnd.Out;
                        b.EndSet = true;
                    }
                }
            }
            for (int i = Bullets.Count - 1; i >= 0; i--)
            {
                Bullet b = Bullets[i];
                if (b.Life > 0f) continue;
                SimEvent e = SimEvent.Make(SimEventType.BulletGone, b.Owner, b.Pos);
                e.Kind = b.Kind;
                e.End = b.End;
                e.Value = b.R;
                Emit(e);
                Bullets.RemoveAt(i);
            }
        }

        private void UpdateBolts(float dt, float rawDt)
        {
            for (int i = 0; i < Bolts.Count; i++)
            {
                Bolt b = Bolts[i];
                b.T -= dt;
                if (b.T > 0f) continue;
                if (!b.Struck)
                {
                    b.Struck = true;
                    b.Flash = Rules.BOLT_FLASH;
                    SimEvent e = SimEvent.Make(SimEventType.BoltStrike, b.Owner, new Vec3(b.X, 0f, b.Z));
                    Emit(e);
                    // 当たりは横と奥だけの距離（ジャンプではよけられない）。押し返しはない
                    Fighter t = Fighters[1 - b.Owner];
                    float bd = M.Hypot(t.Pos.x - b.X, t.Pos.z - b.Z);
                    if (bd < Rules.BOLT_HIT_R) Damage(t.Id, b.Owner, Rules.BOLT_DMG, false, Vec3.Zero, HitKind.Zigzag);
                }
                else
                {
                    b.Flash -= rawDt;
                }
            }
            for (int i = Bolts.Count - 1; i >= 0; i--)
            {
                Bolt b = Bolts[i];
                if (b.Struck && b.Flash <= 0f) Bolts.RemoveAt(i);
            }
        }

        // ================= 道具 =================

        private void Emit(SimEvent e)
        {
            Events.Add(e);
        }

        /// <summary>JS: popup(f, text, color, size)</summary>
        private void Popup(Fighter f, string text, PopupColor color, float size = ViewConfig.POPUP_SIZE)
        {
            SimEvent e = SimEvent.Make(SimEventType.Popup, f.Id, f.Pos);
            e.Text = text;
            e.Color = color;
            e.Size = size;
            Emit(e);
        }

        /// <summary>キャラの色（JS: f.css）</summary>
        private static PopupColor ColorOf(Fighter f)
        {
            return f.Id == 0 ? PopupColor.P1 : PopupColor.P2;
        }

        /// <summary>CPU か（JS: f.id === 1 && !online）。CpuP1 のときは自分も CPU</summary>
        private bool IsCpu(Fighter f)
        {
            return f.Id == 1 ? CpuP2 : CpuP1;
        }

        /// <summary>状態をまとめた数（同じ入力なら同じになるかのテスト用）</summary>
        public ulong StateHash()
        {
            ulong h = 1469598103934665603UL;
            for (int i = 0; i < 2; i++)
            {
                Fighter f = Fighters[i];
                Mix(ref h, f.Pos.x); Mix(ref h, f.Pos.y); Mix(ref h, f.Pos.z);
                Mix(ref h, f.Vel.x); Mix(ref h, f.Vel.y); Mix(ref h, f.Vel.z);
                Mix(ref h, f.Yaw); Mix(ref h, f.Hp); Mix(ref h, f.Ki);
                Mix(ref h, f.AtkCd); Mix(ref h, f.ComboT); Mix(ref h, f.Swing); Mix(ref h, f.DashT); Mix(ref h, f.DashCd);
                Mix(ref h, f.Stun); Mix(ref h, f.Inv); Mix(ref h, f.Shield); Mix(ref h, f.AirCd);
                Mix(ref h, (uint)f.Combo);
                Mix(ref h, (uint)((f.OnGround ? 1 : 0) | (f.UsedBig ? 2 : 0) | (f.BigJump ? 4 : 0) | (f.Charging ? 8 : 0) | (f.Ko ? 16 : 0)));
                // 技パッドの状態（JS にない。使わなければずっと 0）
                Mix(ref h, f.Lag); Mix(ref h, f.DashAtkT); Mix(ref h, f.BufT);
                Mix(ref h, (uint)f.BufMove | ((uint)f.SmashMove << 8) | (f.PendingCancel ? 1u << 16 : 0u));
                Mix(ref h, (uint)f.SmashFrames); Mix(ref h, (uint)(f.SmashStage | (f.SmashFullFrames << 4) | (f.ChargeStage << 12) | (f.PendingStage << 16)));
                // つかみの状態（JS にない。使わなければずっと初めの値）
                Mix(ref h, f.HoldLeft); Mix(ref h, f.GrabBufT);
                Mix(ref h, (uint)((f.GrabStance ? 1 : 0) | (f.Holding ? 2 : 0) | (f.Held ? 4 : 0) | (f.GrabStickArmed ? 8 : 0)
                    | (f.PendingGrab ? 16 : 0) | (f.PendingGrabCancel ? 32 : 0)) | ((uint)f.ThrownDir << 8) | ((uint)(f.EscSector + 2) << 12));
                Mix(ref h, (uint)f.GrabAttacks); Mix(ref h, (uint)f.EscapeInputs);
                Mix(ref h, f.Ai.T); Mix(ref h, f.Ai.Mx); Mix(ref h, f.Ai.Mz); Mix(ref h, f.Ai.ChargeT); Mix(ref h, f.Ai.Strafe);
            }
            Mix(ref h, (uint)Bullets.Count);
            for (int i = 0; i < Bullets.Count; i++)
            {
                Bullet b = Bullets[i];
                Mix(ref h, b.Pos.x); Mix(ref h, b.Pos.y); Mix(ref h, b.Pos.z); Mix(ref h, b.Life); Mix(ref h, (uint)b.Owner);
            }
            Mix(ref h, (uint)Bolts.Count);
            for (int i = 0; i < Bolts.Count; i++)
            {
                Mix(ref h, Bolts[i].X); Mix(ref h, Bolts[i].Z); Mix(ref h, Bolts[i].T);
            }
            Mix(ref h, (uint)Score[0]); Mix(ref h, (uint)Score[1]); Mix(ref h, (uint)RoundNo);
            Mix(ref h, RoundTimer); Mix(ref h, TimeScale); Mix(ref h, HitStop);
            Mix(ref h, Rng.State);
            return h;
        }

        private static void Mix(ref ulong h, float v)
        {
            Mix(ref h, unchecked((uint)BitConverter.ToInt32(BitConverter.GetBytes(v), 0)));
        }

        private static void Mix(ref ulong h, uint v)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    h ^= (v >> (8 * i)) & 0xffu;
                    h *= 1099511628211UL;
                }
            }
        }
    }
}
