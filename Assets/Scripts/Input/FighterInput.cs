using System;
using RelicRumble.Combat;
using RelicRumble.Config;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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
            var binds = PersonalSettings.Current.controls;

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

                    frame.ThrowHeld |= ReadPad(pad, binds.padAttack, false);
                    frame.JumpPressed |= ReadPad(pad, binds.padJump, true);
                    frame.DashPressed |= ReadPad(pad, binds.padDash, true);
                    if (binds.padDash == "East")
                    {
                        if (!binds.UsesPad("LeftShoulder")) frame.DashPressed |= pad.leftShoulder.wasPressedThisFrame;
                        if (!binds.UsesPad("LeftTrigger")) frame.DashPressed |= pad.leftTrigger.wasPressedThisFrame;
                    }
                    frame.AbilityPressed |= ReadPad(pad, binds.padAbility, true);
                    if (binds.padAbility == "North")
                    {
                        if (!binds.UsesPad("RightShoulder")) frame.AbilityPressed |= pad.rightShoulder.wasPressedThisFrame;
                        if (!binds.UsesPad("RightTrigger")) frame.AbilityPressed |= pad.rightTrigger.wasPressedThisFrame;
                    }
                }
            }

            // 2. Keyboard + Mouse for PC play (P1 = remappable KB/Mouse + Mouse Aim, P2 = remappable KB2)
            var kb = Keyboard.current;
            var mouse = _playerIndex == 0 ? Mouse.current : null;
            if (_playerIndex == 0 && (kb != null || mouse != null))
            {
                Vector2 move = Vector2.zero;
                if (ReadK1(kb, mouse, binds.k1Up, false)) move.y += 1f;
                if (ReadK1(kb, mouse, binds.k1Down, false)) move.y -= 1f;
                if (ReadK1(kb, mouse, binds.k1Left, false)) move.x -= 1f;
                if (ReadK1(kb, mouse, binds.k1Right, false)) move.x += 1f;
                if (move.sqrMagnitude > 0.01f) frame.Move = move.normalized;

                frame.ThrowHeld |= ReadK1(kb, mouse, binds.k1Attack, false);
                if (binds.k1Attack == ControlBindings.MouseLeft && kb != null && !binds.UsesKeyboard("J"))
                    frame.ThrowHeld |= kb.jKey.isPressed;

                frame.JumpPressed |= ReadK1(kb, mouse, binds.k1Jump, true);

                frame.DashPressed |= ReadK1(kb, mouse, binds.k1Dash, true);
                if (binds.k1Dash == "LeftShift" && kb != null && !binds.UsesKeyboard("L"))
                    frame.DashPressed |= kb.lKey.wasPressedThisFrame;

                frame.AbilityPressed |= ReadK1(kb, mouse, binds.k1Ability, true);
                if (binds.k1Ability == "E")
                {
                    if (mouse != null && !binds.UsesKeyboard(ControlBindings.MouseRight)) frame.AbilityPressed |= mouse.rightButton.wasPressedThisFrame;
                    if (mouse != null && !binds.UsesKeyboard(ControlBindings.MouseMiddle)) frame.AbilityPressed |= mouse.middleButton.wasPressedThisFrame;
                    if (kb != null && !binds.UsesKeyboard("Q")) frame.AbilityPressed |= kb.qKey.wasPressedThisFrame;
                    if (kb != null && !binds.UsesKeyboard("U")) frame.AbilityPressed |= kb.uKey.wasPressedThisFrame;
                    if (kb != null && !binds.UsesKeyboard("K")) frame.AbilityPressed |= kb.kKey.wasPressedThisFrame;
                }

                if (mouse != null)
                {
                    bool mouseBtn = mouse.leftButton.isPressed || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
                    ApplyMouseCursorAim(ref frame, fighter, mouse.position.ReadValue(), mouseBtn);
                }
            }
            else if (_playerIndex == 1 && kb != null)
            {
                Vector2 move = Vector2.zero;
                if (ReadKey(kb, binds.k2Up, false)) move.y += 1f;
                if (ReadKey(kb, binds.k2Down, false)) move.y -= 1f;
                if (ReadKey(kb, binds.k2Left, false)) move.x -= 1f;
                if (ReadKey(kb, binds.k2Right, false)) move.x += 1f;
                if (move.sqrMagnitude > 0.01f) frame.Move = move.normalized;

                frame.ThrowHeld |= ReadKey(kb, binds.k2Attack, false);
                if (binds.k2Attack == "RightShift")
                {
                    if (!binds.UsesKeyboard("Numpad1")) frame.ThrowHeld |= kb.numpad1Key.isPressed;
                    if (!binds.UsesKeyboard("Slash")) frame.ThrowHeld |= kb.slashKey.isPressed;
                }
                frame.JumpPressed |= ReadKey(kb, binds.k2Jump, true);
                if (binds.k2Jump == "Period" && !binds.UsesKeyboard("Numpad2")) frame.JumpPressed |= kb.numpad2Key.wasPressedThisFrame;
                frame.DashPressed |= ReadKey(kb, binds.k2Dash, true);
                if (binds.k2Dash == "RightCtrl" && !binds.UsesKeyboard("Numpad3")) frame.DashPressed |= kb.numpad3Key.wasPressedThisFrame;
                frame.AbilityPressed |= ReadKey(kb, binds.k2Ability, true);
                if (binds.k2Ability == "Enter" && !binds.UsesKeyboard("Numpad0")) frame.AbilityPressed |= kb.numpad0Key.wasPressedThisFrame;
            }
        }

        private static bool ReadPad(Gamepad pad, string code, bool pressed)
        {
            if (!Enum.TryParse(code, out GamepadButton button)) return false;
            var control = pad[button];
            return pressed ? control.wasPressedThisFrame : control.isPressed;
        }

        private static bool ReadKey(Keyboard kb, string code, bool pressed)
        {
            if (kb == null || !Enum.TryParse(code, out Key key) || key == Key.None) return false;
            var control = kb[key];
            return control != null && (pressed ? control.wasPressedThisFrame : control.isPressed);
        }

        private static bool ReadK1(Keyboard kb, Mouse mouse, string code, bool pressed)
        {
            if (mouse != null)
            {
                if (code == ControlBindings.MouseLeft) return pressed ? mouse.leftButton.wasPressedThisFrame : mouse.leftButton.isPressed;
                if (code == ControlBindings.MouseRight) return pressed ? mouse.rightButton.wasPressedThisFrame : mouse.rightButton.isPressed;
                if (code == ControlBindings.MouseMiddle) return pressed ? mouse.middleButton.wasPressedThisFrame : mouse.middleButton.isPressed;
            }
            return ReadKey(kb, code, pressed);
        }
    }
}
