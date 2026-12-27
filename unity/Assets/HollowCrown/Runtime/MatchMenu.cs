using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// What comes up over a match (M10). The settings, while it goes on under them: Escape opens them when it has nothing else to end,
    /// and they close by themselves when the match is over or lost. While one chooses a Claimant or looks at a match again Escape
    /// leads out, and a button there opens them. And the page about the match, a moment after its end
    /// (<see cref="ReportDoor"/>). While either is up the match's own keys rest. Where there is nothing to play and the notice
    /// says that Escape leads out (<see cref="ClientNotice.Escape"/>), it does.
    /// </summary>
    public sealed class MatchMenu : IDisposable
    {
        private readonly bool _film;
        private bool _out, _was;

        /// <param name="home">There is a page to go back to; else the way out is out of the game.</param>
        /// <param name="film">It is a match looked at again: nothing to play, and Escape is the way back from it.</param>
        public MatchMenu(Transform parent, GameSettings settings, bool home, bool film = false)
        {
            _film = film;
            Door = new SettingsDoor(parent, settings, film ? null : home ? "Leave the match" : "Leave the game");
            Report = new ReportDoor(parent, home ? "Back to the start" : "Leave the game", home);
        }

        public SettingsDoor Door { get; }
        public ReportDoor Report { get; }
        /// <summary>The settings are up, or were as this frame began: Escape was for them, and leads nowhere else.</summary>
        public bool IsSetting => _was || Door.IsOpen;
        /// <summary>The player is done here.</summary>
        public bool Leaves => _out || Door.Leaves || Report.Way == ReportWay.Leave;
        /// <summary>The player wants to look at the match that was just played.</summary>
        public bool Watches => Report.Way == ReportWay.Watch;

        /// <summary>In this frame something was changed that is painted or written on buttons: what shows the match has to be made anew.</summary>
        public bool Renews { get; private set; }

        /// <summary>One frame, before anything else hears the keys. Whether something is up.</summary>
        /// <param name="busy">Escape has something else to end: an aim, or the shop.</param>
        /// <param name="asked">The button for the settings was clicked.</param>
        public bool Frame(ClientConnection connection, ControlsDriver driver, bool busy, bool asked = false)
        {
            Renews = _out = false;
            _was = Door.IsOpen;
            ClientSession session = connection.Session;
            bool plays = session.State == ClientState.Joined && !session.IsOver, may = _film || plays || session.State == ClientState.Choosing;
            if (!Door.IsOpen)
            {
                if (!_film && Report.Frame(connection.Link.Report, connection.Kept != null, connection.Unkept, Screen.width, Screen.height))
                {
                    driver.Map.Disable();
                    return true;
                }
                if (!(asked && may))
                {
                    if (_film || busy || !driver.CancelPressed) return false;
                    _out = !plays && connection.Notice.MayLeave;
                    if (!plays) return false;
                }
                driver.Map.Disable();
                Door.Open();
                return true;
            }
            bool closed = may ? Door.Frame(Keyboard.current, Mouse.current, Screen.width, Screen.height) : Door.Close();
            if (!closed) return true;
            driver.Map.Enable();
            Renews = Door.KeysChanged || Door.ColoursChanged;
            return false;
        }

        public void Dispose()
        {
            Door.Dispose();
            Report.Dispose();
        }
    }
}
