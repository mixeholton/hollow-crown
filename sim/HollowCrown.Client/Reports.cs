using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HollowCrown.Client
{
    /// <summary>
    /// What went wrong in the game, written down on the player's own computer and sent nowhere: a file for each error, and
    /// one, at the next start, for a game that broke off without being left. For that the game keeps an open file while it
    /// runs, with what it did last; one that nobody holds any more is of a game that never came to its end.
    /// The player's name on this computer, which is in every path, is left out. Safe from any thread.
    /// </summary>
    public sealed class Reports : IDisposable
    {
        /// <summary>What the folder is called in the game's own.</summary>
        public const string Name = "reports";
        /// <summary>The newest so many are kept, and one run writes no more errors than the second number: one in every frame is one error.</summary>
        public const int Most = 20, PerRun = 5;
        /// <summary>The last things the game did, as many as stand in a report.</summary>
        public const int Lines = 40;
        private const string Running = "running-", Ending = ".txt", Seen = "seen", Stamp = "yyyy-MM-dd_HHmmss";

        private readonly object _gate = new object();
        private readonly string _folder, _head, _home;
        private readonly Func<DateTime> _now;
        private readonly DateTime _start;
        private readonly Queue<string> _last = new Queue<string>();
        private readonly HashSet<string> _told = new HashSet<string>();
        private string _own = "";
        private FileStream? _held;

        /// <param name="folder">Where they are kept; made when there is something to write.</param>
        /// <param name="head">The game's version and the computer's kind, a line each.</param>
        /// <param name="home">The player's folder on this computer, which no report names.</param>
        /// <param name="now">The clock of this computer.</param>
        public Reports(string folder, string head, string home, Func<DateTime>? now = null)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
            _head = head ?? throw new ArgumentNullException(nameof(head));
            _home = home ?? throw new ArgumentNullException(nameof(home));
            _now = now ?? (() => DateTime.Now);
            _start = _now();
            Try(() =>
            {
                Directory.CreateDirectory(_folder);
                foreach (string left in Directory.GetFiles(_folder, Running + "*")) Bury(left);
                _own = Path.Combine(_folder, Running + Guid.NewGuid().ToString("N"));
                _held = new FileStream(_own, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                Write(_held, $"started {_start.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}\n{_head}\n\n");
            });
        }

        public string Folder => _folder;

        /// <summary>Where the game is at the moment, for a report; asked when there is one.</summary>
        public Func<string>? Where { get; set; }

        /// <summary>There is a report the player has not looked at.</summary>
        public bool HasNew
        {
            get
            {
                bool has = false;
                Try(() =>
                {
                    string mark = Path.Combine(_folder, Seen);
                    string[] seen = File.Exists(mark) ? File.ReadAllLines(mark) : Array.Empty<string>();
                    foreach (string file in Files()) has |= Array.IndexOf(seen, Path.GetFileName(file)) < 0;
                });
                return has;
            }
        }

        /// <summary>The player has been shown those there are.</summary>
        public void Look() => Try(() => File.WriteAllLines(Path.Combine(_folder, Seen), Array.ConvertAll(Files(), file => Path.GetFileName(file)!)));

        /// <summary>Something the game did, to stand in the next report.</summary>
        public void Note(string what)
        {
            lock (_gate)
            {
                double at = Math.Max(0, (_now() - _start).TotalSeconds);
                string line = FormattableString.Invariant($"{(int)at / 60}:{(int)at % 60:00} {Plain(what.Split('\n')[0].TrimEnd())}");
                _last.Enqueue(line);
                if (_last.Count > Lines) _last.Dequeue();
                if (_held != null) Try(() => Write(_held, line + "\n"));
            }
        }

        /// <summary>An error: a file, the first time this one comes.</summary>
        public void Error(string message, string trace)
        {
            lock (_gate)
            {
                if (_told.Count >= PerRun || !_told.Add(message + "\n" + trace)) return;
                string where = "";
                try
                {
                    where = Where?.Invoke() ?? "";
                }
                catch (Exception e)
                {
                    where = "not known: " + e.Message; // it may be the very thing that is broken
                }
                DateTime now = _now();
                Put(now, "error", $"{now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}, {(int)(now - _start).TotalSeconds} s after the start\n{_head}\n{where}\n\n{message}\n{trace.TrimEnd()}\n\nBefore it:\n{string.Join("\n", _last)}\n");
                Note("error: " + message);
            }
        }

        /// <summary>The game is left as it should be: nothing remains to tell of this run but its errors.</summary>
        public void Dispose()
        {
            lock (_gate)
            {
                if (_held == null) return;
                _held.Dispose();
                _held = null;
                Try(() => File.Delete(_own));
            }
        }

        /// <summary>One that another running game holds cannot be opened; one that can is of a game that broke off.</summary>
        private void Bury(string left)
        {
            try
            {
                string told;
                using (var stream = new FileStream(left, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                using (var reader = new StreamReader(stream, Encoding.UTF8)) told = reader.ReadToEnd();
                string[] lines = told.TrimEnd().Split('\n');
                int from = Math.Max(0, lines.Length - Lines), head = Math.Min(_head.Split('\n').Length + 2, lines.Length); // the start stays, however long it ran
                if (from > head) told = string.Join("\n", lines[..head]) + "\n...\n" + string.Join("\n", lines[from..]);
                Put(File.GetLastWriteTime(left), "broke-off", "The game broke off, or was ended from outside.\n" + told.TrimEnd() + "\n");
                File.Delete(left);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // It runs.
            }
        }

        private void Put(DateTime when, string kind, string text) => Try(() =>
        {
            string stamp = Path.Combine(_folder, when.ToString(Stamp, CultureInfo.InvariantCulture)), file = stamp + "_" + kind + Ending;
            for (int i = 2; File.Exists(file); i++) file = $"{stamp}_{kind}-{i}{Ending}";
            File.WriteAllText(file, Plain(text));
            string[] files = Files();
            for (int i = 0; i < files.Length - Most; i++) File.Delete(files[i]);
        });

        /// <summary>The oldest first, by their names.</summary>
        private string[] Files()
        {
            string[] files = Directory.Exists(_folder) ? Directory.GetFiles(_folder, "????-??-??_??????_*" + Ending) : Array.Empty<string>();
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        /// <summary>Without the player's folder, in whichever way it is written.</summary>
        private string Plain(string text)
        {
            if (_home.Length < 2) return text;
            foreach (string way in new[] { _home, _home.Replace('\\', '/'), _home.Replace("\\", "\\\\") }) text = text.Replace(way, "~", StringComparison.OrdinalIgnoreCase);
            return text;
        }

        private static void Write(FileStream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(); // the game's next moment may be the last; the computer's is not waited for
        }

        /// <summary>A report that cannot be written costs the game nothing.</summary>
        private static void Try(Action what)
        {
            try
            {
                what();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
            }
        }
    }
}
