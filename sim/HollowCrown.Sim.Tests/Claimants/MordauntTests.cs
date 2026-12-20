using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Mordaunt, the Headsman: hits fill a Sentence; above the victim's health he can execute (docs/BLUEPRINT.md §13).</summary>
public class MordauntTests
{
    private const int Execution = AbilitySlots.Ultimate;

    private World _world = null!;
    private Match _match = null!;
    private Unit _headsman = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(16, seed: 9);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new SentenceSystem(), new DeathSystem(),
        });
        _headsman = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.mordaunt"), TeamId.Team1, V(10, 10));
        _headsman.Stats.Level = 6;
        _headsman.Abilities.Learn(Execution);
    }

    private Unit Victim(Vec2 at, float health = 1000f)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, health);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void His_damage_fills_the_victims_Sentence_and_nobody_elses_does()
    {
        Unit victim = Victim(V(12, 10));
        Unit bystander = _world.Units.Spawn(TeamId.Team1, V(9, 9), 0.5f);

        _world.Combat.Deal(_headsman, victim, DamageType.True, 300f);
        Assert.That(victim.Sentence, Is.EqualTo(300f));
        Assert.That(victim.SentencedBy, Is.EqualTo(_headsman.Id));

        _world.Combat.Deal(bystander, victim, DamageType.True, 200f);
        Assert.That(victim.Sentence, Is.EqualTo(300f), "only the Headsman's blows count");

        victim.Shields.Add(_world.NewModifierSource(), 100f, _world.Tick + 100);
        _world.Combat.Deal(_headsman, victim, DamageType.True, 150f);
        Assert.That(victim.Sentence, Is.EqualTo(350f), "what the shield took is not owed");
    }

    [Test]
    public void When_the_Sentence_passes_their_health_Execution_kills_and_before_that_it_only_hurts()
    {
        Unit victim = Victim(V(12, 10));
        _world.Combat.Deal(_headsman, victim, DamageType.True, 450f); // owes 450, has 550
        Assert.That(ExecuteEffect.CanExecute(_headsman, victim), Is.False);
        _world.Commands.Enqueue(Command.Cast(_headsman.Id, Execution, victim.Position, victim.Id));
        Run(15);
        Assert.That(victim.IsDead, Is.False, "not yet: a heavy blow instead");
        Assert.That(victim.Health, Is.LessThan(550f));

        Run((int)SimInfo.SecondsToTicks(80)); // the ultimate's cooldown (long enough for any Sentence to fade)
        Unit doomed = Victim(V(11, 12));
        _world.Combat.Deal(_headsman, doomed, DamageType.True, 520f); // owes 520, has 480
        doomed.Shields.Add(_world.NewModifierSource(), 5000f, _world.Tick + 1000);
        Assert.That(ExecuteEffect.CanExecute(_headsman, doomed), Is.True);
        _world.Commands.Enqueue(Command.Cast(_headsman.Id, Execution, doomed.Position, doomed.Id));
        Run(15);
        Assert.That(doomed.IsDead, Is.True, "executed through any shield");
        Assert.That(doomed.Killer, Is.EqualTo(_headsman.Id));
    }

    [Test]
    public void Escaping_lets_the_Sentence_fade_after_four_seconds()
    {
        Unit victim = Victim(V(12, 10));
        _world.Combat.Deal(_headsman, victim, DamageType.True, 300f);
        long hit = _world.Tick;

        while (_world.Tick < hit + SimInfo.SecondsToTicks(SentenceSystem.FadeDelaySeconds) - 1) _match.Step();
        Assert.That(victim.Sentence, Is.EqualTo(300f), "holds while he is near the fight");

        Run((int)SimInfo.TicksPerSecond + 1);
        Assert.That(victim.Sentence, Is.EqualTo(300f - 150f).Within(5f), "15% of max health a second");
        Run((int)SimInfo.TicksPerSecond * 2);
        Assert.That(victim.Sentence, Is.EqualTo(0f));
        Assert.That(victim.SentencedBy, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void Death_wipes_the_Sentence_and_unknown_passives_are_content_errors()
    {
        Unit victim = Victim(V(12, 10));
        _world.Combat.Deal(_headsman, victim, DamageType.True, 300f);
        _world.Combat.Deal(null, victim, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(victim.Sentence, Is.EqualTo(0f));

        const string json = """
        { "schema": 1, "claimants": [ { "id": "x", "name": "X", "role": "Mid", "radius": 0.5, "sight": 10,
          "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] },
          "abilities": [], "passive": { "type": "Lifesteal", "ratio": 1 } } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => ClaimantCatalogue.Load(json, ClaimantCatalogueTests.Abilities()))!.Errors);
        Assert.That(all, Does.Contain("unknown passive 'Lifesteal'"));
    }

    [Test]
    public void Sentences_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit victim = Victim(V(11.5f, 10), 3000f);
            _world.Commands.Enqueue(Command.Attack(_headsman.Id, victim.Id));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i == 300) _world.Commands.Enqueue(Command.Stop(_headsman.Id));
                if (i == 600) _world.Commands.Enqueue(Command.Cast(_headsman.Id, Execution, victim.Position, victim.Id));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
