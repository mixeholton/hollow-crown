using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>Nell's passive: what a snare of hers does to who treads in it, and how much harder she strikes who cannot walk. Fixed for a whole life.</summary>
    public sealed class Snaring
    {
        public readonly AbilityDefinition Caught;
        public readonly float Held;

        public Snaring(AbilityDefinition caught, float held) => (Caught, Held) = (caught, held);
    }
}
