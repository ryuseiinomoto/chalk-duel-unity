namespace ChalkDuel.Core
{
    /// <summary>
    /// 種（seed）を決められる乱数（xorshift32）。ルールの乱数（CPU の判断・ねらいのずれ）はこれだけを使う。
    /// 同じ種なら同じ並びになる。見た目の乱数は Game 側で別に持つ。
    /// </summary>
    public sealed class Rng
    {
        private uint s;

        public Rng(uint seed)
        {
            // 0 だと xorshift が止まるので、決まった値に置きかえる
            s = seed != 0u ? seed : 0x9E3779B9u;
        }

        public uint State { get { return s; } }

        public uint NextUInt()
        {
            uint x = s;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            s = x;
            return x;
        }

        /// <summary>0 以上 1 未満（JS の Math.random のかわり）</summary>
        public float Next01()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        /// <summary>JS の rand(a, b) = a + Math.random() * (b - a)</summary>
        public float Range(float a, float b)
        {
            return a + Next01() * (b - a);
        }
    }
}
