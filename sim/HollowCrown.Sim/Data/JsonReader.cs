using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HollowCrown.Sim.Data
{
    /// <summary>
    /// Strict JSON parser (RFC 8259) with no dependencies, so the same content loader works in Unity and on the
    /// server. Rejects anything sloppy (trailing commas, duplicate keys, NaN) and reports line and column.
    /// </summary>
    public sealed class JsonReader
    {
        private const int MaxDepth = 64;

        private readonly string _text;
        private int _pos;
        private int _depth;

        private JsonReader(string text) => _text = text;

        public static JsonValue Parse(string text)
        {
            var reader = new JsonReader(text ?? throw new System.ArgumentNullException(nameof(text)));
            reader.SkipWhitespace();
            JsonValue value = reader.ReadValue();
            reader.SkipWhitespace();
            if (reader._pos != text.Length) throw reader.Error("Unexpected text after the JSON value");
            return value;
        }

        private JsonValue ReadValue()
        {
            if (_pos >= _text.Length) throw Error("Unexpected end of input");
            char c = _text[_pos];
            switch (c)
            {
                case '{': return ReadObject();
                case '[': return ReadArray();
                case '"': return JsonValue.FromString(ReadString());
                case 't': ExpectLiteral("true"); return JsonValue.True;
                case 'f': ExpectLiteral("false"); return JsonValue.False;
                case 'n': ExpectLiteral("null"); return JsonValue.Null;
                default:
                    if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                    throw Error($"Unexpected character '{c}'");
            }
        }

        private JsonValue ReadObject()
        {
            Enter();
            _pos++; // {
            var names = new List<string>();
            var properties = new Dictionary<string, JsonValue>();
            SkipWhitespace();
            if (TryConsume('}')) { _depth--; return JsonValue.FromObject(names, properties); }

            while (true)
            {
                SkipWhitespace();
                if (_pos >= _text.Length || _text[_pos] != '"') throw Error("Expected a quoted property name");
                string name = ReadString();
                if (properties.ContainsKey(name)) throw Error($"Duplicate property \"{name}\"");
                SkipWhitespace();
                if (!TryConsume(':')) throw Error("Expected ':'");
                SkipWhitespace();
                names.Add(name);
                properties.Add(name, ReadValue());
                SkipWhitespace();
                if (TryConsume('}')) break;
                if (!TryConsume(',')) throw Error("Expected ',' or '}'");
            }
            _depth--;
            return JsonValue.FromObject(names, properties);
        }

        private JsonValue ReadArray()
        {
            Enter();
            _pos++; // [
            var items = new List<JsonValue>();
            SkipWhitespace();
            if (TryConsume(']')) { _depth--; return JsonValue.FromArray(items); }

            while (true)
            {
                SkipWhitespace();
                items.Add(ReadValue());
                SkipWhitespace();
                if (TryConsume(']')) break;
                if (!TryConsume(',')) throw Error("Expected ',' or ']'");
            }
            _depth--;
            return JsonValue.FromArray(items);
        }

        private string ReadString()
        {
            _pos++; // opening quote
            var sb = new StringBuilder();
            while (true)
            {
                if (_pos >= _text.Length) throw Error("Unterminated string");
                char c = _text[_pos++];
                if (c == '"') return sb.ToString();
                if (c < 0x20) throw Error("Control character inside a string");
                if (c != '\\') { sb.Append(c); continue; }

                if (_pos >= _text.Length) throw Error("Unterminated escape");
                char e = _text[_pos++];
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
                    case 'u': sb.Append(ReadHex4()); break;
                    default: throw Error($"Invalid escape '\\{e}'");
                }
            }
        }

        private char ReadHex4()
        {
            if (_pos + 4 > _text.Length) throw Error("Incomplete \\u escape");
            int value = 0;
            for (int i = 0; i < 4; i++)
            {
                char h = _text[_pos++];
                int digit = h >= '0' && h <= '9' ? h - '0'
                    : h >= 'a' && h <= 'f' ? h - 'a' + 10
                    : h >= 'A' && h <= 'F' ? h - 'A' + 10
                    : -1;
                if (digit < 0) throw Error("Invalid hex digit in \\u escape");
                value = value * 16 + digit;
            }
            return (char)value;
        }

        private JsonValue ReadNumber()
        {
            int start = _pos;
            TryConsume('-');
            if (TryConsume('0'))
            {
                if (_pos < _text.Length && IsDigit(_text[_pos])) throw Error("Numbers may not have leading zeros");
            }
            else if (!ConsumeDigits()) throw Error("Expected a digit");

            if (TryConsume('.') && !ConsumeDigits()) throw Error("Expected digits after '.'");

            if (_pos < _text.Length && (_text[_pos] == 'e' || _text[_pos] == 'E'))
            {
                _pos++;
                if (!TryConsume('+')) TryConsume('-');
                if (!ConsumeDigits()) throw Error("Expected digits in the exponent");
            }

            double value = double.Parse(_text.Substring(start, _pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            if (double.IsInfinity(value)) throw Error("Number is too large");
            return JsonValue.FromNumber(value);
        }

        private bool ConsumeDigits()
        {
            int start = _pos;
            while (_pos < _text.Length && IsDigit(_text[_pos])) _pos++;
            return _pos > start;
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private void ExpectLiteral(string literal)
        {
            if (string.CompareOrdinal(_text, _pos, literal, 0, literal.Length) != 0) throw Error("Invalid literal");
            _pos += literal.Length;
        }

        private bool TryConsume(char c)
        {
            if (_pos < _text.Length && _text[_pos] == c) { _pos++; return true; }
            return false;
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length)
            {
                char c = _text[_pos];
                if (c != ' ' && c != '\t' && c != '\n' && c != '\r') return;
                _pos++;
            }
        }

        private void Enter()
        {
            if (++_depth > MaxDepth) throw Error($"Nesting deeper than {MaxDepth} levels");
        }

        private JsonException Error(string message)
        {
            int line = 1, column = 1;
            for (int i = 0; i < _pos && i < _text.Length; i++)
            {
                if (_text[i] == '\n') { line++; column = 1; }
                else column++;
            }
            return new JsonException($"{message} at line {line}, column {column}.");
        }
    }
}
