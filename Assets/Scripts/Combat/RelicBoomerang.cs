using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Combat
{
    public enum BoomerangState
    {
        Held,
        FlyingOut,
        Hovering,
        Returning,
        Grounded
    }

    /// <summary>
    /// Boomerang Fu-inspired mystical relic weapon:
    /// - Chargeable throw with curving flight
    /// - Ricochets off walls/pillars (or phases through pillars with Phantom Blade!)
    /// - Shatters DestructibleCrates
    /// - Mid-air clash with rival boomerangs
    /// - Recallable on demand, slicing anyone on the return path
    /// - Deflectable by Melee Slash or Templar's Aegis Ward
    /// - Supports Split Relic clones & Giant Relic oversized blades!
    /// </summary>
    public class RelicBoomerang : MonoBehaviour
    {
        private static readonly List<RelicBoomerang> _allActive = new List<RelicBoomerang>();

        public FighterController Owner { get; private set; }
        public FighterController LethalAttacker { get; private set; }
        public BoomerangState State { get; private set; } = BoomerangState.Held;
        public Vector3 Velocity => _velocity;
        public bool IsAirborne => State == BoomerangState.FlyingOut || State == BoomerangState.Hovering || State == BoomerangState.Returning;
        public bool IsIgnited => _ignitedTimer > 0f;
        public bool IsSplitClone { get; set; }

        private Vector3 _velocity;
        private float _stateTimer;
        private int _bouncesUsed;
        private float _curveSign = 1f;
        private float _ignitedTimer;
        private float _emberDropCooldown;
        private float _clashCooldown;
        private Transform _visualRoot;
        private TrailRenderer _trail;
        private Color _accentColor;
        private GameObject _flameAura;

        public void Initialize(FighterController owner, ClassDefinition classDef, bool isSplitClone = false)
        {
            Owner = owner;
            LethalAttacker = owner;
            IsSplitClone = isSplitClone;
            _accentColor = classDef.AccentColor;
            BuildWeaponMesh(classDef);
            if (!isSplitClone)
            {
                AttachToOwnerHand();
            }
        }

        private void OnEnable()
        {
            if (!_allActive.Contains(this)) _allActive.Add(this);
        }

        private void OnDisable()
        {
            _allActive.Remove(this);
        }

        private void BuildWeaponMesh(ClassDefinition classDef)
        {
            _visualRoot = new GameObject("WeaponVisual").transform;
            _visualRoot.SetParent(transform, false);

            var primaryMat = VisualFactory.CreateLitMaterial(classDef.AccentColor, 0.55f, 0.75f, classDef.AccentColor * 0.55f);
            var metalMat = VisualFactory.CreateLitMaterial(new Color(0.84f, 0.87f, 0.92f), 0.75f, 0.85f);

            switch (classDef.Id)
            {
                case ClassId.Templar:
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _visualRoot, "ChakramRing", Vector3.zero, new Vector3(0.95f, 0.08f, 0.95f), primaryMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, _visualRoot, "ChakramCore", Vector3.zero, new Vector3(0.45f, 0.11f, 0.45f), metalMat);
                    break;

                case ClassId.Druid:
                    var blade1 = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "SickleArcA", new Vector3(0.28f, 0f, 0.12f), new Vector3(0.75f, 0.08f, 0.22f), primaryMat);
                    blade1.transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
                    var blade2 = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "SickleArcB", new Vector3(-0.22f, 0f, 0.22f), new Vector3(0.65f, 0.08f, 0.2f), metalMat);
                    blade2.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
                    break;

                case ClassId.Necromancer:
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "ScytheHaft", Vector3.zero, new Vector3(0.14f, 0.1f, 1.1f), primaryMat);
                    var scytheBlade = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "ScytheBlade", new Vector3(0.32f, 0f, 0.42f), new Vector3(0.72f, 0.08f, 0.24f), metalMat);
                    scytheBlade.transform.localRotation = Quaternion.Euler(0f, -22f, 0f);
                    break;

                case ClassId.Pyromancer:
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "GlaiveWingA", Vector3.zero, new Vector3(1.15f, 0.08f, 0.22f), primaryMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "GlaiveWingB", Vector3.zero, new Vector3(0.22f, 0.08f, 1.15f), primaryMat);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _visualRoot, "EmberGem", Vector3.zero, Vector3.one * 0.34f, VisualFactory.CreateLitMaterial(Color.yellow, 0.2f, 0.8f, Color.yellow * 1.6f));
                    break;

                default:
                    var wingL = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "CrescentL", new Vector3(-0.26f, 0f, 0.14f), new Vector3(0.68f, 0.07f, 0.18f), metalMat);
                    wingL.transform.localRotation = Quaternion.Euler(0f, -32f, 0f);
                    var wingR = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "CrescentR", new Vector3(0.26f, 0f, 0.14f), new Vector3(0.68f, 0.07f, 0.18f), primaryMat);
                    wingR.transform.localRotation = Quaternion.Euler(0f, 32f, 0f);
                    break;
            }

            _flameAura = VisualFactory.CreatePrimitiveVisual(
                PrimitiveType.Sphere, _visualRoot, "FlameAura", Vector3.zero, Vector3.one * 1.2f,
                VisualFactory.CreateTransparentMaterial(new Color(1f, 0.42f, 0.08f, 0.45f)));
            _flameAura.SetActive(false);

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.24f;
            _trail.startWidth = 0.42f;
            _trail.endWidth = 0.04f;
            _trail.material = VisualFactory.CreateTransparentMaterial(new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.65f));
            _trail.emitting = false;
        }

        public void AttachToOwnerHand()
        {
            if (IsSplitClone)
            {
                Destroy(gameObject);
                return;
            }

            State = BoomerangState.Held;
            LethalAttacker = Owner;
            _velocity = Vector3.zero;
            _bouncesUsed = 0;
            if (_trail != null)
            {
                _trail.Clear();
                _trail.emitting = false;
            }

            if (Owner != null)
            {
                transform.SetParent(Owner.WeaponHoldAnchor, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
        }

        public void Throw(Vector3 origin, Vector3 direction, float chargeRatio, float speedMultiplier, float curveSignOverride = 0f)
        {
            var cfg = ConfigManager.Current.boomerang;
            transform.SetParent(null, true);
            transform.position = new Vector3(origin.x, 0.85f, origin.z);

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            direction.Normalize();

            float speed = Mathf.Lerp(cfg.minThrowSpeed, cfg.maxThrowSpeed, Mathf.Clamp01(chargeRatio)) * speedMultiplier;
            _velocity = direction * speed;
            _stateTimer = cfg.flightDuration * Mathf.Lerp(0.75f, 1.2f, chargeRatio);
            _bouncesUsed = 0;
            _curveSign = Mathf.Abs(curveSignOverride) > 0.1f ? Mathf.Sign(curveSignOverride) : ((Random.value > 0.5f) ? 1f : -1f);
            LethalAttacker = Owner;
            State = BoomerangState.FlyingOut;

            if (_trail != null)
            {
                _trail.Clear();
                _trail.emitting = true;
            }
        }

        public void TriggerRecall()
        {
            if (State == BoomerangState.Held) return;
            State = BoomerangState.Returning;
            LethalAttacker = Owner;
            if (_trail != null) _trail.emitting = true;
        }

        public void Deflect(FighterController deflector, Vector3 reflectDir, float speedBoost = 1.25f)
        {
            reflectDir.y = 0f;
            if (reflectDir.sqrMagnitude < 0.001f) reflectDir = -_velocity.normalized;
            reflectDir.Normalize();

            float newSpeed = Mathf.Max(_velocity.magnitude * speedBoost, ConfigManager.Current.boomerang.maxThrowSpeed * 0.9f);
            _velocity = reflectDir * newSpeed;
            LethalAttacker = deflector;
            State = BoomerangState.FlyingOut;
            _stateTimer = ConfigManager.Current.boomerang.flightDuration * 0.85f;
            _clashCooldown = 0.14f;

            deflector?.RecordDeflect();
            VisualFactory.SpawnBurst(transform.position, Color.white, 12, 9f, 0.3f, 0.2f);
            FloatingTextOverlay.Spawn(transform.position, "DEFLECTED!", Color.yellow);
            SoundFX.Play(SfxType.Clash, 1.0f);
            CameraRig.Instance?.AddShake(0.75f, 0.12f);
            MatchManager.Instance?.TriggerHitStop(0.75f);
        }

        public void Ignite(float duration)
        {
            _ignitedTimer = Mathf.Max(_ignitedTimer, duration);
            if (_flameAura != null) _flameAura.SetActive(true);
        }

        public void ForceDropToGround()
        {
            if (IsSplitClone)
            {
                Destroy(gameObject);
                return;
            }

            if (State == BoomerangState.Held)
            {
                transform.SetParent(null, true);
                transform.position = new Vector3(transform.position.x, 0.35f, transform.position.z);
            }
            State = BoomerangState.Grounded;
            _velocity = Vector3.zero;
            if (_trail != null) _trail.emitting = false;
        }

        private bool HasGiantBlessing => Owner != null && Owner.ActiveBlessing == RelicBlessingType.GiantRelic;
        private bool HasPhantomBlessing => Owner != null && Owner.ActiveBlessing == RelicBlessingType.PhantomBlade;

        private void Update()
        {
            float dt = Time.deltaTime;
            var cfg = ConfigManager.Current.boomerang;

            // Scale cleanly for Giant Relic blessing
            float targetScale = HasGiantBlessing ? 1.75f : 1.0f;
            if (_visualRoot != null)
            {
                _visualRoot.localScale = Vector3.Lerp(_visualRoot.localScale, Vector3.one * targetScale, dt * 10f);
            }
            if (_trail != null)
            {
                _trail.startWidth = 0.42f * targetScale;
            }

            if (_clashCooldown > 0f) _clashCooldown -= dt;

            if (_ignitedTimer > 0f)
            {
                _ignitedTimer -= dt;
                if (_flameAura != null) _flameAura.SetActive(_ignitedTimer > 0f);
                if (IsAirborne)
                {
                    _emberDropCooldown -= dt;
                    if (_emberDropCooldown <= 0f)
                    {
                        _emberDropCooldown = 0.12f;
                        HazardZone.SpawnFireEmber(transform.position, Owner, 1.15f, 1.3f);
                    }
                }
            }

            if (State == BoomerangState.Held) return;

            if (IsAirborne && _visualRoot != null)
            {
                _visualRoot.Rotate(0f, cfg.spinSpeed * dt, 0f, Space.Self);
            }

            switch (State)
            {
                case BoomerangState.FlyingOut:
                    UpdateFlyingOut(dt, cfg);
                    break;
                case BoomerangState.Hovering:
                    UpdateHovering(dt, cfg);
                    break;
                case BoomerangState.Returning:
                    UpdateReturning(dt, cfg);
                    break;
                case BoomerangState.Grounded:
                    UpdateGrounded(cfg);
                    break;
            }
        }

        private void UpdateFlyingOut(float dt, BoomerangConfig cfg)
        {
            if (_velocity.sqrMagnitude > 0.1f && cfg.curveStrength > 0.01f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, _velocity.normalized);
                _velocity += right * (_curveSign * cfg.curveStrength * dt);
            }

            MoveAndBounce(dt, cfg);
            CheckBoomerangClashes();
            CheckFighterHits();

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                State = BoomerangState.Hovering;
                _stateTimer = cfg.hoverDuration;
                _velocity *= 0.25f;
            }
        }

        private void UpdateHovering(float dt, BoomerangConfig cfg)
        {
            _velocity = Vector3.Lerp(_velocity, Vector3.zero, dt * 6f);
            MoveAndBounce(dt, cfg);
            CheckFighterHits();

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                if (Owner != null && Owner.IsAlive)
                {
                    State = BoomerangState.Returning;
                    LethalAttacker = Owner;
                }
                else
                {
                    ForceDropToGround();
                }
            }
        }

        private void UpdateReturning(float dt, BoomerangConfig cfg)
        {
            if (Owner == null || !Owner.IsAlive)
            {
                ForceDropToGround();
                return;
            }

            Vector3 toOwner = Owner.transform.position - transform.position;
            toOwner.y = 0f;
            float dist = toOwner.magnitude;

            if (dist <= cfg.pickupRadius)
            {
                if (IsSplitClone) Destroy(gameObject);
                else Owner.CatchBoomerang();
                return;
            }

            Vector3 desiredVel = toOwner.normalized * cfg.recallSpeed;
            _velocity = Vector3.MoveTowards(_velocity, desiredVel, cfg.recallSpeed * 4.5f * dt);

            MoveAndBounce(dt, cfg);
            CheckBoomerangClashes();
            CheckFighterHits();
        }

        private void UpdateGrounded(BoomerangConfig cfg)
        {
            transform.position = new Vector3(transform.position.x, 0.35f, transform.position.z);
            if (_visualRoot != null)
            {
                _visualRoot.Rotate(0f, 90f * Time.deltaTime, 0f, Space.Self);
            }

            if (Owner != null && Owner.IsAlive)
            {
                float dist = Vector3.Distance(
                    new Vector3(transform.position.x, 0f, transform.position.z),
                    new Vector3(Owner.transform.position.x, 0f, Owner.transform.position.z));
                if (dist <= cfg.pickupRadius)
                {
                    Owner.CatchBoomerang();
                }
            }
        }

        private void MoveAndBounce(float dt, BoomerangConfig cfg)
        {
            Vector3 step = _velocity * dt;
            float stepDist = step.magnitude;
            if (stepDist < 0.0001f) return;

            float castRadius = HasGiantBlessing ? 0.60f : 0.38f;
            if (Physics.SphereCast(transform.position, castRadius, step.normalized, out RaycastHit hit, stepDist, ArenaObstacleMask()))
            {
                // Shatter destructible crates immediately and slice right through!
                if (hit.collider != null)
                {
                    var crate = hit.collider.GetComponent<DestructibleCrate>();
                    if (crate != null)
                    {
                        crate.Shatter();
                        Vector3 next = transform.position + step;
                        next.y = 0.85f;
                        transform.position = next;
                        return;
                    }

                    // Phantom Blade phases cleanly through interior pillars (still bounces off outer Wall_*)
                    if (HasPhantomBlessing && !hit.collider.gameObject.name.StartsWith("Wall_"))
                    {
                        Vector3 phased = transform.position + step;
                        phased.y = 0.85f;
                        transform.position = phased;
                        return;
                    }
                }

                Vector3 normal = hit.normal;
                normal.y = 0f;
                normal.Normalize();

                transform.position = hit.point + normal * (castRadius + 0.04f);
                transform.position = new Vector3(transform.position.x, 0.85f, transform.position.z);

                VisualFactory.SpawnBurst(hit.point, _accentColor, 6, 5.5f, 0.22f, 0.14f);
                SoundFX.Play(SfxType.Clash, 0.45f, 0.15f);

                if (State == BoomerangState.Returning)
                {
                    _velocity = Vector3.ProjectOnPlane(_velocity, normal).normalized * cfg.recallSpeed;
                }
                else
                {
                    _bouncesUsed++;
                    if (_bouncesUsed > cfg.maxBounces)
                    {
                        ForceDropToGround();
                    }
                    else
                    {
                        _velocity = Vector3.Reflect(_velocity, normal) * 0.92f;
                    }
                }
            }
            else
            {
                Vector3 nextPos = transform.position + step;
                nextPos.y = 0.85f;
                transform.position = nextPos;
            }
        }

        private void CheckBoomerangClashes()
        {
            if (_clashCooldown > 0f) return;

            for (int i = 0; i < _allActive.Count; i++)
            {
                var other = _allActive[i];
                if (other == null || other == this || other.Owner == Owner || !other.IsAirborne || other._clashCooldown > 0f) continue;

                float clashDist = (HasGiantBlessing || other.HasGiantBlessing) ? 1.35f : 0.95f;
                float dist = Vector3.Distance(transform.position, other.transform.position);
                if (dist <= clashDist)
                {
                    Vector3 sep = transform.position - other.transform.position;
                    sep.y = 0f;
                    if (sep.sqrMagnitude < 0.001f) sep = Vector3.right;
                    sep.Normalize();

                    float speedA = Mathf.Max(_velocity.magnitude, 12f);
                    float speedB = Mathf.Max(other._velocity.magnitude, 12f);
                    _velocity = sep * speedA;
                    other._velocity = -sep * speedB;
                    _clashCooldown = 0.18f;
                    other._clashCooldown = 0.18f;

                    Vector3 mid = (transform.position + other.transform.position) * 0.5f;
                    VisualFactory.SpawnBurst(mid, Color.yellow, 14, 10f, 0.28f, 0.18f);
                    FloatingTextOverlay.Spawn(mid, "CLASH!", Color.yellow, 0.75f);
                    SoundFX.Play(SfxType.Clash, 0.95f);
                    CameraRig.Instance?.AddShake(0.8f, 0.12f);
                    MatchManager.Instance?.TriggerHitStop(0.6f);
                    break;
                }
            }
        }

        private void CheckFighterHits()
        {
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            float hitRadius = (IsIgnited ? 1.15f : 0.85f) * (HasGiantBlessing ? 1.55f : 1.0f);

            for (int i = 0; i < fighters.Count; i++)
            {
                var target = fighters[i];
                if (target == null || !target.IsAlive) continue;

                if (target == Owner && LethalAttacker == Owner) continue;
                if (LethalAttacker != null && LethalAttacker.IsProtectedAlly(target)) continue;

                Vector3 diff = target.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= hitRadius)
                {
                    if (target.TryDeflectBoomerang(this))
                    {
                        return;
                    }

                    target.ReceiveLethalHit(LethalAttacker, _velocity.normalized, IsIgnited ? "Cinder Glaive" : "Relic Throw");
                }
            }
        }

        private static int ArenaObstacleMask() => 1 << 0;
    }
}
