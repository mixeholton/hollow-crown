using System;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// A bot that plays as a client, from its team's snapshots alone (docs/BLUEPRINT.md §3, Client match view row):
    /// the same <see cref="IBot"/> the server runs, fed what a player is shown. Each new snapshot updates its
    /// <see cref="ClientMatchView"/>, refills and records its team perception (its reaction delay reads the history,
    /// as on the server), replans its own team brain from that perception and the view's news, and fills its
    /// <see cref="BotSelf"/>. Its clock is the client's: the latest snapshot's tick, counted on by one each tick with
    /// no newer snapshot, so it thinks on its own beat when a snapshot is late or lost. Allocates nothing per tick.
    /// </summary>
    public sealed class ClientBot
    {
        private readonly IBot _bot;
        private readonly ClientMatchView _view;
        private readonly ClientPerception _perception;
        private readonly PerceptionHistory _history;
        private readonly ClientSelf _self;
        private readonly BotSelf _me = new BotSelf();
        private readonly TeamBrain _brain;
        private readonly Shop _shop;
        private readonly BotContext _context = new BotContext();
        private readonly CommandQueue _commands = new CommandQueue(64);
        private bool _known;

        public ClientBot(IBot bot, GameContent content, WireContent wire, TeamId team)
        {
            _bot = bot ?? throw new ArgumentNullException(nameof(bot));
            if (content == null) throw new ArgumentNullException(nameof(content));
            _view = new ClientMatchView(content, wire, team);
            _perception = new ClientPerception(content, wire, team);
            _history = new PerceptionHistory(team, Snapshot.MaxUnits, bot.ReactionTicks);
            _self = new ClientSelf(content, wire);
            _brain = new TeamBrain(team, Snapshot.MaxUnits);
            _shop = new Shop(content.Map, content.Regalia, content.Spells);
        }

        public IBot Bot => _bot;
        public ClientMatchView View => _view;
        /// <summary>Its own team brain, planned from what its team is shown.</summary>
        public TeamBrain Team => _brain;
        /// <summary>The client's clock: the tick it thinks it is (at least its latest snapshot's).</summary>
        public long Now { get; private set; }
        /// <summary>Snapshots taken, and commands the bot issued.</summary>
        public long Snapshots { get; private set; }
        public long Issued { get; private set; }
        /// <summary>Commands lost because the bot issued more in one tick than its queue holds.</summary>
        public long Overflowed => _commands.Dropped;

        /// <summary>
        /// Once a tick: takes <paramref name="latest"/> if it is newer than the last, lets the bot think, and returns
        /// its commands for this tick (valid until the next call). Nothing before the first snapshot: it knows nothing.
        /// </summary>
        public CommandQueue Think(Snapshot? latest)
        {
            _commands.Clear();
            if (latest != null && latest.IsValid && _view.Update(latest)) // another team's snapshot throws
            {
                // Never back: a late snapshot of an older tick than the clock has counted to leaves it where it is.
                Now = _known ? Math.Max(Now + 1, latest.Tick) : latest.Tick;
                Snapshots++;
                _perception.Fill(_view, _history.Live);
                _history.Record();
                _brain.Plan(_view.Tick, _history.Live, _view.News);
                _known = _self.Fill(_me, latest, _bot.Unit);
            }
            else if (_known) Now++;
            if (!_known) return _commands;
            _context.Set(Now, _me, _history.Ago(_bot.ReactionTicks), _shop, _commands, _view.News, _brain);
            _bot.Think(_context);
            Issued += _commands.Count;
            return _commands;
        }

        /// <summary>Once a tick for a network client: thinks on its latest snapshot and queues the commands for its next input.</summary>
        /// <returns>Commands the session would not take (its input was full, or it is not joined).</returns>
        public int Think(ClientSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            CommandQueue commands = Think(session.Latest);
            int refused = 0;
            for (int i = 0; i < commands.Count; i++)
                if (session.State != ClientState.Joined || !session.Queue(in commands[i])) refused++;
            return refused;
        }
    }
}
