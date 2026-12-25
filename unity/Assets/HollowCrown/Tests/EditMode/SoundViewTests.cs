using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>Playtest (12): every sound has its file, and voices are shared out by what matters (docs/THEME.md §6).</summary>
    public class SoundViewTests
    {
        private static readonly GameContent Content = ContentSource.Load();
        private static readonly WireContent Wire = new WireContent(Content);
        private static readonly SoundBook Book = new SoundBook(Content, Wire);
        private GameObject _parent = null!;
        private SoundView _view = null!;

        [SetUp]
        public void Load()
        {
            _parent = new GameObject("Test");
            _view = new SoundView(_parent.transform, Book);
        }

        [TearDown]
        public void Leave()
        {
            _view.Dispose();
            Object.DestroyImmediate(_parent);
        }

        [Test]
        public void Every_sound_has_its_file_and_every_file_its_sound()
        {
            var used = new HashSet<string>();
            var missing = new List<string>();
            for (int i = 0; i < Book.Count; i++)
            {
                if (_view.Clips(i).Count == 0) missing.Add(Book[i]);
                foreach (AudioClip clip in _view.Clips(i))
                {
                    used.Add(clip.name);
                    Assert.That((clip.length > 0.05f, clip.length < 7f, clip.channels), Is.EqualTo((true, true, 1)), clip.name);
                }
            }
            Assert.That(missing, Is.Empty);
            foreach (Cue often in new[] { Cue.HitLevy, Cue.HitClaimant, Cue.HurtMe, Cue.Step, Cue.FallLevy })
                Assert.That(_view.Clips((int)often).Count, Is.GreaterThanOrEqualTo(3), often + " never sounds the same twice");
            for (int i = 0; i < Content.Claimants.Count; i++)
                Assert.That(_view.Clips(Book.OfAttack(Wire.ArchetypeIndex(Content.Claimants[i].Id))).Count, Is.EqualTo(3), Content.Claimants[i].Id);
            foreach (MusicLayer layer in Enum.GetValues(typeof(MusicLayer))) used.Add(MusicScene.Name(layer));
            Assert.That(Resources.LoadAll<AudioClip>(SoundView.Folder).Select(c => c.name).Where(n => !used.Contains(n)), Is.Empty);
        }

        [Test]
        public void The_layers_of_the_music_are_all_of_one_length()
        {
            AudioClip first = _view.Layer(MusicLayer.Drone)!;
            Assert.That(first.length, Is.GreaterThan(30f));
            foreach (MusicLayer layer in Enum.GetValues(typeof(MusicLayer)))
                Assert.That((_view.Layer(layer)!.samples, _view.Layer(layer)!.channels), Is.EqualTo((first.samples, 2)), layer.ToString());
        }

        /// <summary>Four minutes of bots as one of them hears them: nobody's voice is cut off by a lesser one, and nothing is allocated.</summary>
        [Test]
        public void A_match_is_heard_without_allocating_and_without_a_sound_from_a_test()
        {
            var match = new Match(MatchConfig.Standard(3, 3));
            var history = new SnapshotHistory();
            var now = new SnapshotInterpolator();
            var hud = new OwnHud(Content, Wire);
            var events = new EventsHud(Content, Wire);
            var scene = new UnitScene(new UnitLooks(Content, Wire));
            var hits = new HitScene();
            var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
            var music = new MusicScene();
            Unit me = match.Session.Team1[1];
            int most = 0, heard = 0;
            long allocated = 0;
            for (int tick = 1; tick <= 7200; tick++)
            {
                match.Tick();
                Snapshot s = history.Capture(match.Session.World, TeamId.Team1, Wire);
                hud.Update(s, me.Id);
                if (!now.Update(history, (uint)match.Session.World.Tick, match.Session.World.Tick)) continue;
                scene.Update(now);
                hits.Update(now, scene, s, me.Id);
                long before = GC.GetAllocatedBytesForCurrentThread();
                sounds.Update(now, scene, s, hits, hud, events, me.Position);
                music.Update(1f / 30f, true, hud.IsDead, tick / 30.0, sounds.Fight, BarSide.Neutral);
                _view.Apply(sounds, music, 1f / 30f);
                if (tick > 600) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                heard += sounds.Count;
                most = Math.Max(most, _view.Sounding);
            }
            Debug.Log($"{heard} sounds in four minutes, at most {most} voices at once");
            Assert.That(heard, Is.GreaterThan(300));
            Assert.That(most, Is.InRange(4, SoundView.Voices));
            Assert.That(allocated, Is.Zero);
            Assert.That(_view.LayerVolume(MusicLayer.Drone), Is.GreaterThan(0.2f));
            if (Application.isBatchMode) Assert.That(AudioListener.volume, Is.Zero, "a test makes no noise");
        }

        [Test]
        public void The_volume_and_the_music_go_by_the_settings_while_they_play()
        {
            var settings = new GameSettings();
            using var view = new SoundView(_parent.transform, Book, null, settings);
            var sounds = new SoundScene(Book, new EffectLooks(Content, Wire));
            var music = new MusicScene();
            (float Drone, float Wind) Heard()
            {
                for (int i = 0; i < 600; i++) music.Update(1f / 30f, true, false, 300.0, 0f, BarSide.Neutral);
                view.Apply(sounds, music, 1f / 30f);
                return (view.LayerVolume(MusicLayer.Drone), view.LayerVolume(MusicLayer.Wind));
            }
            (float drone, float wind) = Heard();
            Assert.That(drone > 0.05f && wind > 0.05f, Is.True);
            settings[Setting.Music] = 5;
            Assert.That((double)Heard().Drone, Is.EqualTo(drone / 4.0).Within(1e-4));
            Assert.That((double)Heard().Wind, Is.EqualTo(wind).Within(1e-4), "the wind is no music");
            settings[Setting.Sounds] = 0;
            Assert.That((Heard().Wind, Heard().Drone > 0f), Is.EqualTo((0f, true)));
            settings.ToggleMusic();
            Assert.That(Heard().Drone, Is.Zero);
        }

        private sealed class Match
        {
            public readonly MatchSession Session;
            private readonly BotDriver _driver;

            public Match(MatchConfig config)
            {
                Session = MatchFactory.Create(Content, config);
                _driver = new BotDriver(Session.World, BotMatch.Utilities(Session, Content, config));
            }

            public void Tick()
            {
                _driver.Think();
                Session.Match.Step();
            }
        }
    }
}
