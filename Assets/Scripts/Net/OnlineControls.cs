using System.IO;
using RelicRumble.AI;
using RelicRumble.Combat;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>
    /// A guest's controls. Presses travel as running counts, so a lost message can't lose a press.
    /// </summary>
    internal struct ControlsFrame
    {
        public byte Round, Press, Release, Dash, Jump, Ability;
        public bool Held, HasCursor;
        public Vector2 Move, Aim;
        public Vector3 Cursor;

        /// <summary>Adds what the player did this frame. Move, aim and cursor keep their latest values.</summary>
        public void Add(FighterInputFrame input)
        {
            Move = input.Move;
            Aim = input.Aim;
            Held = input.ThrowHeld;
            HasCursor = input.HasCursorWorldPos;
            Cursor = input.CursorWorldPos;
            if (input.ThrowPressed) Press++;
            if (input.ThrowReleased) Release++;
            if (input.DashPressed) Dash++;
            if (input.JumpPressed) Jump++;
            if (input.AbilityPressed) Ability++;
        }

        public byte[] Write()
        {
            var stream = new MemoryStream(24);
            var to = new BinaryWriter(stream);
            to.Write((byte)OnlinePacket.Controls);
            to.Write(Round); to.Write(Press); to.Write(Release); to.Write(Dash); to.Write(Jump); to.Write(Ability);
            to.Write((byte)((Held ? 1 : 0) | (HasCursor ? 2 : 0)));
            to.Meters(Move.x); to.Meters(Move.y); to.Meters(Aim.x); to.Meters(Aim.y);
            to.Meters(Cursor.x); to.Meters(Cursor.z);
            return stream.ToArray();
        }

        public static bool TryRead(byte[] bytes, out ControlsFrame frame)
        {
            frame = default;
            if (bytes.Length != 20) return false;
            using var from = new BinaryReader(new MemoryStream(bytes));
            from.ReadByte();
            frame.Round = from.ReadByte(); frame.Press = from.ReadByte(); frame.Release = from.ReadByte();
            frame.Dash = from.ReadByte(); frame.Jump = from.ReadByte(); frame.Ability = from.ReadByte();
            byte flags = from.ReadByte();
            frame.Held = (flags & 1) != 0;
            frame.HasCursor = (flags & 2) != 0;
            frame.Move = Vector2.ClampMagnitude(new Vector2(from.Meters(), from.Meters()), 1);
            frame.Aim = Vector2.ClampMagnitude(new Vector2(from.Meters(), from.Meters()), 1);
            frame.Cursor = new Vector3(from.Meters(), 0, from.Meters());
            return true;
        }
    }

    /// <summary>Plays a guest's controls in the host's game. A bot takes over while they are gone.</summary>
    internal sealed class OnlineInput : IInputSource
    {
        private readonly OnlineSeat _seat;
        private readonly BotInputSource _bot = new();
        private ControlsFrame _last;
        private FighterInputFrame _frame;
        private bool _started;
        private float _heardAt;

        public OnlineInput(OnlineSeat seat) => _seat = seat;

        public void Apply(ControlsFrame controls)
        {
            if (_started)
            {
                _frame.ThrowPressed |= controls.Press != _last.Press;
                _frame.ThrowReleased |= controls.Release != _last.Release;
                _frame.DashPressed |= controls.Dash != _last.Dash;
                _frame.JumpPressed |= controls.Jump != _last.Jump;
                _frame.AbilityPressed |= controls.Ability != _last.Ability;
            }
            _started = true;
            _last = controls;
            _frame.Move = controls.Move;
            _frame.Aim = controls.Aim;
            _frame.ThrowHeld = controls.Held;
            _frame.HasCursorWorldPos = controls.HasCursor;
            _frame.CursorWorldPos = controls.Cursor;
            _heardAt = Time.realtimeSinceStartup;
        }

        /// <summary>Forgets held buttons, for a new round or a guest who has just come back.</summary>
        public void Reset()
        {
            _started = false;
            _frame = default;
        }

        public FighterInputFrame PollInput(FighterController fighter)
        {
            if (!_seat.Connected) return _bot.PollInput(fighter);
            // Stop walking if the connection goes quiet.
            if (Time.realtimeSinceStartup - _heardAt > .6f) { Reset(); return default; }
            var now = _frame;
            // A tap can start and end between two messages.
            now.ThrowHeld |= now.ThrowPressed;
            _frame.ThrowPressed = _frame.ThrowReleased = _frame.DashPressed = _frame.JumpPressed = _frame.AbilityPressed = false;
            return now;
        }
    }
}
