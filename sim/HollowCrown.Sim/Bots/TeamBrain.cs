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
        /// <summary>Go to the team's Gaoler pit and kill the Gaoler.</summary>
        Gaoler,
    }

    /// <summary>
    /// One per team (docs/BLUEPRINT.md §6.1): reads the public news and its own team's perception, never the enemy's
    /// fog, and gives each living Claimant a duty. Bots weigh the duty among their own actions; only profiles that
    /// <see cref="BotProfile.FollowsPlan"/> do. The plan so far: from half a minute before the crown appears, every
    /// Claimant at half health or more gathers at the dais; once it lies there, the healthy one nearest it claims
    /// and keeps the job until it drops below 35% health or dies; once anyone wears it, everyone holds the lanes.
    /// When the crown is not in play: from 15 s before the Gaoler in the pit nearest its people appears, while it is
    /// up and the team is not sieging, every Claimant at half health or more goes for it, if the team is ahead (more
    /// living Claimants than the enemy) with four healthy ones averaging level 6 (once committed, it stays while it
    /// is at most one down and has three healthy). Bots act on that only if their profile
    /// <see cref="BotProfile.TakesGaoler"/>. Fixed arrays; allocates nothing.
    /// </summary>
    public sealed class TeamBrain
    {
        public const long GatherLeadTicks = 30 * SimInfo.TicksPerSecond;
        /// <summary>The health share a Claimant needs to be sent to the crown.</summary>
        public const float GatherAbove = 0.5f;
        /// <summary>The claimer keeps the job above this share.</summary>
        public const float KeepClaimAbove = 0.35f;
        public const long GaolerLeadTicks = 15 * SimInfo.TicksPerSecond;
        /// <summary>
        /// The mean level its healthy Claimants need before it tries the Gaoler. Measured: five level-4 Claimants
        /// never killed it in two minutes; level 6 took 34 s with no deaths, level 8 30 s.
        /// </summary>
        public const float GaolerReadyLevel = 6f;

        private readonly Duty[] _duty;
        private readonly int[] _generation;
        private readonly long[] _stamp; // the plan that set the duty: older duties (the dead, the gone) read as Lane
        private long _plans;

        public TeamId Team { get; }
        public UnitId Claimer { get; private set; } = UnitId.None;
        /// <summary>The news' index of the pit it is taking, or −1.</summary>
        public int GaolerPit { get; private set; } = -1;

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
                PlanGaoler(tick, own, news);
                return;
            }
            GaolerPit = -1;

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

        private void PlanGaoler(long tick, TeamPerception own, MatchNews news)
        {
            int previous = GaolerPit;
            bool committed = previous >= 0;
            GaolerPit = -1;
            if (news.SiegeUntilTick(Team) >= tick) return; // push with the siege instead
            int pit = ChoosePit(own, news, previous);
            if (pit < 0) return;
            GaolerPit pitNews = news.Pit(pit);
            bool soon = pitNews.Up || (pitNews.NextSpawnTick > 0 && pitNews.NextSpawnTick - tick <= GaolerLeadTicks);
            if (!soon) return;

            int healthy = 0, levels = 0;
            for (int i = 0; i < own.Count; i++)
            {
                Sighting u = own[i];
                if (u.Team != Team || u.Role != UnitRole.Claimant || BotSkills.HealthShare(u) < GatherAbove) continue;
                healthy++;
                levels += u.Level;
            }
            if (healthy == 0 || (float)levels / healthy < GaolerReadyLevel) return;
            TeamId enemy = Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
            int margin = news.Alive(Team) - news.Alive(enemy);
            bool go = committed ? margin >= -1 && healthy >= 3 : margin >= 1 && healthy >= 4;
            if (!go) return;

            GaolerPit = pit;
            for (int i = 0; i < own.Count; i++)
            {
                Sighting u = own[i];
                if (u.Team == Team && u.Role == UnitRole.Claimant && BotSkills.HealthShare(u) >= GatherAbove) Set(u.Id, Duty.Gaoler);
            }
        }

        /// <summary>
        /// The pit to take: while committed, the one it chose; otherwise the pit nearest the mean position of its
        /// living Claimants (the map's pits are equally far from both Thrones), ties to the lower index. −1 if none.
        /// </summary>
        private int ChoosePit(TeamPerception own, MatchNews news, int previous)
        {
            if (previous >= 0 && previous < news.PitCount) return previous;
            float x = 0f, y = 0f;
            int n = 0;
            for (int i = 0; i < own.Count; i++)
            {
                if (own[i].Team != Team || own[i].Role != UnitRole.Claimant) continue;
                x += own[i].Position.X;
                y += own[i].Position.Y;
                n++;
            }
            if (n == 0) return -1;
            var centre = new Vec2(x / n, y / n);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int p = 0; p < news.PitCount; p++)
            {
                float d = Vec2.DistanceSquared(news.Pit(p).Position, centre);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }
            return best;
        }

        private void Set(UnitId unit, Duty duty)
        {
            _duty[unit.Index] = duty;
            _generation[unit.Index] = unit.Generation;
            _stamp[unit.Index] = _plans;
        }
    }
}
