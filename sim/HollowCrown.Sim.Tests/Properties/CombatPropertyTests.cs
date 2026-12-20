using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Properties;

/// <summary>
/// Random fights with every ability kind, random (sometimes malformed) commands, deaths, respawns and new units.
/// After every tick, rules that must always hold are checked. Seeds are fixed, so a failure always reproduces;
/// the message names the seed and tick.
/// </summary>
public class CombatPropertyTests
{
    private const int Ticks = 3000; // 100 s of play per seed

    private const string Library = """
    { "schema": 1, "abilities": [
      { "id": "p.shield", "maxRank": 3, "targeting": { "type": "Self" }, "cooldown": [6, 5, 4], "cost": 30,
        "effects": [ { "type": "Shield", "amount": [80, 120, 160], "duration": 2 } ] },
      { "id": "p.blast", "maxRank": 3, "targeting": { "type": "Point", "range": 7 }, "castTime": 0.25, "cooldown": 3, "cost": 40,
        "effects": [ { "type": "Damage", "damageType": "Magic", "amount": [90, 140, 190], "scaling": { "abilityPower": 0.5 },
                       "area": { "shape": "Circle", "radius": 2.5 } } ] },
      { "id": "p.lance", "maxRank": 3, "targeting": { "type": "Direction", "range": 12 }, "cooldown": 2,
        "effects": [ { "type": "SpawnProjectile", "speed": 25, "range": 12, "width": 1.2, "maxHits": 3,
                       "onHit": [ { "type": "Damage", "damageType": "Physical", "amount": 70, "scaling": { "attackDamage": 0.8 } },
                                  { "type": "Knockback", "distance": 1.5, "speed": 15 } ] } ] },
      { "id": "p.fire", "maxRank": 3, "targeting": { "type": "Point", "range": 8 }, "cooldown": 7, "cost": 50,
        "effects": [ { "type": "SpawnArea", "radius": 3, "duration": 3, "interval": 0.5,
                       "onPulse": [ { "type": "Damage", "damageType": "True", "amount": 25 },
                                    { "type": "ApplyStatus", "status": "Slow", "duration": 0.6, "magnitude": 0.4 } ] } ] },
      { "id": "p.mend", "maxRank": 3, "targeting": { "type": "Unit", "range": 6, "filter": "Ally" }, "cooldown": 4, "cost": 20,
        "effects": [ { "type": "Heal", "amount": [120, 180, 240] } ] },
      { "id": "p.bash", "maxRank": 3, "targeting": { "type": "Unit", "range": 3 }, "cooldown": 8,
        "effects": [ { "type": "ApplyStatus", "status": "Stun", "duration": [0.75, 1, 1.25] },
                     { "type": "ApplyStatus", "status": "DamageOverTime", "duration": 3, "magnitude": 15, "damageType": "Magic", "interval": 0.5 } ] },
      { "id": "p.leap", "maxRank": 3, "targeting": { "type": "Point", "range": 6 }, "cooldown": 5,
        "effects": [ { "type": "Dash", "distance": 6, "speed": 24 },
                     { "type": "ApplyStatus", "status": "KnockUp", "duration": 0.5, "area": { "shape": "Circle", "radius": 2 } } ] },
      { "id": "p.hush", "maxRank": 3, "targeting": { "type": "Point", "range": 7 }, "cooldown": 9,
        "effects": [ { "type": "ApplyStatus", "status": "Silence", "duration": 1.5, "area": { "shape": "Circle", "radius": 3 } },
                     { "type": "ApplyStatus", "status": "Root", "duration": 1, "area": { "shape": "Circle", "radius": 1.5 } } ] },
      { "id": "p.wither", "maxRank": 3, "targeting": { "type": "Point", "range": 7 }, "cooldown": 6,
        "effects": [ { "type": "ModifyStat", "stat": "maxHealth", "kind": "PercentAdd", "value": -0.3, "duration": 2, "affects": "Enemies",
                       "area": { "shape": "Circle", "radius": 3 } },
                     { "type": "ModifyStat", "stat": "armor", "kind": "Flat", "value": -40, "duration": 2, "affects": "Enemies",
                       "area": { "shape": "Circle", "radius": 3 } } ] },
      { "id": "p.vigour", "maxRank": 3, "targeting": { "type": "Self" }, "cooldown": 5,
        "effects": [ { "type": "ModifyStat", "stat": "maxHealth", "kind": "Flat", "value": 300, "duration": 1.5 },
                     { "type": "ModifyStat", "stat": "moveSpeed", "kind": "PercentAdd", "value": 0.4, "duration": 1.5 } ] }
    ] }
    """;

