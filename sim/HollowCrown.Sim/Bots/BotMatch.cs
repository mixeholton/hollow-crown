using System;
using System.Collections.Generic;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>Puts bots in every seat of a match and plays it out headless.</summary>
    public static class BotMatch
    {
        /// <summary>Makes the bot for one seat; <paramref name="phase"/> staggers when bots think.</summary>
        public delegate IBot Factory(Unit unit, LaneSeat seat, int phase);

        /// <summary>A <see cref="DummyBot"/> for every Claimant.</summary>
        public static IBot[] Dummies(MatchSession session, GameContent content, MatchConfig config) =>
            Seat(session, content, config, (u, seat, phase) => new DummyBot(u, seat, phase));

        /// <summary>A <see cref="UtilityBot"/> of <paramref name="profile"/> (Medium if none) for every Claimant.</summary>
        public static IBot[] Utilities(MatchSession session, GameContent content, MatchConfig config, BotProfile? profile = null) =>
            Seat(session, content, config, (u, seat, phase) => new UtilityBot(u, seat, phase, profile));

        /// <summary>
        /// A bot for every Claimant, made by <paramref name="factory"/>. Lanes go by role, the same for both teams so
        /// each Claimant meets its opposite: Solo the top lane, Jungle and Mid the middle, Carry and Support the bottom.
        /// A hunter with nobody else for the middle is seated there as its Mid: a road left empty costs more than camps bring.
        /// </summary>
        public static IBot[] Seat(MatchSession session, GameContent content, MatchConfig config, Factory factory)
        {
            MapDefinition map = content.Map;
            Lane top = map.Lanes[0], middle = map.Lanes[0], bottom = map.Lanes[0];
            float topY = float.MinValue, bottomY = float.MaxValue, middleGap = float.MaxValue;
            for (int i = 0; i < map.Lanes.Count; i++)
            {
                float y = MeanY(map.Lanes[i]);
                if (y > topY) { topY = y; top = map.Lanes[i]; }
                if (y < bottomY) { bottomY = y; bottom = map.Lanes[i]; }
                float gap = Math.Abs(y - map.Centre.Y);
                if (gap < middleGap) { middleGap = gap; middle = map.Lanes[i]; }
            }

            var bots = new List<IBot>();
            var advisor = new BuildAdvisor(content.Regalia, content.Claimants);
            Vec2[] hideouts = BotDevices.Hideouts(map);
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                IReadOnlyList<Unit> units = session.Team(team);
                IReadOnlyList<string> picks = team == TeamId.Team1 ? config.Team1 : config.Team2;
                TeamSpawn fountain = Spawn(map, team);
                Vec2 enemyThrone = Throne(session.World, team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1);
                for (int i = 0; i < units.Count; i++)
                {
                    ClaimantDefinition claimant = content.Claimants.Get(picks[i]);
                    ClaimantRole role = claimant.Role;
                    if (role == Items.Hunting.Role && !AnyMid(content, picks)) role = ClaimantRole.Mid;
                    Lane lane = role == ClaimantRole.Solo ? top : role == ClaimantRole.Carry || role == ClaimantRole.Support ? bottom : middle;
                    // The phase is the seat within the team, so a Claimant and its opposite think on the same tick:
                    // numbering across both teams gave every Team2 bot a one-tick head start on its opposite (§6.3).
                    bots.Add(factory(units[i], new LaneSeat(team, lane, fountain, enemyThrone, role, claimant.Id, advisor, hideouts, Spawn(map, team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1)), i));
                }
            }
            return bots.ToArray();
        }

        /// <summary>
        /// Steps until a Throne falls or <paramref name="maxTicks"/> pass; each bot thinks before each tick. Not
        /// resumable: every call builds a new <see cref="BotDriver"/>, so the teams forget what they had seen and
        /// planned. To step a match a little at a time, keep one driver and call Think then Step yourself.
        /// </summary>
        public static MatchResult Run(MatchSession session, IReadOnlyList<IBot> bots, long maxTicks)
        {
            var driver = new BotDriver(session.World, bots);
            World world = session.World;
            while (!world.IsOver && world.Tick < maxTicks)
            {
                driver.Think();
                session.Match.Step();
            }
            return world.Result;
        }

        private static bool AnyMid(GameContent content, IReadOnlyList<string> picks)
        {
            for (int i = 0; i < picks.Count; i++) if (content.Claimants.Get(picks[i]).Role == ClaimantRole.Mid) return true;
            return false;
        }

        private static float MeanY(Lane lane)
        {
            float sum = 0f;
            for (int i = 0; i < lane.Waypoints.Length; i++) sum += lane.Waypoints[i].Y;
            return sum / lane.Waypoints.Length;
        }

        private static TeamSpawn Spawn(MapDefinition map, TeamId team)
        {
            for (int i = 0; i < map.Spawns.Count; i++) if (map.Spawns[i].Team == team) return map.Spawns[i];
            throw new ArgumentException($"the map has no spawn for {team}");
        }

        private static Vec2 Throne(World world, TeamId team)
        {
            foreach (Unit u in world.Units) if (u.Brain.Kind == BrainKind.Throne && u.Team == team) return u.Position;
            throw new ArgumentException($"{team} has no Throne");
        }
        }

    /// <summary>
    /// Feeds bots: refreshes each team's perception once a tick, then lets every bot think with a context that holds
    /// only its own Claimant, its team's perception, the shop and the command queue. Allocates nothing per tick.
    /// </summary>
    public sealed class BotDriver
    {
        private readonly World _world;
        private readonly IReadOnlyList<IBot> _bots;
        private readonly PerceptionHistory _team1;
        private readonly PerceptionHistory _team2;
        private readonly TeamBrain _brain1;
        private readonly TeamBrain _brain2;
        private readonly BotContext _context = new BotContext();
        private readonly BotSelf _self = new BotSelf();

        public MatchNews News { get; } = new MatchNews();

        public BotDriver(World world, IReadOnlyList<IBot> bots) : this(world, bots, world.Commands)
        {
        }

        /// <summary>
        /// Bots whose commands go to <paramref name="commands"/> instead of the world's queue: relay bots, whose
        /// commands the caller sends over the network. The caller empties it.
        /// </summary>
        public BotDriver(World world, IReadOnlyList<IBot> bots, Commands.CommandQueue commands)
        {
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            _world = world;
            _bots = bots;
            int depth = 0;
            for (int i = 0; i < bots.Count; i++) depth = Math.Max(depth, bots[i].ReactionTicks);
            _team1 = new PerceptionHistory(TeamId.Team1, world.Units.Capacity, depth);
            _team2 = new PerceptionHistory(TeamId.Team2, world.Units.Capacity, depth);
            _brain1 = new TeamBrain(TeamId.Team1, world.Units.Capacity);
            _brain2 = new TeamBrain(TeamId.Team2, world.Units.Capacity);
            _context.Commands = commands;
            _context.News = News;
        }

        /// <summary>
        /// A person plays <paramref name="unit"/> (or, with false, a bot plays it again): its team brain leaves it out of
        /// its plans (<see cref="TeamBrain.SetHeld"/>). Its bot, if any, the caller keeps quiet.
        /// </summary>
        public void SetHeld(UnitId unit, bool held)
        {
            if (!_world.Units.TryGet(unit, out Unit? u)) throw new ArgumentException("no such unit", nameof(unit));
            Brain(u.Team).SetHeld(unit, held);
        }

        /// <summary>A team's live perception.</summary>
        public TeamPerception Perception(TeamId team) => History(team).Live;

        public PerceptionHistory History(TeamId team) => team == TeamId.Team1 ? _team1 : _team2;

        public TeamBrain Brain(TeamId team) => team == TeamId.Team1 ? _brain1 : _brain2;

        /// <summary>
        /// Call once before each <see cref="Match.Step"/>. Refreshes the news and both team brains' plans, then each
        /// bot gets its team's perception as it was <see cref="IBot.ReactionTicks"/> ago (its own Claimant it always
        /// sees as it is) and its team brain.
        /// </summary>
        public void Think()
        {
            _team1.Update(_world);
            _team2.Update(_world);
            News.Update(_world);
            _brain1.Hear(_world.Pings);
            _brain2.Hear(_world.Pings);
            _brain1.Plan(_world.Tick, _team1.Live, News);
            _brain2.Plan(_world.Tick, _team2.Live, News);
            _context.Tick = _world.Tick;
            _context.Shop = _world.Shop;
            for (int i = 0; i < _bots.Count; i++)
            {
                if (!_world.Units.TryGet(_bots[i].Unit, out Unit? me)) continue;
                _self.CopyFrom(me, _world.Tick);
                _context.Me = _self;
                _context.Perception = History(me.Team).Ago(_bots[i].ReactionTicks);
                _context.Team = Brain(me.Team);
                _bots[i].Think(_context);
            }
        }
    }
}
