using UnityEngine;
using UnityEngine.InputSystem;

namespace Shiftshape
{
    /// <summary>
    /// Shared menu controls (title screen, pause menu): keyboard, gamepad and mouse, read straight from the devices.
    /// Works while the game is stopped (Time.timeScale 0).
    /// </summary>
    public static class MenuInput
    {
        /// <summary>Enter / Space / gamepad A.</summary>
        public static bool Confirm()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                   (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        /// <summary>Esc / gamepad B.</summary>
        public static bool Back()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }

        /// <summary>-1 up, 1 down, 0 none. stickDir remembers the stick, so holding it moves one step.</summary>
        public static int Step(ref int stickDir)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            int step = 0;
            if (kb != null)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) step = -1;
                if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) step = 1;
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) step = -1;
                if (pad.dpad.down.wasPressedThisFrame) step = 1;

                float y = pad.leftStick.y.ReadValue();
                int dir = y > 0.6f ? -1 : y < -0.6f ? 1 : 0;
                if (dir != 0 && dir != stickDir) step = dir;
                if (Mathf.Abs(y) < 0.3f || dir != 0) stickDir = dir;
            }
            return step;
        }

        /// <summary>Index of the item under the mouse (-1 if none), and whether the mouse moved or clicked this frame.</summary>
        public static int MouseOver(RectTransform[] items, int count, out bool moved, out bool clicked)
        {
            moved = clicked = false;
            var mouse = Mouse.current;
            if (mouse == null) return -1;
            moved = mouse.delta.ReadValue().sqrMagnitude > 0f;
            clicked = mouse.leftButton.wasPressedThisFrame;
            Vector2 pos = mouse.position.ReadValue();
            for (int i = 0; i < count; i++)
                if (items[i] != null && items[i].gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(items[i], pos, null)) return i;
            return -1;
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
