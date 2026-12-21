using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;

namespace HollowCrown.Harness
{
    /// <summary>
    /// Bots that play as network clients (docs/BLUEPRINT.md §3, M5): utility bots think on the world the server
    /// process holds, as they would in a bot match, but none of their commands touch it. Each command goes to the
    /// <see cref="ClientSession"/> of its Claimant and crosses the wire with that client's next input, so the server
    /// sees exactly the traffic of real clients: handshakes, sequences, acknowledgements, late and lost packets.
    /// A test and load tool, not a player: the bots see the live world, not their snapshots (a bot that plays from
    /// snapshots alone needs the client match view, M6).
    /// </summary>
    public sealed class RelayBots : IClientBots
    {
        private readonly World _world;
        private readonly BotDriver _driver;
        private readonly CommandQueue _commands = new CommandQueue(256);
        private readonly IReadOnlyList<ClientSession> _sessions;

        /// <param name="world">The server's world, to think on; never written to.</param>
        /// <param name="bots">One bot per Claimant a session plays (BotMatch.Seat makes them).</param>
        /// <param name="sessions">The clients; a command goes to the joined one whose Claimant it names.</param>
        public RelayBots(World world, IReadOnlyList<IBot> bots, IReadOnlyList<ClientSession> sessions)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
            _driver = new BotDriver(world, bots ?? throw new ArgumentNullException(nameof(bots)), _commands);
        }

        /// <summary>Commands the bots issued.</summary>
        public long Issued { get; private set; }
        /// <summary>Commands handed to a session.</summary>
        public long Relayed { get; private set; }
        /// <summary>Commands no session plays, or that would not fit its next input.</summary>
        public long Unsent { get; private set; }
        /// <summary>Commands for a Claimant whose session is not joined just then (reconnecting): a player's clicks while offline.</summary>
        public long Offline { get; private set; }
        /// <summary>Commands lost because the bots issued more in one tick than the relay holds.</summary>
        public long Overflowed => _commands.Dropped;

        /// <summary>Once a tick, before the server steps: the bots think, and every session sends its input.</summary>
        public void Think()
        {
            if (_world.IsOver) return;
            _driver.Think();
            for (int i = 0; i < _commands.Count; i++)
            {
                ref readonly Command c = ref _commands[i];
                Issued++;
                ClientSession? session = SessionFor(c);
                if (session != null && session.State != ClientState.Joined) Offline++;
                else if (session != null && session.Queue(in c)) Relayed++;
                else Unsent++;
            }
            _commands.Clear();
            for (int i = 0; i < _sessions.Count; i++) _sessions[i].SendInput();
        }

        private ClientSession? SessionFor(in Command c)
        {
            for (int i = 0; i < _sessions.Count; i++)
                if (!_sessions[i].Claimant.IsNone && _sessions[i].Claimant == c.Unit) return _sessions[i];
            return null;
        }
    }
}
