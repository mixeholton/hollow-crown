using System;
using System.Globalization;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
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
        /// <summary>Its name, kind and all: "Ember Hound", "Old Gaoler of Rams", "Crown".</summary>
        public string Name;
        /// <summary>Which kind it is, and whether an elder.</summary>
        public int Which;
        public bool IsElder;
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
        private readonly BoonNews[] _had = { new BoonNews(), new BoonNews(), new BoonNews() };
        private readonly bool[] _open = new bool[3];
        private readonly int[] _standing = new int[3];
        private readonly bool[] _knight = new bool[3];
        private readonly Announcement[] _waiting = new Announcement[MostWaiting];
        private readonly string[] _names;
        private readonly BoonText _boons;
        private readonly string _whatCrown, _keepAlive, _strikeDown;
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
            _boons = new BoonText(content);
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

        /// <summary>The Hounds that follow the own team and the enemy's.</summary>
        public int OwnHounds { get; private set; }
        public int EnemyHounds { get; private set; }
        /// <summary>Whole seconds left of what the Gaolers gave, rounded up; 0 without anything.</summary>
        public int OwnBoonSeconds { get; private set; }
        public int EnemyBoonSeconds { get; private set; }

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
            OwnHounds = news.Boons(own).AllHounds;
            EnemyHounds = news.Boons(enemy).AllHounds;
            OwnBoonSeconds = Left(news.Boons(own).UntilLast, tick);
            EnemyBoonSeconds = Left(news.Boons(enemy).UntilLast, tick);
            if (_heard)
            {
                for (int i = 0; i < Count; i++) Compare(view, in _was[i], in _lines[i]);
                CompareBulwarks(news, own, enemy);
                CompareKnights(news, own, enemy);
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
                _lines[Count++] = new EventLine
                {
                    Monster = pit.Kind, Which = pit.Which, IsElder = pit.IsElder, Name = _boons.Name(pit.Kind, pit.Which, pit.IsElder),
                    IsUp = pit.Up, Seconds = pit.Up ? 0 : Left(pit.NextSpawnTick, tick), Holder = BarSide.Neutral,
                };
            }
            if (!news.HasCrown) return;
            bool worn = news.CrownStatus == CrownStatus.Carried;
            _lines[Count++] = new EventLine
            {
                Name = _boons.Name(GreatMonster.None, 0, false),
                IsUp = news.CrownStatus == CrownStatus.OnGround,
                Seconds = news.CrownStatus == CrownStatus.Absent ? Left(news.CrownSpawnTick, tick) : 0,
                Holder = !worn ? BarSide.Neutral : news.CrownHolder == own ? BarSide.Ally : BarSide.Enemy,
            };
        }

        /// <summary>Whole seconds from <paramref name="tick"/> to <paramref name="until"/>, rounded up; none once it is past.</summary>
        internal static int Left(long until, long tick) => (int)Math.Max(0, (until - tick + SimInfo.TicksPerSecond - 1) / SimInfo.TicksPerSecond);

        private void Compare(ClientMatchView view, in EventLine was, in EventLine now)
        {
            bool crown = now.Monster == GreatMonster.None, hound = now.Monster == GreatMonster.Hound;
            if (was.Seconds > WarnSeconds && now.Seconds > 0 && now.Seconds <= WarnSeconds)
                Say(crown ? "The Hollow Crown appears in a minute" : "The " + now.Name + (hound ? " wakes in a minute" : " comes in a minute"),
                    crown ? "In the middle of the court" : (hound ? "In its pit by the Orchard: " : "In his pit by the Moat: ") + _boons.Gain(now.Monster, now.Which), BarSide.Neutral);
            if (crown)
            {
                if (now.Holder != BarSide.Neutral && was.Holder != now.Holder)
                    Say(Wearer(view) + " wears the Hollow Crown", now.Holder == BarSide.Ally ? _keepAlive : _strikeDown, now.Holder);
                else if (now.IsUp && !was.IsUp)
                    Say(was.Holder == BarSide.Neutral ? "The Hollow Crown lies on the dais" : "The Hollow Crown has fallen", _whatCrown, BarSide.Neutral);
                return;
            }
            if (now.IsUp && !was.IsUp) Say("The " + now.Name + (hound ? " is awake" : " walks his cells"), _boons.Offer(now.Monster, now.Which, now.IsElder), BarSide.Neutral);
            if (now.IsUp || !was.IsUp) return;
            Fallen(view, in was, hound);
        }

        /// <summary>A great monster is down: the news already has the next one's kind, so it is told from what stood there.</summary>
        private void Fallen(ClientMatchView view, in EventLine was, bool hound)
        {
            TeamId team = Taker(view, hound);
            BarSide taker = team == TeamId.Neutral ? BarSide.Neutral : team == view.Team ? BarSide.Ally : BarSide.Enemy;
            string whose = taker == BarSide.Ally ? "your team" : "the enemy";
            if (taker == BarSide.Neutral)
            {
                Say("The " + was.Name + " is dead", hound ? "It follows nobody" : "", taker);
                return;
            }
            BoonNews has = view.News.Boons(team);
            string taken = _boons.Taken(was.Monster, was.Which, was.IsElder, hound ? has.AllHounds : has.Gaolers);
            if (!hound)
            {
                Say((taker == BarSide.Ally ? "Your team has killed the " : "The enemy has killed the ") + was.Name, taken, taker);
                return;
            }
            Say("The " + was.Name + " follows " + whose, taken, taker);
            if (_boons.MakesPack(_had[(int)team].AllHounds, has.AllHounds)) Say("The pack runs with " + whose, _boons.Pack, taker);
        }

        /// <summary>Whose hand it was follows from who has more than before.</summary>
        private TeamId Taker(ClientMatchView view, bool hound)
        {
            for (int t = 1; t <= 2; t++)
            {
                var team = (TeamId)t;
                BoonNews has = view.News.Boons(team);
                if (hound ? has.AllHounds > _had[t].AllHounds : has.UntilLast > _had[t].UntilLast) return team;
            }
            return TeamId.Neutral;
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

        private void CompareKnights(MatchNews news, TeamId own, TeamId enemy)
        {
            if (news.KnightStands(own) != _knight[(int)own])
                Say(news.KnightStands(own) ? "Your Empty Harness is on its feet" : "Your Empty Harness has fallen", news.KnightStands(own) ? "Your Throne is safe while it stands" : Bare(news, own, "Your"),
                    news.KnightStands(own) ? BarSide.Ally : BarSide.Enemy);
            if (news.KnightStands(enemy) != _knight[(int)enemy])
                Say(news.KnightStands(enemy) ? "Their Empty Harness is on its feet" : "Their Empty Harness has fallen", news.KnightStands(enemy) ? "Strike it down again before the Throne" : Bare(news, enemy, "Their"),
                    news.KnightStands(enemy) ? BarSide.Enemy : BarSide.Ally);
        }

        private static string Bare(MatchNews news, TeamId team, string whose) =>
            news.ThroneProtected(team) ? whose + " Throne still has a Bulwark" : whose + " Throne can be struck";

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
                _had[t].CopyFrom(news.Boons(team));
                _open[t] = news.HasOpenLane(team);
                _standing[t] = Standing(news, team);
                _knight[t] = news.KnightStands(team);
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

        private static string Say(string text, params object[] values) => string.Format(CultureInfo.InvariantCulture, text, values);
    }
}
