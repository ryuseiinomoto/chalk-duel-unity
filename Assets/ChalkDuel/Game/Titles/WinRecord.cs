using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 通算の勝ち数（Unity 版で足したもの）。PlayerPrefs の chalkduel-wins に、数だけを保存する。
    /// ほかの保存（キャラ・スキン・エイム補助）とはキーを分けてあるので、たがいに影響しない。
    /// 称号と画面は、勝ち数をここの Wins からだけ読む（保存のしかたを変えるときは、ここだけ直せばよい）。
    /// NOTE: ポイント・セーブの土台（ProfileStore。docs/progress-spec.md 4章）が main に入ったら、勝ち数は二重に数えず
    ///       ProfileStore.Current.Wins にそろえる。やり方は docs/titles-spec.md の「セーブの土台とそろえる」
    /// </summary>
    public static class WinRecord
    {
        public const string PrefKey = "chalkduel-wins";
        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに読むので）
        private static int cached = -1;

        /// <summary>通算の勝ち数</summary>
        public static int Wins
        {
            get
            {
                if (cached < 0) cached = Mathf.Max(0, PlayerPrefs.GetInt(PrefKey, 0));
                return cached;
            }
        }

        /// <summary>いまの称号（まだなければ null）</summary>
        public static string Title { get { return Titles.Name(Wins); } }

        /// <summary>1勝を足して保存する</summary>
        public static void AddWin()
        {
            int before = Wins;
            if (before == int.MaxValue) return;
            cached = before + 1;
            PlayerPrefs.SetInt(PrefKey, cached);
            PlayerPrefs.Save();
        }

        /// <summary>PlayerPrefs を外から変えたとき（テストなど）に読み直させる</summary>
        public static void Reload()
        {
            cached = -1;
        }
    }
}
