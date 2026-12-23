using HollowCrown.Sim.Core;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Where the pointer meets the ground (y = 0, <see cref="MapSpace"/>): the click point every order uses. A ray
    /// that never comes down to the ground (level or upward, or starting below it) picks nothing.
    /// </summary>
    public static class GroundPick
    {
        public static bool TryPick(Camera camera, Vector2 screen, out Vec2 ground) => TryPick(camera.ScreenPointToRay(screen), out ground);

        /// <param name="lean">How far over the ground the ray moves for each metre up (<see cref="HollowCrown.Client.Pointing"/>).</param>
        public static bool TryPick(Camera camera, Vector2 screen, out Vec2 ground, out Vec2 lean)
        {
            Ray ray = camera.ScreenPointToRay(screen);
            bool hit = TryPick(ray, out ground);
            lean = hit ? MapSpace.ToSim(ray.direction * (-1f / ray.direction.y)) : Vec2.Zero;
            return hit;
        }

        public static bool TryPick(Ray ray, out Vec2 ground)
        {
            ground = Vec2.Zero;
            float down = ray.direction.y;
            if (down >= -1e-6f || ray.origin.y <= 0f) return false;
            float t = -ray.origin.y / down;
            Vector3 hit = ray.origin + ray.direction * t;
            ground = MapSpace.ToSim(hit);
            return ground.IsFinite;
        }
    }
}
