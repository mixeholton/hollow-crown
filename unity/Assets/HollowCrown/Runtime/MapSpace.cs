using HollowCrown.Sim.Core;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The sim's plane in Unity's world: sim metres are Unity metres, sim +X is world +X (east), sim +Y is world +Z
    /// (north), and the ground is y = 0. The one place the two coordinate systems meet.
    /// </summary>
    public static class MapSpace
    {
        public static Vector3 ToWorld(Vec2 p, float height = 0f) => new Vector3(p.X, height, p.Y);

        public static Vec2 ToSim(Vector3 world) => new Vec2(world.x, world.z);
    }
}
