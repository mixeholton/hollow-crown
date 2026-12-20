namespace HollowCrown.Sim.Core
{
    /// <summary>64-bit FNV-1a, built up a string at a time: a stable fingerprint of content for replays.</summary>
    public static class Fingerprints
    {
        public const ulong Empty = 14695981039346656037UL;

        /// <summary>Folds <paramref name="text"/> (its UTF-16 code units, then a separator) into <paramref name="hash"/>.</summary>
        public static ulong Add(ulong hash, string text)
        {
            unchecked
            {
                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 1099511628211UL;
                }
                hash ^= 0xFFFF; // U+FFFF, a noncharacter no content holds, ends each piece: "ab" + "c" differs from "a" + "bc"
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
