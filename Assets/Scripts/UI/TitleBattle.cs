using System.Collections.Generic;
using RelicRumble.Classes;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.UI
{
    // Draws the title brawl with the match fighters in front of the citadel painting.
    // It has its own stage and camera, far from the arena, and exists only during the title.
    internal sealed class TitleBattle : MonoBehaviour
    {
        private const float View = 32f, Backdrop = 14f;

        private readonly TitleFight.Actor[] _actors = new TitleFight.Actor[8];
        private readonly CharacterVisualRig[] _rigs = new CharacterVisualRig[8];
        private readonly Transform[] _bodies = new Transform[8], _shadows = new Transform[8];
        private readonly List<TitleFight.Shard> _shards = new();
        private readonly List<Renderer> _diamonds = new();
        private readonly List<Material> _paints = new();
        private readonly List<Object> _owned = new();
        private MaterialPropertyBlock _tint;
        private Material _glow;
        private Transform _painting;
        private Camera _camera;
        private float _paintingHeight;

        public RenderTexture Picture { get; private set; }

        private void Awake()
        {
            transform.position = new Vector3(1200,-260,0);
            _tint = new MaterialPropertyBlock();
            var shader = Resources.Load<Shader>("Fighters/Portrait");
            _glow = new Material(shader) { renderQueue = 3100 };
            _glow.SetFloat("_Unlit",1);
            _glow.SetFloat("_Cull",0);
            _glow.SetFloat("_ZWrite",0);
            _owned.Add(_glow);

            BuildCamera();
            BuildPainting(Resources.Load<Texture2D>("Media/citadel"));
            var shadow = BuildShadow();
            for (int i=0;i<_actors.Length;i++)
            {
                var def = ClassCatalog.GetByIndex(i);
                var body = _bodies[i] = new GameObject("Title "+def.Id).transform;
                body.SetParent(transform,false);
                int first = _paints.Count;
                _rigs[i] = ClassVisualBuilder.BuildCharacterMesh(body,def,new List<Renderer>(),_paints,includeBaseRing: false);
                for (int k=first;k<_paints.Count;k++)
                {
                    int queue = _paints[k].renderQueue;
                    _paints[k].shader = shader;
                    _paints[k].renderQueue = queue;
                }
                _shadows[i] = Quad("Shadow",transform,shadow);
                _shadows[i].localRotation = Quaternion.Euler(90,0,0);
            }
        }

        private void BuildCamera()
        {
            _camera = new GameObject("Title camera").AddComponent<Camera>();
            _camera.transform.SetParent(transform,false);
            _camera.transform.localPosition = new Vector3(0,2.3f,9.6f);
            _camera.transform.localRotation = Quaternion.Euler(3.8f,180,0);
            _camera.enabled = false; // Rendered by Show.
            _camera.fieldOfView = View;
            _camera.nearClipPlane = .5f;
            _camera.farClipPlane = 20;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.allowHDR = false;
            Picture = new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            Picture.Create();
            _camera.targetTexture = Picture;
        }

        private void BuildPainting(Texture2D art)
        {
            var paint = VisualFactory.CreateTransparentMaterial(Color.white);
            paint.mainTexture = art;
            paint.renderQueue = 1000; // Behind every fighter and effect.
            _owned.Add(paint);
            _painting = Quad("Citadel",_camera.transform,paint);
            float width = 2*Backdrop*Mathf.Tan(View*.5f*Mathf.Deg2Rad)*16/9;
            _paintingHeight = width*art.height/art.width;
            _painting.localScale = new Vector3(width,_paintingHeight,1);
        }

        private Material BuildShadow()
        {
            const int size = 64;
            var soft = new Texture2D(size,size,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            for (int y=0;y<size;y++)
            for (int x=0;x<size;x++)
            {
                float edge = new Vector2(x+.5f-size/2,y+.5f-size/2).magnitude/(size/2);
                soft.SetPixel(x,y,new Color(.098f,.051f,.027f,.85f*(1-Mathf.Clamp01(edge))));
            }
            soft.Apply(false,true);
            var paint = VisualFactory.CreateTransparentMaterial(Color.white);
            paint.mainTexture = soft;
            paint.renderQueue = 2900;
            _owned.Add(soft);
            _owned.Add(paint);
            return paint;
        }

        private Transform Quad(string name, Transform parent, Material paint)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-.5f,-.5f,0), new Vector3(-.5f,.5f,0), new Vector3(.5f,.5f,0), new Vector3(.5f,-.5f,0) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0,1,2,0,2,3 }
            };
            _owned.Add(mesh);
            var quad = new GameObject(name).transform;
            quad.SetParent(parent,false);
            quad.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            quad.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return quad;
        }

        // top is the painting's scroll in 720ths of the screen height.
        public void Show(float time, float top, float dt)
        {
            float screen = 2*Backdrop*Mathf.Tan(View*.5f*Mathf.Deg2Rad);
            _painting.localPosition = new Vector3(0,screen*(.5f+top/720)-_paintingHeight*.5f,Backdrop);

            TitleFight.Evaluate(time,_actors,_shards);
            for (int i=0;i<_actors.Length;i++)
            {
                var a = _actors[i];
                _bodies[i].localPosition = a.Position;
                _bodies[i].localRotation = Quaternion.Euler(0,a.Yaw,0)*Quaternion.Euler(a.Lean,0,0);
                _rigs[i].Motion.Pose(a.Pose,a.Progress,dt);
                if (_rigs[i].NockedArrow != null) _rigs[i].NockedArrow.SetActive(a.Nocked);
                float size = 1-.3f*Mathf.Clamp01(a.Position.y);
                _shadows[i].localPosition = new Vector3(a.Position.x,.01f,a.Position.z);
                _shadows[i].localScale = new Vector3(1.9f*size,1.15f*size,1);
            }

            while (_diamonds.Count < _shards.Count)
                _diamonds.Add(CombatShapes.Diamond(transform,_glow).GetComponent<Renderer>());
            for (int i=0;i<_diamonds.Count;i++)
            {
                bool live = i < _shards.Count;
                _diamonds[i].enabled = live;
                if (!live) continue;
                var s = _shards[i];
                var t = _diamonds[i].transform;
                t.localPosition = s.Position;
                t.localRotation = Quaternion.FromToRotation(Vector3.up,s.Direction);
                t.localScale = new Vector3(s.Width,s.Length,s.Width);
                var color = s.Color.linear;
                color.a = s.Alpha;
                _tint.SetColor("_Color",color);
                _diamonds[i].SetPropertyBlock(_tint);
            }
            _camera.Render();
        }

        private void OnDestroy()
        {
            _camera.targetTexture = null;
            Picture.Release();
            Destroy(Picture);
            foreach (var paint in _paints) Destroy(paint);
            foreach (var item in _owned) Destroy(item);
        }
    }
}
