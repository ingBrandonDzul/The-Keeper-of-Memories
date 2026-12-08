using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KeeperOfMemories.Core
{
    /// <summary>
    /// Lectura mínima de "confirmar" para paneles que funcionan con el juego en pausa
    /// (el lector del jugador ignora la entrada mientras <see cref="TimeScaleController.IsPaused"/>).
    /// </summary>
    public static class UIInput
    {
        public static bool ConfirmPressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null &&
                (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                 keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.jKey.wasPressedThisFrame ||
                 keyboard.eKey.wasPressedThisFrame))
                return true;

            var gamepad = Gamepad.current;
            if (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame))
                return true;

            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                   Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.E) ||
                   Input.GetKeyDown(KeyCode.JoystickButton0) || Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }
    }
}
