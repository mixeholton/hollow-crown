using System.IO;
using HollowCrown.Client;
using HollowCrown.Sim.Setup;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Where the client reads the game's content: in the editor, the repository's content/ folder itself (so the
    /// client and the server read the same bytes); in a player, StreamingAssets/content, copied in at build time
    /// (a later build step). Desktop players only: StreamingAssets is a plain folder there.
    /// </summary>
    public static class ContentSource
    {
        public static string Folder => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content"))
            : Path.Combine(Application.streamingAssetsPath, "content");

        /// <summary>The licences of what others made: in a player beside the game itself, where a person finds them too.</summary>
        public static string Licences => Path.GetFullPath(Path.Combine(Application.dataPath, "..", Application.isEditor ? ".." : ".", CreditsPage.Folder));

        public static GameContent Load() => Load(Folder);

        /// <summary>From any thread: Unity is not asked for the folder.</summary>
        public static GameContent Load(string folder)
        {
            return GameContent.Load(relative => File.ReadAllText(Path.Combine(folder, relative)));
        }
    }
}
