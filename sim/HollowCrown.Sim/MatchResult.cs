namespace HollowCrown.Sim
{
    /// <summary>How a match stands. Set once by <see cref="Structures.StructureRulesSystem"/> and never changed again.</summary>
    public enum MatchResult : byte
    {
        Ongoing,
        Team1Won,
        Team2Won,
        /// <summary>Both Thrones fell on the same tick.</summary>
        Draw,
    }
}
