using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>How an ability key casts (docs/BLUEPRINT.md §6, feel item 4), chosen per key.</summary>
    public enum CastMode : byte
    {
        /// <summary>The key aims; a left click casts; a right click cancels (and moves).</summary>
        Normal,
        /// <summary>The key aims while held; letting go casts at the cursor.</summary>
        QuickWithIndicator,
        /// <summary>The key casts at the cursor at once.</summary>
        Quick,
    }

    public enum MarkerKind : byte
    {
        None,
        Move,
        Attack,
        AttackMove,
        /// <summary>To the Crown lying on the ground, to take it.</summary>
        Claim,
    }

    /// <summary>Where the last order click went, for the view to show at once; a new <see cref="Serial"/> is a new click.</summary>
    public readonly struct ClickMarker
    {
        public readonly Vec2 Point;
        public readonly MarkerKind Kind;
        public readonly UnitId Target;
        public readonly int Serial;

        public ClickMarker(Vec2 point, MarkerKind kind, UnitId target, int serial)
        {
            Point = point;
            Kind = kind;
            Target = target;
            Serial = serial;
        }
    }

    /// <summary>What a key, or the click that ends an aim, was to bring about.</summary>
    public enum AskedFor : byte
    {
        Nothing,
        /// <summary>To aim an ability: a click will cast it.</summary>
        Aim,
        /// <summary>To cast an ability.</summary>
        Cast,
        /// <summary>To cast an ability for allies at oneself.</summary>
        CastAtSelf,
        /// <summary>To cast an ability with nothing under the pointer that it can be cast at: no command was sent.</summary>
        CastAtNothing,
        /// <summary>A skill point into an ability.</summary>
        Rank,
        Recall,
    }

    /// <summary>The last thing the player asked for with a key; a new <see cref="Serial"/> is a new press.</summary>
    public readonly struct Asked
    {
        public readonly AskedFor What;
        /// <summary>The ability; −1 for none.</summary>
        public readonly int Slot;
        public readonly int Serial;

        public Asked(AskedFor what, int slot, int serial)
        {
            What = what;
            Slot = slot;
            Serial = serial;
        }
    }

    /// <summary>The unit under the cursor (as drawn), or none.</summary>
    public readonly struct Pointed
    {
        public static readonly Pointed None = default;

        public readonly UnitId Id;
        public readonly TeamId Team;
        public readonly Vec2 Position;

        public Pointed(UnitId id, TeamId team, Vec2 position)
        {
            Id = id;
            Team = team;
            Position = position;
        }

        public bool IsUnit => !Id.IsNone;
    }
}
