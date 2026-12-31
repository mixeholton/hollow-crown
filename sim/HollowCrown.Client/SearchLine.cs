using System;

namespace HollowCrown.Client
{
    /// <summary>What was typed to search by, a letter at a time, and whether something said is meant by it.</summary>
    public sealed class SearchLine
    {
        /// <summary>Longer than any name.</summary>
        public const int Longest = 24;

        private string[] _words = Array.Empty<string>();

        public string Text { get; private set; } = "";

        /// <summary>One more letter; whatever else a keyboard sends is let go. False where nothing has changed.</summary>
        public bool Type(char letter)
        {
            bool gap = letter == ' ' && Text.Length > 0 && Text[Text.Length - 1] != ' ';
            return Text.Length < Longest && (gap || char.IsLetter(letter)) && Set(Text + char.ToLowerInvariant(letter));
        }

        public bool Erase() => Text.Length > 0 && Set(Text.Substring(0, Text.Length - 1));

        public bool Clear() => Text.Length > 0 && Set("");

        private bool Set(string text)
        {
            Text = text;
            _words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return true;
        }

        /// <summary>Every word typed begins a word that is said (<see cref="ChooseText.Searchable"/>).</summary>
        public bool Finds(string said)
        {
            if (said == null) throw new ArgumentNullException(nameof(said));
            foreach (string word in _words) if (said.IndexOf(" " + word, StringComparison.Ordinal) < 0) return false;
            return true;
        }
    }
}
