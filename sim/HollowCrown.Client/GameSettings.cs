using System;
using System.Globalization;
using System.IO;
using System.Text;
using HollowCrown.Net;

namespace HollowCrown.Client
{
    /// <summary>What the player can set besides keys; each has a few choices (<see cref="GameSettings"/>).</summary>
    public enum Setting { Loudness, Sounds, Music, Colours, Frames, Sharpness, Window, HudSize, CameraLocked, EdgePan, PanSpeed, Shake, QuickAttackMove }

    /// <summary>
    /// The player's settings (M10): the choice made in each <see cref="Setting"/>, how each ability is cast, and the keys. Kept
    /// in a small file of words in the game's folder, which may be written by hand: a line that makes no sense leaves that
    /// setting as it is at first. A file that cannot be read or written costs only the memory, never the game.
    /// </summary>
    public sealed class GameSettings
    {
        public const string FileName = "settings.txt";
        private const string CastPrefix = "cast.", KeyPrefix = "key.", NameLine = "name";

        private static readonly string[] Tenths = { "off", "10 %", "20 %", "30 %", "40 %", "50 %", "60 %", "70 %", "80 %", "90 %", "100 %" }, Switch = { "off", "on" };
        private static readonly int[] FrameRates = { 0, 60, 120, 144, 240, -1 };
        private static readonly float[] Scales = { 1f, 0.85f, 0.7f, 0.5f }, PanSpeeds = { 0.5f, 0.75f, 1f, 1.25f, 1.5f, 2f }, HudScales = { 0.8f, 0.9f, 1f, 1.1f, 1.2f };

        private readonly struct Row
        {
            public readonly string Words, Says;
            public readonly string[] Choices;
            public readonly int First;
            public Row(string words, string[] choices, int first, string says) => (Words, Choices, First, Says) = (words, choices, first, says);
        }

        /// <summary>In the order of <see cref="Setting"/>.</summary>
        private static readonly Row[] Rows =
        {
            new Row("Overall volume", Tenths, 8, "How loud the game is as a whole. F10 and F11 change it in a match, if they are still on those keys."),
            new Row("Sound effects", Tenths, 10, "What happens on the map, beside the music."),
            new Row("Music", Tenths, 10, "The music, beside what happens on the map."),
            new Row("Colours of the sides", new[] { "blue and red", "blue and orange" }, 0, "Blue and orange can be told apart with every kind of colour blindness; your own bar is cream then, not green, and monsters are grey."),
            new Row("Frames per second", new[] { "as the screen", "60", "120", "144", "240", "no limit" }, 0, "As the screen is the smoothest. A limit keeps a laptop cool; no limit makes it warm and may tear the picture."),
            new Row("World resolution", new[] { "100 %", "85 %", "70 %", "50 %" }, 0, "Lower is softer and faster: try it if the game does not run smoothly. Words and bars stay sharp."),
            new Row("Display", new[] { "full screen", "in a window" }, 0, "A window takes three quarters of the screen."),
            new Row("Size of the HUD", new[] { "80 %", "90 %", "100 %", "110 %", "120 %" }, 2, "Your panel, the small map, and the clock and the news at the top. Never larger than fits on your screen; under the shop, or once you have fallen, 100 % at most."),
            new Row("Locked on you at the start", Switch, 0, "Whether the camera stays on you when a match begins. A key turns it on and off in a match."),
            new Row("Moves at the screen edge", Switch, 1, "Whether the camera goes where you push the pointer. Without it, use the small map or let it follow you."),
            new Row("Speed at the edge", new[] { "50 %", "75 %", "100 %", "125 %", "150 %", "200 %" }, 2, "How fast the camera goes over the map there."),
            new Row("Shakes at big hits", Switch, 1, "A small push of the picture when a big hit of yours lands."),
            new Row("Attack move", new[] { "key, then click", "at once" }, 0, "Whether that key waits for a click to say where to, or goes where the pointer is."),
        };

        private static readonly string[] Casts = { "key, then click", "on letting go", "at once" }; // in the order of CastMode

