using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverTown
{
    /// <summary>
    /// A small JSON reader (no Unity code). Gives Dictionary&lt;string, object&gt; for objects, List&lt;object&gt; for arrays,
    /// string, long, double, bool and null. Throws FormatException for bad text.
    /// </summary>
    public static class MiniJson
    {
        const int MaxDepth = 32;

        public static object Parse(string text)
        {
            int pos = 0;
            object value = ReadValue(text, ref pos, 0);
            SkipSpace(text, ref pos);
            if (pos != text.Length) throw new FormatException("unexpected text after the JSON value");
            return value;
        }

        static void SkipSpace(string s, ref int p)
        {
            while (p < s.Length && char.IsWhiteSpace(s[p])) p++;
        }

        static object ReadValue(string s, ref int p, int depth)
        {
            if (depth > MaxDepth) throw new FormatException("JSON is nested too deeply");
            SkipSpace(s, ref p);
            if (p >= s.Length) throw new FormatException("unexpected end of the text");

            char c = s[p];
            if (c == '{') return ReadObject(s, ref p, depth);
            if (c == '[') return ReadArray(s, ref p, depth);
            if (c == '"') return ReadString(s, ref p);
            if (TakeWord(s, ref p, "true")) return true;
            if (TakeWord(s, ref p, "false")) return false;
            if (TakeWord(s, ref p, "null")) return null;
            return ReadNumber(s, ref p);
        }

        static bool TakeWord(string s, ref int p, string word)
        {
            if (string.CompareOrdinal(s, p, word, 0, word.Length) != 0) return false;
            p += word.Length;
            return true;
        }

        static Dictionary<string, object> ReadObject(string s, ref int p, int depth)
        {
            var result = new Dictionary<string, object>();
            p++; // {
            SkipSpace(s, ref p);
            if (p < s.Length && s[p] == '}') { p++; return result; }

            while (true)
            {
                SkipSpace(s, ref p);
                if (p >= s.Length || s[p] != '"') throw new FormatException("expected a key in quotes");
                string key = ReadString(s, ref p);
                SkipSpace(s, ref p);
                if (p >= s.Length || s[p] != ':') throw new FormatException("expected ':' after \"" + key + "\"");
                p++;
                result[key] = ReadValue(s, ref p, depth + 1);
                SkipSpace(s, ref p);
                if (p >= s.Length) throw new FormatException("the object is not closed");
                if (s[p] == ',') { p++; continue; }
                if (s[p] == '}') { p++; return result; }
                throw new FormatException("expected ',' or '}'");
            }
        }

        static List<object> ReadArray(string s, ref int p, int depth)
        {
            var result = new List<object>();
            p++; // [
            SkipSpace(s, ref p);
            if (p < s.Length && s[p] == ']') { p++; return result; }

            while (true)
            {
                result.Add(ReadValue(s, ref p, depth + 1));
                SkipSpace(s, ref p);
                if (p >= s.Length) throw new FormatException("the array is not closed");
                if (s[p] == ',') { p++; continue; }
                if (s[p] == ']') { p++; return result; }
                throw new FormatException("expected ',' or ']'");
            }
        }

        static string ReadString(string s, ref int p)
        {
            var sb = new StringBuilder();
            p++; // opening quote
            while (p < s.Length)
            {
                char c = s[p++];
                if (c == '"') return sb.ToString();
                if (c < ' ') throw new FormatException("control character inside a string");
                if (c != '\\') { sb.Append(c); continue; }

                if (p >= s.Length) break;
                char e = s[p++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (p + 4 > s.Length || !int.TryParse(s.Substring(p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                            throw new FormatException("bad \\u escape");
                        sb.Append((char)code);
                        p += 4;
                        break;
                    default: throw new FormatException("bad escape \\" + e);
                }
            }
            throw new FormatException("the string is not closed");
        }

        static object ReadNumber(string s, ref int p)
        {
            int start = p;
            while (p < s.Length && "+-0123456789.eE".IndexOf(s[p]) >= 0) p++;
            if (p == start) throw new FormatException("unexpected character '" + s[p] + "'");

            string token = s.Substring(start, p - start);
            bool isInteger = token.IndexOfAny(new[] { '.', 'e', 'E' }) < 0;
            if (isInteger && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long whole)) return whole;
            if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)) return number;
            throw new FormatException("bad number " + token);
        }
    }
}
