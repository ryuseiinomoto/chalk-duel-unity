using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.Ui
{
    /// <summary>
    /// 技パッドで何と見分けたかを、画面の下のまん中に短く出す（触って調べるための道具。docs/thumb-pad-design.md）。
    /// 技は Core が出したとき（GameRoot が GroundMove を見て）、取り消し・ため・描く・なし は InputReader が出す。
    /// </summary>
    public static class PadToast
    {
        /// <summary>出している秒</summary>
        public const float Life = 0.9f;

        public static string Text { get; private set; }
        public static float ShownAt { get; private set; } = -100f;
        /// <summary>出した回数（テストで「出たか」を見る）</summary>
        public static int Count { get; private set; }

        public static void Show(string text)
        {
            Text = text;
            ShownAt = Time.unscaledTime;
            Count++;
        }

        /// <summary>技の名前（スマッシュはための段も。0 段は名前だけ、3 段は「満タン」）</summary>
        public static string Label(GroundMove m, int stage)
        {
            if (m == GroundMove.Jab) return "弱";
            if (m == GroundMove.None) return "なし";
            string n = Rules.Move(m).Name;
            if (!Rules.IsSmash(m) || stage <= 0) return n;
            if (stage >= Rules.CHARGE_STAGES) return n + " 満タン";
            return n + " ため" + stage + "段";
        }
    }
}
