using System;

namespace ChalkDuel.Core
{
    /// <summary>技パッドの向き（動かした向きを3つに丸めたもの）</summary>
    public enum PadDir
    {
        None,
        /// <summary>横（左右どちらでも）</summary>
        Side,
        Up,
        Down,
    }

    /// <summary>技パッドの指のいまの段階</summary>
    public enum PadPhase
    {
        /// <summary>指がない</summary>
        Idle,
        /// <summary>置いた。まだ決まっていない（タップ・なでる・はじく・長押しのどれか）</summary>
        Pending,
        /// <summary>はじいた。離すまでスマッシュをためる</summary>
        Smash,
        /// <summary>動かさずに長押し。気をためている</summary>
        Hold,
        /// <summary>長押しのあと線を描いている</summary>
        Draw,
    }

    /// <summary>技パッドの指のできごと（ThumbPad の Down・Move・Tick・Up が返す）</summary>
    public enum PadEvent
    {
        None,
        /// <summary>タップで離した → 弱攻撃</summary>
        Jab,
        /// <summary>なでて離した → 強攻撃（Dir）</summary>
        Tilt,
        /// <summary>はじいた → スマッシュ（Dir）。ここから離すまでため</summary>
        SmashStart,
        /// <summary>スマッシュの指を離した → 出す</summary>
        SmashRelease,
        /// <summary>はじいたあと、はじめの位置の近くに戻して離した → 取り消し（CancelDist が 0 より大きいときだけ。はじめの値は 15px（PadConfig.CANCEL_DIST）なので起きる。「調整」で 0 にすると起きない）</summary>
        SmashCancel,
        /// <summary>長押しになった → 気をためはじめる</summary>
        HoldStart,
        /// <summary>長押しのあと動かした → 描きはじめる（ためはやめる）</summary>
        DrawStart,
        /// <summary>長押しのまま離した（ためをやめる）</summary>
        HoldEnd,
        /// <summary>描いていた指を離した → 線を見分ける</summary>
        DrawEnd,
        /// <summary>タップより長く、長押しより短く、動かさずに離した → 何もしない</summary>
        Miss,
    }

    /// <summary>
    /// 右親指の技パッドの見分け（JS にない。docs/thumb-pad-design.md）。指1本ぶん。
    /// 点は CSS ピクセル（左上が原点、下が +y）、時刻は秒。UnityEngine を使わないので EditMode のテストでそのまま試せる。
    /// 押す強さは使わない（iPhone 11 では測れない）。速さ・長さ・時間・止めた時間で決める。
    /// </summary>
    public sealed class ThumbPad
    {
        private const int Ring = 32;
        /// <summary>これより遅いと「止めている」（px/秒。止めた時間を数えるため。ログ用）</summary>
        public const float STILL_SPEED = 60f;
        /// <summary>点と点の間がこれより長ければ、その間は指が止まっていた（秒）</summary>
        public const double STILL_GAP = 0.05;

        public PadConfig Cfg;

        public PadPhase Phase { get; private set; }
        /// <summary>決まった向き（なでる・はじく）</summary>
        public PadDir Dir { get; private set; }
        /// <summary>置いた点と時刻</summary>
        public Vec2 Start { get; private set; }
        public double T0 { get; private set; }
        /// <summary>いまの点と時刻</summary>
        public Vec2 Last { get; private set; }
        public double LastT { get; private set; }
        /// <summary>置いた点からいちばん遠くへ行った距離と、そのときのずれ</summary>
        public float MaxDist { get; private set; }
        public Vec2 MaxDisp { get; private set; }
        /// <summary>通った道のりの長さ</summary>
        public float PathLen { get; private set; }
        /// <summary>いちばん速かった速さ（px/秒）</summary>
        public float PeakSpeed { get; private set; }
        /// <summary>はじいたと決めたとき（Smash）の速さ。決まっていなければ 0</summary>
        public float DecideSpeed { get; private set; }
        /// <summary>はじいた・長押しになった時刻（なければ -1）</summary>
        public double PhaseT { get; private set; }
        /// <summary>はじいたあと・長押しになったあと、止めていた時間の合計（秒）</summary>
        public float StillSec { get; private set; }
        /// <summary>長押しになったときの点（描きはじめの判定に使う）</summary>
        public Vec2 HoldPos { get; private set; }
        /// <summary>
        /// この指は連打中に置いた（前のタップを離してから Cfg.MashWindow 秒の間、または弱のコンボが続いている間）。
        /// 連打中の指は長押しにしない。動かさずに離したら、押していた長さに関係なくタップ。なでる・はじくは見分ける。
        /// 置いたときに決め、離すまで変えない（連打の時間が切れても長押しにならない）
        /// </summary>
        public bool Mash { get; private set; }
        /// <summary>
        /// この指は長押し（気ため・描く）にしない（ボタン操作の「攻撃」ボタンの指。ためと描くは別のボタン・場所でする）。
        /// 動かさずに離したら、押していた長さに関係なくタップ。なでる・はじくは見分ける
        /// </summary>
        public bool NoHold { get; private set; }
        /// <summary>最後にタップ（Jab）で離した時刻</summary>
        private double lastJabT = double.NegativeInfinity;
        /// <summary>秒をくらべるときのゆとり。float の 0.3f は 0.3 より少し大きいので、ちょうど 0.3 秒で長押しになるように</summary>
        private const double Eps = 1e-6;

