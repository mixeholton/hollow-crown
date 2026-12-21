using System.IO;
using System.Linq;
using HollowCrown.Sim;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The Unity project as set up (M6): the sim and the wire compiled from their own sources as local packages,
    /// still free of UnityEngine; URP for every quality level; and the sim playing whole golden replays in Unity's
    /// runtime, on the content the server records with.
    /// </summary>
    public class ProjectTests
    {
        /// <summary>The repository: the Unity project is its unity/ folder.</summary>
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        [Test]
        public void The_sim_and_the_wire_compile_in_Unity_without_UnityEngine()
        {
            foreach (System.Type type in new[] { typeof(World), typeof(HollowCrown.Net.Snapshot), typeof(HollowCrown.Client.ClientSession) })
            {
                string[] references = type.Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
                Assert.That(references, Has.None.StartsWith("UnityEngine"), type.Assembly.GetName().Name);
                Assert.That(references, Has.None.StartsWith("UnityEditor"), type.Assembly.GetName().Name);
            }
        }

        /// <summary>
        /// A new project gets Unity's template packages; these stay out: no store or analytics, no version-control
        /// plug-in, and no navmesh (the sim paths on its own grid).
        /// </summary>
        [Test]
        public void The_sim_and_the_wire_are_local_packages_and_no_template_extras_creep_in()
        {
            string manifest = File.ReadAllText(Path.Combine(Root, "unity", "Packages", "manifest.json"));
            Assert.That(manifest, Does.Contain("\"com.hollowcrown.sim\": \"file:../../sim/HollowCrown.Sim\""));
            Assert.That(manifest, Does.Contain("\"com.hollowcrown.net\": \"file:../../sim/HollowCrown.Net\""));
            Assert.That(manifest, Does.Contain("\"com.hollowcrown.client\": \"file:../../sim/HollowCrown.Client\""));
            foreach (string unwanted in new[]
                     {
                         "com.unity.purchasing", "com.unity.analytics", "com.unity.collab-proxy", "com.unity.ai.navigation",
                         "com.unity.multiplayer.center", "com.unity.xr.legacyinputhelpers",
                     })
                Assert.That(manifest, Does.Not.Contain(unwanted));
        }

        [Test]
        public void Every_quality_level_renders_with_the_projects_URP_asset()
        {
            var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(pipeline, Is.Not.Null, "the default pipeline is URP");
            Assert.That(pipeline!.name, Is.EqualTo("HollowCrownURP"));
            var renderer = UnityEditor.AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/HollowCrown/Settings/HollowCrownRenderer.asset");
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.renderingMode, Is.EqualTo(RenderingMode.ForwardPlus));
            var renderers = pipeline.rendererDataList;
            Assert.That(renderers.Length, Is.EqualTo(1), "one renderer");
            Assert.That(renderers[0], Is.SameAs(renderer), "the project's renderer");
            Assert.That(QualitySettings.count, Is.GreaterThan(0));
            for (int i = 0; i < QualitySettings.count; i++)
                Assert.That(QualitySettings.GetRenderPipelineAssetAt(i), Is.SameAs(pipeline), QualitySettings.names[i]);
        }

        /// <summary>
        /// The sim runs whole matches in Unity's runtime, on the very content the server records with. Not to the
        /// server's hashes in the editor: its runtime rounds float arithmetic wider than .NET (below), so the server
        /// stays the truth and the client plays from its snapshots (docs/BLUEPRINT.md, Unity project row).
        /// </summary>
        [TestCase("1v1_medium.hcr")]
        [TestCase("5v5_hard_v_medium.hcr")]
        public void A_golden_replay_plays_through_in_Unity_on_the_content_it_was_recorded_with(string name)
        {
            string content = Path.Combine(Root, "content");
            GameContent loaded = GameContent.Load(relative => File.ReadAllText(Path.Combine(content, relative)));
            using FileStream stream = File.OpenRead(Path.Combine(Root, "replays", "golden", name));
            Replay replay = Replay.Read(stream);
            ReplayCheck check = ReplayPlayer.Check(loaded, replay);
            Debug.Log($"{name}: {check.Summary}");
            Assert.That(check.ContentChanged, Is.False, "the same content bytes as the server (LF on every checkout)");
            Assert.That(check.EndTick, Is.GreaterThan(replay.EndTick / 2), "it played on through the match");
        }

        /// <summary>
        /// A tripwire on the runtime, not a wish: Unity's editor runtime (Mono, 6.7) computes <c>a * a + b * b</c> at
        /// double precision and rounds once, where .NET rounds each product to float; an explicit cast on each product
        /// matches .NET. When this fails, Unity's runtime has started to round as .NET does (CoreCLR, Unity 7?): make
        /// the golden replay test above check the hashes again.
        /// </summary>
        [Test]
        public void The_editor_runtime_rounds_float_sums_wider_than_dotnet()
        {
            var rng = new System.Random(7);
            int wider = 0, castsDiffer = 0;
            for (int i = 0; i < 100_000; i++)
            {
                float a = (float)(rng.NextDouble() * 200 - 100), b = (float)(rng.NextDouble() * 200 - 100);
                float strict = Strict(a, b);
                // Each result into a float local first: compared straight away, Mono keeps even the sum wide.
                float plain = a * a + b * b;
                float cast = (float)((float)(a * a) + (float)(b * b));
                if (plain != strict) wider++;
                if (cast != strict) castsDiffer++;
            }
            Debug.Log($"float sums: {wider} of 100000 differ from .NET's rounding, {castsDiffer} with casts");
            Assert.That(wider, Is.GreaterThan(10_000), "about a quarter differ in the editor");
            Assert.That(castsDiffer, Is.EqualTo(0));
        }

        private static float _p, _q;

        /// <summary>Each step stored to a static float field, which the runtime must hold as 32 bits: .NET's result.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float Strict(float a, float b)
        {
            _p = a * a;
            _q = b * b;
            _p += _q;
            return _p;
        }
    }
}
