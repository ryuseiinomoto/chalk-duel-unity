namespace ChalkDuel.Core
{
    /// <summary>
    /// 1人ぶんの、Core の1回（1/60 秒）の入力。Game の入力（キー・マウス）から作る。
    /// Attack・Dash・Jump は「前の Step のあとに押した」なら true（押した1回分）。
    /// Core が持っておき（JS の pendingAttack など）、キャラを動かしたときに使い切る。
    /// NOTE: JS では押した1回分を input.js が持つ。Unity 版は Core（Fighter.PendingAttack など）が持つ。
    ///       ヒットストップ中・「ラウンド N」が終わった瞬間など、キャラが動かない Step では使い切らずに残る（JS と同じふるまい）。
    /// </summary>
    public struct FrameInput
    {
        /// <summary>動く向き（横）。カメラの向きに合わせたあとの値。長さは 1 まで</summary>
        public float Mx;
        /// <summary>動く向き（奥）</summary>
        public float Mz;
        /// <summary>攻撃を押した</summary>
        public bool Attack;
        /// <summary>ダッシュを押した</summary>
        public bool Dash;
        /// <summary>ジャンプを押した</summary>
        public bool Jump;
        /// <summary>ためを押している（押している間ずっと true）</summary>
        public bool Charge;
        /// <summary>いま線を描いている（点が3つより多い）。ゆっくり再生にする</summary>
        public bool Drawing;
        /// <summary>線を描き終えた（この Step で StrokeType をわたす）</summary>
        public bool HasStroke;
        /// <summary>描き終えた線の見分けの答え</summary>
        public GestureType StrokeType;
        /// <summary>Q キーで描いた線か（タップのときのふるまいが変わる）</summary>
        public bool StrokeFromKey;
        /// <summary>
        /// 技パッドで出した技（押した1回分）。None なら今と同じ動き。JS にない（docs/thumb-pad-design.md）。
        /// Core が Rules.MOVE_BUFFER 秒だけ覚えておき、出せるようになった回に出す
        /// </summary>
        public GroundMove Move;
        /// <summary>スマッシュの指をまだ離していない（押している間ずっと true）。true の間スマッシュをためる</summary>
        public bool SmashHold;
        /// <summary>スマッシュを取り消した（1回分）</summary>
        public bool SmashCancel;
        /// <summary>
        /// いまのための段（0〜3。スマッシュのため・技パッドの長押しの気ため）。入力の側が、指を置いていた時間と「調整」の段の時間から決める。
        /// スマッシュは段で威力が決まる。気ためは見た目と手ごたえだけ。0 なら今と同じ動き
        /// </summary>
        public int Stage;

        public static FrameInput Idle { get { return new FrameInput(); } }
    }

    /// <summary>キャラを動かすときの入力（JS の inp：mx, mz, attack, dash, jump, charge）</summary>
    public struct FighterInput
    {
        public float Mx;
        public float Mz;
        public bool Attack;
        public bool Dash;
        public bool Jump;
        public bool Charge;
        /// <summary>スマッシュの指を押している（FrameInput.SmashHold）。JS にない</summary>
        public bool SmashHold;
        /// <summary>スマッシュの取り消し（FrameInput.SmashCancel）。JS にない</summary>
        public bool SmashCancel;
        public int Stage;

        /// <summary>JS の { mx: 0, mz: 0 }（何もしない）</summary>
        public static FighterInput Zero { get { return new FighterInput(); } }
    }
}
