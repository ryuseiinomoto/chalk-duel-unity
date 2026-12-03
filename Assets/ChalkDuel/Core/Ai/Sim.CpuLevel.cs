namespace ChalkDuel.Core
{
    public sealed partial class Sim
    {
        /// <summary>
        /// 測る道具（Assets/ChalkDuel/Lab）用：今の CPU の強さ（AiTable.AI の段）を 2 人別々にする。
        /// null（はじめの値）なら 2 人とも Difficulty を使う。ゲームとテストは使わない（今の CPU の動きは変わらない）。
        /// NOTE: ねらいのずれ・空中弾の間かく・弓使いの矢の間かく（Combat の中の CPU 用の数）は、これを見ずに Difficulty を使う
        /// </summary>
        public int[] CpuLevels;

        /// <summary>この人の今の CPU の強さ（0〜2）</summary>
        private int CpuLevelOf(Fighter f)
        {
            if (CpuLevels == null) return Difficulty;
            int l = CpuLevels[f.Id];
            return l < 0 ? 0 : l > 2 ? 2 : l;
        }
    }
}
