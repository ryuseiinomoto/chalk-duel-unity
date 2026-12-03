using UnityEngine;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// タッチの画面の割りふり（JS: index.html の touchButtons・drawZoneY・hitBtn と pointerdown の左 40%）。
    /// 点はすべて「左上が原点、下が +y」の画面のピクセル（InputReader の線と同じ）。
    /// 数値は JS のまま。JS の CSS ピクセルの値（スティックの遊び 6、カメラの指の 10 など）は CssPx をかけて画面のピクセルにする。
    /// NOTE: ボタンは画面のはしではなく、セーフエリア（iPhone の切り欠き・ホームバーをよけた範囲）の右下から置く。
    ///       JS は viewport-fit=cover で画面いっぱいの canvas の右下から置いている。大きさ（s）は JS と同じく画面全体から決める。
    /// </summary>
    public static class TouchLayout
    {
        public const int Attack = 0, Jump = 1, Dash = 2, Charge = 3, ButtonCount = 4;

        /// <summary>ボタンの文字（JS: touchButtons の label）</summary>
        public static readonly string[] Labels = { "攻撃", "ジャンプ", "ダッシュ", "ため" };
        // 右下からの位置と半径（JS: b('攻撃', 70, 80, 44) など。s = min(SW, SH) / 400 をかける）
        private static readonly float[] Dx = { 70f, 160f, 80f, 170f };
        private static readonly float[] Dy = { 80f, 60f, 175f, 150f };
        private static readonly float[] R = { 44f, 36f, 34f, 30f };

        /// <summary>押したかの判定は半径の 1.15 倍まで（JS: hitBtn）</summary>
        public const float HIT_SCALE = 1.15f;
        /// <summary>この高さ（画面の割合）より上から動かしはじめた指は「描く」（JS: drawZoneY = SH * 0.45）</summary>
        public const float DRAW_ZONE = 0.45f;
        /// <summary>描くエリアより下で、画面の左からこの割合までがスティック（JS: p.x < SW * 0.4）</summary>
        public const float STICK_ZONE = 0.4f;
        /// <summary>スティックの輪の半径（JS: R0 = min(SW, SH) * 0.12）</summary>
        public const float STICK_R = 0.12f;
        /// <summary>スティックの玉の大きさ（輪に対する割合）（JS: R0 * 0.35）</summary>
        public const float STICK_KNOB = 0.35f;
        /// <summary>スティックの遊び（CSS ピクセル）（JS: m > 6）</summary>
        public const float STICK_DEAD = 6f;
        /// <summary>カメラの指がこれより動いたら「回した」（CSS ピクセル）（JS: > 10）</summary>
        public const float CAM_MOVED = 10f;
        /// <summary>カメラの指を動かさずにこの秒より早く離したら攻撃（JS: < 300 ms）</summary>
        public const float TAP_SEC = 0.3f;
        /// <summary>カメラの指で回す量（1 CSS ピクセルあたり）（JS: rotateCam(dx * 0.006, dy * 0.004)）</summary>
        public const float CAM_X = 0.006f, CAM_Y = 0.004f;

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

        public static float DrawZoneY(float sh)
        {
            return sh * DRAW_ZONE;
        }

        public static float StickRadius(float sw, float sh)
        {
            return Mathf.Min(sw, sh) * STICK_R;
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
