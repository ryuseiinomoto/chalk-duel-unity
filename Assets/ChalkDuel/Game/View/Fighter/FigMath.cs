using UnityEngine;

namespace ChalkDuel.Game.View.Figure
{
    /// <summary>
    /// ばね（見た目の動き：つぶれ・かたむき・振りのあとの戻りなど）。
    /// x を target に近づける。omega = 固さ（ラジアン／秒）、zeta = 減衰（1 で行き過ぎない、小さいほどはねる）。
    /// 1/240 秒ずつに分けて進めるので、固いばねでも暴れない。
    /// </summary>
    public static class FSpring
    {
        public static void Step(ref float x, ref float v, float target, float omega, float zeta, float dt)
        {
            if (dt <= 0f) return;
            int n = Mathf.CeilToInt(dt * 240f);
            if (n > 24) n = 24;
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float a = -omega * omega * (x - target) - 2f * zeta * omega * v;
                v += a * h;
                x += v * h;
            }
        }
    }

    /// <summary>
    /// 乱数の模様（値ノイズ）。絵（チョークの粒・布の毛羽・木目など）をその場で作るのに使う。
    /// x の向きは px マスごとにくり返せる（ぐるっと一周する形の絵のつなぎ目を消すため）。
    /// </summary>
    public static class FNoise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        private static int Mod(int a, int m)
        {
            int r = a % m;
            return r < 0 ? r + m : r;
        }

        /// <summary>なめらかな値ノイズ（0〜1）。px &gt; 0 なら x を px マスでくり返す</summary>
        public static float Value(float x, float y, int px, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int x1 = x0 + 1;
            if (px > 0)
            {
                x0 = Mod(x0, px);
                x1 = Mod(x1, px);
            }
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed);
            float c = Hash(x0, y0 + 1, seed), d = Hash(x1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }

        /// <summary>重ねた値ノイズ（0〜1 くらい）。oct 回、細かさを2倍ずつにして重ねる</summary>
        public static float Fbm(float x, float y, int px, int oct, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += Value(x, y, px, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                x *= 2f;
                y *= 2f;
                if (px > 0) px *= 2;
            }
            return sum / norm;
        }

        private static float Hash3(int x, int y, int z, int seed)
        {
            return Hash(x + z * 92821, y - z * 68917, seed);
        }

        /// <summary>3次元の値ノイズ（0〜1）。ろくろの形の絵は、表面の点で引く（つなぎ目と極のゆがみが出ない）</summary>
        public static float Value3(float x, float y, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy), sz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash3(x0, y0, z0, seed), Hash3(x0 + 1, y0, z0, seed), sx);
            float b = Mathf.Lerp(Hash3(x0, y0 + 1, z0, seed), Hash3(x0 + 1, y0 + 1, z0, seed), sx);
            float c = Mathf.Lerp(Hash3(x0, y0, z0 + 1, seed), Hash3(x0 + 1, y0, z0 + 1, seed), sx);
            float d = Mathf.Lerp(Hash3(x0, y0 + 1, z0 + 1, seed), Hash3(x0 + 1, y0 + 1, z0 + 1, seed), sx);
            return Mathf.Lerp(Mathf.Lerp(a, b, sy), Mathf.Lerp(c, d, sy), sz);
        }

        public static float Fbm3(Vector3 p, int oct, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += Value3(p.x, p.y, p.z, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2.03f;
            }
            return sum / norm;
        }

        /// <summary>一周の長さ circ（単位）に freq（1単位あたりのマス）をかけて、くり返しのマス数にする（1 以上）</summary>
        public static int Period(float circ, float freq)
        {
            return Mathf.Max(1, Mathf.RoundToInt(circ * freq));
        }
    }
}
