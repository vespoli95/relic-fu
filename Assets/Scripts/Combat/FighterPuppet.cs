using RelicRumble.Arena;
using RelicRumble.Config;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.Combat
{
    // Online: the host describes its fighters, and a guest's copies follow without any rules of their own.
    public partial class FighterController
    {
        private static readonly string[] Poses =
            { "Idle", "Run", "Attack1", "Attack-1", "Cast", "Draw", "Dash", "Swim", "Float", "Ambush", "Jump0", "Jump1", "Jump2" };

        private bool _puppet;
        private string _pose = "Idle";
        private float _poseProgress;

        private void Pose(string pose, float progress, float dt)
        {
            _pose = pose;
            _poseProgress = progress;
            _rig.Motion.Pose(pose, progress, dt);
        }

        internal FighterFrame Capture()
        {
            var flags = (IsAlive ? FighterFlags.Alive : 0) | (IsStealthed ? FighterFlags.Stealth : 0) | (HasAegisWard ? FighterFlags.Ward : 0) |
                (IsDashing ? FighterFlags.Dashing : 0) | (IsAirborne ? FighterFlags.Airborne : 0) | (_isDrawingBow ? FighterFlags.Drawing : 0) |
                (_primaryCooldownTimer <= .1f ? FighterFlags.Nocked : 0) | (IsBot ? FighterFlags.Bot : 0);
            return new FighterFrame {
                Slot = SlotIndex, Health = CurrentHealth, Relic = (int)ActiveRelic, Flags = flags,
                Position = transform.position, Ground = _groundY, Yaw = transform.eulerAngles.y,
                Pose = _fell ? Poses.Length : Mathf.Max(0, System.Array.IndexOf(Poses, _pose)), Progress = _poseProgress,
                Primary = PrimaryCooldownNormalized, Ability = AbilityCooldownNormalized, Dash = DashCooldownNormalized,
                Charge = ChargeNormalized, ActiveSeconds = AbilityActiveSecondsRemaining
            };
        }

        internal void BecomePuppet()
        {
            _puppet = true;
            _cc.enabled = false;
        }

        /// <summary>Shows the moment t of the way from one frame to the next.</summary>
        internal void Follow(FighterFrame from, FighterFrame to, float t, float dt)
        {
            // Portals and Soul Blink jump. Everything else glides.
            bool jumped = (to.Position - from.Position).sqrMagnitude > 9;
            transform.position = jumped ? from.Position : Vector3.Lerp(from.Position, to.Position, t);
            transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(from.Yaw, to.Yaw, t), 0);
            _facing = transform.forward;
            _posY = transform.position.y;
            _groundY = jumped ? from.Ground : Mathf.Lerp(from.Ground, to.Ground, t);

            bool hurt = from.Health < CurrentHealth;
            CurrentHealth = Mathf.Min(from.Health, MaxHealth);
            ShowRelic((RelicKind)Mathf.Min(from.Relic, (int)RelicKind.Angel));
            _abilityCooldownTimer = from.Ability * Tuning.abilityCooldown;
            _dashCooldownTimer = from.Dash * ConfigManager.Current.movement.dashRecoveryDelay;
            _primaryCooldownTimer = from.Has(FighterFlags.Nocked) ? 0 : Mathf.Max(.11f, from.Primary * _lastPrimaryCooldownMax);
            _dashTimer = from.Has(FighterFlags.Dashing) ? .05f : 0;
            _isAirborne = from.Has(FighterFlags.Airborne);
            _isDrawingBow = from.Has(FighterFlags.Drawing);
            _bowChargeTime = from.Charge * ConfigManager.Current.combat.arrowMaxChargeTime;

            bool hidden = IsStealthed, ward = from.Has(FighterFlags.Ward);
            float active = Mathf.Max(.01f, from.ActiveSeconds);
            _aegisTimer = ward ? active : 0;
            _shieldCharges = 0;
            _stealthTimer = from.Has(FighterFlags.Stealth) ? active : 0;
            _hasteTimer = !ward && !IsStealthed ? from.ActiveSeconds : 0;
            if (hidden != IsStealthed) SetStealthVisual(IsStealthed);

            if (IsAlive && !from.Has(FighterFlags.Alive))
            {
                IsAlive = false;
                if (from.Pose == Poses.Length) StartCoroutine(FallAway(ArenaBuilder.Instance.Fall));
                else HideBody();
            }
            if (!IsAlive) return;
            if (hurt) TriggerHitFlash();
            else if (_hitFlashTimer > 0f && (_hitFlashTimer -= Time.unscaledDeltaTime) <= 0f) RestoreMaterialColors();

            float progress = from.Progress;
            if (from.Pose == to.Pose)
            {
                float step = to.Progress - from.Progress;
                if (step < -.5f) step += 1; // A run cycle that came around.
                if (step > 0) progress = Mathf.Repeat(from.Progress + step * t, 1.0001f);
            }
            ShowBody(Poses[Mathf.Min(from.Pose, Poses.Length - 1)], progress, dt);
        }

        /// <summary>Points this player's own reticle, which only they can see.</summary>
        internal void ShowReticle(bool visible, Vector3 at)
        {
            HasCursorTarget = visible;
            CursorTargetWorldPos = at;
            if (_mouseReticle == null) return;
            _mouseReticle.SetActive(visible && IsAlive);
            _mouseReticle.transform.position = new Vector3(at.x, .02f, at.z);
        }
    }
}
