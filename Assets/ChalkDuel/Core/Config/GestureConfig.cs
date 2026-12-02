namespace ChalkDuel.Core
{
    /// <summary>線の見分けと、線を描く入力の数値（JS: gesture.js の recognize、input.js の addStrokePt、update.js）</summary>
    public static class GestureConfig
    {
        /// <summary>正規化：画面をこの幅に合わせる（JS: 1600 / Math.max(SW, SH * 16 / 9, 1)）</summary>
        public const double NORM_WIDTH = 1600.0;
        /// <summary>正規化：縦の長さにかける横長さ（JS: 16 / 9）</summary>
        public const double NORM_ASPECT = 16.0 / 9.0;
        /// <summary>これより短いとタップ（JS: len < 80）</summary>
        public const double TAP_LEN = 80.0;
        /// <summary>はじめと終わりの距離 ÷ 長さ がこれより大きいとまっすぐ（JS: d / len > 0.88）</summary>
        public const double LINE_STRAIGHT = 0.88;
        /// <summary>まるっぽい：短い辺 ＞ 長い辺 × これ（JS: size * 0.4）</summary>
        public const double ROUND_MIN_RATIO = 0.4;
        /// <summary>まるっぽい：長さがこれより長い（JS: len > 180）</summary>
        public const double ROUND_MIN_LEN = 180.0;
        /// <summary>まる：はじめと終わりの距離 ＜ 大きさ × これ（JS: d < size * 0.6）</summary>
        public const double CIRCLE_CLOSE = 0.6;
        /// <summary>まる：曲がった角度の合計 ＞ π × これ（JS: Math.PI * 1.6）</summary>
        public const double CIRCLE_TURN = 1.6;
        /// <summary>角を数えるときに点を取り直す間かく（JS: acc >= 22）</summary>
        public const double RESAMPLE = 22.0;
        /// <summary>この角度より大きく曲がると角（JS: da > 1.4）</summary>
        public const double CORNER_ANGLE = 1.4;
        /// <summary>角と角はこれより離れている（取り直した点の数）（JS: i - lastC > 2）</summary>
        public const int CORNER_GAP = 2;
        /// <summary>角がこれ以上でジグザグ（JS: corners >= 2）</summary>
        public const int ZIG_MIN_CORNERS = 2;
        /// <summary>角1つのとき：まっすぐさがこれより小さい（JS: d / len < 0.6）</summary>
        public const double ZIG_STRAIGHT = 0.6;
        /// <summary>角1つのとき：長さがこれより長い（JS: len > 250）</summary>
        public const double ZIG_LEN = 250.0;

        /// <summary>前の点からこれより動いたときだけ点を足す（ピクセル。画面の大きさに合わせていない）（JS: addStrokePt の 3）</summary>
        public const float STROKE_MIN_STEP = 3f;
        /// <summary>点がこれより多いと「描いている」（ゆっくり再生・ヒント）（JS: stroke.pts.length > 3）</summary>
        public const int DRAWING_MIN_POINTS = 3;
    }
}
