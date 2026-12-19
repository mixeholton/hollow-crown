using System;
using System.Collections.Generic;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Maps the "type" names used in ability JSON to the code that reads each kind of effect.</summary>
    public sealed class EffectRegistry
    {
        private readonly Dictionary<string, Func<ObjectReader, IEffect>> _parsers =
            new Dictionary<string, Func<ObjectReader, IEffect>>(StringComparer.Ordinal);

        public void Register(string type, Func<ObjectReader, IEffect> parser)
        {
            if (_parsers.ContainsKey(type)) throw new ArgumentException($"Effect type \"{type}\" is already registered.");
            _parsers.Add(type, parser ?? throw new ArgumentNullException(nameof(parser)));
        }

        /// <summary>
        /// Reads the effect array <paramref name="name"/> of <paramref name="owner"/> (an ability's "effects", or a
        /// nested list such as a projectile's "onHit"). Problems are reported to the owner's error list.
        /// </summary>
        public IEffect[] ParseList(ObjectReader owner, string name)
        {
            IReadOnlyList<JsonValue> items = owner.RequireArray(name);
            var effects = new List<IEffect>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                IEffect? effect = Parse(owner.Child(items[i], $"{owner.Path}.{name}[{i}]"));
                if (effect != null) effects.Add(effect);
            }
            return effects.ToArray();
        }

        /// <summary>Reads one effect object; reports problems to the reader and returns null if it cannot.</summary>
        internal IEffect? Parse(ObjectReader reader)
        {
            string type = reader.RequireString("type");
            if (type.Length == 0) return null;
            if (!_parsers.TryGetValue(type, out var parser))
            {
                reader.Error($"unknown effect type \"{type}\"");
                return null;
            }
            IEffect effect = parser(reader);
            reader.ReportUnknownProperties();
            return effect;
        }
    }
}
