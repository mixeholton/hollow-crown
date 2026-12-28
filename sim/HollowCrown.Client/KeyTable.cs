using System;
using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>One thing a key does: its name among the actions, what the player reads, and the key it has at first.</summary>
    public readonly struct KeyEntry
    {
        internal KeyEntry(string action, string words, string path) => (Action, Words, Path) = (action, words, path);

        public string Action { get; }
        public string Words { get; }
        /// <summary>As the Input System names it: "&lt;Keyboard&gt;/q".</summary>
        public string Path { get; }
    }

    /// <summary>
    /// Everything the player may put on another key (M10), with its first key. Not in it: the two mouse buttons, which order
    /// and confirm, and Escape, which always leads out. The first <see cref="Abilities"/> are the ability slots in order.
    /// </summary>
    public static class KeyTable
    {
        public const int Abilities = 8;

        private static readonly KeyEntry[] Entries =
        {
            Of("Ability0", "First ability", "q"), Of("Ability1", "Second ability", "w"), Of("Ability2", "Third ability", "e"),
            Of("Ability3", "Ultimate", "r"), Of("Ability4", "Watch Candle", "d"), Of("Ability5", "Rusty Shackle", "f"),
            Of("Ability6", "First spell", "1"), Of("Ability7", "Second spell", "2"),
            Of("AttackMove", "Attack move", "a"), Of("Stop", "Stop", "s"), Of("Recall", "Recall", "b"),
            Of("Shop", "Shop", "p"), Of("Score", "Scoreboard (hold)", "tab"),
            Of("LevelUp", "Level up an ability (hold)", "ctrl"), Of("SelfCast", "Cast on yourself (hold)", "alt"),
            Of("CameraCentre", "Camera on yourself (hold)", "space"), Of("CameraLock", "Lock the camera", "y"),
            Of("Music", "Music on and off", "f9"), Of("Quieter", "Quieter", "f10"), Of("Louder", "Louder", "f11"),
            Of("Ping", "Ping: come here", "g"), Of("PingDanger", "Ping: danger", "v"),
            Of("LeadOther", "Lead the other body", "c"), Of("LeadAll", "Lead all bodies", "x"),
        };

        public static IReadOnlyList<KeyEntry> All => Entries;

        private static KeyEntry Of(string action, string words, string key) => new KeyEntry(action, words, "<Keyboard>/" + key);

        /// <summary>The place of an action in the table; −1 for one that keeps its key.</summary>
        public static int IndexOf(string action)
        {
            for (int i = 0; i < Entries.Length; i++) if (Entries[i].Action == action) return i;
            return -1;
        }

        /// <summary>
        /// A pressed key as it is written down: the left and the right of a pair are one. Null for what cannot be given
        /// away: Escape, the two mouse buttons, and the keys Windows takes for itself.
        /// </summary>
        public static string? Usable(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            int slash = path.IndexOf('/');
            if (slash < 0 || slash == path.Length - 1) return null;
            string device = path.Substring(0, slash), key = path.Substring(slash + 1);
            foreach (char c in key) if (!char.IsLetterOrDigit(c)) return null;
            if (device == "<Mouse>") return key == "middleButton" || key == "forwardButton" || key == "backButton" ? path : null;
            if (device != "<Keyboard>") return null;
            return key switch
            {
                "escape" => null,
                "leftMeta" => null,
                "rightMeta" => null,
                "contextMenu" => null,
                "printScreen" => null,
                "leftCtrl" => "<Keyboard>/ctrl",
                "rightCtrl" => "<Keyboard>/ctrl",
                "leftAlt" => "<Keyboard>/alt",
                "rightAlt" => "<Keyboard>/alt",
                "leftShift" => "<Keyboard>/shift",
                "rightShift" => "<Keyboard>/shift",
                _ => path,
            };
        }
    }
}
