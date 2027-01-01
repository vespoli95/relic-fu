using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;

namespace RelicRumble.Combat
{
    /// <summary>
    /// Controls a player or AI bot fighter with class-specific basic attacks (no boomerangs!):
    /// - Templar cleaves, Bandit ambushes from stealth, and Priest sweeps with a mace.
    /// - Ranged fighters use arrows, fireballs, homing bolts and ice lances.
    /// - Full articulated 3D character rig, PC mouse-cursor aiming, class abilities, and relics.
    /// </summary>
    public partial class FighterController : MonoBehaviour
    {
        private const float JumpVelocity = 12.8f;
        private const float JumpGravity = 42.0f;
        private const float FlipDuration = 0.48f;
        /// <summary>How close walls and other fighters get to the middle of one, before its scale.</summary>
        internal const float BodyRadius = 0.62f;

        public int SlotIndex { get; private set; }
        public int TeamIndex { get; private set; } = -1; // -1 = Free-For-All, 0 = Gold Team, 1 = Azure Team
        public string DisplayName { get; private set; }
        public bool IsBot { get; private set; }
        public ClassDefinition ClassDef { get; private set; }
        public ClassTuning Tuning => ConfigManager.Current.GetClassTuning(ClassDef.Id);

        public int MaxHealth { get; private set; } = 5;
        public int CurrentHealth { get; private set; } = 5;
        public bool IsAlive { get; private set; } = true;
        public float FighterScale { get; private set; } = 1f;
        /// <summary>The fast start of a leap.</summary>
        public bool IsDashing => _dashTimer > 0f;
        public bool IsAirborne => _isAirborne;
        public bool IsInvulnerable => _invulnTimer > 0f;
        public bool IsStealthed => _stealthTimer > 0f;
        public bool IsAmbushReady => ClassDef.Id == ClassId.Bandit && IsStealthed;
        public bool HasAegisWard => _aegisTimer > 0f || _shieldCharges > 0;
        public bool HasCursorTarget { get; private set; }
        public Vector3 CursorTargetWorldPos { get; private set; }

