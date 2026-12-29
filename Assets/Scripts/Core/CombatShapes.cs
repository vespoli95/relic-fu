using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Core
{
    // Shared unit shapes for ground indicators and animated rune shards.
    internal static class CombatShapes
    {
        private static readonly Dictionary<(float,float,int),Mesh> Rings = new();
        private static Mesh _diamond;

        public static Material Ink(Color linear)
        {
            var mat = new Material(Resources.Load<Shader>("Scenery/Surface")) { color = linear };
            mat.SetFloat("_Unlit", 1);
            mat.SetInt("_Cull", 0);
            return mat;
        }

        public static Transform Ring(Transform parent, string name, float y, float inner, float outer, Material mat, int sides = 32)
        {
            var key = (inner, outer, sides);
            if (!Rings.TryGetValue(key, out var mesh) || mesh == null)
            {
                var vertices = new Vector3[sides*2];
                var triangles = new int[sides*6];
                for (int i=0; i<sides; i++)
                {
                    float a = i * 2 * Mathf.PI / sides;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    int j = i*2, next = (j+2)%vertices.Length;
                    vertices[j] = d*inner;
                    vertices[j+1] = d*outer;
                    triangles[i*6] = j;
                    triangles[i*6+1] = next;
                    triangles[i*6+2] = j+1;
                    triangles[i*6+3] = next;
                    triangles[i*6+4] = next+1;
                    triangles[i*6+5] = j+1;
                }
                Rings[key] = mesh = new Mesh { vertices = vertices, triangles = triangles };
                mesh.RecalculateNormals();
            }
            var t = Attach(parent, name, mesh, mat);
            t.localPosition = Vector3.up * y;
            return t;
        }

        public static Transform Diamond(Transform parent, Material mat)
        {
            if (_diamond == null)
            {
                _diamond = new Mesh {
                    vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back },
                    triangles = new[] { 0,3,2, 0,4,3, 0,5,4, 0,2,5, 1,2,3, 1,3,4, 1,4,5, 1,5,2 }
                };
                _diamond.RecalculateNormals();
            }
            return Attach(parent, "Crystal", _diamond, mat);
        }

        // Each symbol has one array of rows, so the array itself is the key.
        private static readonly Dictionary<(string[],float,bool,Color?),Mesh> Symbols = new();

        /// <summary>
        /// A symbol from a small text grid, one letter per tile, with a dark line around it. It faces the camera, or lies
        /// flat with its top pointing forward. Capitals pick the ink (see <see cref="Letter"/>), # is dark and . is empty.
        /// </summary>
        public static Transform Symbol(Transform parent, string name, string[] rows, float tile, bool flat = false, Color? star = null)
        {
            var key = (rows,tile,flat,star);
            if (!Symbols.TryGetValue(key, out var mesh) || mesh == null)
            {
                int height = rows.Length, width = rows[0].Length;
                char At(int x, int y) => x < 0 || y < 0 || y >= height || x >= width ? '.' : rows[y][x];
                var tiles = new TileMesh();
                for (int y = -1; y <= height; y++)
                for (int x = -1; x <= width; x++)
                {
                    char c = At(x,y);
                    if (c == '.')
                    {
                        if (At(x-1,y) == '.' && At(x+1,y) == '.' && At(x,y-1) == '.' && At(x,y+1) == '.') continue;
                        c = '#';
                    }
                    var place = new Vector2(x + .5f - width*.5f, height*.5f - y - .5f) * tile;
                    tiles.Add(flat ? new Vector3(place.x,0,place.y) : Vector3.zero, flat ? Vector2.zero : place, tile*.5f, c == '*' ? star ?? Color.white : Letter(c), flat);
                }
                Symbols[key] = mesh = tiles.Build();
            }
            return Attach(parent, name, mesh, Inks.Tiles);
        }

        private static Color Letter(char c) => c switch
        {
            'G' => Inks.Gold, 'E' => Inks.Ember, 'W' => Inks.Ivory, 'L' => Inks.Leaf, 'T' => Inks.Teal, 'I' => Inks.Ice,
            'V' => Inks.Violet, 'O' => Inks.Oak, 'N' => Inks.Iron, _ => Inks.Outline
        };

        /// <summary>A plain block in one ink, lit by the arena and outlined.</summary>
        public static Transform Block(Transform parent, string name, Vector3 at, Vector3 size, Color ink)
        {
            var block = VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cube, parent, name, at, size, VisualFactory.CreateLitMaterial(ink, 0, .1f)).transform;
            const float line = .07f;
            var hull = Attach(block, "Outline", block.GetComponent<MeshFilter>().sharedMesh, Inks.Hull);
            hull.localScale = new Vector3(1 + line/size.x, 1 + line/size.y, 1 + line/size.z);
            return block;
        }

        /// <summary>Tiles for the InkTiles shader.</summary>
        internal sealed class TileMesh
        {
            /// <summary>For effects that are drawn again and again. Fill it and build it in one go.</summary>
            public static readonly TileMesh Shared = new();

            private readonly List<Vector3> _points = new(), _corners = new();
            private readonly List<Vector2> _places = new();
            private readonly List<Color> _inks = new();
            private readonly List<int> _triangles = new();

            /// <param name="line">Where the dark line starts, from 0 in the middle to 1 at the edge. Above 1 there is none.</param>
            public void Add(Vector3 point, Vector2 place, float half, Color ink, bool flat = false, float line = 2)
            {
                int j = _points.Count;
                for (int i = 0; i < 4; i++)
                {
                    var corner = new Vector2(i == 0 || i == 3 ? -1 : 1, i < 2 ? -1 : 1);
                    _points.Add(flat ? point + new Vector3(corner.x,0,corner.y)*half : point);
                    _places.Add(flat ? Vector2.zero : place + corner*half);
                    _corners.Add(new Vector3(corner.x,corner.y,line));
                    _inks.Add(ink);
                }
                _triangles.Add(j); _triangles.Add(j+2); _triangles.Add(j+1);
                _triangles.Add(j); _triangles.Add(j+3); _triangles.Add(j+2);
            }

            /// <summary>Any shape with four corners, in order around it.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ink) =>
                Quad(a, b, c, d, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, ink);

            /// <summary>The same at one point, facing the camera. Of two at the same point, the later one is in front.</summary>
            public void Quad(Vector3 point, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ink) =>
                Quad(point, point, point, point, a, b, c, d, ink);

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 e, Vector2 f, Vector2 g, Vector2 h, Color ink)
            {
                int j = _points.Count;
                _points.Add(a); _points.Add(b); _points.Add(c); _points.Add(d);
                _places.Add(e); _places.Add(f); _places.Add(g); _places.Add(h);
                for (int i = 0; i < 4; i++)
                {
                    _corners.Add(new Vector3(0,0,2));
                    _inks.Add(ink);
                }
                _triangles.Add(j); _triangles.Add(j+2); _triangles.Add(j+1);
                _triangles.Add(j); _triangles.Add(j+3); _triangles.Add(j+2);
            }

            public Mesh Build(Mesh mesh = null)
            {
                mesh ??= new Mesh();
                mesh.Clear();
                mesh.SetVertices(_points);
                mesh.SetUVs(0,_places);
                mesh.SetUVs(1,_corners);
                mesh.SetColors(_inks);
                mesh.SetTriangles(_triangles,0);
                // The shader spreads the corners, so the mesh alone looks smaller than it is.
                var bounds = mesh.bounds;
                bounds.Expand(4);
                mesh.bounds = bounds;
                _points.Clear(); _places.Clear(); _corners.Clear(); _inks.Clear(); _triangles.Clear();
                return mesh;
            }
        }

        private static Transform Attach(Transform parent, string name, Mesh mesh, Material mat)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return t;
        }
    }
}
