using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PrimeGames.SDK.Editor {
    internal static class MsnManifestJson {
        internal static Dictionary<string, object> ParseObject(string json) {
            var reader = new Reader(json);
            object value = reader.Read();
            reader.End();
            return value as Dictionary<string, object> ?? throw new FormatException("Manifest must be a JSON object.");
        }
        internal static string Serialize(object value) {
            var result = new StringBuilder();
            Write(result, value);
            return result.ToString();
        }
        private static void Write(StringBuilder result, object value) {
            if (value == null) { result.Append("null"); return; }
            if (value is string text) {
                result.Append('"');
                foreach (char c in text) {
                    switch (c) {
                        case '"': result.Append("\\\""); break;
                        case '\\': result.Append("\\\\"); break;
                        case '\n': result.Append("\\n"); break;
                        case '\r': result.Append("\\r"); break;
                        case '\t': result.Append("\\t"); break;
                        default: if (c < 32) result.Append("\\u" + ((int)c).ToString("x4")); else result.Append(c); break;
                    }
                }
                result.Append('"'); return;
            }
            if (value is bool flag) { result.Append(flag ? "true" : "false"); return; }
            if (value is IDictionary dictionary) {
                result.Append('{'); bool first = true;
                foreach (DictionaryEntry entry in dictionary) {
                    if (!first) result.Append(','); first = false;
                    Write(result, (string)entry.Key); result.Append(':'); Write(result, entry.Value);
                }
                result.Append('}'); return;
            }
            if (value is IList list) {
                result.Append('[');
                for (int index = 0; index < list.Count; index++) { if (index > 0) result.Append(','); Write(result, list[index]); }
                result.Append(']'); return;
            }
            result.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
        }
        private sealed class Reader {
            private readonly string json;
            private int position;
            private int depth;
            internal Reader(string json) { this.json = json ?? throw new FormatException("Missing manifest JSON."); }
            private void Space() { while (position < json.Length && char.IsWhiteSpace(json[position])) position++; }
            internal void End() { Space(); if (position != json.Length) throw Error(); }
            private FormatException Error() => new FormatException($"Invalid manifest JSON at character {position}.");
            private bool Take(char c) { Space(); if (position < json.Length && json[position] == c) { position++; return true; } return false; }
            internal object Read() {
                if (++depth > 64) throw Error();
                try { return Value(); } finally { depth--; }
            }
            private object Value() {
                Space(); if (position == json.Length) throw Error();
                if (json[position] == '"') return String();
                if (Take('{')) {
                    var result = new Dictionary<string, object>();
                    if (Take('}')) return result;
                    do { Space(); if (position == json.Length || json[position] != '"') throw Error();
                        string key = String(); if (!Take(':') || result.ContainsKey(key)) throw Error(); result.Add(key, Read());
                    } while (Take(','));
                    if (!Take('}')) throw Error(); return result;
                }
                if (Take('[')) {
                    var result = new List<object>(); if (Take(']')) return result;
                    do { result.Add(Read()); } while (Take(',')); if (!Take(']')) throw Error(); return result;
                }
                foreach (string token in new[] { "true", "false", "null" }) {
                    if (json.Substring(position).StartsWith(token, StringComparison.Ordinal)) {
                        position += token.Length; return token == "null" ? null : (object)(token == "true");
                    }
                }
                int start = position;
                if (position < json.Length && json[position] == '-') position++;
                if (position >= json.Length || !char.IsDigit(json[position])) throw Error();
                if (json[position++] != '0') while (position < json.Length && char.IsDigit(json[position])) position++;
                if (position < json.Length && json[position] == '.') { position++; Digits(); }
                if (position < json.Length && (json[position] == 'e' || json[position] == 'E')) {
                    position++; if (position < json.Length && (json[position] == '+' || json[position] == '-')) position++; Digits();
                }
                if (!double.TryParse(json.Substring(start, position - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || double.IsInfinity(number)) throw Error();
                return number;
            }
            private void Digits() { int start = position; while (position < json.Length && char.IsDigit(json[position])) position++; if (start == position) throw Error(); }
            private string String() {
                position++; var result = new StringBuilder();
                while (position < json.Length) {
                    char c = json[position++]; if (c == '"') return result.ToString(); if (c < 32) throw Error();
                    if (c != '\\') { result.Append(c); continue; }
                    if (position == json.Length) throw Error();
                    c = json[position++];
                    switch (c) {
                        case '"': case '\\': case '/': result.Append(c); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            if (position + 4 > json.Length || !ushort.TryParse(json.Substring(position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code)) throw Error();
                            result.Append((char)code); position += 4; break;
                        default: throw Error();
                    }
                }
                throw Error();
            }
        }
    }
}
