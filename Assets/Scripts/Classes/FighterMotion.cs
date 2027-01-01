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
                foreach (var motion in Data.motions) Motions.Add(motion.name,motion);
                for (int i=0;i<Paints.Count;i++)
                {
                    if (Data.paints[i].unlit) Paints[i].SetInt("_Cull",1);
                    else Paints[i].SetFloat("_Fighter",1);
                }
            }
        }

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
