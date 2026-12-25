using System;

namespace HollowCrown.Net
{
    /// <summary>
    /// A private match's number as its players tell it to each other: five letters, none of them a vowel (so none make a
    /// word) nor Y. 0 is no room.
    /// </summary>
    public static class RoomCode
    {
        private const string Letters = "BCDFGHJKLMNPQRSTVWXZ";
        public const int Length = 5;
        /// <summary>Rooms are numbered from 1 to this: every five letters there are.</summary>
        public const uint Last = 20 * 20 * 20 * 20 * 20;

        public static string ToText(uint code)
        {
            if (code == 0 || code > Last) throw new ArgumentOutOfRangeException(nameof(code));
            var text = new char[Length];
            uint left = code - 1;
            for (int i = Length - 1; i >= 0; i--, left /= (uint)Letters.Length) text[i] = Letters[(int)(left % (uint)Letters.Length)];
            return new string(text);
        }

        /// <summary>Whether codes are made of it, large or small.</summary>
        public static bool IsLetter(char c) => Letters.IndexOf(char.ToUpperInvariant(c)) >= 0;

        /// <summary>As people type it: small letters, spaces and hyphens do not matter. False for anything else.</summary>
        public static bool TryParse(string? text, out uint code)
        {
            code = 0;
            uint value = 0;
            int letters = 0;
            foreach (char c in text ?? "")
            {
                if (c == ' ' || c == '-') continue;
                int digit = Letters.IndexOf(char.ToUpperInvariant(c));
                if (digit < 0) return false;
                letters++;
                value = value * (uint)Letters.Length + (uint)digit;
            }
            if (letters != Length) return false;
            code = value + 1;
            return true;
        }
    }
}
