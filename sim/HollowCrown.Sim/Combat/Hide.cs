using System;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Bram's thick hide (his passive, docs/BLUEPRINT.md §13): every physical blow by an enemy loses the same few points after
    /// armour, but never more than a share of itself. Many small blows hardly mark him; one great one goes through. Most 0: no hide.
    /// </summary>
    public readonly struct Hide
    {
        public readonly float Flat, PerLevel, Most;

        public Hide(float flat, float perLevel, float most)
        {
            Flat = flat;
            PerLevel = perLevel;
            Most = most;
        }

        /// <summary>What of the blow gets through at this level.</summary>
        public float Through(float blow, int level) => blow - Math.Min(Flat + PerLevel * (level - 1), Most * blow);
    }
}
