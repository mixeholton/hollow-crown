using HollowCrown.Client;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's actions (M6 input c) on the keys the player has them on (<see cref="KeyTable"/>, <see cref="GameSettings"/>). Always
    /// the same: the right button orders (move or attack), the left one confirms an aim, and Escape leads out.
    /// </summary>
    public static class ControlBindings
    {
        public const string MapName = "Player";
        public const string Point = "Point", Order = "Order", Confirm = "Confirm", AttackMove = "AttackMove", Stop = "Stop",
            Cancel = "Cancel", SelfCast = "SelfCast", LevelUp = "LevelUp", Recall = "Recall", Shop = "Shop", Score = "Score", CameraCentre = "CameraCentre", CameraLock = "CameraLock",
            Ping = "Ping", PingDanger = "PingDanger", LeadOther = "LeadOther", LeadAll = "LeadAll", Music = "Music", Quieter = "Quieter", Louder = "Louder";

        public static string Ability(int slot) => "Ability" + slot;

        /// <summary>A new map with every action on its key; disabled until the caller enables it.</summary>
        /// <param name="settings">The player's own keys; those of the <see cref="KeyTable"/> when null.</param>
        public static InputActionMap CreateDefault(GameSettings? settings = null)
        {
            var map = new InputActionMap(MapName);
            map.AddAction(Point, InputActionType.Value, "<Pointer>/position", expectedControlLayout: "Vector2");
            map.AddAction(Order, InputActionType.Button, "<Mouse>/rightButton");
            map.AddAction(Confirm, InputActionType.Button, "<Mouse>/leftButton");
            map.AddAction(Cancel, InputActionType.Button, "<Keyboard>/escape");
            for (int i = 0; i < KeyTable.All.Count; i++) map.AddAction(KeyTable.All[i].Action, InputActionType.Button, settings?.Key(i) ?? KeyTable.All[i].Path);
            return map;
        }
    }
}
