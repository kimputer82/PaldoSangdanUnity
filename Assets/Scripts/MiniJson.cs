using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// 아주 작은 JSON 읽기/쓰기. 객체는 Dictionary<string,object>, 배열은 List<object>, 숫자는 double 로 읽습니다.
public static class MiniJson
{
    public static object Parse(string s)
    {
        int i = 0;
        return ParseValue(s, ref i);
    }

    static void Ws(string s, ref int i)
    {
        while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
    }

    static object ParseValue(string s, ref int i)
    {
        Ws(s, ref i);
        if (i >= s.Length) return null;
        char c = s[i];
        if (c == '{')
        {
            i++;
            var d = new Dictionary<string, object>();
            Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = ParseString(s, ref i);
                Ws(s, ref i);
                i++; // ':'
                d[k] = ParseValue(s, ref i);
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                return d;
            }
        }
        if (c == '[')
        {
            i++;
            var l = new List<object>();
            Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(ParseValue(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                return l;
            }
        }
        if (c == '"') return ParseString(s, ref i);
        if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
        if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
        if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
        int st = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
    }

    static string ParseString(string s, ref int i)
    {
        var sb = new StringBuilder();
        i++; // 여는 따옴표
        while (i < s.Length && s[i] != '"')
        {
            char c = s[i];
            if (c == '\\')
            {
                i++;
                char e = s[i];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            else sb.Append(c);
            i++;
        }
        i++; // 닫는 따옴표
        return sb.ToString();
    }

    public static string Serialize(object o)
    {
        var sb = new StringBuilder();
        Write(o, sb);
        return sb.ToString();
    }

    static void Write(object o, StringBuilder sb)
    {
        if (o == null) { sb.Append("null"); return; }
        if (o is string) { WriteString((string)o, sb); return; }
        if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
        if (o is int || o is long || o is double || o is float)
        {
            sb.Append(Convert.ToDouble(o, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));
            return;
        }
        var dict = o as IDictionary<string, object>;
        if (dict != null)
        {
            sb.Append('{');
            bool first = true;
            foreach (var kv in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(kv.Key, sb);
                sb.Append(':');
                Write(kv.Value, sb);
            }
            sb.Append('}');
            return;
        }
        var list = o as IEnumerable;
        if (list != null)
        {
            sb.Append('[');
            bool first = true;
            foreach (var x in list)
            {
                if (!first) sb.Append(',');
                first = false;
                Write(x, sb);
            }
            sb.Append(']');
            return;
        }
        WriteString(o.ToString(), sb);
    }

    static void WriteString(string s, StringBuilder sb)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }
}
