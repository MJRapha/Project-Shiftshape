using UnityEngine;
using UnityEngine.InputSystem;

namespace Shiftshape
{
    /// <summary>
    /// Reads keyboard/gamepad directly via the Input System package (no .inputactions asset needed).
    /// Replace with your own action-based reader later; the rest of the code only uses this class's API.
    /// Keys: A/D or arrows = move, Space = jump, J = attack, E (hold) = absorb.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        public float Move { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool AbsorbHeld { get; private set; }

        bool jumpLatch;
        bool attackLatch;

        // Dash / interact presses expire quickly so a press made long ago (before the ability
        // was unlocked, or far from a bench) never fires later by surprise.
        const float PressWindow = 0.15f;
        float dashPressedTime = -10f;
        float interactPressedTime = -10f;

        void Update()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            float x = 0f;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
            }
            if (pad != null)
            {
                float stick = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(stick) > 0.2f) x = stick;
            }
            Move = Mathf.Clamp(x, -1f, 1f);

            JumpHeld = (kb != null && kb.spaceKey.isPressed) || (pad != null && pad.buttonSouth.isPressed);
            AbsorbHeld = (kb != null && kb.eKey.isPressed) || (pad != null && pad.buttonEast.isPressed);

            // Latch presses so FixedUpdate never misses a press that happened between physics steps.
            if ((kb != null && kb.spaceKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                jumpLatch = true;
            if ((kb != null && kb.jKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame))
                attackLatch = true;

            // Dash: Left Shift / L / gamepad right shoulder
            if ((kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame)) ||
                (pad != null && pad.rightShoulder.wasPressedThisFrame))
                dashPressedTime = Time.time;

            // Interact (rest at a bench): F / gamepad North
            if ((kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
                interactPressedTime = Time.time;
        }

        public bool ConsumeDash()
        {
            bool r = Time.time - dashPressedTime <= PressWindow;
            dashPressedTime = -10f;
            return r;
        }

        public bool ConsumeInteract()
        {
            bool r = Time.time - interactPressedTime <= PressWindow;
            interactPressedTime = -10f;
            return r;
        }

        public bool ConsumeJump()
        {
            bool r = jumpLatch;
            jumpLatch = false;
            return r;
        }

        public bool ConsumeAttack()
        {
            bool r = attackLatch;
            attackLatch = false;
            return r;
        }
    }
}
