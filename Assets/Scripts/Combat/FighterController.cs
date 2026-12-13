using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Combat
{
    /// <summary>
    /// Controls a player or AI bot fighter:
    /// movement with procedural walk bob, dash with i-frames, chargeable boomerang throw/recall,
    /// melee slash/deflect + crate smashing, class signature ability, round-only Relic Blessings,
    /// Team Mode ally checks, and 1-hit KO elimination.
    /// </summary>
    public class FighterController : MonoBehaviour
    {
        public int SlotIndex { get; private set; }
        public int TeamIndex { get; private set; } = -1; // -1 = Free-For-All, 0 = Gold Team, 1 = Azure Team
        public string DisplayName { get; private set; }
        public bool IsBot { get; private set; }
        public ClassDefinition ClassDef { get; private set; }
        public ClassTuning Tuning => ConfigManager.Current.GetClassTuning(ClassDef.Id);
        public RelicBoomerang Boomerang { get; private set; }
        public Transform WeaponHoldAnchor { get; private set; }
        public RelicBlessingType ActiveBlessing { get; private set; } = RelicBlessingType.None;

        public bool IsAlive { get; private set; } = true;
        public bool IsDashing => _dashTimer > 0f;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsStealthed => _stealthTimer > 0f;
        public bool HasAegisWard => _aegisTimer > 0f || _shieldCharges > 0;
        public bool HasBoomerang => Boomerang != null && Boomerang.State == BoomerangState.Held;

        public float DashCooldownNormalized => Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.01f, EffectiveDashCooldown()));
        public float AbilityCooldownNormalized => Mathf.Clamp01(_abilityCooldownTimer / Mathf.Max(0.01f, Tuning.abilityCooldown));
        public float ChargeNormalized => _isCharging ? Mathf.Clamp01(_chargeTime / Mathf.Max(0.05f, ConfigManager.Current.boomerang.maxChargeTime)) : 0f;
        public Vector3 FacingDirection => _facing;

        private IInputSource _input;
        private CharacterController _cc;
        private ClassAbilityRunner _abilityRunner;
        private Vector3 _velocity;
        private Vector3 _facing = Vector3.forward;

        private bool _isCharging;
        private float _chargeTime;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _invulnTimer;
        private Vector3 _dashDir;

        private float _meleeCooldownTimer;
        private float _deflectWindowTimer;
        private float _abilityCooldownTimer;
        private float _walkAnimPhase;
        private float _slashAnimTimer;

        // Class buff / debuff timers
        private float _aegisTimer;
        private int _shieldCharges;
        private float _stealthTimer;
        private bool _shadowStrikeEmpowered;
        private float _slowTimer;
        private float _slowFactor = 1f;

        // Visual refs
        private GameObject _visualRoot;
        private GameObject _aimLine;
        private GameObject _chargeRing;
        private GameObject _aegisVisual;
        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private readonly List<Material> _instanceMaterials = new List<Material>();
        private readonly List<RelicBoomerang> _splitClones = new List<RelicBoomerang>();

        public void Initialize(int slotIndex, string displayName, ClassDefinition classDef, IInputSource inputSource, bool isBot, Vector3 spawnPos, int teamIndex = -1)
        {
            SlotIndex = slotIndex;
            TeamIndex = teamIndex;
            DisplayName = displayName;
            ClassDef = classDef;
            _input = inputSource;
            IsBot = isBot;

            gameObject.layer = 2; // IgnoreRaycast so arena obstacles stay cleanly on layer 0
            transform.position = new Vector3(spawnPos.x, 0f, spawnPos.z);

            _cc = gameObject.AddComponent<CharacterController>();
            _cc.radius = 0.52f;
            _cc.height = 1.6f;
            _cc.center = new Vector3(0f, 0.8f, 0f);
            _cc.slopeLimit = 45f;
            _cc.stepOffset = 0.25f;

            WeaponHoldAnchor = new GameObject("WeaponAnchor").transform;
            WeaponHoldAnchor.SetParent(transform, false);
            WeaponHoldAnchor.localPosition = new Vector3(0.62f, 0.88f, 0.42f);

            BuildFighterVisuals();

            var boomerangObj = new GameObject($"Boomerang_P{slotIndex + 1}");
            Boomerang = boomerangObj.AddComponent<RelicBoomerang>();
            Boomerang.Initialize(this, classDef);

            _abilityRunner = gameObject.AddComponent<ClassAbilityRunner>();
            _abilityRunner.Initialize(this);

            _shieldCharges = Mathf.Max(0, Tuning.startingShieldCharges);
            ActiveBlessing = RelicBlessingType.None;
            IsAlive = true;
        }

        public bool IsProtectedAlly(FighterController other)
        {
            if (other == null || other == this) return false;
            if (!ConfigManager.Current.match.teamMode) return false;
            if (ConfigManager.Current.match.friendlyFire) return false;
            return TeamIndex >= 0 && TeamIndex == other.TeamIndex;
        }

        private float EffectiveDashCooldown()
        {
            float cd = ConfigManager.Current.movement.dashCooldown;
            if (ActiveBlessing == RelicBlessingType.HasteRune) cd *= 0.5f;
            return cd;
        }

        private void BuildFighterVisuals()
        {
            _visualRoot = ClassVisualBuilder.BuildCharacterMesh(transform, ClassDef, _bodyRenderers, _instanceMaterials);

            // Team ring tint in Team Mode
            if (TeamIndex >= 0)
            {
                Color teamCol = TeamIndex == 0 ? new Color(1f, 0.78f, 0.2f) : new Color(0.25f, 0.72f, 1f);
                VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cylinder, _visualRoot.transform, "TeamBannerRing",
                    new Vector3(0f, 0.06f, 0f), new Vector3(1.42f, 0.025f, 1.42f),
                    VisualFactory.CreateLitMaterial(teamCol, 0.2f, 0.7f, teamCol * 0.7f));
            }

            _aimLine = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, transform, "AimLine", new Vector3(0f, 0.12f, 1.5f), new Vector3(0.14f, 0.04f, 2.5f),
                VisualFactory.CreateTransparentMaterial(new Color(ClassDef.AccentColor.r, ClassDef.AccentColor.g, ClassDef.AccentColor.b, 0.65f)));
            _aimLine.SetActive(false);

            _chargeRing = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, transform, "ChargeRing", new Vector3(0f, 0.07f, 0f), new Vector3(1.5f, 0.03f, 1.5f),
                VisualFactory.CreateTransparentMaterial(new Color(1f, 0.92f, 0.45f, 0.45f)));
            _chargeRing.SetActive(false);

            _aegisVisual = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Sphere, transform, "AegisWard", new Vector3(0f, 0.9f, 0f), Vector3.one * 2.15f,
                VisualFactory.CreateTransparentMaterial(new Color(1f, 0.85f, 0.28f, 0.32f)));
            _aegisVisual.SetActive(false);
        }

        private void Update()
        {
            if (!IsAlive || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive)
            {
                if (_aimLine != null) _aimLine.SetActive(false);
                if (_chargeRing != null) _chargeRing.SetActive(false);
                return;
            }

            float dt = Time.deltaTime;
            UpdateTimers(dt);

            FighterInputFrame frame = _input != null ? _input.PollInput(this) : default;

            Vector2 aimVec = frame.Aim.sqrMagnitude > 0.04f ? frame.Aim : frame.Move;
            if (aimVec.sqrMagnitude > 0.04f)
            {
                _facing = new Vector3(aimVec.x, 0f, aimVec.y).normalized;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_facing, Vector3.up), dt * 18f);
            }

            HandleDashInput(frame);
            HandleAbilityInput(frame);
            HandleMeleeInput(frame);
            HandleThrowAndRecallInput(frame, dt);
            UpdateMovement(frame, dt);
            UpdateVisualStates(dt);
        }

        private void UpdateTimers(float dt)
        {
            if (_dashTimer > 0f) _dashTimer -= dt;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_invulnTimer > 0f) _invulnTimer -= dt;
            if (_meleeCooldownTimer > 0f) _meleeCooldownTimer -= dt;
            if (_deflectWindowTimer > 0f) _deflectWindowTimer -= dt;
            if (_abilityCooldownTimer > 0f) _abilityCooldownTimer -= dt;
            if (_aegisTimer > 0f) _aegisTimer -= dt;
            if (_slashAnimTimer > 0f) _slashAnimTimer -= dt;

            if (_stealthTimer > 0f)
            {
                _stealthTimer -= dt;
                if (_stealthTimer <= 0f) SetStealthVisual(false);
            }

            if (_slowTimer > 0f)
            {
                _slowTimer -= dt;
                if (_slowTimer <= 0f) _slowFactor = 1f;
            }
        }

        private void HandleDashInput(FighterInputFrame frame)
        {
            if (!frame.DashPressed || _dashCooldownTimer > 0f || _dashTimer > 0f) return;

            var moveCfg = ConfigManager.Current.movement;
            Vector3 dir = frame.Move.sqrMagnitude > 0.04f
                ? new Vector3(frame.Move.x, 0f, frame.Move.y).normalized
                : _facing;

            _dashDir = dir;
            _dashTimer = moveCfg.dashDuration;
            _dashCooldownTimer = EffectiveDashCooldown();
            _invulnTimer = Mathf.Max(_invulnTimer, moveCfg.dashInvulnDuration);
            _isCharging = false;

            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.6f, ClassDef.AccentColor, 7, 5f, 0.24f, 0.16f);
            SoundFX.Play(SfxType.Dash, 0.75f);
        }

        private void HandleAbilityInput(FighterInputFrame frame)
        {
            if (!frame.AbilityPressed || _abilityCooldownTimer > 0f) return;

            if (_abilityRunner.TryActivate())
            {
                _abilityCooldownTimer = Tuning.abilityCooldown;
            }
        }

        private void HandleMeleeInput(FighterInputFrame frame)
        {
            if (!frame.MeleePressed || _meleeCooldownTimer > 0f) return;

            var bCfg = ConfigManager.Current.boomerang;
            _meleeCooldownTimer = bCfg.meleeCooldown;
            _deflectWindowTimer = bCfg.deflectWindowSeconds;
            _slashAnimTimer = 0.18f;
            _isCharging = false;

            BreakStealth();
            SoundFX.Play(SfxType.Slash, 0.85f);

            Vector3 slashPos = transform.position + _facing * (bCfg.meleeRange * 0.55f) + Vector3.up * 0.85f;
            VisualFactory.SpawnBurst(slashPos, ClassDef.AccentColor, 8, 6.5f, 0.2f, 0.18f);
            VisualFactory.SpawnRingPulse(transform.position + _facing * 0.8f, new Color(ClassDef.AccentColor.r, ClassDef.AccentColor.g, ClassDef.AccentColor.b, 0.55f), 0.35f, bCfg.meleeRange * 0.85f, 0.18f);

            // Smash any destructible crate in melee range
            Collider[] hits = Physics.OverlapSphere(slashPos, bCfg.meleeRange * 0.6f, 1 << 0);
            for (int i = 0; i < hits.Length; i++)
            {
                var crate = hits[i].GetComponent<DestructibleCrate>();
                if (crate != null) crate.Shatter();
            }

            // Check enemy fighters inside melee arc
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            float halfArc = bCfg.meleeArcDegrees * 0.5f;
            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other == this || !other.IsAlive || IsProtectedAlly(other)) continue;

                Vector3 toOther = other.transform.position - transform.position;
                toOther.y = 0f;
                float dist = toOther.magnitude;
                if (dist <= bCfg.meleeRange)
                {
                    float angle = Vector3.Angle(_facing, toOther.normalized);
                    if (angle <= halfArc || dist < 1.0f)
                    {
                        other.ReceiveLethalHit(this, _facing, "Relic Slash");
                    }
                }
            }
        }

        private void HandleThrowAndRecallInput(FighterInputFrame frame, float dt)
        {
            var bCfg = ConfigManager.Current.boomerang;

            if (HasBoomerang)
            {
                if (frame.ThrowHeld)
                {
                    _isCharging = true;
                    _chargeTime = Mathf.Min(_chargeTime + dt, bCfg.maxChargeTime);
                }
                else if (_isCharging || frame.ThrowReleased)
                {
                    float ratio = Mathf.Clamp01(_chargeTime / Mathf.Max(0.05f, bCfg.maxChargeTime));
                    float speedMult = Tuning.throwSpeedMultiplier;
                    if (_shadowStrikeEmpowered)
                    {
                        speedMult *= Tuning.abilityPower;
                        _shadowStrikeEmpowered = false;
                    }

                    BreakStealth();
                    SoundFX.Play(SfxType.Throw, 0.85f);

                    if (ActiveBlessing == RelicBlessingType.SplitRelic)
                    {
                        Vector3 dirL = Quaternion.Euler(0f, -15f, 0f) * _facing;
                        Vector3 dirR = Quaternion.Euler(0f, 15f, 0f) * _facing;
                        Boomerang.Throw(transform.position + dirL * 0.7f, dirL, ratio, speedMult, -1f);
                        SpawnSplitBoomerang(transform.position + dirR * 0.7f, dirR, ratio, speedMult, 1f);
                    }
                    else
                    {
                        Boomerang.Throw(transform.position + _facing * 0.7f, _facing, ratio, speedMult);
                    }

                    _isCharging = false;
                    _chargeTime = 0f;
                }
            }
            else
            {
                _isCharging = false;
                _chargeTime = 0f;

                if (frame.ThrowPressed || frame.RecallPressed)
                {
                    Boomerang.TriggerRecall();
                    for (int i = 0; i < _splitClones.Count; i++)
                    {
                        if (_splitClones[i] != null) _splitClones[i].TriggerRecall();
                    }
                }
            }
        }

        private void SpawnSplitBoomerang(Vector3 origin, Vector3 dir, float chargeRatio, float speedMult, float curveSign)
        {
            var cloneObj = new GameObject($"BoomerangSplit_P{SlotIndex + 1}");
            var clone = cloneObj.AddComponent<RelicBoomerang>();
            clone.Initialize(this, ClassDef, isSplitClone: true);
            clone.Throw(origin, dir, chargeRatio, speedMult, curveSign);
            _splitClones.Add(clone);
        }

        private void UpdateMovement(FighterInputFrame frame, float dt)
        {
            var moveCfg = ConfigManager.Current.movement;

            if (_dashTimer > 0f)
            {
                _velocity = _dashDir * moveCfg.dashSpeed;
            }
            else
            {
                Vector3 inputDir = new Vector3(frame.Move.x, 0f, frame.Move.y);
                if (inputDir.magnitude > 1f) inputDir.Normalize();

                float speed = moveCfg.baseMoveSpeed * Tuning.moveSpeedMultiplier * _slowFactor;
                if (ActiveBlessing == RelicBlessingType.HasteRune) speed *= 1.3f;
                if (_isCharging) speed *= 0.62f;
                if (IsStealthed) speed *= 1.28f;

                Vector3 targetVel = inputDir * speed;
                _velocity = Vector3.MoveTowards(_velocity, targetVel, moveCfg.acceleration * dt);
            }

            Vector3 motion = _velocity * dt;
            motion.y = -2f * dt;
            _cc.Move(motion);

            if (Mathf.Abs(transform.position.y) > 0.05f)
            {
                transform.position = new Vector3(transform.position.x, 0f, transform.position.z);
            }
        }

        private void UpdateVisualStates(float dt)
        {
            // Lively procedural walking bob & charge lean
            if (_visualRoot != null)
            {
                float planarSpeed = new Vector2(_velocity.x, _velocity.z).magnitude;
                if (planarSpeed > 0.6f && !IsDashing)
                {
                    _walkAnimPhase += dt * (9.5f + planarSpeed * 0.45f);
                    float bobY = Mathf.Abs(Mathf.Sin(_walkAnimPhase)) * 0.12f;
                    float tiltZ = Mathf.Sin(_walkAnimPhase) * 6.5f;
                    _visualRoot.transform.localPosition = new Vector3(0f, bobY, 0f);
                    _visualRoot.transform.localRotation = Quaternion.Euler(_isCharging ? -8f : 4f, 0f, tiltZ);
                }
                else
                {
                    _visualRoot.transform.localPosition = Vector3.Lerp(_visualRoot.transform.localPosition, Vector3.zero, dt * 12f);
                    float slashYaw = _slashAnimTimer > 0f ? Mathf.Sin((_slashAnimTimer / 0.18f) * Mathf.PI) * 55f : 0f;
                    _visualRoot.transform.localRotation = Quaternion.Euler(_isCharging ? -10f : 0f, slashYaw, 0f);
                }
            }

            // Pull weapon back subtly while charging throw
            if (WeaponHoldAnchor != null)
            {
                float pullback = _isCharging ? -0.35f * ChargeNormalized : 0f;
                WeaponHoldAnchor.localPosition = new Vector3(0.62f, 0.88f, 0.42f + pullback);
            }

            if (_aimLine != null)
            {
                _aimLine.SetActive(_isCharging && HasBoomerang);
                if (_isCharging)
                {
                    float len = Mathf.Lerp(1.6f, 4.8f, ChargeNormalized);
                    _aimLine.transform.localScale = new Vector3(0.14f, 0.04f, len);
                    _aimLine.transform.localPosition = new Vector3(0f, 0.12f, len * 0.5f + 0.5f);
                }
            }

            if (_chargeRing != null)
            {
                _chargeRing.SetActive(_isCharging && HasBoomerang);
                if (_isCharging)
                {
                    float r = Mathf.Lerp(1.25f, 2.05f, ChargeNormalized);
                    _chargeRing.transform.localScale = new Vector3(r, 0.03f, r);
                }
            }

            if (_aegisVisual != null)
            {
                _aegisVisual.SetActive(HasAegisWard);
            }
        }

        public void CatchBoomerang()
        {
            if (Boomerang == null) return;
            Boomerang.AttachToOwnerHand();
            SoundFX.Play(SfxType.Catch, 0.65f);
            VisualFactory.SpawnBurst(WeaponHoldAnchor.position, ClassDef.AccentColor, 5, 3.5f, 0.16f, 0.12f);
        }

        public void GrantRoundBlessing(RelicBlessingType blessing)
        {
            ActiveBlessing = blessing;
            FloatingTextOverlay.Spawn(transform.position, RelicShrine.GetBlessingDisplayName(blessing) + "!", Color.yellow, 1.25f);
        }

        public void RecordDeflect()
        {
            MatchManager.Instance?.RecordDeflect(SlotIndex);
        }

        public bool TryDeflectBoomerang(RelicBoomerang incoming)
        {
            if (_deflectWindowTimer > 0f)
            {
                incoming.Deflect(this, _facing, 1.3f);
                return true;
            }

            if (HasAegisWard)
            {
                Vector3 backDir = incoming.Owner != null
                    ? (incoming.Owner.transform.position - transform.position).normalized
                    : -incoming.Velocity.normalized;

                incoming.Deflect(this, backDir, Tuning.abilityPower);
                ConsumeWardOrShield();
                FloatingTextOverlay.Spawn(transform.position, "AEGIS REFLECT!", new Color(1f, 0.85f, 0.25f));
                return true;
            }

            return false;
        }

        public void ReceiveLethalHit(FighterController attacker, Vector3 hitDir, string sourceLabel)
        {
            if (!IsAlive || IsInvulnerable) return;
            if (attacker != null && attacker.IsProtectedAlly(this)) return;

            if (HasAegisWard)
            {
                ConsumeWardOrShield();
                VisualFactory.SpawnRingPulse(transform.position, new Color(1f, 0.85f, 0.2f, 0.85f), 0.5f, Tuning.abilityRadius, 0.3f);
                FloatingTextOverlay.Spawn(transform.position, "AEGIS BLOCK!", new Color(1f, 0.85f, 0.25f));
                SoundFX.Play(SfxType.Clash, 0.9f);
                CameraRig.Instance?.AddShake(0.6f, 0.12f);
                return;
            }

            IsAlive = false;
            _isCharging = false;
            if (_aimLine != null) _aimLine.SetActive(false);
            if (_chargeRing != null) _chargeRing.SetActive(false);
            if (_aegisVisual != null) _aegisVisual.SetActive(false);

            if (Boomerang != null) Boomerang.ForceDropToGround();

            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.9f, ClassDef.PrimaryColor, 20, 11f, 0.48f, 0.26f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(ClassDef.AccentColor.r, ClassDef.AccentColor.g, ClassDef.AccentColor.b, 0.8f), 0.3f, 2.4f, 0.3f);
            SoundFX.Play(SfxType.Kill, 1.0f);
            CameraRig.Instance?.AddShake(1.1f, 0.2f);
            MatchManager.Instance?.TriggerHitStop(1.0f);

            if (_visualRoot != null) _visualRoot.SetActive(false);
            if (_cc != null) _cc.enabled = false;

            MatchManager.Instance?.OnFighterEliminated(this, attacker, sourceLabel);
        }

        private void ConsumeWardOrShield()
        {
            if (_aegisTimer > 0f) _aegisTimer = 0f;
            else if (_shieldCharges > 0) _shieldCharges--;
        }

        public void GrantAegisWard(float duration) => _aegisTimer = Mathf.Max(_aegisTimer, duration);

        public void ActivateStealth(float duration)
        {
            _stealthTimer = duration;
            _shadowStrikeEmpowered = true;
            SetStealthVisual(true);
        }

        public void BreakStealth()
        {
            if (_stealthTimer > 0f)
            {
                _stealthTimer = 0f;
                SetStealthVisual(false);
            }
        }

        private void SetStealthVisual(bool stealthed)
        {
            for (int i = 0; i < _bodyRenderers.Count; i++)
            {
                if (_bodyRenderers[i] != null)
                {
                    _bodyRenderers[i].enabled = !stealthed || !IsBot;
                }
            }

            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                Color c = mat.color;
                c.a = stealthed ? 0.25f : 1f;
                mat.color = c;
            }
        }

        public void ApplySlow(float factor, float duration)
        {
            _slowFactor = Mathf.Clamp(factor, 0.15f, 1f);
            _slowTimer = Mathf.Max(_slowTimer, duration);
        }

        public void TeleportTo(Vector3 targetPos)
        {
            if (_cc == null) return;
            _cc.enabled = false;
            transform.position = new Vector3(targetPos.x, 0f, targetPos.z);
            _cc.enabled = true;
            _invulnTimer = Mathf.Max(_invulnTimer, 0.22f);
        }

        private void OnDestroy()
        {
            if (Boomerang != null) Destroy(Boomerang.gameObject);
            for (int i = 0; i < _splitClones.Count; i++)
            {
                if (_splitClones[i] != null) Destroy(_splitClones[i].gameObject);
            }
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                if (_instanceMaterials[i] != null) Destroy(_instanceMaterials[i]);
            }
        }
    }
}
