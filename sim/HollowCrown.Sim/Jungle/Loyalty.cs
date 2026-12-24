using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>
    /// The King's Hound follows whoever put it down (docs/BLUEPRINT.md §13). Each time it falls, the team whose hand it
    /// was gets one gift more, for the rest of the match: every Claimant of the team, living or dead, hits harder and
    /// can take more. Gifts past <see cref="LoyaltyRules.Most"/> are counted but worth nothing. Hashed.
    /// </summary>
    public sealed class Loyalty
    {
        /// <summary>The most a team is told it has.</summary>
        public const int MostCounted = 15;

        private readonly LoyaltyRules _rules;
        private readonly int[] _gifts = new int[3];

        internal Loyalty(LoyaltyRules rules, ModifierSource source)
        {
            _rules = rules;
            Source = source;
        }

        public ModifierSource Source { get; }

        /// <summary>How many gifts <paramref name="team"/> has.</summary>
        public int Of(TeamId team) => _gifts[(int)team];

        internal void Grant(World world, TeamId team, int gifts)
        {
            if ((team != TeamId.Team1 && team != TeamId.Team2) || gifts <= 0) return;
            int before = System.Math.Min(_rules.Most, _gifts[(int)team]);
            _gifts[(int)team] = System.Math.Min(MostCounted, _gifts[(int)team] + gifts);
            int now = System.Math.Min(_rules.Most, _gifts[(int)team]);
            if (now == before) return;
            foreach (Unit u in world.Units)
                if (u.Team == team && u.Role == UnitRole.Claimant) Apply(u, now);
        }

        private void Apply(Unit u, int gifts)
        {
            float old = u.Stats.Get(StatId.MaxHealth);
            u.Stats.RemoveSource(Source);
            u.Stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.PercentAdd, gifts * _rules.Power, Source));
            u.Stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentAdd, gifts * _rules.Power, Source));
            u.Stats.AddModifier(new StatModifier(StatId.MaxHealth, ModifierKind.PercentAdd, gifts * _rules.Health, Source));
            // What it gains is full, as at a level-up.
            if (!u.IsDead) u.Health += System.Math.Max(0f, u.Stats.Get(StatId.MaxHealth) - old);
        }
    }
}
