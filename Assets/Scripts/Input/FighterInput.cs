using RelicFu.Combat;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.Input
{
    public struct FighterInputFrame
    {
        public Vector2 Move;
        public Vector2 Aim;
        public bool HasCursorWorldPos;
        public Vector3 CursorWorldPos;
        public bool ThrowHeld;
        public bool ThrowPressed;
        public bool ThrowReleased;
        public bool RecallPressed;
        public bool MeleePressed;
        public bool DashPressed;
        public bool JumpPressed;
        public bool AbilityPressed;
    }

    public interface IInputSource
    {
        FighterInputFrame PollInput(FighterController fighter);
    }

    /// <summary>
    /// Nintendo Switch Joy-Con (single sideways or paired), Pro Controller, generic Gamepad,
    /// and 2-player Keyboard input driver. Supports both Unity Input System and Legacy Input Manager.
    ///
    /// Sideways Joy-Con / 4-button Party Layout:
    /// - Stick: Move & Aim
    /// - South Button (B / A): Hold to Charge Throw, Release to Throw, Tap while away to Recall
    /// - West / East Button (Y / X): Melee Slash & Deflect
    /// - North Button / Shoulder L (ZL/SL): Dash (i-frames)
    /// - East / Shoulder R (ZR/SR): Class Signature Ability
    /// </summary>
    public class HumanInputSource : IInputSource
    {
        private readonly int _playerIndex;
        private bool _wasThrowHeld;
        private bool _useMouseAim = true;
        private Vector2 _lastMouseScreenPos;
        private bool _hasLastMousePos;

        public HumanInputSource(int playerIndex)
        {
            _playerIndex = playerIndex;
        }

        public static int ConnectedGamepadCount
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Gamepad.all.Count;
#else
                string[] names = UnityEngine.Input.GetJoystickNames();
                int count = 0;
                for (int i = 0; i < names.Length; i++)
                {
                    if (!string.IsNullOrEmpty(names[i])) count++;
                }
                return count;
#endif
            }
        }

        public static bool WasMenuTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.f1Key.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame))
                return true;
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                if (Gamepad.all[i].selectButton.wasPressedThisFrame || Gamepad.all[i].startButton.wasPressedThisFrame)
                    return true;
            }
            return false;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.F1) || UnityEngine.Input.GetKeyDown(KeyCode.Tab);
#endif
        }

        public FighterInputFrame PollInput(FighterController fighter)
        {
            FighterInputFrame frame = default;

#if ENABLE_INPUT_SYSTEM
            PollNewInputSystem(ref frame, fighter);
#else
            PollLegacyInput(ref frame, fighter);
#endif

            frame.ThrowPressed = frame.ThrowHeld && !_wasThrowHeld;
            frame.ThrowReleased = !frame.ThrowHeld && _wasThrowHeld;
            _wasThrowHeld = frame.ThrowHeld;

            return frame;
        }

        private void ApplyMouseCursorAim(ref FighterInputFrame frame, FighterController fighter, Vector2 mouseScreenPos, bool mouseButtonActive)
        {
            if (!_hasLastMousePos)
            {
                _lastMouseScreenPos = mouseScreenPos;
                _hasLastMousePos = true;
            }
            else if ((mouseScreenPos - _lastMouseScreenPos).sqrMagnitude > 2.25f)
            {
                _lastMouseScreenPos = mouseScreenPos;
                _useMouseAim = true;
            }

            if (mouseButtonActive)
            {
                _useMouseAim = true;
            }

            if (!_useMouseAim || fighter == null) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Ray ray = cam.ScreenPointToRay(new Vector3(mouseScreenPos.x, mouseScreenPos.y, 0f));
            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter) && enter > 0f)
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                hitPoint.y = 0f;
                frame.HasCursorWorldPos = true;
                frame.CursorWorldPos = hitPoint;

                Vector3 toCursor = hitPoint - fighter.transform.position;
                toCursor.y = 0f;
                if (toCursor.sqrMagnitude > 0.04f)
                {
                    Vector3 dir = toCursor.normalized;
                    frame.Aim = new Vector2(dir.x, dir.z);
                }
            }
        }