        public float DashCooldownNormalized => Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.01f, ConfigManager.Current.movement.dashRecoveryDelay));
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
        private Vector3 _facing = Vector3.back;

        private bool _isDrawingBow;
        private float _bowChargeTime;
        private float _primaryCooldownTimer;
        private float _lastPrimaryCooldownMax = 0.5f;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _invulnTimer;
        private Vector3 _dashDir;
        private float _leapSpeed;

        private float _abilityCooldownTimer;
        public bool IsSwimming => !IsDashing && !_isAirborne && _groundY <= 0.06f &&
            ArenaBuilder.Instance != null && ArenaBuilder.Instance.IsInMoat(transform.position);

        private float _walkAnimPhase;
        private int _jumpVariant;
        private bool _alternateStrike;
        private static readonly string[] Jumps = { "Jump0", "Jump1", "Jump2" };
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
        private float _leapBufferTimer;

        // Class buff / debuff timers
        private float _aegisTimer;
        private int _shieldCharges;
        private float _stealthTimer;
        private float _hasteTimer, _hasteMultiplier;
        private float _castTimer;
        private const float CastDuration = 0.4f;
        public const int AmbushDamage = 5;
        public const float KnockbackDeceleration = 28f;
        // Every slow that is still running: its strength and the seconds left. The strongest one counts.
        private readonly List<Vector2> _slows = new();
        private float _slowFactor = 1f;
        private float _snarePopupCooldown;

        // Visual refs
        private GameObject _visualRoot;
        private GameObject _aimLine;
        private GameObject _chargeRing;
        private InkRing _aimDashes, _chargeMark;
        private Material[] _teamPaints;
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

            MaxHealth = Mathf.Clamp(ConfigManager.Current.combat.fighterMaxHealth, 1, 12);
            CurrentHealth = MaxHealth;

            gameObject.layer = 2; // IgnoreRaycast so arena obstacles stay cleanly on layer 0
            transform.position = new Vector3(spawnPos.x, 0f, spawnPos.z);
            transform.rotation = Quaternion.LookRotation(_facing);

            _cc = gameObject.AddComponent<CharacterController>();
            _cc.slopeLimit = 45f;
            _cc.skinWidth = 0.05f; // It comes on top of the radius. Any wider, and nobody fits between the closest props.

            BuildFighterVisuals();
            ApplyFighterScale(ConfigManager.Current.arena.fighterScale);

            _abilityRunner = gameObject.AddComponent<ClassAbilityRunner>();
            _abilityRunner.Initialize(this);

            _shieldCharges = Mathf.Max(0, Tuning.startingShieldCharges);
            IsAlive = true;
        }

        public bool IsProtectedAlly(FighterController other)
        {
            if (other == null || other == this) return false;
            if (!ConfigManager.Current.match.teamMode) return false;
            if (ConfigManager.Current.match.friendlyFire) return false;
            return TeamIndex >= 0 && TeamIndex == other.TeamIndex;
        }

        private float EffectiveAttackCooldown(float baseCd) => baseCd / Mathf.Max(0.4f, Tuning.attackSpeedMultiplier);

        private void BuildFighterVisuals()
        {
            _rig = ClassVisualBuilder.BuildCharacterMesh(transform, ClassDef, _bodyRenderers, _instanceMaterials, includeBaseRing: true);
            _visualRoot = _rig.Root;

            if (!IsBot)
            {
                var halo = CombatShapes.Ink(((Color)new Color32(255,244,194,255)).linear);
                _instanceMaterials.Add(halo);
                CombatShapes.Ring(_rig.Ground, "HumanHalo", .054f, .45f, .56f, halo);
            }
            var arrowMat = CombatShapes.Ink(ClassDef.AccentColor);
            _instanceMaterials.Add(arrowMat);
            _originalColors.Clear();
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                _originalColors.Add(_instanceMaterials[i] != null ? _instanceMaterials[i].color : Color.white);
            }

            if (TeamIndex >= 0)
            {
                Color teamCol = TeamIndex == 0 ? new Color(1f, 0.78f, 0.2f) : new Color(0.25f, 0.72f, 1f);
                // Outside the class ring, so both can be seen.
                var team = CombatShapes.Ink(teamCol.linear);
                var edge = CombatShapes.Ink(Inks.Outline.linear);
                _teamPaints = new[] { team, edge };
                CombatShapes.Ring(_rig.Ground, "TeamRingEdge", .042f, .9f, 1.14f, edge);
                CombatShapes.Ring(_rig.Ground, "TeamRing", .046f, .9f, 1.07f, team);
            }

            // Forward-facing ground chevron so aim direction is immediately clear
            var chevL = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _rig.Ground, "FacingChevronL", new Vector3(-0.15f, 0.072f, 0.92f), new Vector3(0.14f, 0.05f, 0.42f), arrowMat);
            chevL.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            var chevR = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _rig.Ground, "FacingChevronR", new Vector3(0.15f, 0.072f, 0.92f), new Vector3(0.14f, 0.05f, 0.42f), arrowMat);
            chevR.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);

            _aimDashes = InkRing.Create(transform, "BowAimLine", InkRing.Kind.Dashes, ClassDef.AccentColor, .12f, 1);
            _aimLine = _aimDashes.gameObject;
            _aimLine.SetActive(false);

            _chargeMark = InkRing.Create(transform, "BowChargeRing", InkRing.Kind.Ring, Inks.Gold, .07f, 1);
            _chargeRing = _chargeMark.gameObject;
            _chargeRing.SetActive(false);

            _aegisVisual = AbilityVisuals.CreateAegisWardRig(transform);
            _aegisVisual.SetActive(false);

            _shadowMistVisual = AbilityVisuals.CreateShadowMistRig(transform);
            _shadowMistVisual.SetActive(false);

            _empoweredAura = InkRing.Create(transform, "EmpoweredAura", InkRing.Kind.Ring, Inks.Teal, .09f, 1.1f * FighterScale).gameObject;
            _empoweredAura.SetActive(false);

            _groundShadow = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Cylinder, transform, "GroundShadow", new Vector3(0f, 0.03f, 0f), new Vector3(1.2f, 0.015f, 1.2f),
                VisualFactory.SharedTransparentMaterial(new Color(0.05f, 0.06f, 0.10f, 0.42f)));

            if (!IsBot && SlotIndex == OnlineRoom.LocalSeat)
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
                _cc.radius = BodyRadius * FighterScale;
                _cc.height = 1.65f * FighterScale;
                _cc.center = new Vector3(0f, 0.82f * FighterScale, 0f);
                _cc.stepOffset = 0.25f * FighterScale;
            }

            if (_rig?.Ground != null) _rig.Ground.localScale = Vector3.one * FighterScale;
            if (_visualRoot != null) _visualRoot.transform.localScale = Vector3.one * FighterScale;
            if (_aegisVisual != null) _aegisVisual.transform.localScale = Vector3.one * FighterScale;
            if (_shadowMistVisual != null) _shadowMistVisual.transform.localScale = Vector3.one * FighterScale;
            if (_empoweredAura != null) _empoweredAura.GetComponent<InkRing>().SetRadius(1.1f * FighterScale);
            if (_groundShadow != null) _groundShadow.transform.localScale = new Vector3(1.2f * FighterScale, 0.015f, 1.2f * FighterScale);
        }

        private void Update()
        {
            if (_puppet || _entering) return;
            if (!IsAlive || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive)
            {
                bool shown = IsAlive && _rig?.Motion != null && MatchManager.Instance != null && !MatchManager.Instance.IsFrozen;
                if (shown && MatchManager.Instance.State == MatchState.RoundOver) Celebrate(MatchManager.Instance);
                else if (shown)
                    Pose("Idle",Mathf.Repeat(Time.time*.25f+SlotIndex*.13f,1),Time.deltaTime);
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

            HandleLeapInput(frame);
            HandleAbilityInput(frame);
            HandlePrimaryAttackInput(frame, dt);
            // A thorn can knock out whoever strikes. Going on would put a body back in the way, and could count a second knockout.
            if (!IsAlive) return;
            Vector3 before = transform.position;
            UpdateMovement(frame, dt);
            if (!_isAirborne && _posY <= .01f && ArenaBuilder.Instance.OverGap(transform.position))
            {
                FallOff();
                return;
            }
            UseRelic(dt, before);
            if (IsAlive) UpdateVisualStates(dt);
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
            if (_leapBufferTimer > 0f) _leapBufferTimer -= dt;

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

            if (_slows.Count > 0)
            {
                for (int i = _slows.Count - 1; i >= 0; i--)
                {
                    _slows[i] -= new Vector2(0f, dt);
                    if (_slows[i].y <= 0f) _slows.RemoveAt(i);
                }
                UseStrongestSlow();
            }
        }

        /// <summary>
        /// One press jumps, and while moving it also dashes that way. Standing still, it goes straight up.
        /// </summary>
        private void HandleLeapInput(FighterInputFrame frame)
        {
            if (frame.LeapPressed)
                _leapBufferTimer = 0.12f;

            if (_leapBufferTimer <= 0f || _dashCooldownTimer > 0f || _dashTimer > 0f || (_isAirborne && _coyoteTimer <= 0f)) return;

            var moveCfg = ConfigManager.Current.movement;
            bool forward = frame.Move.sqrMagnitude > 0.04f;
            if (forward)
            {
                _dashDir = new Vector3(frame.Move.x, 0f, frame.Move.y).normalized;
                // Never slower than a fighter who is already running faster, such as a hidden Bandit.
                _leapSpeed = Mathf.Max(moveCfg.dashSpeed, new Vector2(_velocity.x, _velocity.z).magnitude);
                _dashTimer = moveCfg.dashDuration;
                _kicked.Clear();
            }

            _velY = JumpVelocity;
            _isAirborne = true;
            _coyoteTimer = 0f;
            _leapBufferTimer = 0f;
            _dashCooldownTimer = moveCfg.dashRecoveryDelay + (forward ? 0f : moveCfg.dashDuration);
            _invulnTimer = Mathf.Max(_invulnTimer, moveCfg.dashInvulnDuration);
            _isDrawingBow = false;
            _jumpVariant = (_jumpVariant+1)%3;
            _isFlipping = true;
            _flipProgress = 0f;

            (_input as Net.PhoneInput)?.Haptic("leap");
            VisualFactory.SpawnBurst(new Vector3(transform.position.x, _posY + 0.12f, transform.position.z), new Color(0.92f, 0.90f, 0.85f), 6, 3.8f, 0.22f, 0.11f);
            SoundFX.Play(SfxType.Jump, 0.55f);
            if (!forward) return;
            VisualFactory.SpawnBurst(transform.position + Vector3.up * (0.6f * FighterScale), ClassDef.AccentColor, 7, 5f, 0.24f, 0.14f);
            SoundFX.Play(SfxType.Dash, 0.75f);
        }

        internal float RunSpeed
        {
            get
            {
                float speed = ConfigManager.Current.movement.baseMoveSpeed * Tuning.moveSpeedMultiplier * _slowFactor;
                if (IsSwimming) speed *= 0.5f;
                if (_isDrawingBow) speed *= 0.85f;
                if (IsStealthed) speed *= 1.48f;
                if (_hasteTimer > 0f) speed *= _hasteMultiplier;
                return speed;
            }
        }

        /// <summary>How far a leap goes from takeoff to landing on flat ground, for someone who keeps running at this speed.</summary>
        internal static float LeapMeters(float runSpeed)
        {
            var cfg = ConfigManager.Current.movement;
            float air = 2f * JumpVelocity / JumpGravity, burst = Mathf.Min(cfg.dashDuration, air), top = Mathf.Max(cfg.dashSpeed, runSpeed);
            float braking = Mathf.Min((top - runSpeed) / Mathf.Max(1f, cfg.acceleration), air - burst);
            return top * burst + (top - cfg.acceleration * braking * .5f) * braking + runSpeed * (air - burst - braking);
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
                        SoundFX.Play(SfxType.IceShot, 0.72f);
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
                return reach;
            }
        }

        /// <summary>How far outside the exact shape of an attack someone still gets hit, so that close calls go to the one who attacks.</summary>
        internal static float HitMargin => ConfigManager.Current.combat.hitMargin;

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
            _alternateStrike = !_alternateStrike;
            _attackAnimDuration = heavy ? 0.32f : 0.22f;
            _attackAnimTimer = _attackAnimDuration;

            // Snappy forward lunge so melee fighters can close that final gap cleanly!
            float lungeDist = cCfg.meleeLungeDistance * (heavy ? 0.78f : 1f);
            if (empoweredLunge) lungeDist *= Tuning.abilityPower;
            _knockbackVel += _facing * (lungeDist * 7.2f);

            float halfArc = cCfg.meleeArcDegrees * (isTemplar ? 0.95f : isPriest ? 1.18f : 0.78f) * 0.5f;

            SoundFX.Voice(ClassDef.Id, "Attack", transform.position.x);
            SoundFX.Play(heavy ? SfxType.HeavySlash : SfxType.QuickSlash, 0.92f);

            Vector3 slashCenter = transform.position + _facing * (reach * 0.55f);
            Color slashCol = ClassDef.AccentColor;
            VisualFactory.SpawnBurst(slashCenter + Vector3.up * (0.85f * FighterScale), slashCol, isTemplar ? 12 : 10, 7.5f, 0.24f, 0.16f);
            VisualFactory.SpawnRingPulse(new Vector3(transform.position.x + _facing.x * (0.75f * FighterScale), _groundY, transform.position.z + _facing.z * (0.75f * FighterScale)), new Color(slashCol.r, slashCol.g, slashCol.b, 0.78f), 0.35f, reach * 0.95f, 0.22f);

            if (empoweredLunge)
            {
                CombatClip.Play("Slash", null, transform.position, _facing, new Vector3(FighterScale,FighterScale,reach*1.1f));
                FloatingTextOverlay.Spawn(transform.position, "AMBUSH!", slashCol);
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
                if (dist <= reach + HitMargin)
                {
                    float angle = dist > 0.01f ? Vector3.Angle(_facing, toOther / dist) : 0f;
                    // The same margin at the sides of the swing.
                    if (angle > halfArc + Mathf.Atan2(HitMargin, dist) * Mathf.Rad2Deg) continue;
                    if (ClassAbilityRunner.IsBlocked(transform.position, other.transform.position, FighterScale)) continue;
                    other.ReceiveHit(this, _facing, empoweredLunge ? AmbushDamage : 2, attackLabel);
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
            CombatProjectile.Spawn(this, kind, MuzzleWorldPosition, _facing, speed, range, damage, label);
        }

        public void SmashCratesInSphere(Vector3 center, float radius)
        {
            BreakableWall.HitNear(center, radius);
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
                _velocity = _dashDir * _leapSpeed;
            }
            else
            {
                Vector3 inputDir = new Vector3(frame.Move.x, 0f, frame.Move.y);
                if (inputDir.magnitude > 1f) inputDir.Normalize();

                Vector3 targetVel = inputDir * RunSpeed;
                _velocity = Vector3.MoveTowards(_velocity, targetVel, moveCfg.acceleration * dt);
            }

            _knockbackVel = Vector3.MoveTowards(_knockbackVel, Vector3.zero, KnockbackDeceleration * dt);

            Vector3 motion = (_velocity + _knockbackVel) * dt;
            motion.y = 0f;
            _cc.Move(motion);

            Vector3 pos = transform.position;
            if (ArenaBuilder.Instance != null)
            {
                pos = ArenaBuilder.Instance.ResolveElevatedWallCollision(pos, BodyRadius * FighterScale, _posY);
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

            float speed = new Vector2(_velocity.x,_velocity.z).magnitude;
            bool moving = speed > .45f;
            string pose;
            float progress;
            if (_isFlipping || (_isAirborne && _flipProgress<1))
            {
                _flipProgress = Mathf.Min(1,_flipProgress+dt/FlipDuration);
                if (_flipProgress>=1) _isFlipping = false;
                pose = Jumps[_jumpVariant];
                progress = _flipProgress;
            }
            else if (_attackAnimTimer>0)
            {
                pose = _alternateStrike ? "Attack-1" : "Attack1";
                progress = 1-_attackAnimTimer/Mathf.Max(.05f,_attackAnimDuration);
            }
            else if (_castTimer>0)
            {
                pose = "Cast";
                progress = 1-_castTimer/CastDuration;
            }
            else if (_isDrawingBow && ClassDef.Id==ClassId.Ranger)
            {
                pose = "Draw";
                progress = ChargeNormalized;
            }
            else if (IsDashing)
            {
                pose = "Dash";
                progress = 1-_dashTimer/Mathf.Max(.01f,ConfigManager.Current.movement.dashDuration);
            }
            else if (IsSwimming)
            {
                _walkAnimPhase += dt*(moving ? 6 : 3);
                pose = moving ? "Swim" : "Float";
                progress = Mathf.Repeat(_walkAnimPhase/(2*Mathf.PI),1);
            }
            else if (moving && !_isAirborne)
            {
                _walkAnimPhase += dt*(9.5f+speed*.5f);
                pose = IsAmbushReady ? "Ambush" : "Run";
                progress = Mathf.Repeat(_walkAnimPhase*_rig.Motion.Stride/(2*Mathf.PI),1);
            }
            else
            {
                pose = "Idle";
                progress = Mathf.Repeat(Time.time*.25f+SlotIndex*.13f,1);
            }
            ShowBody(pose,progress,dt);
        }

        private void ShowBody(string pose, float progress, float dt)
        {
            _rig.Ground.localPosition = Vector3.up * (_groundY - _posY);
            _rig.Ground.gameObject.SetActive(IsAlive && !(IsBot && IsStealthed));
            if (_groundShadow != null)
            {
                float airHeight = Mathf.Max(0f, _posY - _groundY);
                float shScale = Mathf.Max(0.52f, 1f - airHeight * 0.22f) * FighterScale * 1.2f;
                _groundShadow.transform.localPosition = new Vector3(0f, _groundY - _posY + 0.03f, 0f);
                _groundShadow.transform.localScale = new Vector3(shScale, 0.015f, shScale);
                _groundShadow.SetActive(IsAlive);
            }
            Pose(pose,progress,dt);
            if (_rig.NockedArrow != null) _rig.NockedArrow.SetActive(_primaryCooldownTimer<=.1f);

            if (_aimLine != null)
            {
                _aimLine.SetActive(_isDrawingBow && ClassDef.Archetype == AttackArchetype.RangedBow);
                if (_isDrawingBow)
                {
                    float len = Mathf.Lerp(2.2f, 7.0f, ChargeNormalized);
                    float floorOffsetY = _groundY - _posY;
                    _aimDashes.SetLength(len);
                    _aimLine.transform.localPosition = new Vector3(0f, floorOffsetY + 0.12f * FighterScale, 0.55f * FighterScale);
                }
            }

            if (_chargeRing != null)
            {
                _chargeRing.SetActive(_isDrawingBow && ClassDef.Archetype == AttackArchetype.RangedBow);
                if (_isDrawingBow)
                {
                    _chargeMark.SetRadius(Mathf.Lerp(1.1f, 1.6f, ChargeNormalized) * FighterScale);
                    _chargeRing.transform.localPosition = new Vector3(0f, _groundY - _posY + 0.07f, 0f);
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

        public void RecordDeflect()
        {
            (_input as Net.PhoneInput)?.Haptic("deflect");
            MatchManager.Instance?.RecordDeflect(SlotIndex);
        }

        public bool TryDeflectProjectile(CombatProjectile incoming)
        {
            if (_puppet) return false;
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
            if (_puppet) return;
            impulse.y = 0f;
            _knockbackVel += impulse;
        }

        public void ReceiveLethalHit(FighterController attacker, Vector3 hitDir, string sourceLabel)
        {
            ReceiveHit(attacker, hitDir, MaxHealth, sourceLabel, isLethalOneShot: true);
        }

        public void ReceiveHit(FighterController attacker, Vector3 hitDir, int damage, string sourceLabel, bool isLethalOneShot = false)
        {
            if (_puppet || !IsAlive || IsInvulnerable) return;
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
            // The Golden Skull saves its fighter once, but not from sudden death.
            bool saved = !isLethalOneShot && appliedDmg >= CurrentHealth && ActiveRelic == RelicKind.GoldenSkull;
            _lastHitBy = attacker;
            _lastHitTime = Time.time;
            CurrentHealth = saved ? Mathf.Clamp(RelicRules.skullHealth, 1, MaxHealth) : Mathf.Max(0, CurrentHealth - appliedDmg);

            SoundFX.Voice(ClassDef.Id, CurrentHealth > 0 ? "Hurt" : "Death", transform.position.x);
            (_input as Net.PhoneInput)?.Haptic(CurrentHealth > 0 ? "hit" : "ko");
            if (CurrentHealth > 0)
            {
                _invulnTimer = Mathf.Max(_invulnTimer, ConfigManager.Current.combat.hitInvulnDuration);
                ApplyKnockback(hitDir.normalized * (attacker != null ? attacker.HitPush : ConfigManager.Current.movement.knockbackForce * 0.75f));
                TriggerHitFlash();

                string dmgText = $"-{appliedDmg}";
                Color dmgCol = appliedDmg >= 2 ? new Color(1f, 0.88f, 0.25f) : new Color(1f, 0.42f, 0.35f);
                if (saved) BreakSkull();
                else FloatingTextOverlay.Spawn(transform.position, dmgText, dmgCol, 0.85f);
                VisualFactory.SpawnBurst(transform.position + Vector3.up * (0.85f * FighterScale), ClassDef.AccentColor, 10, 7f, 0.28f, 0.16f);
                SoundFX.Play(SfxType.HitDamage, 0.88f);
                CameraRig.Instance?.AddShake(0.45f, 0.10f);
                MatchManager.Instance?.TriggerHitStop(0.55f);
                if (attacker != null && attacker != this) attacker.OnHitLanded(this);
                PrickBack(attacker);
                return;
            }

            CombatClip.Play(((int)ClassDef.Id).ToString(),transform,transform.position,hitDir,Vector3.one*FighterScale);
            IsAlive = false;
            _isDrawingBow = false;
            HideBody();

            SoundFX.Play(SfxType.Kill, 1.0f);
            CameraRig.Instance?.AddShake(1.05f, 0.2f);
            MatchManager.Instance?.TriggerHitStop(1.0f);

            if (attacker != null && attacker != this) attacker.OnHitLanded(this);
            DropRelic();
            MatchManager.Instance?.OnFighterEliminated(this, attacker, sourceLabel);
        }

        private FighterController _lastHitBy;
        private float _lastHitTime;
        private bool _fell;
        internal bool Falling { get; private set; }

        // Crossing an open edge is a knockout even during the invulnerability after a hit.
        private void FallOff()
        {
            var arena = ArenaBuilder.Instance;
            CurrentHealth = 0;
            IsAlive = false;
            _isDrawingBow = false;
            _fell = true;
            DropRelic();
            SoundFX.Voice(ClassDef.Id, "Death", transform.position.x);
            SoundFX.Play(SfxType.Kill, 1f);
            (_input as Net.PhoneInput)?.Haptic("ko");
            var attacker = Time.time - _lastHitTime <= 1.25f ? _lastHitBy : null;
            MatchManager.Instance.OnFighterEliminated(this, attacker, arena.CurrentArenaName);
            StartCoroutine(FallAway(arena.Fall));
        }

        // Move only the rig. The recorded knockout position stays fixed for late network frames.
        private System.Collections.IEnumerator FallAway(FallKind kind)
        {
            HideBody();
            RestoreMaterialColors();
            _stealthTimer = 0;
            SetStealthVisual(false);
            var body = _visualRoot.transform;
            _visualRoot.SetActive(true);
            Falling = true;
            bool river = kind == FallKind.Current;
            var start = transform.position;
            float channel = Mathf.Sign(start.x) * ArenaBuilder.Width * .18f;
            float length = start.z + ArenaBuilder.Depth * .5f + 5f;
            float duration = river ? Mathf.Clamp(length / 19f, .85f, 1.55f) : 1f;
            float foam = 0f;
            if (river) VisualFactory.SpawnBurst(start, Inks.Ice, 14, 5f, .35f, .14f);
            else VisualFactory.SpawnBurst(start + Vector3.up * .6f, Inks.Gold, 12, 3.5f, .5f, .13f);
            for (float elapsed = 0; elapsed < duration;)
            {
                yield return null;
                if (MatchManager.Instance.IsFrozen) continue;
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / duration);
                var at = start;
                if (river)
                {
                    at.x = Mathf.Lerp(start.x, channel, Mathf.SmoothStep(0, 1, t * 4)) + .21f * Mathf.Sin(t * 16);
                    at.z -= length * t * (.55f + .45f * t);
                    // Dip below the planks and rise again in the next open stretch.
                    at.y = ArenaBuilder.Instance.OverGap(at) ? -.19f + .13f * Mathf.Sin(t * 23) : -1.6f;
                    if (elapsed >= foam && ArenaBuilder.Instance.OverGap(at))
                    {
                        VisualFactory.SpawnBurst(at + Vector3.forward * .64f + Vector3.up * .23f, Inks.Ice, 6, 3f, .25f, .14f);
                        foam = elapsed + .055f;
                    }
                }
                else
                {
                    at.y += t * (1.6f - t * 6f);
                    body.localScale = Vector3.one * FighterScale * (1f - t * t);
                }
                Pose(river ? "Swim" : "Jump2", Mathf.Repeat(t * 3, 1), dt);
                body.position = at;
                body.rotation = Quaternion.Euler(river ? 5 : t * 300, 180 + 180 * t, 32 * Mathf.Sin(t * 12));
            }
            _visualRoot.SetActive(false);
            Falling = false;
        }

        private void HideBody()
        {
            if (_aimLine != null) _aimLine.SetActive(false);
            if (_chargeRing != null) _chargeRing.SetActive(false);
            if (_aegisVisual != null) _aegisVisual.SetActive(false);
            if (_shadowMistVisual != null) _shadowMistVisual.SetActive(false);
            if (_empoweredAura != null) _empoweredAura.SetActive(false);
            if (_mouseReticle != null) _mouseReticle.SetActive(false);
            if (_visualRoot != null) _visualRoot.SetActive(false);
            _rig.Ground.gameObject.SetActive(false);
            if (_groundShadow != null) _groundShadow.SetActive(false);
            if (_cc != null) _cc.enabled = false;
        }

        private void TriggerHitFlash()
        {
            _hitFlashTimer = 0.14f;
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                // Reduced flashing only lightens the fighter a little.
                bool calm = PersonalSettings.Current.reducedFlashing;
                mat.SetFloat("_Flash", calm ? .25f : 1f);
                if (!calm) mat.color = Color.white;
            }
        }

        private void RestoreMaterialColors()
        {
            for (int i = 0; i < _instanceMaterials.Count && i < _originalColors.Count; i++)
            {
                var mat = _instanceMaterials[i];
                if (mat == null) continue;
                mat.SetFloat("_Flash", 0f);
                Color c = _originalColors[i];
                if (IsStealthed) c.a = 0.28f;
                mat.color = c;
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

        public void Recharge(float fraction) => _abilityCooldownTimer *= 1f - fraction;

        public void Heal() => CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + 1);

        public void ActivateStealth(float duration)
        {
            if (_puppet) return;
            _stealthTimer = duration;
            SetStealthVisual(true);
        }

        public void BreakStealth()
        {
            if (_puppet) return;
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
            }
        }

        public void ApplySlow(float factor, float duration)
        {
            if (_puppet) return;
            bool wasSlowed = _slows.Count > 0;
            factor = Mathf.Clamp(factor, 0.15f, 1f);
            int same = _slows.FindIndex(slow => slow.x == factor);
            if (same < 0) _slows.Add(new Vector2(factor, duration));
            else _slows[same] = new Vector2(factor, Mathf.Max(_slows[same].y, duration));
            UseStrongestSlow();

            if (!wasSlowed && _snarePopupCooldown <= 0f)
            {
                _snarePopupCooldown = 1.4f;
                FloatingTextOverlay.Spawn(transform.position, "SNARED!", new Color(0.42f, 0.95f, 0.45f), 0.75f);
                VisualFactory.SpawnRingPulse(transform.position, new Color(0.32f, 0.92f, 0.38f, 0.7f), 0.25f * FighterScale, 1.15f * FighterScale, 0.28f);
            }
        }

        private void UseStrongestSlow()
        {
            _slowFactor = 1f;
            foreach (var slow in _slows) _slowFactor = Mathf.Min(_slowFactor, slow.x);
        }

        public void TeleportTo(Vector3 targetPos)
        {
            if (_puppet || _cc == null) return;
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
            if (_teamPaints != null) foreach (var paint in _teamPaints) Destroy(paint);
            for (int i = 0; i < _instanceMaterials.Count; i++)
            {
                if (_instanceMaterials[i] != null) Destroy(_instanceMaterials[i]);
            }
        }
    }
}
