using HollowCrown.Sim.Combat;

namespace HollowCrown.Sim.Units
{
    /// <summary>When Wilmot digs again of himself (<see cref="Combat.Burial"/>). Hashed.</summary>
    public sealed class BurialState
    {
        public Burial? Rule { get; internal set; }
        public long NextAt { get; internal set; }

        internal void Clear()
        {
            Rule = null;
            NextAt = 0;
        }
    }
}
