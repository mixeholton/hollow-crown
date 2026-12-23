using System;
using System.Collections;
using System.IO;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Starts the client in a player: reads the command line (<see cref="LaunchOptions"/>), sets the window and joins the
    /// server once the scene is there. In the editor nothing starts by itself. With a slip in the command line the game
    /// logs it and quits (exit 2). Asked for a picture, it saves one some way into the match and quits: 0, or 5 when
    /// it never got into one, or 6 when the panel had no letters. <c>tools/play.sh</c> starts players so.
    /// </summary>
    public static class PlayerLaunch
    {
        private static LaunchOptions? _options;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Read()
        {
            _options = null;
            if (Application.isEditor) return;
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, PlayerReplayCheck.Flag) >= 0) return; // that plays replays and quits
            try
            {
                _options = LaunchOptions.Parse(args);
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"Hollow Crown: {e.Message}\n{LaunchOptions.Usage}");
                Application.Quit(2);
                return;
            }
            if (Application.isBatchMode) return;
            // The last game's size is remembered by Windows for the next: said anew each time.
            if (_options.Width > 0) Screen.SetResolution(_options.Width, _options.Height, FullScreenMode.Windowed);
            else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (_options == null) return;
            ClientRunner runner = Start(_options);
            if (_options.Picture != null) runner.StartCoroutine(TakePicture(runner, _options.Picture, _options.PictureAfter, Application.Quit));
        }

        /// <summary>A client that joins as told, in the scene that is loaded.</summary>
        /// <param name="seats">Where the seat is remembered; the game's own folder when null.</param>
        public static ClientRunner Start(LaunchOptions options, string? seats = null)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            var holder = new GameObject("Client");
            holder.SetActive(false); // it joins when it starts
            var runner = holder.AddComponent<ClientRunner>();
            runner.Join(options.Host, options.Port, options.Team, options.Pick, seats);
            holder.SetActive(true);
            return runner;
        }

        /// <summary>
        /// What the player would see <paramref name="after"/> seconds into the match, panel and all, as a file; then
        /// <paramref name="done"/>, with 0, or 5 when no match had begun 30 seconds after the start, or 6 when the panel never got
        /// its letters, which come a while after its boxes.
        /// </summary>
        public static IEnumerator TakePicture(ClientRunner runner, string file, int after, Action<int> done)
        {
            double start = Time.realtimeSinceStartupAsDouble;
            while (runner.Hud is not { Shown: true })
            {
                if (Time.realtimeSinceStartupAsDouble - start > 30)
                {
                    done(5);
                    yield break;
                }
                yield return null;
            }
            if (runner.View != null) runner.View.Rig.Locked = true; // nobody holds Space for the picture
            double begun = Time.realtimeSinceStartupAsDouble;
            int frames = 0;
            while (Time.realtimeSinceStartupAsDouble - begun < after)
            {
                frames++;
                yield return null;
            }

            Camera camera = Camera.main!;
            UIDocument document = runner.GetComponentInChildren<UIDocument>();
            PanelSettings before = document.panelSettings, settings = UnityEngine.Object.Instantiate(before);
            var world = new RenderTexture(1920, 1080, 24);
            var target = new RenderTexture(1920, 1080, 24);
            settings.targetTexture = target;
            document.panelSettings = settings;
            camera.targetTexture = world;
            // The world, copied into the picture, and the panel over it as the frame ends.
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            double drawing = Time.realtimeSinceStartupAsDouble;
            int draws = 0;
            bool letters = false;
            while (!letters && Time.realtimeSinceStartupAsDouble - drawing < 10)
            {
                camera.Render();
                Graphics.Blit(world, target);
                yield return null;
                draws++;
                RenderTexture active = RenderTexture.active;
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                RenderTexture.active = active;
                letters = draws >= 5 && HasLetters(picture, runner.Hud!.Clock.worldBound);
            }
            File.WriteAllBytes(file, picture.EncodeToPNG());
            camera.targetTexture = null;
            document.panelSettings = before;
            UnityEngine.Object.Destroy(settings);
            UnityEngine.Object.Destroy(picture);
            UnityEngine.Object.Destroy(world);
            UnityEngine.Object.Destroy(target);
            Debug.Log($"Hollow Crown: {frames} frames in {after} s of the match, {runner.Views!.Live} units drawn; {(letters ? "letters" : "NO LETTERS")} after {draws} draws; picture saved ({file})");
            done(letters ? 0 : 6);
        }

        /// <summary>Whether anything as bright as text stands inside this dark label.</summary>
        private static bool HasLetters(Texture2D picture, Rect label)
        {
            const int margin = 4; // its border is no letter
            for (int y = (int)label.yMin + margin; y < label.yMax - margin; y++)
                for (int x = (int)label.xMin + margin; x < label.xMax - margin; x++)
                {
                    Color32 pixel = picture.GetPixel(x, picture.height - 1 - y);
                    if (pixel.r > 150 && pixel.g > 150 && pixel.b > 150) return true;
                }
            return false;
        }
    }
}
