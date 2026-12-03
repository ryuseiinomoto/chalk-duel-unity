namespace ChalkDuel.Core
{
    /// <summary>CPU が考えていること（JS: f.ai）。ラウンドが変わっても戻さない（JS と同じ）</summary>
    public sealed class AiState
    {
        /// <summary>次に考え直すまでの秒</summary>
        public float T;
        /// <summary>覚えている動く向き</summary>
        public float Mx;
        public float Mz;
        /// <summary>ためるのこりの秒</summary>
        public float ChargeT;
        /// <summary>横に回る向き（1 か -1）</summary>
        public float Strafe = 1f;
    }

    /// <summary>
    /// キャラの状態（値だけ。見た目は Game/View）。JS: makeFighter の状態の部分。
    /// </summary>
    public sealed class Fighter
    {
        /// <summary>0 = 自分（p1）、1 = 相手（p2 / CPU）。チーム戦では 2 = 味方、3 = 相手の2人目（偶数が自分のチーム）</summary>
        public readonly int Id;

        public CharaId Chara;
        public float MaxHp;
        /// <summary>武器の段（1〜5。Core/Progress/WeaponTable）。1 は Web 版と同じ強さ。ラウンドが変わっても戻さない</summary>
        public int WeaponLv = 1;
        /// <summary>いまの振りが「矢を撃つ」か（見た目のため）（JS: f.shot）</summary>
        public bool Shot;

        public Vec3 Pos;
        public Vec3 Vel;
        /// <summary>向き。前 = (sin yaw, 0, cos yaw)</summary>
        public float Yaw;

        public float Hp;
        public float Ki;
        public bool OnGround;
        /// <summary>この空中で大ジャンプを使ったか</summary>
        public bool UsedBig;
        /// <summary>大ジャンプ中（着地でダメージ）</summary>
        public bool BigJump;

        // のこり時間（秒）。updateFighter のはじめに dt ずつ減る
        public float AtkCd;
        public float ComboT;
        public float Swing;
        public float DashT;
        public float DashCd;
        public float Stun;
        public float Inv;
        public float Shield;
        public float Flash;
        public float AirCd;

        /// <summary>コンボの段（0, 1, 2）</summary>
        public int Combo;
        public bool Charging;
        public bool Ko;
        /// <summary>歩きのゆれ（見た目のため）</summary>
        public float Walk;

        public readonly AiState Ai = new AiState();

        // 押した1回分（JS: pendingAttack・pendingDash・pendingJump）
        public bool PendingAttack;
        public bool PendingDash;
        public bool PendingJump;

        /// <summary>このラウンドのダッシュの回数（JS: RS の dashes。ポップアップに使う）</summary>
        public int DashesThisRound;

        // ---- 技パッドの技（JS にない。docs/thumb-pad-design.md）。新しい入力（FrameInput.Move）を使わなければ、ずっと初めの値のまま ----
        /// <summary>技を出したあとのすき（のこりの秒）。この間は歩く・跳ぶ・ダッシュ・攻撃・ためができない</summary>
        public float Lag;
        /// <summary>ダッシュ攻撃が出せるのこりの秒（ダッシュしたときに立つ）</summary>
        public float DashAtkT;
        /// <summary>先に入れた技（出せるようになるまで覚えておく）と、のこりの秒</summary>
        public GroundMove BufMove;
        public float BufT;
        /// <summary>スマッシュの取り消し（押した1回分）</summary>
        public bool PendingCancel;
        /// <summary>ためているスマッシュ（None ならためていない）</summary>
        public GroundMove SmashMove;
        /// <summary>スマッシュをためた Core の回数</summary>
        public int SmashFrames;
        /// <summary>いまのスマッシュのための段（0〜Rules.CHARGE_STAGES。入力の FrameInput.Stage から。下がらない）</summary>
        public int SmashStage;
        /// <summary>満タンになってからの Core の回数</summary>
        public int SmashFullFrames;
        /// <summary>スマッシュの指をもう離した（振りかぶりが終わったら出す）。JS にない</summary>
        public bool SmashReleased;
        /// <summary>このスマッシュの振りかぶり・ための間に、まだ無いものにできる弱い当たりの数（Rules.SMASH_ARMOR_HITS から減る）。JS にない</summary>
        public int ArmorLeft;
        /// <summary>気ための段（0〜3。見た目と手ごたえのためだけ。気のたまり方は変えない。技パッドで長押ししたときだけ 0 より上）</summary>
        public int ChargeStage;
        /// <summary>入力から来たための段（Latch でためて Consume で使い切る）</summary>
        public int PendingStage;
        /// <summary>
        /// 「出るまで」の間の技（None なら無い）。弱は GroundMove.Jab。墨だけ（剣士・弓使いは「出るまで」0 秒なので、ずっと None）。
        /// PendFrames が 0 になった回に当たりを決める。その間に攻撃を受けたら出ない（docs/chara-moves-design.md の 3 章）
        /// </summary>
        public GroundMove PendMove;
        /// <summary>出るまでの、のこりの Core の回数</summary>
        public int PendFrames;
        /// <summary>出るまでの間の技のための段（スマッシュでないときは 0）</summary>
        public int PendStage;
        /// <summary>最後に出した技と、そのときのための段（見た目のため）</summary>
        public GroundMove LastMove;
        public int LastMoveStage;

        // ---- つかみ（JS にない。Combat/Sim.Grab.cs）。新しい入力（FrameInput.GrabStance など）を使わなければ、ずっと初めの値のまま ----
        /// <summary>つかみの構えをしている（相手からも見える前ぶれ。見た目のため）</summary>
        public bool GrabStance;
        /// <summary>相手を持っている</summary>
        public bool Holding;
        /// <summary>相手に持たれている（動けない）</summary>
        public bool Held;
        /// <summary>持っていられる残りの秒（持っている側・持たれている側の両方に同じ値が入る）。0 になると相手がふりほどく</summary>
        public float HoldLeft;
        /// <summary>
        /// いまのつかみ・最後のつかみの記録（持っている側に入る。ログのため。つぎにつかむまで残る）。
        /// 秒はどれも本当の時間（Core の回数 × 1/60。ヒットストップもふくむ）
        /// </summary>
        public int GrabAttacks;
        /// <summary>つかんでから、スティックがまん中に戻るまでの秒（つかんだときにまん中なら 0。まだなら -1）</summary>
        public float GrabRecenterTime = -1f;
        /// <summary>投げた向き（投げていなければ None）</summary>
        public ThrowDir LastThrow;
        /// <summary>つかんでから投げるまでの秒（投げていなければ -1）</summary>
        public float GrabThrowTime = -1f;
        /// <summary>つかんでから終わるまでの秒（投げ・ふりほどき・KO など。まだ終わっていなければ -1）</summary>
        public float GrabHoldTime = -1f;
        /// <summary>終わったわけ（まだ終わっていなければ None）</summary>
        public GrabEndReason LastGrabEnd;
        /// <summary>つかまれている間・最後につかまれたときの、ふりほどきの操作の回数（持たれている側に入る）</summary>
        public int EscapeInputs;
        /// <summary>投げられて空中にいる（地面に落ちたら None に戻る）</summary>
        public ThrowDir ThrownDir;
        /// <summary>投げのスティックが使えるようになった（つかんでから一度まん中に戻した）</summary>
        public bool GrabStickArmed;
        // 道具（ルールの中だけで使う）
        /// <summary>つまんだ（押した1回分）・構えの取り消し（押した1回分）</summary>
        public bool PendingGrab;
        public bool PendingGrabCancel;
        /// <summary>動けない間に入ったつまみを覚えておくのこりの秒</summary>
        public float GrabBufT;
        /// <summary>つかんだ回（Sim.StepCount）と、最後につかみ攻撃をした回</summary>
        public long GrabStep;
        public long GrabAtkStep;
        /// <summary>持たれている側のスティックの向き（4つに分けた番号。-1 = まん中、-2 = まだ見ていない）</summary>
        public int EscSector = -2;

        public Fighter(int id)
        {
            Id = id;
            Chara = CharaId.Ken;
            MaxHp = Rules.MAX_HP;
            // JS: makeFighter
            bool away = (id & 1) != 0; // 相手のチーム
            Pos = new Vec3(away ? Rules.START_X : -Rules.START_X, 0f, 0f);
            Vel = Vec3.Zero;
            Yaw = away ? -M.PI / 2f : M.PI / 2f;
            Hp = Rules.MAX_HP;
            Ki = Rules.ROUND_START_KI;
            OnGround = true;
            Inv = Rules.ROUND_START_INV;
        }

        /// <summary>ためのかまえを見せるか（気のため、またはスマッシュのため。見た目のため）</summary>
        public bool ChargePose { get { return Charging || SmashMove != GroundMove.None; } }

        /// <summary>投げられて空中にいる</summary>
        public bool Thrown { get { return ThrownDir != ThrowDir.None; } }

        /// <summary>つかみの最中（持っている・持たれている）</summary>
        public bool InGrab { get { return Holding || Held; } }

        /// <summary>
        /// 持っていられる残りの割合（1 = つかんだばかり、0 = ふりほどかれる）。つかみの最中でなければ 0。
        /// 見た目と手ごたえ（持っている間の脈を速くする）のため
        /// </summary>
        public float HoldFrac { get { return InGrab ? M.Clamp(HoldLeft / Rules.GRAB_HOLD_MAX, 0f, 1f) : 0f; } }

        /// <summary>前の向き（横・奥）</summary>
        public Vec3 Forward { get { return new Vec3(M.Sin(Yaw), 0f, M.Cos(Yaw)); } }

        /// <summary>JS: applyChara</summary>
        public void ApplyChara(CharaId chara)
        {
            Chara = chara;
            MaxHp = CharaTable.Hp(chara);
            Hp = M.Min(Hp, MaxHp);
        }

        /// <summary>JS: placeFighter（ラウンドのはじめに位置と状態を戻す）。AI と歩きは戻さない</summary>
        public void Place(float x)
        {
            Place(x, 0f);
        }

        /// <summary>チーム戦用：奥行きの位置も決める（向きは x で決まる。JS にない）</summary>
        public void Place(float x, float z)
        {
            Pos = new Vec3(x, 0f, z);
            Vel = Vec3.Zero;
            Yaw = x < 0f ? M.PI / 2f : -M.PI / 2f;
            Hp = MaxHp;
            Ki = Rules.ROUND_START_KI;
            OnGround = true;
            UsedBig = false;
            BigJump = false;
            AtkCd = 0f;
            Combo = 0;
            ComboT = 0f;
            Swing = 0f;
            Shot = false;
            DashT = 0f;
            DashCd = 0f;
            Stun = 0f;
            Inv = Rules.ROUND_START_INV;
            Shield = 0f;
            Flash = 0f;
            AirCd = 0f;
            Charging = false;
            Ko = false;
            Lag = 0f;
            DashAtkT = 0f;
            BufMove = GroundMove.None;
            BufT = 0f;
            PendingCancel = false;
            SmashMove = GroundMove.None;
            SmashFrames = 0;
            SmashStage = 0;
            SmashFullFrames = 0;
            SmashReleased = false;
            ArmorLeft = 0;
            ChargeStage = 0;
            PendingStage = 0;
            LastMove = GroundMove.None;
            LastMoveStage = 0;
            PendMove = GroundMove.None;
            PendFrames = 0;
            PendStage = 0;
            // つかみ（JS にない）。いまのつかみの最中の状態だけ戻す（最後のつかみの記録は残す）
            GrabStance = false;
            Holding = false;
            Held = false;
            HoldLeft = 0f;
            ThrownDir = ThrowDir.None;
            GrabStickArmed = false;
            PendingGrab = false;
            PendingGrabCancel = false;
            GrabBufT = 0f;
            EscSector = -2;
        }
    }
}
