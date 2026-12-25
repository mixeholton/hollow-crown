using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HollowCrown.View
{
    /// <summary>The keyboard and mouse as they are asked for a key (<see cref="SettingsDoor"/>).</summary>
    public static class KeyPress
    {
        /// <summary>The key that went down in this frame, or the button of the mouse beside the two every game has; null for none.</summary>
        public static string? Next(Keyboard? keyboard, Mouse? mouse)
        {
            if (keyboard != null && keyboard.anyKey.isPressed)
                foreach (KeyControl? key in keyboard.allKeys)
                    if (key != null && key.wasPressedThisFrame) return "<Keyboard>/" + key.name;
            if (mouse == null) return null;
            return mouse.middleButton.wasPressedThisFrame ? "<Mouse>/middleButton" : mouse.forwardButton.wasPressedThisFrame ? "<Mouse>/forwardButton"
                : mouse.backButton.wasPressedThisFrame ? "<Mouse>/backButton" : null;
        }

        /// <summary>What it is called on this keyboard: a key stands where it stands, and the letter on it is the country's.</summary>
        public static string NameOf(string path) => path switch
        {
            "<Mouse>/middleButton" => "Mouse 3",
            "<Mouse>/backButton" => "Mouse 4",
            "<Mouse>/forwardButton" => "Mouse 5",
            _ => InputSystem.FindControl(path)?.displayName ?? InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice),
        };

        /// <summary>The key an action is on now, for the button that shows it.</summary>
        public static string NameOf(InputAction action) => NameOf(action.bindings[0].effectivePath);
    }
}
