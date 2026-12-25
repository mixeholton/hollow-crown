using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// The settings over a match that goes on under them (M10): Escape opens them when it has nothing else to end, and while they are
    /// up the match's own keys rest. They close by themselves when the match is over or lost.
    /// </summary>
    public sealed class MatchMenu
    {
        public MatchMenu(Transform parent, GameSettings settings, string leave) => Door = new SettingsDoor(parent, settings, leave);

        public SettingsDoor Door { get; }

        /// <summary>In this frame something was changed that is painted or written on buttons: what shows the match has to be made anew.</summary>
        public bool Renews { get; private set; }

        /// <summary>One frame, before anything else hears the keys. Whether the settings are up.</summary>
        /// <param name="busy">Escape has something else to end: an aim, or the shop.</param>
        public bool Frame(ClientSession session, ControlsDriver driver, bool busy)
        {
            Renews = false;
            bool may = session.State == ClientState.Joined && !session.IsOver;
            if (!Door.IsOpen)
            {
                if (!may || busy || !driver.CancelPressed) return false;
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
    }
}