        private readonly double[] rt = new double[Ring];
        private readonly float[] rx = new float[Ring], ry = new float[Ring];
        private int rn, rh;

        public ThumbPad(PadConfig cfg)
        {
            Cfg = cfg ?? new PadConfig();
        }

        public bool Active { get { return Phase != PadPhase.Idle; } }

        /// <summary>指を置いた。comboActive = 弱のコンボが続いている（Core の Fighter.ComboT）</summary>
        public PadEvent Down(double t, Vec2 p, bool comboActive = false, bool noHold = false)
        {
            Mash = comboActive || t - lastJabT <= Cfg.MashWindow;
            NoHold = noHold;
            MashHold = false;
            EndDist = 0f;
            Phase = PadPhase.Pending;
            Dir = PadDir.None;
            Start = p;
            Last = p;
            T0 = t;
            LastT = t;
            MaxDist = 0f;
            MaxDisp = new Vec2(0f, 0f);
            PathLen = 0f;
            PeakSpeed = 0f;
            DecideSpeed = 0f;
            PhaseT = -1;
            StillSec = 0f;
            HoldPos = p;
            rn = 0;
            rh = 0;
            Push(t, p);
            return PadEvent.None;
        }

        /// <summary>指が動いた（動いていなくても呼んでよい。時間だけで長押しになる）</summary>
        public PadEvent Move(double t, Vec2 p)
        {
            if (Phase == PadPhase.Idle) return PadEvent.None;
            if (t < LastT) t = LastT;
            float dx = p.x - Last.x, dy = p.y - Last.y;
            float step = (float)Math.Sqrt(dx * dx + dy * dy);
            double sdt = t - LastT;
            PathLen += step;
            if ((Phase == PadPhase.Smash || Phase == PadPhase.Hold) && sdt > 0)
            {
                // 止めていた時間。はじいた・長押しになったあとの分だけ数える。
                // 止まった指は点が来ない（iPhone も）ので、点と点の間が STILL_GAP より長ければ、その間は止まっていたとみなす
                double inPhase = Math.Min(sdt, t - PhaseT);
                if (inPhase > 0)
                {
                    if (step / sdt < STILL_SPEED) StillSec += (float)inPhase;
                    else if (sdt > STILL_GAP) StillSec += (float)Math.Min(inPhase, sdt - STILL_GAP);
                }
            }
            Last = p;
            LastT = t;
            Push(t, p);
            float ox = p.x - Start.x, oy = p.y - Start.y;
            float d = (float)Math.Sqrt(ox * ox + oy * oy);
            if (d > MaxDist)
            {
                MaxDist = d;
                MaxDisp = new Vec2(ox, oy);
            }
            float v = Speed(t);
            if (v > PeakSpeed) PeakSpeed = v;

            if (Phase == PadPhase.Pending)
            {
                if (MaxDist >= Cfg.TapDist && v >= Cfg.FlickSpeed)
                {
                    Phase = PadPhase.Smash;
                    Dir = DirOf(ox, oy);
                    DecideSpeed = v;
                    PhaseT = t;
                    return PadEvent.SmashStart;
                }
                return Tick(t);
            }
            if (Phase == PadPhase.Hold)
            {
                float hx = p.x - HoldPos.x, hy = p.y - HoldPos.y;
                if (Math.Sqrt(hx * hx + hy * hy) >= Cfg.DrawStart)
                {
                    Phase = PadPhase.Draw;
                    return PadEvent.DrawStart;
                }
            }
            return PadEvent.None;
        }

