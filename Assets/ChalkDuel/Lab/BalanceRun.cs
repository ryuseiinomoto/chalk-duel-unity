using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ChalkDuel.Lab
{
    /// <summary>組み合わせ 1 つ（A 対 B）</summary>
    public sealed class Matchup
    {
        public Entry A, B;
        public string Key { get { return A.Name + " vs " + B.Name; } }

        public Matchup(Entry a, Entry b)
        {
            A = a;
            B = b;
        }
    }

    /// <summary>組み合わせ 1 つぶんのまとめ</summary>
    public sealed class MatchupSummary
    {
        public Matchup M;
        public int Games, WinsA, WinsB, Draws;
        public readonly List<RoundInfo> Rounds = new List<RoundInfo>();
        public readonly SideStats[] Sides = { new SideStats(), new SideStats() };
        public double WallMs;
        public long Steps;
        /// <summary>A が自分の側に立った試合での A の勝ち数（立ち位置のかたよりを見るため）</summary>
        public int WinsAOnLeft, GamesAOnLeft;

        /// <summary>A の勝率（引き分けは半分）</summary>
        public double RateA { get { return Games > 0 ? (WinsA + 0.5 * Draws) / Games : 0.0; } }

        /// <summary>A の勝率の 95% の区間（ウィルソンの式）</summary>
        public void Interval(out double lo, out double hi)
        {
            Wilson(RateA, Games, out lo, out hi);
        }

        public static void Wilson(double p, int n, out double lo, out double hi)
        {
            if (n <= 0)
            {
                lo = 0;
                hi = 1;
                return;
            }
            const double z = 1.96;
            double z2 = z * z;
            double den = 1 + z2 / n;
            double c = (p + z2 / (2 * n)) / den;
            double h = z * Math.Sqrt(p * (1 - p) / n + z2 / (4.0 * n * n)) / den;
            lo = Math.Max(0, c - h);
            hi = Math.Min(1, c + h);
        }
    }

    /// <summary>
    /// 何百試合も回す。組み合わせごとに games 試合（半分は A が自分の側、半分は B が自分の側。同じ種を左右で 1 回ずつ使う）。
    /// 種は（はじめの種・組み合わせの名前・何組目か）から決まるので、同じ指定なら同じ結果になる。
    /// 試合はばらばらのスレッドで回すが、結果は試合の番号の順に並べる（スレッドの数で結果は変わらない）。
    /// </summary>
    public static class BalanceRun
    {
        public static uint SeedOf(uint baseSeed, string matchupKey, int pair)
        {
            ulong h = 1469598103934665603UL;
            unchecked
            {
                foreach (char ch in matchupKey)
                {
                    h ^= ch;
                    h *= 1099511628211UL;
                }
                ulong x = h ^ ((ulong)baseSeed << 32) ^ (ulong)(uint)pair * 0x9E3779B97F4A7C15UL;
                // splitmix64
                x += 0x9E3779B97F4A7C15UL;
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
                x ^= x >> 31;
                uint s = (uint)(x ^ (x >> 32));
                return s != 0u ? s : 1u;
            }
        }

        /// <summary>全部の試合を回す。返す配列は試合の番号の順</summary>
        public static MatchResult[] RunAll(IList<Matchup> matchups, int games, uint baseSeed, RunOptions opt, int threads, Action<int, int> progress)
        {
            if (games < 2 || games % 2 != 0) throw new ArgumentException("試合の数は 2 以上の偶数（左右を同じ数にするため）");
            int total = matchups.Count * games;
            MatchResult[] results = new MatchResult[total];
            int done = 0;
            ParallelOptions po = new ParallelOptions();
            po.MaxDegreeOfParallelism = threads > 0 ? threads : Environment.ProcessorCount;
            Parallel.For(0, total, po, i =>
            {
                int mi = i / games, gi = i % games;
                Matchup m = matchups[mi];
                uint seed = SeedOf(baseSeed, m.Key, gi / 2);
                MatchResult r = MatchRunner.Run(m.A, m.B, gi % 2 == 0, seed, opt);
                r.Index = i;
                r.Matchup = m.Key;
                results[i] = r;
                int d = Interlocked.Increment(ref done);
                if (progress != null) progress(d, total);
            });
            return results;
        }

        public static List<MatchupSummary> Summarize(IList<Matchup> matchups, MatchResult[] results)
        {
            Dictionary<string, MatchupSummary> by = new Dictionary<string, MatchupSummary>();
            List<MatchupSummary> list = new List<MatchupSummary>();
            foreach (Matchup m in matchups)
            {
                MatchupSummary s = new MatchupSummary();
                s.M = m;
                by[m.Key] = s;
                list.Add(s);
            }
            foreach (MatchResult r in results)
            {
                MatchupSummary s = by[r.Matchup];
                s.Games++;
                if (r.Winner == 0) s.WinsA++;
                else if (r.Winner == 1) s.WinsB++;
                else s.Draws++;
                if (r.AOnLeft)
                {
                    s.GamesAOnLeft++;
                    if (r.Winner == 0) s.WinsAOnLeft++;
                }
                s.Rounds.AddRange(r.Rounds);
                s.Sides[0].Add(r.Sides[0]);
                s.Sides[1].Add(r.Sides[1]);
                s.WallMs += r.WallMs;
                s.Steps += r.Steps;
            }
            return list;
        }

        /// <summary>総当たり（同じもの同士もふくむ）</summary>
        public static List<Matchup> RoundRobin(IList<Entry> entries)
        {
            List<Matchup> l = new List<Matchup>();
            for (int i = 0; i < entries.Count; i++)
                for (int j = i; j < entries.Count; j++)
                    l.Add(new Matchup(entries[i], entries[j]));
            return l;
        }
    }
}
