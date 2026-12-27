namespace HollowCrown.Sim.Setup
{
    /// <summary>What a player may ask of a practice match, by <see cref="Commands.CommandType.Practise"/>.</summary>
    public enum PracticeAsk : byte
    {
        /// <summary>One level more; the dummies rise with whoever is highest.</summary>
        Level,
        LastLevel,
        Gold,
        Health,
        /// <summary>Everything is ready again at once, and costs no mana.</summary>
        CooldownsOff,
        CooldownsOn,
        /// <summary>No more waves, and those on their way are gone.</summary>
        LeviesOff,
        LeviesOn,
        /// <summary>The dummies come to whoever asks: the other side in front, one's own behind.</summary>
        Gather,
        Last = Gather,
    }
}
