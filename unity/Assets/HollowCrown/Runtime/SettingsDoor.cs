using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Opens and closes the settings (<see cref="SettingsView"/>) over whatever is there, on a panel and with a pointer of its
    /// own, so that who is under it can leave its keys alone meanwhile. Escape goes back, or leaves a key as it is while one is
    /// asked for. As it closes the settings are kept and Unity is told of them; what is painted or written on buttons
    /// already is for the owner to make anew.
    /// </summary>
    public sealed class SettingsDoor : IDisposable
    {
        private readonly Transform _parent;
        private readonly string? _leave;
        private UIDocument? _document;
        private ControlsDriver? _driver;
        private bool _windowed, _clear;
        private int _keys;

        /// <param name="leave">What the button out of a match says; null for none.</param>
        public SettingsDoor(Transform parent, GameSettings settings, string? leave = null)
        {
            _parent = parent;
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _leave = leave;
        }

        public GameSettings Settings { get; }
        public SettingsPage? Page { get; private set; }
        public SettingsView? View { get; private set; }
        public bool IsOpen => View != null;
        /// <summary>The last time it was closed it was to leave the match.</summary>
        public bool Leaves { get; private set; }
        /// <summary>What was changed while it was open last.</summary>
        public bool KeysChanged => Settings.KeysVersion != _keys;
        public bool ColoursChanged => Settings.ClearColours != _clear;

        public void Open()
        {
            if (IsOpen) return;
            (_windowed, _clear, _keys, Leaves) = (Settings.Windowed, Settings.ClearColours, Settings.KeysVersion, false);
            InputActionMap map = ControlBindings.CreateDefault();
            map.Enable();
            _driver = new ControlsDriver(map);
            _document = OwnHudView.CreateDocument(_parent);
            _document.sortingOrder = 2; // over a match's panel, and over the page to start on
            Page = new SettingsPage(Settings, KeyPress.NameOf);
            View = new SettingsView(_document.rootVisualElement, Page, _leave);
        }

        /// <summary>A frame of it while it is open; true in the one in which it was closed.</summary>
        public bool Frame(Keyboard? keyboard, Mouse? mouse, float screenWidth, float screenHeight)
        {
            if (View == null) return false;
            Vector2? at = PageParts.Place(View.Screen, _driver!.Pointer, screenWidth, screenHeight);
            View.Point(at);
            if (_driver.CancelPressed)
            {
                if (Page!.Asking < 0) return Close();
                Page.Forget();
            }
            else if (Page!.Asking >= 0 && KeyPress.Next(keyboard, mouse) is string key) Page.Press(key);
            if (at != null && _driver.ConfirmPressed)
            {
                SettingsWay way = View.Click(at.Value);
                if (way != SettingsWay.Stay) return Close(leaves: way == SettingsWay.Leave);
            }
            View.Apply();
            return false;
        }

        /// <summary>What was set holds from now on, and the next time.</summary>
        public bool Close(bool leaves = false)
        {
            if (!IsOpen) return false;
            Leaves = leaves;
            Settings.Save();
            ScreenSettings.Apply(Settings);
            if (Settings.Windowed != _windowed) ScreenSettings.Fill(Settings.Windowed);
            Dispose();
            return true;
        }

        public void Dispose()
        {
            if (_document != null)
            {
                _document.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(_document.gameObject);
                else UnityEngine.Object.DestroyImmediate(_document.gameObject);
            }
            _driver?.Map.Disable();
            _driver?.Map.Dispose();
            (_document, _driver, Page, View) = (null, null, null, null);
        }
    }
}
