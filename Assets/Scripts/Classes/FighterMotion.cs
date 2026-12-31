using System.Collections.Generic;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Classes
{
    /// <summary>
    /// A fighter's body and its moves, from Resources/Fighters. factory/blender/export_model.py makes those files from the .blend
    /// of each fighter. Its meshes are named after the paint they get: Cloth, Metal, Glow or Outline, with Arrow in front for the
    /// arrow on the Ranger's string.
    /// </summary>
    internal sealed class FighterMotion
    {
        // How many run cycles go into one turn of the walk phase, in the order of ClassId.
        private static readonly float[] Strides = { .82f, 1.12f, 1f, 1.06f, 1.32f, .82f, 1.06f, .82f };
        private const string Arrow = "Arrow";

        private readonly Animation _moves;
        private readonly Dictionary<string,AnimationState> _states = new();
        private readonly Transform[] _bones;
        private readonly (Vector3 at, Quaternion turn, Vector3 size)[] _before;
        private string _motion;
        private float _blend;

        public float Stride { get; }

        public FighterMotion(ClassId id, CharacterVisualRig rig, List<Renderer> renderers, List<Material> materials,
            bool outline = true)
        {
            Stride = Strides[(int)id];
            // The models face the camera, like the props. Turn them to where the fighter looks.
            rig.Root.transform.localRotation = Quaternion.Euler(0,180,0);
            var body = Object.Instantiate(Resources.Load<GameObject>("Fighters/"+id),rig.Root.transform,false);
            body.name = "Body";
            var colors = Resources.Load<Texture2D>("Fighters/"+id);
            var paints = new Dictionary<string,Material>();
            // Everything that moves: the skins themselves don't.
            _bones = System.Array.FindAll(body.GetComponentsInChildren<Transform>(),
                part => part != body.transform && !part.TryGetComponent<Renderer>(out _));
            _before = new (Vector3,Quaternion,Vector3)[_bones.Length];
            rig.WeaponMuzzle = System.Array.Find(_bones,bone => bone.name == "muzzle");
            foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                string paint = skin.name;
                if (paint.StartsWith(Arrow))
                {
                    paint = paint.Substring(Arrow.Length);
                    if (rig.NockedArrow == null)
                    {
                        rig.NockedArrow = new GameObject(Arrow);
                        rig.NockedArrow.transform.SetParent(body.transform,false);
                    }
                    skin.transform.SetParent(rig.NockedArrow.transform,true);
                }
                bool hull = paint == "Outline";
                if (hull && !outline)
                {
                    skin.gameObject.SetActive(false);
                    continue;
                }
                if (!paints.TryGetValue(paint,out var material)) paints[paint] = material = Paint(paint,colors);
                skin.sharedMaterial = material;
                skin.shadowCastingMode = hull ? ShadowCastingMode.Off : ShadowCastingMode.On;
                skin.quality = SkinQuality.Bone4;
                // Weapons swing and flips turn far outside the box of the resting body.
                skin.localBounds = new Bounds(Vector3.zero,Vector3.one*8);
                renderers.Add(skin);
            }
            materials.AddRange(paints.Values);

            _moves = body.GetComponent<Animation>();
            _moves.playAutomatically = false;
            _moves.Stop();
            foreach (AnimationState state in _moves)
            {
                // Clips are called after the armature and the action, such as Rig|Idle.
                state.wrapMode = WrapMode.ClampForever;
                _states[state.name.Substring(state.name.LastIndexOf('|')+1)] = state;
            }
            Pose("Idle",0,0);
        }

        private static Material Paint(string kind, Texture2D colors)
        {
            var paint = new Material(Resources.Load<Shader>("Scenery/Surface"));
            if (kind == "Outline")
            {
                paint.color = Inks.Outline.linear;
                paint.SetFloat("_Unlit",1);
                paint.SetInt("_Cull",1); // Only its far side shows, around the body.
                return paint;
            }
            paint.mainTexture = colors;
            paint.SetFloat("_Fighter",1);
            paint.SetFloat("_Metal",kind == "Metal" ? .3f : .05f);
            paint.SetFloat("_Gloss",kind == "Metal" ? .42f : .72f);
            paint.SetFloat("_Unlit",kind == "Glow" ? .85f : 0);
            return paint;
        }

        /// <summary>Shows a moment of a move, from 0 to 1. A new move blends in from where the body was, except a leap.</summary>
        public void Pose(string name, float progress, float dt)
        {
            if (_motion!=name) _blend = _motion==null || name.StartsWith("Jump") ? 1 : 0;
            _motion = name;
            _blend = Mathf.Min(1,_blend+dt*17);
            bool blends = _blend<1;
            if (blends)
                for (int i=0;i<_bones.Length;i++)
                    _before[i] = (_bones[i].localPosition,_bones[i].localRotation,_bones[i].localScale);

            var move = _states[name];
            move.enabled = true;
            move.weight = 1;
            move.normalizedTime = Mathf.Clamp01(progress);
            _moves.Sample();
            move.enabled = false;

            if (!blends) return;
            for (int i=0;i<_bones.Length;i++)
            {
                var (at,turn,size) = _before[i];
                var bone = _bones[i];
                bone.SetLocalPositionAndRotation(Vector3.Lerp(at,bone.localPosition,_blend),Quaternion.Lerp(turn,bone.localRotation,_blend));
                bone.localScale = Vector3.Lerp(size,bone.localScale,_blend);
            }
        }
    }
}
