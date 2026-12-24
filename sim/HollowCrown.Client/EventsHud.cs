using System;
using System.Globalization;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One thing on the events' clock: a great monster, or the Hollow Crown.</summary>
    public struct EventLine
    {
        /// <summary><see cref="GreatMonster.None"/> is the Crown.</summary>
        public GreatMonster Monster;
        /// <summary>Whole seconds until it appears, rounded up; 0 while it is there.</summary>
        public int Seconds;
        /// <summary>It can be taken now.</summary>
        public bool IsUp;
        /// <summary>Who wears the Crown; neutral for everything else.</summary>
        public BarSide Holder;
    }

    /// <summary>What is said over the game when something happens that everybody hears of.</summary>
    public readonly struct Announcement
    {
        public readonly string Title;
        public readonly string Detail;
        /// <summary>Whom it is good news for; neutral for neither.</summary>
        public readonly BarSide Side;

        public Announcement(string title, string detail, BarSide side)
        {
            Title = title;
            Detail = detail;
            Side = side;
        }

        public bool IsNone => Title == null;
    }

    /// <summary>
    /// The match's events as the player is told them, from the public news alone (docs/BLUEPRINT.md §13): when the King's
    /// Hound, the Gaoler and the Hollow Crown appear, which are there now, what either team has of them, and one announcement
    /// at a time of what has just changed. What there was when the client first heard of the match is no news, so a player
    /// who joins late is not told old things. An announcement stands for <see cref="ShownSeconds"/>, less if others wait.
    /// Updating without news allocates nothing.
    /// </summary>
    public sealed class EventsHud
    {
        public const int ShownSeconds = 5;
        /// <summary>How long one stands while others wait.</summary>
        public const int HurriedSeconds = 2;
        /// <summary>How long before something appears the player is warned.</summary>
        public const int WarnSeconds = 60;
        /// <summary>The most that wait; what comes on top of these is not said.</summary>
        public const int MostWaiting = 6;

        private readonly EventLine[] _lines = new EventLine[MatchNews.MaxPits + 1];
        private readonly EventLine[] _was = new EventLine[MatchNews.MaxPits + 1];
        private readonly int[] _loyalty = new int[3];
        private readonly long[] _siege = new long[3];
        private readonly bool[] _open = new bool[3];
        private readonly int[] _standing = new int[3];
        private readonly Announcement[] _waiting = new Announcement[MostWaiting];
        private readonly string[] _names;
        private readonly LoyaltyRules _rules;
        private readonly string _whatHound, _whatGaoler, _whatCrown, _keepAlive, _strikeDown, _siegeGain;
        private bool _heard;
        private int _waitingCount;
        private long _shownAt;

        public EventsHud(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _names = new string[wire.ArchetypeCount];
            for (int i = 0; i < _names.Length; i++) _names[i] = HudText.Name(wire.Archetype(i));
            for (int i = 0; i < content.Claimants.Count; i++)
                _names[wire.ArchetypeIndex(content.Claimants[i].Id)] = HudText.ShortName(content.Claimants[i].Name);
            _rules = content.Monsters.Loyalty;
            _whatHound = "Put it down and it follows your team for good: " + Gain(1);
            float siege = 0f;
            if (content.Monsters.TryGetCamp(content.Monsters.Gaoler.Camp, out CampDefinition? camp)) siege = camp!.Members[0].Monster.SiegeSeconds;
            _siegeGain = Say("deal {0} times the damage to Bulwarks for {1} minutes", CombatService.SiegeStructureMultiplier, siege / 60f);
            _whatGaoler = "Kill him and your Levies " + _siegeGain;
            float power = 100f * content.Crown.AuraClaimantPower, haste = 100f * content.Crown.AuraLevyMoveSpeed;
            _whatCrown = Say("Stand on it for {0} seconds unhurt to wear it. ", content.Crown.ChannelSeconds) +
                Say("While you live, your team has {0:0} % more power and your Levies walk {1:0} % faster", power, haste);
            _keepAlive = Say("Keep them alive: your team has {0:0} % more power and your Levies walk {1:0} % faster", power, haste);
            _strikeDown = Say("Strike them down and it falls: until then their team has {0:0} % more power and their Levies walk {1:0} % faster", power, haste);
        }

        /// <summary>How many things there are to wait for: the pits in the news' order, then the Crown.</summary>
        public int Count { get; private set; }
        public ref readonly EventLine this[int line]
        {
            get
            {
                if ((uint)line >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(line));
                return ref _lines[line];
            }
        }

        /// <summary>The Hound's gifts that count, the own team's and the enemy's.</summary>
        public int OwnLoyalty { get; private set; }
        public int EnemyLoyalty { get; private set; }
        /// <summary>Whole seconds of siege left, rounded up; 0 without one.</summary>
        public int OwnSiegeSeconds { get; private set; }
        public int EnemySiegeSeconds { get; private set; }

        /// <summary>What is being said now; none most of the time.</summary>
        public Announcement Now { get; private set; }

        /// <param name="view">The match as of the newest snapshot.</param>
        public void Update(ClientMatchView view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            MatchNews news = view.News;
            long tick = view.Tick;
            TeamId own = view.Team, enemy = own == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
            Array.Copy(_lines, _was, _lines.Length);
            Read(news, own, tick);
            OwnLoyalty = Math.Min(_rules.Most, news.Loyalty(own));
            EnemyLoyalty = Math.Min(_rules.Most, news.Loyalty(enemy));
            OwnSiegeSeconds = Left(news.SiegeUntilTick(own), tick);
            EnemySiegeSeconds = Left(news.SiegeUntilTick(enemy), tick);
            if (_heard)
            {
                for (int i = 0; i < Count; i++) Compare(view, in _was[i], in _lines[i]);
                CompareBulwarks(news, own, enemy);
            }
            _heard = true;
            Remember(news);
            Speak(tick);
        }

        private void Read(MatchNews news, TeamId own, long tick)
        {
            Count = 0;
            for (int i = 0; i < news.PitCount; i++)
            {
                MonsterPit pit = news.Pit(i);
                _lines[Count++] = new EventLine { Monster = pit.Kind, IsUp = pit.Up, Seconds = pit.Up ? 0 : Left(pit.NextSpawnTick, tick), Holder = BarSide.Neutral };
            }
            if (!news.HasCrown) return;
            bool worn = news.CrownStatus == CrownStatus.Carried;
            _lines[Count++] = new EventLine
            {
                IsUp = news.CrownStatus == CrownStatus.OnGround,
                Seconds = news.CrownStatus == CrownStatus.Absent ? Left(news.CrownSpawnTick, tick) : 0,
                Holder = !worn ? BarSide.Neutral : news.CrownHolder == own ? BarSide.Ally : BarSide.Enemy,
            };
        }

        private static int Left(long until, long tick) => (int)Math.Max(0, (until - tick + SimInfo.TicksPerSecond - 1) / SimInfo.TicksPerSecond);

        private void Compare(ClientMatchView view, in EventLine was, in EventLine now)
        {
            bool crown = now.Monster == GreatMonster.None, hound = now.Monster == GreatMonster.Hound;
            if (was.Seconds > WarnSeconds && now.Seconds > 0 && now.Seconds <= WarnSeconds)
                Say(crown ? "The Hollow Crown appears in a minute" : hound ? "The King's Hound wakes in a minute" : "The Gaoler comes in a minute",
                    crown ? "In the middle of the court" : hound ? "In its pit by the Orchard" : "In his pit by the Moat", BarSide.Neutral);
            if (crown)
            {
                if (now.Holder != BarSide.Neutral && was.Holder != now.Holder)
                    Say(Wearer(view) + " wears the Hollow Crown", now.Holder == BarSide.Ally ? _keepAlive : _strikeDown, now.Holder);
                else if (now.IsUp && !was.IsUp)
                    Say(was.Holder == BarSide.Neutral ? "The Hollow Crown lies on the dais" : "The Hollow Crown has fallen", _whatCrown, BarSide.Neutral);
                return;
            }
            if (now.IsUp && !was.IsUp) Say(hound ? "The King's Hound is awake" : "The Gaoler walks his cells", hound ? _whatHound : _whatGaoler, BarSide.Neutral);
            if (now.IsUp || !was.IsUp) return;
            BarSide taker = Taker(view, hound);
            if (hound)
                Say(taker == BarSide.Ally ? "The Hound follows your team" : taker == BarSide.Enemy ? "The Hound follows the enemy" : "The King's Hound is dead",
                    taker == BarSide.Neutral ? "It follows nobody" : Gain(taker == BarSide.Ally ? OwnLoyalty : EnemyLoyalty) + " for the rest of the match", taker);
            else
                Say(taker == BarSide.Ally ? "Your team has killed the Gaoler" : taker == BarSide.Enemy ? "The enemy has killed the Gaoler" : "The Gaoler is dead",
                    taker == BarSide.Neutral ? "" : (taker == BarSide.Ally ? "Your Levies " : "Their Levies ") + _siegeGain, taker);
        }

        /// <summary>Whose hand it was follows from who has more than before.</summary>
        private BarSide Taker(ClientMatchView view, bool hound)
        {
            for (int t = 1; t <= 2; t++)
            {
                var team = (TeamId)t;
                if (hound ? view.News.Loyalty(team) > _loyalty[t] : view.News.SiegeUntilTick(team) > _siege[t])
                    return team == view.Team ? BarSide.Ally : BarSide.Enemy;
            }
            return BarSide.Neutral;
        }

        private string Wearer(ClientMatchView view)
        {
            for (int i = 0; i < view.Count; i++)
                if (view[i].View.Id == view.News.CrownCarrier) return _names[view[i].View.Archetype];
            return "Someone";
        }

        private void CompareBulwarks(MatchNews news, TeamId own, TeamId enemy)
        {
            if (Standing(news, own) < _standing[(int)own]) Fell(news, own, "Your Bulwark has fallen", "The way to your Throne lies open", BarSide.Enemy);
            if (Standing(news, enemy) < _standing[(int)enemy]) Fell(news, enemy, "An enemy Bulwark has fallen", "The way to their Throne lies open", BarSide.Ally);
        }

        private void Fell(MatchNews news, TeamId team, string title, string open, BarSide good) =>
            Say(title, !_open[(int)team] && news.HasOpenLane(team) ? open : "", good);

        private static int Standing(MatchNews news, TeamId team)
        {
            int n = 0;
            for (int i = 0; i < news.BulwarkCount; i++)
                if (news.Bulwark(i).Team == team && news.Bulwark(i).Standing) n++;
            return n;
        }

        private void Remember(MatchNews news)
        {
            for (int t = 1; t <= 2; t++)
            {
                var team = (TeamId)t;
                _loyalty[t] = news.Loyalty(team);
                _siege[t] = news.SiegeUntilTick(team);
                _open[t] = news.HasOpenLane(team);
                _standing[t] = Standing(news, team);
            }
        }

        private void Say(string title, string detail, BarSide side)
        {
            if (_waitingCount < MostWaiting) _waiting[_waitingCount++] = new Announcement(title, detail, side);
        }

        private void Speak(long tick)
        {
            long stood = tick - _shownAt;
            if (!Now.IsNone && stood < (_waitingCount > 0 ? HurriedSeconds : ShownSeconds) * SimInfo.TicksPerSecond) return;
            if (_waitingCount == 0)
            {
                Now = default;
                return;
            }
            Now = _waiting[0];
            _shownAt = tick;
            Array.Copy(_waiting, 1, _waiting, 0, --_waitingCount);
        }

        /// <summary>"+10 % power and health" for so many gifts.</summary>
        private string Gain(int gifts) =>
            _rules.Power == _rules.Health ? Say("+{0:0} % power and health", 100f * gifts * _rules.Power)
                : Say("+{0:0} % power, +{1:0} % health", 100f * gifts * _rules.Power, 100f * gifts * _rules.Health);

        private static string Say(string text, params object[] values) => string.Format(CultureInfo.InvariantCulture, text, values);
    }
}
