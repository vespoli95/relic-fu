using RelicRumble.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RelicRumble.UI
{
    /// <summary>What the keyboard and every gamepad ask of a menu in this frame. Up and right are 1.</summary>
    internal struct MenuInput
    {
        public int X, Y;         // Pressed in this frame
        public int HeldX, HeldY; // Still down
        public int Page;         // Shoulder buttons, or Q and E
        public bool Confirm, Back;
        public bool OnPad;       // A gamepad confirmed

        internal static void Move(ref int current, int next)
        {
            if (current == next) return;
            current = next;
            SoundFX.Menu(MenuCue.Move);
        }

        public static MenuInput Read()
        {
            var input = new MenuInput();
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) input.X = -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) input.X = 1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) input.Y = -1;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) input.Y = 1;
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) input.HeldX = -1;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) input.HeldX = 1;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) input.HeldY = -1;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) input.HeldY = 1;
                if (kb.qKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) input.Page = -1;
                if (kb.eKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame) input.Page = 1;
                input.Confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
                input.Back = kb.escapeKey.wasPressedThisFrame;
            }
            foreach (var pad in Gamepad.all)
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) input.X = -1;
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) input.X = 1;
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) input.Y = -1;
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) input.Y = 1;
                if (pad.dpad.left.isPressed || pad.leftStick.left.isPressed) input.HeldX = -1;
                if (pad.dpad.right.isPressed || pad.leftStick.right.isPressed) input.HeldX = 1;
                if (pad.dpad.down.isPressed || pad.leftStick.down.isPressed) input.HeldY = -1;
                if (pad.dpad.up.isPressed || pad.leftStick.up.isPressed) input.HeldY = 1;
                if (pad.leftShoulder.wasPressedThisFrame) input.Page = -1;
                if (pad.rightShoulder.wasPressedThisFrame) input.Page = 1;
                input.OnPad |= pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
                input.Back |= pad.buttonEast.wasPressedThisFrame;
            }
            input.Confirm |= input.OnPad;
            return input;
        }

        /// <summary>A press counts at once. Holding it repeats after a short wait.</summary>
        public static int Repeat(int pressed, int held, ref float wait)
        {
            if (pressed != 0) { wait = .4f; return pressed; }
            if (held == 0) return 0;
            wait -= Time.unscaledDeltaTime;
            if (wait > 0) return 0;
            wait = .06f;
            return held;
        }
    }
}
