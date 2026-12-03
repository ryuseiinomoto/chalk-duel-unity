using UnityEngine;

namespace ChalkDuel.Game.View.Stage
{
    /// <summary>
    /// 絵を作るためのノイズ（なめらかなむら）。Unity の API を使わない素の計算なので、別のスレッドから呼んでよい。
    /// period &gt; 0 のときは period ごとにくり返す（並べてもつなぎ目が出ない絵を作る）。
    /// </summary>
    public static class Noise
    {
        /// <summary>整数の点ごとの決まった乱数（0〜1）</summary>
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static readonly float[] gx = new float[256], gy = new float[256];

        static Noise()
        {
            for (int i = 0; i < 256; i++)
            {
                double a = i / 256.0 * System.Math.PI * 2.0;
                gx[i] = (float)System.Math.Cos(a);
                gy[i] = (float)System.Math.Sin(a);
            }
        }

        private static float GradDot(int ix, int iy, int seed, float dx, float dy)
        {
            int k = (int)(Hash(ix, iy, seed) * 256f) & 255;
            return gx[k] * dx + gy[k] * dy;
        }

        private static int Wrap(int i, int period)
        {
            if (period <= 0) return i;
            int r = i % period;
            return r < 0 ? r + period : r;
        }

        /// <summary>なめらかなむら（-1〜1 くらい）。period は x と y の両方、periodY を別に決めるときは periodY</summary>
        public static float Perlin(float x, float y, int seed, int period = 0, int periodY = -1)
        {
            if (periodY < 0) periodY = period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int ax = Wrap(x0, period), bx = Wrap(x0 + 1, period);
            int ay = Wrap(y0, periodY), by = Wrap(y0 + 1, periodY);
            float n00 = GradDot(ax, ay, seed, fx, fy);
            float n10 = GradDot(bx, ay, seed, fx - 1f, fy);
            float n01 = GradDot(ax, by, seed, fx, fy - 1f);
            float n11 = GradDot(bx, by, seed, fx - 1f, fy - 1f);
            float u = Fade(fx), v = Fade(fy);
            float a = n00 + (n10 - n00) * u;
            float b = n01 + (n11 - n01) * u;
            return (a + (b - a) * v) * 1.4f;
        }

        /// <summary>なめらかなむら（0〜1）。点ごとの乱数をなめらかにつないだもの</summary>
        public static float Value(float x, float y, int seed, int period = 0, int periodY = -1)
        {
            if (periodY < 0) periodY = period;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Fade(x - x0), fy = Fade(y - y0);
            int ax = Wrap(x0, period), bx = Wrap(x0 + 1, period);
            int ay = Wrap(y0, periodY), by = Wrap(y0 + 1, periodY);
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed);
            float c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            float top = a + (b - a) * fx, bot = c + (d - c) * fx;
            return top + (bot - top) * fy;
        }

        /// <summary>細かさのちがうむらを重ねたもの（-1〜1 くらい）。period は一番あらい段のくり返し</summary>
        public static float Fbm(float x, float y, int octaves, int seed, int period = 0, float gain = 0.5f, int periodY = -1)
        {
            if (periodY < 0) periodY = period;
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(x, y, seed + i * 131, period, periodY) * amp;
                norm += amp;
                amp *= gain;
                x *= 2f; y *= 2f;
                period *= 2; periodY *= 2;
            }
            return sum / norm;
        }

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
