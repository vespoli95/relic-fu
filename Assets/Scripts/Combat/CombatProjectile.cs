using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Combat
{
    public enum ProjectileKind
    {
        Arrow,
        ChargedArrow,
        Fireball,
        SoulBolt,
        Ice,
        HolyBolt
    }

    /// <summary>
    /// Class-specific ranged projectiles and spell volleys.
    /// Supports Runic Portal warping, crate shattering, Aegis/Parry deflection, and shrine blessings.
    /// </summary>
    public class CombatProjectile : MonoBehaviour
    {
        private static readonly List<CombatProjectile> _allActive = new List<CombatProjectile>();
        public static IReadOnlyList<CombatProjectile> AllActive => _allActive;

        public FighterController Owner { get; private set; }
        public FighterController LethalAttacker { get; private set; }
        public ProjectileKind Kind { get; private set; }
        public Vector3 Velocity => _velocity;
        public float FlightHeight => _spawnHeight;

        private Vector3 _velocity;
        private float _spawnHeight = 0.85f;
        private float _initialSpeed;
        private int _damage;
        private float _remainingDistance;
        private float _baseScale = 1f;
        private float _hitRadius;
        private float _splashRadius;
        private float _turnRate;
        private bool _isGiant;
        private bool _isPhantom;
        private bool _pierceCrates;
        private string _sourceLabel;
        private Color _accentColor;
        private Transform _visualRoot;
        private static readonly Dictionary<ProjectileKind, Mesh> Trails = new();
        private float _age;
        // The tip of a weapon can already be past a rival who stands close, so the first check starts at the shooter.
        private Vector3? _shooter;
        private bool _puppet; // Online: placed by the host's messages, with no rules of its own.
        private static int _spawned;
        private int _id;

        internal Net.ThingFrame Capture() => new() {
            Id = _id, Kind = (int)Kind + (_isGiant ? 100 : 0), Owner = Owner != null ? Owner.SlotIndex : -1,
            Position = transform.position, Yaw = transform.eulerAngles.y
        };

        internal static CombatProjectile SpawnPuppet(Net.ThingFrame thing, FighterController owner)
        {
            var kind = (ProjectileKind)Mathf.Min(thing.Kind % 100, (int)ProjectileKind.HolyBolt);
            var go = new GameObject($"Online_{kind}_{thing.Id}");
            var proj = go.AddComponent<CombatProjectile>();
            proj._puppet = true;
            proj._forceGiant = thing.Kind >= 100;
            proj.Initialize(owner, kind, thing.Position, Quaternion.Euler(0, thing.Yaw, 0) * Vector3.forward, .1f, 4f, 1, "");
            proj.Follow(thing, thing, 0);
            return proj;
        }

        internal void Follow(Net.ThingFrame from, Net.ThingFrame to, float t)
        {
            // A portal moves a shot across the arena at once.
            bool jumped = (to.Position - from.Position).sqrMagnitude > 16;
            transform.SetPositionAndRotation(jumped ? from.Position : Vector3.Lerp(from.Position, to.Position, t),
                Quaternion.Euler(0, Mathf.LerpAngle(from.Yaw, to.Yaw, t), 0));
        }

        private bool _forceGiant;

        public static void ClearAll()
        {
            for (int i = _allActive.Count - 1; i >= 0; i--)
            {
                if (_allActive[i] != null) Destroy(_allActive[i].gameObject);
            }
            _allActive.Clear();
        }

        public static CombatProjectile Spawn(
            FighterController owner,
            ProjectileKind kind,
            Vector3 origin,
            Vector3 direction,
            float speed,
            float maxRange,
            int damage,
            string sourceLabel, bool pierceCrates = false)
        {
            var go = new GameObject($"Proj_{kind}_P{(owner != null ? owner.SlotIndex + 1 : 0)}");
            var proj = go.AddComponent<CombatProjectile>();
            proj.Initialize(owner, kind, origin, direction, speed, maxRange, damage, sourceLabel);
            if (pierceCrates) proj._pierceCrates = true;
            return proj;
        }

        private void OnEnable()
        {
            if (!_allActive.Contains(this)) _allActive.Add(this);
        }

        private void OnDisable()
        {
            _allActive.Remove(this);
        }

        private void Initialize(
            FighterController owner,
            ProjectileKind kind,
            Vector3 origin,
            Vector3 direction,
            float speed,
            float maxRange,
            int damage,
            string sourceLabel)
        {
            Owner = owner;
            LethalAttacker = owner;
            Kind = kind;
            _damage = Mathf.Max(1, damage);
            _remainingDistance = Mathf.Max(4f, maxRange);
            _sourceLabel = sourceLabel;
            _baseScale = owner != null ? owner.FighterScale : Mathf.Clamp(ConfigManager.Current.arena.fighterScale, 0.45f, 1.4f);
            _spawnHeight = Mathf.Max(0.85f * _baseScale, origin.y);
            _id = _spawned = (_spawned + 1) & 0xffff;
            _isGiant = _puppet ? _forceGiant : owner != null && owner.ActiveBlessing == RelicBlessingType.GiantRelic;
            _isPhantom = owner != null && owner.ActiveBlessing == RelicBlessingType.PhantomBlade;

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            direction.Normalize();

            transform.position = new Vector3(origin.x, FlightHeight, origin.z);
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (owner != null)
            {
                var from = owner.transform.position;
                from.y = FlightHeight;
                if ((from - transform.position).magnitude < 2f) _shooter = from;
            }
            _initialSpeed = Mathf.Max(0.1f, speed);
            _velocity = direction * speed;

            var combatCfg = ConfigManager.Current.combat;
            switch (kind)
            {
                case ProjectileKind.ChargedArrow:
                    _accentColor = new Color(1.0f, 0.90f, 0.30f);
                    _hitRadius = 0.62f;
                    _pierceCrates = true;
                    break;
                case ProjectileKind.Arrow:
                    _accentColor = new Color(0.52f, 0.96f, 0.42f);
                    _hitRadius = 0.56f;
                    _pierceCrates = false;
                    break;
                case ProjectileKind.Fireball:
                    _accentColor = new Color(1.0f, 0.46f, 0.10f);
                    _hitRadius = 0.72f;
                    _splashRadius = combatCfg.fireballSplashRadius * (_isGiant ? 1.35f : 1.0f);
                    break;
                case ProjectileKind.Ice:
                case ProjectileKind.HolyBolt:
                    _accentColor = kind == ProjectileKind.Ice ? new Color(.35f, .92f, 1f) : new Color(1f, .72f, .15f);
                    _hitRadius = .59f;
                    _pierceCrates = kind == ProjectileKind.Ice;
                    break;
                case ProjectileKind.SoulBolt:
                    _accentColor = new Color(0.70f, 0.36f, 1.0f);
                    _hitRadius = 0.68f;
                    _turnRate = combatCfg.soulBoltTurnRate;
                    break;
            }

            BuildVisual();
        }

        private void BuildVisual()
        {
            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);
            float scale = _baseScale * (_isGiant ? 1.55f : 1.0f);
            _visualRoot.localScale = Vector3.one * scale;

            switch (Kind)
            {
                case ProjectileKind.Fireball:
                    FireVisual.Attach(_visualRoot, FireVisual.Kind.Fireball);
                    break;
                case ProjectileKind.Arrow:
                    CombatShapes.Symbol(_visualRoot, "Arrow", Arrow, .09f, true);
                    AddTrail(Inks.Leaf, .7f, 3);
                    break;
                case ProjectileKind.ChargedArrow:
                    CombatShapes.Symbol(_visualRoot, "Arrow", ChargedArrow, .1f, true);
                    AddTrail(Inks.Gold, .8f, 5);
                    break;
                case ProjectileKind.Ice:
                    CombatShapes.Symbol(_visualRoot, "Ice Lance", IceLance, .1f, true);
                    AddTrail(Inks.Ice, .8f, 3);
                    break;
                case ProjectileKind.HolyBolt:
                {
                    // Kept as a glowing bolt with smooth light, outside the ink theme, because Ant prefers it.
                    var mat = VisualFactory.CreateLitMaterial(_accentColor, .28f, .7f, _accentColor);
                    var core = VisualFactory.CreateLitMaterial(Color.white, .2f, .8f, _accentColor * 1.6f);
                    VisualFactory.CreatePrimitiveVisual(PrimitiveType.Sphere, _visualRoot, "Holy Bolt",
                        Vector3.zero, new Vector3(.39f, .39f, .73f), core);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var ray = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, _visualRoot, "Ray",
                            Vector3.zero, new Vector3(.11f, .83f, .12f), mat);
                        ray.transform.localRotation = Quaternion.Euler(0, 0, sign * 45);
                    }
                    var trail = gameObject.AddComponent<TrailRenderer>();
                    trail.time = .15f;
                    trail.startWidth = .19f * scale;
                    trail.endWidth = 0.02f;
                    trail.sharedMaterial = VisualFactory.SharedTransparentMaterial(_accentColor);
                    break;
                }
                case ProjectileKind.SoulBolt:
                    CombatShapes.Symbol(_visualRoot, "Soul Skull", SoulSkull, .1f);
                    AddTrail(Inks.Violet, .65f, 4);
                    break;
            }
        }

        // Seen from above with the point forward. See CombatShapes.Symbol for the letters.
        private static readonly string[] Arrow = {
            "..N..", ".NNN.", ".N.N.", "..O..", "..O..", "..O..", "..O..", "..O..", "..O..", "L.O.L", "LLOLL", "LL.LL", "L...L" };
        private static readonly string[] ChargedArrow = {
            "..W..", ".WGW.", "GGGGG", "G.G.G", "..O..", "..O..", "..O..", "..O..", "..O..", "G.O.G", "GGOGG", "GG.GG", "G...G" };
        private static readonly string[] IceLance = {
            "..W..", "..W..", ".WWI.", ".WII.", "WWIIT", "WIIIT", "WIITT", ".IIT.", ".IIT.", ".IT..", "..T..", "..T.." };
        // This one faces the camera.
        private static readonly string[] SoulSkull = {
            ".VVVVV.", "VWWVVVV", "VWVVVVV", "V##V##V", "V##V##V", "VVV#VVV", ".VVVVV.", ".V#V#V." };

        /// <summary>A short row of shrinking tiles behind the shot.</summary>
        private void AddTrail(Color ink, float start, int count)
        {
            if (!Trails.TryGetValue(Kind, out var mesh) || mesh == null)
            {
                var tiles = new CombatShapes.TileMesh();
                for (int i = 0; i < count; i++)
                {
                    float half = Mathf.Lerp(.12f, .06f, i / (count - 1f));
                    tiles.Add(Vector3.back * (start + i * .36f), Vector2.zero, half, ink, false, Mathf.Max(.5f, 1 - .035f / half));
                }
                Trails[Kind] = mesh = tiles.Build();
            }
            var trail = new GameObject("Trail");
            trail.transform.SetParent(_visualRoot, false);
            trail.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = trail.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Inks.Tiles;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void BoostSpeed(float multiplier)
        {
            float curSpeed = _velocity.magnitude;
            if (curSpeed < 0.01f) return;
            float maxSpeed = _initialSpeed * 1.8f;
            float nextSpeed = Mathf.Min(maxSpeed, curSpeed * multiplier);
            _velocity = _velocity.normalized * nextSpeed;
            _remainingDistance += 3.5f;
        }

        public void Deflect(FighterController deflector, Vector3 reflectDir, float speedBoost = 1.3f)
        {
            reflectDir.y = 0f;
            if (reflectDir.sqrMagnitude < 0.001f) reflectDir = -_velocity.normalized;
            reflectDir.Normalize();

            float newSpeed = Mathf.Max(_velocity.magnitude * speedBoost, 16f);
            _velocity = reflectDir * newSpeed;
            LethalAttacker = deflector;
            Owner = deflector;
            _shooter = null;
            _remainingDistance = Mathf.Max(_remainingDistance, 14f);
            transform.rotation = Quaternion.LookRotation(reflectDir, Vector3.up);

            deflector?.RecordDeflect();
            VisualFactory.SpawnBurst(transform.position, Color.white, 10, 8f, 0.26f, 0.16f);
            FloatingTextOverlay.Spawn(transform.position, "DEFLECTED!", Color.yellow, 0.85f);
            SoundFX.Play(SfxType.Clash, 0.95f);
            CameraRig.Instance?.AddShake(0.6f, 0.10f);
            MatchManager.Instance?.TriggerHitStop(0.6f);
        }

        private void Update()
        {
            if (MatchManager.Instance != null && !MatchManager.Instance.IsGameplayActive) return;

            float dt = Time.deltaTime;
            _age += dt;

            if (_puppet) return;

            // Necromancer Soul Bolt gently curves toward the nearest enemy ahead
            if (Kind == ProjectileKind.SoulBolt && _turnRate > 0.01f && _age > 0.06f)
            {
                ApplySoftHoming(dt);
            }

            Vector3 from = _shooter ?? transform.position;
            _shooter = null;
            Vector3 step = _velocity * dt;
            float stepDist = step.magnitude;
            if (stepDist > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                if (CheckObstacleHit(step, stepDist))
                    return;

                Vector3 nextPos = transform.position + step;
                nextPos.y = FlightHeight;
                transform.position = nextPos;
                _remainingDistance -= stepDist;
            }

            if (CheckFighterHits(from))
                return;

            if (_remainingDistance <= 0f)
            {
                if (Kind == ProjectileKind.Fireball)
                {
                    ExplodeFireball(transform.position);
                }
                Destroy(gameObject);
            }
        }

        private void ApplySoftHoming(float dt)
        {
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            Vector3 fwd = _velocity.normalized;
            FighterController best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f == LethalAttacker) continue;
                if (LethalAttacker != null && LethalAttacker.IsProtectedAlly(f)) continue;
                if (f.IsStealthed) continue;

                Vector3 toF = f.transform.position - transform.position;
                toF.y = 0f;
                float dist = toF.magnitude;
                if (dist < 0.3f || dist > 11f) continue;

                float dot = Vector3.Dot(fwd, toF / dist);
                if (dot < 0.25f) continue; // Only home onto targets roughly ahead

                float score = dist * (1.35f - dot);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = f;
                }
            }

            if (best != null)
            {
                Vector3 desired = (best.transform.position - transform.position);
                desired.y = 0f;
                desired.Normalize();
                float speed = _velocity.magnitude;
                Vector3 newDir = Vector3.RotateTowards(fwd, desired, _turnRate * dt, 0f);
                _velocity = newDir.normalized * speed;
            }
        }

        private bool CheckObstacleHit(Vector3 step, float stepDist)
        {
            float castR = (_isGiant ? 0.36f : 0.24f) * _baseScale;
            if (Physics.SphereCast(transform.position, castR, step.normalized, out RaycastHit hit, stepDist, 1 << 0))
            {
                if (hit.collider != null)
                {
                    var crate = hit.collider.GetComponent<DestructibleCrate>();
                    if (crate != null)
                    {
                        crate.Shatter();
                        if (_pierceCrates)
                            return false;

                        if (Kind == ProjectileKind.Fireball)
                            ExplodeFireball(hit.point);
                        Destroy(gameObject);
                        return true;
                    }

                    var barrel = hit.collider.GetComponent<AlchemistBarrel>();
                    if (barrel != null)
                    {
                        barrel.Ignite(_velocity, LethalAttacker, immediate: Kind == ProjectileKind.Fireball);
                        if (Kind == ProjectileKind.Fireball)
                            ExplodeFireball(hit.point);
                        Destroy(gameObject);
                        return true;
                    }

                    // Phantom blessing phases through interior pillars
                    if (_isPhantom && !hit.collider.gameObject.name.StartsWith("Wall_"))
                    {
                        return false;
                    }
                }

                if (Kind == ProjectileKind.Fireball)
                {
                    ExplodeFireball(hit.point);
                }
                else
                {
                    VisualFactory.SpawnBurst(hit.point, _accentColor, 6, 5f, 0.20f, 0.12f);
                    SoundFX.Play(SfxType.Clash, 0.32f, 0.12f);
                }
                Destroy(gameObject);
                return true;
            }

            if (!_isPhantom && ArenaBuilder.Instance != null &&
                ArenaBuilder.Instance.SweepElevatedWalls(transform.position, transform.position + step, castR, FlightHeight, out Vector3 wallHit))
            {
                if (Kind == ProjectileKind.Fireball)
                    ExplodeFireball(wallHit);
                else
                {
                    BreakableWall.HitNear(wallHit, castR * 1.5f);
                    VisualFactory.SpawnBurst(wallHit, _accentColor, 6, 5f, 0.20f, 0.12f);
                    SoundFX.Play(SfxType.Clash, 0.32f, 0.12f);
                }
                Destroy(gameObject);
                return true;
            }
            return false;
        }

        /// <summary>Hits a fighter anywhere on the way from the last position to this one.</summary>
        private bool CheckFighterHits(Vector3 from)
        {
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return false;

            float radius = _hitRadius * Mathf.Lerp(1f, _baseScale, 0.65f) * (_isGiant ? 1.45f : 1.0f);

            for (int i = 0; i < fighters.Count; i++)
            {
                var target = fighters[i];
                if (target == null || !target.IsAlive) continue;
                if (target == LethalAttacker) continue;
                if (LethalAttacker != null && LethalAttacker.IsProtectedAlly(target)) continue;

                float height = transform.position.y - target.transform.position.y;
                if (height < -.35f || height > 2.4f) continue;
                Vector3 path = transform.position - from, diff = target.transform.position - from;
                path.y = diff.y = 0f;
                if (path.sqrMagnitude > 0.0001f) diff -= path * Mathf.Clamp01(Vector3.Dot(diff, path) / path.sqrMagnitude);
                if (diff.magnitude <= radius)
                {
                    if (target.TryDeflectProjectile(this))
                    {
                        return false;
                    }

                    if (Kind == ProjectileKind.Fireball)
                    {
                        ExplodeFireball(transform.position, directTarget: target);
                    }
                    else
                    {
                        target.ReceiveHit(LethalAttacker, _velocity.normalized, _damage, _sourceLabel);
                    }

                    Destroy(gameObject);
                    return true;
                }
            }
            return false;
        }

        private void ExplodeFireball(Vector3 center, FighterController directTarget = null)
        {
            float r = Mathf.Max(1.2f, _splashRadius);
            VisualFactory.SpawnBurst(center + Vector3.up * 0.4f, new Color(1.0f, 0.52f, 0.12f), 14, 8.5f, 0.34f, 0.20f);
            VisualFactory.SpawnRingPulse(center, new Color(1.0f, 0.42f, 0.08f, 0.85f), 0.25f, r, 0.30f);
            SoundFX.Play(SfxType.FireballExplode, 0.85f);
            CameraRig.Instance?.AddShake(0.45f, 0.10f);

            // Smash crates & ignite barrels inside splash
            BreakableWall.HitNear(center + Vector3.up * 0.5f, r * 0.85f);
            Collider[] cols = Physics.OverlapSphere(center + Vector3.up * 0.5f, r * 0.85f, 1 << 0);
            for (int i = 0; i < cols.Length; i++)
            {
                var crate = cols[i].GetComponent<DestructibleCrate>();
                if (crate != null) crate.Shatter();
                var barrel = cols[i].GetComponent<AlchemistBarrel>();
                if (barrel != null)
                {
                    Vector3 pushDir = barrel.transform.position - center;
                    pushDir.y = 0f;
                    barrel.Ignite(pushDir, LethalAttacker, immediate: false);
                }
            }

            // Damage rivals inside splash
            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                if (f == LethalAttacker) continue;
                if (LethalAttacker != null && LethalAttacker.IsProtectedAlly(f)) continue;

                Vector3 diff = f.transform.position - center;
                diff.y = 0f;
                if (f == directTarget || (diff.magnitude <= r && !Classes.ClassAbilityRunner.IsBlocked(center, f.transform.position, f.FighterScale)))
                {
                    Vector3 pushDir = diff.sqrMagnitude > 0.01f ? diff.normalized : _velocity.normalized;
                    f.ReceiveHit(LethalAttacker, pushDir, _damage, _sourceLabel);
                }
            }
        }
    }
}
