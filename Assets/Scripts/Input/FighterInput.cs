using RelicRumble.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RelicRumble.Input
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
        public bool DashPressed;
        public bool JumpPressed;
        public bool AbilityPressed;
    }

    public interface IInputSource
    {
        FighterInputFrame PollInput(FighterController fighter);
    }

    /// <summary>
    /// Poll one assigned gamepad or one of the two keyboard layouts.
    /// South attacks, west jumps, east dashes and north uses the class ability.
    /// </summary>
    public class HumanInputSource : IInputSource
    {
        private readonly int _playerIndex, _pad;
        private bool _wasThrowHeld;
        private bool _useMouseAim = true;
        private Vector2 _lastMouseScreenPos;
        private bool _hasLastMousePos;

        public HumanInputSource(int playerIndex, int pad = -1)
        {
            _playerIndex = playerIndex;
            _pad = pad;
        }

        public static bool WasMenuTogglePressed()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.f1Key.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame);
        }

        public FighterInputFrame PollInput(FighterController fighter)
        {
            FighterInputFrame frame = default;
            ReadDevices(ref frame, fighter);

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

        private void ReadDevices(ref FighterInputFrame frame, FighterController fighter)
        {
            // 1. Gamepad (Switch Joy-Con, Pro Controller, Xbox, DualSense)
            if (_pad >= 0 && _pad < Gamepad.all.Count)
            {
                var pad = Gamepad.all[_pad];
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
                    frame.AbilityPressed |= rmbDown || mmbDown;

                    Vector2 mousePos = mouse.position.ReadValue();
                    ApplyMouseCursorAim(ref frame, fighter, mousePos, lmb || rmbDown || mmbDown);
                }
            }
        }
    }
}
