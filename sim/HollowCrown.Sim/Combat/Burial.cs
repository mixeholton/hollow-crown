using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Wilmot's passive (docs/BLUEPRINT.md §13): where someone dies within <see cref="Within"/> metres of him he digs a grave, once
    /// every <see cref="EveryTicks"/>; and what befalls the enemy who steps into any of his.
    /// </summary>
    public sealed class Burial
    {
        public readonly AbilityDefinition Dig, Fall;
        public readonly float Within;
        public readonly long EveryTicks;

        public Burial(AbilityDefinition dig, AbilityDefinition fall, float within, long everyTicks)
        {
            Dig = dig;
            Fall = fall;
            Within = within;
            EveryTicks = everyTicks;
        }
    }
}
