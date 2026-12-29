using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>What a unit is currently trying to do.</summary>
    public enum OrderType : byte
    {
        None = 0,
        Move,
        Attack,
        /// <summary>Cast the ability in <see cref="UnitOrder.Slot"/>, walking into range first.</summary>
        Cast,
        /// <summary>Walk to the Hollow Crown and channel on it (see <see cref="Objectives.CrownSystem"/>).</summary>
        Claim,
        /// <summary>Stand and channel, then return to base (see <see cref="Economy.RecallSystem"/>).</summary>
        Recall,
        /// <summary>
        /// Walk to <see cref="UnitOrder.Point"/>, fighting <see cref="UnitOrder.Target"/> while there is one: a move
        /// without a target, an attack with one (see <see cref="Commands.AttackMoveSystem"/>). Last, so the wire's
        /// order values before it stay what they were.
        /// </summary>
        AttackMove,
    }

    /// <summary>A unit's current intent, set by commands or AI and carried out by later systems.</summary>
    public readonly struct UnitOrder
    {
        public static readonly UnitOrder None = default;

        public readonly OrderType Type;
        public readonly Vec2 Point;
        public readonly UnitId Target;
        /// <summary>Ability slot of a cast order.</summary>
        public readonly int Slot;

        private UnitOrder(OrderType type, Vec2 point, UnitId target, int slot = 0)
        {
            Type = type;
            Point = point;
            Target = target;
            Slot = slot;
        }

        public static UnitOrder MoveTo(Vec2 point) => new UnitOrder(OrderType.Move, point, UnitId.None);
        public static UnitOrder AttackUnit(UnitId target) => new UnitOrder(OrderType.Attack, Vec2.Zero, target);
        public static UnitOrder AttackMoveTo(Vec2 point, UnitId target = default) => new UnitOrder(OrderType.AttackMove, point, target);

        /// <summary>True while the order is to hit <see cref="Target"/>: an attack, or an attack-move that has a target.</summary>
        public bool IsAttack => Type == OrderType.Attack || (Type == OrderType.AttackMove && Target != UnitId.None);
        public static UnitOrder ClaimCrown() => new UnitOrder(OrderType.Claim, Vec2.Zero, UnitId.None);
        public static UnitOrder RecallHome() => new UnitOrder(OrderType.Recall, Vec2.Zero, UnitId.None);
        public static UnitOrder CastAbility(int slot, Vec2 point, UnitId target) => new UnitOrder(OrderType.Cast, point, target, slot);

        internal UnitOrder WithTarget(UnitId target) => new UnitOrder(Type, Point, target, Slot);
        /// <summary>A walk to somewhere so far beside; anything else as it is.</summary>
        internal UnitOrder Beside(Vec2 by) => Type == OrderType.Move || Type == OrderType.AttackMove ? new UnitOrder(Type, Point + by, Target, Slot) : this;

        public override string ToString() => Type switch
        {
            OrderType.Move => $"Move {Point}",
            OrderType.Attack => $"Attack {Target}",
            OrderType.Cast => $"Cast {Slot} at {Point} / {Target}",
            OrderType.Claim => "Claim the crown",
            OrderType.Recall => "Recall",
            OrderType.AttackMove => Target == UnitId.None ? $"Attack-move {Point}" : $"Attack-move {Point}, fighting {Target}",
            _ => "None",
        };
    }
}
