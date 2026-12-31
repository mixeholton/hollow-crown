using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>What is heard of a match: things on the map from where the camera looks, and the music that goes with it.</summary>
    public sealed class MatchSound : IDisposable
    {
        private readonly SoundScene _sounds;
        private readonly MusicScene _music;

        /// <param name="music">It goes on when all else is made anew.</param>
        public MatchSound(Transform parent, GameContent content, EffectLooks looks, MusicScene music, InputActionMap keys, GameSettings settings)
        {
            _sounds = new SoundScene(new SoundBook(content, new WireContent(content)), looks);
            _music = music;
            View = new SoundView(parent, _sounds.Book, keys, settings);
        }

        public SoundView View { get; }

        public void Frame(ClientConnection connection, Vec2 focus)
        {
            ClientLink link = connection.Link;
            _sounds.Update(link.Interpolator, connection.Scene, connection.Session.Latest, connection.Hits, link.Hud, link.Events, focus, link.Pings, link.Beat, connection.Journeys);
            float seconds = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            _music.Turn(View.MusicAt);
            _music.Update(seconds, link.Hud.IsShown, link.Hud.IsDead, link.Hud.MatchSeconds, _sounds.Fight, Wearer(link));
            View.Apply(_sounds, _music, seconds);
        }

        private static BarSide Wearer(ClientLink link) =>
            link.View.News.CrownStatus != CrownStatus.Carried ? BarSide.Neutral : link.View.News.CrownHolder == link.View.Team ? BarSide.Ally : BarSide.Enemy;

        public void Dispose() => View.Dispose();
    }
}
