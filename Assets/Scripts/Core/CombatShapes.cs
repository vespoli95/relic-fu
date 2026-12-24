using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicFu.Core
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
