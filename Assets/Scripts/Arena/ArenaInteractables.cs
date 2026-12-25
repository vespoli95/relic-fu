using RelicFu.Config;
using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Core;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Arena
{
    public enum RelicBlessingType
    {
        None = 0,
        SplitRelic = 1,
        PhantomBlade = 2,
        GiantRelic = 3,
        HasteRune = 4
    }

    /// <summary>
    /// Paired Runic Portal that teleports both Fighters and airborne Boomerangs across the arena!
    /// </summary>
    public class RunicPortal : MonoBehaviour
    {
        public RunicPortal LinkedPortal { get; set; }
        public Color PortalColor { get; private set; }

        private readonly Dictionary<Object, float> _cooldowns = new Dictionary<Object, float>();
        public static void BindPair(Transform a, Transform b, Color color)
        {
            var p = a.gameObject.AddComponent<RunicPortal>();
            var q = b.gameObject.AddComponent<RunicPortal>();
            p.LinkedPortal = q;
            q.LinkedPortal = p;
            p.PortalColor = q.PortalColor = color;
        }

        private void Update()
        {
            if (LinkedPortal == null || MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive || Net.OnlineRoom.IsWatching) return;

            float now = Time.time;

            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;

                if (_cooldowns.TryGetValue(f, out float readyAt) && now < readyAt) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 0.95f)
                {
                    LinkedPortal._cooldowns[f] = now + 0.9f;
                    _cooldowns[f] = now + 0.9f;
                    f.TeleportTo(LinkedPortal.transform.position);
                    VisualFactory.SpawnRingPulse(transform.position, PortalColor, 0.2f, 1.6f, 0.25f);
                    VisualFactory.SpawnRingPulse(LinkedPortal.transform.position, PortalColor, 0.2f, 1.6f, 0.25f);
                    SoundFX.Play(SfxType.Portal, 0.85f);
                }
            }

            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
            {
                if (projs[i] != null)
                {
                    TryWarpProjectile(projs[i], now);
                }
            }
        }

        private void TryWarpProjectile(CombatProjectile p, float now)
        {
            if (_cooldowns.TryGetValue(p, out float readyAt) && now < readyAt) return;

            Vector3 diff = p.transform.position - transform.position;
            diff.y = 0f;
            if (diff.magnitude <= 1.05f)
            {
                LinkedPortal._cooldowns[p] = now + 0.35f;
                _cooldowns[p] = now + 0.35f;
                Vector3 exitPos = LinkedPortal.transform.position;
                p.transform.position = new Vector3(exitPos.x, p.FlightHeight, exitPos.z);
                VisualFactory.SpawnBurst(exitPos + Vector3.up * 0.8f, PortalColor, 8, 6f, 0.22f, 0.16f);
                SoundFX.Play(SfxType.Portal, 0.65f, 0.14f);
            }
        }
    }

    public class MoatWaterHazard : MonoBehaviour
    {
        private Vector2 _halfExtents;
        private Material _waterMat;
        private readonly Vector4[] _ripples = new Vector4[16];
        private int _count;
        private readonly Dictionary<FighterController, Vector4> _lastStroke = new();

        public static MoatWaterHazard Bind(Transform root, float width, float depth)
        {
            var m = root.gameObject.AddComponent<MoatWaterHazard>();
            m._halfExtents = new Vector2(width*.5f-.25f, depth*.5f-.25f);
            m._waterMat = root.Find("MoatWater").GetComponent<Renderer>().sharedMaterial;
            m._waterMat.SetFloat("phase", root.position.x);
            return m;
        }

        private void Update()
        {
            var match = MatchManager.Instance;
            if (match == null || !match.IsGameplayActive) return;
            int first = 0;
            while (first < _count && Time.time - _ripples[first].z >= .78f) first++;
            if (first > 0) System.Array.Copy(_ripples, first, _ripples, 0, _count -= first);
            foreach (var fighter in match.Fighters)
            {
                if (!fighter.IsAlive || fighter.IsStealthed || !fighter.IsSwimming || !Contains(fighter.transform.position))
                {
                    _lastStroke.Remove(fighter);
                    continue;
                }
                var pos = fighter.transform.position - transform.position;
                var stroke = new Vector4(pos.x, -pos.z, Time.time, 0);
                if (_lastStroke.TryGetValue(fighter, out var prev) &&
                    (Time.time-prev.z < .16f || ((Vector2)stroke-(Vector2)prev).sqrMagnitude < .36f*.36f)) continue;
                if (_count == _ripples.Length) System.Array.Copy(_ripples, 1, _ripples, 0, --_count);
                _ripples[_count++] = _lastStroke[fighter] = stroke;
            }
            if (_count > 0) _waterMat.SetVectorArray("ripples", _ripples);
            _waterMat.SetInt("count", _count);
        }

        public bool Contains(Vector3 position)
        {
            Vector3 local = position - transform.position;
            return Mathf.Abs(local.x) < _halfExtents.x && Mathf.Abs(local.z) < _halfExtents.y;
        }
    }

    [System.Serializable]
    public struct CrateStyle
    {
        public Color BandColor;
        public Color BurstColor;
    }

    /// <summary>
    /// Destructible medieval brown wooden barrel that provides temporary cover and shatters on impact.
    /// </summary>
    public class DestructibleCrate : MonoBehaviour
    {
        private Color _burstColor = new Color(0.62f, 0.38f, 0.18f);
        private Color _bandColor = new Color(0.22f, 0.24f, 0.28f);

        // In the order the arena places them, which is the same on every PC.
        private static readonly List<DestructibleCrate> Placed = new();
        internal static void Forget() => Placed.Clear();

        /// <summary>One bit for each crate still standing.</summary>
        internal static uint Standing()
        {
            uint bits = 0;
            for (int i = 0; i < Placed.Count && i < 32; i++)
                if (Placed[i] != null && Placed[i].gameObject.activeSelf) bits |= 1u << i;
            return bits;
        }

        internal static void Follow(uint standing)
        {
            for (int i = 0; i < Placed.Count && i < 32; i++)
                if (Placed[i] != null && (standing & (1u << i)) == 0) Placed[i].gameObject.SetActive(false);
        }

        public static void Bind(Transform t, CrateStyle style)
        {
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = Vector3.up * .62f;
            col.size = Vector3.one * 1.25f;
            var crate = t.gameObject.AddComponent<DestructibleCrate>();
            crate._burstColor = style.BurstColor;
            crate._bandColor = style.BandColor;
            Placed.Add(crate);
        }

        public void Shatter()
        {
            // Area attacks can sample the same collider several times in one frame.
            if (!gameObject.activeSelf) return;
            gameObject.SetActive(false);
            Vector3 burstCenter = transform.position + Vector3.up * 0.65f;
            VisualFactory.SpawnBurst(burstCenter, _burstColor, 16, 8.5f, 0.38f, 0.22f);
            VisualFactory.SpawnBurst(burstCenter, _bandColor, 5, 6.5f, 0.30f, 0.14f);
            SoundFX.Play(SfxType.CrateBreak, 0.9f);
            Destroy(gameObject);
        }
    }

    [System.Serializable]
    public struct FountainStyle
    {
        public Color CrystalColor;
        public Color CrystalEmissive;
        public Color CooldownColor;
        public string CalloutText;
        public Color WardColor;

        public static FountainStyle Default => new FountainStyle
        {
            CrystalColor = new Color(1.0f, 0.85f, 0.25f),
            CrystalEmissive = new Color(1.0f, 0.78f, 0.20f),
            CooldownColor = new Color(0.28f, 0.65f, 0.85f),
            CalloutText = "SOLAR WARD!",
            WardColor = new Color(1f, 0.88f, 0.25f)
        };
    }

    /// <summary>
    /// Interactive Central Sanctum Well / Fountain:
    /// Standing inside charges the fountain over 1.6s, erupting in a Pulse that grants Aegis Ward
    /// and blasts nearby rivals outward before entering a 9s recharge.
    /// </summary>
    public class SunstoneFountain : MonoBehaviour
    {
        private Transform _crystal;
        private Material _crystalMat;
        private InkRing _chargeRing;
        private Transform _waterRing;
        private FountainStyle _style;
        private float _charge;
        private float _cooldown;

        private static SunstoneFountain _placed;
        private void OnEnable() => _placed = this;
        private void OnDisable() { if (_placed == this) _placed = null; }

        internal static void Capture(out float charge, out float cooldown)
        {
            charge = _placed != null ? _placed._charge : 0;
            cooldown = _placed != null ? _placed._cooldown : 0;
        }

        internal static void Follow(float charge, float cooldown)
        {
            if (_placed == null) return;
            _placed._charge = charge;
            _placed._cooldown = cooldown;
        }

        public static void Bind(Transform t, FountainStyle style)
        {
            var f = t.gameObject.AddComponent<SunstoneFountain>();
            f._crystal = t.Find("Crystal");
            f._waterRing = t.Find("Water");
            t.Find("Charge").gameObject.SetActive(false);
            f._chargeRing = InkRing.Create(t, "ChargeRing", InkRing.Kind.Ring, Inks.Gold, .3f, .4f);
            f._chargeRing.gameObject.SetActive(false);
            f._crystalMat = f._crystal.GetComponent<Renderer>().sharedMaterial;
            f._style = style;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_crystal != null) _crystal.Rotate(0f, 85f * dt, 0f);
            if (_waterRing != null) _waterRing.Rotate(0f, -18f * dt, 0f);

            if (_cooldown > 0f)
            {
                _cooldown = Mathf.Max(0f, _cooldown - dt);
                if (_crystal != null) _crystal.localPosition = new Vector3(0f, 0.34f + Mathf.Sin(Time.time * 2.5f) * 0.05f, 0f);
                if (_crystalMat != null)
                {
                    _crystalMat.color = _style.CooldownColor;
                    if (_crystalMat.HasProperty("_EmissionColor"))
                        _crystalMat.SetColor("_EmissionColor", _style.CooldownColor * 0.45f);
                }
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);
                _charge = 0f;
                return;
            }

            if (_crystal != null) _crystal.localPosition = new Vector3(0f, 0.54f + Mathf.Sin(Time.time * 3.8f) * 0.09f, 0f);
            if (_crystalMat != null)
            {
                _crystalMat.color = _style.CrystalColor;
                if (_crystalMat.HasProperty("_EmissionColor"))
                    _crystalMat.SetColor("_EmissionColor", _style.CrystalEmissive * (0.9f + Mathf.Sin(Time.time * 4.5f) * 0.25f));
            }

            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive)
            {
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);
                return;
            }

            if (Net.OnlineRoom.IsWatching) { ShowCharge(); return; }

            var fighters = MatchManager.Instance.Fighters;
            FighterController occupant = null;
            int count = 0;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 2.15f)
                {
                    occupant = f;
                    count++;
                }
            }

            if (count == 1 && occupant != null)
            {
                _charge = Mathf.Min(1f, _charge + dt / 1.6f);
                if (_chargeRing != null)
                {
                    _chargeRing.gameObject.SetActive(true);
                    _chargeRing.SetRadius(0.4f + _charge * 1.75f);
                }
                if (_charge >= 1f)
                {
                    Erupt(occupant, fighters);
                }
            }
            else if (count > 1)
            {
                if (_chargeRing != null) _chargeRing.gameObject.SetActive(_charge > 0.02f);
            }
            else
            {
                _charge = Mathf.Max(0f, _charge - dt * 0.85f);
                ShowCharge();
            }
        }

        private void ShowCharge()
        {
            if (_chargeRing == null) return;
            bool vis = _charge > 0.02f;
            _chargeRing.gameObject.SetActive(vis);
            if (!vis) return;
            _chargeRing.SetRadius(0.4f + _charge * 1.75f);
        }

        private void Erupt(FighterController champion, IReadOnlyList<FighterController> fighters)
        {
            _charge = 0f;
            _cooldown = 9.0f;
            if (_chargeRing != null) _chargeRing.gameObject.SetActive(false);

            champion.GrantAegisWard(2.5f);
            FloatingTextOverlay.Spawn(champion.transform.position, _style.CalloutText, _style.WardColor, 1.15f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(_style.WardColor.r, _style.WardColor.g, _style.WardColor.b, 0.9f), 0.6f, 5.5f, 0.42f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.85f, _style.WardColor, 18, 10f, 0.42f, 0.22f);
            SoundFX.Play(SfxType.AbilityTemplar, 0.88f);
            CameraRig.Instance?.AddShake(0.35f, 0.10f);

            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive || f == champion) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist <= 5.5f)
                {
                    Vector3 push = dist > 0.01f ? diff / dist : Vector3.forward;
                    f.ApplyKnockback(push * 13.0f);
                    VisualFactory.SpawnBurst(f.transform.position + Vector3.up * 0.6f, _style.WardColor, 8, 6f, 0.25f, 0.16f);
                }
            }
        }
    }

    [System.Serializable]
    public struct BarrelStyle
    {
        public Color BodyColor;
        public string SourceLabel;

        public static BarrelStyle Default => new BarrelStyle
        {
            BodyColor = new Color(0.76f, 0.16f, 0.14f),
            SourceLabel = "Alchemist Barrel"
        };
    }

    /// <summary>
    /// Volatile Alchemist Barrel / Naval Powder Keg / Thorn-Pod:
    /// Ignites when struck or shot, sliding & ricocheting before exploding for 1 damage + knockback,
    /// shattering nearby crates and chain-igniting neighboring barrels!
    /// </summary>
    public class AlchemistBarrel : MonoBehaviour
    {
        private static readonly List<AlchemistBarrel> _allBarrels = new List<AlchemistBarrel>();

        private Vector3 _homePos;
        private BoxCollider _collider;
        private Transform _bodyMesh;
        private Material _bodyMat;
        private Transform _fuseSpark;
        private GameObject _warningRing;
        private InkRing _danger;
        private Vector3 _baseScale;
        private string _sourceLabel = "Alchemist Barrel";
        private readonly List<Renderer> _renderers = new List<Renderer>();

        private bool _alive = true;
        private bool _ignited;
        private float _fuseTimer;
        private float _respawnTimer;
        private Vector3 _slideVel;
        private FighterController _instigator;

        public static void Bind(Transform t, BarrelStyle style)
        {
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = Vector3.up * .68f;
            col.size = new Vector3(1.25f, 1.35f, 1.25f);
            var barrel = t.gameObject.AddComponent<AlchemistBarrel>();
            barrel._homePos = t.position;
            barrel._collider = col;
            barrel._bodyMesh = t.Find("Body");
            barrel._bodyMat = barrel._bodyMesh.GetComponent<Renderer>().sharedMaterial;
            barrel._fuseSpark = t.Find("Body/Spark");
            t.Find("Warning").gameObject.SetActive(false);
            barrel._baseScale = barrel._bodyMesh.localScale;
            barrel._sourceLabel = style.SourceLabel;
            barrel._renderers.AddRange(t.GetComponentsInChildren<Renderer>(true));
            barrel._danger = InkRing.Create(t, "DangerRing", InkRing.Kind.Danger, Inks.Danger, .06f, 2.3f);
            barrel._warningRing = barrel._danger.gameObject;
            barrel._warningRing.SetActive(false);
        }

        private void OnEnable()
        {
            if (!_allBarrels.Contains(this)) _allBarrels.Add(this);
        }

        internal static void Capture(List<Net.BarrelFrame> into)
        {
            foreach (var barrel in _allBarrels)
                into.Add(new Net.BarrelFrame { Alive = barrel._alive, Ignited = barrel._ignited, Position = barrel.transform.position, Fuse = barrel._fuseTimer });
        }

        /// <summary>Online guests copy the host's barrels. Blasts and damage arrive as effects and health.</summary>
        internal static void Follow(List<Net.BarrelFrame> from, List<Net.BarrelFrame> to, float t)
        {
            for (int i = 0; i < _allBarrels.Count && i < from.Count && i < to.Count; i++)
            {
                var barrel = _allBarrels[i];
                var now = from[i];
                if (barrel._alive && !now.Alive) { barrel._alive = barrel._ignited = false; barrel.SetVisualActive(false); barrel._warningRing.SetActive(false); }
                else if (!barrel._alive && now.Alive) barrel.Respawn();
                if (!now.Alive) continue;
                if (now.Ignited && !barrel._ignited) barrel._warningRing.SetActive(true);
                barrel._ignited = now.Ignited;
                barrel._fuseTimer = now.Fuse;
                barrel.transform.position = to[i].Alive ? Vector3.Lerp(now.Position, to[i].Position, t) : now.Position;
                if (now.Ignited) barrel.ShowFuse();
            }
        }

        private void OnDisable()
        {
            _allBarrels.Remove(this);
        }

        public void Ignite(Vector3 hitDir, FighterController instigator, bool immediate = false, float customFuseSec = 0.55f)
        {
            if (!_alive) return;

            if (immediate)
            {
                _ignited = true;
                _fuseTimer = 0.01f;
                _instigator = instigator;
                if (_collider != null) _collider.enabled = false;
                return;
            }

            hitDir.y = 0f;
            if (_ignited)
            {
                if (hitDir.sqrMagnitude > 0.001f)
                    _slideVel += hitDir.normalized * 4.5f;
                return;
            }

            _ignited = true;
            _fuseTimer = customFuseSec;
            _instigator = instigator;
            if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector3.forward;
            _slideVel = hitDir.normalized * 8.5f;

            if (_collider != null) _collider.enabled = false;
            if (_warningRing != null) _warningRing.SetActive(true);
            SoundFX.Play(SfxType.FireballCast, 0.52f, 0.12f);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 1.15f, new Color(1f, 0.62f, 0.14f), 6, 5f, 0.22f, 0.14f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool gameplayActive = MatchManager.Instance != null && MatchManager.Instance.IsGameplayActive;

            if (Net.OnlineRoom.IsWatching && (!_alive || _ignited)) return;
            if (!_alive)
            {
                if (!gameplayActive) return;
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    bool blocked = false;
                    var fighters = MatchManager.Instance.Fighters;
                    for (int i = 0; i < fighters.Count; i++)
                    {
                        var f = fighters[i];
                        if (f != null && f.IsAlive && Vector3.Distance(f.transform.position, _homePos) < 1.5f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (!blocked) Respawn();
                    else _respawnTimer = 0.5f;
                }
                return;
            }

            if (!_ignited)
            {
                if (_fuseSpark != null)
                {
                    float s = 0.24f + Mathf.Sin(Time.time * 9f) * 0.04f;
                    _fuseSpark.localScale = new Vector3(s, s, s);
                }
                return;
            }

            if (!gameplayActive) return;

            _fuseTimer -= dt;

            // Slide & bounce inside arena walls/obstacles
            Vector3 nextPos = transform.position + _slideVel * dt;
            float halfW = ArenaBuilder.Width * 0.5f - 0.62f;
            float halfD = ArenaBuilder.Depth * 0.5f - 0.62f;

            if (nextPos.x < -halfW || nextPos.x > halfW)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -halfW, halfW);
                _slideVel.x = -_slideVel.x * 0.8f;
            }
            if (nextPos.z < -halfD || nextPos.z > halfD)
            {
                nextPos.z = Mathf.Clamp(nextPos.z, -halfD, halfD);
                _slideVel.z = -_slideVel.z * 0.8f;
            }

            // Platforms and breakable walls have no collider.
            if (ArenaBuilder.Instance.SweepElevatedWalls(transform.position, nextPos, .62f, .5f, out _))
            {
                nextPos = transform.position;
                _slideVel *= -.8f;
            }

            Collider[] obs = Physics.OverlapSphere(nextPos + Vector3.up * 0.68f, 0.62f, 1 << 0);
            if (obs.Length > 0)
            {
                Vector3 away = nextPos - obs[0].transform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                {
                    away.Normalize();
                    _slideVel = Vector3.Reflect(_slideVel, away) * 0.8f;
                    nextPos = transform.position + away * 0.08f;
                }
            }

            nextPos.y = 0f;
            transform.position = nextPos;
            _slideVel *= Mathf.Max(0f, 1f - 1.8f * dt);
            ShowFuse();

            if (_fuseTimer < 0.46f)
            {
                var fighters = MatchManager.Instance.Fighters;
                for (int i = 0; i < fighters.Count; i++)
                {
                    var f = fighters[i];
                    if (f == null || !f.IsAlive) continue;
                    Vector3 diff = f.transform.position - transform.position;
                    diff.y = 0f;
                    if (diff.magnitude <= 0.95f)
                    {
                        _fuseTimer = 0f;
                        break;
                    }
                }
            }

            if (_fuseTimer <= 0f) Detonate();
        }

        private void ShowFuse()
        {
            float pulse = PersonalSettings.Current.reducedFlashing ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Time.time * 34f);
            float swell = 1.0f + (1f - Mathf.Max(0f, _fuseTimer) / 0.55f) * 0.22f;
            if (_bodyMesh != null) _bodyMesh.localScale = _baseScale * swell;
            if (_bodyMat != null && _bodyMat.HasProperty("_EmissionColor"))
            {
                _bodyMat.EnableKeyword("_EMISSION");
                _bodyMat.SetColor("_EmissionColor", new Color(1.0f, 0.36f, 0.05f) * (0.35f + pulse * 0.9f));
            }
            // Grows to the exact reach of the blast.
            if (_danger != null) _danger.SetRadius(2.3f + (1f - Mathf.Max(0f, _fuseTimer) / 0.55f) * 1.1f);
        }

        private void Detonate()
        {
            _alive = false;
            _ignited = false;
            _respawnTimer = 14.0f;
            SetVisualActive(false);
            if (_warningRing != null) _warningRing.SetActive(false);

            const float r = 3.4f;
            VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.55f, new Color(1.0f, 0.48f, 0.10f), 18, 10.5f, 0.38f, 0.24f);
            VisualFactory.SpawnRingPulse(transform.position, new Color(1.0f, 0.38f, 0.08f, 0.9f), 0.4f, r, 0.32f);
            SoundFX.Play(SfxType.FireballExplode, 0.92f);
            CameraRig.Instance?.AddShake(0.65f, 0.14f);

            BreakableWall.HitNear(transform.position + Vector3.up * 0.5f, r, BreakableWall.Strength);
            Collider[] cols = Physics.OverlapSphere(transform.position + Vector3.up * 0.5f, r, 1 << 0);
            for (int i = 0; i < cols.Length; i++)
            {
                var crate = cols[i].GetComponent<DestructibleCrate>();
                if (crate != null) crate.Shatter();
            }

            for (int i = 0; i < _allBarrels.Count; i++)
            {
                var b = _allBarrels[i];
                if (b == null || b == this || !b._alive || b._ignited) continue;
                Vector3 diff = b.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 3.6f)
                {
                    Vector3 dir = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.forward;
                    b.Ignite(dir, _instigator, immediate: false, customFuseSec: 0.18f);
                }
            }

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters == null) return;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                if (dist <= r)
                {
                    Vector3 pushDir = dist > 0.01f ? diff / dist : Vector3.forward;
                    f.ReceiveHit(_instigator, pushDir, 1, _sourceLabel);
                }
            }
        }

        private void Respawn()
        {
            _alive = true;
            _ignited = false;
            _slideVel = Vector3.zero;
            transform.position = _homePos;
            if (_bodyMesh != null) _bodyMesh.localScale = _baseScale;
            if (_bodyMat != null && _bodyMat.HasProperty("_EmissionColor"))
                _bodyMat.SetColor("_EmissionColor", Color.black);
            if (_collider != null) _collider.enabled = true;
            if (_warningRing != null) _warningRing.SetActive(false);
            SetVisualActive(true);
            VisualFactory.SpawnRingPulse(_homePos, new Color(1.0f, 0.72f, 0.20f, 0.75f), 0.25f, 1.5f, 0.30f);
        }

        private void SetVisualActive(bool visible)
        {
            for (int i = 0; i < _renderers.Count; i++)
            {
                if (_renderers[i] != null && (_warningRing == null || _renderers[i].gameObject != _warningRing))
                    _renderers[i].enabled = visible;
            }
        }
    }

    /// <summary>
    /// Reactive Courtyard Flower Bed / Coastal Reeds / Crystal Fern / Autumn Bramble:
    /// Springs away when fighters or projectiles brush through it and scatters colorful petals!
    /// </summary>
    public class InteractiveFoliage : MonoBehaviour
    {
        private Transform _swayGroup;
        private Color _petalColor;
        private float _tiltX;
        private float _tiltZ;
        private float _velX;
        private float _velZ;
        private float _burstCooldown;

        public static void Bind(Transform t, Color petalColor)
        {
            var f = t.gameObject.AddComponent<InteractiveFoliage>();
            f._swayGroup = t.Find("Sway");
            f._petalColor = petalColor;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_burstCooldown > 0f) _burstCooldown -= dt;

            bool pushed = false;
            float pushX = 0f, pushZ = 0f;
            var at = transform.position;
            void Brush(Vector3 by, float strength)
            {
                float dx = at.x - by.x, dz = at.z - by.z, square = dx * dx + dz * dz;
                if (square > 1.45f * 1.45f) return;
                pushed = true;
                if (square <= 0.0001f) return;
                strength /= Mathf.Sqrt(square);
                pushX += dx * strength;
                pushZ += dz * strength;
            }

            var fighters = MatchManager.Instance?.Fighters;
            if (fighters != null)
                foreach (var f in fighters)
                    if (f != null && f.IsAlive) Brush(f.transform.position, 0.45f);
            var projs = CombatProjectile.AllActive;
            for (int i = 0; i < projs.Count; i++)
                if (projs[i] != null) Brush(projs[i].transform.position, 0.55f);

            if (pushed)
            {
                _velX += pushZ * 18f * dt;
                _velZ -= pushX * 18f * dt;
                if (_burstCooldown <= 0f)
                {
                    _burstCooldown = 0.55f;
                    VisualFactory.SpawnBurst(at + Vector3.up * 0.5f, _petalColor, 6, 4.2f, 0.42f, 0.11f);
                }
            }

            float breezeX = Mathf.Sin(Time.time * 2.2f + at.x * 0.4f) * 0.04f;
            float breezeZ = Mathf.Cos(Time.time * 1.9f + at.z * 0.4f) * 0.04f;

            _velX += (breezeX - _tiltX) * 48f * dt;
            _velZ += (breezeZ - _tiltZ) * 48f * dt;
            float damp = Mathf.Max(0f, 1f - 9f * dt);
            _velX *= damp;
            _velZ *= damp;
            _tiltX = Mathf.Clamp(_tiltX + _velX * dt, -0.48f, 0.48f);
            _tiltZ = Mathf.Clamp(_tiltZ + _velZ * dt, -0.48f, 0.48f);

            if (_swayGroup != null)
                _swayGroup.localRotation = Quaternion.Euler(_tiltX * Mathf.Rad2Deg, 0f, _tiltZ * Mathf.Rad2Deg);
        }
    }

    /// <summary>
    /// Temporary round-only Relic Shrine pickup (toggleable in game_config.json).
    /// </summary>
    public class RelicShrine : MonoBehaviour
    {
        private static readonly List<RelicShrine> _active = new List<RelicShrine>();

        // One symbol for each blessing. See CombatShapes.Symbol for the letters.
        private static readonly string[] Arrows = {
            ".L...L...L.", "LWL.LWL.LWL", ".O...O...O.", ".O...O...O.", ".O...O...O.", ".O...O...O.", "LOL.LOL.LOL", "L.L.L.L.L.L" };
        private static readonly string[] Dagger = {
            "...W...", "..VWV..", "..VWV..", "..VWV..", "..VWV..", "..VWV..", "GGGGGGG", "...O...", "...O...", "..GGG.." };
        private static readonly string[] Crown = {
            "G...G...G", "GG.GGG.GG", "GGGGGGGGG", "GWGGEGGWG", "GGGGGGGGG", ".GGGGGGG." };
        private static readonly string[] Wing = {
            "TT.......", "TWTT.....", ".TWWTTT..", "TTWWWWWTT", ".TTWWWWWT", "..TTTWWT.", "....TTT.." };

        public RelicBlessingType Blessing { get; private set; }
        private Transform _orb;
        private Color _color;
        private static int _spawned;
        private int _id;

        internal static void Capture(List<Net.ThingFrame> into)
        {
            foreach (var shrine in _active)
                if (shrine != null) into.Add(new Net.ThingFrame { Id = shrine._id, Kind = (int)shrine.Blessing, Owner = -1, Position = shrine.transform.position });
        }

        public static void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null) Destroy(_active[i].gameObject);
            }
            _active.Clear();
        }

        public static string GetBlessingDisplayName(RelicBlessingType type)
        {
            switch (type)
            {
                case RelicBlessingType.SplitRelic: return "MULTISHOT RUNE";
                case RelicBlessingType.PhantomBlade: return "SPECTRAL STRIKE";
                case RelicBlessingType.GiantRelic: return "TITAN FORCE";
                case RelicBlessingType.HasteRune: return "HASTE RUNE";
                default: return "";
            }
        }

        public static RelicShrine SpawnRandom(Vector3 pos)
        {
            RelicBlessingType[] pool =
            {
                RelicBlessingType.SplitRelic,
                RelicBlessingType.PhantomBlade,
                RelicBlessingType.GiantRelic,
                RelicBlessingType.HasteRune
            };
            var pick = pool[Random.Range(0, pool.Length)];
            return Spawn(pos, pick);
        }

        public static RelicShrine Spawn(Vector3 pos, RelicBlessingType blessing)
        {
            Color col = blessing switch
            {
                RelicBlessingType.SplitRelic => Inks.Leaf,
                RelicBlessingType.PhantomBlade => Inks.Violet,
                RelicBlessingType.GiantRelic => Inks.Gold,
                _ => Inks.Teal
            };

            var go = new GameObject($"RelicShrine_{blessing}");
            go.transform.position = new Vector3(pos.x, 0f, pos.z);

            CombatShapes.Block(go.transform, "Base", new Vector3(0f, 0.14f, 0f), new Vector3(1.05f, 0.28f, 1.05f), Inks.Iron);
            CombatShapes.Block(go.transform, "Plinth", new Vector3(0f, 0.4f, 0f), new Vector3(0.74f, 0.24f, 0.74f), Inks.Iron);
            var symbol = CombatShapes.Symbol(go.transform, "RelicSymbol", blessing switch
            {
                RelicBlessingType.SplitRelic => Arrows,
                RelicBlessingType.PhantomBlade => Dagger,
                RelicBlessingType.GiantRelic => Crown,
                _ => Wing
            }, .13f);
            VisualFactory.SpawnRingPulse(pos, col, 0.2f, 2.0f, 0.4f);

            var shrine = go.AddComponent<RelicShrine>();
            shrine.Blessing = blessing;
            shrine._orb = symbol;
            shrine._color = col;
            shrine._id = _spawned = (_spawned + 1) & 0xffff;
            _active.Add(shrine);
            return shrine;
        }

        private void Update()
        {
            if (_orb != null)
            {
                _orb.localPosition = new Vector3(0f, 1.25f + Mathf.Sin(Inks.Step(Time.time) * 4f) * 0.12f, 0f);
            }

            if (MatchManager.Instance == null || !MatchManager.Instance.IsGameplayActive || Net.OnlineRoom.IsWatching) return;

            var fighters = MatchManager.Instance.Fighters;
            for (int i = 0; i < fighters.Count; i++)
            {
                var f = fighters[i];
                if (f == null || !f.IsAlive) continue;

                Vector3 diff = f.transform.position - transform.position;
                diff.y = 0f;
                if (diff.magnitude <= 1.25f)
                {
                    f.GrantRoundBlessing(Blessing);
                    VisualFactory.SpawnBurst(transform.position + Vector3.up * 0.9f, _color, 14, 8f, 0.35f, 0.22f);
                    VisualFactory.SpawnRingPulse(transform.position, _color, 0.3f, 2.6f, 0.32f);
                    SoundFX.Play(SfxType.ShrinePickup, 0.9f);
                    Destroy(gameObject);
                    return;
                }
            }
        }

        private void OnDestroy()
        {
            _active.Remove(this);
        }
    }
}
