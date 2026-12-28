using System.Collections.Generic;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.UI
{
    /// <summary>
    /// Renders the animated match rigs into transparent textures for the lobby.
    /// Cameras, poses and lights match web/src/ui/classPortraitStudio.ts.
    /// Zero overhead during matches — only renders while in Lobby!
    /// </summary>
    public class ClassPortraitStudio : MonoBehaviour
    {
        public static ClassPortraitStudio Instance { get; private set; }

        private class PortraitStage
        {
            public ClassId Id;
            public CharacterVisualRig Rig;
            public Transform Turntable;
            public Camera Camera;
            public RenderTexture Texture, Thumbnail;
            public readonly List<Material> OwnedMaterials = new List<Material>();
        }

        private readonly Dictionary<ClassId, PortraitStage> _stages = new Dictionary<ClassId, PortraitStage>();
        private Texture2D _shadow;
        private Material _shadowPaint;
        private Mesh _shadowMesh;
        private float _renderAccum;

        public ClassId? Preview { get; set; }

        private void Awake()
        {
            Instance = this;
            BuildShadow();
            var root = new GameObject("ClassPortraitStudio_Offscreen").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < ClassCatalog.All.Count; i++)
                BuildStage(root, ClassCatalog.All[i], i);
        }

        public Texture GetPortrait(ClassId id)
        {
            return _stages.TryGetValue(id, out var stage) ? stage.Texture : null;
        }

        public Texture GetThumbnail(ClassId id)
        {
            return _stages.TryGetValue(id, out var stage) ? stage.Thumbnail : null;
        }

        private void BuildShadow()
        {
            const int size = 64;
            _shadow = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x + .5f - size / 2, y + .5f - size / 2).magnitude;
                _shadow.SetPixel(x, y, new Color(.098f, .051f, .027f, .98f * (1f - Mathf.InverseLerp(2f, 32f, distance))));
            }
            _shadow.Apply(false, true);
            _shadowPaint = VisualFactory.CreateTransparentMaterial(Color.white);
            _shadowPaint.mainTexture = _shadow;
            _shadowMesh = new Mesh
            {
                vertices = new[] { new Vector3(-.975f, 0, -.59f), new Vector3(-.975f, 0, .59f), new Vector3(.975f, 0, .59f), new Vector3(.975f, 0, -.59f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
        }

        private void BuildStage(Transform root, ClassDefinition def, int index)
        {
            var stage = new PortraitStage { Id = def.Id };
            // Keep the stages far away from the arena and from each other.
            var origin = new GameObject($"PortraitStage_{def.Id}").transform;
            origin.SetParent(root, false);
            origin.position = new Vector3(1200f + index * 24f, -60f, 0f);

            var contact = new GameObject("Contact shadow");
            contact.transform.SetParent(origin, false);
            contact.AddComponent<MeshFilter>().sharedMesh = _shadowMesh;
            contact.AddComponent<MeshRenderer>().sharedMaterial = _shadowPaint;

            stage.Turntable = new GameObject("Turntable").transform;
            stage.Turntable.SetParent(origin, false);
            var renderers = new List<Renderer>();
            stage.Rig = ClassVisualBuilder.BuildCharacterMesh(stage.Turntable, def, renderers, stage.OwnedMaterials, includeBaseRing: false);
            var shader = Resources.Load<Shader>("Fighters/Portrait");
            foreach (var paint in stage.OwnedMaterials)
            {
                int queue = paint.renderQueue;
                paint.shader = shader;
                paint.renderQueue = queue;
            }

            bool wide = def.Id == ClassId.Necromancer || def.Id == ClassId.Warlord;
            bool tall = wide || def.Id == ClassId.Pyromancer || def.Id == ClassId.Witch || def.Id == ClassId.Priest;
            var cam = new GameObject($"PortraitCam_{def.Id}").AddComponent<Camera>();
            cam.transform.SetParent(origin, false);
            cam.transform.localPosition = new Vector3(0f, 1.55f, def.Id == ClassId.Warlord ? 5.95f : tall ? 5.42f : 4.55f);
            // Unity and Three have opposite handedness, so sideways offsets change sign.
            cam.transform.LookAt(origin.position + new Vector3(wide ? -.18f : 0f, tall ? 1.24f : 1.04f, 0f));
            cam.enabled = false; // Render on demand while the lobby is open.
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 12f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.allowHDR = false;

            stage.Texture = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            stage.Texture.Create();
            stage.Thumbnail = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32);
            stage.Thumbnail.Create();
            cam.targetTexture = stage.Texture;
            stage.Camera = cam;
            _stages[def.Id] = stage;
        }

        private void Start()
        {
            // Cache every fighter once. Only the focused one needs ongoing renders.
            foreach (var stage in _stages.Values)
            {
                Render(stage, 0f, 0f);
                Shrink(stage);
            }
        }

        // Halve the portrait in steps so the party rows get a smooth thumbnail.
        private static void Shrink(PortraitStage stage)
        {
            var half = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32);
            var quarter = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(stage.Texture, half);
            Graphics.Blit(half, quarter);
            Graphics.Blit(quarter, stage.Thumbnail);
            RenderTexture.ReleaseTemporary(half);
            RenderTexture.ReleaseTemporary(quarter);
        }

        private void Update()
        {
            if (!Preview.HasValue || MatchManager.Instance == null || MatchManager.Instance.State != MatchState.Lobby)
                return;
            _renderAccum += Time.unscaledDeltaTime;
            if (_renderAccum < 0.033f) return;
            Render(_stages[Preview.Value], Time.unscaledTime, _renderAccum);
            _renderAccum = 0f;
        }

        private static void Render(PortraitStage stage, float time, float dt)
        {
            // Keep tall weapons on the outside of the portrait as the model turns.
            float sweep = Mathf.Sin(time * .95f);
            float yaw = stage.Id switch
            {
                ClassId.Ranger => -9f + sweep * 10f,
                ClassId.Necromancer => 4f + sweep * 6f,
                ClassId.Pyromancer or ClassId.Warlord or ClassId.Witch or ClassId.Priest => 4f + sweep * 10f,
                _ => sweep * 24f
            };
            stage.Turntable.localRotation = Quaternion.Euler(0f, -yaw, 0f);
            stage.Rig.Motion.Pose("Idle", Mathf.Repeat(time * .25f, 1f), dt);
            stage.Camera.Render();
        }

        private void OnDestroy()
        {
            foreach (var stage in _stages.Values)
            {
                if (stage.Camera != null) stage.Camera.targetTexture = null;
                foreach (var texture in new[] { stage.Texture, stage.Thumbnail })
                {
                    if (texture == null) continue;
                    texture.Release();
                    Destroy(texture);
                }
                foreach (var paint in stage.OwnedMaterials)
                    if (paint != null) Destroy(paint);
            }
            _stages.Clear();
            Destroy(_shadow);
            Destroy(_shadowPaint);
            Destroy(_shadowMesh);
        }
    }
}