        /// <summary>この指で長押しになる秒。連打中に置いた指は MashTapMax（それまではタップ）、ほかは HoldTime</summary>
        private float HoldAfter { get { return Mash ? Math.Max(Cfg.HoldTime, Cfg.MashTapMax) : Cfg.HoldTime; } }

        /// <summary>
        /// 時間が進んだ（指が動いていないコマでも毎コマ呼ぶ）。動かさずに HoldTime たったら長押し。
        /// 連打中に置いた指は MashTapMax たったら長押し（設計の直し 2026-12-03。前は連打中はずっとタップだった）
        /// </summary>
        public PadEvent Tick(double t)
        {
            if (Phase != PadPhase.Pending || NoHold) return PadEvent.None;
            if (t - T0 + Eps >= HoldAfter && MaxDist < Cfg.TapDist)
            {
                Phase = PadPhase.Hold;
                PhaseT = t;
                HoldPos = Last;
                MashHold = Mash;
                return PadEvent.HoldStart;
            }
            return PadEvent.None;
        }

        /// <summary>連打中に置いた指が、MashTapMax をこえて長押しになった（ログ用）</summary>
        public bool MashHold { get; private set; }
        /// <summary>離した点が、置いた点からどれだけ離れていたか（px。取り消しが意図せず出ていないかを見るためのログ用）</summary>
        public float EndDist { get; private set; }

        /// <summary>指を離した。p は離した点（Move をすませてから見分ける）</summary>
        public PadEvent Up(double t, Vec2 p)
        {
            if (Phase == PadPhase.Idle) return PadEvent.None;
            PadEvent first = Move(t, p);
            if (t < LastT) t = LastT;
            {
                float ex = p.x - Start.x, ey = p.y - Start.y;
                EndDist = (float)Math.Sqrt(ex * ex + ey * ey);
            }
            PadEvent r;
            switch (Phase)
            {
                case PadPhase.Pending:
                    if (MaxDist < Cfg.TapDist)
                    {
                        // 連打中は MashTapMax までならタップ（少し長く押してもタップ）
                        if (NoHold || (Mash ? t - T0 + Eps < HoldAfter : t - T0 + Eps < Cfg.TapTime)) r = PadEvent.Jab; // 攻撃ボタン（NoHold）は長さに関係なくタップ
                        else if (t - T0 + Eps >= HoldAfter)
                        {
                            r = PadEvent.HoldEnd; // Tick を待たずに離した長押し
                            MashHold = Mash;
                        }
                        else r = PadEvent.Miss;
                    }
                    else
                    {
                        Dir = DirOf(MaxDisp.x, MaxDisp.y);
                        r = PadEvent.Tilt;
                    }
                    break;
                case PadPhase.Smash:
                {
                    // 引っ張って離すだけで出す。指を元のところへ戻す必要はない。
                    // はじめの値は CancelDist = 15px（PadConfig.CANCEL_DIST）。置いたところから 15px より近くで離すと取り消し。
                    // 「調整」で 0 にすると取り消しはない（離すとき親指が戻り気味になっても不発にしない）
                    float ox = p.x - Start.x, oy = p.y - Start.y;
                    bool back = Cfg.CancelDist > 0f && Math.Sqrt(ox * ox + oy * oy) < Cfg.CancelDist && MaxDist >= Cfg.CancelDist * Cfg.CancelArm;
                    r = back ? PadEvent.SmashCancel : PadEvent.SmashRelease;
                    break;
                }
                case PadPhase.Hold:
                    r = PadEvent.HoldEnd;
                    break;
                default:
                    r = PadEvent.DrawEnd;
                    break;
            }
            // 離す点ではじいた（置いてすぐ払って離した）ときは、SmashStart と SmashRelease が同時に起きる。LastUpStarted で分かる
            UpStartedSmash = first == PadEvent.SmashStart;
            UpStartedDraw = first == PadEvent.DrawStart;
            if (r == PadEvent.Jab) lastJabT = t;
            Phase = PadPhase.Idle;
            return r;
        }

        /// <summary>直前の Up の中で、はじいた（SmashStart）と決まったか</summary>
        public bool UpStartedSmash { get; private set; }
        /// <summary>直前の Up の中で、描きはじめた（DrawStart）か</summary>
        public bool UpStartedDraw { get; private set; }

