using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Data
{
    public enum JsonKind : byte { Null, Bool, Number, String, Array, Object }

    /// <summary>Bad JSON, or JSON that does not have the shape the loader expected.</summary>
    public sealed class JsonException : Exception
    {
        public JsonException(string message) : base(message) { }
    }

    /// <summary>
    /// One parsed JSON value. Content loading only (never in the tick), so it may allocate. Object properties keep
    /// their file order so error messages and exports are stable.
    /// </summary>
    public sealed class JsonValue
    {
        private static readonly IReadOnlyList<JsonValue> NoItems = new JsonValue[0];
        private static readonly IReadOnlyList<string> NoNames = new string[0];

        private readonly bool _bool;
        private readonly double _number;
        private readonly string? _string;
        private readonly List<JsonValue>? _items;
        private readonly List<string>? _names;
        private readonly Dictionary<string, JsonValue>? _properties;

        private JsonValue(JsonKind kind, bool b = false, double number = 0, string? s = null,
            List<JsonValue>? items = null, List<string>? names = null, Dictionary<string, JsonValue>? properties = null)
        {
            Kind = kind;
            _bool = b;
            _number = number;
            _string = s;
            _items = items;
            _names = names;
            _properties = properties;
        }

        internal static readonly JsonValue Null = new JsonValue(JsonKind.Null);
        internal static readonly JsonValue True = new JsonValue(JsonKind.Bool, b: true);
        internal static readonly JsonValue False = new JsonValue(JsonKind.Bool, b: false);
        internal static JsonValue FromNumber(double n) => new JsonValue(JsonKind.Number, number: n);
        internal static JsonValue FromString(string s) => new JsonValue(JsonKind.String, s: s);
        internal static JsonValue FromArray(List<JsonValue> items) => new JsonValue(JsonKind.Array, items: items);
        internal static JsonValue FromObject(List<string> names, Dictionary<string, JsonValue> properties) =>
            new JsonValue(JsonKind.Object, names: names, properties: properties);

        public JsonKind Kind { get; }

        public bool AsBool() => Expect(JsonKind.Bool)._bool;
        public double AsNumber() => Expect(JsonKind.Number)._number;
        public string AsString() => Expect(JsonKind.String)._string!;

        /// <summary>Array elements; empty for non-arrays.</summary>
        public IReadOnlyList<JsonValue> Items => (IReadOnlyList<JsonValue>?)_items ?? NoItems;

        /// <summary>Object property names in file order; empty for non-objects.</summary>
        public IReadOnlyList<string> PropertyNames => (IReadOnlyList<string>?)_names ?? NoNames;

        /// <summary>A required property. Throws if this is not an object or the property is missing.</summary>
        public JsonValue this[string name]
        {
            get
            {
                if (TryGet(name, out JsonValue? value)) return value!;
                throw new JsonException($"Missing property \"{name}\".");
            }
        }

        /// <summary>An optional property.</summary>
        public bool TryGet(string name, out JsonValue? value)
        {
            value = null;
            Expect(JsonKind.Object);
            return _properties!.TryGetValue(name, out value);
        }

        private JsonValue Expect(JsonKind kind)
        {
            if (Kind != kind) throw new JsonException($"Expected {kind} but found {Kind}.");
            return this;
        }

        public override string ToString() => Kind switch
        {
            JsonKind.Null => "null",
            JsonKind.Bool => _bool ? "true" : "false",
            JsonKind.Number => _number.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            JsonKind.String => $"\"{_string}\"",
            JsonKind.Array => $"[{Items.Count} items]",
            _ => $"{{{PropertyNames.Count} properties}}",
        };
    }
}
