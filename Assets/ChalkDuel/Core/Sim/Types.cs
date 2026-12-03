namespace ChalkDuel.Core
{
    /// <summary>キャラ（性能）。JS: 'ken'（剣士）・'yumi'（弓使い）</summary>
    public enum CharaId
    {
        Ken = 0,
        Yumi = 1,
    }

    /// <summary>
    /// 当たりの種類（JS の damage の kind）。弾の種類にも使う（Air・Line・Arrow）。
    /// </summary>
    public enum HitKind
    {
        /// <summary>剣士の斬り（JS: 'slash'）</summary>
        Slash,
        /// <summary>弓ではたく（JS: 'bash'）</summary>
        Bash,
        /// <summary>空中のチョーク弾（JS: 'air'）</summary>
        Air,
        /// <summary>矢（JS: 'arrow'）</summary>
        Arrow,
        /// <summary>大ジャンプの着地（JS: 'land'）</summary>
        Land,
        /// <summary>チョーク砲（JS: 'line'）</summary>
        Line,
        /// <summary>いなずま（JS: 'zigzag'）</summary>
        Zigzag,
        /// <summary>強攻撃（横・上・下）。JS にない（技パッド）</summary>
        Tilt,
        /// <summary>スマッシュ（横・上・下）。JS にない（技パッド）</summary>
        Smash,
        /// <summary>ダッシュ攻撃。JS にない（技パッド）</summary>
        DashAttack,
    }

    /// <summary>
    /// 技パッド（スマホの右親指）で出す地上の技。JS にない（docs/thumb-pad-design.md）。
    /// 空中で出すと、どれも今の攻撃（チョーク弾）になる。
    /// </summary>
    public enum GroundMove
    {
        None,
        /// <summary>弱攻撃（タップ）。今の攻撃と同じ（剣士は3連コンボ、弓使いは矢・はたき）。ダッシュ中・直後ならダッシュ攻撃</summary>
        Jab,
        /// <summary>横強（なぎ払い）</summary>
        TiltSide,
        /// <summary>上強（打ち上げ）</summary>
        TiltUp,
        /// <summary>下強（足払い）</summary>
        TiltDown,
        /// <summary>横スマッシュ（大きくふっとばす）</summary>
        SmashSide,
        /// <summary>上スマッシュ（高く打ち上げる）</summary>
        SmashUp,
        /// <summary>下スマッシュ（まわり全部）</summary>
        SmashDown,
        /// <summary>ダッシュ攻撃（Core が Jab から決める。入力からは来ない）</summary>
        DashAttack,
    }

    /// <summary>線の見分けの答え（JS: recognize の type）</summary>
    public enum GestureType
    {
        /// <summary>見分けられなかった（JS: 'none'）</summary>
        None,
        /// <summary>短い（JS: 'tap'）</summary>
        Tap,
        /// <summary>まっすぐ（チョーク砲）（JS: 'line'）</summary>
        Line,
        /// <summary>まる（シールド）（JS: 'circle'）</summary>
        Circle,
        /// <summary>ジグザグ（いなずま）（JS: 'zigzag'）</summary>
        Zigzag,
    }

    /// <summary>描いた線をわたしたときの結果（JS: finishStroke の分かれ道）</summary>
    public enum StrokeOutcome
    {
        /// <summary>KO 中・ラウンドが終わったあと・試合が終わったあとなので何もしない</summary>
        Ignored,
        /// <summary>タップ。攻撃にした（マウスの右ドラッグ・タッチ）</summary>
        TapAttack,
        /// <summary>Q キーのタップ。攻撃にはせず、案内を出した</summary>
        TapKeyHint,
        /// <summary>しっぱい</summary>
        Fail,
        /// <summary>気が足りない</summary>
        NoKi,
        /// <summary>技を出した</summary>
        Cast,
    }

    /// <summary>弾が消えたわけ（JS: b.end）</summary>
    public enum BulletEnd
    {
        /// <summary>時間切れ（JS: 'expired'）</summary>
        Expired,
        /// <summary>相手に当たった（JS: 'hit'）</summary>
        Hit,
        /// <summary>床に当たった（JS: 'ground'）</summary>
        Ground,
        /// <summary>アリーナの外に出た（JS: 'out'）</summary>
        Out,
    }

    /// <summary>当たらなかったわけ（JS: damage_blocked の reason）</summary>
    public enum BlockReason
    {
        None,
        /// <summary>ダッシュ中（JS: 'dash'）</summary>
        Dash,
        /// <summary>無敵中（JS: 'invincible'）</summary>
        Invincible,
        /// <summary>シールド（JS: 'shield'）</summary>
        Shield,
    }

    /// <summary>ポップアップの文字の色（JS: CSS の色と f.css）</summary>
    public enum PopupColor
    {
        /// <summary>JS: CSS.chalk</summary>
        Chalk,
        /// <summary>JS: CSS.dim</summary>
        Dim,
        /// <summary>JS: CSS.p1</summary>
        P1,
        /// <summary>JS: CSS.p2</summary>
        P2,
        /// <summary>JS: CSS.shield</summary>
        Shield,
        /// <summary>JS: '#fff7a8'</summary>
        Bolt,
    }
}