        /// <summary>指を捨てる（メニューを開いたときなど）</summary>
        public void Cancel()
        {
            Phase = PadPhase.Idle;
        }

        /// <summary>
        /// つかみの構え（右側に2本目の指）に入ったので、いまの指を捨てる。技も線も出さない。
        /// 捨てる前の段階を返す（Pending・Smash・Hold・Draw。指がなければ Idle）。
        /// 呼ぶ側はこれを見て、スマッシュのため・気ため・描きかけを止める（ThumbPad 自身はため・描く線を持たない）。
        /// このあとこの指の Move・Tick・Up は何も返さない。次の Down からはふつうに見分ける。
        /// 連打（Mash と、前のタップの時刻）はそのまま残す（いまの指だけを捨てる）。
        /// </summary>
        public PadPhase Abort()
        {
            PadPhase was = Phase;
            Phase = PadPhase.Idle;
            UpStartedSmash = false;
            UpStartedDraw = false;
            return was;
        }

        /// <summary>ずれを3つの向きに丸める（横の大きさ ≧ 縦の大きさなら横。上は画面の上＝ -y）</summary>
        public static PadDir DirOf(float dx, float dy)
        {
            if (dx == 0f && dy == 0f) return PadDir.None;
            if (Math.Abs(dx) >= Math.Abs(dy)) return PadDir.Side;
            return dy < 0f ? PadDir.Up : PadDir.Down;
        }

        /// <summary>向きと強さ（はじいたか）から技</summary>
        public static GroundMove MoveOf(PadDir dir, bool smash)
        {
            switch (dir)
            {
                case PadDir.Up: return smash ? GroundMove.SmashUp : GroundMove.TiltUp;
                case PadDir.Down: return smash ? GroundMove.SmashDown : GroundMove.TiltDown;
                default: return smash ? GroundMove.SmashSide : GroundMove.TiltSide;
            }
        }

        /// <summary>いまの速さ：いまの点と、FlickWindow 秒前の点（なければ置いた点）の距離 ÷ 時間</summary>
        public float Speed(double t)
        {
            if (rn == 0) return 0f;
            int newest = (rh - 1 + Ring) % Ring;
            int pick = -1;
            for (int k = 0; k < rn; k++)
            {
                int i = (newest - k + Ring) % Ring;
                if (t - rt[i] >= Cfg.FlickWindow)
                {
                    pick = i;
                    break;
                }
            }
            double bt;
            float bx, by;
            if (pick >= 0)
            {
                bt = rt[pick];
                bx = rx[pick];
                by = ry[pick];
            }
            else
            {
                bt = T0;
                bx = Start.x;
                by = Start.y;
            }
            double dt = t - bt;
            if (dt < 1e-3) return 0f;
            float dx = Last.x - bx, dy = Last.y - by;
            return (float)(Math.Sqrt(dx * dx + dy * dy) / dt);
        }

        private void Push(double t, Vec2 p)
        {
            rt[rh] = t;
            rx[rh] = p.x;
            ry[rh] = p.y;
            rh = (rh + 1) % Ring;
            if (rn < Ring) rn++;
        }
    }

    /// <summary>
    /// 左のスティックを「はじく」（短い時間で大きく倒す）とダッシュ（JS にない）。
    /// 輪の StickRearmFrac より内にいた最後の時刻から、StickFlickTime 秒以内に StickFlickFrac まで倒したら1回。
    /// 一度はじいたら、内に戻すまでは次をはじけない。
    /// </summary>
    public sealed class StickFlick
    {
        public PadConfig Cfg;
        private bool armed = true;
        private double innerT;

        public StickFlick(PadConfig cfg)
        {
            Cfg = cfg ?? new PadConfig();
        }

        /// <summary>スティックの指を置いた</summary>
        public void Reset(double t)
        {
            armed = true;
            innerT = t;
        }

        /// <summary>いまの倒し具合（0〜、輪の半径で 1）。はじいた回だけ true</summary>
        public bool Update(double t, float frac)
        {
            if (frac <= Cfg.StickRearmFrac)
            {
                armed = true;
                innerT = t;
                return false;
            }
            if (armed && frac >= Cfg.StickFlickFrac)
            {
                armed = false;
                return t - innerT <= Cfg.StickFlickTime;
            }
            return false;
        }
    }
}
