using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// A plain reckoning of how much a Claimant would deal with some pieces of an advice against an armor or resist:
    /// only good for comparing one piece with another in the same place (<see cref="BuildAdvisor"/>). Pieces that grow
    /// count as half grown.
    /// </summary>
    internal readonly struct Reckoning
    {
        /// <summary>What an ability deals by itself at a middling rank, and the share of ability power it adds.</summary>
        private const float AbilityBase = 180f, AbilityShare = 0.6f;

        private readonly StatId _harm;
        private readonly float _attack, _swift, _defence;

        /// <param name="harm">Attack damage or ability power: what it lives by.</param>
        /// <param name="attack">Its own attack damage.</param>
        /// <param name="swift">How much of what it deals comes with attack speed, 0 to 1; the rest comes with haste.</param>
        public Reckoning(StatId harm, float attack, float swift, float defence)
        {
            _harm = harm;
            _attack = attack;
            _swift = swift;
            _defence = defence;
        }

        /// <summary>With the first <paramref name="count"/> pieces and <paramref name="also"/>.</summary>
        public float Deals(BuildAdvice build, int count, RegaliaDefinition also)
        {
            bool blade = _harm == StatId.AttackDamage;
            float power = blade ? _attack : AbilityBase, speed = 0f, haste = 0f, pierce = 0f;
            for (int i = 0; i <= count; i++)
            {
                RegaliaDefinition piece = i < count ? build[i] : also;
                float gives = Of(piece.FlatStats, piece.FlatValues, _harm) + Of(piece.GrowthStats, piece.GrowthValues, _harm) * piece.GrowsMost / 2f;
                power += blade ? gives : gives * AbilityShare;
                speed += Of(piece.PercentStats, piece.PercentValues, StatId.AttackSpeed);
                haste += Of(piece.FlatStats, piece.FlatValues, StatId.AbilityHaste) / 100f;
                pierce += Of(piece.FlatStats, piece.FlatValues, blade ? StatId.ArmorPierce : StatId.ResistPierce) / 100f;
            }
            return power * (1f + _swift * speed) * (1f + (1f - _swift) * haste) * CombatService.Mitigation(_defence * (1f - System.Math.Min(pierce, CombatService.MostPierced)));
        }

        internal static float Of(StatId[] stats, float[] values, StatId stat)
        {
            for (int i = 0; i < stats.Length; i++) if (stats[i] == stat) return values[i];
            return 0f;
        }
    }
}
