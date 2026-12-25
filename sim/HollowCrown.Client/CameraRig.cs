using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;

namespace HollowCrown.Client
{
    /// <summary>
    /// The ground point the player looks at (docs/BLUEPRINT.md §8, 9): it pans while the pointer is at a screen edge,
    /// follows the own Claimant while centre is held or while locked, and keeps to the map. Every step is the exact
    /// solution over the frame's time, not a share per frame, so the frame rate changes nothing and uneven frames do
    /// not shudder. From farther than <see cref="CutMetres"/> (a recall, a respawn, the far lane) it cuts: racing over
    /// the map would only sicken. Dead, a locked camera pans. When the living Claimant is suddenly elsewhere (a recall, a
    /// return from the dead) a free camera goes there too. No Unity, no allocation.
    /// </summary>
    public sealed class CameraRig
    {
        /// <summary>The map end to end in under five seconds: a first guess, for playtests to tune.</summary>
        public const float PanMetresPerSecond = 35f;
        /// <summary>The pan's speed covers 63 % of a change in this time.</summary>
        public const float PanSeconds = 0.06f;
        /// <summary>A followed walk is this far behind the centre (0.35 m at 3.5 m/s), which hides corrections.</summary>
        public const float FollowSeconds = 0.1f;
        public const float CutMetres = 15f;
        /// <summary>A longer frame pans as this one: a hitch never throws the view.</summary>
        public const float MaxFrameSeconds = 0.1f;
        /// <summary>The edge that pans, as a share of the screen's height (11 pixels at 1080).</summary>
        public const float EdgeShare = 0.01f;

        private Vec2 _speed, _followed;
        private Vec2? _lastOwn;
        private bool _following;
        private Vec2? _look;

        public CameraRig(Vec2 min, Vec2 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>A rig that keeps to this map's boundary.</summary>
        public static CameraRig For(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            Vec2 min = map.Boundary[0], max = min;
            foreach (Vec2 p in map.Boundary)
            {
                min = new Vec2(MathF.Min(min.X, p.X), MathF.Min(min.Y, p.Y));
                max = new Vec2(MathF.Max(max.X, p.X), MathF.Max(max.Y, p.Y));
            }
            return new CameraRig(min, max);
        }

        public Vec2 Min { get; }
        public Vec2 Max { get; }

        /// <summary>The ground point in the middle of the view; meaningless until <see cref="IsPlaced"/>.</summary>
        public Vec2 Focus { get; private set; }

        /// <summary>It has seen the own Claimant once and stands somewhere.</summary>
        public bool IsPlaced { get; private set; }

        /// <summary>It jumped in the last frame rather than moved.</summary>
        public bool Cut { get; private set; }

        /// <summary>Follow the own Claimant while it lives. Off at first: the owner's wish after the first playtest.</summary>
        public bool Locked { get; set; }

        /// <summary>How fast it pans beside the usual: 0 not at all.</summary>
        public float PanSpeed { get; set; } = 1f;

        /// <summary>
        /// The next frame looks here, whatever else would move it: a click on the minimap, called again each frame while
        /// the button is held. After the last, a locked camera goes back to the own Claimant and a free one stays.
        /// </summary>
        public void Look(Vec2 ground)
        {
            if (ground.IsFinite) _look = ground;
        }

        /// <summary>
        /// One frame of <paramref name="seconds"/>: <paramref name="pan"/> from <see cref="EdgePan"/>,
        /// <paramref name="centre"/> while its key is held, the own Claimant where it is drawn (null when it is not) and
        /// whether it lives.
        /// </summary>
        public void Frame(float seconds, Vec2 pan, bool centre, Vec2? own, bool alive)
        {
            Cut = false;
            bool elsewhere = own != null && alive && _lastOwn is Vec2 last && Vec2.Distance(own.Value, last) > CutMetres;
            if (own != null) _lastOwn = own;
            if (!IsPlaced)
            {
                if (own == null) return;
                IsPlaced = true;
                CutTo(own.Value);
                return;
            }
            if (_look is Vec2 look)
            {
                _look = null;
                _speed = Vec2.Zero;
                _following = false;
                CutTo(look);
                return;
            }
            if (!(seconds > 0f)) return;
            if (own != null && (centre || (Locked && alive))) Follow(seconds, own.Value);
            else if (elsewhere)
            {
                _speed = Vec2.Zero;
                _following = false;
                CutTo(own!.Value);
            }
            else Pan(MathF.Min(seconds, MaxFrameSeconds), pan * (PanMetresPerSecond * PanSpeed));
        }

        private void CutTo(Vec2 own)
        {
            Focus = Keep(own);
            Cut = true;
            _followed = own;
        }

        private void Follow(float seconds, Vec2 own)
        {
            _speed = Vec2.Zero;
            if (!_following) _followed = own;
            _following = true;
            if (Vec2.Distance(own, Focus) > CutMetres)
            {
                CutTo(own);
                return;
            }
            // First-order lag behind a point that moved evenly over the frame, solved over the frame.
            Vec2 behind = (own - _followed) * (FollowSeconds / seconds);
            Focus = Keep(own - behind + (Focus - _followed + behind) * MathF.Exp(-seconds / FollowSeconds));
            _followed = own;
        }

        private void Pan(float seconds, Vec2 speed)
        {
            _following = false;
            float left = MathF.Exp(-seconds / PanSeconds);
            Vec2 change = _speed - speed;
            Vec2 to = Focus + speed * seconds + change * (PanSeconds * (1f - left));
            _speed = speed + change * left;
            Focus = Keep(to);
            _speed = new Vec2(Focus.X == to.X ? _speed.X : 0f, Focus.Y == to.Y ? _speed.Y : 0f);
        }

        private Vec2 Keep(Vec2 p) => new Vec2(Math.Clamp(p.X, Min.X, Max.X), Math.Clamp(p.Y, Min.Y, Max.Y));

        /// <summary>
        /// The way to pan for a pointer at these pixels (y up) of a screen this large: a unit vector at an edge, zero
        /// inside, and zero off the screen, where the pointer is on something else.
        /// </summary>
        public static Vec2 EdgePan(float x, float y, float width, float height)
        {
            if (!(width > 0f && height > 0f && x >= 0f && y >= 0f && x <= width && y <= height)) return Vec2.Zero;
            float edge = height * EdgeShare;
            float right = x < edge ? -1f : x > width - 1f - edge ? 1f : 0f;
            float up = y < edge ? -1f : y > height - 1f - edge ? 1f : 0f;
            return new Vec2(right, up).Normalized;
        }
    }
}
