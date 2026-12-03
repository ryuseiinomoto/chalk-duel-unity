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
        Cam,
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
        /// <summary>カメラの指を離した。tapAttack = 攻撃になった、moved = 回した</summary>
        void CamTouchEnded(int touchId, bool tapAttack, bool moved);
        /// <summary>線を描き終えた（Core にわたるのは次の Step）</summary>
        void StrokeFinished(StrokeLogInfo info);
        /// <summary>前に描き終えた線が、Core にわたる前に次の線で上書きされた</summary>
        void StrokeDropped();
        /// <summary>押した1回分・描いている線をすべて捨てた（メニュー・試合の始まりなど）</summary>
        void InputReset();
    }
}
