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
    /// Controls a player or AI bot fighter with class-specific basic attacks (no boomerangs!):
    /// - Templar cleaves, Bandit ambushes from stealth, and Priest sweeps with a mace.
    /// - Ranged fighters use arrows, fireballs, homing bolts and ice lances.
    /// - Full articulated 3D character rig, PC mouse-cursor aiming, class abilities, and Relic Shrines.
    /// </summary>
    public class FighterController : MonoBehaviour
    {
        private const float JumpVelocity = 12.8f;
        private const float JumpGravity = 42.0f;
        private const float FlipDuration = 0.48f;

        public int SlotIndex { get; private set; }
        public int TeamIndex { get; private set; } = -1; // -1 = Free-For-All, 0 = Gold Team, 1 = Azure Team
        public string DisplayName { get; private set; }
        public bool IsBot { get; private set; }
        public ClassDefinition ClassDef { get; private set; }
        public ClassTuning Tuning => ConfigManager.Current.GetClassTuning(ClassDef.Id);
        public RelicBlessingType ActiveBlessing { get; private set; } = RelicBlessingType.None;

        public int MaxHealth { get; private set; } = 5;
        public int CurrentHealth { get; private set; } = 5;
        public bool IsAlive { get; private set; } = true;
        public float FighterScale { get; private set; } = 1f;
        public bool IsDashing => _dashTimer > 0f;
        public bool IsAirborne => _isAirborne;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsStealthed => _stealthTimer > 0f;
        public bool IsAmbushReady => ClassDef.Id == ClassId.Bandit && IsStealthed;
        public bool HasAegisWard => _aegisTimer > 0f || _shieldCharges > 0;
        public bool HasCursorTarget { get; private set; }
        public Vector3 CursorTargetWorldPos { get; private set; }

        public float DashCooldownNormalized => Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.01f, EffectiveDashCooldown()));
        public float PrimaryCooldownNormalized => Mathf.Clamp01(_primaryCooldownTimer / Mathf.Max(0.01f, _lastPrimaryCooldownMax));
        public float AbilityCooldownNormalized => Mathf.Clamp01(_abilityCooldownTimer / Mathf.Max(0.01f, Tuning.abilityCooldown));
        public float AbilityCooldownSecondsRemaining => Mathf.Max(0f, _abilityCooldownTimer);
        public float AbilityActiveSecondsRemaining
        {
            get
            {
                if (_aegisTimer > 0f) return _aegisTimer;
                if (_stealthTimer > 0f) return _stealthTimer;
                if (_hasteTimer > 0f) return _hasteTimer;
                return 0f;
            }
        }
        public float ChargeNormalized => _isDrawingBow ? Mathf.Clamp01(_bowChargeTime / Mathf.Max(0.05f, ConfigManager.Current.combat.arrowMaxChargeTime)) : 0f;
        public Vector3 FacingDirection => _facing;
        public Vector3 MuzzleWorldPosition => _rig != null && _rig.WeaponMuzzle != null
            ? _rig.WeaponMuzzle.position
            : transform.position + _facing * (0.85f * FighterScale) + Vector3.up * (0.85f * FighterScale);

        private IInputSource _input;
        private CharacterController _cc;
        private ClassAbilityRunner _abilityRunner;
        private CharacterVisualRig _rig;
        private Vector3 _velocity;
        private Vector3 _knockbackVel;
        private Vector3 _facing = Vector3.forward;

        private bool _isDrawingBow;
        private float _bowChargeTime;
        private float _primaryCooldownTimer;
        private float _lastPrimaryCooldownMax = 0.5f;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _invulnTimer;
        private Vector3 _dashDir;

        private float _abilityCooldownTimer;
        public bool IsSwimming => !IsDashing && !_isAirborne && _groundY <= 0.06f &&
            ArenaBuilder.Instance != null && ArenaBuilder.Instance.IsInMoat(transform.position);

        private float _walkAnimPhase;
        private float _attackAnimTimer;
        private float _attackAnimDuration = 0.22f;
        private float _hitFlashTimer;

        private float _posY;
        private float _velY;
        private float _groundY;
        private bool _isAirborne;
        private bool _isFlipping;
        private float _flipProgress;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _jumpCooldownTimer;

        // Class buff / debuff timers
        private float _aegisTimer;
        private int _shieldCharges;
        private float _stealthTimer;
        private float _hasteTimer, _hasteMultiplier;
        private float _castTimer;
        private const float CastDuration = 0.4f;
        public const float KnockbackDeceleration = 28f;
        private float _slowTimer;
        private float _slowFactor = 1f;
        private float _snarePopupCooldown;

        // Visual refs
        private GameObject _visualRoot;
        private GameObject _aimLine;
        private GameObject _chargeRing;
        private GameObject _aegisVisual;
        private GameObject _shadowMistVisual;
        private GameObject _empoweredAura;
        private GameObject _groundShadow;
        private GameObject _mouseReticle;
        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private readonly List<Material> _instanceMaterials = new List<Material>();
        private readonly List<Color> _originalColors = new List<Color>();

        public void Initialize(int slotIndex, string displayName, ClassDefinition classDef, IInputSource inputSource, bool isBot, Vector3 spawnPos, int teamIndex = -1)
        {
            SlotIndex = slotIndex;
            TeamIndex = teamIndex;
            DisplayName = displayName;
            ClassDef = classDef;
            _input = inputSource;
            IsBot = isBot;

            MaxHealth = Mathf.Clamp(ConfigManager.Current.combat.fighterMaxHealth, 1, 6);
            CurrentHealth = MaxHealth;

            gameObject.layer = 2; // IgnoreRaycast so arena obstacles stay cleanly on layer 0
            transform.position = new Vector3(spawnPos.x, 0f, spawnPos.z);

            _cc = gameObject.AddComponent<CharacterController>();
            _cc.slopeLimit = 45f;

            BuildFighterVisuals();
            ApplyFighterScale(ConfigManager.Current.arena.fighterScale);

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
            float cd = ConfigManager.Current.movement.dashRecoveryDelay;
            if (ActiveBlessing == RelicBlessingType.HasteRune) cd *= 0.5f;
            return cd;
        }

        private float EffectiveAttackCooldown(float baseCd)
        {
            float mult = Mathf.Max(0.4f, Tuning.attackSpeedMultiplier);
            if (ActiveBlessing == RelicBlessingType.HasteRune) mult *= 1.35f;
            return baseCd / mult;
        }

        private void BuildFighterVisuals()
        {
            _rig = ClassVisualBuilder.BuildCharacterMesh(transform, ClassDef, _bodyRenderers, _instanceMaterials, includeBaseRing: true);
            _visualRoot = _rig.Root;

            _originalColors.Clear();
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                _originalColors.Add(_instanceMaterials[i] != null ? _instanceMaterials[i].color : Color.white);
            }

            if (TeamIndex >= 0)
            {
                Color teamCol = TeamIndex == 0 ? new Color(1f, 0.78f, 0.2f) : new Color(0.25f, 0.72f, 1f);
                VisualFactory.CreatePrimitiveVisual(
                    PrimitiveType.Cylinder, _visualRoot.transform, "TeamBannerRing",
                    new Vector3(0f, 0.055f, 0f), new Vector3(1.46f, 0.025f, 1.46f),
                    VisualFactory.CreateLitMaterial(teamCol, 0.2f, 0.7f, teamCol * 0.7f));
            }

            // Forward-facing ground chevron so aim direction is immediately clear
            var arrowMat = VisualFactory.CreateLitMaterial(ClassDef.AccentColor, 0.25f, 0.85f, ClassDef.AccentColor * 0.9f);
            var chevL = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot.transform, "FacingChevronL", new Vector3(-0.14f, 0.07f, 0.86f), new Vector3(0.11f, 0.04f, 0.36f), arrowMat);
            chevL.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            var chevR = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot.transform, "FacingChevronR", new Vector3(0.14f, 0.07f, 0.86f), new Vector3(0.11f, 0.04f, 0.36f), arrowMat);
            chevR.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);

            _aimLine = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cube, transform, "BowAimLine", new Vector3(0f, 0.12f, 1.5f), new Vector3(0.12f, 0.04f, 2.5f),
                VisualFactory.CreateTransparentMaterial(new Color(ClassDef.AccentColor.r, ClassDef.AccentColor.g, ClassDef.AccentColor.b, 0.65f)));
            _aimLine.SetActive(false);

            _chargeRing = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, transform, "BowChargeRing", new Vector3(0f, 0.07f, 0f), new Vector3(1.5f, 0.03f, 1.5f),
                VisualFactory.CreateTransparentMaterial(new Color(1f, 0.92f, 0.45f, 0.45f)));
            _chargeRing.SetActive(false);

            _aegisVisual = AbilityVisuals.CreateAegisWardRig(transform);
            _aegisVisual.SetActive(false);

            _shadowMistVisual = AbilityVisuals.CreateShadowMistRig(transform);
            _shadowMistVisual.SetActive(false);

            _empoweredAura = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, transform, "EmpoweredAura", new Vector3(0f, 0.09f, 0f), new Vector3(1.85f, 0.04f, 1.85f),
                VisualFactory.CreateTransparentMaterial(new Color(0.32f, 0.95f, 1f, 0.45f)));
            _empoweredAura.SetActive(false);

            _groundShadow = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, transform, "GroundShadow", new Vector3(0f, 0.03f, 0f), new Vector3(1.2f, 0.015f, 1.2f),
                VisualFactory.CreateTransparentMaterial(new Color(0.05f, 0.06f, 0.10f, 0.42f)));

            if (!IsBot && SlotIndex == 0)
            {
                _mouseReticle = AbilityVisuals.CreateMouseReticle(ClassDef.AccentColor);
                _mouseReticle.SetActive(false);
            }
        }

        private void ApplyFighterScale(float scale)
        {
            FighterScale = Mathf.Clamp(scale, 0.45f, 1.4f);

            if (_cc != null)
            {
                _cc.radius = 0.52f * FighterScale;
                _cc.height = 1.65f * FighterScale;
                _cc.center = new Vector3(0f, 0.82f * FighterScale, 0f);
                _cc.stepOffset = 0.25f * FighterScale;
            }

            if (_visualRoot != null) _visualRoot.transform.localScale = Vector3.one * FighterScale;
            if (_aegisVisual != null) _aegisVisual.transform.localScale = Vector3.one * FighterScale;
            if (_shadowMistVisual != null) _shadowMistVisual.transform.localScale = Vector3.one * FighterScale;
            if (_empoweredAura != null) _empoweredAura.transform.localScale = new Vector3(1.85f * FighterScale, 0.04f, 1.85f * FighterScale);
            if (_groundShadow != null) _groundShadow.transform.localScale = new Vector3(1.2f * FighterScale, 0.015f, 1.2f * FighterScale);
        }

        private void Update()
        {
            if (!IsAlive || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive)
            {
                if (_aimLine != null) _aimLine.SetActive(false);
                if (_chargeRing != null) _chargeRing.SetActive(false);
                if (_mouseReticle != null) _mouseReticle.SetActive(false);
                return;
            }

            float dt = Time.deltaTime;
            UpdateTimers(dt);

            FighterInputFrame frame = _input != null ? _input.PollInput(this) : default;
            HasCursorTarget = frame.HasCursorWorldPos;
            CursorTargetWorldPos = frame.CursorWorldPos;

            if (_mouseReticle != null)
            {
                _mouseReticle.SetActive(frame.HasCursorWorldPos);
                if (frame.HasCursorWorldPos)
                {
                    _mouseReticle.transform.position = new Vector3(frame.CursorWorldPos.x, 0.02f, frame.CursorWorldPos.z);
                }
            }

            Vector2 aimVec = frame.Aim.sqrMagnitude > 0.04f ? frame.Aim : frame.Move;
            if (aimVec.sqrMagnitude > 0.04f)
            {
                _facing = new Vector3(aimVec.x, 0f, aimVec.y).normalized;
                float turnStep = !IsBot ? Mathf.Min(1f, Time.unscaledDeltaTime * 24f) : Mathf.Min(1f, dt * 18f);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_facing, Vector3.up), turnStep);
            }

            HandleDashInput(frame);
            HandleJumpInput(frame);
            HandleAbilityInput(frame);
            HandlePrimaryAttackInput(frame, dt);
            UpdateMovement(frame, dt);
            UpdateVisualStates(dt);
        }

        private void UpdateTimers(float dt)
        {
            if (_dashTimer > 0f) _dashTimer -= dt;
            else if (_dashCooldownTimer > 0f) _dashCooldownTimer -= dt;
            if (_invulnTimer > 0f) _invulnTimer -= dt;
            if (_primaryCooldownTimer > 0f) _primaryCooldownTimer -= dt;
            if (_abilityCooldownTimer > 0f) _abilityCooldownTimer -= dt;
            if (_aegisTimer > 0f) _aegisTimer -= dt;
            if (_hasteTimer > 0f) _hasteTimer -= dt;
            if (_castTimer > 0f) _castTimer -= dt;
            if (_attackAnimTimer > 0f) _attackAnimTimer -= dt;
            if (_snarePopupCooldown > 0f) _snarePopupCooldown -= dt;
            if (_coyoteTimer > 0f) _coyoteTimer -= dt;
            if (_jumpBufferTimer > 0f) _jumpBufferTimer -= dt;
            if (_jumpCooldownTimer > 0f) _jumpCooldownTimer -= dt;

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= Time.unscaledDeltaTime;
                if (_hitFlashTimer <= 0f) RestoreMaterialColors();
            }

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
            (_input as Net.PhoneInput)?.Haptic("dash");
            _dashTimer = moveCfg.dashDuration;
            _dashCooldownTimer = EffectiveDashCooldown();
            _invulnTimer = Mathf.Max(_invulnTimer, moveCfg.dashInvulnDuration);
            _isDrawingBow = false;

            VisualFactory.SpawnBurst(transform.position + Vector3.up * (0.6f * FighterScale), ClassDef.AccentColor, 7, 5f, 0.24f, 0.14f);
            SoundFX.Play(SfxType.Dash, 0.75f);
        }

        private void HandleJumpInput(FighterInputFrame frame)
        {
            if (frame.JumpPressed)
                _jumpBufferTimer = 0.12f;

            if (_jumpBufferTimer > 0f && _jumpCooldownTimer <= 0f && (!_isAirborne || _coyoteTimer > 0f))
            {
                _velY = JumpVelocity;
                _isAirborne = true;
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _jumpCooldownTimer = 0.14f;
                _isFlipping = true;
                _flipProgress = 0f;

                VisualFactory.SpawnBurst(new Vector3(transform.position.x, _posY + 0.12f, transform.position.z), new Color(0.92f, 0.90f, 0.85f), 6, 3.8f, 0.22f, 0.11f);
                SoundFX.Play(SfxType.Jump, 0.55f);
            }
        }

        private void HandleAbilityInput(FighterInputFrame frame)
        {
            if (!frame.AbilityPressed || _abilityCooldownTimer > 0f) return;

            if (_abilityRunner.TryActivate())
            {
                _abilityCooldownTimer = Tuning.abilityCooldown;
                SoundFX.Voice(ClassDef.Id, "Ability", transform.position.x);
                (_input as Net.PhoneInput)?.Haptic("ability");
                _castTimer = CastDuration;
            }
        }

        private void HandlePrimaryAttackInput(FighterInputFrame frame, float dt)
        {
            var cCfg = ConfigManager.Current.combat;

            switch (ClassDef.Archetype)
            {
                case AttackArchetype.Melee:
                    if ((frame.ThrowPressed || frame.ThrowHeld) && _primaryCooldownTimer <= 0f)
                    {
                        ExecuteMeleeStrike(cCfg);
                    }
                    break;

                case AttackArchetype.RangedBow:
                    HandleRangerBowInput(frame, dt, cCfg);
                    break;

                case AttackArchetype.RangedFireball:
                    if ((frame.ThrowPressed || frame.ThrowHeld) && _primaryCooldownTimer <= 0f)
                    {
                        FirePyromancerFireball(cCfg);
                    }
                    break;

                case AttackArchetype.RangedIce:
                    if ((frame.ThrowPressed || frame.ThrowHeld) && _primaryCooldownTimer <= 0f)
                    {
                        FireRangedVolley(ProjectileKind.Ice, cCfg.arrowMinSpeed * 1.22f, cCfg.arrowRange, 1, ClassDef.BasicAttackName);
                        SoundFX.Play(SfxType.SoulBoltCast, 0.72f);
                        _lastPrimaryCooldownMax = _primaryCooldownTimer = EffectiveAttackCooldown(cCfg.soulBoltCooldown);
                        _attackAnimDuration = _attackAnimTimer = 0.27f;
                    }
                    break;

                case AttackArchetype.RangedSoulBolt:
                    if ((frame.ThrowPressed || frame.ThrowHeld) && _primaryCooldownTimer <= 0f)
                    {
                        FireNecromancerSoulBolt(cCfg);
                    }
                    break;
            }
        }

        public float MeleeReach
        {
            get
            {
                float reach = ConfigManager.Current.combat.meleeRange;
                if (ClassDef.Id == ClassId.Priest) reach *= .82f;
                if (ClassDef.Id == ClassId.Warlord) reach *= 1.18f;
                if (ClassDef.Id == ClassId.Bandit) reach *= .88f;
                if (IsAmbushReady) reach *= 1.3f;
                if (ActiveBlessing == RelicBlessingType.GiantRelic) reach *= 1.38f;
                return reach;
            }
        }

        private void ExecuteMeleeStrike(CombatConfig cCfg)
        {
            bool isTemplar = ClassDef.Id == ClassId.Templar;
            bool heavy = isTemplar || ClassDef.Id == ClassId.Warlord;
            bool isPriest = ClassDef.Id == ClassId.Priest;
            float reach = MeleeReach;
            bool empoweredLunge = IsAmbushReady;
            BreakStealth();

            float cd = EffectiveAttackCooldown(cCfg.meleeCooldown * (heavy ? 1.28f : 1.14f));
            _lastPrimaryCooldownMax = cd;
            _primaryCooldownTimer = cd;
            _attackAnimDuration = heavy ? 0.32f : 0.22f;
            _attackAnimTimer = _attackAnimDuration;

            // Snappy forward lunge so melee fighters can close that final gap cleanly!
            float lungeDist = cCfg.meleeLungeDistance * (heavy ? 0.78f : 1f);
            if (empoweredLunge) lungeDist *= Tuning.abilityPower;
            _knockbackVel += _facing * (lungeDist * 7.2f);

            float halfArc = cCfg.meleeArcDegrees * (isTemplar ? 0.95f : isPriest ? 1.18f : 0.78f) * 0.5f;
            bool split = ActiveBlessing == RelicBlessingType.SplitRelic;
            if (split && !isTemplar) halfArc += 10f;

            SoundFX.Voice(ClassDef.Id, "Attack", transform.position.x);
            SoundFX.Play(heavy ? SfxType.HeavySlash : SfxType.QuickSlash, 0.92f);

            Vector3 slashCenter = transform.position + _facing * (reach * 0.55f);
            Color slashCol = ClassDef.AccentColor;
            VisualFactory.SpawnBurst(slashCenter + Vector3.up * (0.85f * FighterScale), slashCol, isTemplar ? 12 : 10, 7.5f, 0.24f, 0.16f);
            VisualFactory.SpawnRingPulse(new Vector3(transform.position.x + _facing.x * (0.75f * FighterScale), _groundY, transform.position.z + _facing.z * (0.75f * FighterScale)), new Color(slashCol.r, slashCol.g, slashCol.b, 0.78f), 0.35f, reach * 0.95f, 0.22f);

            if (empoweredLunge) FloatingTextOverlay.Spawn(transform.position, "AMBUSH!", slashCol);
            if (split && isTemplar)
            {
                CombatProjectile.Spawn(this, ProjectileKind.Arrow, MuzzleWorldPosition, _facing, 20f, 8f, 1, "Relic Wave");
            }

            SmashCratesInSphere(slashCenter + Vector3.up * (0.75f * FighterScale), reach * 0.65f);

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            string attackLabel = ClassDef.BasicAttackName;
            for (int i = 0; i < fighters.Count; i++)
            {
                var other = fighters[i];
                if (other == null || other == this || !other.IsAlive || IsProtectedAlly(other)) continue;

                Vector3 toOther = other.transform.position - transform.position;
                toOther.y = 0f;
                float dist = toOther.magnitude;
                if (dist <= reach)
                {
                    float angle = dist > 0.01f ? Vector3.Angle(_facing, toOther / dist) : 0f;
                    if (angle > halfArc) continue;
                    if (ClassAbilityRunner.IsBlocked(transform.position, other.transform.position, FighterScale)) continue;
                    other.ReceiveHit(this, _facing, 2, attackLabel, isLethalOneShot: empoweredLunge);
                }
            }
        }

        private void HandleRangerBowInput(FighterInputFrame frame, float dt, CombatConfig cCfg)
        {
            if (_primaryCooldownTimer > 0f)
            {
                _isDrawingBow = false;
                _bowChargeTime = 0f;
                return;
            }

            if (frame.ThrowHeld)
            {
                _isDrawingBow = true;
                _bowChargeTime = Mathf.Min(_bowChargeTime + dt, cCfg.arrowMaxChargeTime);
            }
            else if (_isDrawingBow || frame.ThrowReleased)
            {
                float ratio = Mathf.Clamp01(_bowChargeTime / Mathf.Max(0.05f, cCfg.arrowMaxChargeTime));
                bool isFullDraw = ratio >= 0.75f;
                float speed = Mathf.Lerp(cCfg.arrowMinSpeed, cCfg.arrowMaxSpeed, ratio);
                float range = cCfg.arrowRange * Mathf.Lerp(0.72f, 1.18f, ratio);
                int dmg = isFullDraw ? 2 : 1;
                var kind = isFullDraw ? ProjectileKind.ChargedArrow : ProjectileKind.Arrow;
                string label = isFullDraw ? "Power Arrow" : "Longbow Arrow";

                FireRangedVolley(kind, speed, range, dmg, label);
                SoundFX.Play(SfxType.BowRelease, isFullDraw ? 0.95f : 0.78f);

                float cd = EffectiveAttackCooldown(cCfg.arrowCooldown);
                _lastPrimaryCooldownMax = cd;
                _primaryCooldownTimer = cd;
                _attackAnimDuration = 0.18f;
                _attackAnimTimer = _attackAnimDuration;
                _isDrawingBow = false;
                _bowChargeTime = 0f;
            }
        }

        private void FirePyromancerFireball(CombatConfig cCfg)
        {
            FireRangedVolley(ProjectileKind.Fireball, cCfg.fireballSpeed, cCfg.fireballRange, 1, "Fireball");
            SoundFX.Play(SfxType.FireballCast, 0.88f);
            VisualFactory.SpawnBurst(MuzzleWorldPosition, new Color(1f, 0.55f, 0.12f), 5, 4f, 0.18f, 0.12f);

            float cd = EffectiveAttackCooldown(cCfg.fireballCooldown);
            _lastPrimaryCooldownMax = cd;
            _primaryCooldownTimer = cd;
            _attackAnimDuration = 0.22f;
            _attackAnimTimer = _attackAnimDuration;
        }

        private void FireNecromancerSoulBolt(CombatConfig cCfg)
        {
            FireRangedVolley(ProjectileKind.SoulBolt, cCfg.soulBoltSpeed, cCfg.soulBoltRange, 1, "Soul Bolt");
            SoundFX.Play(SfxType.SoulBoltCast, 0.85f);
            VisualFactory.SpawnBurst(MuzzleWorldPosition, new Color(0.72f, 0.36f, 1f), 5, 4f, 0.20f, 0.12f);

            float cd = EffectiveAttackCooldown(cCfg.soulBoltCooldown);
            _lastPrimaryCooldownMax = cd;
            _primaryCooldownTimer = cd;
            _attackAnimDuration = 0.22f;
            _attackAnimTimer = _attackAnimDuration;
        }

        private void FireRangedVolley(ProjectileKind kind, float speed, float range, int damage, string label)
        {
            SoundFX.Voice(ClassDef.Id, "Attack", transform.position.x);
            BreakStealth();
            Vector3 origin = MuzzleWorldPosition;
            if (ActiveBlessing == RelicBlessingType.SplitRelic)
            {
                Vector3 dirL = Quaternion.Euler(0f, -10f, 0f) * _facing;
                Vector3 dirR = Quaternion.Euler(0f, 10f, 0f) * _facing;
                CombatProjectile.Spawn(this, kind, origin, dirL, speed, range, damage, label);
                CombatProjectile.Spawn(this, kind, origin, dirR, speed, range, damage, label);
            }
            else
            {
                CombatProjectile.Spawn(this, kind, origin, _facing, speed, range, damage, label);
            }
        }

        public void SmashCratesInSphere(Vector3 center, float radius)
        {
            Collider[] hits = Physics.OverlapSphere(center, radius, 1 << 0);
            for (int i = 0; i < hits.Length; i++)
            {
                var crate = hits[i].GetComponent<DestructibleCrate>();
                if (crate != null) crate.Shatter();
                var barrel = hits[i].GetComponent<AlchemistBarrel>();
                if (barrel != null)
                {
                    Vector3 pushDir = barrel.transform.position - transform.position;
                    pushDir.y = 0f;
                    barrel.Ignite(pushDir, this);
                }
            }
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
                if (IsSwimming) speed *= 0.5f;
                if (_isDrawingBow) speed *= 0.65f;
                if (IsStealthed) speed *= 1.48f;
                if (_hasteTimer > 0f) speed *= _hasteMultiplier;

                Vector3 targetVel = inputDir * speed;
                _velocity = Vector3.MoveTowards(_velocity, targetVel, moveCfg.acceleration * dt);
            }

            _knockbackVel = Vector3.MoveTowards(_knockbackVel, Vector3.zero, KnockbackDeceleration * dt);

            Vector3 motion = (_velocity + _knockbackVel) * dt;
            motion.y = 0f;
            _cc.Move(motion);

            Vector3 pos = transform.position;
            if (ArenaBuilder.Instance != null)
            {
                pos = ArenaBuilder.Instance.ResolveElevatedWallCollision(pos, 0.52f * FighterScale, _posY);
            }

            float supportY = ArenaBuilder.Instance != null ? ArenaBuilder.Instance.SampleGroundElevation(pos.x, pos.z, _posY) : 0f;
            if (_isAirborne || _posY > supportY + 0.02f || _velY > 0f)
            {
                _velY -= JumpGravity * dt;
                _posY += _velY * dt;
                if (ArenaBuilder.Instance != null)
                {
                    supportY = ArenaBuilder.Instance.SampleGroundElevation(pos.x, pos.z, Mathf.Max(_posY, supportY));
                }
                if (_posY <= supportY)
                {
                    if (_velY < -7.5f)
                    {
                        VisualFactory.SpawnBurst(new Vector3(pos.x, supportY + 0.08f, pos.z), new Color(0.90f, 0.86f, 0.78f), 5, 3.2f, 0.20f, 0.10f);
                    }
                    _posY = supportY;
                    _velY = 0f;
                    _isAirborne = false;
                    _isFlipping = false;
                    _flipProgress = 0f;
                }
                else
                {
                    _isAirborne = true;
                }
            }
            else
            {
                _posY = supportY;
                _velY = 0f;
                _isAirborne = false;
                _coyoteTimer = 0.10f;
            }

            _groundY = supportY;
            _cc.enabled = false;
            transform.position = new Vector3(pos.x, _posY, pos.z);
            _cc.enabled = true;
        }

        private void UpdateVisualStates(float dt)
        {
            float cfgScale = Mathf.Clamp(ConfigManager.Current.arena.fighterScale, 0.45f, 1.4f);
            if (Mathf.Abs(FighterScale - cfgScale) > 0.001f)
            {
                ApplyFighterScale(cfgScale);
            }

            if (_groundShadow != null)
            {
                float airHeight = Mathf.Max(0f, _posY - _groundY);
                float shScale = Mathf.Max(0.52f, 1f - airHeight * 0.22f) * FighterScale * 1.2f;
                _groundShadow.transform.localPosition = new Vector3(0f, _groundY - _posY + 0.03f, 0f);
                _groundShadow.transform.localScale = new Vector3(shScale, 0.015f, shScale);
                _groundShadow.SetActive(IsAlive);
            }

            bool swimming = IsSwimming && !_isFlipping;
            float swimReach = 0f;
            if (_visualRoot != null)
            {
                float planarSpeed = new Vector2(_velocity.x, _velocity.z).magnitude;
                if (_isFlipping || (_isAirborne && _flipProgress < 1f))
                {
                    _flipProgress = Mathf.Min(1f, _flipProgress + dt / FlipDuration);
                    float p = _flipProgress;
                    float eased = p < 0.5f ? 2f * p * p : 1f - Mathf.Pow(-2f * p + 2f, 2f) * 0.5f;
                    float thetaRad = eased * Mathf.PI * 2f;
                    float pivotY = 0.85f * FighterScale;
                    _visualRoot.transform.localPosition = new Vector3(0f, pivotY * (1f - Mathf.Cos(thetaRad)), -pivotY * Mathf.Sin(thetaRad));
                    _visualRoot.transform.localRotation = Quaternion.Euler(eased * 360f, 0f, 0f);

                    if (_rig != null && _rig.LeftFoot != null && _rig.RightFoot != null)
                    {
                        _rig.LeftFoot.localPosition = new Vector3(-0.21f, 0.24f, -0.06f);
                        _rig.RightFoot.localPosition = new Vector3(0.21f, 0.24f, -0.06f);
                    }

                    if (p >= 1f) _isFlipping = false;
                }
                else if (swimming)
                {
                    bool moving = planarSpeed > 0.5f;
                    _walkAnimPhase += dt * (moving ? 6f : 3f);
                    swimReach = Mathf.Cos(_walkAnimPhase) * (moving ? 48f : 16f);
                    float bob = -0.52f + 0.055f * Mathf.Cos(2f * _walkAnimPhase);
                    float roll = Mathf.Sin(_walkAnimPhase) * (moving ? 9f : 4f);
                    _visualRoot.transform.localPosition = Vector3.up * (bob * FighterScale);
                    _visualRoot.transform.localRotation = Quaternion.Euler(moving ? 16f : 5f, 0f, roll);
                }
                else if (planarSpeed > 0.5f && !IsDashing && !_isAirborne)
                {
                    _walkAnimPhase += dt * (9.5f + planarSpeed * 0.5f);
                    float bobY = Mathf.Abs(Mathf.Sin(_walkAnimPhase)) * 0.10f * FighterScale;
                    float tiltZ = Mathf.Sin(_walkAnimPhase) * 5.5f;
                    _visualRoot.transform.localPosition = new Vector3(0f, bobY, 0f);
                    _visualRoot.transform.localRotation = Quaternion.Euler(_isDrawingBow ? -5f : 4f, 0f, tiltZ);

                    if (_rig != null && _rig.LeftFoot != null && _rig.RightFoot != null)
                    {
                        float stride = Mathf.Sin(_walkAnimPhase) * 0.18f;
                        _rig.LeftFoot.localPosition = _rig.LeftFootRestPos + new Vector3(0, Mathf.Max(0, stride * .35f), stride);
                        _rig.RightFoot.localPosition = _rig.RightFootRestPos + new Vector3(0, Mathf.Max(0, -stride * .35f), -stride);
                    }
                }
                else
                {
                    _visualRoot.transform.localPosition = Vector3.Lerp(_visualRoot.transform.localPosition, Vector3.zero, dt * 14f);
                    _visualRoot.transform.localRotation = Quaternion.Lerp(_visualRoot.transform.localRotation, Quaternion.identity, dt * 14f);
                    if (_rig != null && _rig.LeftFoot != null && _rig.RightFoot != null)
                    {
                        _rig.LeftFoot.localPosition = Vector3.Lerp(_rig.LeftFoot.localPosition, _rig.LeftFootRestPos, dt * 14f);
                        _rig.RightFoot.localPosition = Vector3.Lerp(_rig.RightFoot.localPosition, _rig.RightFootRestPos, dt * 14f);
                    }
                }
            }

            // Articulated arm & weapon attack / bow-draw animations
            if (_rig != null && _rig.RightArm != null && _rig.LeftArm != null)
            {
                if (_attackAnimTimer > 0f)
                {
                    float swing = Mathf.Sin((_attackAnimTimer / Mathf.Max(0.05f, _attackAnimDuration)) * Mathf.PI);
                    if (ClassDef.Id == ClassId.Templar || ClassDef.Id == ClassId.Warlord || ClassDef.Id == ClassId.Priest)
                    {
                        _rig.RightArm.localRotation = _rig.RightArmRestRot * Quaternion.Euler(25f * swing, -105f * swing, 0f);
                    }
                    else if (ClassDef.Id == ClassId.Bandit)
                    {
                        _rig.RightArm.localRotation = _rig.RightArmRestRot * Quaternion.Euler(35f * swing, -70f * swing, 0f);
                        _rig.LeftArm.localRotation = _rig.LeftArmRestRot * Quaternion.Euler(35f * swing, 70f * swing, 0f);
                    }
                    else
                    {
                        _rig.RightArm.localRotation = _rig.RightArmRestRot * Quaternion.Euler(38f * swing, 0f, 0f);
                    }
                }
                else if (_castTimer > 0f && (ClassDef.Id == ClassId.Priest || ClassDef.Id == ClassId.Witch || ClassDef.Id == ClassId.Bandit))
                {
                    float cast = Mathf.Sin(Mathf.PI * _castTimer / CastDuration);
                    bool ambush = ClassDef.Id == ClassId.Bandit;
                    var right = ambush ? new Vector3(-45, -60, 0) : ClassDef.Id == ClassId.Priest
                        ? new Vector3(54, -30, 0) : new Vector3(-20, 0, -56);
                    var left = ambush ? new Vector3(-45, 60, 0) : new Vector3(-60, 0, 0);
                    _rig.RightArm.localRotation = _rig.RightArmRestRot * Quaternion.Euler(right * cast);
                    _rig.LeftArm.localRotation = _rig.LeftArmRestRot * Quaternion.Euler(left * cast);
                }
                else if (_isDrawingBow && ClassDef.Id == ClassId.Ranger)
                {
                    float pull = ChargeNormalized;
                    _rig.RightArm.localPosition = _rig.RightArmRestPos + new Vector3(0f, 0f, -0.26f * pull);
                    _rig.RightArm.localRotation = _rig.RightArmRestRot;
                    _rig.LeftArm.localRotation = _rig.LeftArmRestRot;
                }
                else if (swimming)
                {
                    float sweep = 20f * Mathf.Sin(_walkAnimPhase);
                    _rig.RightArm.localPosition = _rig.RightArmRestPos;
                    _rig.RightArm.localRotation = _rig.RightArmRestRot * Quaternion.Euler(-42f - swimReach, 0f, 42f - sweep);
                    _rig.LeftArm.localRotation = _rig.LeftArmRestRot * Quaternion.Euler(-42f + swimReach, 0f, -42f - sweep);
                }
                else
                {
                    _rig.RightArm.localPosition = Vector3.Lerp(_rig.RightArm.localPosition, _rig.RightArmRestPos, dt * 14f);
                    _rig.RightArm.localRotation = Quaternion.Slerp(_rig.RightArm.localRotation, _rig.RightArmRestRot, dt * 14f);
                    _rig.LeftArm.localRotation = Quaternion.Slerp(_rig.LeftArm.localRotation, _rig.LeftArmRestRot, dt * 14f);
                }

                if (_rig.NockedArrow != null)
                {
                    _rig.NockedArrow.SetActive(_primaryCooldownTimer <= 0.1f);
                    float pull = _isDrawingBow ? -0.32f * ChargeNormalized : 0f;
                    _rig.NockedArrow.transform.localPosition = _rig.ArrowRestPos + Vector3.forward * pull;
                }
            }

            if (_aimLine != null)
            {
                _aimLine.SetActive(_isDrawingBow && ClassDef.Archetype == AttackArchetype.RangedBow);
                if (_isDrawingBow)
                {
                    float len = Mathf.Lerp(2.2f, 7.0f, ChargeNormalized);
                    float floorOffsetY = _groundY - _posY;
                    _aimLine.transform.localScale = new Vector3(0.11f * FighterScale, 0.04f, len);
                    _aimLine.transform.localPosition = new Vector3(0f, floorOffsetY + 0.12f * FighterScale, len * 0.5f + 0.55f * FighterScale);
                }
            }

            if (_chargeRing != null)
            {
                _chargeRing.SetActive(_isDrawingBow && ClassDef.Archetype == AttackArchetype.RangedBow);
                if (_isDrawingBow)
                {
                    float r = Mathf.Lerp(1.25f, 2.05f, ChargeNormalized) * FighterScale;
                    _chargeRing.transform.localPosition = new Vector3(0f, _groundY - _posY + 0.07f, 0f);
                    _chargeRing.transform.localScale = new Vector3(r, 0.03f, r);
                }
            }

            if (_aegisVisual != null) _aegisVisual.SetActive(HasAegisWard);
            if (_shadowMistVisual != null) _shadowMistVisual.SetActive(IsStealthed);
            if (_empoweredAura != null)
            {
                _empoweredAura.SetActive(IsAmbushReady);
                _empoweredAura.transform.localPosition = new Vector3(0f, _groundY - _posY + 0.09f, 0f);
            }
        }

        public void GrantRoundBlessing(RelicBlessingType blessing)
        {
            ActiveBlessing = blessing;
            FloatingTextOverlay.Spawn(transform.position, RelicShrine.GetBlessingDisplayName(blessing) + "!", Color.yellow, 1.25f);
        }

        public void RecordDeflect()
        {
            (_input as Net.PhoneInput)?.Haptic("deflect");
            MatchManager.Instance?.RecordDeflect(SlotIndex);
        }

        public bool TryDeflectProjectile(CombatProjectile incoming)
        {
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

        public void ApplyKnockback(Vector3 impulse)
        {
            impulse.y = 0f;
            _knockbackVel += impulse;
        }

        public void ReceiveLethalHit(FighterController attacker, Vector3 hitDir, string sourceLabel)
        {
            ReceiveHit(attacker, hitDir, MaxHealth, sourceLabel, isLethalOneShot: true);
        }

        public void ReceiveHit(FighterController attacker, Vector3 hitDir, int damage, string sourceLabel, bool isLethalOneShot = false)
        {
            if (!IsAlive || IsInvulnerable) return;
            if (attacker != null && attacker.IsProtectedAlly(this)) return;

            if (HasAegisWard)
            {
                ConsumeWardOrShield();
                VisualFactory.SpawnRingPulse(transform.position, new Color(1f, 0.85f, 0.2f, 0.85f), 0.5f, Tuning.abilityRadius, 0.3f);
                FloatingTextOverlay.Spawn(transform.position, "AEGIS BLOCK!", new Color(1f, 0.85f, 0.25f));
                SoundFX.Play(SfxType.Clash, 0.9f);
                CameraRig.Instance?.AddShake(0.55f, 0.12f);
                return;
            }

            int appliedDmg = isLethalOneShot ? CurrentHealth : Mathf.Max(1, damage);
            CurrentHealth = Mathf.Max(0, CurrentHealth - appliedDmg);

            SoundFX.Voice(ClassDef.Id, CurrentHealth > 0 ? "Hurt" : "Death", transform.position.x);
            (_input as Net.PhoneInput)?.Haptic(CurrentHealth > 0 ? "hit" : "ko");
            if (CurrentHealth > 0)
            {
                _invulnTimer = Mathf.Max(_invulnTimer, ConfigManager.Current.combat.hitInvulnDuration);
                ApplyKnockback(hitDir.normalized * (ConfigManager.Current.movement.knockbackForce * 0.75f));
                TriggerHitFlash();

                string dmgText = appliedDmg >= 2 ? $"CRIT -{appliedDmg}!" : $"-{appliedDmg}";
                Color dmgCol = appliedDmg >= 2 ? new Color(1f, 0.88f, 0.25f) : new Color(1f, 0.42f, 0.35f);
                FloatingTextOverlay.Spawn(transform.position, dmgText, dmgCol, 0.85f);
                VisualFactory.SpawnBurst(transform.position + Vector3.up * (0.85f * FighterScale), ClassDef.AccentColor, 10, 7f, 0.28f, 0.16f);
                SoundFX.Play(SfxType.HitDamage, 0.88f);
                CameraRig.Instance?.AddShake(0.45f, 0.10f);
                MatchManager.Instance?.TriggerHitStop(0.55f);
                return;
            }

            DefeatEffect.Spawn(transform, ClassDef, FighterScale);
            IsAlive = false;
            _isDrawingBow = false;
            if (_aimLine != null) _aimLine.SetActive(false);
            if (_chargeRing != null) _chargeRing.SetActive(false);
            if (_aegisVisual != null) _aegisVisual.SetActive(false);
            if (_shadowMistVisual != null) _shadowMistVisual.SetActive(false);
            if (_empoweredAura != null) _empoweredAura.SetActive(false);
            if (_mouseReticle != null) _mouseReticle.SetActive(false);

            if (isLethalOneShot && attacker != null && attacker.ClassDef.IsMelee)
            {
                FloatingTextOverlay.Spawn(transform.position, "1-SHOT KO!", new Color(1f, 0.85f, 0.25f), 1.05f);
            }

            VisualFactory.SpawnBurst(transform.position + Vector3.up * (0.9f * FighterScale), ClassDef.PrimaryColor, 20, 11f, 0.48f, 0.24f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(ClassDef.AccentColor.r, ClassDef.AccentColor.g, ClassDef.AccentColor.b, 0.8f), 0.3f, 2.4f, 0.3f);
            SoundFX.Play(SfxType.Kill, 1.0f);
            CameraRig.Instance?.AddShake(1.05f, 0.2f);
            MatchManager.Instance?.TriggerHitStop(1.0f);

            if (_visualRoot != null) _visualRoot.SetActive(false);
            if (_groundShadow != null) _groundShadow.SetActive(false);
            if (_cc != null) _cc.enabled = false;

            MatchManager.Instance?.OnFighterEliminated(this, attacker, sourceLabel);
        }

        private void TriggerHitFlash()
        {
            _hitFlashTimer = 0.14f;
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_Flash")) mat.SetFloat("_Flash", 1f);
                Color flash = Color.white;
                mat.color = flash;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", flash);
            }
        }

        private void RestoreMaterialColors()
        {
            for (int i = 0; i < _instanceMaterials.Count && i < _originalColors.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                if (mat.HasProperty("_Flash")) mat.SetFloat("_Flash", 0f);
                Color c = _originalColors[i];
                if (IsStealthed) c.a = 0.28f;
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }
        }

        private void ConsumeWardOrShield()
        {
            if (_aegisTimer > 0f) _aegisTimer = 0f;
            else if (_shieldCharges > 0) _shieldCharges--;
        }

        public void GrantAegisWard(float duration) => _aegisTimer = Mathf.Max(_aegisTimer, duration);

        public void GrantHaste(float duration, float multiplier = 1.33f)
        {
            _hasteTimer = duration;
            _hasteMultiplier = multiplier;
        }

        public void LaunchFromRune()
        {
            _velY = JumpVelocity * 1.18f;
            _isAirborne = _isFlipping = true;
            _flipProgress = _coyoteTimer = 0f;
            ApplyKnockback(_facing * 17f);
        }

        public void Recharge(float fraction) => _abilityCooldownTimer *= 1f - fraction;

        public void Heal() => CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + 1);

        public void ActivateStealth(float duration)
        {
            _stealthTimer = duration;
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

            for (int i = 0; i < _instanceMaterials.Count && i < _originalColors.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                Color c = _originalColors[i];
                c.a = stealthed ? 0.28f : 1f;
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }
        }

        public void ApplySlow(float factor, float duration)
        {
            bool wasSlowed = _slowTimer > 0f;
            _slowFactor = Mathf.Clamp(factor, 0.15f, 1f);
            _slowTimer = Mathf.Max(_slowTimer, duration);

            if (!wasSlowed && _snarePopupCooldown <= 0f)
            {
                _snarePopupCooldown = 1.4f;
                FloatingTextOverlay.Spawn(transform.position, "SNARED!", new Color(0.42f, 0.95f, 0.45f), 0.75f);
                VisualFactory.SpawnRingPulse(transform.position, new Color(0.32f, 0.92f, 0.38f, 0.7f), 0.25f * FighterScale, 1.15f * FighterScale, 0.28f);
            }
        }

        public void TeleportTo(Vector3 targetPos)
        {
            if (_cc == null) return;
            float destY = ArenaBuilder.Instance != null ? ArenaBuilder.Instance.SampleGroundElevation(targetPos.x, targetPos.z, 10f) : 0f;
            _posY = destY;
            _groundY = destY;
            _velY = 0f;
            _isAirborne = false;
            _isFlipping = false;
            _flipProgress = 0f;
            _cc.enabled = false;
            transform.position = new Vector3(targetPos.x, destY, targetPos.z);
            _cc.enabled = true;
            _invulnTimer = Mathf.Max(_invulnTimer, 0.22f);
        }

        private void OnDestroy()
        {
            if (_mouseReticle != null) Destroy(_mouseReticle);
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                if (_instanceMaterials[i] != null) Destroy(_instanceMaterials[i]);
            }
        }
    }
}