        private readonly string? _folder;
        private readonly int[] _choices = new int[Rows.Length];
        private readonly CastMode[] _casts = new CastMode[KeyTable.Abilities];
        private readonly string[] _keys = new string[KeyTable.All.Count];
        private int _musicBefore = 10;
        private string _name = "";

        /// <summary>As at first.</summary>
        /// <param name="folder">Where <see cref="Save"/> puts them; nowhere when null.</param>
        public GameSettings(string? folder = null)
        {
            _folder = folder;
            for (int i = 0; i < Rows.Length; i++) _choices[i] = Rows[i].First;
            for (int i = 0; i < _keys.Length; i++) _keys[i] = KeyTable.All[i].Path;
        }

        /// <summary>What the player wants to be called; "" until they have said it.</summary>
        public string Name
        {
            get => _name;
            set => _name = PlayerName.Clean(value);
        }

        /// <summary>What the others are told: a guest without a name of their own.</summary>
        public string Called => _name.Length > 0 ? _name : PlayerName.Guest;

        /// <summary>Counts what changed, for whoever goes by them.</summary>
        public int Version { get; private set; }
        /// <summary>The same for the keys alone, for whoever has them written on a button.</summary>
        public int KeysVersion { get; private set; }

        // ---------------- The choices ----------------

        public static int Count => Rows.Length;
        public static string WordsOf(Setting setting) => Rows[(int)setting].Words;
        /// <summary>What it does, for whoever wonders.</summary>
        public static string Explain(Setting setting) => Rows[(int)setting].Says;
        public static int ChoicesOf(Setting setting) => Rows[(int)setting].Choices.Length;
        public string ChoiceOf(Setting setting) => Rows[(int)setting].Choices[_choices[(int)setting]];

        /// <summary>The choice made, from 0; one past the end is the last one.</summary>
        public int this[Setting setting]
        {
            get => _choices[(int)setting];
            set
            {
                int choice = Math.Max(0, Math.Min(ChoicesOf(setting) - 1, value));
                if (_choices[(int)setting] == choice) return;
                if (setting == Setting.Music && choice == 0) _musicBefore = _choices[(int)setting];
                _choices[(int)setting] = choice;
                Version++;
            }
        }

        /// <summary>Loudness as a factor. The ear hears a tenth of it as more than a tenth, so the square.</summary>
        public float Volume => Square(Setting.Loudness);
        public float SoundShare => Square(Setting.Sounds);
        public float MusicShare => Square(Setting.Music);
        /// <summary>The sides are blue and orange, and never told apart by red and green.</summary>
        public bool ClearColours => this[Setting.Colours] == 1;
        /// <summary>Pictures a second at most: 0 as the screen has them, −1 as many as go.</summary>
        public int FrameRate => FrameRates[this[Setting.Frames]];
        /// <summary>The world's own picture, as a share of the screen's width and height.</summary>
        public float WorldScale => Scales[this[Setting.Sharpness]];
        public bool Windowed => this[Setting.Window] == 1;
        /// <summary>How large the HUD is to be, beside how it is laid out (<see cref="HudFit"/>).</summary>
        public float HudScale => HudScales[this[Setting.HudSize]];
        public bool CameraLocked => this[Setting.CameraLocked] == 1;
        /// <summary>The camera's speed at the edge beside the usual, 0 when it does not go there.</summary>
        public float PanSpeed => this[Setting.EdgePan] == 0 ? 0f : PanSpeeds[this[Setting.PanSpeed]];
        public bool Shakes => this[Setting.Shake] == 1;
        public bool QuickAttackMove => this[Setting.QuickAttackMove] == 1;

        private float Square(Setting setting) => this[setting] / 10f * (this[setting] / 10f);

        /// <summary>Off, or as it was before it was off.</summary>
        public void ToggleMusic() => this[Setting.Music] = this[Setting.Music] == 0 ? _musicBefore : 0;

        // ---------------- How abilities are cast ----------------

        public CastMode Cast(int slot) => _casts[slot];
        public string CastWords(int slot) => Casts[(int)_casts[slot]];

        public void SetCast(int slot, CastMode mode)
        {
            if (_casts[slot] == mode) return;
            _casts[slot] = mode;
            Version++;
        }

