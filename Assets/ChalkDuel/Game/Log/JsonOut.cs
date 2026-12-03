using System;
using System.Globalization;
using System.Text;

namespace ChalkDuel.Game.Log
{
    /// <summary>
    /// JSON を StringBuilder に書く小さな道具（プレイログの1行を作る）。
    /// 数は自前で桁を並べて書くので、ToString の文字列を作らない（点の列が長くてもゴミが出にくい）。
    /// カンマは入れ子の深さごとに覚えておき、自動で入れる。
    /// </summary>
    public sealed class JsonOut
    {
        private const int MaxDepth = 32;
        private static readonly long[] Pow10 = { 1, 10, 100, 1000, 10000, 100000, 1000000 };

        private readonly StringBuilder sb;
        private readonly bool[] need = new bool[MaxDepth];
        private readonly char[] digits = new char[24];
        private int depth;
        private bool afterKey;

        public JsonOut(StringBuilder sb)
        {
            this.sb = sb;
        }

        public StringBuilder Builder { get { return sb; } }

        /// <summary>新しい行を書きはじめる前に呼ぶ（入れ子の深さを戻す）</summary>
        public void ResetState()
        {
            depth = 0;
            afterKey = false;
            for (int i = 0; i < MaxDepth; i++) need[i] = false;
        }

        private void Pre()
        {
            if (afterKey)
            {
                afterKey = false;
                return;
            }
            if (need[depth]) sb.Append(',');
            need[depth] = true;
        }

        public JsonOut BeginObject()
        {
            Pre();
            sb.Append('{');
            depth++;
            need[depth] = false;
            return this;
        }

        public JsonOut EndObject()
        {
            sb.Append('}');
            depth--;
            return this;
        }

        public JsonOut BeginArray()
        {
            Pre();
            sb.Append('[');
            depth++;
            need[depth] = false;
            return this;
        }

        public JsonOut EndArray()
        {
            sb.Append(']');
            depth--;
            return this;
        }

        public JsonOut Key(string k)
        {
            if (need[depth]) sb.Append(',');
            need[depth] = true;
            WriteString(k);
            sb.Append(':');
            afterKey = true;
            return this;
        }

        public JsonOut Str(string v)
        {
            Pre();
            if (v == null) sb.Append("null");
            else WriteString(v);
            return this;
        }

        public JsonOut Null()
        {
            Pre();
            sb.Append("null");
            return this;
        }

        public JsonOut Bool(bool v)
        {
            Pre();
            sb.Append(v ? "true" : "false");
            return this;
        }

        public JsonOut Int(long v)
        {
            Pre();
            AppendLong(v);
            return this;
        }

        /// <summary>小数 dec 桁で丸めて書く（うしろの 0 は書かない）。NaN・無限は null</summary>
        public JsonOut Num(double v, int dec)
        {
            Pre();
            AppendFixed(v, dec);
            return this;
        }

        // ---- よく使う組み合わせ ----
        public JsonOut Prop(string k, string v) { return Key(k).Str(v); }
        public JsonOut Prop(string k, bool v) { return Key(k).Bool(v); }
        public JsonOut Prop(string k, long v) { return Key(k).Int(v); }
        public JsonOut Prop(string k, double v, int dec) { return Key(k).Num(v, dec); }
        public JsonOut PropNull(string k) { return Key(k).Null(); }

        private void WriteString(string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u00");
                            sb.Append(Hex(c >> 4));
                            sb.Append(Hex(c & 15));
                        }
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private static char Hex(int v)
        {
            return (char)(v < 10 ? '0' + v : 'a' + v - 10);
        }

        private void AppendLong(long v)
        {
            if (v == 0)
            {
                sb.Append('0');
                return;
            }
            if (v == long.MinValue)
            {
                sb.Append(v.ToString(CultureInfo.InvariantCulture));
                return;
            }
            if (v < 0)
            {
                sb.Append('-');
                v = -v;
            }
            int n = 0;
            while (v > 0)
            {
                digits[n++] = (char)('0' + (int)(v % 10));
                v /= 10;
            }
            while (n > 0) sb.Append(digits[--n]);
        }

        private void AppendFixed(double v, int dec)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
            {
                sb.Append("null");
                return;
            }
            if (dec < 0) dec = 0;
            if (dec > 6) dec = 6;
            double a = Math.Abs(v);
            if (a >= 1e12)
            {
                sb.Append(v.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            long pow = Pow10[dec];
            long scaled = (long)Math.Round(a * pow, MidpointRounding.AwayFromZero);
            if (scaled == 0)
            {
                sb.Append('0');
                return;
            }
            if (v < 0) sb.Append('-');
            AppendLong(scaled / pow);
            long frac = scaled % pow;
            if (frac == 0) return;
            // 小数部：dec 桁にそろえてから、うしろの 0 を落とす
            int len = dec;
            while (frac % 10 == 0)
            {
                frac /= 10;
                len--;
            }
            sb.Append('.');
            for (int i = len - 1; i >= 0; i--)
            {
                digits[i] = (char)('0' + (int)(frac % 10));
                frac /= 10;
            }
            for (int i = 0; i < len; i++) sb.Append(digits[i]);
        }
    }
}
