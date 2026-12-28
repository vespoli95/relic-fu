using System.Collections;
using NUnit.Framework;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Input;
using RelicRumble.Platform;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>Real key, mouse and gamepad presses, as a fighter hears them.</summary>
    public class InputTests : DuelTest
    {
        /// <summary>Remembers everything that was pressed since the last Clear.</summary>
        private class Ears : IInputSource
        {
            private readonly IInputSource _source;
            public FighterInputFrame Heard;
            public Ears(IInputSource source) => _source = source;

            public FighterInputFrame PollInput(FighterController self)
            {
                var now = _source.PollInput(self);
                if (now.Move != Vector2.zero) Heard.Move = now.Move;
                if (now.Aim != Vector2.zero) Heard.Aim = now.Aim;
                Heard.HasCursorWorldPos |= now.HasCursorWorldPos;
                Heard.ThrowHeld |= now.ThrowHeld;
                Heard.ThrowPressed |= now.ThrowPressed;
                Heard.ThrowReleased |= now.ThrowReleased;
                Heard.DashPressed |= now.DashPressed;
                Heard.JumpPressed |= now.JumpPressed;
                Heard.AbilityPressed |= now.AbilityPressed;
                return default; // The fighter stays put.
            }
        }

        private Ears Listen(IInputSource source)
        {
            Fight(ClassId.Templar);
            var ears = new Ears(source);
            Playtest.Control(Hero, ears);
            return ears;
        }

        [UnityTest] public IEnumerator BothKeyboardLayoutsWork() => Play(Keyboards());
        private IEnumerator Keyboards()
        {
            var keyboard = Plug<Keyboard>();
            foreach (var (player, up, right, attack, jump, dash, ability) in new[] {
                (0, Key.W, Key.D, Key.J, Key.Space, Key.LeftShift, Key.E),
                (1, Key.UpArrow, Key.RightArrow, Key.RightShift, Key.Period, Key.RightCtrl, Key.Enter) })
            {
                var ears = Listen(new HumanInputSource(player));
                yield return Frames(2);
                yield return Press(keyboard, up, right);
                Assert.AreEqual(new Vector2(1, 1).normalized, ears.Heard.Move);
                ears.Heard = default;
                yield return Press(keyboard, player == 0 ? Key.S : Key.DownArrow, player == 0 ? Key.A : Key.LeftArrow);
                Assert.AreEqual(new Vector2(-1, -1).normalized, ears.Heard.Move);
                yield return Press(keyboard, attack);
                Assert.IsTrue(ears.Heard.ThrowPressed && ears.Heard.ThrowReleased, "attack");
                Assert.IsFalse(ears.Heard.JumpPressed || ears.Heard.DashPressed || ears.Heard.AbilityPressed);
                yield return Press(keyboard, jump);
                yield return Press(keyboard, dash);
                yield return Press(keyboard, ability);
                Assert.IsTrue(ears.Heard.JumpPressed, "jump");
                Assert.IsTrue(ears.Heard.DashPressed, "dash");
                Assert.IsTrue(ears.Heard.AbilityPressed, "ability");
            }
        }

        [UnityTest] public IEnumerator TheMouseAims() => Play(MouseAim());
        private IEnumerator MouseAim()
        {
            var mouse = Plug<Mouse>();
            var ears = Listen(new HumanInputSource(0));
            yield return Frames(2);
            Vector2 at = Camera.main.WorldToScreenPoint(Hero.transform.position + Vector3.right * 3);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return Frames(3);
            Assert.IsTrue(ears.Heard.ThrowPressed && ears.Heard.HasCursorWorldPos);
            Assert.Greater(ears.Heard.Aim.x, .9f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Right));
            yield return Frames(3);
            Assert.IsTrue(ears.Heard.AbilityPressed);
        }

        [UnityTest] public IEnumerator GamepadsPlayAndRumble() => Play(Pads());
        private IEnumerator Pads()
        {
            var pad = Plug<Gamepad>();
            int index = Gamepad.all.IndexOf(p => p == pad);
            var ears = Listen(new HumanInputSource(-1, index));
            yield return Frames(2);
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up, rightStick = Vector2.right });
            yield return Frames(2);
            Assert.Greater(ears.Heard.Move.y, .8f);
            Assert.Greater(ears.Heard.Aim.x, .8f);
            yield return Press(pad, GamepadButton.South);
            yield return Press(pad, GamepadButton.West);
            yield return Press(pad, GamepadButton.East);
            yield return Press(pad, GamepadButton.North);
            Assert.IsTrue(ears.Heard.ThrowPressed && ears.Heard.JumpPressed && ears.Heard.DashPressed && ears.Heard.AbilityPressed);

            bool Rumbling()
            {
                var motors = Get<object>(pad, "m_Rumble");
                return (bool)motors.GetType().GetProperty("isRumbling").GetValue(motors);
            }
            Time.captureDeltaTime = 0; // Rumble stops in real time.
            SwitchPlatformConfig.Instance.PulseRumble(99);
            Assert.IsFalse(Rumbling());
            SwitchPlatformConfig.Instance.PulseRumble(index, .2f, .4f, .05f);
            Assert.IsTrue(Rumbling());
            yield return Until(() => !Rumbling(), "the gamepad never stopped rumbling", 2);
        }
    }
}
