using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Commands
{
    /// <summary>What a player tells the team by pointing at a place.</summary>
    public enum PingKind : byte
    {
        /// <summary>Come here.</summary>
        Here,
        /// <summary>Keep away from there.</summary>
        Danger,
    }

    /// <summary>The last ping of one Claimant's player.</summary>
    public struct TeamPing
    {
        public UnitId Unit;
        public TeamId Team;
        public PingKind Kind;
        public Vec2 At;
        /// <summary>0 if there was none yet.</summary>
        public long Tick;
    }

    /// <summary>
    /// What the players have pointed out to their teams (docs/BLUEPRINT.md §3, Pings): the last ping of each seat. The
    /// fallen may ping too, and nobody more than <see cref="Burst"/> times in <see cref="BurstTicks"/>. It changes
    /// nothing in the match by itself, so it is not part of the state hash; a team of bots goes by it
    /// (<see cref="Bots.TeamBrain.Hear"/>). Fixed arrays: nothing allocated.
    /// </summary>
    public sealed class TeamPings
    {
        public const int Burst = 4;
        public const long BurstTicks = 10 * SimInfo.TicksPerSecond;

        private readonly TeamPing[] _last = new TeamPing[MatchScore.MaxSeats];
        /// <summary>By seat, the ticks of its last pings, in turn.</summary>
        private readonly long[] _ticks = new long[MatchScore.MaxSeats * Burst];
        private readonly int[] _next = new int[MatchScore.MaxSeats];

        /// <summary>Seats there may be; one without a ping has tick 0.</summary>
        public int Count => _last.Length;
        public ref readonly TeamPing this[int seat] => ref _last[seat];

        /// <summary>False, and nothing told, for a kind there is not, a place that is none, or one ping too many.</summary>
        internal bool TryPing(Unit unit, int kind, Vec2 at, long tick)
        {
            int seat = unit.Seat;
            if (seat < 0 || !at.IsFinite || (uint)kind > (uint)PingKind.Danger) return false;
            ref long oldest = ref _ticks[seat * Burst + _next[seat]];
            if (oldest > 0 && tick - oldest < BurstTicks) return false;
            oldest = tick;
            _next[seat] = (_next[seat] + 1) % Burst;
            _last[seat] = new TeamPing { Unit = unit.Id, Team = unit.Team, Kind = (PingKind)kind, At = at, Tick = tick };
            return true;
        }
    }
}
