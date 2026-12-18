using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 通算の勝ち数（称号用の読み口）。勝ち数そのものは、ポイント・セーブの土台（ProfileStore）の wins を使う。
    /// 数えるのは ProfileStore.RecordMatch（試合が最後まで終わって、自分も CPU の試合でないとき）。ここでは数えない。
    /// 称号と画面は、勝ち数をここの Wins からだけ読む（docs/titles-spec.md）。
    /// </summary>
    public static class WinRecord
    {
        /// <summary>前の版（PR #6）が勝ち数を入れていた PlayerPrefs のキー。1回だけ ProfileStore に写して消す</summary>
        public const string LegacyPrefKey = "chalkduel-wins";

        /// <summary>通算の勝ち数</summary>
        public static int Wins
        {
            get { return ProfileStore.Current.Wins; }
        }

        /// <summary>いまの称号（まだなければ null）</summary>
        public static string Title { get { return Titles.Name(Wins); } }

        /// <summary>
        /// 前の版で chalkduel-wins にためた勝ち数を、ProfileStore の wins に1回だけ写す（大きいほうを残す）。
        /// 起動したときに1回呼ぶ。写したら chalkduel-wins は消すので、2回目からは何もしない
        /// </summary>
        public static void MigrateLegacy()
        {
            if (!PlayerPrefs.HasKey(LegacyPrefKey)) return;
            int old = Mathf.Max(0, PlayerPrefs.GetInt(LegacyPrefKey, 0));
            Profile p = ProfileStore.Current;
            if (old > p.Wins) p.Set(Profile.K_WINS, old);
            PlayerPrefs.DeleteKey(LegacyPrefKey);
            ProfileStore.Save(); // PlayerPrefs.Save もここで呼ばれる
        }
    }
}
