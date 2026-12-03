using System.Collections.Generic;
using ChalkDuel.Core;

namespace ChalkDuel.Lab
{
    /// <summary>技 1 つぶんの数（1 試合の 1 人ぶん。あとで足し合わせる）</summary>
    public sealed class MoveStat
    {
        /// <summary>出した回数</summary>
        public int Uses;
        /// <summary>当たった回数（ダメージが入った）</summary>
        public int Hits;
        /// <summary>止められた回数（ダッシュ・無敵・シールド・アーマー）</summary>
        public int Blocked;
        /// <summary>与えたダメージの合計</summary>
        public float Damage;
        /// <summary>外した回数（近い技・つかみだけ数える。弾は「—」）</summary>
        public int Whiffs;
        /// <summary>外したあと MatchObserver.PUNISH_STEPS 回のうちに攻撃をもらった回数</summary>
        public int Punished;
        /// <summary>外した数を数える技か（近い技・つかみ）</summary>
        public bool Melee;

        public void Add(MoveStat o)
        {
            Uses += o.Uses;
            Hits += o.Hits;
            Blocked += o.Blocked;
            Damage += o.Damage;
            Whiffs += o.Whiffs;
            Punished += o.Punished;
            Melee |= o.Melee;
        }
    }

    /// <summary>1 人ぶんの数（技ごと・守りごと）</summary>
    public sealed class SideStats
    {
        public readonly SortedDictionary<string, MoveStat> Moves = new SortedDictionary<string, MoveStat>(System.StringComparer.Ordinal);
        /// <summary>
        /// 止めた回数（守った側に数える）。キーは「ダッシュ」「無敵」「シールド」「アーマー」「はね返し」。
        /// 知らない守りの種類（BlockReason が増えたとき）は、その名前のまま数える（列は増やさず、defense.csv の行が増える）
        /// </summary>
        public readonly SortedDictionary<string, int> Defense = new SortedDictionary<string, int>(System.StringComparer.Ordinal);
        public float DamageDealt;

        public MoveStat Move(string key, bool melee)
        {
            MoveStat s;
            if (!Moves.TryGetValue(key, out s))
            {
                s = new MoveStat();
                Moves[key] = s;
            }
            if (melee) s.Melee = true;
            return s;
        }

        public void AddDefense(string key, int n)
        {
            int v;
            Defense.TryGetValue(key, out v);
            Defense[key] = v + n;
        }

        public void Add(SideStats o)
        {
            foreach (KeyValuePair<string, MoveStat> kv in o.Moves) Move(kv.Key, kv.Value.Melee).Add(kv.Value);
            foreach (KeyValuePair<string, int> kv in o.Defense) AddDefense(kv.Key, kv.Value);
            DamageDealt += o.DamageDealt;
        }
    }

    /// <summary>1 本ぶん</summary>
    public struct RoundInfo
    {
        /// <summary>取った側（0 = A、1 = B）</summary>
        public int Winner;
        /// <summary>「ラウンド N」の表示が終わってから KO までの秒</summary>
        public float Seconds;
        /// <summary>取った側の残り体力の割合（0〜1）</summary>
        public float WinnerHp;
    }

    /// <summary>1 試合の結果。A・B は組み合わせの左・右（立ち位置ではない）</summary>
    public sealed class MatchResult
    {
        public int Index;
        public string Matchup;
        public string A, B;
        public uint Seed;
        /// <summary>A が自分の側（fighters[0]）に立ったか</summary>
        public bool AOnLeft;
        /// <summary>0 = A の勝ち、1 = B の勝ち、-1 = 時間切れ（引き分け）</summary>
        public int Winner;
        public int ScoreA, ScoreB;
        public long Steps;
        public readonly List<RoundInfo> Rounds = new List<RoundInfo>();
        /// <summary>[0] = A、[1] = B</summary>
        public readonly SideStats[] Sides = { new SideStats(), new SideStats() };
        /// <summary>この試合にかかった本当の時間（ミリ秒）</summary>
        public double WallMs;
    }

