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
    /// factory/blender/export_model.py makes the models, their colors and their pictures from the .blend files next to it.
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
            RelicKind.GoldenFoot => "Your leap hurts rivals",
            RelicKind.Angel => "It strikes nearby rivals",
            _ => ""
        };

        /// <summary>The color of its aura and of its texts. Each relic has one of its own.</summary>
        public static Color Ink(RelicKind kind) => Shades(kind).Main;

        internal static Inks.Pastel Shades(RelicKind kind) => kind switch
        {
            RelicKind.SilverArm => Inks.Blue,
            RelicKind.BloodPhial => Inks.Pink,
            RelicKind.Thorn => Inks.Mint,
            RelicKind.GoldenFoot => Inks.Lavender,
            RelicKind.Angel => Inks.Pearl,
            _ => Inks.Butter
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

        private static readonly Dictionary<string, Material> Paints = new();

        internal static Transform Model(Transform parent, string name)
        {
            if (!Paints.TryGetValue(name, out var paint) || paint == null)
            {
                Paints[name] = paint = new Material(Resources.Load<Shader>("Scenery/Surface"))
                    { mainTexture = Resources.Load<Texture2D>("Props/Relics/" + name), enableInstancing = true };
                paint.SetFloat("_Gloss", .45f);
                paint.SetFloat("_Metal", .15f);
            }
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            ArenaProps.Show(t, ArenaProps.Model("Relics", name), paint);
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
    /// An aura in a relic's three pastel shades, around the relic while it waits and around the fighter who has it: a ring on the
    /// floor with shapes of its own for each relic, and a crown of flames behind, which stay low at the sides so that they never
    /// cover anyone. A fighter's outline takes the same color.
    /// </summary>
    internal sealed class RelicAura : MonoBehaviour
    {
        private const float Turn = 2f * Mathf.PI, ShapeSize = .4f;
        private const int Sides = 56, Rays = 32, Shapes = 8, Flames = 9, Sparkles = 10;
        // A flame's width on its way up, and how far up that is.
        private static readonly float[] Up = { 0f, .1f, .24f, .42f, .6f, .78f, .9f, 1f }, Wide = { .45f, .8f, 1f, .93f, .7f, .4f, .2f, 0f };

        private FighterController _owner; // Null around a relic that waits
        private Transform _floor;
        private Mesh _pattern, _flames;
        private bool _visible = true;
        private float _shown = -1f, _radius, _height;
        private Inks.Pastel _ink;
        private Piece[] _shape;

        public Color Ink => _ink.Main;
        public bool Visible => _visible;

        // ---- The shapes ----

        /// <summary>A flat piece with four corners, across and outward, and a slightly larger copy for the dark line around it.</summary>
        private sealed class Piece
        {
            public readonly int Shade; // 0 light, 1 main, 2 deep
            public readonly Vector2[] Corners = new Vector2[4], Line = new Vector2[4];

            public Piece(int shade, params float[] at)
            {
                Shade = shade;
                var middle = Vector2.zero;
                for (int i = 0; i < 4; i++) middle += (Corners[i] = new Vector2(at[i * 2], at[i * 2 + 1])) * .25f;
                for (int i = 0; i < 4; i++) Line[i] = Corners[i] + (Corners[i] - middle).normalized * .13f;
            }
        }

        private static readonly Piece[] Gem = {
            new(1, 0,0, .46f,.55f, 0,1.3f, -.46f,.55f), new(2, 0,0, .46f,.55f, 0,.55f, 0,.55f), new(0, -.46f,.55f, 0,.55f, 0,1.3f, 0,1.3f) };
        private static readonly Piece[] Drop = {
            new(2, 0,-.05f, .4f,.72f, .27f,1.12f, 0,1.25f), new(1, 0,-.05f, 0,1.25f, -.27f,1.12f, -.4f,.72f),
            new(0, -.2f,.68f, -.08f,.72f, -.08f,1f, -.2f,.95f) };
        private static readonly Piece[] ThornyLeaf = {
            new(0, 0,.1f, .16f,.45f, 0,1.4f, -.16f,.45f), new(2, .06f,.05f, .62f,.35f, .72f,.88f, .2f,.6f),
            new(1, -.06f,.05f, -.2f,.6f, -.72f,.88f, -.62f,.35f) };
        private static readonly Piece[] SunRay = {
            new(2, 0,0, .24f,0, 0,1.45f, 0,1.45f), new(0, 0,0, 0,1.45f, 0,1.45f, -.24f,0),
            new(1, .36f,0, .66f,0, .62f,.75f, .62f,.75f), new(1, -.36f,0, -.62f,.75f, -.62f,.75f, -.66f,0) };
        private static readonly Piece[] Chevrons = {
            new(2, 0,.35f, .55f,0, .55f,.3f, 0,.7f), new(1, 0,.35f, 0,.7f, -.55f,.3f, -.55f,0),
            new(1, 0,.95f, .45f,.62f, .45f,.88f, 0,1.3f), new(0, 0,.95f, 0,1.3f, -.45f,.88f, -.45f,.62f) };
        private static readonly Piece[] Feathers = {
            new(0, 0,0, .17f,.6f, 0,1.4f, -.17f,.6f), new(1, .08f,0, .42f,.42f, .62f,1.12f, .2f,.62f),
            new(1, -.08f,0, -.2f,.62f, -.62f,1.12f, -.42f,.42f) };

        private static Piece[] ShapeOf(RelicKind kind) => kind switch
        {
            RelicKind.SilverArm => Gem,
            RelicKind.BloodPhial => Drop,
            RelicKind.Thorn => ThornyLeaf,
            RelicKind.GoldenFoot => Chevrons,
            RelicKind.Angel => Feathers,
            _ => SunRay
        };

        public static RelicAura Create(Transform parent, RelicKind kind, float radius, float height, FighterController owner = null)
        {
            var aura = new GameObject("RelicAura").AddComponent<RelicAura>();
            aura.transform.SetParent(parent, false);
            aura._ink = Relics.Shades(kind);
            aura._shape = ShapeOf(kind);
            aura._owner = owner;
            aura._radius = radius;
            aura._height = height;
            aura._floor = new GameObject("Floor").transform;
            aura._floor.SetParent(aura.transform, false);
            aura._pattern = Draw(aura._floor, "Pattern");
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

        private void LateUpdate()
        {
            transform.rotation = Quaternion.identity;
            bool visible = _owner == null || (_owner.IsAlive && !(_owner.IsBot && _owner.IsStealthed));
            if (_visible != visible)
            {
                _visible = visible;
                foreach (Transform part in transform) part.gameObject.SetActive(visible);
            }
            // The ring stays on the ground when its fighter jumps.
            if (_owner != null) _floor.position = new Vector3(transform.position.x, _owner.GroundHeight, transform.position.z);
            float time = Inks.Step(Time.time);
            if (time == _shown || !visible) return;
            _shown = time;

            var tiles = CombatShapes.TileMesh.Shared;
            DrawPattern(tiles, time);
            tiles.Build(_pattern);
            for (int i = 0; i < Flames; i++) DrawFlame(tiles, i, time);
            for (int i = 0; i < Sparkles; i++) DrawSparkle(tiles, i, time);
            tiles.Build(_flames);
        }

        // ---- On the floor ----

        private static void Band(CombatShapes.TileMesh tiles, float inner, float outer, float y, Color ink)
        {
            Vector3 At(int i, float r) => new(Mathf.Cos(i * Turn / Sides) * r, y, Mathf.Sin(i * Turn / Sides) * r);
            for (int i = 0; i < Sides; i++) tiles.Quad(At(i, inner), At(i, outer), At(i + 1, outer), At(i + 1, inner), ink);
        }

        /// <summary>Puts a piece on the floor in one direction, starting at a distance from the middle.</summary>
        private static void Lay(CombatShapes.TileMesh tiles, float angle, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float y, float from, float size, Color ink)
        {
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            Vector3 At(Vector2 p)
            {
                float far = from + p.y * size, across = p.x * size;
                return new Vector3(cos * far + sin * across, y, sin * far - cos * across);
            }
            tiles.Quad(At(a), At(b), At(c), At(d), ink);
        }

        private static void Diamond(CombatShapes.TileMesh tiles, float angle, float half, float length, float y, float from, Color ink) =>
            Lay(tiles, angle, new Vector2(0, -length), new Vector2(half, 0), new Vector2(0, length), new Vector2(-half, 0), y, from, 1f, ink);

        private Color Shade(int shade) => shade == 0 ? _ink.Light : shade == 1 ? _ink.Main : _ink.Deep;

        private void DrawPattern(CombatShapes.TileMesh tiles, float time)
        {
            float turn = time * .3f;
            var line = _ink.Line;
            Band(tiles, _radius - .17f, _radius + .06f, .05f, line);
            Band(tiles, _radius - .135f, _radius - .06f, .053f, _ink.Deep);
            Band(tiles, _radius - .06f, _radius + .025f, .053f, _ink.Light);

            // Rows of diamonds that shrink outward. Each row swells a moment after the one inside it.
            for (int row = 0; row < 5; row++)
            {
                float half = (.074f - .0115f * row) * (.85f + .15f * Mathf.Sin(time * 3f - row * 1.1f));
                var ink = Shade((row + 1) / 2);
                for (int i = 0; i < Rays; i++)
                    Diamond(tiles, (i + .5f * (row % 2)) * Turn / Rays - turn * .5f, half, half * 1.3f, .047f, _radius + .18f + row * .16f, ink);
            }

            for (int i = 0; i < Shapes; i++)
            {
                float angle = i * Turn / Shapes + turn;
                foreach (var piece in _shape)
                {
                    var p = piece.Line;
                    Lay(tiles, angle, p[0], p[1], p[2], p[3], .056f, _radius + .1f, ShapeSize, line);
                    p = piece.Corners;
                    Lay(tiles, angle, p[0], p[1], p[2], p[3], .059f, _radius + .1f, ShapeSize, Shade(piece.Shade));
                }
                // A stud on the ring between two shapes.
                float between = angle + .5f * Turn / Shapes;
                Diamond(tiles, between, .075f, .075f, .0605f, _radius - .045f, line);
                Diamond(tiles, between, .045f, .045f, .062f, _radius - .045f, _ink.Light);
            }
        }

        // ---- In the air ----

        /// <summary>A flame with a dark line, a bright side, a shaded side and a pale heart.</summary>
        private void DrawFlame(CombatShapes.TileMesh tiles, int i, float time)
        {
            const float line = .035f;
            float angle = (-4f + 188f * i / (Flames - 1)) * Mathf.Deg2Rad, back = Mathf.Max(0f, Mathf.Sin(angle));
            bool small = i % 2 == 1;
            float flicker = 1f + .13f * Mathf.Sin(time * 3.6f + i * 2.4f) + .05f * Mathf.Sin(time * 7.1f + i);
            float tall = _height * (.15f + .29f * back) * (small ? .72f : 1f) * flicker;
            float half = (.13f + .1f * back) * (_radius / 1.1f) * (small ? .85f : 1f);
            var foot = new Vector3(Mathf.Cos(angle) * _radius * .98f, .07f, Mathf.Sin(angle) * _radius * .98f);

            // It sways more toward its tip, and those at the sides lean out.
            float Middle(int k) => (Mathf.Sin(Up[k] * 3.4f - time * 4f + i * 1.9f) * .075f + Mathf.Cos(angle) * .1f * Up[k]) * Up[k] * 1.6f;
            int last = Up.Length - 1;
            // From one side to the other, as shares of the half width.
            void Strip(float left, float right, float edge, float rise, float lift, Color ink)
            {
                Vector2 At(int k, float side, float way)
                {
                    bool tip = edge > 0f && k == last;
                    return new Vector2(Middle(k) + half * Wide[k] * side + (tip ? 0f : edge * way), Up[k] * tall * rise + lift + (tip ? edge * 2.2f : 0f));
                }
                for (int k = 0; k < last; k++) tiles.Quad(foot, At(k, left, -1f), At(k, right, 1f), At(k + 1, right, 1f), At(k + 1, left, -1f), ink);
            }
            Strip(-1f, 1f, line, 1f, 0f, _ink.Line);
            Strip(-1f, 0f, 0f, 1f, 0f, _ink.Main);
            Strip(0f, 1f, 0f, 1f, 0f, _ink.Deep);
            Strip(-.42f, .3f, 0f, .72f, tall * .02f, _ink.Light);

            // An ember that has just left the tip.
            float gone = Mathf.Repeat(time * .9f + i * .37f, 1f), size = .05f * (1f - gone);
            if (size > .012f) tiles.Add(foot, new Vector2(Middle(last), tall + .08f + gone * .4f), size, _ink.Main);
        }

        // The same for the same numbers, from 0 to 1.
        private static float Hash(float a, float b) => Mathf.Repeat(Mathf.Sin(a * 12.99f + b * 78.23f) * 43758.55f, 1f);

        /// <summary>A small cross that rises and twinkles.</summary>
        private void DrawSparkle(CombatShapes.TileMesh tiles, int i, float time)
        {
            const float half = .031f;
            float age = time * (.34f + .26f * Hash(i, 1f)) + Hash(i, 2f), up = Mathf.Repeat(age, 1f);
            float around = Turn * Hash(i, Mathf.Floor(age)), far = _radius * (1.12f - .2f * up);
            var at = new Vector3(Mathf.Cos(around) * far, .15f + up * _height * .8f, Mathf.Sin(around) * far);
            int arms = up > .12f && up < .85f ? 2 - Mathf.Abs((int)(time * 6f + i) % 4 - 2) : 0;
            tiles.Add(at, Vector2.zero, half, _ink.Light);
            for (int arm = 1; arm <= arms; arm++)
            {
                float reach = arm * half * 2f;
                var ink = arm < arms ? _ink.Light : _ink.Main;
                tiles.Add(at, new Vector2(reach, 0), half, ink);
                tiles.Add(at, new Vector2(-reach, 0), half, ink);
                tiles.Add(at, new Vector2(0, reach), half, ink);
                tiles.Add(at, new Vector2(0, -reach), half, ink);
            }
        }

        private void OnDestroy()
        {
            Destroy(_pattern);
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
