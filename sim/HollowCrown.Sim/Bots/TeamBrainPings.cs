using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What a person asks of the bots by a ping (docs/BLUEPRINT.md §6.1): called somewhere, the healthy ones nearest it drop
    /// what they do and come, whatever the plan is; warned of a place, those near it leave it for a moment.
    /// </summary>
    public sealed partial class TeamBrain
    {
        /// <summary>How long a call holds; another one renews it.</summary>
        public const long HeedTicks = 12 * SimInfo.TicksPerSecond;
        /// <summary>How long a place that was warned of is kept away from, and how far.</summary>
        public const long DangerTicks = 5 * SimInfo.TicksPerSecond;
        public const float DangerRadius = 12f;
        /// <summary>How many come, and from how far at the most: the others would be too late, and hold their lanes.</summary>
        public const int HeedParty = 3;
        public const float HeedReach = 70f;

        private long _calledAt, _warnedAt;

        /// <summary>Where the last call was to.</summary>
        public Vec2 CalledTo { get; private set; }
        public Vec2 WarnedOf { get; private set; }

        /// <summary>Takes in what its own team's players have pinged since it last heard. A warning ends a call to the same place.</summary>
        public void Hear(TeamPings pings)
        {
            for (int seat = 0; seat < pings.Count; seat++)
            {
                ref readonly TeamPing ping = ref pings[seat];
                if (ping.Team != Team || ping.Tick == 0) continue;
                if (ping.Kind == PingKind.Here && ping.Tick > _calledAt) (_calledAt, CalledTo) = (ping.Tick, ping.At);
                if (ping.Kind == PingKind.Danger && ping.Tick > _warnedAt) (_warnedAt, WarnedOf) = (ping.Tick, ping.At);
            }
        }

        public bool IsCalling(long tick) =>
            _calledAt > 0 && tick - _calledAt < HeedTicks && !(_warnedAt >= _calledAt && Vec2.Distance(WarnedOf, CalledTo) <= DangerRadius);

        /// <summary>Whether somebody has just warned of this place.</summary>
        public bool IsDangerous(Vec2 place, long tick) =>
            _warnedAt > 0 && tick - _warnedAt < DangerTicks && Vec2.DistanceSquared(place, WarnedOf) <= DangerRadius * DangerRadius;

        /// <summary>After the plan, over it: only whoever takes the Crown is left at that.</summary>
        private void PlanCall(long tick, TeamPerception own)
        {
            if (IsCalling(tick)) SendParty(own, CalledTo, HeedParty, Duty.Heed, same: true, HeedReach);
        }
    }
}
