using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>What an ability can bring onto the field as a unit of its own.</summary>
    public enum SummonKind : byte
    {
        None,
        /// <summary>Maud's: runs at what she strikes and gnaws it.</summary>
        Rat,
        /// <summary>Perrin's: stands still, and a beam of his that meets it leaps on.</summary>
        Glass,
        /// <summary>Emeric's: stands still, and his lightning runs along the lines between them.</summary>
        Rod,
        /// <summary>Wilmot's: an open grave; the first enemy Claimant to set foot in it falls in.</summary>
        Grave,
        /// <summary>Fulk's: sits on whom he loosed it at, sees for him, and strikes with him.</summary>
        Hawk,
        /// <summary>Beatrice's: mends the first hurt friend to come by, and is spoiled by the first enemy.</summary>
        Loaf,
        /// <summary>Griselda's: stands on the side of the enemy it is made after, who feels what strikes it.</summary>
        Doll,
        /// <summary>Nell's: a loop of wire the enemy does not see, that holds the first of them to tread in it.</summary>
        Snare,
        /// <summary>Mags's: sits where she sends it and says her abilities after her from there.</summary>
        Magpie,
    }

    /// <summary>What every one of a kind has, whoever brought it: server, wire and client go by it.</summary>
    public static class SummonKinds
    {
        public const string Rat = "summon.rat", Glass = "summon.glass", Rod = "summon.rod", Grave = "summon.grave", Hawk = "summon.hawk", Loaf = "summon.loaf", Doll = "summon.doll", Snare = "summon.snare", Magpie = "summon.magpie";

        /// <summary>The archetypes, for the wire to number.</summary>
        public static readonly string[] Ids = { Rat, Glass, Rod, Grave, Hawk, Loaf, Doll, Snare, Magpie };

        public static string Id(SummonKind kind) => kind switch
        {
            SummonKind.Rat => Rat,
            SummonKind.Glass => Glass,
            SummonKind.Rod => Rod,
            SummonKind.Grave => Grave,
            SummonKind.Hawk => Hawk,
            SummonKind.Loaf => Loaf,
            SummonKind.Doll => Doll,
            SummonKind.Snare => Snare,
            SummonKind.Magpie => Magpie,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        public static SummonKind Of(string id) => id switch
        {
            Rat => SummonKind.Rat,
            Glass => SummonKind.Glass,
            Rod => SummonKind.Rod,
            Grave => SummonKind.Grave,
            Hawk => SummonKind.Hawk,
            Loaf => SummonKind.Loaf,
            Doll => SummonKind.Doll,
            Snare => SummonKind.Snare,
            Magpie => SummonKind.Magpie,
            _ => SummonKind.None,
        };

        /// <summary>Stands where it is put until its time is up or it has been struck so many times; the others run.</summary>
        public static bool Stands(SummonKind kind) => kind == SummonKind.Glass || kind == SummonKind.Rod || kind == SummonKind.Grave || kind == SummonKind.Loaf || kind == SummonKind.Doll || kind == SummonKind.Snare || kind == SummonKind.Magpie;

        /// <summary>A thing rather than a creature: struck so many times it is gone, and it is in nobody's way.</summary>
        public static bool IsDevice(SummonKind kind) => Stands(kind) || kind == SummonKind.Hawk;

        /// <summary>Metres.</summary>
        public static float Radius(SummonKind kind) => kind switch { SummonKind.Rat => 0.3f, SummonKind.Rod => 0.35f, SummonKind.Grave => 0.6f, SummonKind.Hawk => 0.3f, SummonKind.Loaf => 0.3f, SummonKind.Snare => 0.3f, SummonKind.Magpie => 0.35f, _ => 0.4f };
        public static float AttackRange(SummonKind kind) => kind == SummonKind.Rat ? 0.6f : 0f;
    }

    /// <summary>Whose creature or thing a unit is, and until when. Hashed.</summary>
    public struct SummonState
    {
        public SummonKind Kind { get; internal set; }
        public UnitId Owner { get; internal set; }
        /// <summary>Tick on which it was brought.</summary>
        public long SinceTick { get; internal set; }
        /// <summary>First tick on which it is gone.</summary>
        public long EndTick { get; internal set; }
        /// <summary>What it was let out at; none for one that was not.</summary>
        public UnitId Quarry { get; internal set; }
        /// <summary>The ability that brought it: its bites are told as that one's. Not hashed.</summary>
        public string Ability { get; internal set; }

        public bool IsActive => Kind != SummonKind.None;
    }
}
