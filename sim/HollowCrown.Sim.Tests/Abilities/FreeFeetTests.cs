using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Abilities;

/// <summary>
/// What moves its caster needs free feet (docs/BLUEPRINT.md §5): rooted, a dash is not cast at all, so it costs neither
/// mana nor its cooldown.
/// </summary>
public class FreeFeetTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static readonly string[] Movers =
    {
        "kesh.smoke_step", "ilse.slip_the_line", "rook.recoil", "linnet.slip_away", "linnet.word_in_the_dark", "maud.scurry", "corvin.up_the_flue",
        "piers.side_step", "rolf.after_them", "wilmot.up_again", "fulk.lure", "dunstan.put_to_the_plough", "tamsin.pack_up", "hedda.down_the_run",
        "ambrose.out_of_the_back", "nell.through_the_hedge", "osmund.head_them_off", "odo.change_ends",
        "tibb.short_cut", "tibb.the_last_post", "alard.wade", "barnaby.ferry_over", "barnaby.everyone_aboard",
        "florian.glissade", "duke.between_your_legs", "fitch.jumping_jack", "capel.butt",
    };

    private World _world = null!;
    private Match _match = null!;
    private Unit _me = null!, _foe = null!;

    /// <summary>The Claimant of this ability with a foe two metres off; which slot it is in.</summary>
    private int Seat(string ability)
    {
        ClaimantDefinition who = All().First(c => c.Abilities.Any(a => a.Id == ability));
        MatchConfig config = MatchConfig.Standard(1, 5);
        config.Team1 = new[] { who.Id };
        MatchSession s = MatchFactory.Create(Content, config);
        (_world, _match, _me) = (s.World, s.Match, s.Team1[0]);
        _me.Position = new Vec2(100f, 64f); // the fountain would give the mana back
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _me.Abilities.Learn(slot);
        _me.RestoreFullResource();
        _foe = _world.Units.Spawn(TeamId.Team2, _me.Position + new Vec2(2f, 0f), 0.4f);
        _foe.Stats.SetBase(StatId.MaxHealth, 1e6f);
        _foe.RestoreFullHealth();
        if (ability == "wilmot.up_again") foreach (IEffect dig in Content.Abilities.Get("wilmot.dig").Effects) dig.Apply(new EffectContext(_world, _me, 1, _me.Position, null)); // a grave
        _match.Step();
        return who.Abilities.ToList().FindIndex(a => a.Id == ability);
    }

    private static IEnumerable<ClaimantDefinition> All()
    {
        for (int i = 0; i < Content.Claimants.Count; i++) yield return Content.Claimants[i];
    }

    private void Hold(StatusKind kind, int ticks) => _me.ApplyStatus(kind, _world.NewModifierSource(), _foe.Id, _world.Tick, ticks);

    private void Cast(int slot) => _world.Commands.Enqueue(Command.Cast(_me.Id, slot, _foe.Position, _foe.Id));

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void These_move_their_caster_and_no_others()
    {
        string[] found = All().SelectMany(c => c.Abilities).Where(a => a.NeedsFeet).Select(a => a.Id).ToArray();
        Assert.That(found, Is.EquivalentTo(Movers));
        for (int i = 0; i < Content.Spells.Count; i++) Assert.That(Content.Spells[i].NeedsFeet, Is.False, "Candle Step and the rest go rooted or not");
    }

    [TestCaseSource(nameof(Movers))]
    public void Rooted_it_is_not_cast_and_costs_nothing_and_free_again_it_is(string ability)
    {
        int slot = Seat(ability);
        float mana = _me.Resource;
        Hold(StatusKind.Root, 40);
        Cast(slot);
        Run(30);
        Assert.That((_me.Abilities[slot].IsReady(_world.Tick), _me.Resource >= mana, _me.HeldCast.IsActive, _me.Order.Type), Is.EqualTo((true, true, false, OrderType.None)));
        Run(15);
        Cast(slot);
        Run(12);
        Assert.That((_me.Abilities[slot].IsReady(_world.Tick), _me.Resource < mana), Is.EqualTo((false, mana > 0f)), "paid for, by whoever has mana");
    }

    [Test]
    public void Pressed_just_before_the_root_ends_it_waits_for_that()
    {
        int slot = Seat("kesh.smoke_step");
        Vec2 from = _me.Position;
        Hold(StatusKind.Root, HeldCast.WaitTicks);
        Cast(slot);
        Run(2);
        Assert.That(_me.HeldCast.IsActive, Is.True);
        Run(HeldCast.WaitTicks + 10);
        Assert.That((_me.Abilities[slot].IsReady(_world.Tick), Vec2.Distance(_me.Position, from) > 1f), Is.EqualTo((false, true)));
    }

    [Test]
    public void A_root_breaks_a_leap_that_winds_up_and_no_other_cast()
    {
        int leap = Seat("linnet.word_in_the_dark");
        float mana = _me.Resource;
        Cast(leap);
        Run(2);
        Assert.That(_me.Casting.IsActive, Is.True);
        Hold(StatusKind.Root, 60);
        Run(20);
        Assert.That((_me.Abilities[leap].IsReady(_world.Tick), _me.Resource >= mana), Is.EqualTo((true, true)));

        int shot = Seat("quill.final_edict");
        Cast(shot);
        Run(2);
        Assert.That(_me.Casting.IsActive, Is.True);
        Hold(StatusKind.Root, 60);
        Run(30);
        Assert.That(_me.Abilities[shot].IsReady(_world.Tick), Is.False, "that needs no feet");
    }

    [Test]
    public void A_bot_knows_it()
    {
        int slot = Seat("maud.scurry");
        Assert.That(Able(), Is.EqualTo((true, true)));
        float mana = _me.Resource;
        _me.AddResource(-mana);
        Assert.That(Able(), Is.EqualTo((false, false)), "nothing to pay with");
        _me.AddResource(mana);
        Hold(StatusKind.Slow, 60);
        Assert.That(Able(), Is.EqualTo((true, true)));
        Hold(StatusKind.Root, 60);
        Assert.That(Able(), Is.EqualTo((false, true)));
        Hold(StatusKind.Silence, 60);
        Assert.That(Able(), Is.EqualTo((false, false)));

        (bool Dash, bool Other) Able()
        {
            var self = new BotSelf();
            self.CopyFrom(_me, _world.Tick);
            return (self.IsAble(slot, _world.Tick), self.IsAble((slot + 1) % 4, _world.Tick));
        }
    }
}
