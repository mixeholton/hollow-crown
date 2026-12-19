using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>What a unit is currently trying to do.</summary>
    public enum OrderType : byte
    {
        None = 0,
        Move,
    }

    /// <summary>A unit's current intent, set by commands or AI and carried out by later systems.</summary>
    public readonly struct UnitOrder
    {
        public static readonly UnitOrder None = default;

        public readonly OrderType Type;
        public readonly Vec2 Point;

        private UnitOrder(OrderType type, Vec2 point)
        {
            Type = type;
            Point = point;
        }

        public static UnitOrder MoveTo(Vec2 point) => new UnitOrder(OrderType.Move, point);

        public override string ToString() => Type == OrderType.None ? "None" : $"{Type} {Point}";
    }
}
