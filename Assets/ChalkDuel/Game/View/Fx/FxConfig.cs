using ChalkDuel.Core;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 当たったときの手ごたえ（塗料・粒・カメラ・画面の効果）の数値。Unity 版の決まり（JS にない）。見た目だけでルールには関係しない。
    /// </summary>
    public static class FxConfig
    {
        // ---- 当たりの種類ごとの強さ ----

        /// <summary>当たりの種類ごとの強さ</summary>
        public struct Tune
        {
            /// <summary>床のしぶきの本体の大きさ（m）</summary>
            public float Paint;
            /// <summary>体に付く塗料の大きさ（m）</summary>
            public float Body;
            /// <summary>当たった点の光の直径（m）</summary>
            public float Flash;
            /// <summary>火花の数</summary>
            public int Sparks;
            /// <summary>飛び散る塗料のしずくの数</summary>
            public int Drops;
            /// <summary>カメラを押す強さ（はじめの速さ m/秒）</summary>
            public float Punch;
            /// <summary>寄る角度（視野を何度せまくするか）</summary>
            public float Zoom;
            /// <summary>画面の効果の強さ（0〜1）</summary>
            public float Post;

            public Tune(float paint, float body, float flash, int sparks, int drops, float punch, float zoom, float post)
            {
                Paint = paint;
                Body = body;
                Flash = flash;
                Sparks = sparks;
                Drops = drops;
                Punch = punch;
                Zoom = zoom;
                Post = post;
            }
        }

        // 軽い当たり ＜ コンボのしめ ＜ いなずま・チョーク砲 ＜ KO の順に強い
        public static readonly Tune SLASH = new Tune(1.2f, 0.38f, 1.3f, 10, 6, 1.3f, 1.2f, 0f);
        public static readonly Tune SLASH_FINISH = new Tune(2.0f, 0.6f, 2.2f, 22, 14, 2.6f, 3.2f, 0.45f);
        public static readonly Tune BASH = new Tune(1.2f, 0.4f, 1.4f, 12, 7, 1.6f, 1.5f, 0.1f);
        public static readonly Tune AIR = new Tune(1.0f, 0.35f, 1.2f, 10, 6, 1.1f, 1.0f, 0f);
        public static readonly Tune ARROW = new Tune(0.9f, 0.3f, 1.0f, 10, 5, 1.2f, 1.0f, 0f);
        public static readonly Tune LINE = new Tune(2.4f, 0.7f, 2.8f, 28, 18, 3.0f, 4.0f, 0.6f);
        public static readonly Tune LAND = new Tune(1.8f, 0.55f, 2.0f, 18, 10, 2.4f, 2.5f, 0.35f);
        public static readonly Tune BOLT = new Tune(2.0f, 0.6f, 2.4f, 20, 12, 2.0f, 3.0f, 0.5f);

        public static Tune For(HitKind kind, bool finisher)
        {
            switch (kind)
            {
                case HitKind.Slash: return finisher ? SLASH_FINISH : SLASH;
                case HitKind.Bash: return BASH;
                case HitKind.Air: return AIR;
                case HitKind.Arrow: return ARROW;
                case HitKind.Line: return LINE;
                case HitKind.Land: return LAND;
                default: return BOLT;
            }
        }

        /// <summary>体のどの高さに当たったか（足元から m）</summary>
        public static float HitY(HitKind kind)
        {
            switch (kind)
            {
                case HitKind.Land: return 0.5f;
                case HitKind.Zigzag: return 1.75f;
                case HitKind.Air:
                case HitKind.Arrow:
                case HitKind.Line: return Rules.SHOT_TO_Y;
                default: return 1.1f;
            }
        }

        // ---- KO ----
        public const float KO_PAINT = 3.4f;
        public const int KO_STREAKS = 12;
        public const float KO_BODY = 0.9f;
        public const float KO_FLASH = 4.5f;
        public const int KO_SPARKS = 44;
        public const int KO_DROPS = 28;
        public const float KO_RING = 7f;
        public const float KO_PUNCH = 4f;
        public const float KO_ZOOM = 10f;
        public const float KO_SCREEN_FLASH = 0.55f;

        // ---- 粒 ----
        /// <summary>足し算で光る粒の明るさ（HDR。1 より大きいと Bloom に乗る）</summary>
        public const float ADD_BOOST = 1.6f;
        /// <summary>飛び散るしずくの速さ（横 m/秒）と上への速さ</summary>
        public const float DROP_SPEED = 5.5f, DROP_UP = 3.5f;
        /// <summary>しずくが床に残す跡の半径（m）</summary>
        public const float DROP_R = 0.07f;
        /// <summary>火花の速さ（m/秒）</summary>
        public const float SPARK_SPEED = 9f;

        // ---- カメラ（CameraJuice）----
        /// <summary>パンチのばねの強さと、おさまる速さ（少し行きすぎて戻る）。押される最大（m）</summary>
        public const float PUNCH_K = 260f, PUNCH_DAMP = 14f, PUNCH_MAX = 0.5f;
        /// <summary>パンチ 1 あたりの、画面のかたむきの速さ（度/秒）</summary>
        public const float ROLL_PER_PUNCH = 6f;
        public const float ROLL_K = 200f, ROLL_DAMP = 12f, ROLL_MAX = 4f;
        /// <summary>寄った視野が戻る速さ（1/秒）</summary>
        public const float FOV_RETURN = 7f;
        /// <summary>KO：寄るまでの秒、戻りはじめる残り秒（ラウンドの残り時間）、寄る割合、近づきすぎない距離、向く割合、見る高さ、視野をせまくする角度</summary>
        public const float KO_IN_SEC = 0.35f, KO_OUT_SEC = 0.5f, KO_DOLLY = 0.3f, KO_MIN_DIST = 4f, KO_TURN = 0.55f, KO_LOOK_Y = 0.9f, KO_FOV = 7f;
        /// <summary>画面のフラッシュが消える速さ（1/秒）</summary>
        public const float FLASH_FADE = 3.5f;

        // ---- 画面の効果（PostKick）----
        /// <summary>自分の Volume の優先度（舞台の Volume より上）</summary>
        public const float POST_PRIORITY = 50f;
        public const float POST_HIT_BLOOM = 2.5f, POST_HIT_CHROMA = 0.7f, POST_HIT_EXPOSURE = 0.35f, POST_HIT_LENS = -0.18f;
        /// <summary>当たった瞬間の効果が消える速さ（1/秒）</summary>
        public const float POST_HIT_FADE = 3.5f;
        public const float POST_KO_VIGNETTE = 0.42f, POST_KO_CHROMA = 0.25f, POST_KO_CONTRAST = 18f;

        // ---- コンボ ----
        /// <summary>同じ側の当たりが、この秒より短い間に続いたら「〇ヒット」（本当の時間）</summary>
        public const float COMBO_GAP = 1.1f;
        public const float COMBO_POPUP_SIZE = 26f, COMBO_POPUP_GROW = 4f, COMBO_POPUP_LIFE = 0.9f, COMBO_POPUP_Y = 3.1f;

        // ---- 見た目「マンガ」（MangaLook と Shaders/MangaLook）。明るさは見た目の明るさ（sRGB、0〜1）----
        /// <summary>画面の高さを網点の何列ぶんにするか（720 の高さで 1 つ約 7.6 px。こまかいとただの灰色に見え、縮めるとしま模様が出る）</summary>
        public const float MANGA_DOT_ROWS = 95f;
        /// <summary>網点の間かくの下限（px。小さい画面でつぶれないように）</summary>
        public const float MANGA_DOT_MIN_PX = 3f;
        /// <summary>網点の丸の大きさの倍率（1.15 で、いちばん暗いところで丸どうしがつながる）</summary>
        public const float MANGA_DOT_SIZE = 1.15f;
        /// <summary>線の太さ（画面の高さ 1 px あたり。1080 で 1.5 px）</summary>
        public const float MANGA_LINE_PER_PX = 1f / 720f;
        /// <summary>線になる奥行きの差（奥行きの逆数の 2 回の差を、その点の奥行きの逆数で割ったもの）</summary>
        public const float MANGA_EDGE = 0.06f;
        /// <summary>これより明るいと白（網点なし）</summary>
        public const float MANGA_WHITE = 0.5f;
        /// <summary>これより暗いと黒（べた）</summary>
        public const float MANGA_BLACK = 0.07f;
        /// <summary>
        /// 色合いがチームの色に近く、この鮮やかさ（0〜1）より上なら色を残す（自分＝黄色・相手＝ピンク）。
        /// 黄色は、日に照らされた黒板の緑（カーキ色）を拾わないように高め。ピンクはうすい塗料も拾うように低め
        /// </summary>
        public const float MANGA_KEEP_SAT_P1 = 0.44f, MANGA_KEEP_SAT_P2 = 0.2f;
        /// <summary>この明るさより上でないと色を残さない（暗い色は墨にする）</summary>
        public const float MANGA_KEEP_VAL = 0.35f;
        /// <summary>残した色の明るい段・暗い段（チームの色に掛ける）と、その境め（元の色の明るさ）</summary>
        public const float MANGA_COLOR_HI = 0.95f, MANGA_COLOR_LO = 0.6f, MANGA_COLOR_SPLIT = 0.62f;
        /// <summary>残す色合いのはば（色相 0〜1 の片側。0.028 ≒ 10 度）。広げると木やレンガのオレンジまで残る</summary>
        public const float MANGA_HUE_WIDTH = 0.028f;
        /// <summary>紙の色・墨の色</summary>
        public const uint MANGA_PAPER = 0xf7f5ef, MANGA_INK = 0x121214;
    }
}
