using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NetmonetInstaller.Models
{
    public enum JsonNodeType
    {
        Null,
        Boolean,
        Number,
        String,
        Array,
        Object
    }

    public abstract class JsonNode
    {
        public abstract JsonNodeType NodeType { get; }

        public static JsonNode Parse(string json)
        {
            if (json == null) throw new ArgumentNullException("json");
            JsonParser parser = new JsonParser(json);
            return parser.ParseRoot();
        }

        public string ToJsonString(bool indented)
        {
            StringBuilder sb = new StringBuilder();
            WriteTo(sb, indented, 0);
            return sb.ToString();
        }

        public abstract void WriteTo(StringBuilder sb, bool indented, int indentLevel);

        protected static void WriteIndent(StringBuilder sb, int indentLevel)
        {
            for (int i = 0; i < indentLevel; i++)
                sb.Append("  ");
        }
    }

    public class JsonValue : JsonNode
    {
        private readonly JsonNodeType _type;
        private readonly object _value;

        public override JsonNodeType NodeType { get { return _type; } }
        public object RawValue { get { return _value; } }

        private JsonValue(JsonNodeType type, object value)
        {
            _type = type;
            _value = value;
        }

        public static JsonValue Null() { return new JsonValue(JsonNodeType.Null, null); }
        public static JsonValue FromBool(bool v) { return new JsonValue(JsonNodeType.Boolean, v); }
        public static JsonValue FromLong(long v) { return new JsonValue(JsonNodeType.Number, v); }
        public static JsonValue FromDouble(double v) { return new JsonValue(JsonNodeType.Number, v); }
        public static JsonValue FromString(string v)
        {
            return v == null ? Null() : new JsonValue(JsonNodeType.String, v);
        }

        public string AsString()
        {
            if (_type == JsonNodeType.Null || _value == null) return null;
            return Convert.ToString(_value, CultureInfo.InvariantCulture);
        }

        public bool AsBool(bool defaultValue)
        {
            if (_type == JsonNodeType.Boolean && _value is bool) return (bool)_value;
            return defaultValue;
        }

        public long AsLong(long defaultValue)
        {
            if (_type == JsonNodeType.Number && _value != null)
                return Convert.ToInt64(_value, CultureInfo.InvariantCulture);
            return defaultValue;
        }

        public override void WriteTo(StringBuilder sb, bool indented, int indentLevel)
        {
            switch (_type)
            {
                case JsonNodeType.Null:
                    sb.Append("null");
                    break;
                case JsonNodeType.Boolean:
                    sb.Append(((bool)_value) ? "true" : "false");
                    break;
                case JsonNodeType.Number:
                    if (_value is double)
                        sb.Append(((double)_value).ToString("R", CultureInfo.InvariantCulture));
                    else
                        sb.Append(Convert.ToString(_value, CultureInfo.InvariantCulture));
                    break;
                case JsonNodeType.String:
                    WriteEscapedString(sb, (string)_value);
                    break;
            }
        }

        public static void WriteEscapedString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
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
                        if (c < 0x20 || c > 0x7E)
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("X4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            sb.Append('"');
        }
    }

    public class JsonArray : JsonNode
    {
        public readonly List<JsonNode> Items = new List<JsonNode>();

        public override JsonNodeType NodeType { get { return JsonNodeType.Array; } }

        public override void WriteTo(StringBuilder sb, bool indented, int indentLevel)
        {
            if (Items.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            sb.Append('[');
            for (int i = 0; i < Items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (indented)
                {
                    sb.AppendLine();
                    WriteIndent(sb, indentLevel + 1);
                }
                Items[i].WriteTo(sb, indented, indentLevel + 1);
            }
            if (indented)
            {
                sb.AppendLine();
                WriteIndent(sb, indentLevel);
            }
            sb.Append(']');
        }
    }

    public class JsonProperty
    {
        public string Name;
        public JsonNode Value;

        public JsonProperty(string name, JsonNode value)
        {
            Name = name;
            Value = value;
        }
    }

    public class JsonObject : JsonNode
    {
        private readonly List<JsonProperty> _properties = new List<JsonProperty>();

        public override JsonNodeType NodeType { get { return JsonNodeType.Object; } }
        public List<JsonProperty> Properties { get { return _properties; } }

        public JsonNode Get(string name)
        {
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Name, name, StringComparison.Ordinal))
                    return _properties[i].Value;
            }
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return _properties[i].Value;
            }
            return null;
        }

        public JsonObject GetOrCreateObject(string name)
        {
            JsonObject existing = Get(name) as JsonObject;
            if (existing != null) return existing;
            JsonObject created = new JsonObject();
            Set(name, created);
            return created;
        }

        public void Set(string name, JsonNode value)
        {
            if (value == null) value = JsonValue.Null();
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Name, name, StringComparison.Ordinal))
                {
                    _properties[i].Value = value;
                    return;
                }
            }
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    _properties[i].Name = name;
                    _properties[i].Value = value;
                    return;
                }
            }
            _properties.Add(new JsonProperty(name, value));
        }

        /// <summary>
        /// Updates the key anywhere in the JSON object tree if found; otherwise sets it on this root object.
        /// Returns number of keys updated.
        /// </summary>
        public int SetRecursiveOrAddAtRoot(string key, JsonNode value)
        {
            int updated = UpdateExistingRecursive(key, value);
            if (updated == 0)
            {
                Set(key, value);
                return 1;
            }
            return updated;
        }

        private int UpdateExistingRecursive(string key, JsonNode value)
        {
            int count = 0;
            for (int i = 0; i < _properties.Count; i++)
            {
                if (string.Equals(_properties[i].Name, key, StringComparison.OrdinalIgnoreCase))
                {
                    _properties[i].Name = key;
                    _properties[i].Value = value ?? JsonValue.Null();
                    count++;
                }
                else
                {
                    JsonObject childObj = _properties[i].Value as JsonObject;
                    if (childObj != null)
                    {
                        count += childObj.UpdateExistingRecursive(key, value);
                    }
                    else
                    {
                        JsonArray childArr = _properties[i].Value as JsonArray;
                        if (childArr != null)
                        {
                            count += UpdateArrayRecursive(childArr, key, value);
                        }
                    }
                }
            }
            return count;
        }

        private static int UpdateArrayRecursive(JsonArray arr, string key, JsonNode value)
        {
            int count = 0;
            for (int i = 0; i < arr.Items.Count; i++)
            {
                JsonObject obj = arr.Items[i] as JsonObject;
                if (obj != null) count += obj.UpdateExistingRecursive(key, value);
            }
            return count;
        }

        public override void WriteTo(StringBuilder sb, bool indented, int indentLevel)
        {
            if (_properties.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            for (int i = 0; i < _properties.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (indented)
                {
                    sb.AppendLine();
                    WriteIndent(sb, indentLevel + 1);
                }
                JsonValue.WriteEscapedString(sb, _properties[i].Name);
                sb.Append(indented ? ": " : ":");
                _properties[i].Value.WriteTo(sb, indented, indentLevel + 1);
            }
            if (indented)
            {
                sb.AppendLine();
                WriteIndent(sb, indentLevel);
            }
            sb.Append('}');
        }
    }

    internal class JsonParser
    {
        private readonly string _json;
        private int _pos;

        public JsonParser(string json)
        {
            _json = json;
            _pos = 0;
            // Strip UTF-8 BOM if present
            if (_json.Length > 0 && _json[0] == '\uFEFF')
                _pos = 1;
        }

        public JsonNode ParseRoot()
        {
            SkipWhitespace();
            JsonNode node = ParseValue();
            SkipWhitespace();
            return node;
        }

        private JsonNode ParseValue()
        {
            SkipWhitespace();
            if (_pos >= _json.Length)
                throw new FormatException("Unexpected end of JSON input.");

            char c = _json[_pos];
            if (c == '{') return ParseObject();
            if (c == '[') return ParseArray();
            if (c == '"') return JsonValue.FromString(ParseString());
            if (c == 't' || c == 'f') return ParseBoolean();
            if (c == 'n') return ParseNull();
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();

            throw new FormatException("Unexpected character '" + c + "' at position " + _pos);
        }

        private JsonObject ParseObject()
        {
            Expect('{');
            JsonObject obj = new JsonObject();
            SkipWhitespace();
            if (_pos < _json.Length && _json[_pos] == '}')
            {
                _pos++;
                return obj;
            }

            while (true)
            {
                SkipWhitespace();
                string key = ParseString();
                SkipWhitespace();
                Expect(':');
                JsonNode val = ParseValue();
                obj.Set(key, val);

                SkipWhitespace();
                if (_pos < _json.Length && _json[_pos] == ',')
                {
                    _pos++;
                    continue;
                }
                Expect('}');
                break;
            }
            return obj;
        }

        private JsonArray ParseArray()
        {
            Expect('[');
            JsonArray arr = new JsonArray();
            SkipWhitespace();
            if (_pos < _json.Length && _json[_pos] == ']')
            {
                _pos++;
                return arr;
            }

            while (true)
            {
                arr.Items.Add(ParseValue());
                SkipWhitespace();
                if (_pos < _json.Length && _json[_pos] == ',')
                {
                    _pos++;
                    continue;
                }
                Expect(']');
                break;
            }
            return arr;
        }

        private string ParseString()
        {
            Expect('"');
            StringBuilder sb = new StringBuilder();
            while (_pos < _json.Length)
            {
                char c = _json[_pos++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    if (_pos >= _json.Length)
                        throw new FormatException("Unterminated escape sequence in JSON string.");
                    char esc = _json[_pos++];
                    switch (esc)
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
                            if (_pos + 4 > _json.Length)
                                throw new FormatException("Invalid unicode escape in JSON string.");
                            string hex = _json.Substring(_pos, 4);
                            int code = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            sb.Append((char)code);
                            _pos += 4;
                            break;
                        default:
                            throw new FormatException("Invalid escape '\\" + esc + "' in JSON string.");
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            throw new FormatException("Unterminated JSON string.");
        }

        private JsonValue ParseBoolean()
        {
            if (MatchLiteral("true")) return JsonValue.FromBool(true);
            if (MatchLiteral("false")) return JsonValue.FromBool(false);
            throw new FormatException("Invalid boolean literal at position " + _pos);
        }

        private JsonValue ParseNull()
        {
            if (MatchLiteral("null")) return JsonValue.Null();
            throw new FormatException("Invalid null literal at position " + _pos);
        }

        private JsonValue ParseNumber()
        {
            int start = _pos;
            bool isFloat = false;
            if (_json[_pos] == '-') _pos++;
            while (_pos < _json.Length)
            {
                char c = _json[_pos];
                if (c >= '0' && c <= '9')
                {
                    _pos++;
                }
                else if (c == '.' || c == 'e' || c == 'E' || c == '+' || c == '-')
                {
                    isFloat = true;
                    _pos++;
                }
                else
                {
                    break;
                }
            }

            string numStr = _json.Substring(start, _pos - start);
            if (!isFloat)
            {
                long l;
                if (long.TryParse(numStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                    return JsonValue.FromLong(l);
            }
            double d;
            if (double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                return JsonValue.FromDouble(d);

            throw new FormatException("Invalid JSON number '" + numStr + "'");
        }

        private bool MatchLiteral(string literal)
        {
            if (_pos + literal.Length > _json.Length) return false;
            for (int i = 0; i < literal.Length; i++)
            {
                if (_json[_pos + i] != literal[i]) return false;
            }
            _pos += literal.Length;
            return true;
        }

        private void Expect(char expected)
        {
            if (_pos >= _json.Length || _json[_pos] != expected)
                throw new FormatException("Expected '" + expected + "' at position " + _pos);
            _pos++;
        }

        private void SkipWhitespace()
        {
            while (_pos < _json.Length)
            {
                char c = _json[_pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    _pos++;
                else
                    break;
            }
        }
    }
}