    /// <summary>
    /// 1 回の Step のあとに Sim.Events を読んで、技ごと・守りごとの数を数える。
    /// 数え方（仮。docs/cpu-lab-design.md の 3.2）：
    ///  - 近い技（斬り・はたき・強・スマッシュ・ダッシュ攻撃）は、出した回と同じ回の Hit / Blocked で当たり・止められたを決める（当たりは出した瞬間に決まる）
    ///  - 弾（空中弾・矢・チョーク砲）といなずまは、出した数と、あとで入った Hit の数を数える（外したあとの反撃は数えない）
    ///  - シールドではね返した弾は、はね返した側の「はね返し弾」の行に数える（出した = はね返した回数）。
    ///    Hit の知らせには弾の番号がないので、前の回にあって今の回に消えた弾（End = Hit）の持ち主・はじめに撃った人で見分ける
    ///  - つかみは GrabHit / GrabMiss
    ///  - 外したあと PUNISH_STEPS 回（0.6 秒）のうちに攻撃をもらったら「反撃をもらった」
    /// </summary>
    public sealed class MatchObserver
    {
        /// <summary>外したあと、反撃とみなす回数（仮：0.6 秒）</summary>
        public const int PUNISH_STEPS = 36;

        private readonly MatchResult r;
        /// <summary>立ち位置（fighters の番号）→ A(0) / B(1)</summary>
        private readonly int[] entityOf = new int[2];
        private readonly string[] lastMelee = new string[2];
        private readonly ThrowDir[] lastThrow = new ThrowDir[2];
        private readonly List<KeyValuePair<long, MoveStat>>[] whiffs = { new List<KeyValuePair<long, MoveStat>>(), new List<KeyValuePair<long, MoveStat>>() };
        private long roundStartStep;
        // この回に出した近い技（当たったかを同じ回で決める）
        private readonly MoveStat[] usedNow = new MoveStat[2];
        private readonly bool[] landedNow = new bool[2];
        // 弾の見分け（はね返した弾か）。前の回のあとに残っていた弾と、この回に消えた弾
        private readonly List<Bullet> seen = new List<Bullet>();
        private readonly List<Bullet> gone = new List<Bullet>();
        public const string REFLECTED = "はね返し弾";

        public MatchObserver(MatchResult result)
        {
            r = result;
            entityOf[0] = result.AOnLeft ? 0 : 1;
            entityOf[1] = result.AOnLeft ? 1 : 0;
        }

        private SideStats Of(int fighter) { return r.Sides[entityOf[fighter]]; }

