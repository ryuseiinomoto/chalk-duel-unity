using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChalkDuel.Game.Log
{
    /// <summary>
    /// 小さな JSON の読み手（プレイログの1行を読み戻すため。テストが使う。ゲームの中では使わない）。
    /// object → Dictionary&lt;string, object&gt;、array → List&lt;object&gt;、数 → double、文字 → string、true/false → bool、null → null。
    /// </summary>
    public static class JsonRead
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            Ws(s, ref i);
            if (i != s.Length) throw new FormatException("JSON のうしろに余計な文字: " + i);
            return v;
        }

        public static Dictionary<string, object> Obj(object o) { return (Dictionary<string, object>)o; }
        public static List<object> Arr(object o) { return (List<object>)o; }
        public static double Num(object o) { return (double)o; }

        private static void Ws(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON が途中で終わった");
            char c = s[i];
            if (c == '{') return ObjectV(s, ref i);
            if (c == '[') return ArrayV(s, ref i);
            if (c == '"') return StringV(s, ref i);
            if (s.Substring(i).StartsWith("true", StringComparison.Ordinal)) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false", StringComparison.Ordinal)) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null", StringComparison.Ordinal)) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (st == i) throw new FormatException("読めない文字: " + c + " @" + i);
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, object> ObjectV(string s, ref int i)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            i++;
            Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = StringV(s, ref i);
                Ws(s, ref i);
                if (s[i] != ':') throw new FormatException(": がない @" + i);
                i++;
                if (d.ContainsKey(k)) throw new FormatException("同じキーが2回: " + k);
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                if (s[i] == '}') { i++; return d; }
                throw new FormatException(", か } がない @" + i);
            }
        }

        private static List<object> ArrayV(string s, ref int i)
        {
            List<object> a = new List<object>();
            i++;
            Ws(s, ref i);
            if (s[i] == ']') { i++; return a; }
            while (true)
            {
                a.Add(Value(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                if (s[i] == ']') { i++; return a; }
                throw new FormatException(", か ] がない @" + i);
            }
        }

        private static string StringV(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("\" がない @" + i);
            i++;
            StringBuilder b = new StringBuilder();
            while (true)
            {
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c < 0x20) throw new FormatException("文字の中に制御文字 @" + i);
                if (c != '\\') { b.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case '"': b.Append('"'); break;
                    case '\\': b.Append('\\'); break;
                    case '/': b.Append('/'); break;
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        b.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber));
                        i += 4;
                        break;
                    default: throw new FormatException("知らないエスケープ: " + e);
                }
            }
        }
    }
}
