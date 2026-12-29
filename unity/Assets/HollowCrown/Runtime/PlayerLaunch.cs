using System;
using System.Collections;
using System.IO;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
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
        /// <summary>The game's own files, on their way into the system's memory; null in the editor.</summary>
        public static ReadAhead? Ahead { get; private set; }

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
            Ahead = ReadAhead.Begin(Application.dataPath);
            string? reports = _options.Reports ?? (_options.IsCheck ? null : Path.Combine(Application.persistentDataPath, Reports.Name));
            if (reports != null) ErrorWatch.Begin(reports);
            if (Application.isBatchMode) return;
            // The last game's size is remembered by Windows for the next: said anew each time.
            if (_options.Width > 0) Screen.SetResolution(_options.Width, _options.Height, FullScreenMode.Windowed);
            else ScreenSettings.Fill(GameSettings.Load(_options.Settings ?? Application.persistentDataPath).Windowed);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            if (_options == null) return;
            Shader.WarmupAllShaders(); // now, not in the frame in which each is first needed
            if (_options.Fails is Mishap mishap)
            {
                StartHome(_options).StartCoroutine(ErrorWatch.Fail(mishap));
                return;
            }
            if (_options.Film != null)
            {
                HomeRunner behind = StartHome(_options);
                behind.StartCoroutine(ShowAlone(behind, _options));
                return;
            }
            if (_options.Lobby || _options.Alone)
            {
                HomeRunner home = StartHome(_options);
                if (_options.Room != null || _options.Picture != null) home.StartCoroutine(GoAlone(home, _options));
                return;
            }
            ClientRunner runner = Start(_options);
            if (ErrorWatch.Reports != null) ErrorWatch.Reports.Where = () => ErrorWatch.Tell(runner);
            runner.StartCoroutine(Mourn(runner));
            Alone(runner, _options);
        }

        /// <summary>A game that could not even begin says so, and Escape leaves it: without a word it would be a dark window.</summary>
        public static IEnumerator Mourn(ClientRunner runner)
        {
            for (int i = 0; i < 3; i++) yield return null;
            if (runner.Connection != null) yield break;
            var notice = new NoticeView(OwnHudView.CreateDocument(runner.transform).rootVisualElement);
            notice.Apply(ClientNotice.Broken);
            while (Keyboard.current is not { escapeKey: { wasPressedThisFrame: true } }) yield return null;
            Application.Quit(9);
        }

        /// <summary>What the game does by itself in a match, if it was told to.</summary>
        private static void Alone(ClientRunner runner, LaunchOptions options)
        {
            if (options.Choose != null) runner.StartCoroutine(ChooseAlone(runner, options.Choose, options.Picture == null ? null : Path.ChangeExtension(options.Picture, ".page.png")));
            if (options.Measure != null)
                runner.StartCoroutine(FrameMeasure.Run(runner, options, code =>
                {
                    if (code != 0 || options.Picture == null) Application.Quit(code);
                    else runner.StartCoroutine(TakePicture(runner, options.Picture, 0, Application.Quit));
                }));
            else if (options.Picture != null) runner.StartCoroutine(TakePicture(runner, options.Picture, options.PictureAfter, Application.Quit));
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
            runner.Settings = Checked(options);
            holder.SetActive(true);
            return runner;
        }

        /// <summary>The settings it was told to go by. A check of a build goes by the game as it is at first, and leaves the player's own alone.</summary>
        private static GameSettings? Checked(LaunchOptions options) => options.Settings != null ? GameSettings.Load(options.Settings) : options.IsCheck ? new GameSettings() : null;

        /// <summary>The page to start on, in the scene that is loaded: of the server that was named, or of the one the <see cref="ServerFile"/> names and the game's own.</summary>
        /// <param name="beside">The folder with that file; the game's when null.</param>
        public static HomeRunner StartHome(LaunchOptions options, string? seats = null, string? beside = null)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            var holder = new GameObject("Home");
            holder.SetActive(false);
            var home = holder.AddComponent<HomeRunner>();
            if (options.Alone) home.Alone(ServerFile.Read(beside ?? Path.GetDirectoryName(Application.dataPath)!, out string wrong), wrong, seats);
            else home.At(options.Host, options.Port, seats);
            home.Settings = Checked(options);
            home.Reports = ErrorWatch.Reports;
            holder.SetActive(true);
            return home;
        }

        /// <summary>
        /// A recorded match straight away, from the seat it was asked from; the page is behind it. For a picture it goes some way
        /// into it first, by a jump, back a little and to the other side: what a player would do. 8 when it cannot be shown.
        /// </summary>
        private static IEnumerator ShowAlone(HomeRunner home, LaunchOptions options)
        {
            while (home.View == null) yield return null;
            home.OpenList();
            if (home.Played!.Open(options.Film!, options.Team, options.Pick) is not Film film)
            {
                Debug.LogError($"Hollow Crown: {home.Played.Message}");
                if (options.Picture != null) Application.Quit(8);
                yield break;
            }
            home.Show(film);
            if (options.Picture == null) yield break;
            while (home.Match!.Deck == null) yield return null;
            FilmDeck deck = home.Match.Deck;
            film.Go((options.PictureAfter + FilmDeck.StepSeconds) * Sim.SimInfo.TicksPerSecond);
            while (film.IsWaiting) yield return null;
            yield return null;
            double start = Time.realtimeSinceStartupAsDouble;
            deck.Press(FilmKey.Back);
            for (int i = 0; i < 2; i++) yield return null; // what is made in the first is drawn by the second
            double back = Time.realtimeSinceStartupAsDouble;
            deck.Sit(film.TeamSize);
            for (int i = 0; i < 2; i++) yield return null;
            double side = Time.realtimeSinceStartupAsDouble;
            Debug.Log(FormattableString.Invariant($"Hollow Crown: a film of {deck.Time}, {deck.Who}; went another way at {film.Tape.StraysAt}; {film.Tape.Ready} ticks played; the jump back took {(back - start) * 1000:0} ms, to the other side {(side - back) * 1000:0} ms"));
            yield return TakePicture(home.Match, options.Picture, 2, Application.Quit);
        }

        /// <summary>Opens or joins a match from the page without a player, a picture of the page first if one is asked for, and then what is to be done in it.</summary>
        private static IEnumerator GoAlone(HomeRunner home, LaunchOptions options)
        {
            while (home.View == null) yield return null;
            if (options.Picture != null)
            {
                string file = Path.ChangeExtension(options.Picture, ".home.png");
                yield return Draw(home, file, () => home.View.Said.worldBound, (draws, letters) =>
                    Debug.Log($"Hollow Crown: the page to start on; {(letters ? "letters" : "NO LETTERS")} after {draws} draws; picture saved ({file})"));
            }
            if (options.Room is uint room)
            {
                if (room != 0) home.Page!.Paste(Net.RoomCode.ToText(room));
                if ((options.Learns ? home.Page!.Learn() : room == 0 ? home.Page!.Open() : home.Page!.Join()) is MatchWish wish) home.Go(wish);
            }
            while (home.Match == null) yield return null;
            Alone(home.Match, options);
            if (options.Room == null || options.Picture == null) yield break;
            while (home.Match != null) yield return null; // it ends with the picture
            Debug.LogError($"Hollow Crown: out of the match: {home.Page!.Message}");
            Application.Quit(7);
        }

        /// <summary>
        /// Chooses without a player: once the page and everybody's portrait stand there, it saves a picture of it if
        /// <paramref name="file"/> is one, looks at <paramref name="claimant"/> and says the last word.
        /// </summary>
        public static IEnumerator ChooseAlone(ClientRunner runner, string claimant, string? file)
        {
            while (runner.Choose == null || !runner.Choose.IsWhole) yield return null;
            ChoosePage page = runner.Page!;
            for (int i = 0; i < page.Count; i++)
                if (page[i].Definition.Id == claimant) page.Look(i, runner.Connection!.Session);
            if (page[page.Looked].Definition.Id != claimant) Debug.LogError($"Hollow Crown: {claimant} cannot be chosen");
            yield return null;
            if (file != null)
                yield return Draw(runner, file, () => runner.Choose?.Craft.worldBound ?? default, (draws, letters) =>
                    Debug.Log($"Hollow Crown: the page to choose on; {(letters ? "letters" : "NO LETTERS")} after {draws} draws; picture saved ({file})"));
            page.Press(runner.Connection!.Session);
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
            yield return Draw(runner, file, () => runner.Hud!.Clock.worldBound, (draws, letters) =>
            {
                Debug.Log($"Hollow Crown: {frames} frames in {after} s of the match, {runner.Views!.Live} units drawn; {(letters ? "letters" : "NO LETTERS")} after {draws} draws; picture saved ({file})");
                done(letters ? 0 : 6);
            });
        }

        /// <summary>The world and the panel over it as a file, drawn until the label at <paramref name="label"/> has its letters.</summary>
        private static IEnumerator Draw(Component shown, string file, Func<Rect> label, Action<int, bool> done)
        {
            Camera camera = Camera.main!;
            UIDocument[] documents = shown.GetComponentsInChildren<UIDocument>(); // a film has two: the match's, and its buttons over it
            PanelSettings before = documents[0].panelSettings, settings = UnityEngine.Object.Instantiate(before);
            var world = new RenderTexture(1920, 1080, 24);
            var target = new RenderTexture(1920, 1080, 24);
            settings.targetTexture = target;
            foreach (UIDocument document in documents) document.panelSettings = settings;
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
                letters = draws >= 5 && HasLetters(picture, label());
            }
            File.WriteAllBytes(file, picture.EncodeToPNG());
            camera.targetTexture = null;
            foreach (UIDocument document in documents) document.panelSettings = before;
            UnityEngine.Object.Destroy(settings);
            UnityEngine.Object.Destroy(picture);
            UnityEngine.Object.Destroy(world);
            UnityEngine.Object.Destroy(target);
            done(draws, letters);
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
