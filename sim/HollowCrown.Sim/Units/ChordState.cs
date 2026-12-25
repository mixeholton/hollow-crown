namespace HollowCrown.Sim.Units
{
    /// <summary>One of the notes of Cecily's organ: each of her first three abilities is one.</summary>
    public enum OrganNote : byte { None, Low, Middle, High }

    /// <summary>The notes Cecily has played since her last chord, three at most: a fourth drives the first out. Hashed.</summary>
    public sealed class ChordState
    {
        public const int Room = 3;

        public OrganNote First { get; private set; }
        public OrganNote Second { get; private set; }
        public OrganNote Third { get; private set; }

        public int Count => First == OrganNote.None ? 0 : Second == OrganNote.None ? 1 : Third == OrganNote.None ? 2 : Room;

        public int Of(OrganNote note) => (First == note ? 1 : 0) + (Second == note ? 1 : 0) + (Third == note ? 1 : 0);

        internal void Play(OrganNote note)
        {
            if (Count == Room) (First, Second, Third) = (Second, Third, note);
            else if (Count == 2) Third = note;
            else if (Count == 1) Second = note;
            else First = note;
        }

        internal void Clear() => First = Second = Third = OrganNote.None;
    }
}
