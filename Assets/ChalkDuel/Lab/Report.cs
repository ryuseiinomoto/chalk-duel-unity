using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ChalkDuel.Lab
{
    /// <summary>何をどう回したか（summary.md のはじめに書く）</summary>
    public sealed class RunInfo
    {
        public string Started = "";
        public string Label = "";
        public uint Seed;
        public int Games;
        public RunOptions Options;
        public int Threads;
        public double WallSeconds;
        public string CommandLine = "";
    }

    /// <summary>summary.md・matches.csv・moves.csv を書く</summary>
    public static class Report
    {
        // 「強すぎ」の目安（仮。docs/cpu-lab-design.md の 3.2。設計側が見るための線で、自動では何も変えない）
        public const double FLAG_WIN_RATE = 0.55;
        public const double FLAG_DMG_SHARE = 0.40;
        public const double FLAG_HIT_RATE = 0.70;
        public const double FLAG_PUNISH_RATE = 0.10;
        /// <summary>技の目安を見るのは、これより多く出した技だけ</summary>
        public const int FLAG_MIN_USES = 30;

        private static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public static void WriteAll(string dir, RunInfo info, IList<MatchupSummary> sums, MatchResult[] results)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "matches.csv"), MatchesCsv(results), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "moves.csv"), MovesCsv(sums), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "defense.csv"), DefenseCsv(sums), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "summary.md"), SummaryMd(info, sums, results), new UTF8Encoding(false));
        }

        private static string F(double v, string fmt = "0.0") { return v.ToString(fmt, IC); }
        private static string Pct(double v) { return (v * 100).ToString("0.0", IC) + "%"; }

        public static string MatchesCsv(MatchResult[] results)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("index,matchup,a,b,seed,a_on_left,winner,score_a,score_b,seconds,rounds,avg_round_sec,avg_winner_hp,dmg_a,dmg_b,wall_ms");
            foreach (MatchResult r in results)
            {
                string w = r.Winner == 0 ? "A" : r.Winner == 1 ? "B" : "draw";
                double rs = r.Rounds.Count > 0 ? r.Rounds.Average(x => x.Seconds) : 0;
                double hp = r.Rounds.Count > 0 ? r.Rounds.Average(x => x.WinnerHp) : 0;
                sb.Append(r.Index).Append(',').Append(r.Matchup).Append(',').Append(r.A).Append(',').Append(r.B).Append(',')
                    .Append(r.Seed).Append(',').Append(r.AOnLeft ? 1 : 0).Append(',').Append(w).Append(',')
                    .Append(r.ScoreA).Append(',').Append(r.ScoreB).Append(',').Append(F(r.Steps / 60.0, "0.00")).Append(',')
                    .Append(r.Rounds.Count).Append(',').Append(F(rs, "0.00")).Append(',').Append(F(hp, "0.000")).Append(',')
                    .Append(F(r.Sides[0].DamageDealt)).Append(',').Append(F(r.Sides[1].DamageDealt)).Append(',')
                    .Append(F(r.WallMs, "0.0")).AppendLine();
            }
            return sb.ToString();
        }

        public static string MovesCsv(IList<MatchupSummary> sums)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("matchup,side,entry,move,uses,hits,blocked,hit_rate,damage,dmg_share,whiffs,punished,punish_rate");
            foreach (MatchupSummary s in sums)
            {
                for (int side = 0; side < 2; side++)
                {
                    SideStats st = s.Sides[side];
                    string name = side == 0 ? s.M.A.Name : s.M.B.Name;
                    foreach (KeyValuePair<string, MoveStat> kv in st.Moves)
                    {
                        MoveStat m = kv.Value;
                        sb.Append(s.M.Key).Append(',').Append(side == 0 ? "A" : "B").Append(',').Append(name).Append(',').Append(kv.Key).Append(',')
                            .Append(m.Uses).Append(',').Append(m.Hits).Append(',').Append(m.Blocked).Append(',')
                            .Append(m.Uses > 0 ? F((double)m.Hits / m.Uses, "0.000") : "").Append(',')
                            .Append(F(m.Damage)).Append(',').Append(st.DamageDealt > 0 ? F(m.Damage / st.DamageDealt, "0.000") : "").Append(',')
                            .Append(m.Melee ? m.Whiffs.ToString(IC) : "").Append(',').Append(m.Melee ? m.Punished.ToString(IC) : "").Append(',')
                            .Append(m.Melee && m.Whiffs > 0 ? F((double)m.Punished / m.Whiffs, "0.000") : "").AppendLine();
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// 守りごと（止めた側に数える）。1 行 = 組み合わせ・側・守りの種類。
        /// moves.csv と同じく、技や守りの種類があとで増えても行が増えるだけで、列は変わらない
        /// </summary>
        public static string DefenseCsv(IList<MatchupSummary> sums)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("matchup,side,entry,defense,count");
            foreach (MatchupSummary s in sums)
            {
                for (int side = 0; side < 2; side++)
                {
                    string name = side == 0 ? s.M.A.Name : s.M.B.Name;
                    foreach (KeyValuePair<string, int> kv in s.Sides[side].Defense)
                        sb.Append(s.M.Key).Append(',').Append(side == 0 ? "A" : "B").Append(',').Append(name).Append(',').Append(kv.Key).Append(',').Append(kv.Value).AppendLine();
                }
            }
            return sb.ToString();
        }

        public static string SummaryMd(RunInfo info, IList<MatchupSummary> sums, MatchResult[] results)
        {
            StringBuilder sb = new StringBuilder();
            int total = results.Length;
            double wall = results.Sum(r => r.WallMs);
            long steps = results.Sum(r => r.Steps);
            sb.AppendLine("# 自動対戦の結果");
            sb.AppendLine();
            sb.AppendLine("- 回した日時：" + info.Started);
            if (info.Label.Length > 0) sb.AppendLine("- コミット：" + info.Label);
            sb.AppendLine("- コマンド：`" + info.CommandLine + "`");
            sb.AppendLine("- はじめの種：" + info.Seed + "（同じ種・同じ指定なら同じ結果）");
            sb.AppendLine("- 組み合わせごとの試合の数：" + info.Games + "（半分ずつ左右を入れかえる。同じ種を左右で 1 回ずつ）");
            sb.AppendLine("- 技パッドの決まり（PadRules）：" + (info.Options.PadRules ? "入" : "切") + "、" + (info.Options.MaxSteps / 3600.0).ToString("0.#", IC) + " 分をこえた試合は引き分け");
            sb.AppendLine("- 全部で " + total + " 試合、ゲームの中の時間 " + F(steps / 60.0 / 60.0, "0.0") + " 分");
            sb.AppendLine("- かかった時間：全体 " + F(info.WallSeconds, "0.0") + " 秒（スレッド " + info.Threads + "）、1 試合あたり "
                + F(wall / Math.Max(1, total), "0.0") + " ミリ秒（1 スレッドで回したときの時間）");
            sb.AppendLine();
            sb.AppendLine("今の CPU（cpu0〜2）同士で強さが違う組では、ねらいのずれ・空中弾の間かく・弓使いの矢の間かく（Combat の中の CPU 用の数）は 2 人とも高い方の強さの数を使う（Sim.Difficulty は 1 つしかないため）。");
            sb.AppendLine();

            // 組み合わせごと
            sb.AppendLine("## 組み合わせごと");
            sb.AppendLine();
            sb.AppendLine("| A | B | 試合 | A の勝ち | B の勝ち | 引き分け | A の勝率 | 95% の幅 | A が左の時の A の勝率 | 1 本の平均秒 | 取った側の残り体力 |");
            sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | --- | ---: | ---: | ---: |");
            foreach (MatchupSummary s in sums)
            {
                double lo, hi;
                s.Interval(out lo, out hi);
                double rs = s.Rounds.Count > 0 ? s.Rounds.Average(x => x.Seconds) : 0;
                double hp = s.Rounds.Count > 0 ? s.Rounds.Average(x => x.WinnerHp) : 0;
                double left = s.GamesAOnLeft > 0 ? (double)s.WinsAOnLeft / s.GamesAOnLeft : 0;
                sb.AppendLine("| " + s.M.A.Name + " | " + s.M.B.Name + " | " + s.Games + " | " + s.WinsA + " | " + s.WinsB + " | " + s.Draws
                    + " | " + Pct(s.RateA) + " | " + Pct(lo) + "〜" + Pct(hi) + " | " + Pct(left) + " | " + F(rs) + " | " + Pct(hp) + " |");
            }
            sb.AppendLine();

            // 総当たりの表
            List<Entry> ents = new List<Entry>();
            foreach (MatchupSummary s in sums)
            {
                if (!ents.Any(e => e.Name == s.M.A.Name)) ents.Add(s.M.A);
                if (!ents.Any(e => e.Name == s.M.B.Name)) ents.Add(s.M.B);
            }
            if (ents.Count > 2)
            {
                sb.AppendLine("## 表（行のがわの勝率）");
                sb.AppendLine();
                sb.Append("| 行 \\ 列 |");
                foreach (Entry e in ents) sb.Append(' ').Append(e.Name).Append(" |");
                sb.AppendLine();
                sb.Append("| --- |");
                foreach (Entry e in ents) sb.Append(" ---: |");
                sb.AppendLine();
                foreach (Entry row in ents)
                {
                    sb.Append("| ").Append(row.Name).Append(" |");
                    foreach (Entry col in ents)
                    {
                        MatchupSummary s = sums.FirstOrDefault(x => x.M.A.Name == row.Name && x.M.B.Name == col.Name);
                        if (s != null) sb.Append(' ').Append(Pct(s.RateA)).Append(" |");
                        else
                        {
                            s = sums.FirstOrDefault(x => x.M.A.Name == col.Name && x.M.B.Name == row.Name);
                            sb.Append(' ').Append(s != null ? Pct(1 - s.RateA) : "").Append(" |");
                        }
                    }
                    sb.AppendLine();
                }
                sb.AppendLine();
            }

            // 技ごと
            sb.AppendLine("## 技ごと");
            sb.AppendLine();
            sb.AppendLine("当たり = ダメージが入った割合。外した・反撃は近い技とつかみだけ（外したあと " + MatchObserver.PUNISH_STEPS + " 回 = "
                + F(MatchObserver.PUNISH_STEPS / 60.0, "0.0#") + " 秒のうちに攻撃をもらった割合）。ダメージの割合はその人が与えたダメージ全体の中の割合。");
            sb.AppendLine();
            foreach (MatchupSummary s in sums)
            {
                for (int side = 0; side < 2; side++)
                {
                    SideStats st = s.Sides[side];
                    string name = side == 0 ? s.M.A.Name : s.M.B.Name;
                    sb.AppendLine("### " + s.M.Key + "：" + (side == 0 ? "A " : "B ") + name);
                    sb.AppendLine();
                    sb.AppendLine("| 技 | 出した | 当たり | 止められた | ダメージ | ダメージの割合 | 外した | 反撃をもらった |");
                    sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
                    foreach (KeyValuePair<string, MoveStat> kv in st.Moves.OrderByDescending(x => x.Value.Damage))
                    {
                        MoveStat m = kv.Value;
                        bool attack = kv.Key != "シールド"; // シールドは攻撃ではないので当たりを書かない
                        sb.AppendLine("| " + kv.Key + " | " + m.Uses + " | " + (attack && m.Uses > 0 ? Pct((double)m.Hits / m.Uses) : "—") + " | " + m.Blocked
                            + " | " + F(m.Damage, "0") + " | " + (st.DamageDealt > 0 ? Pct(m.Damage / st.DamageDealt) : "—")
                            + " | " + (m.Melee ? m.Whiffs.ToString(IC) : "—") + " | " + (m.Melee && m.Whiffs > 0 ? Pct((double)m.Punished / m.Whiffs) : "—") + " |");
                    }
                    if (st.Defense.Count > 0)
                    {
                        sb.AppendLine();
                        sb.AppendLine("止めた（守り）：" + string.Join("、", st.Defense.Select(kv => kv.Key + " " + kv.Value)));
                    }
                    sb.AppendLine();
                }
            }

            // 目安
            sb.AppendLine("## 「強すぎ」の目安に当たった所（仮の線。自動では何も変えない）");
            sb.AppendLine();
            List<string> flags = Flags(sums);
            if (flags.Count == 0) sb.AppendLine("- なし");
            foreach (string f in flags) sb.AppendLine("- " + f);
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>同じ CPU（種類と強さ・遅れが同じ）同士で勝率が 55% をこえる・1 つの技がダメージの 40% をこえる・当たり 70% 超で反撃 10% 未満</summary>
        public static List<string> Flags(IList<MatchupSummary> sums)
        {
            List<string> l = new List<string>();
            foreach (MatchupSummary s in sums)
            {
                bool sameAgent = s.M.A.Kind == s.M.B.Kind && s.M.A.Level == s.M.B.Level;
                if (sameAgent && s.Games > 0)
                {
                    if (s.RateA > FLAG_WIN_RATE) l.Add(s.M.Key + "：A（" + s.M.A.Name + "）の勝率 " + Pct(s.RateA));
                    else if (1 - s.RateA > FLAG_WIN_RATE) l.Add(s.M.Key + "：B（" + s.M.B.Name + "）の勝率 " + Pct(1 - s.RateA));
                }
                for (int side = 0; side < 2; side++)
                {
                    SideStats st = s.Sides[side];
                    string who = s.M.Key + " の " + (side == 0 ? "A " + s.M.A.Name : "B " + s.M.B.Name);
                    foreach (KeyValuePair<string, MoveStat> kv in st.Moves)
                    {
                        MoveStat m = kv.Value;
                        if (st.DamageDealt > 0 && m.Damage / st.DamageDealt > FLAG_DMG_SHARE)
                            l.Add(who + "：「" + kv.Key + "」がダメージの " + Pct(m.Damage / st.DamageDealt));
                        if (m.Melee && m.Uses >= FLAG_MIN_USES)
                        {
                            double hr = (double)m.Hits / m.Uses;
                            double pr = m.Whiffs > 0 ? (double)m.Punished / m.Whiffs : 0;
                            if (hr > FLAG_HIT_RATE && pr < FLAG_PUNISH_RATE)
                                l.Add(who + "：「" + kv.Key + "」が当たり " + Pct(hr) + "、外したあとの反撃 " + Pct(pr));
                        }
                    }
                }
            }
            return l;
        }
    }
}
