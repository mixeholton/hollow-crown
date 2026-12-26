using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>What a fallen player is told of its death (M10).</summary>
public class DeathRecapTests
{
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(MatchFactoryTests.Content());

    private readonly byte[] _buffer = new byte[4096];
    private MatchSession _session = null!;
    private World World => _session.World;
    private Unit _me = null!, _foe = null!, _other = null!;

    [SetUp]
    public void SetUp()
    {
        _session = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(5, 3));
        (_me, _foe, _other) = (_session.Team1[0], _session.Team2[0], _session.Team2[1]);
        Step(60);
    }

    private void Step(int ticks)
    {
        for (int t = 0; t < ticks; t++) _session.Match.Step();
    }

    private void Hit(Unit? by, Unit on, float amount, DamageType type = DamageType.True, string ability = "") => World.Combat.Deal(by, on, type, amount, ability);

    /// <summary>The recap of the latest death.</summary>
    private DeathRecap Latest()
    {
        var recap = new DeathRecap();
        recap.Capture(World, World.Score.Recent(World.Score.RecentFalls - 1), Wire);
        return recap;
    }

    private static string[] Lines(DeathRecap recap) => Enumerable.Range(0, recap.Count).Select(i =>
        $"{Wire.Archetype(recap[i].Source)} {Wire.Ability(recap[i].Ability)} {recap[i].Type} {recap[i].Amount} x{recap[i].Hits}{(recap[i].Killed ? " killed" : "")}").ToArray();

    private DeathRecap? Read(int count, int skip = 0) => DeathRecap.TryRead(new BitReader(_buffer.Skip(skip).ToArray(), count), Wire);

    [Test]
    public void It_adds_up_what_each_ability_did_the_latest_first()
    {
        Hit(_foe, _me, 10f);
        Step(30);
        Hit(_other, _me, 20.4f, ability: "kesh.betrayal");
        Hit(_foe, _me, 11f);
        Hit(_other, _me, 20.4f, ability: "kesh.betrayal");
        Hit(_foe, _session.Team1[1], 50f); // of somebody else
        float left = _me.Health;
        Hit(_other, _me, 1e6f, ability: "kesh.turncloak");
        Step(1);
        DeathRecap recap = Latest();
        Assert.That(Lines(recap), Is.EqualTo(new[]
        {
            $"claimant.kesh kesh.turncloak True {Math.Ceiling(left)} x1 killed", "claimant.kesh kesh.betrayal True 41 x2", "claimant.grael  True 21 x2",
        }));
        Assert.That((recap.Tick, recap.Lasted, Wire.Archetype(recap.Killer)), Is.EqualTo(((uint)World.Tick, 31, "claimant.kesh")));
    }

    [Test]
    public void Types_of_damage_are_kept_apart()
    {
        Hit(_foe, _me, 10f, DamageType.Physical, "grael.shield_bash");
        Hit(_foe, _me, 1e6f, DamageType.Magic, "grael.shield_bash");
        Step(1);
        Assert.That(Lines(Latest()).Select(l => l.Split(' ')[2]), Is.EqualTo(new[] { "Magic", "Physical" }));
    }

    [Test]
    public void It_looks_back_so_long_and_no_longer()
    {
        const int Window = DeathRecap.Seconds * SimInfo.TicksPerSecond;
        Hit(_foe, _me, 10f, ability: "grael.shield_bash"); // at tick t, too old by one when it falls at t + Window
        Step(1);
        Hit(_foe, _me, 12f);
        Step(Window - 1);
        Hit(_other, _me, 1e6f);
        Step(1);
        DeathRecap recap = Latest();
        Assert.That(recap.Count, Is.EqualTo(1), "both are too old");

        _me = _session.Team1[1];
        Hit(_foe, _me, 12f);
        Step(Window - 1);
        Hit(_other, _me, 1e6f);
        Step(1);
        recap = Latest();
        Assert.That((recap.Count, recap.Lasted), Is.EqualTo((1, 1)), "a tick too old");

        _me = _session.Team1[2];
        Hit(_foe, _me, 12f);
        Step(Window - 2);
        Hit(_other, _me, 1e6f);
        Step(1);
        recap = Latest();
        Assert.That((recap.Count, recap.Lasted), Is.EqualTo((2, Window - 1)), "just young enough");
    }

    [Test]
    public void The_life_before_is_not_told_again()
    {
        Hit(_foe, _me, 1e6f, ability: "grael.shield_bash");
        Step(1);
        while (_me.IsDead) Step(1);
        long back = World.Tick;
        Hit(_other, _me, 1e6f);
        Step(1);
        Assert.That(back - Latest().Tick, Is.LessThan(DeathRecap.Seconds * SimInfo.TicksPerSecond), "it was back soon enough for the old log to be there");
        Assert.That(Latest().Count, Is.EqualTo(1));
    }

    [Test]
    public void A_kill_that_nobody_has_names_nobody()
    {
        Hit(null, _me, 1e6f);
        Step(1);
        DeathRecap recap = Latest();
        Assert.That((recap.Killer, Lines(recap).Single()), Is.EqualTo((0, $"  True {recap[0].Amount} x1 killed")));
    }

    [Test]
    public void More_kinds_than_it_holds_leave_the_oldest_out_and_many_hits_are_many()
    {
        string[] abilities = MatchFactoryTests.Content().Abilities.Ids.Take(DeathRecap.MaxLines + 2).ToArray();
        foreach (string ability in abilities) Hit(_foe, _me, 1f, ability: ability);
        for (int i = 0; i < 300; i++) Hit(_foe, _me, 0.5f, ability: abilities[^1]);
        Hit(_foe, _me, 1e6f, ability: abilities[^1]);
        Step(1);
        DeathRecap recap = Latest();
        Assert.That(recap.Count, Is.EqualTo(DeathRecap.MaxLines));
        Assert.That((Wire.Ability(recap[0].Ability), recap[0].Hits, recap[0].Killed), Is.EqualTo((abilities[^1], DeathRecap.MaxHits, true)), "the last of them killed");
        Assert.That(Wire.Ability(recap[recap.Count - 1].Ability), Is.EqualTo(abilities[2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = recap[recap.Count]);

        Assert.That(recap.Write(new BitWriter(_buffer)), Is.True, "and it all goes into one message");
    }

    [Test]
    public void It_goes_over_the_wire_as_it_is_and_nothing_malformed_does()
    {
        Hit(_foe, _me, 10f, DamageType.Physical);
        Hit(_other, _me, 20f, DamageType.Magic, "kesh.betrayal");
        Hit(_other, _me, 1e6f, ability: "kesh.turncloak");
        Step(1);
        DeathRecap recap = Latest();
        var w = new BitWriter(_buffer);
        Assert.That(recap.Write(w), Is.True);
        DeathRecap read = Read(w.ByteCount)!;
        Assert.That(Lines(read), Is.EqualTo(Lines(recap)));
        Assert.That((read.Tick, read.Lasted, read.Killer), Is.EqualTo((recap.Tick, recap.Lasted, recap.Killer)));

        for (int cut = 0; cut < w.ByteCount; cut++) Assert.That(Read(cut), Is.Null, $"cut at {cut}");
        Assert.That(Read(w.ByteCount + 1), Is.Null, "bytes left over");
        byte[] good = _buffer.Take(w.ByteCount).ToArray();
        _buffer[0] = (byte)MessageType.Recording;
        Assert.That(Read(w.ByteCount), Is.Null, "another kind of message");
        var random = new Random(5);
        for (int i = 0; i < 2000; i++)
        {
            good.CopyTo(_buffer, 0);
            for (int k = 0; k < 3; k++) _buffer[1 + random.Next(w.ByteCount - 1)] = (byte)random.Next(256);
            DeathRecap? odd = Read(w.ByteCount);
            if (odd == null) continue;
            Assert.DoesNotThrow(() => Lines(odd), "whatever is taken has names");
            Assert.That(Enumerable.Range(0, odd.Count).All(l => odd[l].Amount >= 0), Is.True);
            Assert.That(odd.Killer, Is.InRange(0, Wire.ArchetypeCount - 1));
        }
        Assert.That(recap.Write(new BitWriter(new byte[5])), Is.False, "no room");
    }

    [TestCase(1u, 1u, 1u, 100u, true)]
    [TestCase(0u, 0u, 0u, (uint)Quantize.MaxWhole, true)]
    [TestCase(100_000u, 1u, 1u, 100u, false)]
    [TestCase(1u, 100_000u, 1u, 100u, false)]
    [TestCase(1u, 1u, 100_000u, 100u, false)]
    [TestCase(1u, 1u, 1u, (uint)Quantize.MaxWhole + 1, false)]
    [TestCase(1u, 1u, 1u, uint.MaxValue, false)]
    public void What_there_is_not_is_refused(uint killer, uint source, uint ability, uint amount, bool taken)
    {
        var w = new BitWriter(_buffer);
        w.WriteBits((uint)MessageType.DeathRecap, 8);
        w.WriteVarUInt(900);
        w.WriteRanged(30, 0, DeathRecap.Seconds * SimInfo.TicksPerSecond);
        w.WriteVarUInt(killer);
        w.WriteRanged(1, 0, DeathRecap.MaxLines);
        w.WriteVarUInt(source);
        w.WriteVarUInt(ability);
        w.WriteRanged((int)DamageType.Magic, 0, (int)DamageType.True);
        w.WriteVarUInt(amount);
        w.WriteRanged(3, 0, DeathRecap.MaxHits);
        w.WriteBool(true);
        Assert.That(Read(w.ByteCount) != null, Is.EqualTo(taken));
    }
}
