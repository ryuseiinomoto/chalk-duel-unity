namespace ChalkDuel.Core
{
    /// <summary>Core で「起きたこと」の種類。Game はこれを見て、音・粒・ゆれ・文字を出す</summary>
    public enum SimEventType
    {
        /// <summary>ラウンドが始まった（Who = 何ラウンド目）</summary>
        RoundStart,
        /// <summary>ラウンドが終わった（Who = 一本とった側）</summary>
        RoundEnd,
        /// <summary>KO された（Who = KO された側）</summary>
        Ko,
        /// <summary>試合が終わった（Who = 勝った側）</summary>
        MatchEnd,
        /// <summary>ダメージが入った（Who = 受けた側、Other = 当てた側、Value = ダメージ、Kind）</summary>
        Hit,
        /// <summary>当たったが入らなかった（ダッシュ・無敵・シールド）（Reason）</summary>
        Blocked,
        /// <summary>シールドで弾をはね返した（Who = はね返した側）</summary>
        Reflect,
        /// <summary>描く技を出した（Who、Skill）</summary>
        Cast,
        /// <summary>弾を撃った（Who、Kind）</summary>
        Shot,
        /// <summary>斬った・はたいた（Who、Kind）</summary>
        Swing,
        /// <summary>ジャンプした</summary>
        Jump,
        /// <summary>大ジャンプした</summary>
        BigJump,
        /// <summary>ダッシュした</summary>
        Dash,
        /// <summary>着地した</summary>
        Land,
        /// <summary>大ジャンプで着地した（チョークが飛び散る）</summary>
        BigLand,
        /// <summary>弾が消えた（Who = いまの持ち主、End）</summary>
        BulletGone,
        /// <summary>いなずまが落ちた（Pos、Who = 出した側）</summary>
        BoltStrike,
        /// <summary>キャラの上に文字を出す（Text・Color・Size。Pos はキャラの足元）</summary>
        Popup,
        /// <summary>技が出なかった（しっぱい・気が足りない）の音</summary>
        Fizzle,
        /// <summary>
        /// 描き終えた線をわたした結果（Who、Skill = 見分けた答え、Outcome）。音や見た目には使わない。プレイログ（Game/Log）が読む。
        /// NOTE: JS にない。JS は finishStroke の中で直接ログを書いていた
        /// </summary>
        Stroke,
        /// <summary>技パッドの技を出した（Who、Move、Value = ためた量 0〜1）。JS にない</summary>
        GroundMove,
        /// <summary>スマッシュをためはじめた・ためが1段上がった（Who、Move、Value = ためた量 0〜1）。JS にない</summary>
        SmashCharge,
        /// <summary>スマッシュのためを取り消した・攻撃を受けて消えた（Who、Move）。JS にない</summary>
        SmashCancel,
        /// <summary>先に入れた技が、出せないまま時間切れになった（Who、Move）。JS にない</summary>
        MoveDropped,
        /// <summary>技パッドの長押しの気ための段が上がった（Who、Value = 段 1〜3）。JS にない</summary>
        ChargeStage,

        // ---- つかみ（JS にない。Combat/Sim.Grab.cs）。ここから下は後ろに足していく（前の番号を変えない）----
        /// <summary>つかみの構えに入った・やめた（Who、Value = 1 入った / 0 やめた）</summary>
        GrabStance,
        /// <summary>つかみを外した（Who = つかもうとした側、Other = 相手、Reason = Dash・Invincible・Airborne・OutOfReach・None（相手が KO）、Value = 2人の距離）</summary>
        GrabMiss,
        /// <summary>つかんだ（Who = つかんだ側、Other = つかまれた側、Value = つかんだときの2人の距離）</summary>
        GrabHit,
        /// <summary>
        /// つかみが投げ以外で終わった（Who = 持っていた側、Other = つかまれていた側、GrabEnd = わけ、Value = つかんでからの秒（本当の時間））。
        /// 投げで終わったときは出さない（Throw が出る）
        /// </summary>
        GrabBreak,
        /// <summary>投げた（Who = 投げた側、Other = 投げられた側、Throw = 向き、Value = つかんでから投げるまでの秒（本当の時間））</summary>
        Throw,
        /// <summary>投げられた側が地面に落ちた（Who = 投げられた側、Other = 投げた側、Throw = 向き）</summary>
        ThrowLand,
        /// <summary>つかみ攻撃を当てた（Who = 持っている側、Other = つかまれている側、Value = このつかみで何回目か）</summary>
        GrabAttack,
        /// <summary>つかまれた側のふりほどきの操作1回（Who = つかまれた側、Other = 持っている側、Value = 持っていられる残りの割合 0〜1）</summary>
        EscapeInput,
        /// <summary>つかみの構えを取り消した（短いすき）（Who）</summary>
        GrabCancel,
        /// <summary>つまんだが、動けない間に覚えておける時間が過ぎて、つかみを出さなかった（Who）</summary>
        GrabDropped,

        // ---- キャラごとの技（JS にない。docs/chara-moves-design.md）----
        /// <summary>「出るまで」のある技を出しはじめた（Who、Move = 技（弱は Jab）、Value = 出るまでの秒、Count = 弱の何段目か（弱でなければ -1））。当たりは GroundMove・Swing で出る</summary>
        MoveWindup,
        /// <summary>「出るまで」の間に攻撃を受けて、技が出なかった（Who、Move）</summary>
        MoveInterrupted,
    }

    /// <summary>
    /// Core で起きたこと1つ。使わない値は 0・null のまま。
    /// Sim.Events に1回の Step ぶんがたまる（次の Step のはじめに消える）。
    /// </summary>
    public struct SimEvent
    {
        public SimEventType Type;
        /// <summary>主役のキャラ（0 / 1）。ラウンドの番号などにも使う</summary>
        public int Who;
        /// <summary>相手のキャラ（いないときは -1）</summary>
        public int Other;
        /// <summary>ダメージなど</summary>
        public float Value;
        /// <summary>起きた場所</summary>
        public Vec3 Pos;
        public HitKind Kind;
        public GestureType Skill;
        public BlockReason Reason;
        public BulletEnd End;
        public string Text;
        public PopupColor Color;
        public float Size;
        /// <summary>線をわたした結果（Stroke のときだけ）</summary>
        public StrokeOutcome Outcome;
        /// <summary>技パッドの技（GroundMove・SmashCharge・SmashCancel・MoveDropped のときだけ）</summary>
        public GroundMove Move;
        /// <summary>投げの向き（Throw・ThrowLand のときだけ）</summary>
        public ThrowDir Throw;
        /// <summary>つかみが終わったわけ（GrabBreak のときだけ）</summary>
        public GrabEndReason GrabEnd;
        /// <summary>Hit：当てた側の技のための段（スマッシュのときだけ。ほかは -1）。Blocked（Armor）：残りのアーマーの数</summary>
        public int Count;
        /// <summary>Hit：当てられた側がスマッシュの振りかぶり・ための最中だった</summary>
        public bool IntoCharge;

        public static SimEvent Make(SimEventType type, int who, Vec3 pos)
        {
            SimEvent e = new SimEvent();
            e.Type = type;
            e.Who = who;
            e.Other = -1;
            e.Count = -1;
            e.Pos = pos;
            return e;
        }

        public override string ToString()
        {
            return Type + "(who=" + Who + ", other=" + Other + ", value=" + Value + ", kind=" + Kind + ", text=" + Text + ")";
        }
    }
}
