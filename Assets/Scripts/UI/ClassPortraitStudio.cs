using System.Collections.Generic;
using RelicFu.Classes;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.UI
{
    /// <summary>
    /// Renders live 3D rotating showcase portraits of the exact in-game character designs
    /// (from ClassVisualBuilder) into RenderTextures displayed directly on the Lobby cards.
    /// Zero overhead during matches — only renders while in Lobby!
    /// </summary>
    public class ClassPortraitStudio : MonoBehaviour
    {
        public static ClassPortraitStudio Instance { get; private set; }

        private class PortraitStage
        {
            public ClassId Id;
            public Transform Turntable;
            public Camera Camera;
            public RenderTexture Texture;
            public readonly List<Material> OwnedMaterials = new List<Material>();
        }

        private readonly Dictionary<ClassId, PortraitStage> _stages = new Dictionary<ClassId, PortraitStage>();
        private GameObject _studioRoot;
        private float _renderAccum;

        private void Awake()
        {
            Instance = this;
            BuildAllStages();
        }

        public Texture GetPortrait(ClassId id)
        {
            return _stages.TryGetValue(id, out var stage) ? stage.Texture : null;
        }

        private void BuildAllStages()
        {
            _studioRoot = new GameObject("ClassPortraitStudio_Offscreen");
            _studioRoot.transform.SetParent(transform, false);

            var all = ClassCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var def = all[i];
                var stage = new PortraitStage { Id = def.Id };

                // Place each mini showcase stage far away from the main arena (at x = 1200+)
                Vector3 stageOrigin = new Vector3(1200f + i * 24f, -60f, 0f);
                var stageObj = new GameObject($"PortraitStage_{def.Id}");
                stageObj.transform.SetParent(_studioRoot.transform, false);
                stageObj.transform.position = stageOrigin;

                // Subtle stone pedestal
                var pedMat = VisualFactory.CreateLitMaterial(new Color(0.22f, 0.24f, 0.30f), 0.2f, 0.35f);
                var rimMat = VisualFactory.CreateLitMaterial(def.AccentColor, 0.4f, 0.8f, def.AccentColor * 0.9f);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, stageObj.transform, "Pedestal", new Vector3(0f, -0.10f, 0f), new Vector3(1.55f, 0.10f, 1.55f), pedMat);
                VisualFactory.CreatePrimitiveVisual(PrimitiveType.Cylinder, stageObj.transform, "PedestalRim", new Vector3(0f, -0.02f, 0f), new Vector3(1.64f, 0.03f, 1.64f), rimMat);

                // Turntable holding the EXACT same 3D character design used in-game!
                var turntable = new GameObject("Turntable").transform;
                turntable.SetParent(stageObj.transform, false);
                turntable.localPosition = Vector3.zero;

                var dummyRenderers = new List<Renderer>();
                ClassVisualBuilder.BuildCharacterMesh(turntable, def, dummyRenderers, stage.OwnedMaterials, includeBaseRing: false);
                stage.Turntable = turntable;

                // Dedicated warm studio point light for crisp shading & readability
                var keyLightObj = new GameObject("KeyLight");
                keyLightObj.transform.SetParent(stageObj.transform, false);
                keyLightObj.transform.localPosition = new Vector3(-1.8f, 2.8f, 2.6f);
                var keyLight = keyLightObj.AddComponent<Light>();
                keyLight.type = LightType.Point;
                keyLight.range = 10f;
                keyLight.intensity = 2.6f;
                keyLight.color = new Color(1.0f, 0.96f, 0.90f);

                // Class-colored rim light behind character
                var rimLightObj = new GameObject("RimLight");
                rimLightObj.transform.SetParent(stageObj.transform, false);
                rimLightObj.transform.localPosition = new Vector3(1.6f, 2.2f, -2.0f);
                var rimLight = rimLightObj.AddComponent<Light>();
                rimLight.type = LightType.Point;
                rimLight.range = 9f;
                rimLight.intensity = 2.2f;
                rimLight.color = def.AccentColor;

                // Dedicated portrait camera (disabled so we only render manually while in Lobby!)
                var camObj = new GameObject($"PortraitCam_{def.Id}");
                camObj.transform.SetParent(stageObj.transform, false);
                bool tall = def.Id == ClassId.Pyromancer || def.Id == ClassId.Witch || def.Id == ClassId.Priest;
                float distance = tall ? 5.42f : def.Id == ClassId.Warlord ? 5.5f : 4.85f;
                camObj.transform.localPosition = new Vector3(0f, 1.48f, distance);
                camObj.transform.LookAt(stageOrigin + new Vector3(0f, tall ? 1.24f : 1.02f, 0f));

                var cam = camObj.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = 32f;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 12f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.Lerp(new Color(0.07f, 0.08f, 0.13f, 1f), def.PrimaryColor, 0.22f);

                var rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 2;
                rt.Create();
                cam.targetTexture = rt;

                stage.Camera = cam;
                stage.Texture = rt;
                _stages[def.Id] = stage;
            }


        }

        public ClassId? Preview { get; set; }

        private void Update()
        {
            if (!Preview.HasValue || MatchManager.Instance == null || MatchManager.Instance.State != MatchState.Lobby)
                return;

            // Smooth ~30 FPS turntable update while browsing the Lobby
            _renderAccum += Time.unscaledDeltaTime;
            if (_renderAccum >= 0.033f)
            {
                _renderAccum = 0f;
                RenderAll(Time.unscaledTime);
            }
        }

        private void RenderAll(float time)
        {
            int idx = 0;
            foreach (var kv in _stages)
            {
                var stage = kv.Value;
                if (stage.Id != Preview) continue;
                if (stage.Turntable != null)
                {
                    // Gentle heroic 3/4 sway so both weapon, armor, and cape/quiver show off cleanly
                    bool tall = stage.Id == ClassId.Witch || stage.Id == ClassId.Priest;
                    float yaw = Mathf.Sin(time * 0.95f + idx * 1.1f) * (tall ? 10f : 34f);
                    stage.Turntable.localRotation = Quaternion.Euler(0f, yaw, 0f);
                }
                if (stage.Camera != null)
                {
                    stage.Camera.Render();
                }
                idx++;
            }
        }

        private void OnDestroy()
        {
            foreach (var kv in _stages)
            {
                var s = kv.Value;
                if (s.Camera != null) s.Camera.targetTexture = null;
                if (s.Texture != null)
                {
                    s.Texture.Release();
                    Destroy(s.Texture);
                }
                for (int i = 0; i < s.OwnedMaterials.Count; i++)
                {
                    if (s.OwnedMaterials[i] != null) Destroy(s.OwnedMaterials[i]);
                }
            }
            _stages.Clear();
        }
    }
}
