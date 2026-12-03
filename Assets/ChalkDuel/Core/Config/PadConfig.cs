using System;

namespace ChalkDuel.Core
{
    /// <summary>
    /// 技パッド（右親指）とスティックのはじきの分け目の数字（JS にない。docs/thumb-pad-design.md の表）。
    /// 長さは CSS ピクセル（TouchLayout.CssPx でそろえた値。iPhone ではおよそ 1 ポイント）、時間は秒。
    /// 数字は仮。メニューの「調整」で変えられる（Game の PadSettings が端末に覚えさせる）。
    /// </summary>
    public sealed class PadConfig
    {
        // ---- はじめの値 ----
        public const float FLICK_SPEED = 1400f; // 2026-12-03 に 650 から（iPhone のログで、ゆっくりなでた指もスマッシュになっていたため。docs/thumb-pad-design.md）
        public const float TAP_DIST = 14f;
        public const float TAP_TIME = 0.30f;
        public const float HOLD_TIME = 0.30f;
        public const float CANCEL_DIST = 15f; // 2026-12-03 に 30 から（ためている間の親指の戻り 18・24pt で取り消しが出ていたため）
        public const float DRAW_START = 18f;
        public const float FLICK_WINDOW = 0.05f;
        public const float CANCEL_ARM = 1.5f;
        // スティックのはじき：iPhone で「ダッシュがしづらい」(2026-12-03) ので、浅く・ゆっくりでも出るようにした（前は 0.85・0.12 秒・0.35）
        public const float STICK_FLICK_FRAC = 0.75f;
        public const float STICK_FLICK_TIME = 0.18f;
        public const float STICK_REARM_FRAC = 0.45f;
        public const float STAGE1_TIME = 0.2f;
        public const float STAGE2_TIME = 0.5f;
        public const float STAGE_FULL_TIME = 1.0f;
        public const float MASH_WINDOW = 0.35f;
        /// <summary>
        /// 連打中（Mash）に置いた指は、この秒までに離せばタップ。こえて動かさずに置いていたら、その時から長押し（気ため）にする
        /// （設計の直し 2026-12-03。連打のあとの長押しがずっとタップになっていたため。仮）
        /// </summary>
        public const float MASH_TAP_MAX = 0.45f;
        public const float PINCH_SHRINK = 0.35f;
        public const float PINCH_TIMEOUT = 0.6f;
        public const float PINCH_MIN_START = 40f;

        /// <summary>これより速く動かすと「はじく」（スマッシュ）（px/秒）</summary>
        public float FlickSpeed = FLICK_SPEED;
        /// <summary>動いた最大がこれより小さいとタップ・長押し（px）</summary>
        public float TapDist = TAP_DIST;
        /// <summary>これより早く離すとタップ（秒）</summary>
        public float TapTime = TAP_TIME;
        /// <summary>動かさずにこれだけ置くと長押し（秒）</summary>
        public float HoldTime = HOLD_TIME;
        /// <summary>はじいたあと、置いたところからこれより近くで離すと取り消し（px）。はじめの値は CANCEL_DIST（15px）。0 にすると取り消しはなく、どこで離してもスマッシュが出る</summary>
        public float CancelDist = CANCEL_DIST;
        /// <summary>長押しのあと、これだけ動いたら描きはじめる（px）</summary>
        public float DrawStart = DRAW_START;
        /// <summary>速さをはかる時間のはば（秒）。いまの点と、これだけ前の点の距離 ÷ 時間</summary>
        public float FlickWindow = FLICK_WINDOW;
        /// <summary>取り消しになるには、一度 CancelDist × これ より遠くへ行っている（はじいてすぐ離しただけで取り消しにならないように）</summary>
        public float CancelArm = CANCEL_ARM;
        /// <summary>スティックをはじく：輪の半径のこの割合まで</summary>
        public float StickFlickFrac = STICK_FLICK_FRAC;
        /// <summary>スティックをはじく：この秒より早く倒す</summary>
        public float StickFlickTime = STICK_FLICK_TIME;
        /// <summary>スティックをこの割合より内に戻すと、またはじける</summary>
        public float StickRearmFrac = STICK_REARM_FRAC;
        /// <summary>ための1段目・2段目・満タンになる秒（スマッシュははじいたときから、長押しの気ためは指を置いたときから）</summary>
        public float Stage1Time = STAGE1_TIME;
        public float Stage2Time = STAGE2_TIME;
        public float StageFullTime = STAGE_FULL_TIME;
        /// <summary>連打中とみなす秒：前のタップを離してからこの間に置いた指は、長押しにしない</summary>
        public float MashWindow = MASH_WINDOW;
        /// <summary>連打中に置いた指の、長押しになる秒（MASH_TAP_MAX）</summary>
        public float MashTapMax = MASH_TAP_MAX;
        /// <summary>つかみ：右側の2本指の間が、置いたときよりこの割合だけちぢんだら、つかむ（0.35 = 35%。仮）</summary>
        public float PinchShrink = PINCH_SHRINK;
        /// <summary>つかみ：2本目を置いてからこの秒を過ぎてちぢめても、つかまない（秒。仮）</summary>
        public float PinchTimeout = PINCH_TIMEOUT;
        /// <summary>つかみ：2本目を置いたとき、2本の間がこれより近ければ構えにしない（px。指がほとんどくっついている。仮）</summary>
        public float PinchMinStart = PINCH_MIN_START;

        /// <summary>ためた秒 → 段（0〜3）。段の時間が前後していても、段は時間とともに下がらない</summary>
        public int StageOf(double sec)
        {
            float s1 = Stage1Time, s2 = Math.Max(s1, Stage2Time), s3 = Math.Max(s2, StageFullTime);
            sec += 1e-6; // float の 0.2f は 0.2 より少し大きい。ちょうどの秒で段が上がるように
            if (sec >= s3) return 3;
            if (sec >= s2) return 2;
            if (sec >= s1) return 1;
            return 0;
        }

        /// <summary>段 n になる秒（n = 1〜3）</summary>
        public float StageTime(int n)
        {
            float s1 = Stage1Time, s2 = Math.Max(s1, Stage2Time), s3 = Math.Max(s2, StageFullTime);
            return n <= 1 ? s1 : n == 2 ? s2 : s3;
        }

        /// <summary>はじめの値にもどす</summary>
        public void Reset()
        {
            FlickSpeed = FLICK_SPEED;
            TapDist = TAP_DIST;
            TapTime = TAP_TIME;
            HoldTime = HOLD_TIME;
            CancelDist = CANCEL_DIST;
            DrawStart = DRAW_START;
            FlickWindow = FLICK_WINDOW;
            CancelArm = CANCEL_ARM;
            StickFlickFrac = STICK_FLICK_FRAC;
            StickFlickTime = STICK_FLICK_TIME;
            StickRearmFrac = STICK_REARM_FRAC;
            Stage1Time = STAGE1_TIME;
            Stage2Time = STAGE2_TIME;
            StageFullTime = STAGE_FULL_TIME;
            MashTapMax = MASH_TAP_MAX;
            MashWindow = MASH_WINDOW;
            PinchShrink = PINCH_SHRINK;
            PinchTimeout = PINCH_TIMEOUT;
            PinchMinStart = PINCH_MIN_START;
        }
    }
}
