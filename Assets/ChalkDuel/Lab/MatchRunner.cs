using System.Diagnostics;
using ChalkDuel.Core;

namespace ChalkDuel.Lab
{
    /// <summary>試合の決まり（組み合わせによらない）</summary>
    public sealed class RunOptions
    {
        /// <summary>技パッドの決まり（Sim.PadRules）。ゲームは試合も練習も true</summary>
        public bool PadRules = true;
        /// <summary>これより長い試合は引き分けにする（Core の回数。はじめは 10 分）</summary>
        public int MaxSteps = 60 * 60 * 10;
    }

    /// <summary>画面なしで 1 試合を回す</summary>
    public static class MatchRunner
    {
        /// <summary>
        /// A と B を戦わせる。aOnLeft なら A が自分の側（fighters[0]、-8 に立つ）。
        /// 今の CPU は Sim の中で動かす（自分の側は CpuP1、相手の側は CpuP2）。強い CPU は外から FrameInput を入れる。
        /// </summary>
        public static MatchResult Run(Entry a, Entry b, bool aOnLeft, uint seed, RunOptions opt)
        {
            Stopwatch sw = Stopwatch.StartNew();
            Entry left = aOnLeft ? a : b;
            Entry right = aOnLeft ? b : a;
            Sim sim = MakeSim(left, right, seed, opt);
            IController lc = left.MakeController();
            IController rc = right.MakeController();
            if (lc != null) lc.Begin(sim, 0);
            if (rc != null) rc.Begin(sim, 1);

            MatchResult r = new MatchResult();
            r.A = a.Name;
            r.B = b.Name;
            r.Seed = seed;
            r.AOnLeft = aOnLeft;
            MatchObserver obs = new MatchObserver(r);
            obs.OnStep(sim); // コンストラクタの中で出た 1 本目の RoundStart を読む
            bool rightExternal = right.Kind != AgentKind.Cpu;
            while (!sim.MatchOver && sim.StepCount < opt.MaxSteps)
            {
                FrameInput li = lc != null ? lc.Next(sim) : FrameInput.Idle;
                if (rightExternal)
                {
                    FrameInput ri = rc != null ? rc.Next(sim) : FrameInput.Idle;
                    sim.Step(li, ri);
                }
                else sim.Step(li);
                obs.OnStep(sim);
            }
            r.Steps = sim.StepCount;
            int ea = aOnLeft ? 0 : 1;
            r.ScoreA = sim.Score[ea];
            r.ScoreB = sim.Score[1 - ea];
            r.Winner = sim.MatchOver ? (sim.Winner == ea ? 0 : 1) : -1;
            r.WallMs = sw.Elapsed.TotalMilliseconds;
            return r;
        }

        /// <summary>
        /// 組み合わせに合う Sim を作る。
        ///  - 相手の側が今の CPU：cpuP2 = true。Sim は相手をいつも剣士にするので、作ったあとでキャラを入れかえる（体力も満タンにする）
        ///  - 自分の側が今の CPU：CpuP1 = true
        ///  - Difficulty（Combat の中の CPU 用の数に使う）：今の CPU が 1 人ならその強さ、2 人なら高い方
        ///  - 今の CPU の考え方の強さ（AiTable.AI）は Sim.CpuLevels で 2 人別々
        /// </summary>
        public static Sim MakeSim(Entry left, Entry right, uint seed, RunOptions opt)
        {
            bool lCpu = left.Kind == AgentKind.Cpu, rCpu = right.Kind == AgentKind.Cpu;
            int diff = lCpu && rCpu ? (left.Level > right.Level ? left.Level : right.Level) : lCpu ? left.Level : rCpu ? right.Level : 2;
            Sim sim = new Sim(diff, left.Chara, right.Chara, seed, rCpu);
            sim.CpuP1 = lCpu;
            sim.CpuLevels = new[] { lCpu ? left.Level : diff, rCpu ? right.Level : diff };
            sim.PadRules = opt.PadRules;
            if (rCpu && sim.P2.Chara != right.Chara)
            {
                sim.P2.ApplyChara(right.Chara);
                sim.P2.Hp = sim.P2.MaxHp;
            }
            return sim;
        }
    }
}
