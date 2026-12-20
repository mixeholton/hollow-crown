using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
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

/// <summary>Quill, the Court Scribe: overlapping glyphs combine into a stronger third effect (docs/BLUEPRINT.md §13).</summary>
public class QuillTests
{
    private const int Fire = 0;
    private const int Binding = 1;

    private World _world = null!;
    private Match _match = null!;
    private Unit _quill = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(16, seed: 10);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new AreaSystem(),
        });
        _quill = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.quill"), TeamId.Team1, V(10, 10));
        _quill.Abilities.Learn(Fire);
        _quill.Abilities.Learn(Binding);
        _quill.Stats.SetBase(StatId.MaxResource, 5000);
        _quill.RestoreFullResource();
    }

    private Unit Enemy(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 3000);
        u.RestoreFullHealth();
        return u;
    }

    private void Cast(int slot, Vec2 at)
    {
        _world.Commands.Enqueue(Command.Cast(_quill.Id, slot, at));
        _match.Step();
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private int Glyphs()
    {
        int n = 0;
        foreach (GroundArea a in _world.Areas) if (a.GlyphKind != 0) n++;
        return n;
    }

    [Test]
    public void A_lone_glyph_burns_or_slows_whoever_stands_in_it()
    {
        Unit a = Enemy(V(15, 10));
        Unit b = Enemy(V(15, 16));
        Cast(Fire, V(15, 10));
        Cast(Binding, V(15, 16));
        Run(30);

        Assert.That(Glyphs(), Is.EqualTo(2), "far apart: no combination");
        Assert.That(a.Health, Is.LessThan(3000f));
        Assert.That(b.Statuses.Has(StatusKind.Slow, _world.Tick), Is.True);
        Assert.That(b.Health, Is.EqualTo(3000f));
    }

    [Test]
    public void Overlapping_fire_and_binding_erase_each_other_and_stun_and_blast_at_the_midpoint()
    {
        Unit middle = Enemy(V(16, 11));
        Unit outside = Enemy(V(23, 11));
        Cast(Fire, V(15, 10));
        Run(3);
        float beforeCombo = middle.Health;
        Cast(Binding, V(17, 12));

        Assert.That(Glyphs(), Is.EqualTo(0), "both glyphs are spent");
        Assert.That(middle.Statuses.Has(StatusKind.Stun, _world.Tick + 1), Is.True);
        Assert.That(beforeCombo - middle.Health, Is.GreaterThanOrEqualTo(150f), "150 at once, against 20 a pulse from one glyph");
        Assert.That(outside.Health, Is.EqualTo(3000f));
    }

    [Test]
    public void Glyphs_of_one_kind_or_of_another_scribe_do_not_combine()
    {
        Cast(Fire, V(15, 10));
        Run((int)SimInfo.SecondsToTicks(5)); // fire's cooldown; the first glyph has faded
        Cast(Fire, V(15, 10));
        Run(1);
        Cast(Fire, V(15.5f, 10));
        Assert.That(Glyphs(), Is.EqualTo(1), "still on cooldown, nothing new");

        Unit rival = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.quill"), TeamId.Team2, V(20, 10));
        rival.Abilities.Learn(Binding);
        _world.Commands.Enqueue(Command.Cast(rival.Id, Binding, V(16, 10)));
        _match.Step();
        Assert.That(Glyphs(), Is.EqualTo(2), "another scribe's ink does not mix with Quill's");
    }

    [Test]
    public void A_glyph_combining_with_itself_is_a_content_error()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        const string json = """
            { "schema": 1, "abilities": [ { "id": "test.ink", "targeting": { "type": "Point", "range": 5 }, "cooldown": 1,
              "effects": [ { "type": "Glyph", "kind": "fire", "radius": 0, "duration": 2, "interval": 0.5,
                "onPulse": [ { "type": "Damage", "damageType": "True", "amount": 1 } ],
                "combos": [ { "with": "fire", "effects": [] } ] } ] } ] }
            """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(json, registry))!.Errors);
        Assert.That(all, Does.Contain("cannot combine with its own kind"));
        Assert.That(all, Does.Contain("radius and duration must be positive"));
    }

    [Test]
    public void Glyph_play_is_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Enemy(V(16, 11));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i % 300 == 0) _world.Commands.Enqueue(Command.Cast(_quill.Id, Fire, V(15, 10)));
                if (i % 300 == 20) _world.Commands.Enqueue(Command.Cast(_quill.Id, Binding, V(17, 12)));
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
