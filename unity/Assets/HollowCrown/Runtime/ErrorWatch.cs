using System;
using System.Collections;
using System.IO;
using HollowCrown.Client;
using HollowCrown.Net;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Listens to what Unity logs, from the first moment to the last, and writes an error down in the game's
    /// <see cref="Reports"/>, with what the game had said before it. Nothing is sent anywhere.
    /// </summary>
    public static class ErrorWatch
    {
        private const string Own = "Hollow Crown: ";

        /// <summary>Null while nobody listens: in the editor, and in a check of a build.</summary>
        public static Reports? Reports { get; private set; }

        public static void Begin(string folder)
        {
            End();
            Reports = new Reports(folder, Head(), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            Application.logMessageReceivedThreaded += Hear;
            Application.quitting += End;
        }

        /// <summary>The game is left as it should be.</summary>
        public static void End()
        {
            Application.logMessageReceivedThreaded -= Hear;
            Application.quitting -= End;
            Reports?.Dispose();
            Reports = null;
        }

        private static void Hear(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Assert) Reports?.Error(message, stack);
            else if (type == LogType.Error) Reports?.Note("logged as an error: " + message);
            else if (message.StartsWith(Own, StringComparison.Ordinal)) Reports?.Note(message.Substring(Own.Length));
        }

        private static string Head()
        {
            string head = FormattableString.Invariant($"Hollow Crown {Application.version}, build {Application.buildGUID}, protocol {Protocol.Version}, Unity {Application.unityVersion}\n") +
                FormattableString.Invariant($"{SystemInfo.operatingSystem}; {SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB\n") +
                FormattableString.Invariant($"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB, {SystemInfo.graphicsDeviceVersion}");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            head += $"\nWindows' own record of a crash, if it made one, is in {UnityEngine.Windows.CrashReporting.crashReportFolder}";
#endif
            return head;
        }

        /// <summary>Where the player is, for a report: from any thread, so nothing of Unity's is asked.</summary>
        public static string Tell(ClientRunner? match)
        {
            ClientSession? session = match?.Connection?.Session;
            if (session == null) return "in no match";
            string room = session.Room == 0 ? "of the server's own" : RoomCode.ToText(session.Room);
            return FormattableString.Invariant($"match {room}, {session.State}, seat {(int)session.Team}-{session.Pick + 1}, tick {session.LatestTick}");
        }

        /// <summary>Makes a mistake on purpose, for <c>tools/play.sh --reports</c>.</summary>
        public static IEnumerator Fail(Mishap mishap)
        {
            yield return new WaitForSecondsRealtime(2);
            Debug.Log($"{Own}trying the reports: {mishap}");
            yield return null;
            if (mishap == Mishap.Stop) UnityEngine.Diagnostics.Utils.ForceCrash(UnityEngine.Diagnostics.ForcedCrashCategory.AccessViolation);
            if (mishap == Mishap.Error) Debug.LogException(new InvalidOperationException("an error on purpose"));
            yield return null;
            Application.Quit(0);
        }

        /// <summary>The folder in the computer's own window for files.</summary>
        public static void ShowFolder(string folder) => Application.OpenURL(new Uri(Path.GetFullPath(folder) + Path.DirectorySeparatorChar).AbsoluteUri);
    }
}
