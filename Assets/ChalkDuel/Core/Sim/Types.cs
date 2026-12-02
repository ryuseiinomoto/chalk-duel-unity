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
