using System;
using System.Collections.Generic;
using RelicRumble.Core;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RelicRumble.Config
{
    public enum BindDevice { Gamepad, Keyboard1, Keyboard2 }

    public enum BindAction
    {
        MoveUp, MoveDown, MoveLeft, MoveRight,
        Attack, Jump, Dash, Ability
    }

    /// <summary>
    /// Personal button and key bindings for Gamepad, Keyboard 1 and Keyboard 2.
    /// Saved inside settings.json and validated on load so clashes or damaged entries never leave broken controls.
    /// </summary>
    [Serializable]
    public class ControlBindings
    {
        public const string MouseLeft = "MouseLeft", MouseRight = "MouseRight", MouseMiddle = "MouseMiddle";

        public static readonly GamepadButton[] PadButtons =
        {
            GamepadButton.South, GamepadButton.West, GamepadButton.East, GamepadButton.North,
            GamepadButton.LeftShoulder, GamepadButton.RightShoulder,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger,
            GamepadButton.LeftStick, GamepadButton.RightStick
        };

        public static readonly BindAction[] KeyboardActions =
        {
            BindAction.MoveUp, BindAction.MoveDown, BindAction.MoveLeft, BindAction.MoveRight,
            BindAction.Attack, BindAction.Jump, BindAction.Dash, BindAction.Ability
        };

        public static readonly BindAction[] GamepadActions =
        {
            BindAction.Attack, BindAction.Jump, BindAction.Dash, BindAction.Ability
        };

        private static readonly HashSet<Key> ReservedKeys = new()
        {
            Key.None, Key.Escape, Key.F1, Key.F11, Key.Tab,
            Key.LeftMeta, Key.RightMeta, Key.PrintScreen, Key.Pause,
            Key.CapsLock, Key.NumLock, Key.ScrollLock, Key.ContextMenu, Key.IMESelected
        };

        private static readonly Dictionary<string, string> ShortNames = new()
        {
            [MouseLeft] = "LMB", [MouseRight] = "RMB", [MouseMiddle] = "MMB",
            ["Space"] = "Space", ["LeftShift"] = "Shift", ["RightShift"] = "Right Shift",
            ["LeftCtrl"] = "Left Ctrl", ["RightCtrl"] = "Right Ctrl",
            ["LeftAlt"] = "Left Alt", ["RightAlt"] = "Right Alt",
            ["Enter"] = "Enter", ["NumpadEnter"] = "Enter",
            ["UpArrow"] = "Up", ["DownArrow"] = "Down", ["LeftArrow"] = "Left", ["RightArrow"] = "Right",
            ["Period"] = "Period",
            ["South"] = Words.Raw("A"), ["West"] = Words.Raw("X"), ["East"] = Words.Raw("B"), ["North"] = Words.Raw("Y"),
            ["LeftShoulder"] = Words.Raw("LB"), ["RightShoulder"] = Words.Raw("RB"),
            ["LeftTrigger"] = Words.Raw("LT"), ["RightTrigger"] = Words.Raw("RT"),
            ["LeftStick"] = Words.Raw("L3"), ["RightStick"] = Words.Raw("R3")
        };

        private static readonly Dictionary<string, string> FullNames = new()
        {
            [MouseLeft] = "Left click", [MouseRight] = "Right click", [MouseMiddle] = "Middle click",
            ["LeftShift"] = "Left Shift", ["RightShift"] = "Right Shift",
            ["South"] = "Bottom button", ["West"] = "Left button", ["East"] = "Right button", ["North"] = "Top button"
        };

        public string k1Up = "W", k1Down = "S", k1Left = "A", k1Right = "D";
        public string k1Attack = MouseLeft, k1Jump = "Space", k1Dash = "LeftShift", k1Ability = "E";

        public string k2Up = "UpArrow", k2Down = "DownArrow", k2Left = "LeftArrow", k2Right = "RightArrow";
        public string k2Attack = "RightShift", k2Jump = "Period", k2Dash = "RightCtrl", k2Ability = "Enter";

        public string padAttack = "South", padJump = "West", padDash = "East", padAbility = "North";

        public static BindAction[] ActionsFor(BindDevice device) =>
            device == BindDevice.Gamepad ? GamepadActions : KeyboardActions;

        public static bool IsReservedKey(Key key) => ReservedKeys.Contains(key);

        public static bool IsValid(BindDevice device, string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            if (device == BindDevice.Gamepad)
                return Enum.TryParse(code, out GamepadButton pad) && Array.IndexOf(PadButtons, pad) >= 0;
            if (device == BindDevice.Keyboard1 && (code == MouseLeft || code == MouseRight || code == MouseMiddle))
                return true;
            return Enum.TryParse(code, out Key key) && !IsReservedKey(key);
        }

        public string Get(BindDevice device, BindAction action) => (device, action) switch
        {
            (BindDevice.Keyboard1, BindAction.MoveUp) => k1Up,
            (BindDevice.Keyboard1, BindAction.MoveDown) => k1Down,
            (BindDevice.Keyboard1, BindAction.MoveLeft) => k1Left,
            (BindDevice.Keyboard1, BindAction.MoveRight) => k1Right,
            (BindDevice.Keyboard1, BindAction.Attack) => k1Attack,
            (BindDevice.Keyboard1, BindAction.Jump) => k1Jump,
            (BindDevice.Keyboard1, BindAction.Dash) => k1Dash,
            (BindDevice.Keyboard1, BindAction.Ability) => k1Ability,
            (BindDevice.Keyboard2, BindAction.MoveUp) => k2Up,
            (BindDevice.Keyboard2, BindAction.MoveDown) => k2Down,
            (BindDevice.Keyboard2, BindAction.MoveLeft) => k2Left,
            (BindDevice.Keyboard2, BindAction.MoveRight) => k2Right,
            (BindDevice.Keyboard2, BindAction.Attack) => k2Attack,
            (BindDevice.Keyboard2, BindAction.Jump) => k2Jump,
            (BindDevice.Keyboard2, BindAction.Dash) => k2Dash,
            (BindDevice.Keyboard2, BindAction.Ability) => k2Ability,
            (BindDevice.Gamepad, BindAction.Attack) => padAttack,
            (BindDevice.Gamepad, BindAction.Jump) => padJump,
            (BindDevice.Gamepad, BindAction.Dash) => padDash,
            (BindDevice.Gamepad, BindAction.Ability) => padAbility,
            _ => ""
        };

        private void SetRaw(BindDevice device, BindAction action, string code)
        {
            switch (device, action)
            {
                case (BindDevice.Keyboard1, BindAction.MoveUp): k1Up = code; break;
                case (BindDevice.Keyboard1, BindAction.MoveDown): k1Down = code; break;
                case (BindDevice.Keyboard1, BindAction.MoveLeft): k1Left = code; break;
                case (BindDevice.Keyboard1, BindAction.MoveRight): k1Right = code; break;
                case (BindDevice.Keyboard1, BindAction.Attack): k1Attack = code; break;
                case (BindDevice.Keyboard1, BindAction.Jump): k1Jump = code; break;
                case (BindDevice.Keyboard1, BindAction.Dash): k1Dash = code; break;
                case (BindDevice.Keyboard1, BindAction.Ability): k1Ability = code; break;
                case (BindDevice.Keyboard2, BindAction.MoveUp): k2Up = code; break;
                case (BindDevice.Keyboard2, BindAction.MoveDown): k2Down = code; break;
                case (BindDevice.Keyboard2, BindAction.MoveLeft): k2Left = code; break;
                case (BindDevice.Keyboard2, BindAction.MoveRight): k2Right = code; break;
                case (BindDevice.Keyboard2, BindAction.Attack): k2Attack = code; break;
                case (BindDevice.Keyboard2, BindAction.Jump): k2Jump = code; break;
                case (BindDevice.Keyboard2, BindAction.Dash): k2Dash = code; break;
                case (BindDevice.Keyboard2, BindAction.Ability): k2Ability = code; break;
                case (BindDevice.Gamepad, BindAction.Attack): padAttack = code; break;
                case (BindDevice.Gamepad, BindAction.Jump): padJump = code; break;
                case (BindDevice.Gamepad, BindAction.Dash): padDash = code; break;
                case (BindDevice.Gamepad, BindAction.Ability): padAbility = code; break;
            }
        }

        /// <summary>Changes one binding if the input is allowed and not already used by another action on the same device.</summary>
        public bool TrySet(BindDevice device, BindAction action, string code)
        {
            if (Array.IndexOf(ActionsFor(device), action) < 0 || !IsValid(device, code)) return false;
            if (Get(device, action) == code) return true;
            if (HasClash(device, action, code)) return false;
            SetRaw(device, action, code);
            return true;
        }

        private bool HasClash(BindDevice device, BindAction target, string code)
        {
            if (device == BindDevice.Gamepad)
            {
                foreach (var a in GamepadActions)
                    if (a != target && Get(BindDevice.Gamepad, a) == code) return true;
                return false;
            }
            // Keyboard 1 and Keyboard 2 share one keyboard, so neither may take the other's keys.
            foreach (var d in new[] { BindDevice.Keyboard1, BindDevice.Keyboard2 })
                foreach (var a in KeyboardActions)
                    if ((d != device || a != target) && Get(d, a) == code) return true;
            return false;
        }

        public bool UsesKeyboard(string code)
        {
            foreach (var d in new[] { BindDevice.Keyboard1, BindDevice.Keyboard2 })
                foreach (var a in KeyboardActions)
                    if (Get(d, a) == code) return true;
            return false;
        }

        public bool UsesPad(string code)
        {
            foreach (var a in GamepadActions)
                if (Get(BindDevice.Gamepad, a) == code) return true;
            return false;
        }

        public void Sanitize()
        {
            var fresh = new ControlBindings();
            SanitizeGroup(fresh, new[] { BindDevice.Gamepad });
            SanitizeGroup(fresh, new[] { BindDevice.Keyboard1, BindDevice.Keyboard2 });
        }

        private void SanitizeGroup(ControlBindings fresh, BindDevice[] devices)
        {
            var seen = new HashSet<string>();
            bool broken = false;
            foreach (var d in devices)
                foreach (var a in ActionsFor(d))
                {
                    string code = Get(d, a);
                    if (!IsValid(d, code) || !seen.Add(code)) { broken = true; break; }
                }
            if (!broken) return;
            foreach (var d in devices)
                foreach (var a in ActionsFor(d))
                    SetRaw(d, a, fresh.Get(d, a));
        }

        // ---- Labels shown in menus and HUD ----

        public static string ShortLabel(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            if (ShortNames.TryGetValue(code, out string known)) return known;
            if (code.StartsWith("Digit") && code.Length == 6) return Words.Raw(code.Substring(5));
            if (code.StartsWith("Numpad") && code.Length > 6) return Words.Raw("Num " + code.Substring(6));
            return Words.Raw(code);
        }

        public static string ButtonLabel(string code) =>
            !string.IsNullOrEmpty(code) && FullNames.TryGetValue(code, out string full) ? full : ShortLabel(code);

        public string ActionCap(BindDevice device, BindAction action)
        {
            string code = Get(device, action);
            if (device == BindDevice.Keyboard1 && action == BindAction.Ability && code == "E" && !UsesKeyboard(MouseRight))
                return "RMB / E";
            return ShortLabel(code);
        }

        /// <summary>Compact uppercase cap for the match action dock.</summary>
        public string DockCap(BindDevice device, BindAction action)
        {
            string code = Get(device, action);
            if (device == BindDevice.Keyboard1 && action == BindAction.Jump && code == "Space") return "SPACE";
            if (device == BindDevice.Keyboard1 && action == BindAction.Dash && code == "LeftShift") return "SHIFT";
            return Words.Upper(ActionCap(device, action));
        }

        /// <summary>Action title for the match dock, preserving compact localized defaults when unbound.</summary>
        public string DockTitle(BindDevice device, BindAction action, string label)
        {
            if (device == BindDevice.Keyboard1)
            {
                if (action == BindAction.Attack && k1Attack == MouseLeft) return Words.Pack("[LMB] {0}", label);
                if (action == BindAction.Ability && k1Ability == "E" && !UsesKeyboard(MouseRight)) return Words.Pack("[RMB / E] {0}", label);
            }
            return Words.Pack("[{0}] {1}", DockCap(device, action), label);
        }

        /// <summary>Short movement summary for Keyboard 1 (e.g. "WASD", or the 4 bound keys if remapped).</summary>
        public string MoveCap()
        {
            if (k1Up == "W" && k1Left == "A" && k1Down == "S" && k1Right == "D") return "WASD";
            if (k1Up.Length == 1 && k1Left.Length == 1 && k1Down.Length == 1 && k1Right.Length == 1)
                return Words.Raw(k1Up + k1Left + k1Down + k1Right);
            return Words.Raw($"{Words.Show(ShortLabel(k1Up))}/{Words.Show(ShortLabel(k1Left))}/{Words.Show(ShortLabel(k1Down))}/{Words.Show(ShortLabel(k1Right))}");
        }

        /// <summary>Action label shown in the tutorial keycap box.</summary>
        public string TutorialCap(BindDevice device, BindAction action)
        {
            string code = Get(device, action);
            if (device == BindDevice.Gamepad) return ShortLabel(code);
            if (action == BindAction.Attack && code == MouseLeft) return "Left click";
            if (action == BindAction.Ability && code == "E" && !UsesKeyboard(MouseRight)) return "Right click or E";
            return ShortLabel(code);
        }

        public static string ActionName(BindAction action) => action switch
        {
            BindAction.MoveUp => "Move up",
            BindAction.MoveDown => "Move down",
            BindAction.MoveLeft => "Move left",
            BindAction.MoveRight => "Move right",
            BindAction.Attack => "Attack",
            BindAction.Jump => "Jump",
            BindAction.Dash => "Dash",
            BindAction.Ability => "Ability",
            _ => ""
        };
    }
}
