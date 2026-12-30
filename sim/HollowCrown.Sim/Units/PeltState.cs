using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>What Hedda carries over her shoulder: the skin of the kind of beast she killed last.</summary>
    public enum Pelt : byte { Homespun, Wolf, Stone, Raven, Boar }

    /// <summary>What each of her pelts does when she puts it on; one ability for each <see cref="Pelt"/>.</summary>
    public sealed class PeltRule
    {
        public const int Kinds = 5;

        private readonly AbilityDefinition[] _wears;

        public PeltRule(AbilityDefinition[] wears) => _wears = wears;

        public AbilityDefinition this[Pelt pelt] => _wears[(int)pelt];

        /// <summary>Whose skin that is: hounds are wolves of a kind, and nobody skins a Gaoler.</summary>
        public static Pelt Of(string archetype) => archetype switch
        {
            "monster.wolf_alpha" or "monster.wolf" => Pelt.Wolf,
            "monster.stone_golem" => Pelt.Stone,
            "monster.raven" => Pelt.Raven,
            "monster.bog_boar" or "monster.hollow_hart" => Pelt.Boar,
            _ => archetype.EndsWith("_hound", System.StringComparison.Ordinal) ? Pelt.Wolf : Pelt.Homespun,
        };
    }

    /// <summary>Hedda's pelt. No rule for everyone else. She keeps it when she dies. Hashed.</summary>
    public sealed class PeltState
    {
        public PeltRule? Rule { get; internal set; }
        public Pelt Carried { get; internal set; }

        internal void Clear()
        {
            Rule = null;
            Carried = Pelt.Homespun;
        }
    }
}
