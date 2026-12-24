using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's actions and their default keys (M6 input c), built in code so the defaults live in one readable
    /// place; a player's own keys go on top as binding overrides (rebinding, M10). Mouse: right button orders (move or
    /// attack), left button confirms an aim. Keyboard: Q W E R the four abilities, D F the two spare slots, 1 2 the two spells of one's choice, A
    /// attack-move, S stop, Escape cancels, Alt held casts on oneself, Ctrl held levels an ability up instead of casting
    /// it, B recalls, P opens the shop, Tab held shows the scoreboard; Space held centres the camera, Y locks it; F9 turns the
    /// music off and on, F10 and F11 make everything quieter and louder.
    /// </summary>
    public static class ControlBindings
    {
        public const string MapName = "Player";
        public const string Point = "Point", Order = "Order", Confirm = "Confirm", AttackMove = "AttackMove", Stop = "Stop",
            Cancel = "Cancel", SelfCast = "SelfCast", LevelUp = "LevelUp", Recall = "Recall", Shop = "Shop", Score = "Score", CameraCentre = "CameraCentre", CameraLock = "CameraLock",
            Music = "Music", Quieter = "Quieter", Louder = "Louder";

        /// <summary>Default keys of ability slots 0 to 7.</summary>
        public static readonly string[] AbilityKeys = { "<Keyboard>/q", "<Keyboard>/w", "<Keyboard>/e", "<Keyboard>/r", "<Keyboard>/d", "<Keyboard>/f", "<Keyboard>/1", "<Keyboard>/2" };

        public static string Ability(int slot) => "Ability" + slot;

        /// <summary>A new map with every action on its default key; disabled until the caller enables it.</summary>
        public static InputActionMap CreateDefault()
        {
            var map = new InputActionMap(MapName);
            map.AddAction(Point, InputActionType.Value, "<Pointer>/position", expectedControlLayout: "Vector2");
            map.AddAction(Order, InputActionType.Button, "<Mouse>/rightButton");
            map.AddAction(Confirm, InputActionType.Button, "<Mouse>/leftButton");
            map.AddAction(AttackMove, InputActionType.Button, "<Keyboard>/a");
            map.AddAction(Stop, InputActionType.Button, "<Keyboard>/s");
            map.AddAction(Cancel, InputActionType.Button, "<Keyboard>/escape");
            InputAction self = map.AddAction(SelfCast, InputActionType.Button, "<Keyboard>/leftAlt");
            self.AddBinding("<Keyboard>/rightAlt");
            InputAction level = map.AddAction(LevelUp, InputActionType.Button, "<Keyboard>/leftCtrl");
            level.AddBinding("<Keyboard>/rightCtrl");
            map.AddAction(Recall, InputActionType.Button, "<Keyboard>/b");
            map.AddAction(Shop, InputActionType.Button, "<Keyboard>/p");
            map.AddAction(Score, InputActionType.Button, "<Keyboard>/tab");
            map.AddAction(CameraCentre, InputActionType.Button, "<Keyboard>/space");
            map.AddAction(CameraLock, InputActionType.Button, "<Keyboard>/y");
            map.AddAction(Music, InputActionType.Button, "<Keyboard>/f9");
            map.AddAction(Quieter, InputActionType.Button, "<Keyboard>/f10");
            map.AddAction(Louder, InputActionType.Button, "<Keyboard>/f11");
            for (int slot = 0; slot < AbilityKeys.Length; slot++) map.AddAction(Ability(slot), InputActionType.Button, AbilityKeys[slot]);
            return map;
        }
    }
}
