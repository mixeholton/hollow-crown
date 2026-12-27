using System;
using System.Collections.Generic;
using System.IO;

namespace HollowCrown.Client
{
    /// <summary>One thing in the game that others made: a file of the licences folder, its first three lines and then the licence itself.</summary>
    public sealed class Credit
    {
        private Credit(string name, string does, string licence, string[] text) => (Name, Does, Licence, Text) = (name, does, licence, text);

        public string Name { get; }
        /// <summary>What it does in the game.</summary>
        public string Does { get; }
        /// <summary>What its licence is called.</summary>
        public string Licence { get; }
        /// <summary>The licence, line by line, as its makers wrote it.</summary>
        public IReadOnlyList<string> Text { get; }

        /// <exception cref="InvalidDataException">It is not three lines, an empty one and a text.</exception>
        public static Credit Read(string file)
        {
            string[] lines = file.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            if (lines.Length < 5 || lines[0].Length == 0 || lines[1].Length == 0 || lines[2].Length == 0 || lines[3].Length != 0)
                throw new InvalidDataException("A licence starts with its name, what it is for, what it is called, and an empty line");
            return new Credit(lines[0], lines[1], lines[2], lines[4..]);
        }
    }

    /// <summary>
    /// What the game carries that others made, before it is drawn: a list of them, and the licence of the chosen one, a
    /// sheet at a time. The texts are the very files that lie beside the game, so the page cannot say anything else.
    /// </summary>
    public sealed class CreditsPage
    {
        /// <summary>The folder beside the game, and in the repository.</summary>
        public const string Folder = "licences";
        /// <summary>No more than these have room.</summary>
        public const int Rows = 15;
        /// <summary>Lines of a licence shown at a time, and the longest one there is room for.</summary>
        public const int Lines = 32, Widest = 110;

        private readonly List<Credit> _all = new List<Credit>();

        /// <param name="folder">Where the licences lie; when it is gone the page says so.</param>
        public CreditsPage(string folder)
        {
            try
            {
                string[] files = Directory.GetFiles(folder, "*.txt");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files) _all.Add(Credit.Read(File.ReadAllText(file)));
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                _all.Clear();
            }
            if (Count == 0) Message = $"The folder \"{Folder}\" that belongs beside the game is gone or damaged. Get the game anew to have it back.";
        }

        public int Count => _all.Count;
        public Credit this[int row] => _all[row];
        /// <summary>The row whose licence is shown.</summary>
        public int Chosen { get; private set; }
        /// <summary>Which sheet of it, from 0.</summary>
        public int Sheet { get; private set; }
        public int Sheets => Count == 0 ? 0 : (_all[Chosen].Text.Count + Lines - 1) / Lines;
        public bool MayOn => Sheet + 1 < Sheets;
        public bool MayBack => Sheet > 0;
        /// <summary>Why there is nothing to see, or nothing.</summary>
        public string Message { get; } = "";
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        /// <summary>The lines on this sheet.</summary>
        public string Text
        {
            get
            {
                if (Count == 0) return "";
                IReadOnlyList<string> text = _all[Chosen].Text;
                var shown = new List<string>(Lines);
                for (int i = Sheet * Lines; i < text.Count && shown.Count < Lines; i++) shown.Add(text[i]);
                return string.Join("\n", shown);
            }
        }

        /// <summary>Shows this one's licence from its start.</summary>
        public void Choose(int row)
        {
            if (row < 0 || row >= Count) return;
            (Chosen, Sheet) = (row, 0);
            Version++;
        }

        public void On() => Turn(MayOn, 1);

        public void Back() => Turn(MayBack, -1);

        private void Turn(bool may, int by)
        {
            if (!may) return;
            Sheet += by;
            Version++;
        }
    }
}
