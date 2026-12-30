using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Items
{
    /// <summary>What a piece of Regalia is for: its shelf in the shop.</summary>
    public enum RegaliaKind : byte
    {
        /// <summary>Cheap, and what the others are made of. As many of one as one likes.</summary>
        Part,
        /// <summary>Attack damage and attack speed.</summary>
        Blade,
        /// <summary>Ability power and mana.</summary>
        Candle,
        /// <summary>Health, armor and resist.</summary>
        Guard,
        /// <summary>For those who help: haste and regeneration.</summary>
        Aid,
        /// <summary>For the hunter alone, one piece at a time (<see cref="Hunting"/>).</summary>
        Hunt,
        /// <summary>One has two feet: one pair at a time, whichever.</summary>
        Boots,
        /// <summary>Drunk where it is bought: works for a time and takes no slot.</summary>
        Draught,
        /// <summary>Carried apart, in a slot of its own kind, and set down (<see cref="Devices.DeviceDefinition"/>).</summary>
        Device,
    }

    /// <summary>What a piece that grows grows with.</summary>
    public enum GrowsWith : byte
    {
        Nothing,
        /// <summary>Every Levy or monster its owner strikes down.</summary>
        Blows,
        /// <summary>Every enemy Claimant whose fall its owner has the kill or an assist of.</summary>
        Falls,
        /// <summary>Every whole minute it is held, alive or fallen.</summary>
        Minutes,
        /// <summary>Every time its owner harms an enemy Claimant or is harmed by one, once in a while (<see cref="RegaliaGrowth.DuelEverySeconds"/>).</summary>
        Duels,
        /// <summary>Every camp whose last monster falls to its owner, or to one of its side with its owner near by.</summary>
        Camps,
    }

    /// <summary>One piece of Regalia (an item), from content/regalia/regalia.json.</summary>
    public sealed class RegaliaDefinition
    {
        public string Id = "";
        /// <summary>Position in the catalogue: what <c>Command.Buy</c> carries and the state hash records.</summary>
        public int Index;
        public RegaliaKind Kind;
        /// <summary>Full price. Owned components count toward it and are used up.</summary>
        public int Cost;
        public RegaliaDefinition[] Components = System.Array.Empty<RegaliaDefinition>();
        public StatId[] FlatStats = System.Array.Empty<StatId>();
        public float[] FlatValues = System.Array.Empty<float>();
        public StatId[] PercentStats = System.Array.Empty<StatId>();
        public float[] PercentValues = System.Array.Empty<float>();

        /// <summary>The level it is sold from; 0 for from the start.</summary>
        public int FromLevel;
        /// <summary>How long a draught works; 0 for all else.</summary>
        public int LastsTicks;

        /// <summary>The share more gold and experience its owner gets for a monster.</summary>
        public float MonsterBounty;

        /// <summary>The share of max health it gives back each second out of a fight; 0 for nearly all (<see cref="Healing"/>).</summary>
        public float Rests;
        /// <summary>The share of max health it gives back when its owner is nearly down; 0 for nearly all.</summary>
        public float Rallies;

        /// <summary>The share by which healing is less, for a while, for whoever its owner harms; 0 for nearly all (<see cref="Festering"/>).</summary>
        public float Festers;
        /// <summary>The same for whoever strikes its owner with an attack.</summary>
        public float FestersBack;

        /// <summary>The share of its owner's max health that is attack damage, and twice so much ability power; 0 for nearly all (<see cref="Items.Brawn"/>).</summary>
        public float Brawn;

        /// <summary>The share of its target's max health a blow of its owner takes besides; 0 for nearly all (<see cref="Biting"/>).</summary>
        public float BiteShare;
        public BitesWith Bites;
        /// <summary>How long after a bite it waits for the next; 0 for not at all.</summary>
        public long BiteEveryTicks;

        /// <summary>What it is once set down; null for all else.</summary>
        public Devices.DeviceDefinition? Device { get; internal set; }
        internal string DeviceId = "";

        public GrowsWith Grows;
        /// <summary>How many times it grows at most.</summary>
        public int GrowsMost;
        /// <summary>What it gains each time, flat.</summary>
        public StatId[] GrowthStats = System.Array.Empty<StatId>();
        public float[] GrowthValues = System.Array.Empty<float>();

        /// <summary>
        /// Whether one who holds <paramref name="other"/> may not have this too: a second of the same finished piece,
        /// a second pair of boots or a second piece of the hunt. Parts are held as often as one likes.
        /// </summary>
        public bool Excludes(RegaliaDefinition other) =>
            IsOneOfItsKind ? other.Kind == Kind : Kind != RegaliaKind.Part && other == this;

        /// <summary>Of its kind one holds a single piece, whichever, and hands it in for another.</summary>
        public bool IsOneOfItsKind => Kind == RegaliaKind.Boots || Kind == RegaliaKind.Hunt;
    }

    /// <summary>
    /// The pieces that answer what enemies do (<see cref="BuildAdvisor"/>): against physical and against magic damage, on
    /// the body and on the feet, against high armor and resist, and for one that keeps falling. Null where content names none.
    /// </summary>
    public sealed class RegaliaAnswers
    {
        public RegaliaDefinition? Armor, Resist, ArmorBoots, ResistBoots, ArmorPierce, ResistPierce, SavesBlade, SavesCandle;
    }
}
