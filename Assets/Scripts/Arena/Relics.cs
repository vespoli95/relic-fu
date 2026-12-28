using System.Collections.Generic;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Arena
{
    public enum RelicKind { None, SilverArm, BloodPhial, Thorn, GoldenSkull, GoldenFoot, Angel }

    /// <summary>
    /// How each relic looks and what players read about it. What a relic does is in Combat/FighterRelic.cs.
    /// The models and their pictures are made by factory/props/make_relics.py.
    /// </summary>
    public static class Relics
    {
        public static readonly RelicKind[] All =
            { RelicKind.SilverArm, RelicKind.BloodPhial, RelicKind.Thorn, RelicKind.GoldenSkull, RelicKind.GoldenFoot, RelicKind.Angel };

        public static string Name(RelicKind kind) => kind switch
        {
            RelicKind.SilverArm => "Silver Arm",
            RelicKind.BloodPhial => "Blood Phial",
            RelicKind.Thorn => "Thorn",
            RelicKind.GoldenSkull => "Golden Skull",
            RelicKind.GoldenFoot => "Golden Foot",
            RelicKind.Angel => "Angel",
            _ => ""
        };

        /// <summary>What it does for the one who has it, in a few words.</summary>
        public static string Effect(RelicKind kind) => kind switch
        {
            RelicKind.SilverArm => "Your hits throw rivals far",
            RelicKind.BloodPhial => "Your hits heal you",
            RelicKind.Thorn => "Whoever hits you gets hurt",
            RelicKind.GoldenSkull => "Survive one knockout",
            RelicKind.GoldenFoot => "Your dash hurts rivals",
            RelicKind.Angel => "It strikes nearby rivals",
            _ => ""
        };

        /// <summary>The color of its aura and of its texts. Each relic has one of its own.</summary>
        public static Color Ink(RelicKind kind) => kind switch
        {
            RelicKind.SilverArm => Inks.Ice,
            RelicKind.BloodPhial => Inks.Ember,
            RelicKind.Thorn => Inks.Leaf,
            RelicKind.GoldenFoot => Inks.Violet,
            RelicKind.Angel => Inks.Ivory,
            _ => Inks.Gold
        };

        // ---- The last thing that happened, for the picture on the screen ----

        /// <summary>The relic that appeared or was picked up last.</summary>
        public static RelicKind NewsOf { get; private set; }
        /// <summary>The slot of the fighter who picked it up, or -1 if it has just appeared.</summary>
        public static int NewsFor { get; private set; }
        private static float _newsAt;
        public static float NewsAge => NewsOf == RelicKind.None ? float.MaxValue : Time.unscaledTime - _newsAt;

        internal static void Tell(RelicKind kind, int slot)
        {
            NewsOf = kind;
            NewsFor = slot;
            _newsAt = Time.unscaledTime;
        }

        // ---- Models ----

        /// <summary>The camera looks down steeply, so relics hover and lean back to show their front. They only turn to and fro.</summary>
        internal static readonly Quaternion Lean = Quaternion.Euler(38f, 0f, 0f);

        private static Material _paint;

        internal static Transform Model(Transform parent, string name)
        {
            if (_paint == null)
                _paint = new Material(Resources.Load<Shader>("Scenery/Surface"))
                    { mainTexture = Resources.Load<Texture2D>("Props/Relics/inks"), enableInstancing = true };
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            ArenaProps.Show(t, ArenaProps.Model("Relics", name), _paint);
            return t;
        }
    }

    /// <summary>
    /// A relic that waits to be picked up: a new one on an altar in a beam of light, or one that a fighter dropped.
    /// </summary>
    public class RelicShrine : MonoBehaviour
    {
        private const float Reach = 1.25f, DropPause = .6f;
        private const int DroppedKind = 100; // Online, a dropped relic has its kind plus this.

        private static readonly List<RelicShrine> _active = new List<RelicShrine>();
        public static IReadOnlyList<RelicShrine> Active => _active;
        private static RelicKind _last;
        private static int _spawned;

        public RelicKind Kind { get; private set; }
        public bool Dropped { get; private set; }
        /// <summary>Above the relic on the screen, where its name goes.</summary>
        public Vector3 Top => transform.position + (Dropped ? new Vector3(0f, 1.6f, .8f) : new Vector3(0f, 2.3f, 1f));

        private Transform _model;
        private float _age;
        private int _id;

        /// <summary>Whether a new relic stands on its altar. Dropped ones don't count.</summary>
        public static bool IsOneWaiting => _active.Exists(shrine => shrine != null && !shrine.Dropped);

        internal static void Capture(List<Net.ThingFrame> into)
        {
            foreach (var shrine in _active)
                if (shrine != null) into.Add(new Net.ThingFrame {
                    Id = shrine._id, Kind = (int)shrine.Kind + (shrine.Dropped ? DroppedKind : 0), Owner = -1, Position = shrine.transform.position });
        }

        internal static RelicShrine SpawnPuppet(Net.ThingFrame thing) => Spawn(thing.Position,
            (RelicKind)Mathf.Clamp(thing.Kind % DroppedKind, (int)RelicKind.SilverArm, (int)RelicKind.Angel), thing.Kind >= DroppedKind);

        public static void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null) Destroy(_active[i].gameObject);
            }
            _active.Clear();
        }

        /// <summary>A new relic, never the same kind twice in a row.</summary>
        public static RelicShrine SpawnRandom(Vector3 pos)
        {
            RelicKind pick;
            do pick = Relics.All[Random.Range(0, Relics.All.Length)]; while (pick == _last);
            _last = pick;
            SoundFX.Play(SfxType.RelicAppears, .8f, 0f);
            return Spawn(pos, pick);
        }

        /// <summary>Leaves a relic where its fighter fell, or at the nearest spot others can reach.</summary>
        public static RelicShrine Drop(Vector3 pos, RelicKind kind)
        {
            pos.y = 0f;
            float safe = Mathf.Max(0f, (MatchManager.Instance != null ? MatchManager.Instance.CurrentSuddenDeathRadius : float.MaxValue) - 2f);
            return Spawn(ArenaBuilder.ClampToSafeArenaPoint(Vector3.ClampMagnitude(pos, safe)), kind, true);
        }

        public static RelicShrine Spawn(Vector3 pos, RelicKind kind, bool dropped = false)
        {
            var ink = Relics.Ink(kind);
            var go = new GameObject($"RelicShrine_{kind}");
            go.transform.position = pos;

            var shrine = go.AddComponent<RelicShrine>();
            shrine.Kind = kind;
            shrine.Dropped = dropped;
            if (!dropped)
            {
                Relics.Model(go.transform, "altar").localScale = Vector3.one * .75f;
                Relics.Tell(kind, -1);
            }
            shrine._model = Relics.Model(go.transform, kind.ToString());
            shrine._model.localScale = Vector3.one * (dropped ? .85f : 1f);
            RelicAura.Create(go.transform, kind, dropped ? .85f : 1.1f, dropped ? 1.8f : 3.4f);
            shrine._id = _spawned = (_spawned + 1) & 0xffff;
            shrine.Move();
            VisualFactory.SpawnRingPulse(pos, ink, .2f, dropped ? 1.6f : 3f, .4f);
            _active.Add(shrine);
            return shrine;
        }

        private void Move()
        {
            float time = Inks.Step(_age);
            _model.localPosition = new Vector3(0f, (Dropped ? .3f : .7f) + Mathf.Sin(time * 3f) * .07f, -.1f);
            _model.localRotation = Relics.Lean * Quaternion.Euler(0f, Mathf.Sin(time * 1.4f) * 22f, 0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            Move();
            var match = MatchManager.Instance;
            if (match == null || !match.IsGameplayActive || Net.OnlineRoom.IsWatching || (Dropped && _age < DropPause)) return;

            FighterController finder = null;
            float nearest = Reach;
            foreach (var fighter in match.Fighters)
            {
                if (fighter == null || !fighter.IsAlive) continue;
                Vector3 way = fighter.transform.position - transform.position;
                if (Mathf.Abs(way.y) > 1.6f) continue;
                way.y = 0f;
                if (way.magnitude > nearest) continue;
                nearest = way.magnitude;
                finder = fighter;
            }
            if (finder == null) return;

            finder.TakeRelic(Kind);
            VisualFactory.SpawnBurst(transform.position + Vector3.up * .9f, Relics.Ink(Kind), 16, 8f, .4f, .24f);
            VisualFactory.SpawnRingPulse(transform.position, Relics.Ink(Kind), .3f, 2.6f, .32f);
            SoundFX.Play(SfxType.ShrinePickup, .9f);
            _active.Remove(this);
            Destroy(gameObject);
        }

        private void OnDestroy() => _active.Remove(this);
    }

    /// <summary>
    /// A glow in a relic's color, around the relic while it waits and around the fighter who has it: light on the floor that thins
    /// out in tiles, and flames that lick up around them, tall behind and low in front so that they never cover anyone.
    /// A fighter's outline takes the same color.
    /// </summary>
    internal sealed class RelicAura : MonoBehaviour
    {
        private const float Tile = .11f;
        private const int Flames = 26, Sparks = 14;
        private FighterController _owner; // Null around a relic that waits
        private Transform _floor;
        private Mesh _light, _flames;
        private bool _visible = true;
        private float _shown = -1f, _radius, _height;

        public Color Ink { get; private set; }
        public bool Visible => _visible;

        public static RelicAura Create(Transform parent, RelicKind kind, float radius, float height, FighterController owner = null)
        {
            var aura = new GameObject("RelicAura").AddComponent<RelicAura>();
            aura.transform.SetParent(parent, false);
            aura.Ink = Relics.Ink(kind);
            aura._owner = owner;
            aura._radius = radius;
            aura._height = height;
            aura._floor = new GameObject("Floor").transform;
            aura._floor.SetParent(aura.transform, false);
            InkRing.Create(aura._floor, "Ring", InkRing.Kind.Ring, aura.Ink, .06f, radius);
            aura._light = Draw(aura._floor, "Light");
            aura._flames = Draw(aura.transform, "Flames");
            aura.LateUpdate();
            return aura;
        }

        private static Mesh Draw(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh();
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Inks.Tiles;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return mesh;
        }

        // The same for the same numbers, from 0 to 1.
        private static float Hash(float a, float b) => Mathf.Repeat(Mathf.Sin(a * 12.99f + b * 78.23f) * 43758.55f, 1f);

        private void LateUpdate()
        {
            transform.rotation = Quaternion.identity;
            bool visible = _owner == null || (_owner.IsAlive && !(_owner.IsBot && _owner.IsStealthed));
            if (_visible != visible)
            {
                _visible = visible;
                foreach (Transform part in transform) part.gameObject.SetActive(visible);
            }
            // The light stays on the ground when its fighter jumps.
            if (_owner != null) _floor.position = new Vector3(transform.position.x, _owner.GroundHeight, transform.position.z);
            float time = Inks.Step(Time.time);
            if (time == _shown || !visible) return;
            _shown = time;

            var tiles = CombatShapes.TileMesh.Shared;
            float reach = _radius * 1.7f;
            int cells = Mathf.CeilToInt(reach / Tile);
            // Fewer and fewer tiles toward the edge. They change a few times a second, so the light shimmers.
            float turn = Mathf.Floor(time * 4f);
            for (int z = -cells; z <= cells; z++)
            for (int x = -cells; x <= cells; x++)
            {
                float far = new Vector2(x, z).magnitude * Tile;
                if (far < _radius || far > reach) continue;
                float share = 1f - (far - _radius) / (reach - _radius);
                if (Hash(x + 50, z + 50 + turn * .37f) < share * share * .62f)
                    tiles.Add(new Vector3(x * Tile, .05f, z * Tile), Vector2.zero, Tile * .5f, Ink, true);
            }
            tiles.Build(_light);

            for (int i = 0; i < Flames; i++)
            {
                float angle = i * 2f * Mathf.PI / Flames, back = Mathf.Sin(angle) * .5f + .5f;
                float flicker = .62f + .38f * Mathf.Sin(time * 6.3f + i * 2.4f) * Mathf.Sin(time * 4.1f + i * 1.7f);
                float tall = _height * .72f * Mathf.Lerp(.1f, 1f, back) * flicker;
                int count = Mathf.CeilToInt(tall / .13f);
                for (int k = 0; k < count; k++)
                {
                    float share = k / (float)count;
                    var foot = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (_radius * (.96f - .22f * share));
                    tiles.Add(foot + Vector3.up * (.08f + share * tall), Vector2.zero, Mathf.Lerp(.085f, .03f, share), Ink);
                }
            }
            for (int i = 0; i < Sparks; i++)
            {
                float speed = .55f + .5f * Hash(i, 1f), age = time * speed + Hash(i, 2f), up = Mathf.Repeat(age, 1f);
                float around = 2f * Mathf.PI * Hash(i, Mathf.Floor(age)), out_ = _radius * (.92f - .2f * up);
                float half = .065f * Mathf.Min(1f, 1.5f * (1f - up));
                if (half > .02f)
                    tiles.Add(new Vector3(Mathf.Cos(around) * out_, .1f + up * _height, Mathf.Sin(around) * out_), Vector2.zero, half, Ink);
            }
            tiles.Build(_flames);
        }

        private void OnDestroy()
        {
            Destroy(_light);
            Destroy(_flames);
        }
    }

    /// <summary>The angel of a fighter who has that relic. It only shows itself to strike: out to the rival, and back.</summary>
    internal sealed class AngelFlight : MonoBehaviour
    {
        private const float Size = .85f, Seconds = .7f;
        private FighterController _owner;
        private Vector3 _at;
        private float _age;

        public static AngelFlight Create(FighterController owner, Vector3 at)
        {
            var model = Relics.Model(null, RelicKind.Angel.ToString());
            model.localScale = Vector3.one * (Size * owner.FighterScale);
            model.rotation = Relics.Lean;
            var flight = model.gameObject.AddComponent<AngelFlight>();
            flight._owner = owner;
            flight._at = at + new Vector3(0f, .9f, .3f);
            flight.LateUpdate();
            return flight;
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            float t = _age / Seconds;
            if (_owner == null || t >= 1f) { Destroy(gameObject); return; }
            var home = _owner.transform.position + Vector3.up * .9f;
            // There almost at once, a moment with the rival, and back.
            transform.position = Vector3.Lerp(home, _at, t < .2f ? t * 5f : t < .6f ? 1f : (1f - t) / .4f);
        }
    }
}
