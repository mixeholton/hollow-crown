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
