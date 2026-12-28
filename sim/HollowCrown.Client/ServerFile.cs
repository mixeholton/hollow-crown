using System;
using System.IO;

namespace HollowCrown.Client
{
    /// <summary>
    /// Where friends meet: a file beside the game with the address of their server, put there by whoever gives the game to
    /// the others. Without one the game is played alone, on a server of its own.
    /// </summary>
    public static class ServerFile
    {
        public const string Name = "server.txt";

        /// <summary>The first line that says something; what begins with # does not. Null for no server.</summary>
        /// <exception cref="ArgumentException">It is no address, in words for the player.</exception>
        public static (string Host, int Port)? Parse(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            foreach (string line in text.Split('\n'))
            {
                string said = line.Trim('\uFEFF', ' ', '\t', '\r');
                if (said.Length == 0 || said[0] == '#') continue;
                if (said.IndexOfAny(new[] { ' ', '\t', '/' }) >= 0) throw new ArgumentException($"{Name} beside the game holds no address: '{said}'");
                try
                {
                    return LaunchOptions.Address(Name, said);
                }
                catch (ArgumentException e)
                {
                    throw new ArgumentException($"{Name} beside the game holds no address: {e.Message}");
                }
            }
            return null;
        }

        /// <summary>What this folder's file says; <paramref name="wrong"/> is what there is to tell the player, or nothing.</summary>
        public static (string Host, int Port)? Read(string folder, out string wrong)
        {
            wrong = "";
            try
            {
                string file = Path.Combine(folder, Name);
                return File.Exists(file) ? Parse(File.ReadAllText(file)) : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                wrong = e.Message;
                return null;
            }
        }
    }
}
