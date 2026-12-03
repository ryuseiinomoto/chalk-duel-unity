using UnityEngine;

namespace ChalkDuel.Game.View
{
    /// <summary>
    /// 自分のキャラのスキン（見た目だけ。動き・当たり・技は同じ）。JS: mySkin と localStorage 'chalkduel-skin'。
    /// チョーク・ねこ耳パーカー（VRM のモデル。Web 版と同じ id の neko）・墨。相手（CPU）はいつもチョーク。
    /// タイトルの画面（GameGui）が変え、キャラの見た目（FighterView）が読む。
    /// </summary>
    public static class Skins
    {
        public const string PrefKey = "chalkduel-skin";
        public const string Chalk = "chalk";
        public const string Neko = "neko";
        public const string Sumi = "sumi";

        /// <summary>選べるスキン（タイトルに並べる順。Web 版の SKINS と同じ）</summary>
        public static readonly string[] All = { Chalk, Neko, Sumi };

        // PlayerPrefs を読むのは1回だけ（タイトルは OnGUI のたびに、キャラの見た目もときどき読むので）
        private static string cached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            cached = null;
        }

        private static string Valid(string s)
        {
            return s == Sumi ? Sumi : s == Neko ? Neko : Chalk;
        }

        /// <summary>いまのスキン（知らない値ならチョーク）</summary>
        public static string Current
        {
            get
            {
                if (cached == null) cached = Valid(PlayerPrefs.GetString(PrefKey, Chalk));
                return cached;
            }
            set
            {
                cached = Valid(value);
                PlayerPrefs.SetString(PrefKey, cached);
                PlayerPrefs.Save();
            }
        }

        /// <summary>PlayerPrefs を外から変えたとき（テストなど）に読み直させる</summary>
        public static void Reload()
        {
            cached = null;
        }

        /// <summary>ボタンに出す名前（JS: スキンのボタン）</summary>
        public static string Label(string id)
        {
            return id == Sumi ? "墨（笠の浪人）" : id == Neko ? "ねこ耳パーカー" : "チョーク";
        }
    }
}
