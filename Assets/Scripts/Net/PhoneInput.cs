using RelicRumble.AI;
using RelicRumble.Combat;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.Net
{
    // Fields mirror web/src/net/protocol.ts. JsonUtility populates them from JSON.
#pragma warning disable CS0649
    [System.Serializable]
    internal class PhonePacket
    {
        public string type, clientId, name, action;
        public int seq, classId, delta;
        public float moveX, moveZ, aimX, aimZ;
        public bool attackHeld, attackPressed, attackReleased, jumpPressed, dashPressed, abilityPressed;
        public double t;
    }
#pragma warning restore CS0649

    public sealed class PhoneInput : IInputSource
    {
        internal ControllerServer.Client Client;
        internal string Id;
        public bool Ready;
        public bool Connected => Client != null;
        internal float DisconnectedAt;
        private FighterInputFrame _frame;
        private Vector2? _actionAim;
        private int _lastSeq = -1;
        private float _lastInput;
        private readonly BotInputSource _backup = new();

        public void Kick()
        {
            Client?.Send("{\"type\":\"kicked\",\"reason\":\"Removed by host\"}", true);
            Client = null;
        }

        public void Haptic(string action) => Client?.Send("{\"type\":\"haptic\",\"event\":\"" + action + "\"}");

        public void Reset()
        {
            _lastSeq = -1;
            _frame = default;
            _actionAim = null;
        }

        internal void Apply(PhonePacket p)
        {
            int delta = (p.seq - _lastSeq + 100000) % 100000;
            if (p.seq < 0 || p.seq >= 100000 || (_lastSeq != -1 && (delta == 0 || delta >= 50000))) return;
            _lastSeq = p.seq;
            _lastInput = Time.unscaledTime;
            float Axis(float value) => float.IsNaN(value) ? 0 : Mathf.Clamp(value, -1, 1);
            // Browser Z runs down the screen. The Unity camera faces positive Z.
            _frame.Move = Vector2.ClampMagnitude(new Vector2(Axis(p.moveX), -Axis(p.moveZ)), 1);
            _frame.Aim = new Vector2(Axis(p.aimX), -Axis(p.aimZ));
            if (p.attackPressed || p.attackReleased || p.abilityPressed) _actionAim = _frame.Aim;
            _frame.ThrowPressed |= p.attackPressed || (p.attackHeld && !_frame.ThrowHeld);
            _frame.ThrowReleased |= p.attackReleased || (!p.attackHeld && _frame.ThrowHeld);
            _frame.ThrowHeld = p.attackHeld;
            _frame.AbilityPressed |= p.abilityPressed;
            _frame.JumpPressed |= p.jumpPressed;
            _frame.DashPressed |= p.dashPressed;
        }

        public FighterInputFrame PollInput(FighterController fighter)
        {
            if (!Connected) return _backup.PollInput(fighter);
            if (Time.unscaledTime - _lastInput > .45f) { Reset(); return default; }
            var result = _frame;
            result.Aim = _actionAim ?? _frame.Aim;
            _actionAim = null;
            _frame.ThrowPressed = _frame.ThrowReleased = _frame.DashPressed = _frame.JumpPressed = _frame.AbilityPressed = false;
            return result;
        }
    }
}
