using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChalkDuel.Core
{
    /// <summary>
    /// 遊んだ人の記録（セーブデータ）。Unity 版だけのもの（JS にない）。
    /// 中身は「名前 → 整数」の表1つだけ。ポイント・勝ち数・武器のレベルは、この表の決まった名前に入れる。
    /// ほかの機能（称号・スキン・チーム戦など）も、自分の名前を決めて Get・Set・Add を使えば、保存の形を変えずに足せる
    /// （例：title.win10 = 1、skin.gold = 1）。知らない名前はそのまま残すので、古い版で開いても消えない。
    /// 保存するときの文字は ToText・FromText（1行目が印、そのあと「名前=数」を1行ずつ）。どこに保存するかは Game/ProfileStore が決める。
    /// </summary>
    public sealed class Profile
    {
        /// <summary>保存した文字の1行目（形を変えたら数字を上げる）</summary>
        public const string HEADER = "chalkduel-profile 1";

        /// <summary>いま持っているポイント（使うと減る）</summary>
        public const string K_POINTS = "points";
        /// <summary>これまでにもらったポイントの合計（使っても減らない）</summary>
        public const string K_POINTS_TOTAL = "points.total";
        /// <summary>試合の数・勝った数・負けた数</summary>
        public const string K_MATCHES = "matches";
        public const string K_WINS = "wins";
        public const string K_LOSSES = "losses";

        /// <summary>数の上限（足しすぎてあふれないように）</summary>
        public const int MAX_VALUE = 999999999;

        private readonly Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>名前の数（ないときは 0）</summary>
        public int Get(string key)
        {
            int v;
            return key != null && values.TryGetValue(key, out v) ? v : 0;
        }

        /// <summary>名前に数を入れる（0〜MAX_VALUE に収める）。名前に使えない字（= と改行）があるときは何もしない</summary>
        public void Set(string key, int value)
        {
            if (!ValidKey(key)) return;
            values[key] = value < 0 ? 0 : value > MAX_VALUE ? MAX_VALUE : value;
        }

        /// <summary>名前の数に足す（引くときは負の数）。足したあとの数を返す</summary>
        public int Add(string key, int delta)
        {
            long v = (long)Get(key) + delta;
            Set(key, v < 0 ? 0 : v > MAX_VALUE ? MAX_VALUE : (int)v);
            return Get(key);
        }

        /// <summary>しるし（持っている・もらった）として使うとき：0 でなければ true</summary>
        public bool Has(string key)
        {
            return Get(key) != 0;
        }

        public int Points { get { return Get(K_POINTS); } }
        public int PointsTotal { get { return Get(K_POINTS_TOTAL); } }
        public int Matches { get { return Get(K_MATCHES); } }
        public int Wins { get { return Get(K_WINS); } }
        public int Losses { get { return Get(K_LOSSES); } }

        /// <summary>ポイントをもらう（持っている分と、これまでの合計の両方に足す）</summary>
        public void AddPoints(int n)
        {
            if (n <= 0) return;
            Add(K_POINTS, n);
            Add(K_POINTS_TOTAL, n);
        }

        /// <summary>ポイントを使う。足りなければ何もせず false</summary>
        public bool Spend(int cost)
        {
            if (cost < 0 || Points < cost) return false;
            Add(K_POINTS, -cost);
            return true;
        }

        private static bool ValidKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (c == '=' || c == '\n' || c == '\r') return false;
            }
            return key.Trim().Length == key.Length;
        }

        /// <summary>保存する文字にする（名前の順にならべるので、同じ中身なら同じ文字になる）</summary>
        public string ToText()
        {
            List<string> keys = new List<string>(values.Keys);
            keys.Sort(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder();
            sb.Append(HEADER).Append('\n');
            for (int i = 0; i < keys.Count; i++)
            {
                sb.Append(keys[i]).Append('=').Append(values[keys[i]].ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// 保存した文字から作る。空・印がちがう・こわれた行があっても落ちない（読めた行だけ使う。印がちがえば空の記録）
        /// </summary>
        public static Profile FromText(string text)
        {
            Profile p = new Profile();
            if (string.IsNullOrEmpty(text)) return p;
            string[] lines = text.Split('\n');
            if (lines.Length == 0 || lines[0].Trim() != HEADER) return p;
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                int v;
                if (!int.TryParse(line.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) continue;
                p.Set(line.Substring(0, eq), v);
            }
            return p;
        }
    }
}
