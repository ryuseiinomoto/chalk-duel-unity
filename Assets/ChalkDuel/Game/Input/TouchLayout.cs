using UnityEngine;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// タッチの画面の割りふり（docs/thumb-pad-design.md）。
    ///  - 左 STICK_ZONE（40%）：スティック（高さはどこでも）
    ///  - ジェスチャー（PadSettings.Mode）：右下のすみにジャンプの丸だけ。残りの右側が技パッド
    ///  - ボタン操作：右下に 攻撃・ジャンプ・ダッシュ・ため。残りの右側は「なぞると描く技」（ちょんと触ると攻撃）
    /// 点はすべて「左上が原点、下が +y」の画面のピクセル（InputReader の線と同じ）。
    /// CSS ピクセルの値（スティックの遊び 6 など）は CssPx をかけて画面のピクセルにする。
    /// NOTE: ボタンは画面のはしではなく、セーフエリア（iPhone の切り欠き・ホームバーをよけた範囲）の右下から置く。
    ///       大きさ（s）は Web 版と同じく画面全体から決める。
    /// NOTE: ボタン操作の描く場所は、Web 版の「画面の上」ではなく、スティックより右のボタン以外ぜんぶ（カメラの指はなく、ロックオンで回る）。
    /// </summary>
    public static class TouchLayout
    {
        public const int Jump = 0, Attack = 1, Dash = 2, Charge = 3;

        /// <summary>いまの操作で出すボタンの数（ジェスチャーはジャンプだけ、ボタン操作は4つ）</summary>
        public static int ButtonCount
        {
            get { return PadSettings.Mode == ControlMode.Button ? 4 : 1; }
        }

        /// <summary>ボタンの文字</summary>
        public static readonly string[] Labels = { "ジャンプ", "攻撃", "ダッシュ", "ため" };
        // 右下からの位置と半径（s = min(SW, SH) / 400 をかける）。
        // ジェスチャー：ジャンプは親指のつけ根に近い、右下のすみ。
        // ボタン操作：Web 版と同じならび（攻撃がいちばん大きく右下、その左にジャンプ、上にダッシュ・ため）。右下に寄せて、画面のまん中はあける
        private static readonly float[] GDx = { 62f }, GDy = { 62f }, GR = { 40f };
        private static readonly float[] BDx = { 160f, 70f, 80f, 170f };
        private static readonly float[] BDy = { 60f, 80f, 175f, 150f };
        private static readonly float[] BR = { 36f, 44f, 34f, 30f };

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
            bool btn = PadSettings.Mode == ControlMode.Button;
            float[] dx = btn ? BDx : GDx, dy = btn ? BDy : GDy, rr = btn ? BR : GR;
            if (i < 0 || i >= dx.Length)
            {
                center = new Vector2(-1e6f, -1e6f); // この操作にはないボタン
                radius = 0f;
                return;
            }
            center = new Vector2(right - dx[i] * s, bottom - dy[i] * s);
            radius = rr[i] * s;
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
