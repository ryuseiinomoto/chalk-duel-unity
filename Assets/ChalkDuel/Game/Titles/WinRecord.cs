using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 通算の勝ち数（Unity 版で足したもの）。PlayerPrefs の chalkduel-wins に、数だけを保存する。
    /// ほかの保存（キャラ・スキン・エイム補助）とはキーを分けてあるので、たがいに影響しない。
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

        /// <summary>1勝を足して保存する。この1勝で新しくもらった称号の名前を返す（なければ null）</summary>
        public static string AddWin()
        {
            int before = Wins;
            if (before == int.MaxValue) return null;
            cached = before + 1;
            PlayerPrefs.SetInt(PrefKey, cached);
            PlayerPrefs.Save();
            return Titles.Earned(before, cached);
        }

        /// <summary>PlayerPrefs を外から変えたとき（テストなど）に読み直させる</summary>
        public static void Reload()
        {
            cached = -1;
        }
    }
}
