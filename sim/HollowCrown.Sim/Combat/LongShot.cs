namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Gawen's passive (docs/BLUEPRINT.md §13): an arrow loosed from further away hits harder, <see cref="PerMetre"/>
    /// more for each metre beyond <see cref="From"/>, at most <see cref="Max"/>. Measured edge to edge, as attack
    /// range is, when the arrow leaves the bow. The default is no passive.
    /// </summary>
    public readonly struct LongShot
    {
        public readonly float From;
        public readonly float PerMetre;
        public readonly float Max;

        public LongShot(float from, float perMetre, float max)
        {
            From = from;
            PerMetre = perMetre;
            Max = max;
        }

        /// <summary>What to multiply an attack's damage by over <paramref name="distance"/> metres.</summary>
        public float Multiplier(float distance)
        {
            float more = (distance - From) * PerMetre;
            return more <= 0f ? 1f : 1f + System.Math.Min(more, Max);
        }
    }
}
