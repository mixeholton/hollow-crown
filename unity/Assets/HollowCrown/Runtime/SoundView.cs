using System;
using System.Collections.Generic;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Plays what <see cref="SoundScene"/> and <see cref="MusicScene"/> say (docs/THEME.md §6), from the files art/sound
    /// makes: a fixed set of voices, the least important of which gives way when all are taken; the music's layers together from the
    /// first moment, so that they stay in step. Only the window in front is heard, and none that runs without a window.
    /// Nothing is allocated once the files are in.
    /// </summary>
    public sealed class SoundView : IDisposable
    {
        /// <summary>Under Resources.</summary>
        public const string Folder = "Sound";
        public const int Voices = 24;
        /// <summary>Of the whole: how loud the music is beside the rest.</summary>
        public const float MusicShare = 0.65f;

        private struct Voice
        {
            public AudioSource Source;
            public SoundRank Rank;
            public float Gain, Left;
        }

        private readonly GameObject _root;
        private readonly AudioClip[][] _clips;
        private readonly Voice[] _voices = new Voice[Voices];
        private readonly AudioSource[] _layers = new AudioSource[MusicScene.Layers];
        private readonly SoundRoom _room = new SoundRoom();
        private readonly InputAction? _music, _quieter, _louder;
        private readonly GameSettings _settings;

        /// <param name="settings">How loud the player has it, also while it plays; as at first when null.</param>
        public SoundView(Transform parent, SoundBook book, InputActionMap? keys = null, GameSettings? settings = null)
        {
            _settings = settings ?? new GameSettings();
            if (book == null) throw new ArgumentNullException(nameof(book));
            _root = new GameObject("Sound");
            _root.transform.SetParent(parent, false);
            if (Object.FindAnyObjectByType<AudioListener>() == null) _root.AddComponent<AudioListener>();
            var files = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(Folder)) files[clip.name] = clip;
            _clips = new AudioClip[book.Count][];
            for (int i = 0; i < _clips.Length; i++) _clips[i] = Variants(files, book[i]);
            for (int i = 0; i < Voices; i++) _voices[i].Source = Source("Voice", 128);
            double together = AudioSettings.dspTime + 0.2;
            for (int i = 0; i < _layers.Length; i++)
            {
                AudioSource layer = _layers[i] = Source(MusicScene.Name((MusicLayer)i), 0);
                files.TryGetValue(MusicScene.Name((MusicLayer)i), out AudioClip? clip);
                layer.clip = clip;
                layer.loop = true;
                layer.volume = 0f;
                if (clip != null) layer.PlayScheduled(together);
            }
            _music = keys?.FindAction(ControlBindings.Music);
            _quieter = keys?.FindAction(ControlBindings.Quieter);
            _louder = keys?.FindAction(ControlBindings.Louder);
            Focused = Application.isFocused;
        }

        public bool Focused { get; set; }
        /// <summary>Voices sounding now.</summary>
        public int Sounding { get; private set; }

        /// <summary>The files of one sound; empty if there are none.</summary>
        public IReadOnlyList<AudioClip> Clips(int sound) => _clips[sound];
        public AudioClip? Layer(MusicLayer layer) => _layers[(int)layer].clip;
        /// <summary>Where the music is in its round, in seconds (<see cref="MusicScene.Turn"/>).</summary>
        public float MusicAt => _layers[0].time;
        public float LayerVolume(MusicLayer layer) => _layers[(int)layer].volume;

        private static AudioClip[] Variants(Dictionary<string, AudioClip> files, string name)
        {
            if (files.TryGetValue(name, out AudioClip? only)) return new[] { only };
            var all = new List<AudioClip>();
            while (files.TryGetValue($"{name}_{all.Count + 1}", out AudioClip? next)) all.Add(next);
            return all.ToArray();
        }

        private AudioSource Source(string name, int priority)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(_root.transform, false);
            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // from where, SoundScene has reckoned
            source.priority = priority;
            return source;
        }

        /// <param name="seconds">Since the last frame.</param>
        public void Apply(SoundScene scene, MusicScene music, float seconds)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (music == null) throw new ArgumentNullException(nameof(music));
            Keys();
            _room.Update(seconds);
            for (int i = 0; i < Voices; i++) _voices[i].Left -= seconds;
            for (int i = 0; i < scene.Count; i++) Play(in scene[i]);
            Sounding = 0;
            float sounds = _settings.SoundShare;
            for (int i = 0; i < Voices; i++)
            {
                if (_voices[i].Left <= 0f) continue;
                Sounding++;
                _voices[i].Source.volume = _voices[i].Gain * _room.For(_voices[i].Rank) * sounds;
            }
            float share = _settings.MusicShare * MusicShare * _room.For(SoundRank.Ambience);
            for (int i = 0; i < _layers.Length; i++)
                _layers[i].volume = music.Gain((MusicLayer)i) * ((MusicLayer)i == MusicLayer.Wind ? sounds : share);
            AudioListener.volume = Focused && !Application.isBatchMode ? _settings.Volume : 0f;
        }

        private void Play(in SceneSound s)
        {
            AudioClip[] clips = _clips[s.Sound];
            if (clips.Length == 0) return;
            int at = Free(s.Rank);
            if (at < 0) return;
            _room.Heard(s.Rank);
            ref Voice v = ref _voices[at];
            AudioClip clip = clips[s.Variant % clips.Length];
            v.Rank = s.Rank;
            v.Gain = s.Gain;
            v.Left = clip.length / s.Pitch;
            v.Source.Stop();
            v.Source.clip = clip;
            v.Source.pitch = s.Pitch;
            v.Source.panStereo = s.Pan;
            v.Source.volume = s.Gain * _room.For(s.Rank) * _settings.SoundShare;
            v.Source.Play();
        }

        /// <summary>A voice that is silent, or the one that matters least and is nearest its end, if it matters no more than this; −1 for none.</summary>
        private int Free(SoundRank rank)
        {
            int least = 0;
            for (int i = 0; i < Voices; i++)
            {
                if (_voices[i].Left <= 0f) return i;
                if (_voices[i].Rank < _voices[least].Rank || _voices[i].Rank == _voices[least].Rank && _voices[i].Left < _voices[least].Left) least = i;
            }
            return _voices[least].Rank <= rank ? least : -1;
        }

        private void Keys()
        {
            int before = _settings.Version;
            if (_music != null && _music.WasPressedThisFrame()) _settings.ToggleMusic();
            if (_quieter != null && _quieter.WasPressedThisFrame()) _settings[Setting.Loudness]--;
            if (_louder != null && _louder.WasPressedThisFrame()) _settings[Setting.Loudness]++;
            if (_settings.Version != before) _settings.Save();
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(_root);
            else Object.DestroyImmediate(_root);
        }
    }
}
