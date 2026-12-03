using UnityEngine;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// タッチの画面の割りふり（docs/thumb-pad-design.md）。
    ///  - 右下のすみ：ジャンプの丸（ボタンはこれだけ）
    ///  - 左 STICK_ZONE（40%）：スティック（高さはどこでも）
    ///  - 残りの右側：技パッド
    /// 点はすべて「左上が原点、下が +y」の画面のピクセル（InputReader の線と同じ）。
    /// CSS ピクセルの値（スティックの遊び 6 など）は CssPx をかけて画面のピクセルにする。
    /// NOTE: ボタンは画面のはしではなく、セーフエリア（iPhone の切り欠き・ホームバーをよけた範囲）の右下から置く。
    ///       大きさ（s）は Web 版と同じく画面全体から決める。
    /// NOTE: Web 版にあった「攻撃・ダッシュ・ため」のボタンと、画面の上の「描く場所」はなくした（技パッドに入れた）。
    /// </summary>
    public static class TouchLayout
    {
        public const int Jump = 0, ButtonCount = 1;

        /// <summary>ボタンの文字</summary>
        public static readonly string[] Labels = { "ジャンプ" };
        // 右下からの位置と半径（s = min(SW, SH) / 400 をかける）。親指のつけ根に近い、右下のすみ
        private static readonly float[] Dx = { 62f };
        private static readonly float[] Dy = { 62f };
        private static readonly float[] R = { 40f };

        /// <summary>押したかの判定は半径の 1.15 倍まで（JS: hitBtn）</summary>
        public const float HIT_SCALE = 1.15f;
        /// <summary>画面の左からこの割合までがスティック（JS: p.x &lt; SW * 0.4）。のこりの右側が技パッド</summary>
        public const float STICK_ZONE = 0.4f;
        /// <summary>スティックの輪の半径（JS: R0 = min(SW, SH) * 0.12）</summary>
        public const float STICK_R = 0.12f;
        /// <summary>スティックの玉の大きさ（輪に対する割合）（JS: R0 * 0.35）</summary>
        public const float STICK_KNOB = 0.35f;
        /// <summary>スティックの遊び（CSS ピクセル）（JS: m > 6）</summary>
        public const float STICK_DEAD = 6f;

        /// <summary>
        /// 1 CSS ピクセルが画面の何ピクセルか（JS の devicePixelRatio のかわり）。iPhone はおよそ 2〜3。
        /// NOTE: Unity には devicePixelRatio がないので Screen.dpi / 160 で見つもる（160 は Android の基準。iOS は 163 で、ほぼ同じ）。
        /// </summary>
        public static float CssPx
        {
            get { return ChalkDuel.Game.Ui.ChalkStyle.CssPx(); } // HUD と同じ（大きさがずれないように）
        }

        /// <summary>ボタンの大きさの倍率（JS: s = min(SW, SH) / 400）</summary>
        public static float Scale(float sw, float sh)
        {
            return Mathf.Min(sw, sh) / 400f;
        }

        public static float StickRadius(float sw, float sh)
        {
            return Mathf.Min(sw, sh) * STICK_R;
        }

        /// <summary>p が技パッドの場所か（スティックの場所より右）。ジャンプの丸・メニューのボタンは先に見る</summary>
        public static bool InPad(Vector2 p, float sw)
        {
            return p.x >= sw * STICK_ZONE;
        }

        /// <summary>i 番のボタンのまん中と半径（左上が原点のピクセル）</summary>
        public static void Button(int i, float sw, float sh, out Vector2 center, out float radius)
        {
            float s = Scale(sw, sh);
            Rect safe = Screen.safeArea;               // Unity は左下が原点
            float right = Mathf.Min(sw, safe.xMax);
            float bottom = sh - Mathf.Max(0f, safe.yMin); // 左上が原点にしたときのセーフエリアの下
            if (safe.width <= 0f || safe.height <= 0f)
            {
                right = sw;
                bottom = sh;
            }
            center = new Vector2(right - Dx[i] * s, bottom - Dy[i] * s);
            radius = R[i] * s;
        }

        /// <summary>p が i 番のボタンにふれているか（JS: hitBtn）</summary>
        public static bool HitButton(int i, Vector2 p, float sw, float sh)
        {
            Vector2 c;
            float r;
            Button(i, sw, sh, out c, out r);
            return (p - c).magnitude < r * HIT_SCALE;
        }
    }
}
