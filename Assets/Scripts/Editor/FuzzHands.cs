#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using RelicRumble.Tests;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// A keyboard, a mouse and two gamepads that press anything, and clicks anywhere on a menu. It borrows the unit tests' way of
    /// drawing menus without a screen. It has no tests of its own.
    /// </summary>
    internal abstract class FuzzHands : GameTest
    {
        private static readonly Key[] UsefulKeys =
        {
            Key.Enter, Key.Enter, Key.Space, Key.Escape, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.W, Key.A, Key.S, Key.D,
            Key.E, Key.Q, Key.J, Key.Tab, Key.F1, Key.RightShift, Key.Period
        };
        private static readonly List<InputDevice> Plugged = new();

        public static void PlugIn()
        {
            Unplug();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Plugged.Add(InputSystem.AddDevice<Keyboard>());
            Plugged.Add(InputSystem.AddDevice<Mouse>());
            Plugged.Add(InputSystem.AddDevice<Gamepad>());
            Plugged.Add(InputSystem.AddDevice<Gamepad>());
        }

        public static void Unplug()
        {
            foreach (var device in Plugged) InputSystem.RemoveDevice(device);
            Plugged.Clear();
        }

        /// <summary>Someone trips over a cable, or finds another gamepad.</summary>
        public static void Replug(FuzzInput fuzz)
        {
            int pad = Plugged.FindIndex(device => device is Gamepad);
            if (pad >= 0 && fuzz.Chance(.5f))
            {
                InputSystem.RemoveDevice(Plugged[pad]);
                Plugged.RemoveAt(pad);
            }
            else if (Plugged.Count < 7) Plugged.Add(InputSystem.AddDevice<Gamepad>());
        }

        public static void Mash(FuzzInput fuzz)
        {
            foreach (var device in Plugged)
            {
                if (fuzz.Chance(.5f)) continue;
                if (device is Keyboard keyboard)
                {
                    var keys = new Key[fuzz.Int(1, 3)];
                    for (int i = 0; i < keys.Length; i++) keys[i] = fuzz.Chance(.8f) ? fuzz.Pick(UsefulKeys) : AnyKey(keyboard, fuzz);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                }
                else if (device is Mouse mouse)
                {
                    var state = new MouseState { position = new Vector2(fuzz.Float(0, Screen.width), fuzz.Float(0, Screen.height)), scroll = new Vector2(0, fuzz.Int(-3, 3)) };
                    InputSystem.QueueStateEvent(mouse, state.WithButton(fuzz.Pick(new[] { MouseButton.Left, MouseButton.Right, MouseButton.Middle }), fuzz.Chance(.5f)));
                }
                else if (device is Gamepad pad)
                {
                    var state = new GamepadState { leftStick = fuzz.Direction() * fuzz.Float(0, 1), rightStick = fuzz.Direction() * fuzz.Float(0, 1), leftTrigger = fuzz.Float(0, 1), rightTrigger = fuzz.Float(0, 1) };
                    for (int i = fuzz.Int(3); i > 0; i--) state = state.WithButton((GamepadButton)fuzz.Int(14)); // The buttons come first, then the triggers.
                    InputSystem.QueueStateEvent(pad, state);
                }
            }
        }

        private static Key AnyKey(Keyboard keyboard, FuzzInput fuzz)
        {
            KeyControl key = fuzz.Pick(keyboard.allKeys);
            return key == null || key.keyCode == Key.None ? Key.Space : key.keyCode;
        }

        public static void LetGo()
        {
            foreach (var device in Plugged)
                if (device is Keyboard) InputSystem.QueueStateEvent(device, new KeyboardState());
                else if (device is Gamepad) InputSystem.QueueStateEvent(device, new GamepadState());
                else InputSystem.QueueStateEvent(device, new MouseState());
        }

        public static void Show(MonoBehaviour menu) => Draw(menu);
        public static void ClickAt(MonoBehaviour menu, float x, float y) => Click(menu, x, y);
    }

    /// <summary>The game's end of a phone's connection, without a network. It keeps the last thing the game said.</summary>
    internal sealed class FuzzSocket : WebSocket
    {
        public string Last = "";
        public int Heard;
        private WebSocketState _state = WebSocketState.Open;

        public override WebSocketCloseStatus? CloseStatus => null;
        public override string CloseStatusDescription => null;
        public override WebSocketState State => _state;
        public override string SubProtocol => null;
        public override void Abort() => _state = WebSocketState.Aborted;
        public override void Dispose() => _state = WebSocketState.Closed;

        public override Task CloseAsync(WebSocketCloseStatus status, string description, CancellationToken cancel)
        {
            _state = WebSocketState.Closed;
            return Task.CompletedTask;
        }

        public override Task CloseOutputAsync(WebSocketCloseStatus status, string description, CancellationToken cancel) => CloseAsync(status, description, cancel);

        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancel) =>
            Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true));

        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType type, bool end, CancellationToken cancel)
        {
            Last = Encoding.UTF8.GetString(buffer.Array, buffer.Offset, buffer.Count);
            Heard++;
            return Task.CompletedTask;
        }
    }
}
#endif
