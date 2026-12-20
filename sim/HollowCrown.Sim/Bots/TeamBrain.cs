using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>What the team brain asks of one Claimant.</summary>
    public enum Duty : byte
    {
        /// <summary>Hold its lane: the default.</summary>
        Lane,
        /// <summary>Gather at the Hollow Crown and fight for it.</summary>
        Contest,
        /// <summary>Channel on the Hollow Crown.</summary>
        Claim,
    }

    /// <summary>
    /// One per team (docs/BLUEPRINT.md §6.1): reads the public news and its own team's perception, never the enemy's
    /// fog, and gives each living Claimant a duty. Bots weigh the duty among their own actions; only profiles that
    /// <see cref="BotProfile.FollowsPlan"/> do. The plan so far: from half a minute before the crown appears, every
    /// Claimant at half health or more gathers at the dais; once it lies there, the healthy one nearest it claims
    /// and keeps the job until it drops below 35% health or dies; once anyone wears it, everyone holds the lanes.
    /// Fixed arrays; allocates nothing.
    /// </summary>
    public sealed class TeamBrain
    {
        public const long GatherLeadTicks = 30 * SimInfo.TicksPerSecond;
        /// <summary>The health share a Claimant needs to be sent to the crown.</summary>
        public const float GatherAbove = 0.5f;
        /// <summary>The claimer keeps the job above this share.</summary>
        public const float KeepClaimAbove = 0.35f;

        private readonly Duty[] _duty;
        private readonly int[] _generation;
        private readonly long[] _stamp; // the plan that set the duty: older duties (the dead, the gone) read as Lane
        private long _plans;

        public TeamId Team { get; }
        public UnitId Claimer { get; private set; } = UnitId.None;

        public TeamBrain(TeamId team, int unitCapacity)
        {
            Team = team;
            _duty = new Duty[unitCapacity];
            _generation = new int[unitCapacity];
            _stamp = new long[unitCapacity];
        }

        /// <summary>The duty of <paramref name="unit"/>: <see cref="Duty.Lane"/> for anyone the plan does not name.</summary>
        public Duty DutyOf(UnitId unit)
        {
            int slot = unit.Index;
            return slot >= 0 && slot < _duty.Length && _generation[slot] == unit.Generation && _stamp[slot] == _plans
                ? _duty[slot] : Duty.Lane;
        }

        /// <summary>Plans from its own team's perception (live: these are its own people) and the news.</summary>
        public void Plan(long tick, TeamPerception own, MatchNews news)
        {
            _plans++; // every duty of the last plan now reads as Lane until set again

            bool gathering = news.HasCrown &&
                ((news.CrownStatus == CrownStatus.Absent && tick >= news.CrownSpawnTick - GatherLeadTicks) ||
                 news.CrownStatus == CrownStatus.OnGround);
            if (!gathering)
            {
                Claimer = UnitId.None;
                return;
            }

            bool claimerFit = false;
            int nearest = -1;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < own.Count; i++)
            {
                Sighting u = own[i];
                if (u.Team != Team || u.Role != UnitRole.Claimant) continue;
                float health = BotSkills.HealthShare(u);
                if (u.Id == Claimer && health > KeepClaimAbove) claimerFit = true;
                if (health < GatherAbove) continue;
                Set(u.Id, Duty.Contest);
                float d = Vec2.DistanceSquared(u.Position, news.CrownPosition);
                if (d < nearestDistance)
                {
                    nearestDistance = d;
                    nearest = i;
                }
            }

            if (news.CrownStatus != CrownStatus.OnGround)
            {
                Claimer = UnitId.None;
                return;
            }
            if (!claimerFit) Claimer = nearest >= 0 ? own[nearest].Id : UnitId.None;
            if (!Claimer.IsNone) Set(Claimer, Duty.Claim);
        }

        private void Set(UnitId unit, Duty duty)
        {
            _duty[unit.Index] = duty;
            _generation[unit.Index] = unit.Generation;
            _stamp[unit.Index] = _plans;
        }
    }
}
