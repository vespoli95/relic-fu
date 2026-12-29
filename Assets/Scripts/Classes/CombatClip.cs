using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Classes
{
    // Local 3D tracks from the web simulation, sampled at 30 Hz. Keep the
    // geometry shared and transform every piece in the actual arena camera.
    public sealed class CombatClip : MonoBehaviour
    {
        private sealed class Clip
        {
            public readonly List<Mesh> Meshes = new();
            public readonly List<Material> Paints = new();
            public readonly ArenaScenery.Node[] Tracks;
            public readonly bool[] Haze;
            public readonly float Strength;

            public Clip(string name)
            {
                var data = ArenaScenery.Read("Effects/"+name,Meshes);
                foreach (var paint in data.paints) Paints.Add(ArenaScenery.CreatePaint(paint));
                Tracks = data.nodes;
                Haze = System.Array.ConvertAll(data.paints, p => p.unlit);
                // Blades are solid. Everything else shows one tile in four, so the fight behind it stays clear.
                Strength = name == "Slash" || name == "Volley" ? 1 : .24f;
                // Sparks, blades of light and trails take the theme's inks. Armor and props keep their paint.
                for (int i=0;i<Paints.Count;i++)
                {
                    var paint = data.paints[i];
                    bool shines = paint.emission != null && paint.emission.Length == 3 && Mathf.Max(paint.emission) > .1f;
                    if (!paint.unlit && !shines) continue;
                    var ink = Inks.Snap(Paints[i].color).linear;
                    ink.a = Paints[i].color.a;
                    Paints[i].color = ink;
                    if (shines) Paints[i].SetColor("_EmissionColor",ink*.5f);
                    if (!paint.unlit) continue;
                    // Domes and pillars of light become a pattern of solid tiles instead of a see-through haze.
                    Paints[i].SetFloat("_Fighter",1);
                    Paints[i].SetFloat("_Cell",Mathf.Max(1,Mathf.Round(Screen.height/270f)));
                }
            }
        }

        private static readonly Dictionary<string,Clip> Clips = new();
        private Clip _clip;
        private float _frame;
        private MaterialPropertyBlock _props;
        private const int Stride = 11; // xyz, quaternion, scale, opacity

        public static void Play(string name, Transform owner, Vector3 pos, Vector3 direction, Vector3 scale)
        {
            if (!Net.OnlineFx.Clip(name, owner, pos, direction, scale)) return;
            var go = new GameObject(name+" effect");
            direction.y = 0;
            go.transform.SetPositionAndRotation(pos,direction.sqrMagnitude > .001f ?
                Quaternion.LookRotation(direction) : Quaternion.identity);
            go.transform.localScale = scale;
            go.transform.SetParent(owner,true);
            var player = go.AddComponent<CombatClip>();
            if (!Clips.TryGetValue(name,out player._clip) || player._clip.Meshes[0]==null)
                Clips[name] = player._clip = new Clip(name);
            player._props = new MaterialPropertyBlock();
        }

        private static Vector3 V(float[] a,int i) => new(a[i],a[i+1],a[i+2]);
        private static Quaternion Q(float[] a,int i) => new(a[i+3],a[i+4],a[i+5],a[i+6]);

        private void LateUpdate()
        {
            if (MatchManager.Instance == null || MatchManager.Instance.State == MatchState.Lobby)
            {
                Destroy(gameObject);
                return;
            }
            var root = transform.localToWorldMatrix;
            var cam = Camera.main;
            bool live = false;
            foreach (var track in _clip.Tracks)
            {
                var a = track.frames;
                float frame = Inks.Step(_frame/30)*30 - track.start;
                int i = Mathf.FloorToInt(frame)*Stride;
                if (i >= a.Length) continue;
                live = true;
                if (i<0) continue;
                int j = Mathf.Min(i+Stride,a.Length-Stride);
                float t = frame - Mathf.Floor(frame);
                var matrix = Matrix4x4.TRS(Vector3.Lerp(V(a,i),V(a,j),t),Quaternion.Lerp(Q(a,i),Q(a,j),t),
                    Vector3.Lerp(V(a,i+7),V(a,j+7),t));
                var mat = _clip.Paints[track.paint];
                var color = mat.color;
                color.a = Mathf.Lerp(a[i+10],a[j+10],t);
                if (_clip.Haze[track.paint])
                {
                    // Tiles can't fade away, so they go before the haze would have.
                    if (color.a < .2f) continue;
                    color.a *= _clip.Strength;
                }
                _props.SetColor("_Color",color);
                Graphics.DrawMesh(_clip.Meshes[track.mesh],root*matrix,mat,0,cam,0,_props,ShadowCastingMode.Off,false);
            }
            if (!live) Destroy(gameObject);
            if (MatchManager.Instance != null && !MatchManager.Instance.IsFrozen)
                _frame += Time.deltaTime*30;
        }
    }
}
