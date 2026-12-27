using HollowCrown.Sim.Bots;

namespace HollowCrown.Server
{
    public sealed class ServerOptions
    {
        /// <summary>Makes the bot that plays a seat while nobody is connected to it; null leaves empty seats idle.</summary>
        public BotMatch.Factory? Bots { get; set; } = (u, seat, phase) => new UtilityBot(u, seat, phase);

        /// <summary>Record the match as it is played (every command, whoever sent it), for checking and replays.</summary>
        public bool RecordReplay { get; set; } = true;

        /// <summary>When the match is over, everybody in a seat gets its recording, to keep and look at.</summary>
        public bool SendRecording { get; set; } = true;

        /// <summary>
        /// The whole match is one fight in the middle that never ends (<see cref="HollowCrown.Sim.Setup.TeamFight"/>), to measure a client by.
        /// It cannot be recorded: <see cref="RecordReplay"/> does nothing.
        /// </summary>
        public bool Fight { get; set; }

        /// <summary>
        /// The match is for practice (<see cref="HollowCrown.Sim.Setup.PracticeGround"/>): whatever <see cref="Bots"/> says, nobody plays
        /// the seats left over, and it is not recorded.
        /// </summary>
        public bool Practice { get; set; }

        /// <summary>
        /// A client with no acknowledged snapshot gets a full one this often, not every tick: it cannot use deltas
        /// yet, and a full snapshot every tick over the reliable channel would pile up behind a slow link.
        /// </summary>
        public int FullSnapshotEveryTicks { get; set; } = 15;

        /// <summary>
        /// Ticks a seat's Claimant stands idle after its client drops (stopped, its bot quiet), waiting for the client
        /// to come back with the seat's token, before the bot plays it: 60 s. The token takes the seat back at any
        /// time; nobody else can take it. 0: the bot plays at once.
        /// </summary>
        public int ReconnectGraceTicks { get; set; } = 1800;

        /// <summary>
        /// The first tick waits until this many clients hold seats at once, so nobody finds that a bot has spent their
        /// first gold; 0: the match starts at once. Once it has started, it waits for nobody.
        /// </summary>
        public int WaitForPlayers { get; set; }

        /// <summary>Commands one connection may queue per tick; a frame that would pass it waits for a later tick (a tick's first frame always goes).</summary>
        public int MaxCommandsPerTick { get; set; } = 16;
    }
}
