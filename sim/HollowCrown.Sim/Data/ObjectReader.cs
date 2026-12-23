using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Data
{
    /// <summary>
    /// Reads one JSON object of game content and collects every problem instead of stopping at the first, so a
    /// designer sees all mistakes at once. Readers made from the same root share their error list and their list of
    /// ranked values (which the ability loader checks against the ability's max rank).
    /// </summary>
    public sealed class ObjectReader
    {
        private readonly JsonValue _object;
        private readonly List<string> _errors;
        private readonly List<(string Path, int Length)> _rankedLog;
        private readonly HashSet<string> _used = new HashSet<string>();

        public ObjectReader(JsonValue value, string path, List<string> errors)
            : this(value, path, errors, new List<(string, int)>()) { }

        private ObjectReader(JsonValue value, string path, List<string> errors, List<(string, int)> rankedLog)
        {
            _object = value;
            Path = path;
            _errors = errors;
            _rankedLog = rankedLog;
            if (value.Kind != JsonKind.Object) Error($"expected an object but found {value.Kind}");
        }

        /// <summary>Where this object is, for error messages, e.g. "mason.raise_wall.effects[1]".</summary>
        public string Path { get; set; }

        public bool IsObject => _object.Kind == JsonKind.Object;

        public IReadOnlyList<(string Path, int Length)> RankedValuesRead => _rankedLog;

        public void Error(string message) => _errors.Add($"{Path}: {message}");

        public bool Has(string name) => IsObject && _object.TryGet(name, out _);

        public string RequireString(string name) => Get(name, required: true, JsonKind.String)?.AsString() ?? "";

        public string OptionalString(string name, string fallback) =>
            Get(name, required: false, JsonKind.String)?.AsString() ?? fallback;

        public float RequireFloat(string name) => ToFloat(name, Get(name, required: true, JsonKind.Number), 0f);

        public float OptionalFloat(string name, float fallback) =>
            ToFloat(name, Get(name, required: false, JsonKind.Number), fallback);

        public int OptionalInt(string name, int fallback)
        {
            JsonValue? v = Get(name, required: false, JsonKind.Number);
            if (v == null) return fallback;
            double d = v.AsNumber();
            if (d != Math.Floor(d) || d < int.MinValue || d > int.MaxValue)
            {
                Error($"\"{name}\" must be a whole number");
                return fallback;
            }
            return (int)d;
        }

        public bool OptionalBool(string name, bool fallback) => Get(name, required: false, JsonKind.Bool)?.AsBool() ?? fallback;

        public RankedValue RequireRanked(string name) => ReadRanked(name, required: true, fallback: 0f);

        public RankedValue OptionalRanked(string name, float fallback) => ReadRanked(name, required: false, fallback);

        /// <summary>Exact, case-sensitive enum name (e.g. "Magic"); reports the allowed names if wrong.</summary>
        public T RequireEnum<T>(string name) where T : struct, Enum => ReadEnum<T>(name, required: true, default);

        public T OptionalEnum<T>(string name, T fallback) where T : struct, Enum => ReadEnum<T>(name, required: false, fallback);

        public ObjectReader? OptionalObject(string name)
        {
            JsonValue? v = Get(name, required: false, JsonKind.Object);
            return v == null ? null : new ObjectReader(v, $"{Path}.{name}", _errors, _rankedLog);
        }

        /// <summary>Property names of this object in file order.</summary>
        public IReadOnlyList<string> PropertyNames => IsObject ? _object.PropertyNames : Array.Empty<string>();

        public ObjectReader? RequireObject(string name)
        {
            JsonValue? v = Get(name, required: true, JsonKind.Object);
            return v == null ? null : new ObjectReader(v, $"{Path}.{name}", _errors, _rankedLog);
        }

        public IReadOnlyList<JsonValue> RequireArray(string name) =>
            Get(name, required: true, JsonKind.Array)?.Items ?? Array.Empty<JsonValue>();

        /// <summary>A reader for an element of an array property, sharing this reader's error and ranked lists.</summary>
        public ObjectReader Child(JsonValue value, string path) => new ObjectReader(value, path, _errors, _rankedLog);

        /// <summary>Reports every property that was never read: almost always a typo.</summary>
        public void ReportUnknownProperties()
        {
            if (!IsObject) return;
            foreach (string name in _object.PropertyNames)
                if (!_used.Contains(name)) Error($"unknown property \"{name}\"");
        }

        private T ReadEnum<T>(string name, bool required, T fallback) where T : struct, Enum
        {
            JsonValue? v = Get(name, required, JsonKind.String);
            if (v == null) return fallback;
            string text = v.AsString();
            foreach (string candidate in Enum.GetNames(typeof(T)))
                if (candidate == text) return (T)Enum.Parse(typeof(T), text);
            Error($"\"{name}\" has unknown value \"{text}\" (use {string.Join(", ", Enum.GetNames(typeof(T)))})");
            return fallback;
        }

        private RankedValue ReadRanked(string name, bool required, float fallback)
        {
            JsonValue? v = Get(name, required, expected: null);
            if (v == null) return RankedValue.Constant(fallback);

            if (v.Kind == JsonKind.Number)
            {
                _rankedLog.Add(($"{Path}.{name}", 1));
                return RankedValue.Constant(ToFloat(name, v, fallback));
            }

            if (v.Kind == JsonKind.Array && v.Items.Count > 0)
            {
                var values = new float[v.Items.Count];
                for (int i = 0; i < values.Length; i++)
                {
                    if (v.Items[i].Kind != JsonKind.Number)
                    {
                        Error($"\"{name}\"[{i}] must be a number");
                        return RankedValue.Constant(fallback);
                    }
                    values[i] = ToFloat(name, v.Items[i], fallback);
                }
                _rankedLog.Add(($"{Path}.{name}", values.Length));
                return new RankedValue(values);
            }

            Error($"\"{name}\" must be a number or a non-empty array of numbers");
            return RankedValue.Constant(fallback);
        }

        private JsonValue? Get(string name, bool required, JsonKind? expected)
        {
            if (!IsObject) return null;
            _used.Add(name);
            if (!_object.TryGet(name, out JsonValue? value))
            {
                if (required) Error($"missing \"{name}\"");
                return null;
            }
            if (expected.HasValue && value!.Kind != expected.Value)
            {
                Error($"\"{name}\" must be {expected.Value} but is {value.Kind}");
                return null;
            }
            return value;
        }

        private float ToFloat(string name, JsonValue? v, float fallback)
        {
            if (v == null) return fallback;
            double d = v.AsNumber();
            if (d > float.MaxValue || d < -float.MaxValue)
            {
                Error($"\"{name}\" is out of range");
                return fallback;
            }
            return (float)d;
        }
    }
}
