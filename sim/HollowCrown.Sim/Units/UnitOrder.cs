using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>What a unit is currently trying to do.</summary>
    public enum OrderType : byte
    {
        None = 0,
        Move,
        Attack,
    }

    /// <summary>A unit's current intent, set by commands or AI and carried out by later systems.</summary>
    public readonly struct UnitOrder
    {
        public static readonly UnitOrder None = default;

        public readonly OrderType Type;
        public readonly Vec2 Point;
        public readonly UnitId Target;

        private UnitOrder(OrderType type, Vec2 point, UnitId target)
        {
            Type = type;
            Point = point;
            Target = target;
        }

        public static UnitOrder MoveTo(Vec2 point) => new UnitOrder(OrderType.Move, point, UnitId.None);
        public static UnitOrder AttackUnit(UnitId target) => new UnitOrder(OrderType.Attack, Vec2.Zero, target);

        public override string ToString() => Type switch
        {
            OrderType.Move => $"Move {Point}",
            OrderType.Attack => $"Attack {Target}",
            _ => "None",
        };
    }
}