#if ENABLE_INPUT_SYSTEM
        private void PollNewInputSystem(ref FighterInputFrame frame, FighterController fighter)
        {
            // 1. Gamepad (Switch Joy-Con, Pro Controller, Xbox, DualSense)
            if (_playerIndex < Gamepad.all.Count)
            {
                var pad = Gamepad.all[_playerIndex];
                if (pad != null)
                {
                    Vector2 stick = pad.leftStick.ReadValue();
                    if (stick.magnitude < 0.16f) stick = pad.dpad.ReadValue();
                    Vector2 rightStick = pad.rightStick.ReadValue();

                    if (stick.magnitude > 0.2f || rightStick.magnitude > 0.2f)
                    {
                        _useMouseAim = false;
                    }

                    frame.Move += stick;
                    if (rightStick.magnitude > 0.2f) frame.Aim = rightStick;

                    frame.ThrowHeld |= pad.buttonSouth.isPressed;
                    frame.RecallPressed |= pad.buttonSouth.wasPressedThisFrame;
                    frame.DashPressed |= pad.buttonEast.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame;
                    frame.JumpPressed |= pad.buttonWest.wasPressedThisFrame;
                    frame.AbilityPressed |= pad.buttonNorth.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame;
                }
            }

            // 2. Keyboard + Mouse for PC play (P1 = WASD + Mouse Aim, P2 = Arrow Keys)
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (_playerIndex == 0)
                {
                    Vector2 move = Vector2.zero;
                    if (kb.wKey.isPressed) move.y += 1f;
                    if (kb.sKey.isPressed) move.y -= 1f;
                    if (kb.aKey.isPressed) move.x -= 1f;
                    if (kb.dKey.isPressed) move.x += 1f;
                    if (move.sqrMagnitude > 0.01f) frame.Move = move.normalized;

                    frame.ThrowHeld |= kb.jKey.isPressed;
                    frame.RecallPressed |= kb.jKey.wasPressedThisFrame;
                    frame.JumpPressed |= kb.spaceKey.wasPressedThisFrame;
                    frame.DashPressed |= kb.leftShiftKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
                    frame.AbilityPressed |= kb.eKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame || kb.kKey.wasPressedThisFrame;
                }
                else if (_playerIndex == 1)
                {
                    Vector2 move = Vector2.zero;
                    if (kb.upArrowKey.isPressed) move.y += 1f;
                    if (kb.downArrowKey.isPressed) move.y -= 1f;
                    if (kb.leftArrowKey.isPressed) move.x -= 1f;
                    if (kb.rightArrowKey.isPressed) move.x += 1f;
                    if (move.sqrMagnitude > 0.01f) frame.Move = move.normalized;

                    frame.ThrowHeld |= kb.rightShiftKey.isPressed || kb.numpad1Key.isPressed || kb.slashKey.isPressed;
                    frame.RecallPressed |= kb.rightShiftKey.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame || kb.slashKey.wasPressedThisFrame;
                    frame.JumpPressed |= kb.numpad2Key.wasPressedThisFrame || kb.periodKey.wasPressedThisFrame;
                    frame.DashPressed |= kb.rightCtrlKey.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                    frame.AbilityPressed |= kb.enterKey.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame;
                }
            }

            if (_playerIndex == 0)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    bool lmb = mouse.leftButton.isPressed;
                    bool rmbDown = mouse.rightButton.wasPressedThisFrame;
                    bool mmbDown = mouse.middleButton.wasPressedThisFrame;

                    frame.ThrowHeld |= lmb;
                    frame.RecallPressed |= mouse.leftButton.wasPressedThisFrame;
                    frame.AbilityPressed |= rmbDown || mmbDown;

                    Vector2 mousePos = mouse.position.ReadValue();
                    ApplyMouseCursorAim(ref frame, fighter, mousePos, lmb || rmbDown || mmbDown);
                }
            }
        }
#else
        private void PollLegacyInput(ref FighterInputFrame frame, FighterController fighter)
        {
            if (_playerIndex == 0)
            {
                Vector2 move = new Vector2(
                    (UnityEngine.Input.GetKey(KeyCode.D) ? 1f : 0f) - (UnityEngine.Input.GetKey(KeyCode.A) ? 1f : 0f),
                    (UnityEngine.Input.GetKey(KeyCode.W) ? 1f : 0f) - (UnityEngine.Input.GetKey(KeyCode.S) ? 1f : 0f));

                if (move.sqrMagnitude < 0.01f)
                {
                    move = new Vector2(UnityEngine.Input.GetAxisRaw("Horizontal"), UnityEngine.Input.GetAxisRaw("Vertical"));
                }
                frame.Move = Vector2.ClampMagnitude(move, 1f);

                bool lmb = UnityEngine.Input.GetMouseButton(0);
                bool rmbDown = UnityEngine.Input.GetMouseButtonDown(1);
                bool mmbDown = UnityEngine.Input.GetMouseButtonDown(2);

                frame.ThrowHeld = UnityEngine.Input.GetKey(KeyCode.J) || lmb;
                frame.RecallPressed = UnityEngine.Input.GetKeyDown(KeyCode.J) || UnityEngine.Input.GetMouseButtonDown(0);
                frame.JumpPressed = UnityEngine.Input.GetKeyDown(KeyCode.Space);
                frame.DashPressed = UnityEngine.Input.GetKeyDown(KeyCode.LeftShift) || UnityEngine.Input.GetKeyDown(KeyCode.L);
                frame.AbilityPressed = UnityEngine.Input.GetKeyDown(KeyCode.E) || UnityEngine.Input.GetKeyDown(KeyCode.Q) || UnityEngine.Input.GetKeyDown(KeyCode.U) || UnityEngine.Input.GetKeyDown(KeyCode.K) || rmbDown || mmbDown;

                Vector3 mp = UnityEngine.Input.mousePosition;
                ApplyMouseCursorAim(ref frame, fighter, new Vector2(mp.x, mp.y), lmb || rmbDown || mmbDown);
            }
            else if (_playerIndex == 1)
            {
                Vector2 move = new Vector2(
                    (UnityEngine.Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (UnityEngine.Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
                    (UnityEngine.Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (UnityEngine.Input.GetKey(KeyCode.DownArrow) ? 1f : 0f));
                frame.Move = Vector2.ClampMagnitude(move, 1f);

                frame.ThrowHeld = UnityEngine.Input.GetKey(KeyCode.RightShift) || UnityEngine.Input.GetKey(KeyCode.Keypad1) || UnityEngine.Input.GetKey(KeyCode.Slash);
                frame.RecallPressed = UnityEngine.Input.GetKeyDown(KeyCode.RightShift) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad1) || UnityEngine.Input.GetKeyDown(KeyCode.Slash);
                frame.JumpPressed = UnityEngine.Input.GetKeyDown(KeyCode.Keypad2) || UnityEngine.Input.GetKeyDown(KeyCode.Period);
                frame.DashPressed = UnityEngine.Input.GetKeyDown(KeyCode.RightControl) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad3);
                frame.AbilityPressed = UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad0);
            }
        }
#endif
    }
}
