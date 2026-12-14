using RelicFu.Arena;
using RelicFu.Config;
using RelicFu.Platform;
using RelicFu.UI;
using UnityEngine;

namespace RelicFu.Core
{
    /// <summary>
    /// Zero-setup entry point for Relic Fu.
    /// Automatically initializes lighting, arena, dynamic camera, procedural SoundFX,
    /// Switch platform defaults, MatchManager, FloatingTextOverlay, PartyHudUI, and ConfigSliderDrawer.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private static bool _bootstrapped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrapped()
        {
            if (_bootstrapped) return;
            var existing = FindObjectOfType<GameBootstrap>();
            if (existing == null)
            {
                var go = new GameObject("RelicFu_Bootstrap");
                go.AddComponent<GameBootstrap>();
            }
        }

        private void Awake()
        {
            if (_bootstrapped)
            {
                Destroy(gameObject);
                return;
            }
            _bootstrapped = true;

            ConfigManager.Load();

            if (FindObjectOfType<SwitchPlatformConfig>() == null)
                gameObject.AddComponent<SwitchPlatformConfig>();

            if (FindObjectOfType<SoundFX>() == null)
                gameObject.AddComponent<SoundFX>();

            if (FindObjectOfType<MusicPlayer>() == null)
                gameObject.AddComponent<MusicPlayer>();

            SetupLighting();

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }
            if (mainCam.GetComponent<CameraRig>() == null)
                mainCam.gameObject.AddComponent<CameraRig>();

            var arena = FindObjectOfType<ArenaBuilder>();
            if (arena == null)
            {
                var arenaObj = new GameObject("ArenaBuilder");
                arena = arenaObj.AddComponent<ArenaBuilder>();
            }
            arena.BuildArena(1);

            if (FindObjectOfType<MatchManager>() == null)
                gameObject.AddComponent<MatchManager>();

            if (GetComponent<ClassPortraitStudio>() == null)
                gameObject.AddComponent<ClassPortraitStudio>();

            if (GetComponent<FloatingTextOverlay>() == null)
                gameObject.AddComponent<FloatingTextOverlay>();

            if (GetComponent<ConfigSliderDrawer>() == null)
                gameObject.AddComponent<ConfigSliderDrawer>();

            if (GetComponent<PartyHudUI>() == null)
                gameObject.AddComponent<PartyHudUI>();
        }

        private void OnDestroy()
        {
            _bootstrapped = false;
        }

        private static void SetupLighting()
        {
            RenderSettings.ambientLight = new Color(0.28f, 0.30f, 0.38f);

            Light existingDir = null;
            var lights = FindObjectsOfType<Light>();
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    existingDir = lights[i];
                    break;
                }
            }

            if (existingDir == null)
            {
                var lightObj = new GameObject("CourtyardSunLight");
                existingDir = lightObj.AddComponent<Light>();
                existingDir.type = LightType.Directional;
            }

            existingDir.color = new Color(1.0f, 0.94f, 0.84f);
            existingDir.intensity = 1.15f;
            existingDir.shadows = LightShadows.Soft;
            existingDir.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }
    }
}
