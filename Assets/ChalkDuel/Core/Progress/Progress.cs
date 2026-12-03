namespace ChalkDuel.Core
{
    /// <summary>試合1つの結果（記録に書きこむ分だけ）</summary>
    public struct MatchResult
    {
        /// <summary>自分が勝ったか</summary>
        public bool Won;
        /// <summary>自分がとった本数・相手がとった本数</summary>
        public int MyRounds;
        public int FoeRounds;
        /// <summary>CPU の強さ（0 やさしい、1 ふつう、2 つよい）</summary>
        public int Difficulty;
        /// <summary>自分のキャラ</summary>
        public CharaId Chara;

        /// <summary>終わった試合（Sim）から作る。自分は fighters[0]</summary>
        public static MatchResult From(Sim sim)
        {
            MatchResult r = new MatchResult();
            r.Won = sim.Winner == 0;
            r.MyRounds = sim.Score[0];
            r.FoeRounds = sim.Score[1];
            r.Difficulty = sim.Difficulty;
            r.Chara = sim.P1.Chara;
            return r;
        }
    }

    /// <summary>武器を解放しようとした結果</summary>
    public enum UnlockResult
    {
        /// <summary>解放した（ポイントを使い、その段を装備した）</summary>
        Ok,
        /// <summary>もういちばん上の段</summary>
        MaxLevel,
        /// <summary>ポイントが足りない</summary>
        NotEnoughPoints,
    }

    /// <summary>
    /// ポイントと武器のレベルの決まり。Unity 版だけのもの（JS にない）。
    /// ポイントは試合が終わるともらえる（勝っても負けても）。ためたポイントで、剣・弓の次の段を順番に解放する。
    /// 解放した段の中からは、好きな段を装備できる（弱い段にもどして遊べる）。
    /// </summary>
    public static class Progress
    {
        /// <summary>勝ったときのポイント（CPU の強さ別：やさしい・ふつう・つよい）</summary>
        public static readonly int[] PT_WIN = { 100, 150, 200 };
        /// <summary>負けたときのポイント</summary>
        public const int PT_LOSE = 30;
        /// <summary>とった1本ごとのポイント（勝っても負けても）</summary>
        public const int PT_ROUND = 20;

        // ---- Profile の名前 ----
        /// <summary>解放したいちばん上の段（入っていなければ 1）</summary>
        public static string KeyUnlocked(CharaId chara) { return "weapon." + WeaponTable.KeyOf(chara) + ".unlocked"; }
        /// <summary>装備している段（入っていなければ 1）</summary>
        public static string KeyEquipped(CharaId chara) { return "weapon." + WeaponTable.KeyOf(chara) + ".equipped"; }
        /// <summary>キャラ別の勝った数</summary>
        public static string KeyWins(CharaId chara) { return "wins." + WeaponTable.KeyOf(chara); }

        // ---- ポイント ----

        /// <summary>試合1つでもらえるポイント</summary>
        public static int RewardPoints(MatchResult r)
        {
            int d = r.Difficulty < 0 ? 0 : r.Difficulty > 2 ? 2 : r.Difficulty;
            int rounds = r.MyRounds < 0 ? 0 : r.MyRounds;
            return (r.Won ? PT_WIN[d] : PT_LOSE) + rounds * PT_ROUND;
        }

        /// <summary>
        /// 試合の結果を記録に書きこむ（試合の数・勝ち負け・キャラ別の勝ち数・ポイント）。もらったポイントを返す。
        /// 保存はしない（呼ぶ側が ProfileStore.Save する）
        /// </summary>
        public static int ApplyMatch(Profile p, MatchResult r)
        {
            p.Add(Profile.K_MATCHES, 1);
            if (r.Won)
            {
                p.Add(Profile.K_WINS, 1);
                p.Add(KeyWins(r.Chara), 1);
            }
            else
            {
                p.Add(Profile.K_LOSSES, 1);
            }
            int pts = RewardPoints(r);
            p.AddPoints(pts);
            return pts;
        }

        // ---- 武器のレベル ----

        /// <summary>解放したいちばん上の段（1〜5）</summary>
        public static int Unlocked(Profile p, CharaId chara)
        {
            return WeaponTable.Clamp(p.Get(KeyUnlocked(chara)));
        }

        /// <summary>装備している段（1〜解放した段）</summary>
        public static int Equipped(Profile p, CharaId chara)
        {
            int e = WeaponTable.Clamp(p.Get(KeyEquipped(chara)));
            int u = Unlocked(p, chara);
            return e > u ? u : e;
        }

        /// <summary>次の段を解放するのに使うポイント（もういちばん上なら -1）</summary>
        public static int NextCost(Profile p, CharaId chara)
        {
            int u = Unlocked(p, chara);
            return u >= WeaponTable.MAX_LV ? -1 : WeaponTable.Get(chara, u + 1).Cost;
        }

        /// <summary>次の段を解放する（順番に1段ずつ）。できたら、その段を装備する</summary>
        public static UnlockResult UnlockNext(Profile p, CharaId chara)
        {
            int u = Unlocked(p, chara);
            if (u >= WeaponTable.MAX_LV) return UnlockResult.MaxLevel;
            if (!p.Spend(WeaponTable.Get(chara, u + 1).Cost)) return UnlockResult.NotEnoughPoints;
            p.Set(KeyUnlocked(chara), u + 1);
            p.Set(KeyEquipped(chara), u + 1);
            return UnlockResult.Ok;
        }

        /// <summary>解放した段の中から装備する。まだ解放していない段なら何もせず false</summary>
        public static bool Equip(Profile p, CharaId chara, int lv)
        {
            if (lv < 1 || lv > Unlocked(p, chara)) return false;
            p.Set(KeyEquipped(chara), lv);
            return true;
        }
    }
}
