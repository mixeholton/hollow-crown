using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Commands
{
    /// <summary>
    /// One request from a player, bot or replay: the only way to change the world from outside
    /// (docs/BLUEPRINT.md §2.4). A small struct so queues and network buffers never allocate.
    /// Create commands with the factory methods; unused fields stay default.
    /// </summary>
    public readonly struct Command
    {
        public readonly CommandType Type;
        public readonly UnitId Unit;
        public readonly Vec2 Point;
        public readonly UnitId Target;
        public readonly int Slot;
        /// <summary>
        /// Whom of a Claimant with several bodies an order is for: 0 all of them, 1 the first, 2 the second, 3 the third. Only a
        /// move, an attack, an attack-move and a stop have one; which body casts is the ability's to say.
        /// </summary>
        public readonly int Body;

        private Command(CommandType type, UnitId unit, Vec2 point, UnitId target, int slot, int body = 0)
        {
            Type = type;
            Unit = unit;
            Point = point;
            Target = target;
            Slot = slot;
            Body = body;
        }

        /// <summary>Walk to a point on the map.</summary>
        public static Command Move(UnitId unit, Vec2 point, int body = 0) => new Command(CommandType.Move, unit, point, UnitId.None, 0, body);

        /// <summary>Walk to a point, fighting what comes into attack range on the way (<see cref="AttackMoveSystem"/>).</summary>
        public static Command AttackMove(UnitId unit, Vec2 point, int body = 0) => new Command(CommandType.AttackMove, unit, point, UnitId.None, 0, body);

        /// <summary>Auto-attack a unit, walking into range first.</summary>
        public static Command Attack(UnitId unit, UnitId target, int body = 0) => new Command(CommandType.Attack, unit, Vec2.Zero, target, 0, body);

        /// <summary>
        /// Cast the ability in <paramref name="slot"/>, aimed at <paramref name="point"/> (Point and Direction abilities)
        /// or <paramref name="target"/> (Unit abilities), walking into range first.
        /// </summary>
        public static Command Cast(UnitId unit, int slot, Vec2 point, UnitId target = default) =>
            new Command(CommandType.Cast, unit, point, target, slot);

        /// <summary>Spend a skill point to raise the rank of the ability in <paramref name="slot"/>. Allowed while dead.</summary>
        public static Command LevelUp(UnitId unit, int slot) => new Command(CommandType.LevelUp, unit, Vec2.Zero, UnitId.None, slot);

        /// <summary>Walk to the Hollow Crown and channel to take it (docs/BLUEPRINT.md §13).</summary>
        public static Command Claim(UnitId unit) => new Command(CommandType.Claim, unit, Vec2.Zero, UnitId.None, 0);

        /// <summary>Buy the Regalia at <paramref name="regalia"/> in the catalogue (in base, or while dead).</summary>
        public static Command Buy(UnitId unit, int regalia) => new Command(CommandType.Buy, unit, Vec2.Zero, UnitId.None, regalia);

        /// <summary>Undo the last of what was bought and sold in this visit to the shop.</summary>
        public static Command Undo(UnitId unit) => new Command(CommandType.Undo, unit, Vec2.Zero, UnitId.None, 0);

        /// <summary>Sell the Regalia in inventory slot <paramref name="slot"/> (in base, or while dead).</summary>
        public static Command Sell(UnitId unit, int slot) => new Command(CommandType.Sell, unit, Vec2.Zero, UnitId.None, slot);

        /// <summary>Have this spell (its place in the catalogue) in the first or second of the slots for them (in base, or while dead).</summary>
        public static Command Choose(UnitId unit, int spell, int place) =>
            new Command(CommandType.Choose, unit, Vec2.Zero, UnitId.None, Spells.SpellCatalogue.Code(spell, place));

        /// <summary>Take this role (in base, or while dead).</summary>
        public static Command Practise(UnitId unit, Setup.PracticeAsk ask) => new Command(CommandType.Practise, unit, Vec2.Zero, UnitId.None, (int)ask);

        public static Command Serve(UnitId unit, Claimants.ClaimantRole role) => new Command(CommandType.Serve, unit, Vec2.Zero, UnitId.None, (int)role);

        /// <summary>Channel, then return to base.</summary>
        public static Command Recall(UnitId unit) => new Command(CommandType.Recall, unit, Vec2.Zero, UnitId.None, 0);

        /// <summary>Point a place out to the team; the fallen may too.</summary>
        public static Command Ping(UnitId unit, Vec2 at, PingKind kind) => new Command(CommandType.Ping, unit, at, UnitId.None, (int)kind);

        /// <summary>Drop the current order and stand still.</summary>
        public static Command Stop(UnitId unit, int body = 0) => new Command(CommandType.Stop, unit, Vec2.Zero, UnitId.None, 0, body);

        /// <summary>
        /// Any command from its parts, exactly as stored: for replays and network decoders, which must give back what
        /// was recorded or sent. The world checks every command when it runs, so a nonsense one is refused there.
        /// </summary>
        public static Command FromParts(CommandType type, UnitId unit, Vec2 point, UnitId target, int slot, int body = 0) =>
            new Command(type, unit, point, target, slot, body);

        /// <summary>Whether orders of this kind say which body they are for.</summary>
        public static bool NamesABody(CommandType type) => type == CommandType.Move || type == CommandType.Stop || type == CommandType.AttackMove || type == CommandType.Attack;

        public override string ToString() => $"{Type} {Unit} {Point}";
    }
}
