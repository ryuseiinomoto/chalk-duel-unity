using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ChalkDuel.Lab
{
    /// <summary>
    /// 測る道具の入口（tools/balance-run.sh から、Unity を開かずに動かす）。
    ///
    /// 使い方：
    ///   --entries cpu0:ken,cpu1:ken,cpu2:ken   総当たり（同じもの同士もふくむ）
    ///   --pairs "strong0:ken~cpu2:ken;strong12:ken~cpu2:ken"   組み合わせを直に書く（; で区切る）
    ///   --games 200       組み合わせごとの試合の数（偶数）
    ///   --seed 1          はじめの種
    ///   --pad-rules on    技パッドの決まり（on / off。はじめは on = ゲームと同じ）
    ///   --threads 0       スレッドの数（0 = CPU の数）
    ///   --max-minutes 10  これより長い試合は引き分け
    ///   --out DIR         出す場所（tools/balance-run.sh が Builds/balance/日時 をわたす）
    ///   --label TEXT      summary.md に書くコミットなど
    /// </summary>
    public static class BalanceMain
    {
        public static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine("指定がおかしい: " + e.Message);
                return 2;
            }
        }

        private static int Run(string[] args)
        {
            Dictionary<string, string> a = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException("知らない指定: " + args[i]);
                if (i + 1 >= args.Length) throw new ArgumentException(args[i] + " のあとに値がない");
                a[args[i].Substring(2)] = args[++i];
            }
            string Get(string k, string d) { string v; return a.TryGetValue(k, out v) ? v : d; }

            List<Matchup> ms = new List<Matchup>();
            if (a.ContainsKey("entries"))
                ms.AddRange(BalanceRun.RoundRobin(Get("entries", "").Split(',').Where(s => s.Trim().Length > 0).Select(Entry.Parse).ToList()));
            if (a.ContainsKey("pairs"))
            {
                foreach (string p in Get("pairs", "").Split(';'))
                {
                    if (p.Trim().Length == 0) continue;
                    string[] ab = p.Split('~');
                    if (ab.Length != 2) throw new ArgumentException("組み合わせは A~B: " + p);
                    ms.Add(new Matchup(Entry.Parse(ab[0]), Entry.Parse(ab[1])));
                }
            }
            if (ms.Count == 0) throw new ArgumentException("--entries か --pairs が要る");

            int games = int.Parse(Get("games", "200"));
            uint seed = uint.Parse(Get("seed", "1"));
            RunOptions opt = new RunOptions();
            string pad = Get("pad-rules", "on");
            if (pad != "on" && pad != "off") throw new ArgumentException("--pad-rules は on か off");
            opt.PadRules = pad == "on";
            opt.MaxSteps = (int)(double.Parse(Get("max-minutes", "10"), System.Globalization.CultureInfo.InvariantCulture) * 3600);
            int threads = int.Parse(Get("threads", "0"));
            if (threads <= 0) threads = Environment.ProcessorCount;
            string outDir = Get("out", Path.Combine("Builds", "balance", DateTime.Now.ToString("yyyyMMdd-HHmmss")));

            RunInfo info = new RunInfo();
            info.Started = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            info.Label = Get("label", "");
            info.Seed = seed;
            info.Games = games;
            info.Options = opt;
            info.Threads = threads;
            info.CommandLine = "tools/balance-run.sh " + string.Join(" ", args.Where((s, i) => !(s == "--out" || (i > 0 && args[i - 1] == "--out")) && !(s == "--label" || (i > 0 && args[i - 1] == "--label"))).Select(Quote));

            Console.Error.WriteLine("組み合わせ " + ms.Count + " × " + games + " 試合 = " + ms.Count * games + " 試合（スレッド " + threads + "）");
            Stopwatch sw = Stopwatch.StartNew();
            int lastPct = -1;
            object gate = new object();
            MatchResult[] results = BalanceRun.RunAll(ms, games, seed, opt, threads, (d, t) =>
            {
                int pct = d * 10 / t;
                lock (gate)
                {
                    if (pct != lastPct)
                    {
                        lastPct = pct;
                        Console.Error.WriteLine("  " + d + " / " + t + "（" + sw.Elapsed.TotalSeconds.ToString("0") + " 秒）");
                    }
                }
            });
            info.WallSeconds = sw.Elapsed.TotalSeconds;
            List<MatchupSummary> sums = BalanceRun.Summarize(ms, results);
            Report.WriteAll(outDir, info, sums, results);
            Console.WriteLine(Path.Combine(outDir, "summary.md"));
            return 0;
        }

        private static string Quote(string s)
        {
            return s.IndexOfAny(new[] { ' ', ';', '~' }) >= 0 ? "\"" + s + "\"" : s;
        }
    }
}
