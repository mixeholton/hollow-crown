using System.Collections.Generic;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Extra effect amount from the caster's stats, e.g. <c>"scaling": { "abilityPower": 0.6 }</c> adds 60% of
    /// ability power. Keys are stat names starting lowercase.
    /// </summary>
    public sealed class Scaling
    {
        public static readonly Scaling None = new Scaling(new StatId[0], new float[0]);

        private readonly StatId[] _stats;
        private readonly float[] _ratios;

        private Scaling(StatId[] stats, float[] ratios)
        {
            _stats = stats;
            _ratios = ratios;
        }

        public int Count => _stats.Length;
        public StatId Stat(int index) => _stats[index];
        public float Ratio(int index) => _ratios[index];

        public float From(UnitStats stats)
        {
            float total = 0f;
            for (int i = 0; i < _stats.Length; i++) total += _ratios[i] * stats.Get(_stats[i]);
            return total;
        }

        public static Scaling Read(ObjectReader owner)
        {
            ObjectReader? r = owner.OptionalObject("scaling");
            if (r == null || !r.IsObject) return None;

            var stats = new List<StatId>();
            var ratios = new List<float>();
            foreach (string key in r.PropertyNames)
            {
                float ratio = r.RequireFloat(key);
                if (TryStatFromKey(key, out StatId stat))
                {
                    stats.Add(stat);
                    ratios.Add(ratio);
                }
                else
                {
                    r.Error($"unknown stat \"{key}\" (use names like abilityPower, attackDamage, maxHealth)");
                }
            }
            return new Scaling(stats.ToArray(), ratios.ToArray());
        }

        internal static bool TryStatFromKey(string key, out StatId stat)
        {
            foreach (StatId candidate in (StatId[])System.Enum.GetValues(typeof(StatId)))
            {
                string name = candidate.ToString();
                if (key.Length == name.Length && char.ToLowerInvariant(name[0]) == key[0] &&
                    string.CompareOrdinal(name, 1, key, 1, name.Length - 1) == 0)
                {
                    stat = candidate;
                    return true;
                }
            }
            stat = default;
            return false;
        }
    }
}
