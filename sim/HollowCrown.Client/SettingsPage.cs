using System;

namespace HollowCrown.Client
{
    /// <summary>
    /// The page the player sets the game on (M10), before it is drawn: one side for the keys and how abilities are cast,
    /// one for all the rest. What is changed holds at once; <see cref="GameSettings.Save"/> is for whoever closes the page.
    /// </summary>
    public sealed class SettingsPage
    {
        private readonly Func<string, string> _nameOf;

        /// <param name="nameOf">What a key is called on the player's keyboard.</param>
        public SettingsPage(GameSettings settings, Func<string, string> nameOf)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _nameOf = nameOf ?? throw new ArgumentNullException(nameof(nameOf));
            if (settings.Unkept) Message = Unkept;
        }

        /// <summary>What the player is told when the settings could not be written down.</summary>
        public const string Unkept = "Your settings could not be saved, and hold only until you leave the game. Is the disk full?";

        public GameSettings Settings { get; }
        /// <summary>The side with the keys is up.</summary>
        public bool OnKeys { get; private set; }
        /// <summary>What a key is being asked for (its place in the <see cref="KeyTable"/>), or −1.</summary>
        public int Asking { get; private set; } = -1;
        public string Message { get; private set; } = "";
        /// <summary>Counts what changed, for whoever draws it.</summary>
        public int Version { get; private set; }

        public string KeyName(int entry) => _nameOf(Settings.Key(entry));

        public void Turn(bool keys)
        {
            OnKeys = keys;
            Tell("");
        }

        /// <summary>The next key pressed is for this.</summary>
        public void Ask(int entry)
        {
            Tell($"Press the key for: {KeyTable.All[entry].Words}. Escape leaves it as it is.");
            Asking = entry;
        }

        /// <summary>No key after all.</summary>
        public void Forget() => Tell("");

        /// <summary>A key was pressed. Only counts while one is asked for.</summary>
        public void Press(string path)
        {
            if (Asking < 0) return;
            int entry = Asking;
            string? key = KeyTable.Usable(path);
            if (key == null)
            {
                Message = "That key cannot be used. Press another, or Escape to leave it as it is.";
                Version++;
                return;
            }
            int other = Settings.SetKey(entry, key);
            Tell(other < 0 ? "" : $"{_nameOf(key)} was on: {KeyTable.All[other].Words}. That is on {KeyName(other)} now.");
        }

        /// <summary>The next way to cast this ability.</summary>
        public void TurnCast(int slot)
        {
            Settings.SetCast(slot, Settings.Cast(slot) == CastMode.Quick ? CastMode.Normal : Settings.Cast(slot) + 1);
            Tell("");
        }

        public bool MayStep(Setting setting, int by) => Settings[setting] + by >= 0 && Settings[setting] + by < GameSettings.ChoicesOf(setting);

        public void Step(Setting setting, int by)
        {
            Settings[setting] += by;
            Tell("");
        }

        /// <summary>This side of the page as at first; the other stays as it is.</summary>
        public void Reset()
        {
            if (OnKeys) Settings.ResetKeys();
            else Settings.ResetChoices();
            Tell(OnKeys ? "All keys are back to the defaults" : "Everything here is back to the defaults; the keys are as they were");
        }

        private void Tell(string message)
        {
            Asking = -1;
            Message = message;
            Version++;
        }
    }
}
