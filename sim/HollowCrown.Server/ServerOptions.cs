using HollowCrown.Sim.Bots;

namespace HollowCrown.Server
{
    public sealed class ServerOptions
    {
        /// <summary>Makes the bot that plays a seat while nobody is connected to it; null leaves empty seats idle.</summary>
        public BotMatch.Factory? Bots { get; set; } = (u, seat, phase) => new UtilityBot(u, seat, phase);

        /// <summary>Record the match as it is played (every command, whoever sent it), for checking and replays.</summary>
        public bool RecordReplay { get; set; } = true;

        /// <summary>
        /// A client with no acknowledged snapshot gets a full one this often, not every tick: it cannot use deltas
        /// yet, and a full snapshot every tick over the reliable channel would pile up behind a slow link.
        /// </summary>
        public int FullSnapshotEveryTicks { get; set; } = 15;

        /// <summary>Commands one connection may queue per tick; a frame that would pass it waits for a later tick (a tick's first frame always goes).</summary>
        public int MaxCommandsPerTick { get; set; } = 16;
    }
}
