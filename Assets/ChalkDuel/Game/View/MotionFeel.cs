using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 体の動きの手ざわり（見た目だけ）。斬る・とぶ・着地・走りの「リアルさ」の数と曲線をまとめる。
    /// ルールの数値・当たりのタイミングは変えない（斬りの当たりは押した瞬間に決まる。ここは絵の動きだけ）。
    /// 入力は遅らせない：予備動作は振りの時間の中の、ごく短いはじめ（約 20 ms）だけにする。
    /// FighterView（チョーク人形・墨）と NekoAvatar（ねこ耳パーカーの骨）が使う。
    /// </summary>
    public static class MotionFeel
    {
        /// <summary>予備動作（少し後ろへ引く）の終わり（振りの進み 0〜1 のうち）</summary>
        public const float WIND_END = 0.1f;
        /// <summary>振りぬいて一番行き過ぎるところ（振りの進み）</summary>
        public const float STRIKE_END = 0.42f;
        /// <summary>予備動作でどれだけ後ろへ引くか（振りの幅を 1 として）</summary>
        public const float WIND_BACK = 0.14f;
        /// <summary>振りぬいたときの行き過ぎ（振りの幅を 1 として）</summary>
        public const float OVERSHOOT = 0.12f;

        /// <summary>大ジャンプの前宙の秒（大ジャンプの上がる時間 BIG_JUMP_V / GRAV = 0.5 秒にほぼ合わせる）</summary>
        public const float BIG_FLIP_TIME = 0.55f;
        /// <summary>前宙で回す中心の高さ（体のまんなか）</summary>
        public const float BIG_FLIP_CENTER_Y = 1.15f;

        /// <summary>走りで曲がるときの、体の内側へのかたむき（向きの変わる速さ（ラジアン/秒）× 速さ あたり）</summary>
        public const float BANK_PER = 0.0045f;
        public const float BANK_MAX = 0.2f;
        /// <summary>前へ速くなる（なる途中）ときの前のめり（前向きの加速 1 あたり）</summary>
        public const float ACCEL_LEAN_PER = 0.006f;
        public const float ACCEL_LEAN_MAX = 0.14f;

        /// <summary>
        /// 振りの進み t（0〜1）を、振りの形の進み（-WIND_BACK 〜 1+OVERSHOOT 〜 1）にする：
        /// ごく短く引く → 一気に振りぬいて少し行き過ぎる → 振りぬいた形へ落ちつく（フォロースルー）
        /// </summary>
        public static float Slash(float t)
        {
            if (t <= 0f) return 0f;
            if (t < WIND_END)
            {
                float k = t / WIND_END;
                return -WIND_BACK * k * k * (3f - 2f * k);
            }
            if (t < STRIKE_END)
            {
                float u = (t - WIND_END) / (STRIKE_END - WIND_END);
                float e = 1f - (1f - u) * (1f - u) * (1f - u);
                return -WIND_BACK + (1f + OVERSHOOT + WIND_BACK) * e;
            }
            float s = Mathf.Clamp01((t - STRIKE_END) / (1f - STRIKE_END));
            return 1f + OVERSHOOT * (1f - s * s * (3f - 2f * s));
        }

        /// <summary>前宙の回り（0〜1）。はじめと終わりはゆっくり、まんなかは速く</summary>
        public static float Flip(float p)
        {
            p = Mathf.Clamp01(p);
            return p * p * (3f - 2f * p);
        }

        /// <summary>角度の差（-π〜π）</summary>
        public static float AngleDiff(float a, float b)
        {
            float d = a - b;
            while (d > Mathf.PI) d -= 2f * Mathf.PI;
            while (d < -Mathf.PI) d += 2f * Mathf.PI;
            return d;
        }
    }
}