        // ---------------- The keys ----------------

        /// <summary>The key of this place in the <see cref="KeyTable"/>.</summary>
        public string Key(int entry) => _keys[entry];

        /// <summary>
        /// Puts it on this key, which must be <see cref="KeyTable.Usable"/>. What had the key before gets this one's, so nothing
        /// is ever without: its place is returned, or −1 when the key was free.
        /// </summary>
        public int SetKey(int entry, string path)
        {
            if (KeyTable.Usable(path) != path) throw new ArgumentException($"'{path}' cannot be given away", nameof(path));
            if (_keys[entry] == path) return -1;
            int before = Array.IndexOf(_keys, path);
            if (before >= 0) _keys[before] = _keys[entry];
            _keys[entry] = path;
            Version++;
            KeysVersion++;
            return before;
        }

        // ---------------- As at first ----------------

        /// <summary>Keys and casting as at first.</summary>
        public void ResetKeys()
        {
            for (int i = 0; i < _keys.Length; i++) _keys[i] = KeyTable.All[i].Path;
            Array.Clear(_casts, 0, _casts.Length);
            Version++;
            KeysVersion++;
        }

        /// <summary>Everything else as at first.</summary>
        public void ResetChoices()
        {
            for (int i = 0; i < Rows.Length; i++) this[(Setting)i] = Rows[i].First;
        }

        // ---------------- The file ----------------

        public static GameSettings Load(string folder)
        {
            if (folder == null) throw new ArgumentNullException(nameof(folder));
            var settings = new GameSettings(folder);
            try
            {
                string file = Path.Combine(folder, FileName);
                if (File.Exists(file)) settings.Read(File.ReadAllText(file));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // As at first, then.
            }
            return settings;
        }

        /// <summary>They are written down, for the next time; false when that could not be done, and then they hold until the game ends.</summary>
        public bool Save()
        {
            if (_folder == null) return true;
            Unkept = false;
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(Path.Combine(_folder, FileName), Write());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Unkept = true;
            }
            return !Unkept;
        }

        /// <summary>The last time they were to be written down it could not be done.</summary>
        public bool Unkept { get; private set; }

        private string Write()
        {
            var text = new StringBuilder();
            void Line(string name, string value) => text.Append(name).Append(" = ").Append(value).Append('\n');
            Line(NameLine, _name);
            for (int i = 0; i < _choices.Length; i++) Line(((Setting)i).ToString(), _choices[i].ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < _casts.Length; i++) Line(CastPrefix + KeyTable.All[i].Action, _casts[i].ToString());
            for (int i = 0; i < _keys.Length; i++) Line(KeyPrefix + KeyTable.All[i].Action, _keys[i]);
            return text.ToString();
        }

        private void Read(string text)
        {
            foreach (string line in text.Split('\n'))
            {
                int equals = line.IndexOf('=');
                if (equals < 0) continue;
                string name = line.Substring(0, equals).Trim(), value = line.Substring(equals + 1).Trim();
                if (name == NameLine) Name = value;
                else if (name.StartsWith(CastPrefix, StringComparison.Ordinal)) ReadCast(KeyTable.IndexOf(name.Substring(CastPrefix.Length)), value);
                else if (name.StartsWith(KeyPrefix, StringComparison.Ordinal)) ReadKey(KeyTable.IndexOf(name.Substring(KeyPrefix.Length)), value);
                else ReadChoice(name, value);
            }
        }

        private void ReadChoice(string name, string value)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int choice)) return;
            for (int i = 0; i < Rows.Length; i++)
                if (((Setting)i).ToString() == name && choice < Rows[i].Choices.Length) this[(Setting)i] = choice;
        }

        private void ReadCast(int slot, string value)
        {
            if (slot < 0 || slot >= _casts.Length) return;
            for (int mode = 0; mode < Casts.Length; mode++)
                if (((CastMode)mode).ToString() == value) SetCast(slot, (CastMode)mode);
        }

        private void ReadKey(int entry, string value)
        {
            if (entry >= 0 && KeyTable.Usable(value) == value) SetKey(entry, value);
        }
    }
}
