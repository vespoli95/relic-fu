using System;
using System.Collections.Generic;
using UnityEngine;

namespace RelicRumble.Arena
{
    /// <summary>
    /// The moat around an arena that doesn't stand in the sea. It keeps its width in every size of arena, and goes around the
    /// buildings outside the walls. It is only for show: nothing here has a collider, and nobody swims in it.
    /// Everything is made from one number, how far a point is outside the inner bank, so the water, the banks and the ground
    /// between them and the walls always meet.
    /// </summary>
    public sealed class ArenaMoat : MonoBehaviour
    {
        /// <summary>From the edge of the floor to the water, and the water's width. The lowered drawbridge reaches from bank to bank.</summary>
        internal const float Shore = 1.6f, Width = 2.4f;
        /// <summary>Behind the arena it gets this wide, or the wall there would hide it from the camera.</summary>
        internal const float WidthBehind = 4f;
        /// <summary>How wide the stones of the banks are.</summary>
        internal const float Bank = .36f;
        private const float RoadSide = 1.65f, AroundBuildings = .3f, Cell = .5f, StoneLength = 1.3f;
        private const float WaterTop = -.38f, BankTop = -.13f, GroundTop = -.19f, Foot = -.55f, ChannelFoot = -1.15f, GlowTop = -.78f, GlowWidth = .4f;
        private const float Farthest = 6;

        private static readonly string[] OldGround = { "CastleTerraceStep", "RuinMossTerrace", "HarborSeaWallBase", "SanctumPlinth" };
        /// <summary>The buildings that are in the wall, on it, or over the road on the other side.</summary>
        private static readonly string[] NotAround = { "curtain", "corner", "gatehouse", "bartizan", "barbican" };

        private Vector2[] _floor;
        private float _depth;
        /// <summary>The middle of the road's end, where the lowered drawbridge meets it.</summary>
        private Vector2 _road;
        private readonly List<Rect> _buildings = new();
        private readonly List<UnityEngine.Object> _made = new();

        /// <summary>
        /// How far a point is from the inner bank. It is in the water from 0 to Width, and below 0 on the castle's side. Where the moat
        /// is wider, it counts in longer metres, so that the far bank is always at Width.
        /// </summary>
        public float Beyond(float x, float z) => Beyond(x, z, FromFloor(x, z));

        private float Beyond(float x, float z, float fromFloor)
        {
            float beyond = FromBank(x, z, fromFloor);
            if (beyond > 0) beyond *= Width / WidthAt(z);
            // The road stands on the far side, even in a notch so narrow that the water from both sides would meet in it.
            float beside = Mathf.Max(Mathf.Abs(x - _road.x) - RoadSide, z - _road.y, 0);
            return Mathf.Max(beyond, Width - 4 * beside);
        }

        private float WidthAt(float z) => Mathf.Lerp(Width, WidthBehind, z / (_depth * .5f));

