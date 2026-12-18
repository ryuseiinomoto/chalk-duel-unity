namespace ChalkDuel.Core
{
    /// <summary>
    /// 称号（Unity 版で足したもの。JS にない）。通算の勝ち数が決まった数に届くともらえる。
    /// 勝ち数そのものは Game 側（WinRecord.Wins = ProfileStore の wins）。ここは「何勝で何の称号か」だけを決める。
    /// </summary>
    public static class Titles
    {
        /// <summary>称号がもらえる通算の勝ち数（小さい順）</summary>
        public static readonly int[] WINS = { 10, 100, 1000 };
        /// <summary>称号の名前（WINS と同じならび）</summary>
        public static readonly string[] NAMES = { "チョークの新星", "黒板の達人", "伝説のチョークマスター" };

        /// <summary>いまの段（0 = まだ称号なし、1 = 10勝、2 = 100勝、3 = 1000勝）</summary>
        public static int Rank(int wins)
        {
            int r = 0;
            for (int i = 0; i < WINS.Length; i++) if (wins >= WINS[i]) r = i + 1;
            return r;
        }

        /// <summary>いまの称号の名前（まだなければ null）</summary>
        public static string Name(int wins)
        {
            int r = Rank(wins);
            return r == 0 ? null : NAMES[r - 1];
        }

        /// <summary>次の称号がもらえる勝ち数（もう全部もらっていれば 0）</summary>
        public static int NextAt(int wins)
        {
            int r = Rank(wins);
            return r >= WINS.Length ? 0 : WINS[r];
        }

        /// <summary>勝ち数が before から after に増えたとき、新しくもらった称号の名前（なければ null）</summary>
        public static string Earned(int before, int after)
        {
            int r = Rank(after);
            return r > Rank(before) ? NAMES[r - 1] : null;
        }
    }
}
