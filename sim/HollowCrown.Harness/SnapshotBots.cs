using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Harness
{
    /// <summary>
    /// Bots that play as network clients from what each is shown (docs/BLUEPRINT.md §3, M6 c3b): one
    /// <see cref="ClientBot"/> per <see cref="ClientSession"/>, thinking on that session's latest snapshot alone and
    /// queueing its commands for the session's next input. Unlike <see cref="RelayBots"/>, nothing here reads the
    /// server's world: a late or lost snapshot is late or lost for the bot too.
    /// </summary>
    public sealed class SnapshotBots : IClientBots
    {
        private readonly IReadOnlyList<ClientSession> _sessions;
        private readonly ClientBot[] _bots;

        /// <param name="bots">One bot per Claimant a session plays (BotMatch.Seat makes them); only their ids are read.</param>
        /// <param name="sessions">The clients, joined: each is played by the bot of its Claimant.</param>
        public SnapshotBots(GameContent content, IReadOnlyList<IBot> bots, IReadOnlyList<ClientSession> sessions)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (bots == null) throw new ArgumentNullException(nameof(bots));
            _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
            _bots = new ClientBot[sessions.Count];
            for (int i = 0; i < sessions.Count; i++)
            {
                ClientSession s = sessions[i];
                IBot? mine = null;
                for (int b = 0; b < bots.Count && mine == null; b++)
                    if (!s.Claimant.IsNone && bots[b].Unit == s.Claimant) mine = bots[b];
                _bots[i] = new ClientBot(mine ?? throw new ArgumentException($"no bot plays {s.Team} pick {s.Pick}'s Claimant", nameof(bots)),
                    content, s.Wire, s.Team);
            }
        }

        public long Issued { get; private set; }
        public long Relayed { get; private set; }
        public long Unsent { get; private set; }
        public long Offline { get; private set; }
        public long Overflowed
        {
            get
            {
                long dropped = 0;
                for (int i = 0; i < _bots.Length; i++) dropped += _bots[i].Overflowed;
                return dropped;
            }
        }

        /// <summary>The bot playing session <paramref name="index"/>.</summary>
        public ClientBot this[int index] => _bots[index];

        /// <summary>Once a tick, before the server steps: every bot thinks on its session's latest snapshot, and every session sends its input.</summary>
        public void Think()
        {
            for (int i = 0; i < _bots.Length; i++)
            {
                ClientSession s = _sessions[i];
                long before = _bots[i].Issued;
                bool joined = s.State == ClientState.Joined;
                int refused = _bots[i].Think(s);
                long issued = _bots[i].Issued - before;
                Issued += issued;
                if (!joined) Offline += issued;
                else
                {
                    Relayed += issued - refused;
                    Unsent += refused;
                }
            }
            for (int i = 0; i < _sessions.Count; i++) _sessions[i].SendInput();
        }
    }

    /// <summary>Bots that play the clients of a chaos run, and what became of their commands.</summary>
    public interface IClientBots
    {
        /// <summary>Commands the bots issued.</summary>
        long Issued { get; }
        /// <summary>Commands handed to a session.</summary>
        long Relayed { get; }
        /// <summary>Commands no session plays, or that would not fit its next input.</summary>
        long Unsent { get; }
        /// <summary>Commands for a Claimant whose session is not joined just then (reconnecting).</summary>
        long Offline { get; }
        /// <summary>Commands lost because the bots issued more in one tick than they hold.</summary>
        long Overflowed { get; }
        /// <summary>Once a tick, before the server steps: the bots think, and every session sends its input.</summary>
        void Think();
    }
}
