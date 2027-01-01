using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Config;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Classes
{
    // Every surface in the browser rig has a model-space track. The outline
    // follows the same transform, including bow flex and cloth movement.
    internal sealed class FighterMotion
    {
        private sealed class Model
        {
            public readonly List<Mesh> Meshes = new();
            public readonly List<Material> Paints = new();
            public readonly Dictionary<string,ArenaScenery.Motion> Motions = new();
            public readonly ArenaScenery.SceneData Data;

            public Model(ClassId id)
            {
                Data = ArenaScenery.Read("Rigs/"+(int)id,Meshes);
                foreach (var paint in Data.paints) Paints.Add(ArenaScenery.CreatePaint(paint));
                foreach (var motion in Data.motions)
                {
                    Motions.Add(motion.name,motion);
                    if (System.Array.IndexOf(Loops,motion.name) >= 0) CloseLoop(motion);
                }
                for (int i=0;i<Paints.Count;i++)
                {
                    if (Data.paints[i].unlit) Paints[i].SetInt("_Cull",1);
                    else Paints[i].SetFloat("_Fighter",1);
                }
            }

            private void CloseLoop(ArenaScenery.Motion motion)
            {
                for (int i=0;i<Data.nodes.Length;i++)
                    if (Data.nodes[i].start==i) FighterMotion.CloseLoop(Data.nodes[i].frames,motion.offset,motion.count);
            }
        }

        /// <summary>The motions that start over when they end.</summary>
        internal static readonly string[] Loops = { "Idle", "Run", "Swim", "Float", "Ambush" };

        private static readonly Dictionary<ClassId,Model> Models = new();
        private readonly Model _model;
        private readonly Transform[] _parts;
        public float Stride => _model.Data.stride;
        private string _motion;
        private float _blend;

        public FighterMotion(ClassId id, CharacterVisualRig rig, List<Renderer> renderers, List<Material> materials,
            bool outline = true)
        {
            if (!Models.TryGetValue(id,out _model) || _model.Meshes[0]==null)
                Models[id] = _model = new Model(id);
            var paints = _model.Paints.ConvertAll(m=>new Material(m));
            materials.AddRange(paints);
            var nodes = _model.Data.nodes;
            _parts = new Transform[nodes.Length];
            // The web rigs face +Z. After reflecting Z, turn back to Unity forward.
            rig.Root.transform.localRotation = Quaternion.Euler(0,180,0);
            for (int i=0;i<nodes.Length;i++)
            {
                var n = nodes[i];
                bool hull = n.start!=i;
                if (hull && !outline) continue;
                var part = _parts[i] = new GameObject(n.name).transform;
                part.SetParent(hull ? _parts[n.start] : rig.Root.transform,false);
                if (n.mesh<0)
                {
                    rig.WeaponMuzzle = part;
                    continue;
                }
                if (n.name=="Arrow") rig.NockedArrow = part.gameObject;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = _model.Meshes[n.mesh];
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = paints[n.paint];
                if (hull) renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderers.Add(renderer);
            }
            Pose("Idle",0,0);
        }

        /// <summary>
        /// The recorded loops stop a little away from where they start, which shows as a jump every time around. This spreads
        /// that distance over the whole motion, so that the last frame is the first one again.
        /// </summary>
        internal static void CloseLoop(float[] frames, int offset, int count)
        {
            int start = offset*10, end = (offset+count-1)*10;
            Vector3 move = V(frames,start)-V(frames,end), grow = V(frames,start+7)-V(frames,end+7);
            var turn = Quaternion.Inverse(Q(frames,end))*Q(frames,start);
            for (int i=1;i<count;i++)
            {
                int at = start+i*10;
                float share = Mathf.SmoothStep(0,1,i/(count-1f));
                var p = V(frames,at)+move*share;
                var q = Q(frames,at)*Quaternion.Slerp(Quaternion.identity,turn,share);
                var s = V(frames,at+7)+grow*share;
                (frames[at],frames[at+1],frames[at+2]) = (p.x,p.y,p.z);
                (frames[at+3],frames[at+4],frames[at+5],frames[at+6]) = (q.x,q.y,q.z,q.w);
                (frames[at+7],frames[at+8],frames[at+9]) = (s.x,s.y,s.z);
            }
        }

        private static Vector3 V(float[] a,int i) => new(a[i],a[i+1],a[i+2]);
        private static Quaternion Q(float[] a,int i) => new(a[i+3],a[i+4],a[i+5],a[i+6]);

        public void Pose(string name, float progress, float dt)
        {
            // Only the Bandit sneaks and only the Ranger draws a bow, but another PC can ask for any pose.
            if (!_model.Motions.TryGetValue(name,out var clip)) clip = _model.Motions[name = "Idle"];
            if (_motion!=name) _blend = _motion==null || name.StartsWith("Jump") ? 1 : 0;
            _motion = name;
            _blend = Mathf.Min(1,_blend+dt*17);
            float frame = Mathf.Clamp01(progress)*(clip.count-1);
            int i = Mathf.FloorToInt(frame);
            float mix = frame-i;
            int first = (clip.offset+i)*10, next = (clip.offset+Mathf.Min(clip.count-1,i+1))*10;
            for (int k=0;k<_parts.Length;k++)
            {
                var n = _model.Data.nodes[k];
                if (n.start!=k) continue;
                var a = n.frames;
                var t = _parts[k];
                var p = Vector3.Lerp(V(a,first),V(a,next),mix);
                var r = Quaternion.Lerp(Q(a,first),Q(a,next),mix);
                var s = Vector3.Lerp(V(a,first+7),V(a,next+7),mix);
                if (_blend<1)
                {
                    p = Vector3.Lerp(t.localPosition,p,_blend);
                    r = Quaternion.Lerp(t.localRotation,r,_blend);
                    s = Vector3.Lerp(t.localScale,s,_blend);
                }
                t.SetLocalPositionAndRotation(p,r);
                t.localScale = s;
            }
        }
    }
}
