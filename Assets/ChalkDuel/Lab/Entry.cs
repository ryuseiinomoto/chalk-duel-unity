using System;
using ChalkDuel.Core;

namespace ChalkDuel.Lab
{
    /// <summary>だれが動かすか</summary>
    public enum AgentKind
    {
        /// <summary>今の CPU（Core/Ai/Sim.Cpu.cs）。Sim の中で動く（CpuP1・CpuP2）</summary>
        Cpu,
        /// <summary>強い CPU（先を試す）。外から FrameInput を入れる</summary>
        Strong,
    }

    /// <summary>
    /// 外から FrameInput を入れる CPU（人と同じ入口）。1 試合ごとに 1 つ作る。
    /// </summary>
    public interface IController
    {
        /// <summary>試合のはじめに 1 回。me = 動かす側（0 / 1）</summary>
        void Begin(Sim sim, int me);

        /// <summary>毎回（Sim.Step の前）。この回の入力を返す</summary>
        FrameInput Next(Sim sim);
    }

    /// <summary>
    /// 対戦に出る 1 人（だれが動かすか + キャラ）。文字で書くと「cpu2:ken」「strong12:yumi」。
    ///  - cpu0・cpu1・cpu2：今の CPU の強さ 0・1・2
    ///  - strong0・strong12・strong21：強い CPU。数は反応の遅れ（Core の回数）
    /// </summary>
    public sealed class Entry
    {
        public AgentKind Kind;
        /// <summary>今の CPU なら強さ（0〜2）、強い CPU なら反応の遅れ（回）</summary>
        public int Level;
        public CharaId Chara;

        public Entry(AgentKind kind, int level, CharaId chara)
        {
            Kind = kind;
            Level = level;
            Chara = chara;
        }

        public string Name
        {
            get { return (Kind == AgentKind.Cpu ? "cpu" : "strong") + Level + ":" + CharaName(Chara); }
        }

        public override string ToString() { return Name; }

        public static string CharaName(CharaId c)
        {
            return c.ToString().ToLowerInvariant();
        }

        /// <summary>「cpu2:ken」の形を読む。キャラを書かなければ剣士</summary>
        public static Entry Parse(string s)
        {
            s = s.Trim();
            string who = s, chara = "ken";
            int colon = s.IndexOf(':');
            if (colon >= 0)
            {
                who = s.Substring(0, colon);
                chara = s.Substring(colon + 1);
            }
            CharaId c;
            if (!TryChara(chara, out c)) throw new ArgumentException("キャラが分からない: " + chara);
            if (who.StartsWith("cpu", StringComparison.Ordinal))
            {
                int lv = int.Parse(who.Substring(3));
                if (lv < 0 || lv > 2) throw new ArgumentException("今の CPU の強さは 0〜2: " + s);
                return new Entry(AgentKind.Cpu, lv, c);
            }
            if (who.StartsWith("strong", StringComparison.Ordinal))
            {
                int delay = who.Length > 6 ? int.Parse(who.Substring(6)) : 0;
                if (delay < 0 || delay > 120) throw new ArgumentException("反応の遅れは 0〜120: " + s);
                return new Entry(AgentKind.Strong, delay, c);
            }
            throw new ArgumentException("だれが動かすか分からない（cpu0〜2 か strongN）: " + s);
        }

        private static bool TryChara(string s, out CharaId c)
        {
            foreach (CharaId v in Enum.GetValues(typeof(CharaId)))
            {
                if (CharaName(v) == s.Trim().ToLowerInvariant())
                {
                    c = v;
                    return true;
                }
            }
            c = CharaId.Ken;
            return false;
        }

        /// <summary>外から入力を入れる CPU を作る（今の CPU なら null）</summary>
        public IController MakeController()
        {
            if (Kind == AgentKind.Cpu) return null;
            if (StrongFactory == null) throw new NotSupportedException("強い CPU はまだない: " + Name);
            return StrongFactory(this);
        }

        /// <summary>強い CPU を作る関数（強い CPU ができたらそこで入れる）</summary>
        public static Func<Entry, IController> StrongFactory;
    }
}
