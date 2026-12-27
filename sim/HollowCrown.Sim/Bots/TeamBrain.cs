using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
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
        /// <summary>Go to the pit the team has chosen and kill the great monster there.</summary>
        Monster,
        /// <summary>Group on the team's push lane and push it together.</summary>
        Push,
        /// <summary>Come where a person has called the team to.</summary>
        Heed,
    }

    /// <summary>
    /// One per team (docs/BLUEPRINT.md §6.1): reads the public news and its own team's perception, never the enemy's
    /// fog, and gives each living Claimant a duty. Bots weigh the duty among their own actions.
    /// The plan so far: from half a minute before the crown appears, the
    /// four at half health or more nearest the dais gather there, if the team can spare them (<see cref="CanSpare"/>);
    /// once it lies there, the nearest of them claims and keeps the job until it drops below 35% health or dies; once
    /// anyone wears it, everyone holds the lanes.
    /// When the crown is not in play: from 15 s before a great monster appears and while it is up, the team sends the
    /// healthy Claimants nearest its pit, three for the Hound and four for the Gaoler (not while sieging), if it can
    /// spare them and they are of the level it takes. The others hold the lanes. Fixed arrays; allocates nothing.
    /// </summary>
    public sealed partial class TeamBrain
    {
        public const long GatherLeadTicks = 30 * SimInfo.TicksPerSecond;
        /// <summary>The health share a Claimant needs to be sent to the crown.</summary>
        public const float GatherAbove = 0.5f;
        /// <summary>The claimer keeps the job above this share.</summary>
        public const float KeepClaimAbove = 0.35f;
        public const long MonsterLeadTicks = 15 * SimInfo.TicksPerSecond;
        /// <summary>
        /// The mean level its healthy Claimants need before it tries the Gaoler. Measured: five level-4 Claimants
        /// never killed it in two minutes; level 6 took 34 s with no deaths, level 8 30 s.
        /// </summary>
        public const float GaolerReadyLevel = 6f;
        public const float HoundReadyLevel = 4f;

        private readonly Duty[] _duty;
        private readonly int[] _generation;
        private readonly long[] _stamp; // the plan that set the duty: older duties (the dead, the gone) read as Lane
        private readonly bool[] _held; // by slot: a person plays this Claimant, so no bot follows its duty
        private long _plans;

        public TeamId Team { get; }
        public UnitId Claimer { get; private set; } = UnitId.None;
        /// <summary>The news' index of the pit it is taking, or −1.</summary>
        public int MonsterPit { get; private set; } = -1;

        public TeamBrain(TeamId team, int unitCapacity)
        {
            Team = team;
            _duty = new Duty[unitCapacity];
            _generation = new int[unitCapacity];
            _stamp = new long[unitCapacity];
            _held = new bool[unitCapacity];
        }

        /// <summary>
        /// Marks a Claimant as played by a person (a networked client) or by a bot again. The brain gives a held
        /// Claimant no duty in its crown plan: a claimer nobody follows would leave the crown on the ground.
        /// </summary>
        public void SetHeld(UnitId unit, bool held)
        {
            if ((uint)unit.Index >= (uint)_held.Length) throw new ArgumentOutOfRangeException(nameof(unit));
            _held[unit.Index] = held;
        }

        public bool IsHeld(UnitId unit) => (uint)unit.Index < (uint)_held.Length && _held[unit.Index];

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
            Decide(tick, own, news);
            PlanCall(tick, own);
        }

        private void Decide(long tick, TeamPerception own, MatchNews news)
        {
            TeamId enemy = Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
            Finishing = news.HasOpenLane(enemy) && news.Alive(Team) >= news.Alive(enemy);
            if (Finishing)
            {
                Claimer = UnitId.None;
                MonsterPit = -1;
                Gathering = false;
                PlanPush(own, news);
                return;
            }

            Gathering = PlanCrown(tick, own, news);
            if (Gathering)
            {
                MonsterPit = -1;
                PushLane = -1;
                return;
            }
            Claimer = UnitId.None;
            PlanMonster(tick, own, news);
            if (MonsterPit < 0) PlanPush(own, news);
            else PushLane = -1;
        }

        /// <summary>Whether a party is at the Hollow Crown, or on its way.</summary>
        public bool Gathering { get; private set; }

        /// <summary>How many it sends to the crown; the rest hold the lanes.</summary>
        public const int CrownParty = 4;

        /// <summary>
        /// From half a minute before the crown appears and while it lies there: the nearest healthy ones gather at it, if the
        /// team can spare them, and the nearest of them claims. The claimer keeps the job while it is fit.
        /// </summary>
        private bool PlanCrown(long tick, TeamPerception own, MatchNews news)
        {
            bool inPlay = news.HasCrown &&
                ((news.CrownStatus == CrownStatus.Absent && tick >= news.CrownSpawnTick - GatherLeadTicks) ||
                 news.CrownStatus == CrownStatus.OnGround);
            if (!inPlay || !CanSpare(own, news, Gathering)) return false;
            SendParty(own, news.CrownPosition, CrownParty, Duty.Contest, Gathering);
            if (news.CrownStatus != CrownStatus.OnGround)
            {
                Claimer = UnitId.None;
                return true;
            }
            int nearest = -1;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < own.Count; i++)
            {
                Sighting u = own[i];
                if (u.Team != Team || u.Role != UnitRole.Claimant || _held[u.Id.Index]) continue;
                if (u.Id == Claimer && BotSkills.HealthShare(u) > KeepClaimAbove)
                {
                    Set(Claimer, Duty.Claim);
                    return true;
                }
                float d = Vec2.DistanceSquared(u.Position, news.CrownPosition);
                if (DutyOf(u.Id) != Duty.Contest || d >= nearestDistance) continue;
                nearestDistance = d;
                nearest = i;
            }
            Claimer = nearest >= 0 ? own[nearest].Id : UnitId.None;
            if (!Claimer.IsNone) Set(Claimer, Duty.Claim);
            return true;
        }

        /// <summary>
        /// Whether the team can send a party off its lanes: nobody missing that the enemy has, and four of them healthy.
        /// Once they are off, it takes more to call them back: two fewer than the enemy, or only two healthy.
        /// </summary>
        private bool CanSpare(TeamPerception own, MatchNews news, bool committed)
        {
            int healthy = 0;
            for (int i = 0; i < own.Count; i++)
                if (IsFit(own[i])) healthy++;
            int margin = news.Alive(Team) - news.Alive(Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1);
            return committed ? margin >= -1 && healthy >= 3 : margin >= 0 && healthy >= 4;
        }

        /// <summary>The lane (an index into <see cref="MatchNews.Lane"/>) it pushes together, −1 while each holds its own.</summary>
        public int PushLane { get; private set; } = -1;

        /// <summary>
        /// A lane is open to the enemy Throne and no fewer of the team live than of the enemy: everything else waits, and
        /// every bot, whatever its profile, pushes that lane together. Without it bots with a lane open each held their
        /// own and matches ran on for ten minutes.
        /// </summary>
        public bool Finishing { get; private set; }

        /// <summary>How many outer Bulwarks, either team's, end the laning phase.</summary>
        public const int OuterFallenToGroup = 2;

        /// <summary>
        /// After the laning phase, and only while ahead on Bulwarks (the enemy has lost more than it has) or with a lane
        /// open to the enemy Throne and no fewer alive than the enemy: every healthy
        /// Claimant pushes one lane together, the one where the enemy has lost the most Bulwarks (ties keep the current
        /// lane, then the lane nearest the map's centre line, then the lower index).
        /// </summary>
        private void PlanPush(TeamPerception own, MatchNews news)
        {
            int previous = PushLane;
            PushLane = -1;
            if ((news.OuterFallen < OuterFallenToGroup && !Finishing) || news.LaneCount == 0) return;
            TeamId enemy = Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
            int theirs = 0, ours = 0;
            for (int lane = 0; lane < news.LaneCount; lane++)
            {
                theirs += news.Fallen(enemy, lane);
                ours += news.Fallen(Team, lane);
            }
            // Behind or even on Bulwarks: hold the lanes (measured: grouping then lost more), unless the way to the
            // enemy Throne is open and nobody is missing for it.
            if (theirs <= ours && !Finishing) return;
            int best = -1;
            for (int lane = 0; lane < news.LaneCount; lane++)
            {
                if (best < 0) { best = lane; continue; }
                int a = news.Fallen(enemy, lane), b = news.Fallen(enemy, best);
                if (a > b || (a == b && (lane == previous || (best != previous && Centred(news, lane) < Centred(news, best))))) best = lane;
            }
            PushLane = best;
            for (int i = 0; i < own.Count; i++)
            {
                Sighting u = own[i];
                if (u.Team == Team && u.Role == UnitRole.Claimant && BotSkills.HealthShare(u) >= GatherAbove) Set(u.Id, Duty.Push);
            }
        }

        /// <summary>How far a lane's mean position is from the line between the two Thrones (the map's middle).</summary>
        private static float Centred(MatchNews news, int lane)
        {
            Maps.Lane l = news.Lane(lane);
            float y = 0f;
            for (int i = 0; i < l.Waypoints.Length; i++) y += l.Waypoints[i].Y;
            y /= l.Waypoints.Length;
            float mid = 0.5f * (l.Waypoints[0].Y + l.Waypoints[l.Waypoints.Length - 1].Y); // the Thrones' line at both ends
            return System.Math.Abs(y - mid);
        }

        /// <summary>The mean level its healthy Claimants need before the team tries this monster.</summary>
        public static float ReadyLevel(GreatMonster monster) => monster == GreatMonster.Hound ? HoundReadyLevel : GaolerReadyLevel;

        /// <summary>How many it sends: the rest hold the lanes meanwhile.</summary>
        public static int PartyFor(GreatMonster monster) => monster == GreatMonster.Hound ? 3 : 4;

        private void PlanMonster(long tick, TeamPerception own, MatchNews news)
        {
            int previous = MonsterPit;
            MonsterPit = -1;
            int healthy = 0, levels = 0;
            for (int i = 0; i < own.Count; i++)
            {
                if (!IsFit(own[i])) continue;
                healthy++;
                levels += own[i].Level;
            }
            if (healthy == 0) return;
            float level = (float)levels / healthy;
            if (previous >= 0 && CanSpare(own, news, committed: true) && Worth(news, previous, tick, level)) MonsterPit = previous;
            else if (CanSpare(own, news, committed: false)) MonsterPit = NearestPit(own, news, tick, level);
            if (MonsterPit < 0) return;
            MonsterPit pit = news.Pit(MonsterPit);
            SendParty(own, pit.Position, PartyFor(pit.Kind), Duty.Monster, previous == MonsterPit);
        }

        private bool IsFit(in Sighting u) =>
            u.Team == Team && u.Role == UnitRole.Claimant && BotSkills.HealthShare(u) >= GatherAbove;

        /// <summary>Whoever a person plays counts towards what the team can do, but goes where the person likes.</summary>
        private bool CanGo(in Sighting u) => IsFit(u) && !_held[u.Id.Index];

        /// <summary>Whether the monster is up or nearly, the team strong enough for it, and its gift of use now.</summary>
        private bool Worth(MatchNews news, int index, long tick, float level)
        {
            MonsterPit pit = news.Pit(index);
            if (level < ReadyLevel(pit.Kind)) return false;
            if (pit.Kind == GreatMonster.Gaoler && news.Boons(Team).UntilLast >= tick) return false; // use what the last one gave instead
            return pit.Up || (pit.NextSpawnTick > 0 && pit.NextSpawnTick - tick <= MonsterLeadTicks);
        }

        /// <summary>Gives the duty to the healthy Claimants nearest the place, those already on their way before others.</summary>
        private void SendParty(TeamPerception own, Vec2 to, int party, Duty duty, bool same, float reach = float.MaxValue)
        {
            for (int sent = 0; sent < party; sent++)
            {
                int best = -1;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < own.Count; i++)
                {
                    Sighting u = own[i];
                    if (!CanGo(u) || DutyOf(u.Id) == duty || (duty == Duty.Heed && u.Id == Claimer)) continue;
                    float d = Vec2.Distance(u.Position, to);
                    if (d > reach) continue;
                    if (same && WasSent(u.Id, duty)) d -= OnItsWay;
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = i;
                }
                if (best < 0) return;
                Set(own[best].Id, duty);
            }
        }

        /// <summary>How much nearer, in metres, another must be to take the place of one already sent.</summary>
        private const float OnItsWay = 30f;

        private bool WasSent(UnitId unit, Duty duty) =>
            _generation[unit.Index] == unit.Generation && _stamp[unit.Index] == _plans - 1 &&
            (_duty[unit.Index] == duty || (duty == Duty.Contest && _duty[unit.Index] == Duty.Claim));

        /// <summary>Of the pits worth going to, the one nearest the mean position of its living Claimants, ties to the lower index; −1 if none.</summary>
        private int NearestPit(TeamPerception own, MatchNews news, long tick, float level)
        {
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
                if (d >= bestDistance || !Worth(news, p, tick, level)) continue;
                bestDistance = d;
                best = p;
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
