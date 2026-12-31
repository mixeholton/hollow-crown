using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>The ways to be somewhere else at once that take a while of standing still first.</summary>
    public enum JourneyWay : byte
    {
        /// <summary>Home, by a recall.</summary>
        Home,
        /// <summary>Out to a lane, by a <see cref="Maps.Passage"/>.</summary>
        Passage,
        /// <summary>To a Bulwark of its side, by an ability (<see cref="ToBulwarkEffect"/>).</summary>
        Bulwark,
    }

    /// <summary>One journey made.</summary>
    public struct LoggedJourney
    {
        /// <summary>When it was made; of one that is waited for, when it began.</summary>
        public long Tick;
        public JourneyWay Way;
        public TeamId Team;
        public UnitId Unit;
        public Vec2 From, To;
        /// <summary>The other side saw it go.</summary>
        public bool WasSeen;
    }

    /// <summary>
    /// The latest journeys, oldest first, and who is on one: for showing both ends of them to whoever sees them (docs/BLUEPRINT.md §13).
    /// Nothing in the match reads it, so it is not part of the state hash. When full the oldest goes.
    /// </summary>
    public sealed class JourneyLog
    {
        /// <summary>Everybody at once.</summary>
        public const int Capacity = 16;

        private readonly LoggedJourney[] _made = new LoggedJourney[Capacity];
        private int _first;

        public int Count { get; private set; }

        /// <summary>The one at <paramref name="index"/>, 0 the oldest kept.</summary>
        public ref readonly LoggedJourney this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _made[(_first + index) % Capacity];
            }
        }

        /// <summary>A unit has just been set down where it stands now; what the teams see was reckoned where it came from.</summary>
        internal void Add(World world, Unit unit, JourneyWay way, Vec2 from)
        {
            if (Count == Capacity) _first = (_first + 1) % Capacity;
            else Count++;
            _made[(_first + Count - 1) % Capacity] = new LoggedJourney
            {
                Tick = world.Tick, Way = way, Team = unit.Team, Unit = unit.Id, From = from, To = unit.Position,
                WasSeen = world.CanSee(unit.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, unit),
            };
        }

        /// <summary>
        /// Whether a unit is about to be elsewhere, by which way, since when, and from and to where. One that only walks over a
        /// stair is not.
        /// </summary>
        public static bool IsOnTheWay(World world, Unit unit, out LoggedJourney journey)
        {
            journey = new LoggedJourney { Team = unit.Team, Unit = unit.Id, From = unit.Position };
            if (unit.RecallStartTick != 0)
            {
                (journey.Way, journey.Tick, journey.To) = (JourneyWay.Home, unit.RecallStartTick, unit.RespawnPoint);
                return true;
            }
            if (unit.DoorSinceTick != 0 && !(unit.Order.Type != OrderType.None && unit.Path.HasCorner))
            {
                for (int i = 0; i < world.Passages.Count; i++)
                {
                    Passage p = world.Passages[i];
                    if (!p.IsAtDoor(unit.Position)) continue; // of its own side, or it would not wait there
                    // From the stair, not from where on it one stands.
                    (journey.Way, journey.Tick, journey.From, journey.To) = (JourneyWay.Passage, unit.DoorSinceTick, p.Door, p.Exit);
                    return true;
                }
            }
            if (!unit.Casting.IsActive || !(unit.Abilities[unit.Casting.Slot].Definition is { IsJourney: true })) return false;
            (journey.Way, journey.Tick, journey.To) = (JourneyWay.Bulwark, unit.Act.BeganAtTick, ToBulwarkEffect.Where(world, unit, unit.Casting.Point));
            return true;
        }
    }
}