        private float FromBank(float x, float z, float fromFloor)
        {
            float beyond = fromFloor - Shore;
            foreach (var room in _buildings)
            {
                float dx = Mathf.Max(room.xMin - x, x - room.xMax), dz = Mathf.Max(room.yMin - z, z - room.yMax);
                float outside = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dz, 0) * Mathf.Max(dz, 0));
                beyond = Mathf.Min(beyond, (outside > 0 ? outside : Mathf.Max(dx, dz)) - AroundBuildings);
            }
            return beyond;
        }

        /// <summary>From the edge of the floor, and below 0 on it.</summary>
        private float FromFloor(float x, float z)
        {
            var at = new Vector2(x, z);
            float nearest = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = _floor.Length - 1; i < _floor.Length; j = i++)
            {
                Vector2 a = _floor[j], along = _floor[i] - a, way = at - a;
                nearest = Mathf.Min(nearest, (way - along * Mathf.Clamp01(Vector2.Dot(way, along) / along.sqrMagnitude)).sqrMagnitude);
                if (_floor[i].y > z != a.y > z && x < along.x * (z - a.y) / along.y + a.x) inside = !inside;
            }
            return inside ? -Mathf.Sqrt(nearest) : Mathf.Sqrt(nearest);
        }

        /// <param name="stretched">Holds the old surroundings. It has the arena's stretching.</param>
        /// <param name="inks">The paint of the arena's own models, for the stones.</param>
        internal static void Build(ArenaScenery scenery, Transform stretched, ArenaThemeBlueprint bp, float w, float d, Material inks)
        {
            if (bp.Moat.Speed <= 0) return; // It stands in the sea.
            var moat = new GameObject("Moat").AddComponent<ArenaMoat>();
            moat.transform.SetParent(scenery.transform, false);
            moat._depth = d;
            var gate = ArenaBuilder.GateOf(bp, w, d);
            moat._road = new Vector2(gate.x, gate.z - Drawbridge.Hinge - Drawbridge.Length);
            moat._floor = Array.ConvertAll(bp.Polygon, p => new Vector2(p.x * w, -p.y * d));
            foreach (Transform part in scenery.transform.Find("Castle"))
            {
                if (Named(part, NotAround)) continue;
                var box = part.GetComponent<MeshRenderer>().bounds;
                moat._buildings.Add(Rect.MinMaxRect(box.min.x, box.min.z, box.max.x, box.max.z));
            }
            moat.MoveScenery(scenery, stretched);
            moat.Draw(stretched, bp, inks);
        }

        // ---- What it looks like

        private void Draw(Transform stretched, ArenaThemeBlueprint bp, Material inks)
        {
            // The old ground around the walls is wider than the inner bank. The new one keeps its paint.
            Material ground = null, glow = null;
            foreach (Transform t in stretched)
            {
                if (Array.IndexOf(OldGround, t.name) >= 0) ground = t.GetComponent<MeshRenderer>().sharedMaterial;
                else if (t.name == "LeylineHaloOuter") glow = t.GetComponent<MeshRenderer>().sharedMaterial;
                else continue;
                t.gameObject.SetActive(false);
            }
            var grid = new Grid(this);

            var water = new Material(Resources.Load<Shader>("Scenery/Water")) { color = bp.Moat.Water };
            water.SetColor("_Deep", bp.Moat.Deep);
            water.SetColor("_Glow", bp.Moat.Glow);
            water.SetColor("_Foam", bp.Moat.Foam);
            water.SetFloat("_Speed", bp.Moat.Speed);
            water.SetFloat("_Band", Width);
            _made.Add(water);
            var surface = new Shape();
            grid.Fill(surface, 0, Width, WaterTop, (_, _, beyond) => new Vector2(beyond, 0));
            Show("Water", surface, water);

            var land = new Shape();
            grid.Fill(land, bp.Fall == FallKind.None ? float.MinValue : -Shore, 0, GroundTop, (x, z, _) => new Vector2(x, z));
            var stones = new Shape();
            foreach (var bank in grid.Trace(0)) LayStones(stones, bank, -Bank, 0);
            foreach (var bank in grid.Trace(Width)) LayStones(stones, bank, 0, Bank);
            if (glow != null)
            {
                // There is no ground under this arena, so the moat is a channel that hangs in the air, with the glow around it.
                foreach (var side in grid.Trace(Width + Bank * .5f))
                    for (int i = 0; i < side.Count; i++)
                    {
                        Vector2 a = side[i], b = side[(i + 1) % side.Count];
                        float length = (b - a).magnitude;
                        land.Quad(At(a, BankTop - .1f), At(b, BankTop - .1f), At(b, ChannelFoot), At(a, ChannelFoot), Out(a, b),
                            Vector2.zero, new Vector2(length, 0), new Vector2(length, 1), new Vector2(0, 1));
                    }
                var strip = new Shape();
                grid.Fill(strip, Width, Width + Bank + GlowWidth, GlowTop, (x, z, _) => new Vector2(x, z));
                Show("Glow", strip, glow);
            }
            Show("Ground", land, ground);
            Show("Banks", stones, inks);
        }

        private void Show(string part, Shape shape, Material paint)
        {
            var go = new GameObject(part);
            go.transform.SetParent(transform, false);
            var mesh = shape.Build();
            _made.Add(mesh);
            ArenaProps.Show(go.transform, mesh, paint);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Vector3 At(Vector2 p, float y) => new(p.x, y, p.y);
        /// <summary>Banks run with the castle on their left, so this points away from it.</summary>
        private static Vector3 Out(Vector2 from, Vector2 to) => new Vector3(to.y - from.y, 0, from.x - to.x).normalized;

        /// <summary>One row of stones along a bank, on a dark bed that shows between them and as their outline.</summary>
        private static void LayStones(Shape shape, List<Vector2> bank, float inner, float outer)
        {
            const float line = .045f;
            int count = bank.Count, stone = 0;
            Vector2 Side(int i) { var o = Out(bank[(i + count) % count], bank[(i + 1) % count]); return new Vector2(o.x, o.z); }
            // Where two runs meet, both end on the line between them.
            Vector2 Joint(int i)
            {
                Vector2 before = Side(i - 1), after = Side(i);
                return (before + after) / Mathf.Max(.6f, 1 + Vector2.Dot(before, after));
            }
            for (int i = 0; i < count; i++)
            {
                Vector2 from = bank[i], to = bank[(i + 1) % count], side = Side(i), start = Joint(i), end = Joint(i + 1);
                float length = (to - from).magnitude;
                shape.Block(from + start * (inner - line), to + end * (inner - line), to + end * (outer + line), from + start * (outer + line), BankTop - .05f, Foot, Ink.Line, Ink.Line);
                int stones = Mathf.Max(1, Mathf.RoundToInt(length / StoneLength));
                float gap = Mathf.Min(.03f, length * .1f) / length;
                for (int k = 0; k < stones; k++, stone++)
                {
                    // The same every time, but without a pattern.
                    int kind = (stone * 7 + stone * stone * 3) % 11;
                    float a = (float)k / stones + gap, b = (k + 1f) / stones - gap;
                    Vector2 sa = k == 0 ? start : side, sb = k == stones - 1 ? end : side, pa = Vector2.Lerp(from, to, a), pb = Vector2.Lerp(from, to, b);
                    shape.Block(pa + sa * inner, pb + sb * inner, pb + sb * outer, pa + sa * outer, BankTop - kind % 3 * .012f, Foot,
                        kind < 3 ? Ink.Pale : kind < 8 ? Ink.Stone : Ink.Shade, Ink.Shade);
                }
            }
        }

        /// <summary>Places in the arena's colour image. See NAMES and SHADES in factory/props/make_props.py.</summary>
        private enum Ink { Line = 9, Stone = 10, Shade = 11, Pale = 12 }

        private sealed class Shape
        {
            private readonly List<Vector3> _points = new(), _normals = new();
            private readonly List<Vector2> _uv = new();
            private readonly List<int> _triangles = new();

            public int Add(Vector3 at, Vector3 normal, Vector2 uv)
            {
                _points.Add(at);
                _normals.Add(normal);
                _uv.Add(uv);
                return _points.Count - 1;
            }

            /// <summary>Turns it so that it shows from the side its normal points to.</summary>
            public void Triangle(int a, int b, int c)
            {
                bool turned = Vector3.Dot(Vector3.Cross(_points[b] - _points[a], _points[c] - _points[a]), _normals[a]) < 0;
                _triangles.Add(a);
                _triangles.Add(turned ? c : b);
                _triangles.Add(turned ? b : c);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = Add(a, normal, ua);
                Add(b, normal, ub);
                Add(c, normal, uc);
                Add(d, normal, ud);
                Triangle(i, i + 1, i + 2);
                Triangle(i, i + 2, i + 3);
            }

            /// <summary>A flat top with four sides, from its corners in order.</summary>
            public void Block(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float top, float foot, Ink ink, Ink sides)
            {
                var color = new Vector2(((int)ink + .5f) / 16, .5f);
                var side = new Vector2(((int)sides + .5f) / 16, .5f);
                Quad(At(a, top), At(b, top), At(c, top), At(d, top), Vector3.up, color, color, color, color);
                var middle = (a + b + c + d) * .25f;
                foreach (var (from, to) in new[] { (a, b), (b, c), (c, d), (d, a) })
                {
                    var normal = Out(from, to);
                    if (Vector3.Dot(normal, At((from + to) * .5f - middle, 0)) < 0) normal = -normal;
                    Quad(At(from, top), At(to, top), At(to, foot), At(from, foot), normal, side, side, side, side);
                }
            }

            public Mesh Build()
            {
                var mesh = new Mesh();
                if (_points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(_points);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>Samples Beyond over the whole castle, in triangles, and cuts out whatever lies between two distances.</summary>
        private sealed class Grid
        {
            private readonly float _left, _bottom;
            private readonly int _columns, _rows;
            private readonly float[] _beyond;
            private readonly bool[] _underFloor;

            public Grid(ArenaMoat moat)
            {
                float left = float.MaxValue, bottom = float.MaxValue, right = float.MinValue, top = float.MinValue;
                void Include(float x, float z)
                {
                    left = Mathf.Min(left, x);
                    bottom = Mathf.Min(bottom, z);
                    right = Mathf.Max(right, x);
                    top = Mathf.Max(top, z);
                }
                foreach (var p in moat._floor) Include(p.x, p.y);
                foreach (var b in moat._buildings) { Include(b.xMin, b.yMin); Include(b.xMax, b.yMax); }
                // A little off the round numbers that walls stand on, so that no point is exactly on a bank.
                const float margin = Shore + (Width + Bank + GlowWidth) * WidthBehind / Width + Cell + .013f;
                _left = left - margin;
                _bottom = bottom - margin;
                _columns = Mathf.CeilToInt((right + margin - _left) / Cell) + 1;
                _rows = Mathf.CeilToInt((top + margin - _bottom) / Cell) + 1;
                _beyond = new float[_columns * _rows];
                _underFloor = new bool[_beyond.Length];
                for (int i = 0; i < _beyond.Length; i++)
                {
                    var at = Point(i);
                    float fromFloor = moat.FromFloor(at.x, at.y);
                    _beyond[i] = moat.Beyond(at.x, at.y, fromFloor);
                    _underFloor[i] = fromFloor < -.1f;
                }
            }

            private Vector2 Point(int i) => new(_left + i % _columns * Cell, _bottom + i / _columns * Cell);

            private IEnumerable<(int a, int b, int c)> Triangles()
            {
                for (int row = 0; row < _rows - 1; row++)
                for (int column = 0; column < _columns - 1; column++)
                {
                    int i = row * _columns + column;
                    yield return (i, i + 1, i + _columns + 1);
                    yield return (i, i + _columns + 1, i + _columns);
                }
            }

            public void Fill(Shape shape, float from, float to, float y, Func<float, float, float, Vector2> uv)
            {
                var cut = new List<(Vector2 at, float beyond)>();
                foreach (var (a, b, c) in Triangles())
                {
                    if (_underFloor[a] && _underFloor[b] && _underFloor[c]) continue; // Nobody sees it.
                    if (_beyond[a] < from && _beyond[b] < from && _beyond[c] < from || _beyond[a] > to && _beyond[b] > to && _beyond[c] > to) continue;
                    cut.Clear();
                    cut.Add((Point(a), _beyond[a]));
                    cut.Add((Point(b), _beyond[b]));
                    cut.Add((Point(c), _beyond[c]));
                    Cut(cut, from, 1);
                    Cut(cut, to, -1);
                    if (cut.Count < 3) continue;
                    int first = -1;
                    for (int i = 0; i < cut.Count; i++)
                    {
                        var (at, beyond) = cut[i];
                        int point = shape.Add(At(at, y), Vector3.up, uv(at.x, at.y, beyond));
                        if (i == 0) first = point;
                        else if (i > 1) shape.Triangle(first, point - 1, point);
                    }
                }
            }

            /// <summary>Keeps the part of a shape above the level, or below it with -1.</summary>
            private static void Cut(List<(Vector2 at, float beyond)> shape, float level, int above)
            {
                if (shape.TrueForAll(p => (p.beyond - level) * above >= 0)) return;
                var kept = new List<(Vector2, float)>();
                for (int i = 0; i < shape.Count; i++)
                {
                    var (a, b) = (shape[i], shape[(i + 1) % shape.Count]);
                    bool stays = (a.beyond - level) * above >= 0;
                    if (stays) kept.Add(a);
                    if (stays != (b.beyond - level) * above >= 0)
                        kept.Add((Vector2.Lerp(a.at, b.at, (level - a.beyond) / (b.beyond - a.beyond)), level));
                }
                shape.Clear();
                shape.AddRange(kept);
            }

            /// <summary>The closed lines where Beyond is at a level, with the castle on their left.</summary>
            public List<List<Vector2>> Trace(float level)
            {
                // Each triangle that the line crosses holds one piece of it, from one of its sides to another.
                var next = new Dictionary<(int, int), (int, int)>();
                foreach (var (a, b, c) in Triangles())
                {
                    bool ia = _beyond[a] < level, ib = _beyond[b] < level, ic = _beyond[c] < level;
                    if (ia == ib && ib == ic) continue;
                    // The corner that is alone on its side of the line. The three are anticlockwise from above.
                    var (one, then, last, inside) = ib == ic ? (a, b, c, ia) : ia == ic ? (b, c, a, ib) : (c, a, b, ic);
                    var (from, to) = (Key(one, then), Key(one, last));
                    if (inside) next[from] = to;
                    else next[to] = from;
                }
                Vector2 On((int a, int b) side) => Vector2.Lerp(Point(side.a), Point(side.b), (level - _beyond[side.a]) / (_beyond[side.b] - _beyond[side.a]));
                var lines = new List<List<Vector2>>();
                while (next.Count > 0)
                {
                    var line = new List<Vector2>();
                    var at = default((int, int));
                    foreach (var any in next.Keys) { at = any; break; }
                    while (next.Remove(at, out var to))
                    {
                        line.Add(On(at));
                        at = to;
                    }
                    line = Straighten(line);
                    if (line.Count > 2) lines.Add(line);
                }
                return lines;
            }

            private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
        }

        /// <summary>Leaves out the points of a closed line that are within a few centimetres of a straight one.</summary>
        private static List<Vector2> Straighten(List<Vector2> line)
        {
            const float close = .03f;
            int far = 0;
            for (int i = 1; i < line.Count; i++)
                if ((line[i] - line[0]).sqrMagnitude > (line[far] - line[0]).sqrMagnitude) far = i;
            var kept = new bool[line.Count];
            kept[0] = kept[far] = true;
            void Keep(int from, int to)
            {
                Vector2 a = line[from], along = (line[to % line.Count] - a).normalized;
                int worst = -1;
                float off = close;
                for (int i = from + 1; i < to; i++)
                {
                    var way = line[i] - a;
                    float side = Mathf.Abs(way.x * along.y - way.y * along.x);
                    if (side > off) (worst, off) = (i, side);
                }
                if (worst < 0) return;
                kept[worst] = true;
                Keep(from, worst);
                Keep(worst, to);
            }
            Keep(0, far);
            Keep(far, line.Count);
            var straight = new List<Vector2>();
            for (int i = 0; i < line.Count; i++)
                if (kept[i] && (straight.Count == 0 || (line[i] - straight[^1]).magnitude > .1f)) straight.Add(line[i]);
            return straight;
        }

        // ---- What stood in its way

        /// <summary>Trees and other scenery make way: they move out over the far bank, or go if that is too far or already taken.</summary>
        private void MoveScenery(ArenaScenery scenery, Transform stretched)
        {
            var scale = stretched.localScale;
            var standing = new List<(Transform t, Vector2 at, float size)>();
            foreach (Transform t in stretched)
            {
                if (!t.gameObject.activeSelf || !Named(t, ArenaCastle.Outside)) continue;
                var at = new Vector2(t.localPosition.x * scale.x, t.localPosition.z * scale.z);
                float size = 0;
                foreach (var part in t.GetComponentsInChildren<MeshFilter>())
                {
                    // Its own box, because the one in the world grows when a part is turned.
                    var room = Vector3.Scale(part.sharedMesh.bounds.extents, part.transform.lossyScale);
                    size = Mathf.Max(size, Mathf.Max(room.x, room.z) + new Vector2(part.transform.position.x - at.x, part.transform.position.z - at.y).magnitude);
                }
                standing.Add((t, at, size));
            }
            for (int i = 0; i < standing.Count; i++)
            {
                var (t, at, size) = standing[i];
                // A mushroom is a stem and a cap, and they stay together.
                foreach (var other in standing)
                    if ((other.at - at).magnitude < .2f) size = Mathf.Max(size, other.size);
                // Trees and windmills are round, so their far corners don't count.
                float clear = Bank + size * .9f;
                float Free(Vector2 p) => FromBank(p.x, p.y, FromFloor(p.x, p.y)) - WidthAt(p.y);
                var to = at;
                for (int step = 0; step < 12 && Free(to) < clear; step++)
                {
                    const float near = .05f;
                    var away = new Vector2(Free(to + new Vector2(near, 0)) - Free(to - new Vector2(near, 0)), Free(to + new Vector2(0, near)) - Free(to - new Vector2(0, near)));
                    if (away.sqrMagnitude < 1e-8f) break;
                    to += away.normalized * (clear - Free(to) + .01f);
                }
                if (to == at) continue;
                bool taken = standing.Exists(o => o.t != t && o.t.gameObject.activeSelf && (o.at - at).magnitude >= .2f && (o.at - to).magnitude < (o.size + size) * .8f);
                if (taken || (to - at).magnitude > Farthest || Free(to) < clear) t.gameObject.SetActive(false);
                else
                {
                    scenery.Move(t, new Vector3((to.x - at.x) / scale.x, 0, (to.y - at.y) / scale.z));
                    // The rest of a mushroom still has to find it where it was.
                    if (!standing.Exists(o => o.t != t && (o.at - at).magnitude < .2f)) standing[i] = (t, to, size);
                }
            }
        }

        private static bool Named(Transform t, string[] starts) => Array.Exists(starts, s => t.name.StartsWith(s, StringComparison.Ordinal));

        private void OnDestroy()
        {
            foreach (var thing in _made) Destroy(thing);
        }
    }
}
