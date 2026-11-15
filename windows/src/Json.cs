using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ClaudeSwitch
{
    /// <summary>JSON object that keeps keys in their original order.</summary>
    sealed class JsonObject
    {
        public readonly List<KeyValuePair<string, object>> Items = new List<KeyValuePair<string, object>>();

        public int Count => Items.Count;

        public object Get(string key)
        {
            foreach (var kv in Items) if (kv.Key == key) return kv.Value;
            return null;
        }

        public void Set(string key, object value)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Key == key) { Items[i] = new KeyValuePair<string, object>(key, value); return; }
            }
            Items.Add(new KeyValuePair<string, object>(key, value));
        }

        public bool Remove(string key)
        {
            int i = Items.FindIndex(kv => kv.Key == key);
            if (i < 0) return false;
            Items.RemoveAt(i);
            return true;
        }
    }

    /// <summary>A JSON number, kept as its original text so it round-trips exactly.</summary>
    sealed class JsonNumber
    {
        public readonly string Raw;
        public JsonNumber(string raw) { Raw = raw; }
    }

    /// <summary>
    /// Minimal JSON reader/writer (no external packages, so the app stays a single exe).
    /// Values: JsonObject, List&lt;object&gt;, string, JsonNumber, bool, null.
    /// </summary>
    static class Json
    {
        public static object Parse(string text)
        {
            var p = new Parser(text);
            p.SkipWhitespace();
            var value = p.ReadValue();
            p.SkipWhitespace();
            if (!p.AtEnd) throw p.Error("unexpected text after the end");
            return value;
        }

        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- writer
        static void WriteValue(StringBuilder sb, object v, int indent)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: WriteString(sb, s); break;
                case JsonNumber n: sb.Append(n.Raw); break;
                case JsonObject o:
                    if (o.Count == 0) { sb.Append("{}"); break; }
                    sb.Append("{\n");
                    for (int i = 0; i < o.Items.Count; i++)
                    {
                        sb.Append(' ', (indent + 1) * 2);
                        WriteString(sb, o.Items[i].Key);
                        sb.Append(": ");
                        WriteValue(sb, o.Items[i].Value, indent + 1);
                        if (i < o.Items.Count - 1) sb.Append(',');
                        sb.Append('\n');
                    }
                    sb.Append(' ', indent * 2).Append('}');
                    break;
                case List<object> a:
                    if (a.Count == 0) { sb.Append("[]"); break; }
                    sb.Append("[\n");
                    for (int i = 0; i < a.Count; i++)
                    {
                        sb.Append(' ', (indent + 1) * 2);
                        WriteValue(sb, a[i], indent + 1);
                        if (i < a.Count - 1) sb.Append(',');
                        sb.Append('\n');
                    }
                    sb.Append(' ', indent * 2).Append(']');
                    break;
                default: throw new InvalidOperationException("Unsupported JSON value: " + v.GetType());
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        // ---------------------------------------------------------------- parser
        sealed class Parser
        {
            readonly string s;
            int pos;

            public Parser(string text)
            {
                s = text ?? "";
                if (s.Length > 0 && s[0] == '﻿') pos = 1; // skip BOM
            }

            public bool AtEnd => pos >= s.Length;

            public FormatException Error(string what) => new FormatException("Invalid JSON at position " + pos + ": " + what);

            public void SkipWhitespace()
            {
                while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\n' || s[pos] == '\r')) pos++;
            }

            char Peek() => pos < s.Length ? s[pos] : '\0';

            void Expect(char c)
            {
                if (Peek() != c) throw Error("expected '" + c + "'");
                pos++;
            }

            public object ReadValue()
            {
                switch (Peek())
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': ReadWord("true"); return true;
                    case 'f': ReadWord("false"); return false;
                    case 'n': ReadWord("null"); return null;
                    default:
                        if (Peek() == '-' || char.IsDigit(Peek())) return ReadNumber();
                        throw Error("unexpected character");
                }
            }

            void ReadWord(string word)
            {
                if (string.CompareOrdinal(s, pos, word, 0, word.Length) != 0) throw Error("expected " + word);
                pos += word.Length;
            }

            JsonObject ReadObject()
            {
                var o = new JsonObject();
                Expect('{');
                SkipWhitespace();
                if (Peek() == '}') { pos++; return o; }
                while (true)
                {
                    SkipWhitespace();
                    var key = ReadString();
                    SkipWhitespace();
                    Expect(':');
                    SkipWhitespace();
                    o.Set(key, ReadValue());
                    SkipWhitespace();
                    if (Peek() == ',') { pos++; continue; }
                    Expect('}');
                    return o;
                }
            }

            List<object> ReadArray()
            {
                var a = new List<object>();
                Expect('[');
                SkipWhitespace();
                if (Peek() == ']') { pos++; return a; }
                while (true)
                {
                    SkipWhitespace();
                    a.Add(ReadValue());
                    SkipWhitespace();
                    if (Peek() == ',') { pos++; continue; }
                    Expect(']');
                    return a;
                }
            }

            string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw Error("unterminated string");
                    char c = s[pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw Error("unterminated escape");
                    char e = s[pos++];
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
                            if (pos + 4 > s.Length) throw Error("bad \\u escape");
                            sb.Append((char)int.Parse(s.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            pos += 4;
                            break;
                        default: throw Error("bad escape");
                    }
                }
            }

            JsonNumber ReadNumber()
            {
                int start = pos;
                if (Peek() == '-') pos++;
                while (pos < s.Length && "0123456789.eE+-".IndexOf(s[pos]) >= 0) pos++;
                return new JsonNumber(s.Substring(start, pos - start));
            }
        }
    }
}
