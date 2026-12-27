using System;
using System.Globalization;
using System.IO;
using HollowCrown.Sim.Replays;

namespace HollowCrown.Server
{
    /// <summary>
    /// What is left of a match that failed: the error, and the match as it was played until then. The simulation always
    /// plays the same, so an error it made comes again, on any computer, with <c>replay check</c> on that file (the harness); one of the bots' or the
    /// network's does not, for they are not in it.
    /// </summary>
    public sealed class Failures
    {
        /// <summary>No more than these are kept in one folder: a server that fails all day should not fill its disk.</summary>
        public const int Most = 50;

        private readonly string _folder;
        private readonly Action<string> _log;
        private readonly Func<DateTime> _now;

        /// <param name="folder">Made with the first failure.</param>
        public Failures(string folder, Action<string> log, Func<DateTime>? now = null)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _now = now ?? (() => DateTime.UtcNow);
        }

        /// <summary>Writes it down and says where; whatever goes wrong with that is said too, and harms nothing else.</summary>
        /// <param name="match">Null when it failed before there was one.</param>
        public void Keep(string name, Exception error, MatchServer? match)
        {
            if (error == null) throw new ArgumentNullException(nameof(error));
            try
            {
                Directory.CreateDirectory(_folder);
                if (Directory.GetFiles(_folder, "failed_*.txt").Length >= Most)
                {
                    _log($"failure not kept: {_folder} has {Most} already");
                    return;
                }
                string file = Path.Combine(_folder, $"failed_{_now().ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture)}_{name}");
                File.WriteAllText(file + ".txt", $"match {name} failed{(match == null ? " before it began" : $" in tick {match.World.Tick}")}\nprotocol {Net.Protocol.Version}\n\n{error}\n");
                Replay? played = match?.Recording == null ? null : match.FinishReplay();
                if (played != null)
                {
                    using FileStream stream = File.Create(file + ".hcr");
                    played.Write(stream);
                }
                _log($"failure kept: {file}.txt{(played == null ? "" : " and .hcr")}");
            }
            catch (Exception e) // the state it failed in may be anything
            {
                _log($"failure not kept: {e.Message}");
            }
        }
    }
}
