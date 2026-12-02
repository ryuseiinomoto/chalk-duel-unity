namespace ChalkDuel.Core
{
    /// <summary>
    /// float の計算道具。System.Math（double）を float で包む。
    /// MathF は API の互換レベルによって無いことがあるので使わない。
    /// </summary>
    public static class M
    {
        public const float PI = (float)System.Math.PI;
        public const float TAU = (float)(System.Math.PI * 2.0);

        public static float Sin(float a) { return (float)System.Math.Sin(a); }
        public static float Cos(float a) { return (float)System.Math.Cos(a); }
        public static float Tan(float a) { return (float)System.Math.Tan(a); }
        public static float Atan(float a) { return (float)System.Math.Atan(a); }
        public static float Atan2(float y, float x) { return (float)System.Math.Atan2(y, x); }
        public static float Sqrt(float a) { return (float)System.Math.Sqrt(a); }
        public static float Abs(float a) { return a < 0f ? -a : a; }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Sign(float a) { return a > 0f ? 1f : a < 0f ? -1f : 0f; }
        public static float Floor(float a) { return (float)System.Math.Floor(a); }

        /// <summary>JS の clamp(v, a, b)</summary>
        public static float Clamp(float v, float a, float b) { return Max(a, Min(b, v)); }

        /// <summary>JS の Math.hypot(x, y)</summary>
        public static float Hypot(float x, float y) { return (float)System.Math.Sqrt((double)x * x + (double)y * y); }

        /// <summary>角度を -π〜π に戻す（JS の while ループと同じやり方）</summary>
        public static float WrapAngle(float a)
        {
            while (a > PI) a -= TAU;
            while (a < -PI) a += TAU;
            return a;
        }
    }
}
