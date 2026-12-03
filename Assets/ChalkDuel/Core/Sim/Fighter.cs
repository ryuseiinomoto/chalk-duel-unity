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
        }
    }
}