    private static readonly string[] AbilityIds =
        { "p.shield", "p.blast", "p.lance", "p.fire", "p.mend", "p.bash", "p.leap", "p.hush", "p.wither", "p.vigour" };

    private sealed class Fight
    {
        public readonly World World;
        public readonly Match Match;
        public readonly Pcg32 Rng;
        public readonly AbilityLibrary Library;
        public readonly List<Unit> Scratch = new List<Unit>();
        public readonly HashSet<string> AbilitiesCast = new HashSet<string>();
        public int Deaths, Respawns;
        public readonly Dictionary<UnitId, bool> WasDead = new Dictionary<UnitId, bool>();

        public Fight(ulong seed, AbilityLibrary library)
        {
            Library = library;
            World = new World(unitCapacity: 48, seed: seed);
            Match = new Match(World, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
                new ProjectileSystem(), new AreaSystem(), new EconomySystem(), new DeathSystem(),
            });
            Rng = new Pcg32(seed, 99); // the test's own stream, separate from the world's
        }
    }

    private static AbilityLibrary LoadLibrary()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return AbilityLibrary.Load(Library, registry);
    }

    private static Unit SpawnRandom(Fight f, TeamId team, bool claimant)
    {
        Pcg32 rng = f.Rng;
        Vec2 at = new Vec2(rng.Range(-15, 15), rng.Range(-15, 15));
        Unit u = f.World.Units.Spawn(team, at, rng.Range(0.3f, 0.8f));
        u.Role = claimant ? UnitRole.Claimant : UnitRole.Expendable;
        u.RespawnPoint = team == TeamId.Team1 ? new Vec2(-20, 0) : new Vec2(20, 0);
        u.Stats.SetBase(StatId.MaxHealth, rng.Range(300, 900), perLevel: 80);
        u.Stats.SetBase(StatId.MaxResource, rng.Range(0, 400), perLevel: 30);
        // A third get no regen at all: regen clamps to the maximum every tick and once hid a broken bound.
        bool regen = rng.NextInt(3) != 0;
        u.Stats.SetBase(StatId.HealthRegen, regen ? rng.Range(0, 8) : 0f);
        u.Stats.SetBase(StatId.ResourceRegen, regen ? rng.Range(0, 10) : 0f);
        u.Stats.SetBase(StatId.AttackDamage, rng.Range(20, 80));
        u.Stats.SetBase(StatId.AbilityPower, rng.Range(0, 150));
        u.Stats.SetBase(StatId.Armor, rng.Range(-20, 80));
        u.Stats.SetBase(StatId.Resist, rng.Range(-20, 80));
        u.Stats.SetBase(StatId.AttackSpeed, rng.Range(0.5f, 2.5f));
        u.Stats.SetBase(StatId.AttackRange, rng.Range(1, 6));
        u.Stats.SetBase(StatId.MoveSpeed, rng.Range(2, 5));
        u.Stats.SetBase(StatId.AbilityHaste, rng.Range(0, 60));
        u.AutoAttack.ProjectileSpeed = rng.NextInt(2) == 0 ? 0f : rng.Range(10, 30);
        u.RestoreFullHealth();
        u.RestoreFullResource();
        u.GoldBounty = claimant ? 300 : 20;
        u.ExperienceBounty = claimant ? 300 : 60;
        for (int slot = 0; slot < 4; slot++)
        {
            u.Abilities.Assign(slot, f.Library.Get(AbilityIds[rng.NextInt(AbilityIds.Length)]));
            int ranks = 1 + rng.NextInt(3);
            for (int r = 0; r < ranks; r++) u.Abilities.Learn(slot);
        }
        return u;
    }

    private static Unit? RandomUnit(Fight f)
    {
        f.Scratch.Clear();
        foreach (Unit u in f.World.Units) f.Scratch.Add(u);
        return f.Scratch.Count == 0 ? null : f.Scratch[f.Rng.NextInt(f.Scratch.Count)];
    }

    private static void IssueRandomCommands(Fight f)
    {
        Pcg32 rng = f.Rng;
        int count = rng.NextInt(6);
        for (int i = 0; i < count; i++)
        {
            Unit? actor = RandomUnit(f);
            Unit? other = RandomUnit(f);
            if (actor == null) return;
            Vec2 point = new Vec2(rng.Range(-20, 20), rng.Range(-20, 20));
            UnitId otherId = other?.Id ?? UnitId.None;
            switch (rng.NextInt(10))
            {
                case 0: case 1: f.World.Commands.Enqueue(Command.Move(actor.Id, point)); break;
                case 2: case 3: f.World.Commands.Enqueue(Command.Attack(actor.Id, otherId)); break;
                case 4: case 5: case 6: f.World.Commands.Enqueue(Command.Cast(actor.Id, rng.NextInt(4), point, otherId)); break;
                case 7: f.World.Commands.Enqueue(Command.Stop(actor.Id)); break;
                case 8: f.World.Commands.Enqueue(Command.LevelUp(actor.Id, rng.NextInt(6))); break;
                default: // malformed: must be rejected, never crash or corrupt state
                    f.World.Commands.Enqueue(rng.NextInt(2) == 0
                        ? Command.Cast(actor.Id, rng.NextInt(20) - 10, new Vec2(float.NaN, 1))
                        : Command.Move(actor.Id, new Vec2(float.PositiveInfinity, 0)));
                    break;
            }
        }
    }

    private static void Churn(Fight f)
    {
        // Keep the fight populated: new Levies keep coming, as waves will.
        if (f.World.Units.Count < 30 && f.Rng.NextInt(20) == 0)
            SpawnRandom(f, f.Rng.NextInt(2) == 0 ? TeamId.Team1 : TeamId.Team2, claimant: false);
    }

    /// <summary>Remembers each slot's ready tick so a cast going off can be checked against it.</summary>
    private sealed class CooldownLedger
    {
        private readonly Dictionary<(int Index, int Generation, int Slot), long> _readyAt = new();

        public void Check(Unit u, long tick, string where)
        {
            for (int s = 0; s < AbilitySlots.Count; s++)
            {
                AbilitySlot slot = u.Abilities[s];
                var key = (u.Id.Index, u.Id.Generation, s);
                long previous = _readyAt.TryGetValue(key, out long p) ? p : 0;
                if (slot.ReadyAtTick != previous)
                {
                    // It changed, so the ability went off this tick: it must have been ready, and its new cooldown
                    // must be the ability's cooldown after haste, counted from now.
                    Assert.That(previous, Is.LessThanOrEqualTo(tick), $"{where}: {u.Id} slot {s} cast before it was ready");
                    long expected = tick + CastRules.CooldownTicks(slot.Definition!, slot.Rank, u.Stats);
                    Assert.That(slot.ReadyAtTick, Is.EqualTo(expected), $"{where}: {u.Id} slot {s} cooldown length");
                    Assert.That(slot.ReadyAtTick, Is.GreaterThan(tick), $"{where}: {u.Id} slot {s} zero cooldown");
                    _readyAt[key] = slot.ReadyAtTick;
                }
            }
        }
    }

    private static void CheckInvariants(Fight f, CooldownLedger ledger, string where)
    {
        long tick = f.World.Tick;
        foreach (Unit u in f.World.Units)
        {
            bool wasDead = f.WasDead.TryGetValue(u.Id, out bool d) && d;
            if (u.IsDead && !wasDead) f.Deaths++;
            if (!u.IsDead && wasDead)
            {
                f.Respawns++;
                Assert.That(u.Position, Is.EqualTo(u.RespawnPoint), $"{where}: {u.Id} respawned away from its respawn point");
                Assert.That(u.Health, Is.EqualTo(u.Stats.Get(StatId.MaxHealth)), $"{where}: {u.Id} respawned without full health");
            }
            f.WasDead[u.Id] = u.IsDead;
            for (int s = 0; s < 4; s++)
                if (u.Abilities[s].ReadyAtTick == tick + CastRules.CooldownTicks(u.Abilities[s].Definition!, u.Abilities[s].Rank, u.Stats) &&
                    u.Abilities[s].Rank > 0)
                    f.AbilitiesCast.Add(u.Abilities[s].Definition!.Id);

            float maxHealth = u.Stats.Get(StatId.MaxHealth);
            Assert.That(float.IsFinite(u.Health), Is.True, $"{where}: {u.Id} health not finite");
            Assert.That(u.Health, Is.GreaterThanOrEqualTo(0f), $"{where}: {u.Id} negative health");
            Assert.That(u.Health, Is.LessThanOrEqualTo(maxHealth + 1e-3f), $"{where}: {u.Id} health {u.Health} above max {maxHealth}");

            float maxResource = u.Stats.Get(StatId.MaxResource);
            Assert.That(u.Resource, Is.InRange(0f, maxResource + 1e-3f), $"{where}: {u.Id} resource {u.Resource} outside 0–{maxResource}");

            Assert.That(u.Position.IsFinite, Is.True, $"{where}: {u.Id} position not finite");
            Assert.That(u.Shields.Total, Is.GreaterThanOrEqualTo(0f), $"{where}: {u.Id} negative shield");
            Assert.That(u.AutoAttack.CooldownLeft, Is.GreaterThanOrEqualTo(0f), $"{where}: {u.Id} negative attack cooldown");
            Assert.That(u.Stats.Level, Is.InRange(1, Progression.MaxLevel), $"{where}: {u.Id} level");
            Assert.That(u.SkillPoints, Is.GreaterThanOrEqualTo(0), $"{where}: {u.Id} skill points");

            if (u.IsDead)
            {
                Assert.That(u.Health, Is.EqualTo(0f), $"{where}: {u.Id} dead with health");
                Assert.That(u.Order.Type, Is.EqualTo(OrderType.None).Or.Matches<OrderType>(_ => !u.DeathProcessed),
                    $"{where}: {u.Id} dead with an order");
                Assert.That(u.Role, Is.Not.EqualTo(UnitRole.Expendable).Or.Matches<UnitRole>(_ => !u.DeathProcessed),
                    $"{where}: {u.Id} expendable corpse left in the match");
            }

            for (int s = 0; s < AbilitySlots.Count; s++)
            {
                AbilitySlot slot = u.Abilities[s];
                if (slot.Definition != null) Assert.That(slot.Rank, Is.InRange(0, slot.Definition.MaxRank), $"{where}: {u.Id} rank");
            }
            ledger.Check(u, tick, where);
        }
    }

    [TestCase(1UL), TestCase(2UL), TestCase(3UL), TestCase(4UL), TestCase(5UL), TestCase(6UL), TestCase(7UL), TestCase(8UL)]
    [TestCase(1234UL), TestCase(987654321UL), TestCase(0xDEADBEEFUL), TestCase(42UL)]
    public void Random_fights_keep_health_resource_and_cooldowns_in_bounds(ulong seed)
    {
        var f = new Fight(seed, LoadLibrary());
        for (int i = 0; i < 12; i++) SpawnRandom(f, i % 2 == 0 ? TeamId.Team1 : TeamId.Team2, claimant: i < 8);
        var ledger = new CooldownLedger();

        for (int t = 0; t < Ticks; t++)
        {
            IssueRandomCommands(f);
            Churn(f);
            f.Match.Step();
            CheckInvariants(f, ledger, $"seed {seed}, tick {f.World.Tick}");
        }

        TestContext.Out.WriteLine($"seed {seed}: deaths {f.Deaths}, respawns {f.Respawns}, abilities {f.AbilitiesCast.Count}");
        // Guard against a property test that passes because nothing happened.
        Assert.That(f.Deaths, Is.GreaterThanOrEqualTo(3), "claimants died");
        Assert.That(f.Respawns, Is.GreaterThanOrEqualTo(1), "claimants respawned");
        Assert.That(f.AbilitiesCast, Has.Count.EqualTo(AbilityIds.Length), "every ability went off: " + string.Join(", ", f.AbilitiesCast));
    }

    [Test]
    public void Random_fights_are_deterministic()
    {
        AbilityLibrary library = LoadLibrary();
        ulong RunOnce()
        {
            var f = new Fight(77, library);
            for (int i = 0; i < 12; i++) SpawnRandom(f, i % 2 == 0 ? TeamId.Team1 : TeamId.Team2, claimant: i < 8);
            for (int t = 0; t < 1500; t++)
            {
                IssueRandomCommands(f);
                Churn(f);
                f.Match.Step();
            }
            return new StateHasher().Hash(f.World);
        }

        ulong first = RunOnce();
        ulong second = RunOnce();
        Assert.That(second, Is.EqualTo(first));
    }
}