        public void OnStep(Sim sim)
        {
            long step = sim.StepCount;
            usedNow[0] = usedNow[1] = null;
            landedNow[0] = landedNow[1] = false;
            gone.Clear();
            for (int i = 0; i < seen.Count; i++) if (!sim.Bullets.Contains(seen[i])) gone.Add(seen[i]);
            List<SimEvent> ev = sim.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                SimEvent e = ev[i];
                switch (e.Type)
                {
                    case SimEventType.RoundStart:
                        roundStartStep = step;
                        whiffs[0].Clear();
                        whiffs[1].Clear();
                        break;
                    case SimEventType.Swing:
                        UseMelee(e.Who, e.Kind == HitKind.Bash ? "はたき" : "斬り" + ((int)e.Value + 1));
                        break;
                    case SimEventType.GroundMove:
                        UseMelee(e.Who, MoveName(e.Move));
                        break;
                    case SimEventType.Shot:
                        Of(e.Who).Move(ShotName(e.Kind), false).Uses++;
                        break;
                    case SimEventType.Cast:
                        if (e.Skill == GestureType.Zigzag) Of(e.Who).Move("いなずま", false).Uses++;
                        else if (e.Skill == GestureType.Circle) Of(e.Who).Move("シールド", false).Uses++;
                        break; // チョーク砲は Shot で数える
                    case SimEventType.BigJump:
                        Of(e.Who).Move("大ジャンプ着地", false).Uses++;
                        break;
                    case SimEventType.GrabHit:
                        {
                            MoveStat s = Of(e.Who).Move("つかみ", true);
                            s.Uses++;
                            s.Hits++;
                            break;
                        }
                    case SimEventType.GrabMiss:
                        {
                            MoveStat s = Of(e.Who).Move("つかみ", true);
                            s.Uses++;
                            if (e.Reason == BlockReason.Dash || e.Reason == BlockReason.Invincible) s.Blocked++;
                            Whiff(e.Who, s, step);
                            break;
                        }
                    case SimEventType.GrabAttack:
                        Of(e.Who).Move("つかみ攻撃", false).Uses++;
                        break;
                    case SimEventType.Throw:
                        lastThrow[e.Who] = e.Throw;
                        Of(e.Who).Move(ThrowName(e.Throw), false).Uses++;
                        break;
                    case SimEventType.Hit:
                        OnHit(e, step, sim);
                        break;
                    case SimEventType.Blocked:
                        OnBlocked(e, sim);
                        break;
                    case SimEventType.Reflect:
                        Of(e.Who).AddDefense("はね返し", 1);
                        Of(e.Who).Move(REFLECTED, false).Uses++;
                        break;
                    case SimEventType.Ko:
                        {
                            int w = 1 - e.Who;
                            Fighter wf = sim.Fighters[w];
                            RoundInfo ri = new RoundInfo();
                            ri.Winner = entityOf[w];
                            ri.Seconds = (step - roundStartStep) * Rules.STEP_DT - Rules.ROUND_INTRO_TIME;
                            ri.WinnerHp = wf.MaxHp > 0f ? wf.Hp / wf.MaxHp : 0f;
                            r.Rounds.Add(ri);
                            break;
                        }
                }
            }
            // 同じ回に当たりも止められもしなかった近い技は「外した」
            for (int f = 0; f < 2; f++)
            {
                if (usedNow[f] != null && !landedNow[f]) Whiff(f, usedNow[f], step);
            }
            seen.Clear();
            seen.AddRange(sim.Bullets);
            // 古い「外した」を捨てる
            for (int f = 0; f < 2; f++)
            {
                List<KeyValuePair<long, MoveStat>> w = whiffs[f];
                while (w.Count > 0 && step - w[0].Key > PUNISH_STEPS) w.RemoveAt(0);
            }
        }

        private void UseMelee(int who, string key)
        {
            MoveStat s = Of(who).Move(key, true);
            s.Uses++;
            lastMelee[who] = key;
            usedNow[who] = s;
        }

        private void Whiff(int who, MoveStat s, long step)
        {
            s.Whiffs++;
            whiffs[who].Add(new KeyValuePair<long, MoveStat>(step, s));
        }

        private static bool IsShot(HitKind k)
        {
            return k == HitKind.Air || k == HitKind.Arrow || k == HitKind.Line;
        }

        /// <summary>この回に当たって消えた弾のうち、はね返した弾だったか（見つけた弾は 1 回だけ使う）</summary>
        private bool HitByReflected(int src, HitKind k)
        {
            for (int i = 0; i < gone.Count; i++)
            {
                Bullet b = gone[i];
                if (b.End == BulletEnd.Hit && b.Owner == src && b.Kind == k)
                {
                    gone.RemoveAt(i);
                    return b.Src != b.Owner;
                }
            }
            return false; // 出したその回に当たった弾（はね返しではない）
        }

