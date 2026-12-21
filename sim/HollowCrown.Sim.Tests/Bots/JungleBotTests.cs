using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Team coordinator (c): the jungler clears its side's camps between fights (docs/BLUEPRINT.md §6.1). Real content
/// and map; only one bot plays, everyone else stands at the fountain.
/// </summary>
public class JungleBotTests
{
    private const long Second = 30;
    private const long CampsAt = 90 * Second;

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly BotDriver Driver;
        public readonly Unit Me;
        public readonly UtilityBot Bot;
        public int Deaths;
        private readonly bool[] _wasUp = new bool[MatchNews.MaxCamps];
        private readonly int[] _clears = new int[3];

        /// <param name="role">Which of Team1's Claimants the bot plays.</param>
        /// <param name="jungler">Team1's jungler, if not the standard line-up's.</param>
        public Rig(BotProfile profile, ClaimantRole role = ClaimantRole.Jungle, string? jungler = null)
        {
            GameContent content = MatchFactoryTests.Content();
            MatchConfig config = MatchConfig.Standard(5, 3);
            if (jungler != null)
                config.Team1 = config.Team1.Select(n => content.Claimants.Get(n).Role == ClaimantRole.Jungle ? "claimant." + jungler : n).ToArray();
            Session = MatchFactory.Create(content, config);
            World = Session.World;
            int seat = Enumerable.Range(0, config.Team1.Count).First(i => content.Claimants.Get(config.Team1[i]).Role == role);
            Me = Session.Team1[seat];
            Bot = (UtilityBot)BotMatch.Seat(Session, content, config, (u, s, phase) => new UtilityBot(u, s, phase, profile))
                .First(b => b.Unit == Me.Id);
            Driver = new BotDriver(World, new IBot[] { Bot });
        }

        public void RunTo(long tick)
        {
            while (World.Tick < tick && !World.IsOver)
            {
                bool wasDead = Me.IsDead;
                Driver.Think();
                Session.Match.Step();
                if (Me.IsDead && !wasDead && World.Tick >= CampsAt) Deaths++; // alone in its lane before that, it may die to a wave
                MatchNews news = Driver.News;
                for (int i = 0; i < news.CampCount; i++)
                {
                    if (_wasUp[i] && !news.Camp(i).Up) _clears[(int)news.Camp(i).Side]++;
                    _wasUp[i] = news.Camp(i).Up;
                }
            }
        }

