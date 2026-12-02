namespace ChalkDuel.Core
{
    /// <summary>CPU の強さ1段の値（JS: cpu.js の AI の1行）</summary>
    public struct AiParams
    {
        /// <summary>考え直すまでの秒（×0.7〜1.3 の乱数）</summary>
        public float React;
        /// <summary>攻めっ気（攻撃する確率など）</summary>
        public float Aggro;
        /// <summary>技を出す確率のもと</summary>
        public float Skill;
        /// <summary>弾・いなずまをよける確率</summary>
        public float Guard;
        /// <summary>近づく速さの倍率</summary>
        public float Speed;
        /// <summary>ジャンプする確率のもと</summary>
        public float Jump;

        public AiParams(float react, float aggro, float skill, float guard, float speed, float jump)
        {
            React = react;
            Aggro = aggro;
            Skill = skill;
            Guard = guard;
            Speed = speed;
            Jump = jump;
        }
    }

    /// <summary>CPU の数値（JS: cpu.js の AI と cpuInput の中の数値）</summary>
    public static class AiTable
    {
        /// <summary>強さ3段階（0 やさしい、1 ふつう、2 つよい）（JS: AI）</summary>
        public static readonly AiParams[] AI =
        {
            new AiParams(0.3f, 0.6f, 0.35f, 0.25f, 0.85f, 0.15f),
            new AiParams(0.26f, 0.65f, 0.4f, 0.35f, 0.9f, 0.2f),
            new AiParams(0.14f, 0.85f, 0.75f, 0.7f, 1f, 0.4f),
        };

        /// <summary>難しさの名前（JS: hud.js の ['やさしい', 'ふつう', 'つよい']）</summary>
        public static readonly string[] DIFFICULTY_NAMES = { "やさしい", "ふつう", "つよい" };

        /// <summary>考え直す間かくの乱数の下限（JS: rand(0.7, 1.3)）</summary>
        public const float REACT_MIN = 0.7f;
        /// <summary>考え直す間かくの乱数の上限</summary>
        public const float REACT_MAX = 1.3f;
        /// <summary>ため中、相手がこれより近いとやめる（JS: dist2 < 5）</summary>
        public const float CHARGE_CANCEL_DIST = 5f;
        /// <summary>この距離より近い弾に気づく（高さもふくめた距離）（JS: distanceTo(f.pos) < 9）</summary>
        public const float THREAT_DIST = 9f;
        /// <summary>よけるときジャンプにする確率（のこりはダッシュ）（JS: Math.random() < 0.5）</summary>
        public const float THREAT_JUMP_CHANCE = 0.5f;
        /// <summary>この距離より近いいなずまからにげる（JS: < 3）</summary>
        public const float BOLT_DODGE_DIST = 3f;
        /// <summary>空中でこれより遠いとチョーク弾を撃つ（JS: d > 3）</summary>
        public const float AIR_ATTACK_DIST = 3f;
        /// <summary>技を出す確率 = skill × これ（JS: P.skill * 0.35）</summary>
        public const float SKILL_MUL = 0.35f;
        /// <summary>これより遠いとチョーク砲（JS: d > 7）</summary>
        public const float LINE_DIST = 7f;
        /// <summary>近いときにいなずまを出す確率（JS: Math.random() < 0.5）</summary>
        public const float ZIGZAG_CHANCE = 0.5f;
        /// <summary>これより遠くて気が足りないとためる（JS: d > 11）</summary>
        public const float CHARGE_DIST = 11f;
        /// <summary>ためる確率（JS: Math.random() < 0.35）</summary>
        public const float CHARGE_CHANCE = 0.35f;
        /// <summary>ためる時間の下限（JS: rand(0.6, 1.2)）</summary>
        public const float CHARGE_MIN = 0.6f;
        /// <summary>ためる時間の上限</summary>
        public const float CHARGE_MAX = 1.2f;
        /// <summary>横に回る向きを変える確率（JS: Math.random() < 0.25）</summary>
        public const float STRAFE_FLIP = 0.25f;
        /// <summary>ジャンプの確率 = jump × これ（JS: P.jump * 0.3）</summary>
        public const float JUMP_MUL = 0.3f;
        /// <summary>これより遠いと近づく（JS: d > 2.2）</summary>
        public const float CLOSE_DIST = 2.2f;
        /// <summary>近づくときの横に回る強さ（JS: 0.35）</summary>
        public const float STRAFE = 0.35f;
        /// <summary>これより遠いとダッシュで近づくことがある（JS: d > 8）</summary>
        public const float DASH_DIST = 8f;
        /// <summary>ダッシュの確率 = aggro × これ（JS: 0.15 * P.aggro）</summary>
        public const float DASH_MUL = 0.15f;
        /// <summary>近いときの横に回る強さ（JS: 0.3）</summary>
        public const float CLOSE_STRAFE = 0.3f;
        /// <summary>近いとき下がる確率（JS: Math.random() < 0.3）</summary>
        public const float BACK_OFF_CHANCE = 0.3f;
    }
}
