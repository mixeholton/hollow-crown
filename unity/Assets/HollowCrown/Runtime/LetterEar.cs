using System;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>What is typed, as letters of the keyboard's layout and not as keys, from whichever keyboard is in use.</summary>
    internal sealed class LetterEar : IDisposable
    {
        private readonly Action<char> _heard;

        public LetterEar(Action<char> heard) => _heard = heard ?? throw new ArgumentNullException(nameof(heard));

        private Keyboard? _keyboard;

        /// <summary>Call every frame with the keyboard there is: one may be plugged in while the game runs.</summary>
        public Keyboard? Follow(Keyboard? keyboard)
        {
            if (keyboard == _keyboard) return keyboard;
            if (_keyboard != null) _keyboard.onTextInput -= _heard;
            _keyboard = keyboard;
            if (_keyboard != null) _keyboard.onTextInput += _heard;
            return keyboard;
        }

        public void Dispose() => Follow(null);
    }
}