        /// <summary>止められた弾（まだ飛んでいる）が、はね返した弾か。相手にいちばん近い、その持ち主・その種類の弾で見る</summary>
        private static bool BlockedReflected(Sim sim, int src, HitKind k, Vec3 at)
        {
            Bullet best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < sim.Bullets.Count; i++)
            {
                Bullet b = sim.Bullets[i];
                if (b.Owner != src || b.Kind != k) continue;
                float d = Vec3.Distance(b.Pos, at);
                if (d < bd)
                {
                    bd = d;
                    best = b;
                }
            }
            return best != null && best.Src != best.Owner;
        }

        private void OnHit(SimEvent e, long step, Sim sim)
        {
            int src = e.Other;
            int tgt = e.Who;
            // 攻撃をもらった：外したばかりの技に「反撃をもらった」を付ける
            List<KeyValuePair<long, MoveStat>> w = whiffs[tgt];
            for (int i = 0; i < w.Count; i++) w[i].Value.Punished++;
            w.Clear();
            if (src < 0) return;
            string key = IsShot(e.Kind) && HitByReflected(src, e.Kind) ? REFLECTED : KeyOfHit(src, e.Kind);
            MoveStat s = Of(src).Move(key, IsMelee(e.Kind));
            s.Hits++;
            s.Damage += e.Value;
            Of(src).DamageDealt += e.Value;
            if (IsMelee(e.Kind)) landedNow[src] = true;
        }

        private void OnBlocked(SimEvent e, Sim sim)
        {
            string why = e.Reason == BlockReason.Dash ? "ダッシュ" : e.Reason == BlockReason.Invincible ? "無敵"
                : e.Reason == BlockReason.Shield ? "シールド" : e.Reason == BlockReason.Armor ? "アーマー" : e.Reason.ToString();
            Of(e.Who).AddDefense(why, 1);
            int src = e.Other;
            if (src < 0) return;
            string key = IsShot(e.Kind) && BlockedReflected(sim, src, e.Kind, e.Pos) ? REFLECTED : KeyOfHit(src, e.Kind);
            Of(src).Move(key, IsMelee(e.Kind)).Blocked++;
            if (IsMelee(e.Kind)) landedNow[src] = true; // 止められたのは「外した」とは別に数える（反撃は数えない）
        }

        private string KeyOfHit(int src, HitKind k)
        {
            switch (k)
            {
                case HitKind.Slash:
                case HitKind.Bash:
                case HitKind.Tilt:
                case HitKind.Smash:
                case HitKind.DashAttack:
                    return lastMelee[src] ?? k.ToString();
                case HitKind.Air:
                case HitKind.Arrow:
                case HitKind.Line:
                    return ShotName(k);
                case HitKind.Zigzag: return "いなずま";
                case HitKind.Land: return "大ジャンプ着地";
                case HitKind.GrabAttack: return "つかみ攻撃";
                case HitKind.Throw: return ThrowName(lastThrow[src]);
            }
            return k.ToString();
        }

        private static bool IsMelee(HitKind k)
        {
            return k == HitKind.Slash || k == HitKind.Bash || k == HitKind.Tilt || k == HitKind.Smash || k == HitKind.DashAttack;
        }

        public static string ShotName(HitKind k)
        {
            return k == HitKind.Air ? "空中弾" : k == HitKind.Arrow ? "矢" : k == HitKind.Line ? "チョーク砲" : k.ToString();
        }

        public static string MoveName(GroundMove m)
        {
            switch (m)
            {
                case GroundMove.TiltSide: return "横強";
                case GroundMove.TiltUp: return "上強";
                case GroundMove.TiltDown: return "下強";
                case GroundMove.SmashSide: return "横スマッシュ";
                case GroundMove.SmashUp: return "上スマッシュ";
                case GroundMove.SmashDown: return "下スマッシュ";
                case GroundMove.DashAttack: return "ダッシュ攻撃";
            }
            return m.ToString();
        }

        public static string ThrowName(ThrowDir d)
        {
            switch (d)
            {
                case ThrowDir.Forward: return "前投げ";
                case ThrowDir.Back: return "後ろ投げ";
                case ThrowDir.Left: return "左投げ";
                case ThrowDir.Right: return "右投げ";
            }
            return "投げ";
        }
    }
}
