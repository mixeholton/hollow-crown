using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Windows players for the replay check (<see cref="HollowCrown.View.PlayerReplayCheck"/>): one with IL2CPP, one
    /// with Mono, into unity/Builds/&lt;backend&gt;. The content and the golden replays are copied byte for byte into
    /// each player's StreamingAssets, where a player reads them. The project's scripting backend is put back after
    /// the build, so ProjectSettings is left as it was. Run by <c>tools/unity.sh players</c>.
    /// </summary>
    public static class PlayerBuilds
    {
        public static void Il2Cpp() => BuildAndExit(ScriptingImplementation.IL2CPP, "il2cpp");

        public static void Mono() => BuildAndExit(ScriptingImplementation.Mono2x, "mono");

        private static void BuildAndExit(ScriptingImplementation backend, string name)
        {
            int code = 0;
            try { Build(backend, name); }
            catch (Exception e) { Debug.LogError($"Hollow Crown: the {name} build failed: {e}"); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Build(ScriptingImplementation backend, string name)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string folder = Path.Combine(root, "unity", "Builds", name);
            string exe = Path.Combine(folder, "HollowCrown.exe");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);

            NamedBuildTarget target = NamedBuildTarget.Standalone;
            ScriptingImplementation before = PlayerSettings.GetScriptingBackend(target);
            BuildReport report;
            try
            {
                PlayerSettings.SetScriptingBackend(target, backend);
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { GreyboxScene.ScenePath },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = exe,
                    options = BuildOptions.None,
                });
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(target, before);
            }
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"{summary.result}, {summary.totalErrors} errors");

            string streaming = Path.Combine(folder, "HollowCrown_Data", "StreamingAssets");
            Copy(Path.Combine(root, "content"), Path.Combine(streaming, "content"));
            Copy(Path.Combine(root, "replays", "golden"), Path.Combine(streaming, "replays"));
            Copy(Path.Combine(root, Client.CreditsPage.Folder), Path.Combine(folder, Client.CreditsPage.Folder));
            Debug.Log($"Hollow Crown: built the {name} player ({backend}) in {summary.totalTime.TotalSeconds:0} s: {exe}");
            return exe;
        }

        /// <summary>Byte for byte: the content fingerprint hashes the files' raw bytes.</summary>
        private static void Copy(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, true);
            }
        }
    }
}