        /// <summary>Camps on <paramref name="side"/> cleared so far (only the bot fights).</summary>
        public int Cleared(TeamId side) => _clears[(int)side];
    }

    /// <summary>Hard's reaction, casts and focus with the 30% retreat the camps were tuned for (Hard now gives up at 40%).</summary>
    private static readonly BotProfile Jungler =
        new BotProfile(BotTier.Hard, BotProfile.Hard.ReactionTicks, BotProfile.Hard.ComboGapSeconds, 0.3f, BotProfile.Hard.Focus, followsPlan: true, jungles: true);

    [Test]
    public void The_news_lists_each_halfs_camps_and_their_timers()
    {
        var rig = new Rig(BotProfile.Hard);
        rig.RunTo(1);
        MatchNews news = rig.Driver.News;
        Assert.That(news.CampCount, Is.EqualTo(8), "the map's eight camps, not the Gaoler pits");
        Assert.That(Enumerable.Range(0, 8).Count(i => news.Camp(i).Side == TeamId.Team1), Is.EqualTo(4));
        Assert.That(Enumerable.Range(0, 8).All(i => !news.Camp(i).Up && news.Camp(i).NextSpawnTick == CampsAt));
        foreach (int i in Enumerable.Range(0, 8))
        {
            JungleCamp camp = news.Camp(i);
            Assert.That(camp.Position.X < 80f, Is.EqualTo(camp.Side == TeamId.Team1), "west is Team1's half");
        }

        rig.RunTo(CampsAt + 1);
        Assert.That(Enumerable.Range(0, 8).All(i => news.Camp(i).Up));
        global::HollowCrown.Sim.Jungle.CampState state = rig.World.Camps.First(c => !c.Id.StartsWith("gaoler.", StringComparison.Ordinal));
        foreach (UnitId id in state.Members)
            if (rig.World.Units.TryGet(id, out Unit? m)) rig.World.Combat.Deal(rig.Me, m!, DamageType.True, 1e6f);
        rig.RunTo(rig.World.Tick + 2);
        int index = Enumerable.Range(0, 8).First(i => news.Camp(i).Position == state.Position);
        Assert.That(news.Camp(index).Up, Is.False);
        Assert.That(news.Camp(index).NextSpawnTick, Is.GreaterThan(rig.World.Tick), "its respawn timer");
    }

    [Test]
    public void At_camp_time_the_jungler_clears_its_own_sides_camps_one_after_another_and_none_of_the_enemys()
    {
        var rig = new Rig(Jungler);
        rig.RunTo(CampsAt + 150 * Second);
        TestContext.Progress.WriteLine($"cleared {rig.Cleared(TeamId.Team1)}, level {rig.Me.Stats.Level}, health {(rig.Me.Health / rig.Me.Stats.Get(StatId.MaxHealth)):P0}, deaths {rig.Deaths}");
        Assert.That(rig.Cleared(TeamId.Team1), Is.GreaterThanOrEqualTo(2), "two camps in its first two and a half minutes");
        Assert.That(rig.Cleared(TeamId.Team2), Is.EqualTo(0), "never the enemy's");
        Assert.That(rig.Deaths, Is.EqualTo(0), "it does not die to them");
        Assert.That(rig.Me.Stats.Level, Is.GreaterThan(1), "and grows from it");
    }

    [Test]
    public void Before_the_camps_appear_it_holds_its_lane()
    {
        var rig = new Rig(Jungler);
        rig.RunTo(CampsAt - 10 * Second);
        Assert.That(rig.Bot.Reasoner.Current?.Name, Is.Not.EqualTo("clear a camp"));
    }

    [TestCase(ClaimantRole.Mid, true)]
    [TestCase(ClaimantRole.Jungle, false)]
    public void Only_a_jungler_whose_profile_jungles_clears_camps(ClaimantRole role, bool jungles)
    {
        var rig = new Rig(jungles ? Jungler : BotProfile.Hard, role);
        rig.RunTo(CampsAt - Second);
        rig.Me.Position = new Vec2(45, 45); // beside its ravens, far from any lane
        rig.RunTo(CampsAt + 60 * Second);
        Assert.That(rig.Cleared(TeamId.Team1) + rig.Cleared(TeamId.Team2), Is.EqualTo(0));
    }

    [Test]
    public void With_its_own_camps_down_it_goes_back_to_its_lane_not_to_the_enemys_camps()
    {
        var rig = new Rig(Jungler);
        rig.RunTo(CampsAt + Second);
        foreach (global::HollowCrown.Sim.Jungle.CampState camp in rig.World.Camps)
        {
            if (camp.Mirrored || camp.Id.StartsWith("gaoler.", StringComparison.Ordinal)) continue; // Team1's half only
            foreach (UnitId id in camp.Members)
                if (rig.World.Units.TryGet(id, out Unit? m)) rig.World.Combat.Deal(null, m!, DamageType.True, 1e6f);
        }
        rig.Me.Position = new Vec2(78, 48); // at the centre, nearer the enemy's camps than to any of its own
        while (rig.World.Tick < CampsAt + 40 * Second)
        {
            rig.RunTo(rig.World.Tick + 1);
            Assert.That(rig.Bot.Reasoner.Current?.Name, Is.Not.EqualTo("clear a camp"), $"tick {rig.World.Tick}: the enemy's camps are not its job");
        }
        Assert.That(rig.Cleared(TeamId.Team2), Is.EqualTo(0));
    }

    [Test]
    public void Wounded_it_does_not_start_a_camp()
    {
        var rig = new Rig(Jungler);
        rig.RunTo(CampsAt - 2 * Second);
        rig.Me.Position = new Vec2(40, 60); // between its camps, away from the fountain
        rig.World.Combat.Deal(null, rig.Me, DamageType.True, rig.Me.Stats.Get(StatId.MaxHealth) * 0.55f); // above retreating
        rig.Me.Stats.SetBase(StatId.HealthRegen, 0f);
        rig.RunTo(CampsAt + 3 * Second);
        Assert.That(rig.Bot.Reasoner.Current?.Name, Is.Not.EqualTo("clear a camp"), "at 45% it does not start one");
    }

    /// <summary>
    /// The jungle viability target (docs/BLUEPRINT.md, jungle rules): from level 3 either jungler clears any of its
    /// camps alone in under 35 s and without going home; at level 1 the ravens. The other camps are cleared first so
    /// it walks to this one.
    /// </summary>
    [TestCase("mordaunt", "west_ravens", 1)]
    [TestCase("kesh", "west_ravens", 1)]
    [TestCase("mordaunt", "west_ravens", 3)]
    [TestCase("mordaunt", "west_wolves", 3)]
    [TestCase("mordaunt", "west_boars", 3)]
    [TestCase("mordaunt", "west_golems", 3)]
    [TestCase("kesh", "west_ravens", 3)]
    [TestCase("kesh", "west_wolves", 3)]
    [TestCase("kesh", "west_boars", 3)]
    [TestCase("kesh", "west_golems", 3)]
    public void A_jungler_clears_its_camps_alone_from_level_three_and_the_ravens_from_level_one(string who, string campId, int level)
    {
        var rig = new Rig(Jungler, jungler: who);
        rig.RunTo(CampsAt + Second);
        global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(rig.Me, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(level));
        rig.Me.RestoreFullHealth();
        global::HollowCrown.Sim.Jungle.CampState camp = rig.World.Camps.First(c => c.Id == campId);
        foreach (global::HollowCrown.Sim.Jungle.CampState other in rig.World.Camps)
        {
            if (other == camp) continue;
            foreach (UnitId id in other.Members)
                if (rig.World.Units.TryGet(id, out Unit? m)) rig.World.Combat.Deal(null, m!, DamageType.True, 1e6f);
        }
        rig.Me.Position = camp.Position + new Vec2(-5, 0);
        long started = 0;
        float lowest = 1f;
        while (rig.World.Tick < CampsAt + 120 * Second && global::HollowCrown.Sim.Jungle.CampSystem.AnyAlive(rig.World, camp))
        {
            rig.RunTo(rig.World.Tick + 1);
            if (started == 0 && camp.Members.Any(id => rig.World.Units.TryGet(id, out Unit? m) && m!.Health < m.Stats.Get(StatId.MaxHealth)))
                started = rig.World.Tick;
            if (started > 0) lowest = Math.Min(lowest, (rig.Me.Health / rig.Me.Stats.Get(StatId.MaxHealth)));
        }
        long took = rig.World.Tick - started;
        TestContext.Progress.WriteLine($"level {level} {who} {campId}: {took / Second} s, lowest {lowest:P0}");
        Assert.That(global::HollowCrown.Sim.Jungle.CampSystem.AnyAlive(rig.World, camp), Is.False, "cleared");
        Assert.That(took, Is.LessThan(35 * Second), "in one go");
        Assert.That(lowest, Is.GreaterThan(0.4f), "with health to spare, never near going home");
        Assert.That(rig.Deaths, Is.EqualTo(0));
    }
}
