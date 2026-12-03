namespace ChalkDuel.Core
{
    /// <summary>
    /// レアスキンのドロップ（Unity 版だけの決まり。Web 版にはない）。
    /// 試合が終わるたびに、低い確率で、まだ持っていないレアスキンが 1 つ落ちる。
    /// ここは数と選び方だけ（乱数は呼ぶ側が 0 以上 1 未満の数でわたす）。持っているかの保存と見た目は Game 側の Skins。
    /// </summary>
    public static class SkinDrop
    {
        /// <summary>勝った試合で落ちる確率（3%）</summary>
        public const float RATE_WIN = 0.03f;
        /// <summary>負けた試合で落ちる確率（1%）</summary>
        public const float RATE_LOSE = 0.01f;

        /// <summary>レアスキンの id（Game 側の Skins と同じ名前）</summary>
        public static readonly string[] IDS = { "kin", "onibi", "niji" };
        /// <summary>落ちやすさ（持っていないものの中で、この重みで選ぶ。小さいほど珍しい）</summary>
        public static readonly int[] WEIGHTS = { 50, 35, 15 };

        public static float Rate(bool win)
        {
            return win ? RATE_WIN : RATE_LOSE;
        }

        /// <summary>
        /// 試合が終わったときの判定。落ちたスキンの番号（IDS の添字）を返す。落ちなければ -1。
        /// owned[i] は IDS[i] をもう持っているか。roll01 は落ちるかどうか、pick01 はどれが落ちるかの乱数（どちらも 0 以上 1 未満）。
        /// 全部持っているときは落ちない。
        /// </summary>
        public static int Roll(bool win, bool[] owned, float roll01, float pick01)
        {
            if (!(roll01 >= 0f && roll01 < Rate(win))) return -1;
            return Pick(owned, pick01);
        }

        /// <summary>まだ持っていないものの中から、重みで 1 つ選ぶ（全部持っていれば -1）</summary>
        public static int Pick(bool[] owned, float pick01)
        {
            int total = 0;
            for (int i = 0; i < IDS.Length; i++)
            {
                if (!Has(owned, i)) total += WEIGHTS[i];
            }
            if (total <= 0) return -1;
            if (!(pick01 >= 0f)) pick01 = 0f;
            float t = pick01 * total;
            int last = -1;
            for (int i = 0; i < IDS.Length; i++)
            {
                if (Has(owned, i)) continue;
                last = i;
                t -= WEIGHTS[i];
                if (t < 0f) return i;
            }
            return last; // pick01 が 1 以上だったときは、最後のもの
        }

        private static bool Has(bool[] owned, int i)
        {
            return owned != null && i < owned.Length && owned[i];
        }
    }
}
