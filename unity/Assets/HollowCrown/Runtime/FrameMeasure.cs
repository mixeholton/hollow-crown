using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using HollowCrown.Client;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Measures what the frames of a match cost (docs/PERFORMANCE.md) without a window: the world and the panel are drawn
    /// into textures of the size asked for, every frame is waited for until the graphics card is done with it, and
    /// <see cref="FrameCosts"/> says what its time went to. So a frame here is the main thread and the graphics card one after
    /// the other; in a window they work side by side, and the frame is about as long as the longer of the two. The
    /// match is the server's staged fight (<c>tools/play.sh --measure</c>): first its beginning, when everything is seen
    /// for the first time, then the fight itself.
    /// </summary>
    public sealed class FrameMeasure : IDisposable
    {
        /// <summary>The match is up; the fight begins at 10 s of it.</summary>
        public const int BeginningSeconds = 16, FightSeconds = 24;
        public const int DefaultWidth = 2560, DefaultHeight = 1440;
        private const int Room = 60_000, Named = 12;

        private static readonly (ProfilerCategory Category, string Name)[] Counters =
        {
            (ProfilerCategory.Render, "SetPass Calls Count"), (ProfilerCategory.Render, "Draw Calls Count"), (ProfilerCategory.Render, "Triangles Count"),
            (ProfilerCategory.Render, "Shadow Casters Count"), (ProfilerCategory.Memory, "GC Allocated In Frame"),
        };

        private readonly ClientRunner _runner;
        private readonly Camera _camera;
        private readonly UIDocument _document;
        private readonly PanelSettings _before, _settings;
        private readonly RenderTexture _world, _panel;
        private readonly ProfilerRecorder[] _recorders = new ProfilerRecorder[Counters.Length];
        private readonly StringBuilder _text = new StringBuilder();
        private int _cameras;

        private FrameMeasure(ClientRunner runner, int width, int height)
        {
            _runner = runner;
            _camera = Camera.main!;
            _document = runner.GetComponentInChildren<UIDocument>();
            (_before, _settings) = (_document.panelSettings, Object.Instantiate(_document.panelSettings));
            (_world, _panel) = (new RenderTexture(width, height, 24), new RenderTexture(width, height, 24));
            _settings.targetTexture = _panel;
            _document.panelSettings = _settings;
            _camera.targetTexture = _world;
            for (int i = 0; i < _recorders.Length; i++) _recorders[i] = ProfilerRecorder.StartNew(Counters[i].Category, Counters[i].Name);
            RenderPipelineManager.endCameraRendering += Drawn;
            Say(FormattableString.Invariant($"{SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}, {width} x {height}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}"));
        }

        /// <param name="done">Told 0, or 5 when no match had begun 30 seconds after the start.</param>
        public static IEnumerator Run(ClientRunner runner, LaunchOptions options, Action<int> done)
        {
            while (runner.Views == null || runner.Hud == null) yield return null; // it starts with the scene
            using (var measure = new FrameMeasure(runner, options.Width > 0 ? options.Width : DefaultWidth, options.Height > 0 ? options.Height : DefaultHeight))
            {
                yield return measure.Frames("before the match", 30);
                if (!runner.Hud.Shown)
                {
                    done(5);
                    yield break;
                }
                if (runner.View != null) runner.View.Rig.Locked = true;
                yield return measure.Frames("the beginning", BeginningSeconds);
                yield return measure.Frames("the fight", FightSeconds);
                File.WriteAllText(options.Measure!, measure._text.ToString());
            }
            done(0);
        }

        private void Say(string line) => _text.Append(line).Append('\n');

        private void Drawn(ScriptableRenderContext context, Camera camera) => _cameras++;

        private IEnumerator Frames(string name, int seconds)
        {
            var costs = new FrameCosts(Room, Stopwatch.GetTimestamp, Stopwatch.Frequency, () => GC.GetTotalMemory(false));
            var sums = new double[_recorders.Length];
            _runner.Costs = costs;
            _cameras = 0;
            long units = 0;
            int collections = GC.CollectionCount(0), frames = 0;
            double begun = Time.realtimeSinceStartupAsDouble;
            bool shown = _runner.Hud!.Shown;
            var news = new StringBuilder();
            int noted = 0, before = Made, was = before;
            while (Time.realtimeSinceStartupAsDouble - begun < seconds && !costs.IsFull && (shown || !_runner.Hud.Shown))
            {
                yield return null;
                if (costs.Last > 1000f / 144 && was != before && noted++ < Named) news.Append(FormattableString.Invariant($"  {Time.realtimeSinceStartupAsDouble - begun:0.00} s, {costs.Last:0.0} ms: {was - before} bodies, models or shots were made in it\n"));
                (before, was) = (was, Made);
                costs.Lap(FramePart.Rest);
                _camera.Render();
                costs.Lap(FramePart.Draw);
                AsyncGPUReadback.Request(_world, 0, 0, 1, 0, 1, 0, 1).WaitForCompletion();
                costs.Lap(FramePart.Graphics);
                frames++;
                units += _runner.Views!.Live;
                for (int i = 0; i < _recorders.Length; i++) sums[i] += _recorders[i].Valid ? _recorders[i].LastValue : 0;
            }
            _runner.Costs = null;
            Say(FormattableString.Invariant($"\n== {name}: {units / (double)frames:0.0} units drawn, {_cameras / (double)frames:0.00} cameras a frame, {costs.Over(1000f / 144)} frames over 6.9 ms, {costs.Over(1000f / 60)} over 16.7 ms"));
            for (int i = 0; i < _recorders.Length; i++)
                if (_recorders[i].Valid) Say(FormattableString.Invariant($"{Counters[i].Name}: {sums[i] / frames:0.0} a frame"));
            Say(FormattableString.Invariant($"{GC.CollectionCount(0) - collections} collections of memory"));
            _text.Append(costs.Report()).Append(costs.Slowest(1000f / 144, Named)).Append(news);
        }

        /// <summary>What has been made so far because somebody or something was seen.</summary>
        private int Made => _runner.Views!.Created + _runner.Views.Bodies + _runner.Views.Models + _runner.Field!.MissilesMade + _runner.Field.CirclesMade;

        public void Dispose()
        {
            RenderPipelineManager.endCameraRendering -= Drawn;
            for (int i = 0; i < _recorders.Length; i++) _recorders[i].Dispose();
            _camera.targetTexture = null;
            _document.panelSettings = _before;
            Object.Destroy(_settings);
            Object.Destroy(_world);
            Object.Destroy(_panel);
        }
    }
}
