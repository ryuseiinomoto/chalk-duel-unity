using System;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game
{
    /// <summary>
    /// 遊んだ人の記録（Core の Profile）を、この端末に保存する・読む。Unity 版だけのもの（JS にない）。
    /// 保存先は PlayerPrefs の `chalkduel-profile`（Profile.ToText の文字をそのまま入れる）。
    /// 使い方：ProfileStore.Current で読む・書きかえる → ProfileStore.Save() で保存する。
    /// ほかの機能（称号・スキンなど）は、試合が終わったときの MatchRecorded を聞いて、自分の名前の数を Current に書けばよい
    /// （MatchRecorded の中で書いた分は、そのあとまとめて保存される）。
    /// </summary>
    public static class ProfileStore
    {
        public const string PrefKey = "chalkduel-profile";

        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに読むので）
        private static Profile cached;

        /// <summary>記録が変わって保存された（画面の文字を作り直すなど）</summary>
        public static event Action Changed;

        /// <summary>
        /// 試合の結果を記録に書きこんだ（結果、もらったポイント）。保存の直前に呼ばれる。
        /// ここで Current に書いたものは、いっしょに保存される
        /// </summary>
        public static event Action<MatchResult, int> MatchRecorded;

        /// <summary>保存のたびに 1 ふえる数（画面が「前に見たときから変わったか」を安く見分けるため）</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cached = null;
            Changed = null;
            MatchRecorded = null;
            Version = 0;
        }

        /// <summary>いまの記録（はじめて読むときに PlayerPrefs から作る。こわれていたら空の記録）</summary>
        public static Profile Current
        {
            get
            {
                if (cached == null) cached = Profile.FromText(PlayerPrefs.GetString(PrefKey, ""));
                return cached;
            }
        }

        /// <summary>いまの記録を保存する</summary>
        public static void Save()
        {
            PlayerPrefs.SetString(PrefKey, Current.ToText());
            PlayerPrefs.Save();
            Version++;
            Action h = Changed;
            if (h != null) h();
        }

        /// <summary>試合の結果を記録に書きこんで保存する。もらったポイントを返す</summary>
        public static int RecordMatch(MatchResult r)
        {
            int pts = Progress.ApplyMatch(Current, r);
            Action<MatchResult, int> h = MatchRecorded;
            if (h != null) h(r, pts);
            Save();
            return pts;
        }

        /// <summary>PlayerPrefs を外から変えたとき（テストなど）に読み直させる</summary>
        public static void Reload()
        {
            cached = null;
            Version++;
        }
    }
}
