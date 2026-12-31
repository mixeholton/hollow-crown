using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>Somebody who is about to be elsewhere, or came there a moment ago: as much of it as the team may know.</summary>
    public struct JourneyView
    {
        public JourneyWay Way;
        public TeamId Team;
        /// <summary>Who; none for the other side's.</summary>
        public UnitId Unit;
        /// <summary>It is there. <see cref="Tick"/> is then when it came, and before that when it began.</summary>
        public bool Arrived;
        public uint Tick;
        /// <summary>Each end is told to its own side, and to the other if that one sees it; the other end is 0.</summary>
        public bool KnowsFrom, KnowsTo;
        public Vec2 From, To;
    }

    /// <summary>
    /// The journeys (protocol 42): recalls, passages and doors to a Bulwark, while they are waited for and for
    /// <see cref="ArrivedTicks"/> after. Where somebody is about to come out is told to whoever sees that ground, so that
    /// nobody stands there out of nothing. Sent whole when one begins, ends or comes into sight, else a bit.
    /// </summary>
    public sealed partial class Snapshot
    {
        public const int MaxJourneys = 15;
        public const int ArrivedTicks = 3 * SimInfo.TicksPerSecond / 2;

        private readonly JourneyView[] _journeys = new JourneyView[MaxJourneys];
        private int _readJourneyCount;

        public int JourneyCount { get; private set; }
        public ref readonly JourneyView Journey(int index)
        {
            if ((uint)index >= (uint)JourneyCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _journeys[index];
        }

        private void CaptureJourneys(World world, TeamId team, long tick)
        {
            JourneyCount = 0;
            for (int i = 0; i < world.Journeys.Count; i++)
            {
                ref readonly LoggedJourney made = ref world.Journeys[i];
                if (tick - made.Tick < ArrivedTicks) Tell(world, team, in made, made.WasSeen, arrived: true);
            }
            foreach (Unit slot in world.Units)
            {
                if (slot.Role != UnitRole.Claimant) continue;
                Unit unit = slot.AsMeantBy(team); // in the order of the ids it is told
                if (JourneyLog.IsOnTheWay(world, unit, out LoggedJourney journey)) Tell(world, team, in journey, world.CanSee(team, unit), arrived: false);
            }
        }

        private void Tell(World world, TeamId team, in LoggedJourney j, bool seen, bool arrived)
        {
            bool own = j.Team == team, from = own || seen, to = own || SeesPoint(world, team, j.To);
            if (JourneyCount == MaxJourneys || !(from || to)) return;
            _journeys[JourneyCount++] = new JourneyView
            {
                Way = j.Way, Team = j.Team, Unit = own ? j.Unit : UnitId.None, Arrived = arrived, Tick = (uint)j.Tick,
                KnowsFrom = from, KnowsTo = to, From = from ? Quantize.Point(j.From) : Vec2.Zero, To = to ? Quantize.Point(j.To) : Vec2.Zero,
            };
        }

        private void WriteJourneys(BitWriter w)
        {
            w.WriteRanged(JourneyCount, 0, MaxJourneys);
            for (int i = 0; i < JourneyCount; i++)
            {
                ref readonly JourneyView j = ref _journeys[i];
                w.WriteRanged((int)j.Way, 0, (int)JourneyWay.Bulwark);
                w.WriteBool(j.Team == Team);
                if (j.Team == Team) WriteId(w, j.Unit);
                w.WriteBool(j.Arrived);
                w.WriteVarBits(Tick - j.Tick, GapBits);
                w.WriteBool(j.KnowsFrom);
                if (j.KnowsFrom) WritePoint(w, j.From);
                w.WriteBool(j.KnowsTo);
                if (j.KnowsTo) WritePoint(w, j.To);
            }
        }

        private bool ReadJourneys(BitReader r, uint tick)
        {
            _readJourneyCount = r.ReadRanged(0, MaxJourneys);
            for (int i = 0; i < _readJourneyCount; i++)
            {
                JourneyView j = default;
                j.Way = (JourneyWay)r.ReadRanged(0, (int)JourneyWay.Bulwark);
                bool own = r.ReadBool();
                j.Team = own ? _readTeam : _readTeam == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
                if (own) j.Unit = ReadId(r);
                j.Arrived = r.ReadBool();
                uint age = r.ReadVarBits(GapBits);
                if (j.KnowsFrom = r.ReadBool()) j.From = ReadPoint(r);
                if (j.KnowsTo = r.ReadBool()) j.To = ReadPoint(r);
                if (r.IsBad || age >= tick || j.Arrived && age >= ArrivedTicks || !(j.KnowsFrom || j.KnowsTo) || own && !(j.KnowsFrom && j.KnowsTo)) return false;
                j.Tick = tick - age;
                _journeys[i] = j;
            }
            return !r.IsBad;
        }

        private void KeepJourneys(Snapshot baseline)
        {
            _readJourneyCount = baseline.JourneyCount;
            Array.Copy(baseline._journeys, _journeys, baseline.JourneyCount);
        }

        private bool SameJourneys(Snapshot other)
        {
            if (JourneyCount != other.JourneyCount) return false;
            for (int i = 0; i < JourneyCount; i++)
            {
                ref readonly JourneyView a = ref _journeys[i], b = ref other._journeys[i];
                if (a.Way != b.Way || a.Team != b.Team || a.Unit != b.Unit || a.Arrived != b.Arrived || a.Tick != b.Tick || a.KnowsFrom != b.KnowsFrom ||
                    a.KnowsTo != b.KnowsTo || a.From != b.From || a.To != b.To) return false;
            }
            return true;
        }
    }
}
