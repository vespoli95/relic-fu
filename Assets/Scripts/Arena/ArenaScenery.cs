using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Arena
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
        // Arenas come back round after round, so their models stay loaded. Each arena gets its own paints, because those change in a fight.
        private static readonly Dictionary<int,(SceneData data, List<Mesh> meshes)> Scenes = new();
        private readonly List<Mesh> _covers = new();
        private readonly List<Material> _paints = new();

        private static Vector3 V(float[] v, int i = 0) => new(v[i],v[i+1],v[i+2]);
        private static Color Tint(float[] v, float a = 1) => new(v[0],v[1],v[2],a);

        internal static SceneData Read(string path, List<Mesh> meshes)
        {
            var asset = Resources.Load<TextAsset>("Scenery/" + path);
            using var input = new MemoryStream(asset.bytes);
            using var reader = new BinaryReader(new GZipStream(input, CompressionMode.Decompress));
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RF01") throw new InvalidDataException(path);
            var data = JsonUtility.FromJson<SceneData>(Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())));
            for (int i=0; i<data.meshes; i++) meshes.Add(ReadMesh(reader));
            return data;
        }

        public void Load(ArenaThemeBlueprint bp, float width, float depth, HashSet<string> leftOut)
        {
            if (!Scenes.TryGetValue(bp.Id,out var scene) || scene.meshes[0]==null)
            {
                scene.meshes = new List<Mesh>();
                scene.data = Read(bp.Id.ToString(),scene.meshes);
                Scenes[bp.Id] = scene;
            }
            var (data,meshes) = scene;
            foreach (var paint in data.paints) _paints.Add(CreatePaint(paint,bp.Id));
            Shader.SetGlobalVector("_ArenaSun", V(data.lights));
            Shader.SetGlobalVector("_ArenaAmbient", V(data.lights, 3));
            Shader.SetGlobalVector("_ArenaSky", V(data.lights, 6));
            Shader.SetGlobalVector("_ArenaGround", V(data.lights, 9));

            var objects = new Transform[data.nodes.Length];
            float sx = width / data.width, sz = depth / data.depth;
            // The surrounding architecture stretches with the arena. A parent does it, because the floor and the
            // slanted walls are turned, and their own axes don't follow the arena's.
            var stretched = new GameObject("Stretched").transform;
            stretched.SetParent(transform, false);
            stretched.localScale = new Vector3(sx,1,sz);
            for (int i=0; i<objects.Length; i++)
            {
                var n = data.nodes[i];
                var t = objects[i] = new GameObject(n.name).transform;
                var pos = V(n.p);
                var scale = V(n.s);
                var parent = n.parent < 0 ? stretched : objects[n.parent];
                if (n.parent < 0)
                {
                    if (leftOut.Contains(n.name)) t.gameObject.SetActive(false);
                    if (KeepsSize(bp, n.name))
                    {
                        parent = transform;
                        pos.x *= sx;
                        pos.z *= sz;
                        // A platform's parts hold their full-size positions, so move the whole to where its walkable top is.
                        foreach (var e in bp.ElevatedStructures)
                            if (e.Name == n.name) pos += new Vector3(e.Nx * (width - data.width), 0, -e.Nz * (depth - data.depth));
                        // Portals stand where the layout says, because fighters come out of them there.
                        foreach (var p in bp.Portals)
                        {
                            if (n.name == p.Name + "_A") (pos.x, pos.z) = (p.Ax * width, -p.Az * depth);
                            if (n.name == p.Name + "_B") (pos.x, pos.z) = (p.Bx * width, -p.Bz * depth);
                        }
                    }
                    else if (Array.Exists(bp.Moats, m => m.Name == n.name))
                    {
                        parent = transform;
                        pos.x *= sx;
                        pos.z *= sz;
                        scale = Vector3.Scale(scale, new Vector3(Mathf.Min(1,width/36),1,sz));
                    }
                }
                t.SetParent(parent, false);
                t.localPosition = pos;
                t.localRotation = new Quaternion(n.q[0],n.q[1],n.q[2],n.q[3]);
                t.localScale = scale;
                if (n.hidden) t.gameObject.SetActive(false);
                if (n.anim != null && n.anim.Length > 0) _moving.Add((t,pos,t.localRotation,n.anim));
                if (n.mesh < 0) continue;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[n.mesh];
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _paints[n.paint];
                renderer.shadowCastingMode = n.cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = n.receive;
            }
            foreach (string name in leftOut) CoverRing(data, bp.Id, name, stretched);
            var inks = ArenaProps.Apply(transform, bp.Id, _paints);
            if (inks == null) return;
            ArenaCastle.Build(transform, stretched, bp, width, depth, inks);
            ArenaMoat.Build(this, stretched, bp, width, depth, inks);
            Drawbridge.Build(transform, stretched, ArenaBuilder.GateOf(bp, width, depth), bp.Id, inks);
        }

        /// <summary>Moves a part and, if it floats, the place it floats around.</summary>
        internal void Move(Transform part, Vector3 by)
        {
            part.localPosition += by;
            for (int i=0; i<_moving.Count; i++)
                if (_moving[i].pivot == part) _moving[i] = (part, _moving[i].start + by, _moving[i].rotation, _moving[i].motion);
        }

        /// <summary>
        /// The floor's picture has a ring under each of the arena's KeepPillars. Where a small arena leaves one out, this lays a piece of bare floor over
        /// its ring: Resources/Arenas/Bare/(arena id)_(pillar), cut from the same picture pixel for pixel so that no edge shows.
        /// </summary>
        private void CoverRing(SceneData data, int id, string name, Transform stretched)
        {
            if (!name.StartsWith("RunePillar_")) return;
            string pillar = name.Substring("RunePillar_".Length);
            var bare = Resources.Load<Texture2D>($"Arenas/Bare/{id}_{pillar}");
            if (bare == null) return; // Either it has no ring, or only a lower pillar count in the settings leaves it out.
            var paint = data.paints[Array.Find(data.nodes, n => n.name == "CourtyardFloor").paint];
            var floor = Resources.Load<Texture2D>("Arenas/" + id);
            var at = V(Array.Find(data.nodes, n => n.name == name).p);
            // The piece's middle and half its size, in metres. Its middle is on a whole pixel of the floor's picture.
            float Middle(float metres, int axis, int pixels) =>
                (Mathf.Round((metres * paint.repeat[axis] + paint.offset[axis]) * pixels) / pixels - paint.offset[axis]) / paint.repeat[axis];
            float x = Middle(at.x, 0, floor.width), z = Middle(at.z, 1, floor.height);
            float w = .5f * bare.width / floor.width / paint.repeat[0], d = .5f * bare.height / floor.height / paint.repeat[1];
            var mesh = new Mesh
            {
                vertices = new Vector3[] { new(-w,0,-d), new(-w,0,d), new(w,0,d), new(w,0,-d) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new Vector2[] { new(0,0), new(0,1), new(1,1), new(1,0) },
                triangles = new[] { 0,1,2, 0,2,3 }
            };
            _covers.Add(mesh);
            var surface = CreatePaint(paint, id);
            surface.mainTexture = bare;
            surface.mainTextureScale = Vector2.one;
            surface.mainTextureOffset = Vector2.zero;
            _paints.Add(surface);
            var cover = new GameObject("BareFloor_" + pillar);
            cover.transform.SetParent(stretched, false);
            cover.transform.localPosition = new Vector3(x, .01f, z);
            cover.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = cover.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Props and platforms keep their physical footprints in an arena of another size.</summary>
        private static bool KeepsSize(ArenaThemeBlueprint bp, string name) =>
            name.StartsWith("RunePillar_") || name.StartsWith("Crate_") || name.StartsWith("AlchemistBarrel_") ||
            name.StartsWith("ArenaFoliage_") || name == "SunstoneFountain" ||
            Array.Exists(bp.ElevatedStructures, e => e.Name == name) ||
            Array.Exists(bp.Portals, p => name == p.Name + "_A" || name == p.Name + "_B");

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

        /// <param name="id">The arena whose floor to use. Fighters and effects have none.</param>
        internal static Material CreatePaint(Paint paint, int id = 0)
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
                    case 5:
                        t.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.AngleAxis(time * 64f, Vector3.up);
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
            foreach (var mesh in _covers) Destroy(mesh);
            foreach (var paint in _paints) Destroy(paint);
        }
    }
}
