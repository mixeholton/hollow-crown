namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Osric's passive (docs/BLUEPRINT.md §13): every attack that lands heats his iron by one, up to <see cref="Most"/>; then it
    /// is white hot. Left alone for <see cref="AfterTicks"/> it cools by one a second. The default is no passive.
    /// </summary>
    public readonly struct Heat
    {
        public readonly int Most;
        public readonly long AfterTicks;

        public Heat(int most, long afterTicks)
        {
            Most = most;
            AfterTicks = afterTicks;
        }
    }
}
