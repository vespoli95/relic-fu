using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicFu.Arena
{
    // Reads the shared, indexed geometry and local pivots written by exportUnityScene.mjs.
    // The export changes handedness once, including nested rotations and normals.
    public sealed class ArenaScenery : MonoBehaviour
    {
#pragma warning disable CS0649 // Populated by JsonUtility
        [Serializable] internal class SceneData
        {
            public float width, depth;
            public int meshes;
            public float[] lights;
            public Node[] nodes;
            public Paint[] paints;
            public Motion[] motions;
            public float stride;
        }

        [Serializable] internal class Motion
        {
            public string name;
            public int offset, count;
        }

        [Serializable] internal class Node
        {
            public int parent, mesh, paint, start;
            public float[] frames;
            public string name;
            public bool cast, receive, hidden;
            public float[] p, q, s, anim;
        }

        [Serializable] internal class Paint
        {
            public string kind, texture;
            public float[] color, emission, repeat, offset, foam, glow, size;
            public float alpha, metal, rough;
            public bool unlit, transparent, doubleSided, vertex;
        }
#pragma warning restore CS0649

        private readonly List<(Transform pivot, Vector3 start, Quaternion rotation, float[] motion)> _moving = new();
        private readonly List<Mesh> _meshes = new();
        private readonly List<Material> _paints = new();

        private static Vector3 V(float[] v, int i = 0) => new(v[i],v[i+1],v[i+2]);
        private static Color Tint(float[] v, float a = 1) => new(v[0],v[1],v[2],a);

        internal static SceneData Read(string path, int id, List<Mesh> meshes, List<Material> paints)
        {
            var asset = Resources.Load<TextAsset>("Scenery/" + path);
            using var input = new MemoryStream(asset.bytes);
            using var reader = new BinaryReader(new GZipStream(input, CompressionMode.Decompress));
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RF01") throw new InvalidDataException(path);
            var data = JsonUtility.FromJson<SceneData>(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())));
            for (int i=0; i<data.meshes; i++) meshes.Add(ReadMesh(reader));
            foreach (var paint in data.paints) paints.Add(CreatePaint(paint, id));
            return data;
        }

        public void Load(ArenaThemeBlueprint bp, float width, float depth, int pillars)
        {
            var data = Read(bp.Id.ToString(),bp.Id,_meshes,_paints);
            Shader.SetGlobalVector("_ArenaSun", V(data.lights));
            Shader.SetGlobalVector("_ArenaAmbient", V(data.lights, 3));
            Shader.SetGlobalVector("_ArenaSky", V(data.lights, 6));
            Shader.SetGlobalVector("_ArenaGround", V(data.lights, 9));


            var objects = new Transform[data.nodes.Length];
            float sx = width / data.width, sz = depth / data.depth;
            for (int i=0; i<objects.Length; i++)
            {
                var n = data.nodes[i];
                var t = objects[i] = new GameObject(n.name).transform;
                t.SetParent(n.parent < 0 ? transform : objects[n.parent], false);
                var pos = V(n.p);
                var scale = V(n.s);
                if (n.parent < 0)
                {
                    pos.x *= sx;
                    pos.z *= sz;
                    // Stretch the surrounding architecture with custom rules. Props and
                    // platforms retain their physical footprints.
                    if (n.name.StartsWith("RunePillar_"))
                    {
                        if (int.Parse(n.name.Substring(11)) >= pillars) t.gameObject.SetActive(false);
                    }
                    else if (sx != 1 || sz != 1)
                    {
                        bool fixedSize = n.name.StartsWith("Crate_") || n.name.StartsWith("AlchemistBarrel_") ||
                            n.name.StartsWith("ArenaFoliage_") || n.name == "SunstoneFountain" ||
                            Array.Exists(bp.ElevatedStructures, e => e.Name == n.name) ||
                            Array.Exists(bp.Portals, p => n.name == p.Name + "_A" || n.name == p.Name + "_B");
                        if (!fixedSize)
                        {
                            float scaleX = Array.Exists(bp.Moats, m => m.Name == n.name) ? Mathf.Min(1,width/36) : sx;
                            scale = Vector3.Scale(scale, new Vector3(scaleX,1,sz));
                        }
                    }
                }
                t.localPosition = pos;
                t.localRotation = new Quaternion(n.q[0],n.q[1],n.q[2],n.q[3]);
                t.localScale = scale;
                if (n.hidden) t.gameObject.SetActive(false);
                if (n.anim != null && n.anim.Length > 0) _moving.Add((t,pos,t.localRotation,n.anim));
                if (n.mesh < 0) continue;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = _meshes[n.mesh];
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _paints[n.paint];
                renderer.shadowCastingMode = n.cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = n.receive;
            }
        }

        private static Mesh ReadMesh(BinaryReader reader)
        {
            int count = reader.ReadInt32(), indices = reader.ReadInt32();
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var paint = new Color[count];
            var values = new float[11*count];
            Buffer.BlockCopy(reader.ReadBytes(values.Length*4),0,values,0,values.Length*4);
            for (int i=0, j=0; i<count; i++, j+=11)
            {
                points[i] = V(values,j);
                normals[i] = V(values,j+3);
                uv[i] = new Vector2(values[j+6],values[j+7]);
                paint[i] = new Color(values[j+8],values[j+9],values[j+10]);
            }
            var triangles = new int[indices];
            Buffer.BlockCopy(reader.ReadBytes(indices*4),0,triangles,0,indices*4);
            for (int i=0; i<indices; i+=3)
                (triangles[i],triangles[i+2]) = (triangles[i+2],triangles[i]);
            var mesh = new Mesh { vertices=points, normals=normals, uv=uv, colors=paint, triangles=triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Material CreatePaint(Paint paint, int id)
        {
            var mat = new Material(Resources.Load<Shader>("Scenery/" + paint.kind)) {color=Tint(paint.color,paint.alpha)};
            if (paint.kind == "Water")
            {
                mat.SetVector("_Size", new Vector4(paint.size[0],paint.size[1],0,0));
                mat.SetColor("_Foam", Tint(paint.foam));
                mat.SetColor("_Glow", Tint(paint.glow));
            }
            if (paint.kind != "Surface") return mat;
            mat.enableInstancing = true;
            mat.SetFloat("_Gloss",paint.rough);
            mat.SetFloat("_Metal",paint.metal);
            mat.SetFloat("_Unlit",paint.unlit ? 1 : 0);
            mat.SetFloat("_VertexPaint", paint.vertex ? 1 : 0);
            mat.SetInt("_Cull",paint.doubleSided ? 0 : 2);
            if (paint.transparent)
            {
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetInt("_ZWrite",0);
            }
            if (paint.emission != null && paint.emission.Length == 3)
                mat.SetColor("_EmissionColor",Tint(paint.emission));
            if (!string.IsNullOrEmpty(paint.texture))
            {
                bool floor = paint.texture.StartsWith("Floor");
                var tex = Resources.Load<Texture2D>(floor ? "Arenas/"+id : "Scenery/"+paint.texture);
                tex.wrapMode = paint.texture=="Patina" ? TextureWrapMode.Mirror :
                    floor ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                mat.mainTexture = tex;
                mat.mainTextureScale = new Vector2(paint.repeat[0],paint.repeat[1]);
                mat.mainTextureOffset = new Vector2(paint.offset[0],paint.offset[1]);
            }
            return mat;
        }

        private void Update()
        {
            float time = Time.time;
            foreach (var (t,start,rotation,a) in _moving)
            {
                float phase = a[1];
                switch ((int)a[0])
                {
                    case 1:
                        t.localPosition = start + Vector3.up * (Mathf.Sin(time*a[2]+phase)*a[3]);
                        t.localRotation = rotation * Quaternion.AngleAxis(-time*a[4]*Mathf.Rad2Deg, Vector3.up);
                        break;
                    case 2:
                        float u = time*a[2]+phase;
                        t.localPosition = start + new Vector3(Mathf.Sin(u*.9f)*1.1f,Mathf.Sin(u*1.5f)*.25f,-Mathf.Cos(u*.8f)*1.1f);
                        break;
                    case 3:
                        t.localRotation = rotation * Quaternion.Euler((-.08f-Mathf.Sin(time*3.1f+phase)*.12f)*Mathf.Rad2Deg,
                            0,Mathf.Cos(time*2.3f+phase)*.06f*Mathf.Rad2Deg);
                        break;
                    case 4:
                        float f = 1 + Mathf.Sin(time*11+phase)*.12f;
                        t.localScale = new Vector3(.72f*f,.85f*(2-f*.85f),.72f*f);
                        t.localPosition = start + Vector3.up * (Mathf.Sin(time*8+phase)*.05f);
                        break;
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in _meshes) Destroy(mesh);
            foreach (var paint in _paints) Destroy(paint);
        }
    }
}
