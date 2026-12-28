using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's camera (M6): a <see cref="CameraRig"/> decides the ground point in the middle of the view, this
    /// puts a Unity camera above and south of it, looking down north. On a 16:9 screen it shows 9 m of ground below its
    /// Claimant, 15 m above and 16 m to each side: the longest ability (11 m) and most sight (11 m) up and across. Call
    /// <see cref="Frame(double, ControlsDriver, bool, UnitScene, UnitId)"/> after the scene is updated and before it is
    /// drawn, so the view and its Claimant move in the same frame. Until the first Claimant is drawn the camera is left
    /// where the scene has it.
    /// </summary>
    public sealed class PlayerCamera
    {
        public const float Pitch = 56f, Distance = 26f, FieldOfView = 40f;

        /// <summary>How far a big hit moves the view at most, in metres: felt, and no reason to miss a click.</summary>
        public const float ShakeMetres = 0.14f;

        private readonly Camera _camera;
        private double _last = double.NaN;

        public PlayerCamera(Camera camera, MapDefinition map)
        {
            _camera = camera != null ? camera : throw new ArgumentNullException(nameof(camera));
            Rig = CameraRig.For(map);
        }

        public CameraRig Rig { get; }
        /// <summary>1 as a big hit of the player's lands, falling to 0 (<see cref="HitScene.Shake"/>).</summary>
        public float Shake { get; set; }

        /// <summary>One frame: the own Claimant as the scene draws it. Unfocused, the pointer pans nothing.</summary>
        /// <param name="between">Where to look instead of at the Claimant itself, for one with several bodies.</param>
        public void Frame(double now, ControlsDriver driver, bool focused, UnitScene scene, UnitId me, Vec2? between = null)
        {
            int index = me.IsNone ? -1 : scene.Find(me);
            if (index < 0) Frame(now, driver, focused, null, false);
            else Frame(now, driver, focused, between ?? scene[index].Position, !scene[index].Dead);
        }

        public void Frame(double now, ControlsDriver driver, bool focused, Vec2? own, bool alive)
        {
            float seconds = double.IsNaN(_last) ? 0f : (float)(now - _last);
            _last = now;
            if (driver.CameraLockPressed) Rig.Locked = !Rig.Locked;
            Vector2 pointer = driver.Pointer;
            Vec2 pan = focused ? CameraRig.EdgePan(pointer.x, pointer.y, _camera.pixelWidth, _camera.pixelHeight) : Vec2.Zero;
            Rig.Frame(seconds, pan, driver.CameraCentreHeld, own, alive);
            if (!Rig.IsPlaced) return;
            Look(_camera, Rig.Focus);
            if (!(Shake > 0f)) return;
            float far = ShakeMetres * Shake * Shake, turn = (float)(now % 60.0);
            Transform t = _camera.transform;
            t.position += (t.right * Mathf.Sin(turn * 97f) + t.up * Mathf.Cos(turn * 83f)) * far;
        }

        /// <summary>Puts a camera where the player's stands with this ground point in the middle of its view.</summary>
        public static void Look(Camera camera, Vec2 focus)
        {
            Quaternion down = Quaternion.Euler(Pitch, 0f, 0f);
            camera.fieldOfView = FieldOfView;
            camera.transform.SetPositionAndRotation(MapSpace.ToWorld(focus) - down * Vector3.forward * Distance, down);
        }
    }
}
