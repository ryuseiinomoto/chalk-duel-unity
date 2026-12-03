using System.Collections.Generic;
using ChalkDuel.Core;
using UnityEngine;

namespace ChalkDuel.Game.Inputs
{
    /// <summary>
    /// 指を置いたときに InputReader が決めた役目（記録用。JS: pointerdown の分かれ道）。
    /// 名前はプレイログの finger.role に書く文字（docs/touch-log-design.md）。
    /// </summary>
    public enum TouchRole
    {
        /// <summary>試合の外・止めている間に置いた指（InputReader が読んでいない）</summary>
        Idle,
        /// <summary>どれにもならない（スティックもカメラもほかの指が使っている）</summary>
        None,
        /// <summary>画面の上のボタン（≡ メニュー）</summary>
        Ui,
        Attack,
        Jump,
        Dash,
        Charge,
        /// <summary>描くエリアで描きはじめた</summary>
        Draw,
        /// <summary>描くエリアだが、ほかの指で描いている途中なので何もしない</summary>
        DrawBusy,
        Stick,
        /// <summary>Web 版のカメラの指（Unity 版の技パッドからは使わない。古いログの名前のため残す）</summary>
        Cam,
        /// <summary>技パッド（右親指）</summary>
        Pad,
        /// <summary>右側の2本目の指（つかみの構え）</summary>
        Grab,
    }

    /// <summary>つかみの2本指の記録（docs/thumb-pad-design.md の 9 章）。長さは CSS ピクセル</summary>
    public struct GrabPinchInfo
    {
        /// <summary>"fired"（つまんで出した）・"cancel"（ちぢめずに離した）・"too-slow"（時間を過ぎた）</summary>
        public string Result;
        /// <summary>2本目を置いたときの2本の間</summary>
        public float StartDist;
        /// <summary>いちばんちぢんだ割合（0〜1）</summary>
        public float Shrink;
        /// <summary>2本目を置いてから、出した・離したまで</summary>
        public double Ms;
        /// <summary>時間を過ぎてから分け目までちぢめた</summary>
        public bool LateShrink;
    }

    /// <summary>技パッドの指1本ぶんの記録（docs/thumb-pad-design.md）。長さは CSS ピクセル、時間はミリ秒</summary>
    public struct PadLogInfo
    {
        public int TouchId;
        /// <summary>"jab"・"tilt"・"smash"・"cancel"・"hold"・"draw"・"none"</summary>
        public string Result;
        /// <summary>"side"・"up"・"down"（決まっていなければ null）</summary>
        public string Dir;
        /// <summary>技パッドが送った技（GroundMove。なければ None）</summary>
        public GroundMove Move;
        public float PeakSpeed, DecideSpeed, MaxDist, PathLen;
        /// <summary>置いてから離すまで</summary>
        public double Ms;
        /// <summary>はじいた・長押しになってから離すまで（なければ -1）</summary>
        public double PhaseMs;
        /// <summary>はじいた・長押しのあと止めていた時間</summary>
        public double StillMs;
        /// <summary>スマッシュのためた量の見つもり（指の時間から。Core の答えは move の行）。スマッシュでなければ -1</summary>
        /// <summary>離したときのための段（0〜3。スマッシュ・取り消し・長押しのときだけ。ほかは -1）</summary>
        public int Stage;
        /// <summary>段に入った時刻（置いてからのミリ秒。1段目から順に。段がなければ空か null）</summary>
        public float[] StageMs;
        /// <summary>連打中に置いた指か（MashTapMax までは長押しにしない）</summary>
        public bool Mash;
        /// <summary>連打中に置いた指が、MashTapMax をこえて長押しになった</summary>
        public bool MashHold;
        /// <summary>離した点が置いた点からどれだけ離れていたか（CSS px）</summary>
        public float EndDist;
        public bool Canceled;
    }

    /// <summary>描き終えた線の情報（記録用）。Points・Times は InputReader の入れ物なので、呼ばれている間だけ使える</summary>
    public struct StrokeLogInfo
    {
        /// <summary>"touch"・"right-drag"・"q-key"（Web 版の stroke.src と同じ）</summary>
        public string Src;
        /// <summary>描いた指の touchId（指でなければ -1）</summary>
        public int TouchId;
        public GestureResult Result;
        /// <summary>見分けにわたした点（左上が原点のピクセル）</summary>
        public List<Vec2> Points;
        /// <summary>それぞれの点を読んだ時刻（Time.unscaledTimeAsDouble）</summary>
        public List<double> Times;
        /// <summary>描きはじめた時刻・描き終えた時刻（Time.unscaledTimeAsDouble）</summary>
        public double T0, TEnd;
        public float ScreenW, ScreenH;
    }

    /// <summary>
    /// InputReader が入力のできごとを知らせる相手（プレイログ）。知らせるだけで、入力の動きは変えない。
    /// どれも InputReader.Poll の中（メインスレッド）から呼ばれる。
    /// </summary>
    public interface IInputLogSink
    {
        /// <summary>指を置いて役目が決まった（p は左上が原点のピクセル）</summary>
        void TouchRoleDecided(int touchId, TouchRole role, Vector2 p);
        /// <summary>技パッドの指を離した（見分けた答え）</summary>
        void PadFinished(PadLogInfo info);
        /// <summary>線を描き終えた（Core にわたるのは次の Step）</summary>
        void StrokeFinished(StrokeLogInfo info);
        /// <summary>前に描き終えた線が、Core にわたる前に次の線で上書きされた</summary>
        void StrokeDropped();
        /// <summary>押した1回分・描いている線をすべて捨てた（メニュー・試合の始まりなど）</summary>
        void InputReset();
        /// <summary>つかみの2本指：つまんで出した（Core の答えはこのあとのできごと）、または出さずに離した</summary>
        void GrabPinch(GrabPinchInfo info);
        /// <summary>右側に2本目を置いたが構えにしなかった（"too-close"・"holding"・"extra"）</summary>
        void GrabStray(string why);
    }
}
