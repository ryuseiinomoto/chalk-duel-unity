using System;

namespace ChalkDuel.Core
{
    /// <summary>つかみの構え（右側の2本指）が終わったときの答え</summary>
    public enum PinchResult
    {
        /// <summary>まだ何も終わっていない（構えの最中、または一度も構えていない）</summary>
        None,
        /// <summary>ちぢめて、つかみを出した</summary>
        Fired,
        /// <summary>時間内にちぢめずに指を離した → 取り消し</summary>
        Cancel,
        /// <summary>PinchTimeout 秒を過ぎてから指を離した（その間ちぢめても出さなかった）→ 取り消し</summary>
        TooSlow,
        /// <summary>2本目を置いたとき、2本の間が PinchMinStart より近かった → 構えにしない</summary>
        TooClose,
    }

    /// <summary>
    /// つかみの2本指の見分け（JS にない。つかみの仕様の 1）。右側の2本の指ぶん。
    /// 2本目の指が右側に置かれたら Begin、どちらかの指が動いたら Move、どちらかを離したら Up を呼ぶ。
    /// 2本の間の距離が、置いたときの距離より PinchShrink の割合だけちぢんだ瞬間に、つかみを出す（割合で見るので、手や画面の大きさで変わらない）。
    /// 2本目を置いてから PinchTimeout 秒を過ぎてからちぢめても出さない。
    /// 点は CSS ピクセル、時刻は秒（ThumbPad と同じ）。UnityEngine を使わないので EditMode のテストでそのまま試せる。
    /// </summary>
    public sealed class Pinch
    {
        /// <summary>秒と割合をくらべるときのゆとり（ThumbPad と同じ）。float の 0.6f・0.35f は少しずれているので、ちょうどの値で決まるように</summary>
        private const double Eps = 1e-6;

        public PadConfig Cfg;

        /// <summary>2本の指を置いている（Begin から Up まで。つかみを出したあとも、指を離すまで true）</summary>
        public bool Active { get; private set; }
        /// <summary>構えの最中（指を2本置いていて、まだつかみを出していない）。Core にわたす「構え」はこれ</summary>
        public bool Stance { get { return Active && !Fired; } }

        /// <summary>2本目を置いた時刻</summary>
        public double BeginT { get; private set; }
        /// <summary>最後に見た時刻</summary>
        public double LastT { get; private set; }
        /// <summary>2本目を置いたときの2本の間の距離（px）</summary>
        public float StartDist { get; private set; }
        /// <summary>いまの2本の間の距離（px）</summary>
        public float Dist { get; private set; }
        /// <summary>いちばんちぢんだときの「距離 ÷ はじめの距離」（1 = ちぢんでいない）。つかみを出したら、そこで止める</summary>
        public float MinRatio { get; private set; }
        /// <summary>いちばんちぢんだ割合（1 - MinRatio を 0〜1 におさめたもの）。0.35 なら 35% ちぢんだ</summary>
        public float MaxShrink { get { return Math.Max(0f, Math.Min(1f, 1f - MinRatio)); } }
        /// <summary>かかった時間（秒）。つかみを出したならそれまで、出さずに離したなら離すまで、構えの最中なら最後に見た時刻まで</summary>
        public float Elapsed { get; private set; }

        /// <summary>つかみを出した（Move が true を返した）</summary>
        public bool Fired { get; private set; }
        /// <summary>つかみを出さずに指を離した（Result が Cancel でも TooSlow でも true）</summary>
        public bool Cancelled { get; private set; }
        /// <summary>つかみを出さないまま PinchTimeout 秒を過ぎた（そのあとはちぢめても出さない。指を離すまで構えのまま）</summary>
        public bool TooSlow { get; private set; }
        /// <summary>PinchTimeout 秒を過ぎてから、分け目の割合までちぢめた（遅すぎて出なかった。ログ用）</summary>
        public bool LateShrink { get; private set; }
        /// <summary>最後に終わった構えの答え（Begin で None にもどる。TooClose は Begin が false を返したとき）</summary>
        public PinchResult Result { get; private set; }

