using System;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The world loses its colour while the player's Claimant is dead and gets it back on its return (the owner's wish
    /// after the first playtest): one number for all the game's shaders (Shaders/Greyed.hlsl). The number outlives a
    /// scene, so disposing sets it back.
    /// </summary>
    public sealed class GreyedWorld : IDisposable
    {
        /// <summary>How long the colour takes to go, and to come back.</summary>
        public const float GoSeconds = 0.8f, ReturnSeconds = 0.3f;
        public static readonly int Id = Shader.PropertyToID("_HollowGrey");

        private double _last = double.NaN;

        /// <summary>0 in colour, 1 grey.</summary>
        public float Amount { get; private set; }

        public void Apply(bool dead, double now)
        {
            float seconds = double.IsNaN(_last) ? 0f : Mathf.Max(0f, (float)(now - _last));
            _last = now;
            float to = dead ? 1f : 0f;
            if (Amount == to) return;
            Set(Mathf.MoveTowards(Amount, to, seconds / (dead ? GoSeconds : ReturnSeconds)));
        }

        public void Dispose() => Set(0f);

        private void Set(float amount)
        {
            Amount = amount;
            Shader.SetGlobalFloat(Id, Mathf.SmoothStep(0f, 1f, amount));
        }
    }
}
