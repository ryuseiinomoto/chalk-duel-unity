namespace ChalkDuel.Core
{
    /// <summary>
    /// 全体の速さ「テンポ」（JS にない。オーナーの案 2026-12-03「はじめは行動の時間や全体の速さをおそくして、だんだん速くしていく」。
    /// docs/thumb-pad-design.md の D）。
    /// Game の側が、本当の時間にテンポをかけた時間で Core を何回進めるかを決める。Core の中身と Rules.STEP_DT は変えない
    /// （同じ回数だけ進めれば、テンポがいくつでも Core の答えは同じ。テンポで変わるのは、本当の 1 秒に進む回数だけ）。
    /// 入力の側の時間（タップ・長押し・ための段）は本当の時間のまま。
    /// </summary>
    public static class StepClock
    {
        /// <summary>はじめのテンポ（仮）</summary>
        public const float TEMPO_DEFAULT = 0.8f;
        /// <summary>「調整」で選べるいちばんおそいテンポ（仮）</summary>
        public const float TEMPO_MIN = 0.6f;
        /// <summary>「調整」で選べるいちばん速いテンポ（今のふつうの速さ）</summary>
        public const float TEMPO_MAX = 1.0f;
        /// <summary>「調整」のきざみ</summary>
        public const float TEMPO_STEP = 0.1f;

        /// <summary>テンポを選べる範囲におさめる</summary>
        public static float Clamp(float tempo)
        {
            if (!(tempo > TEMPO_MIN)) return TEMPO_MIN; // NaN もここ
            return tempo > TEMPO_MAX ? TEMPO_MAX : tempo;
        }

        /// <summary>
        /// 本当の時間 rawDt ぶん、ためる時間（acc）を足す。テンポをかけて足し、maxSteps 回ぶんで頭打ちにする。
        /// 返したあと、呼ぶ側は acc が Rules.STEP_DT 以上の間 Core を 1 回進めて acc から STEP_DT を引く
        /// </summary>
        public static float Accumulate(float acc, float rawDt, float tempo, int maxSteps)
        {
            acc += rawDt * Clamp(tempo);
            float maxAcc = maxSteps * Rules.STEP_DT;
            return acc > maxAcc ? maxAcc : acc;
        }
    }
}
