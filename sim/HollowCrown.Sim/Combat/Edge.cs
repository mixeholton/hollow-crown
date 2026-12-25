namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Rafe's passive (docs/BLUEPRINT.md §13): a sharp blade hits harder, up to <see cref="Bonus"/>, and every attack takes one
    /// of its <see cref="Blows"/> off. Left alone for <see cref="AfterTicks"/> it is ground again, whole in
    /// <see cref="GrindTicks"/>. The default is no passive.
    /// </summary>
    public readonly struct Edge
    {
        public readonly float Bonus;
        public readonly int Blows;
        public readonly long AfterTicks, GrindTicks;

        public Edge(float bonus, int blows, long afterTicks, long grindTicks)
        {
            Bonus = bonus;
            Blows = blows;
            AfterTicks = afterTicks;
            GrindTicks = grindTicks;
        }

        public bool IsAny => Bonus > 0f;
    }
}
