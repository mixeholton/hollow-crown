using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// What Unity must be able to show of the content (M6). Whether the content is sound for the match is tested with the
    /// sim; here: everything in it has a look, every name fits where the HUD writes it, in letters its font has, and no
    /// asset of the project points at something that is gone.
    /// </summary>
    public class ContentTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        [Test]
        public void Everything_that_can_stand_on_the_map_has_a_look()
        {
            var looks = new UnitLooks(Content, Wire);
            Assert.That(looks.Count, Is.EqualTo(Wire.ArchetypeCount).And.GreaterThan(15));
            var kinds = new HashSet<UnitKind>();
            for (int i = 1; i < looks.Count; i++)
            {
                Assert.That(looks[i].Kind, Is.Not.EqualTo(UnitKind.Unknown), Wire.Archetype(i));
                Assert.That(looks[i].Radius, Is.InRange(0.2f, 6f), Wire.Archetype(i));
                kinds.Add(looks[i].Kind);
            }
            Assert.That(kinds, Is.EquivalentTo(new[] { UnitKind.Claimant, UnitKind.Levy, UnitKind.Structure, UnitKind.Monster, UnitKind.Device }));
        }

        [Test]
        public void Every_name_fits_its_place_on_the_HUD_in_letters_the_font_has()
        {
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            var target = new RenderTexture(1920, 1080, 0);
            var misfits = new List<string>();
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var view = new OwnHudView(document.rootVisualElement, keys);
                var hud = new OwnHud(Content, Wire);
                var score = new ScoreView(view.Screen);
                score.Show(true);
                var shop = new ShopView(view.Screen, hud, keys);
                shop.Show(true);
                var lines = new ScoreHud(Content, Wire);
                // Each Claimant in turn at a 1v1's first seat: its panel as the player would have it.
                var snapshot = new Snapshot();
                for (int c = 0; c < Content.Claimants.Count; c++)
                {
                    ClaimantDefinition claimant = Content.Claimants[c];
                    MatchSession session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { claimant.Id }, Team2 = new[] { claimant.Id } });
                    session.Match.Step();
                    snapshot.Capture(session.World, TeamId.Team1, Wire);
                    Assert.That(hud.Update(snapshot, session.Team1[0].Id), Is.True);
                    view.Apply(hud);
                    shop.Apply(hud);
                    lines.Update(snapshot, session.Team1[0].Id);
                    score.Apply(lines);
                    RuntimePanels.Layout();
                    for (int k = 0; k < claimant.KitCount; k++)
                    {
                        int s = k < claimant.Abilities.Length ? k : AbilitySlots.FirstPair + k - claimant.Abilities.Length;
                        view.Point(view.Ability(s).Root.worldBound.center, hud);
                        RuntimePanels.Layout();
                        Assert.That(view.Hint.Title.text, Is.EqualTo(HudText.Name(claimant.Kit(k).Id)));
                        OneLine(misfits, view.Hint.Title, $"{claimant.Id}, ability {s}");
                        Fits(misfits, view.Hint.Body, $"{claimant.Id}, ability {s}");
                        Inside(misfits, view, $"{claimant.Id}, ability {s}");
                    }
                    foreach (VisualElement rests in new VisualElement[] { view.LevelRing, view.Stats.Root })
                    {
                        view.Point(rests.worldBound.center, hud);
                        RuntimePanels.Layout();
                        OneLine(misfits, view.Hint.Title, claimant.Id);
                        Fits(misfits, view.Hint.Body, claimant.Id);
                        Inside(misfits, view, claimant.Id);
                    }
                    for (int column = 0; column < 2; column++)
                        foreach (Label label in new[] { view.Stats.Names(column), view.Stats.Values(column) })
                        {
                            Fits(misfits, label, claimant.Id);
                            foreach (string line in label.text.Split('\n'))
                                if (Wide(label, line) > label.contentRect.width + 0.5f) misfits.Add($"{claimant.Id}: '{line}' does not fit the stats");
                        }
                    Assert.That(score.Row(0, 0).Name.text, Is.EqualTo(HudText.ShortName(claimant.Name)));
                    Fits(misfits, score.Row(0, 0).Name, claimant.Id);
                }
                for (int i = 0; i < Content.Regalia.Count; i++)
                {
                    Assert.That(shop.Card(i).Name.text, Is.EqualTo(HudText.Name(Content.Regalia[i].Id)));
                    Fits(misfits, shop.Card(i).Name, $"{Content.Regalia[i].Id} in the shop");
                    OneLine(misfits, shop.Card(i).Name, $"{Content.Regalia[i].Id} in the shop");
                    if (shop.Card(i).Name.worldBound.x + Wide(shop.Card(i).Name, shop.Card(i).Name.text) > shop.Card(i).Root.worldBound.xMax - 2f) misfits.Add($"'{shop.Card(i).Name.text}' runs out of its card");
                    shop.Held(0).text = HudText.Name(Content.Regalia[i].Id) + "\nsells for 1000";
                    RuntimePanels.Layout();
                    Fits(misfits, shop.Held(0), $"{Content.Regalia[i].Id} held");
                }
                Assert.That(string.Join("; ", misfits), Is.Empty);

                // The whole panel in the game's own letters: Unity's default borrows Arial from the computer, and one
                // start in fifty then drew no letter at all (docs/PROGRESS.md, M7).
                List<TextElement> texts = document.rootVisualElement.Query<TextElement>().ToList();
                Assert.That(texts.Count, Is.GreaterThan(100));
                foreach (TextElement text in texts)
                    Assert.That(text.resolvedStyle.unityFontDefinition.font != null ? text.resolvedStyle.unityFontDefinition.font.name : "Unity's own", Is.EqualTo(Letters), $"{text.name} '{text.text}'");

                // A clock that runs does not wobble: every digit is as wide as the next.
                for (char digit = '1'; digit <= '9'; digit++) Assert.That(Wide(view.Clock, new string(digit, 8)), Is.EqualTo(Wide(view.Clock, "00000000")).Within(0.5f), digit.ToString());
            }
            finally
            {
                Object.DestroyImmediate(document.gameObject);
                Object.DestroyImmediate(settings);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        private static void Inside(List<string> misfits, OwnHudView view, string what)
        {
            Rect hint = view.Hint.Root.worldBound, screen = view.Screen.worldBound;
            if (hint.xMin < screen.xMin || hint.xMax > screen.xMax || hint.yMin < screen.yMin + 200f) misfits.Add($"{what}: what is said stands at {hint}");
        }

        private const string Letters = "HollowCrownSans-Medium";

        private static float Wide(Label label, string text) =>
            label.MeasureTextSize(text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

        private static void OneLine(List<string> misfits, Label label, string what)
        {
            float width = Wide(label, label.text);
            if (width > label.contentRect.width + 0.5f) misfits.Add($"{what}: '{label.text}' is {width:0} wide in {label.contentRect.width:0}");
            Fits(misfits, label, what);
        }

        /// <summary>No word wider than the label, all of them no taller, and every letter in the label's font.</summary>
        private static void Fits(List<string> misfits, Label label, string what)
        {
            Assert.That(label.text, Is.Not.Empty, what);
            Rect room = label.contentRect;
            foreach (string word in label.text.Split(' ', '\n'))
            {
                float width = label.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                if (width > room.width + 0.5f) misfits.Add($"{what}: '{word}' is {width:0} wide in {room.width:0}");
            }
            float height = label.MeasureTextSize(label.text, room.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
            // The letters may stand in the label's own padding, above and below.
            if (height > label.layout.height + 0.5f) misfits.Add($"{what}: '{label.text}' is {height:0} high in {label.layout.height:0}");
            Font font = label.resolvedStyle.unityFontDefinition.font;
            if (font == null || font.name != Letters)
            {
                misfits.Add($"{what}: not in the game's own letters");
                return;
            }
            foreach (char letter in label.text)
                if (letter != '\n' && !font.HasCharacter(letter)) misfits.Add($"{what}: no '{letter}' in {font.name}");
        }

        /// <summary>A reference to a deleted asset or script still has its id but gives nothing.</summary>
        [Test]
        public void No_asset_points_at_something_that_is_gone()
        {
            string[] paths = AssetDatabase.FindAssets("", new[] { "Assets/HollowCrown" }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => !AssetDatabase.IsValidFolder(p)).ToArray();
            Assert.That(paths.Length, Is.GreaterThan(40));
            int objects = 0, references = 0;
            foreach (string path in paths)
            {
                if (path.EndsWith(".unity", System.StringComparison.Ordinal))
                {
                    Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        foreach (Transform t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                            foreach (Component part in t.GetComponents<Component>())
                            {
                                Assert.That(part, Is.Not.Null, $"{path}: a script missing on {t.name}");
                                Whole(part, path);
                            }
                    }
                    finally
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
                else
                    foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        Assert.That(asset != null, Is.True, $"{path}: a part of it does not load");
                        Whole(asset!, path);
                    }
            }
            Debug.Log($"content: {paths.Length} assets, {objects} objects, {references} references");
            Assert.That(references, Is.GreaterThan(10));

            void Whole(Object o, string path)
            {
                objects++;
                using var serialized = new SerializedObject(o);
                SerializedProperty p = serialized.GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (p.objectReferenceValue != null) references++;
                    else Assert.That(p.objectReferenceEntityIdValue, Is.EqualTo(EntityId.None), $"{path}: {o.name}.{p.propertyPath}");
                }
            }
        }
    }
}
