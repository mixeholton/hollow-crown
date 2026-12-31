using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// The servants' passages (<see cref="Passage"/>): a Claimant who has stood at an open door of its own team for
    /// <see cref="EconomyRules.PassageSeconds"/>, unhurt and free to act, comes out at the other end. Whoever only walks
    /// by is not taken. Runs in Economy, after this tick's damage.
    /// </summary>
    public sealed class PassageSystem : ISimSystem
    {
        private readonly long _waitTicks;
        private bool[] _open = System.Array.Empty<bool>();

        public PassageSystem(EconomyRules rules) => _waitTicks = System.Math.Max(1, SimInfo.SecondsToTicks(rules.PassageSeconds));

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "passages";

        public void Tick(World world)
        {
            if (world.Passages.Count == 0) return;
            FindOpen(world);
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsPerson) continue; // its other bodies are brought after it
                Passage? passage = At(world, unit);
                if (passage == null || unit.IsDead || !unit.CanCast(tick) || unit.Displacement.IsActive)
                {
                    unit.DoorSinceTick = 0;
                    continue;
                }
                // Hurt meanwhile: from the beginning.
                if (unit.DoorSinceTick == 0 || unit.LastAttackedAtTick >= unit.DoorSinceTick) unit.DoorSinceTick = tick;
                if (tick - unit.DoorSinceTick + 1 < _waitTicks) continue;

                unit.DoorSinceTick = 0;
                unit.Order = UnitOrder.None;
                unit.Path.Clear();
                unit.Position = passage.Exit;
                world.Journeys.Add(world, unit, JourneyWay.Passage, passage.Door);
            }
        }

        private Passage? At(World world, Unit unit)
        {
            for (int i = 0; i < _open.Length; i++)
                if (_open[i] && world.Passages[i].Team == unit.Team && world.Passages[i].IsAtDoor(unit.Position)) return world.Passages[i];
            return null;
        }

        private void FindOpen(World world)
        {
            if (_open.Length != world.Passages.Count) _open = new bool[world.Passages.Count];
            System.Array.Clear(_open, 0, _open.Length);
            foreach (Unit unit in world.Units)
            {
                if (unit.Brain.Kind != BrainKind.Bulwark || unit.IsDead) continue;
                for (int i = 0; i < _open.Length; i++)
                    if (world.Passages[i].IsKeptBy(unit.Team, unit.Brain.Lane?.Id, unit.Brain.Tier)) _open[i] = true;
            }
        }
    }
}
