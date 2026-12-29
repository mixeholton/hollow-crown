using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Setup
{
    /// <summary>
    /// A match to try a Claimant in, alone (docs/BLUEPRINT.md §3, Practice): both sides stand face to face in the middle of the
    /// map, and whoever has given no order yet is a dummy. It stands where it was put, has the level of the highest
    /// player, and once left alone for a while goes back to its place, whole; one on a player's own side only half
    /// whole, so that there is somebody to heal. Fallen, it stands up again where it fell from. No Bulwark shoots at it and
    /// no Levy strikes it, so the road past it stays open.
    /// The shop sells everywhere, no Levies come until they are asked for, and players get what they ask for
    /// (<see cref="PracticeAsk"/>). A system beside a match's own, and what <see cref="World.Practice"/> is there.
    /// </summary>
    public sealed class PracticeGround : ISimSystem
    {
        public const int TeamSize = 3;
        public const int CalmTicks = 3 * SimInfo.TicksPerSecond, FallenTicks = 2 * SimInfo.TicksPerSecond;
        public const int Gold = 5_000, MostGold = 100_000;
        /// <summary>The share of its health a dummy on a player's side has.</summary>
        public const float Wounded = 0.5f;
        /// <summary>Metres: between the sides at the start, how far in front and behind they gather, and from one to the next.</summary>
        public const float Apart = 10f, Ahead = 7f, Behind = 3f, Spread = 2.5f;
        private const float Moved = 0.3f;
        private const int Directions = 8;

        private struct Place
        {
            public bool Plays;
            /// <summary>Where it stands up again when it plays.</summary>
            public Vec2 Home;
            public Vec2 Spot, At;
            public float Health;
            public long ChangedAt;
        }

        private readonly Place[] _places = new Place[2 * TeamSize];

        /// <summary>Everything is ready at once.</summary>
        public bool NoCooldowns { get; private set; }
        public bool HasLevies { get; private set; }
        public string Name => "practice";
        public SimPhase Phase => SimPhase.Statuses;

        private PracticeGround() { }

        /// <summary>A practice match, ready to play.</summary>
        public static MatchSession Create(GameContent content, MatchConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (config.Team1.Count != TeamSize) throw new ArgumentException($"a practice match is a {TeamSize}v{TeamSize}", nameof(config));
            var ground = new PracticeGround();
            MatchSession session = MatchFactory.Create(content, config, ground);
            Lane road = content.Map.Lanes[0];
            ground.Open(session.World, road.Waypoints[road.Waypoints.Length / 2]);
            return session;
        }

        private void Open(World world, Vec2 middle)
        {
            world.Practice = this;
            world.Shop!.SellsEverywhere = true;
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsPerson) continue;
                float side = unit.Team == TeamId.Team1 ? -1f : 1f;
                ref Place place = ref _places[unit.Seat];
                place.Home = unit.RespawnPoint;
                place.Health = Flesh(unit);
                place.ChangedAt = -CalmTicks;
                unit.Facing = new Vec2(-side, 0f);
                Put(unit, ref place, middle + new Vec2(side * Apart / 2f, InLine(unit)));
            }
        }

        /// <summary>Nobody has given it an order.</summary>
        public bool IsDummy(Unit unit) => unit.IsPerson && !_places[unit.Seat].Plays;

        /// <summary>It has given an order: from now on it is a player.</summary>
        internal void Plays(Unit unit)
        {
            if (!IsDummy(unit)) return;
            _places[unit.Seat].Plays = true;
            unit.RespawnPoint = _places[unit.Seat].Home;
        }

        public void Tick(World world)
        {
            int level = 0;
            bool one = false, two = false;
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsPerson || IsDummy(unit)) continue;
                level = Math.Max(level, unit.Stats.Level);
                one |= unit.Team == TeamId.Team1;
                two |= unit.Team == TeamId.Team2;
            }
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsPerson) continue;
                if (unit.IsDead)
                {
                    if (unit.DeathProcessed) unit.RespawnAtTick = Math.Min(unit.RespawnAtTick, world.Tick + FallenTicks);
                    continue;
                }
                if (!IsDummy(unit))
                {
                    if (NoCooldowns) MakeReady(unit, world.Tick);
                    continue;
                }
                if (unit.Stats.Level < level) EconomySystem.GrantExperience(unit, Progression.TotalExperienceFor(level) - unit.Experience);
                Rest(unit, ref _places[unit.Seat], world.Tick, unit.Team == TeamId.Team1 ? one : two);
            }
        }

        /// <summary>A dummy nothing has happened to for a while is as it was at first; its own healing alone is nothing.</summary>
        private static void Rest(Unit unit, ref Place place, long tick, bool wounded)
        {
            if (unit.Order.Type != OrderType.None) unit.StopOrders(); // it does nothing, whoever would have it
            float health = Flesh(unit), slack = 2f * unit.BodyCount * unit.Stats.Get(StatId.HealthRegen) * (float)SimInfo.SecondsPerTick + 0.01f;
            if (Math.Abs(health - place.Health) > slack || Vec2.Distance(unit.Position, place.At) > Moved || unit.Displacement.IsActive)
                (place.ChangedAt, place.At) = (tick, unit.Position);
            if (tick - place.ChangedAt >= CalmTicks)
            {
                for (int b = 0; b < unit.BodyCount; b++)
                    if (unit.BodyAt(b) is Unit body && !body.IsLikeness) body.Health = body.MaxHealth * (wounded ? Wounded : 1f);
                if (unit.Position != place.Spot) Put(unit, ref place, place.Spot);
            }
            place.Health = Flesh(unit);
        }

        /// <summary>The health of all its bodies that have one each.</summary>
        private static float Flesh(Unit unit)
        {
            float all = unit.Health;
            for (int b = 1; b < unit.BodyCount; b++)
                if (unit.BodyAt(b) is Unit body && body.HasOwnHealth && !body.IsLikeness) all += body.Health;
            return all;
        }

        private static void MakeReady(Unit unit, long tick)
        {
            unit.RestoreFullResource();
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
                if (unit.Abilities[slot].ReadyAtTick > tick) unit.Abilities[slot].ReadyAtTick = tick;
        }

        private static void Put(Unit unit, ref Place place, Vec2 at)
        {
            (place.Spot, place.At) = (at, at);
            unit.RespawnPoint = place.Plays ? place.Home : at;
            unit.Position = at;
            unit.StopOrders();
            unit.Path.Clear();
        }

        /// <summary>Its place across the line of its side, in metres from the middle.</summary>
        private static float InLine(Unit unit) => Spread * (unit.Seat % TeamSize - (TeamSize - 1) / 2f);

        /// <summary>Gives the player what it asks for; false if that is nothing, or nothing it could have now.</summary>
        public bool Grant(World world, Unit unit, int ask)
        {
            if (unit.Role != UnitRole.Claimant || ask < 0 || ask > (int)PracticeAsk.Last) return false;
            Plays(unit);
            switch ((PracticeAsk)ask)
            {
                case PracticeAsk.Level: return Raise(unit, unit.Stats.Level + 1);
                case PracticeAsk.LastLevel: return Raise(unit, Progression.MaxLevel);
                case PracticeAsk.Gold:
                    if (unit.Gold >= MostGold) return false;
                    unit.Gold += Gold;
                    return true;
                case PracticeAsk.Health:
                    if (unit.IsDead) return false;
                    unit.RestoreFullHealth();
                    unit.RestoreFullResource();
                    return true;
                case PracticeAsk.CooldownsOff:
                case PracticeAsk.CooldownsOn:
                    NoCooldowns = ask == (int)PracticeAsk.CooldownsOff;
                    return true;
                case PracticeAsk.LeviesOff:
                case PracticeAsk.LeviesOn:
                    HasLevies = ask == (int)PracticeAsk.LeviesOn;
                    if (!HasLevies) SendLeviesAway(world);
                    return true;
                default: return !unit.IsDead && Gather(world, unit);
            }
        }

        private static bool Raise(Unit unit, int level)
        {
            if (unit.Stats.Level >= Math.Min(level, Progression.MaxLevel)) return false;
            EconomySystem.GrantExperience(unit, Progression.TotalExperienceFor(level) - unit.Experience);
            return true;
        }

        private static void SendLeviesAway(World world)
        {
            foreach (Unit unit in world.Units)
                if (unit.Brain.Kind == BrainKind.Levy) world.Units.Despawn(unit.Id); // safe: the enumerator only reads slot flags
        }

        private bool Gather(World world, Unit player)
        {
            Vec2 ahead = Open(world, player.Position, player.Facing);
            var across = new Vec2(-ahead.Y, ahead.X);
            foreach (Unit unit in world.Units)
            {
                if (!IsDummy(unit)) continue;
                bool foe = unit.Team != player.Team;
                Vec2 middle = Walk(world, player.Position, ahead * (foe ? Ahead : -Behind));
                ref Place place = ref _places[unit.Seat];
                place.ChangedAt = world.Tick - CalmTicks; // whole again at once
                Put(unit, ref place, Walk(world, middle, across * InLine(unit)));
                unit.Facing = foe ? ahead * -1f : ahead;
            }
            return true;
        }

        /// <summary>The way there is most room to: as the player looks if there is enough, else the nearest turn that has, else the widest.</summary>
        private static Vec2 Open(World world, Vec2 from, Vec2 facing)
        {
            Vec2 best = facing;
            float most = -1f;
            for (int i = 0; i < Directions; i++)
            {
                float turn = (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 2f * MathF.PI / Directions;
                Vec2 way = new Vec2(facing.X * MathF.Cos(turn) - facing.Y * MathF.Sin(turn), facing.X * MathF.Sin(turn) + facing.Y * MathF.Cos(turn));
                float room = Vec2.Distance(from, Walk(world, from, way * Ahead));
                if (room <= most + 0.01f) continue;
                (best, most) = (way, room);
                if (most > Ahead - 0.5f) break;
            }
            return best;
        }

        /// <summary>As far that way as nothing stands in it.</summary>
        private static Vec2 Walk(World world, Vec2 from, Vec2 way)
        {
            if (world.Navigation == null) return from + way;
            world.Navigation.TryMoveStraight(from, way, out Vec2 reached);
            return reached;
        }

        /// <summary>What the state hash has of it.</summary>
        internal void Read(int seat, out bool plays, out Vec2 spot, out Vec2 at, out float health, out long changedAt)
        {
            Place p = _places[seat];
            (plays, spot, at, health, changedAt) = (p.Plays, p.Spot, p.At, p.Health, p.ChangedAt);
        }
    }
}
