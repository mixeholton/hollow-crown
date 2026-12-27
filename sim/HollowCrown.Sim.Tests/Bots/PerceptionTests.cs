using System;
using System.Linq;
using System.Reflection;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Tests.Vision;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>Bots see only what their team sees (docs/BLUEPRINT.md §6.1): a per-team perception, no World.</summary>
public class PerceptionTests
{
    private World _world = null!;
    private Match _match = null!;
    private TeamPerception _seen = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(64, seed: 1) { Vision = VisionGrid.Build(MapLoader.Load(VisionTests.Small)) };
        _match = new Match(_world, new ISimSystem[] { new VisionSystem() });
        _seen = new TeamPerception(TeamId.Team1, _world.Units.Capacity);
    }

    private Unit Add(TeamId team, Vec2 at, UnitRole role = UnitRole.Claimant, float sight = 0f)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = role;
        u.SightRange = sight;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.RestoreFullHealth();
        return u;
    }

    private void Look()
    {
        for (int i = 0; i < 3; i++) _match.Step(); // vision refreshes every third tick
        _seen.Update(_world);
    }

    private Sighting? Find(Unit u)
    {
        for (int i = 0; i < _seen.Count; i++) if (_seen[i].Id == u.Id) return _seen[i];
        return null;
    }

    [Test]
    public void It_holds_its_own_team_what_the_team_sees_and_the_map_structures_but_nothing_in_the_fog()
    {
        Unit scout = Add(TeamId.Team1, V(5, 10), sight: 8);
        Unit near = Add(TeamId.Team2, V(9, 10));
        Unit far = Add(TeamId.Team2, V(35, 10));
        Unit monster = Add(TeamId.Neutral, V(20, 3), UnitRole.Expendable);
        Unit tower = Add(TeamId.Team2, V(36, 16), UnitRole.Structure);
        Look();

        Assert.That(Find(scout)!.Value.Visible, Is.True);
        Assert.That(Find(near)!.Value.Position, Is.EqualTo(near.Position));
        Assert.That(Find(far), Is.Null, "in the fog: not even its existence");
        Assert.That(Find(monster), Is.Null);
        Sighting t = Find(tower)!.Value;
        Assert.That(t.Role, Is.EqualTo(UnitRole.Structure), "structures are on the map: always known");
        Assert.That(t.Visible, Is.False);
    }

    /// <summary>Kesh climbs into a Levy, and out of it where nobody sees: no bot hears of either from what it remembers.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void Whether_one_out_of_sight_could_be_hurt_is_as_it_was_last_seen(bool seenGoing)
    {
        Add(TeamId.Team1, V(5, 10), sight: 8);
        Unit kesh = Add(TeamId.Team2, V(9, 10)), host = Add(TeamId.Team2, V(10, 10), UnitRole.Expendable);
        host.Brain.AssignLevy(new global::HollowCrown.Sim.Maps.Lane("road", new[] { V(5, 10), V(30, 10) }), TeamId.Team2);
        Look();
        Assert.That(Find(kesh)!.Value.IsInvulnerable, Is.False);
        foreach (var hide in Setup.MatchFactoryTests.Content().Abilities.Get("kesh.turncloak").Effects)
            hide.Apply(new global::HollowCrown.Sim.Abilities.EffectContext(_world, kesh, 1, host.Position, host));
        if (seenGoing) _seen.Update(_world); // before the vision is made anew
        Look();
        Assert.That((kesh.IsInvulnerable, Find(kesh)!.Value.Visible, Find(kesh)!.Value.IsInvulnerable), Is.EqualTo((true, false, seenGoing)));
    }

    [Test]
    public void An_enemy_Claimant_that_slips_into_the_fog_is_remembered_where_it_was_last_seen()
    {
        Add(TeamId.Team1, V(5, 10), sight: 8);
        Unit claimant = Add(TeamId.Team2, V(9, 10));
        Unit levy = Add(TeamId.Team2, V(8, 9), UnitRole.Expendable);
        Look();
        long seenAt = _world.Tick;

        claimant.Position = V(35, 10);
        levy.Position = V(35, 12);
        Look();
        Sighting memory = Find(claimant)!.Value;
        Assert.That(memory.Visible, Is.False);
        Assert.That(memory.Position, Is.EqualTo(V(9, 10)), "where it was, not where it is");
        Assert.That(memory.SeenAtTick, Is.InRange(seenAt - 2, seenAt));
        Assert.That(Find(levy), Is.Null, "Levies are not worth remembering");

        claimant.Position = V(10, 10);
        Look();
        Assert.That(Find(claimant)!.Value.Visible, Is.True);
        Assert.That(Find(claimant)!.Value.Position, Is.EqualTo(V(10, 10)));
    }

    [Test]
    public void An_enemy_seen_dying_is_forgotten_and_fallen_allies_are_left_out()
    {
        Add(TeamId.Team1, V(5, 10), sight: 8);
        Unit doomed = Add(TeamId.Team2, V(9, 10));
        Unit friend = Add(TeamId.Team1, V(4, 10));
        Look();
        _world.Combat.Deal(null, doomed, DamageType.True, 1e6f);
        _world.Combat.Deal(null, friend, DamageType.True, 1e6f);
        Look();
        Assert.That(Find(doomed), Is.Null);
        Assert.That(Find(friend), Is.Null);
        doomed.Position = V(35, 10); // out of sight while dead: the memory must not come back
        Look();
        Assert.That(Find(doomed), Is.Null);
    }

    [Test]
    public void A_fogged_structure_shows_its_health_as_last_seen_and_a_fallen_one_seen_falling_is_gone()
    {
        Unit scout = Add(TeamId.Team1, V(5, 10), sight: 8);
        Unit tower = Add(TeamId.Team2, V(9, 10), UnitRole.Structure);
        Unit unseen = Add(TeamId.Team2, V(36, 16), UnitRole.Structure);
        _world.Combat.Deal(null, unseen, DamageType.True, 200f);
        Look();
        Assert.That(Find(unseen)!.Value.Health, Is.EqualTo(500f), "never seen: assumed whole, not its live 300");

        _world.Combat.Deal(null, tower, DamageType.True, 100f);
        Look();
        Assert.That(Find(tower)!.Value.Health, Is.EqualTo(400f));
        scout.Position = V(1, 1); // look away
        _world.Combat.Deal(null, tower, DamageType.True, 300f);
        Look();
        Assert.That(Find(tower)!.Value.Visible, Is.False);
        Assert.That(Find(tower)!.Value.Health, Is.EqualTo(400f), "what it was, not the live 100");

        scout.Position = V(5, 10);
        _world.Combat.Deal(null, tower, DamageType.True, 1e6f);
        Look();
        scout.Position = V(1, 1);
        Look();
        Assert.That(Find(tower), Is.Null, "seen falling: known to be rubble");
    }

    [Test]
    public void Updating_allocates_nothing()
    {
        Add(TeamId.Team1, V(5, 10), sight: 8);
        for (int i = 0; i < 20; i++) Add(TeamId.Team2, V(6 + i, 10));
        Look();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++) _seen.Update(_world);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }

    [Test]
    public void A_bot_is_never_handed_the_world()
    {
        MethodInfo think = typeof(IBot).GetMethod(nameof(IBot.Think))!;
        Assert.That(think.GetParameters().Select(p => p.ParameterType), Is.EqualTo(new[] { typeof(BotContext) }));
        Type[] reachable = typeof(BotContext).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)
            .Concat(typeof(BotContext).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.FieldType)).ToArray();
        Assert.That(reachable, Has.None.EqualTo(typeof(World)));
        Assert.That(reachable, Has.None.EqualTo(typeof(UnitPool)));
        Assert.That(reachable, Has.None.EqualTo(typeof(Unit)), "its own Claimant comes as a copy");
        Type[] ofSelf = typeof(BotSelf).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.PropertyType)
            .Concat(typeof(BotSelf).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.FieldType)).ToArray();
        Assert.That(ofSelf, Has.None.EqualTo(typeof(Unit)).And.None.EqualTo(typeof(World)).And.None.EqualTo(typeof(Inventory)));
    }
}
