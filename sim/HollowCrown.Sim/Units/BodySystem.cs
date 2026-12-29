using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Keeps a Claimant's other bodies by the first (<see cref="Unit.BodyReach"/>): one that is further off than it may be comes
    /// back whatever it was told, and one left behind by a recall, a passage or the like is there with it at once. A likeness left
    /// behind is gone, as it is when its time is up.
    /// </summary>
    public sealed class BodySystem : ISimSystem
    {
        /// <summary>It comes back to this share of the reach, so that it does not stand on the edge and turn at every step.</summary>
        public const float Back = 0.8f;
        /// <summary>So many times the reach away, it did not walk: it is brought.</summary>
        public const float LeftBehind = 1.6f;
        /// <summary>How far from the first the others stand when they are put there.</summary>
        public const float Beside = 1.2f;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "bodies";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.CoatUntil > 0 && world.Tick >= unit.CoatUntil) unit.TakeOffCoat();
                if (!unit.IsOther || unit.IsDead) continue;
                Unit first = unit.Whole;
                if (unit.IsLikeness && world.Tick >= unit.FadesAtTick)
                {
                    unit.Vanish();
                    continue;
                }
                Vec2 out_ = unit.Position - first.Position;
                float reach = first.BodyReach, away = out_.Length;
                if (away <= reach) continue;
                if (away > LeftBehind * reach && unit.IsLikeness) unit.Vanish();
                else if (away > LeftBehind * reach) Bring(unit);
                else if (!unit.Casting.IsActive) unit.Order = UnitOrder.MoveTo(first.Position + out_ * (Back * reach / away));
            }
        }

        /// <summary>Puts it beside the first, standing: on one side the second, on the other the third.</summary>
        internal static void Bring(Unit unit)
        {
            Unit first = unit.Whole;
            var beside = new Vec2(-first.Facing.Y, first.Facing.X);
            unit.StopOrders();
            unit.Displacement.Clear();
            unit.Path.Clear();
            unit.Position = first.Position + beside * (unit.Body == 1 ? Beside : -Beside);
            unit.Facing = first.Facing;
        }
    }
}