        /// <summary>2本目を置いたが、近すぎて構えにしなかった回数（Reset で 0 にもどる）</summary>
        public int TooCloseCount { get; private set; }

        public Pinch(PadConfig cfg)
        {
            Cfg = cfg ?? new PadConfig();
            Clear();
        }

        /// <summary>
        /// 右側に2本目の指が置かれた。a・b は2本の指の点。構えに入ったら true。
        /// 2本の間が PinchMinStart より近い（ほとんどくっついている）ときは構えにしない：false を返し、Result = TooClose にして、TooCloseCount を1ふやす。
        /// このクラスは自分では置き直しを待たない（呼ぶ側が「その2本は、どちらかを離すまで何もしない」と決める想定）。
        /// 構えの最中にもう一度呼ぶと、はじめからやり直す。
        /// </summary>
        public bool Begin(double t, Vec2 a, Vec2 b)
        {
            Clear();
            float d = DistOf(a, b);
            BeginT = t;
            LastT = t;
            StartDist = d;
            Dist = d;
            if (d < Cfg.PinchMinStart)
            {
                Result = PinchResult.TooClose;
                TooCloseCount++;
                return false;
            }
            Active = true;
            return true;
        }

        /// <summary>
        /// 指が動いた（1本だけ動いたときも、2本のいまの点をわたす）。つかみを出す1回だけ true。
        /// 出す条件：距離 ≦ はじめの距離 ×（1 - PinchShrink）、かつ 2本目を置いてから PinchTimeout 秒以内。
        /// </summary>
        public bool Move(double t, Vec2 a, Vec2 b)
        {
            if (!Active || Fired) return false;
            if (t < LastT) t = LastT;
            LastT = t;
            float d = DistOf(a, b);
            Dist = d;
            double ratio = StartDist > 0f ? (double)d / StartDist : 1.0;
            if (ratio < MinRatio) MinRatio = (float)ratio;
            double el = t - BeginT;
            Elapsed = (float)el;
            bool shrunk = ratio <= 1.0 - Cfg.PinchShrink + Eps;
            if (el > Cfg.PinchTimeout + Eps)
            {
                TooSlow = true;
                if (shrunk) LateShrink = true;
                return false;
            }
            if (!shrunk) return false;
            Fired = true;
            Result = PinchResult.Fired;
            return true;
        }

        /// <summary>
        /// どちらかの指を離した。構えはここで終わる。答えを返す（構えていなければ None）。
        /// つかみを出していれば Fired。出していなければ、PinchTimeout 秒を過ぎていれば TooSlow、過ぎていなければ Cancel（どちらも取り消し）。
        /// </summary>
        public PinchResult Up(double t)
        {
            if (!Active) return PinchResult.None;
            Active = false;
            if (Fired) return Result;
            if (t < LastT) t = LastT;
            LastT = t;
            double el = t - BeginT;
            Elapsed = (float)el;
            if (el > Cfg.PinchTimeout + Eps) TooSlow = true;
            Cancelled = true;
            Result = TooSlow ? PinchResult.TooSlow : PinchResult.Cancel;
            return Result;
        }

        /// <summary>すべてはじめにもどす（メニューを開いたときなど。TooCloseCount も 0 にする）</summary>
        public void Reset()
        {
            Clear();
            TooCloseCount = 0;
        }

        private void Clear()
        {
            Active = false;
            BeginT = 0;
            LastT = 0;
            StartDist = 0f;
            Dist = 0f;
            MinRatio = 1f;
            Elapsed = 0f;
            Fired = false;
            Cancelled = false;
            TooSlow = false;
            LateShrink = false;
            Result = PinchResult.None;
        }

        /// <summary>2点の間の距離（double で計算する）</summary>
        public static float DistOf(Vec2 a, Vec2 b)
        {
            double dx = (double)a.x - b.x, dy = (double)a.y - b.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
