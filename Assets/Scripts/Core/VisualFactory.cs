using System.Collections.Generic;
using RelicFu.Net;
using UnityEngine;

namespace RelicFu.Core
{
    /// <summary>
    /// Creates safe runtime materials (works on both Built-in RP and URP without pink shaders)
    /// and lightweight procedural VFX bursts for hits, clashes, slashes, and abilities.
    /// </summary>
    public static class VisualFactory
    {
        private static Shader _cachedOpaqueShader;
        private static Shader _cachedUnlitShader;
        private static Shader _cachedPrimitiveFallbackShader;
        private static Font _cachedFont;
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        public static Font GetDefaultFont()
        {
            if (_cachedFont != null) return _cachedFont;

            // Unity 2022.2+ / Unity 6 uses LegacyRuntime.ttf; older Unity uses Arial.ttf
            _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_cachedFont == null)
                _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _cachedFont;
        }

        private static Shader GetPrimitiveFallbackShader()
        {
            if (_cachedPrimitiveFallbackShader != null) return _cachedPrimitiveFallbackShader;

            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            temp.hideFlags = HideFlags.HideAndDontSave;
            var renderer = temp.GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                _cachedPrimitiveFallbackShader = renderer.sharedMaterial.shader;
            }

            if (Application.isPlaying) Object.Destroy(temp);
            else Object.DestroyImmediate(temp);

            return _cachedPrimitiveFallbackShader;
        }

        private static Shader GetLitShader()
        {
            if (_cachedOpaqueShader != null) return _cachedOpaqueShader;

            _cachedOpaqueShader = Shader.Find("Universal Render Pipeline/Lit");
            if (_cachedOpaqueShader == null) _cachedOpaqueShader = Shader.Find("Standard");
            if (_cachedOpaqueShader == null) _cachedOpaqueShader = Shader.Find("Legacy Shaders/Diffuse");
            if (_cachedOpaqueShader == null) _cachedOpaqueShader = Shader.Find("Sprites/Default");
            if (_cachedOpaqueShader == null) _cachedOpaqueShader = GetPrimitiveFallbackShader();
            return _cachedOpaqueShader;
        }

        private static Shader GetUnlitShader()
        {
            if (_cachedUnlitShader != null) return _cachedUnlitShader;

            _cachedUnlitShader = Shader.Find("Sprites/Default");
            if (_cachedUnlitShader == null) _cachedUnlitShader = Shader.Find("Unlit/Color");
            if (_cachedUnlitShader == null) _cachedUnlitShader = GetLitShader();
            if (_cachedUnlitShader == null) _cachedUnlitShader = GetPrimitiveFallbackShader();
            return _cachedUnlitShader;
        }

        public static Material CreateLitMaterial(Color color, float metallic = 0.15f, float smoothness = 0.45f, Color? emission = null)
        {
            string key = $"lit_{color.r:F2}_{color.g:F2}_{color.b:F2}_{color.a:F2}_{metallic:F1}_{smoothness:F1}_{emission?.GetHashCode() ?? 0}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Shader shader = GetLitShader() ?? GetPrimitiveFallbackShader();
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emission.Value);
            }

            _matCache[key] = mat;
            return mat;
        }

        // Only share fixed colors. Pulses and other animated fades own their materials.
        private static readonly Dictionary<Color, Material> TransparentMaterials = new();

        public static Material SharedTransparentMaterial(Color color)
        {
            if (!TransparentMaterials.TryGetValue(color, out var mat) || mat == null)
                TransparentMaterials[color] = mat = CreateTransparentMaterial(color);
            return mat;
        }

        public static Material CreateTransparentMaterial(Color color)
        {
            Shader shader = GetUnlitShader() ?? GetPrimitiveFallbackShader();
            var mat = shader != null ? new Material(shader) : new Material(Shader.Find("Standard"));
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            return mat;
        }

        public static GameObject CreatePrimitiveVisual(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && mat != null)
                renderer.sharedMaterial = mat;

            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) { col.enabled = false; Object.Destroy(col); }
            }

            return go;
        }

        public static void SpawnBurst(Vector3 position, Color color, int count = 10, float speed = 7f, float lifetime = 0.35f, float scale = 0.22f)
        {
            if (!OnlineFx.Burst(position, color, count, speed, lifetime, scale)) return;
            var host = new GameObject("VFX_Burst");
            host.transform.position = position;
            var fx = host.AddComponent<TransientBurstEffect>();
            fx.Init(Inks.Snap(color), count, speed, lifetime, scale);
        }

        public static void SpawnRingPulse(Vector3 position, Color color, float startRadius, float endRadius, float duration)
        {
            if (!OnlineFx.Ring(position, color, startRadius, endRadius, duration)) return;
            TransientRingPulse.Spawn(new Vector3(position.x, 0.08f, position.z), Inks.Snap(color), startRadius, endRadius, duration);
        }
    }

    /// <summary>Square sparks that fly out and fall, all in one mesh.</summary>
    public class TransientBurstEffect : MonoBehaviour
    {
        private readonly List<Vector3> _velocities = new List<Vector3>();
        private readonly CombatShapes.TileMesh _tiles = new();
        private Mesh _mesh;
        private float _elapsed, _lifetime, _baseScale, _shown = -1f;

        public Color Color { get; private set; }

        public void Init(Color ink, int count, float speed, float lifetime, float scale)
        {
            Color = ink;
            _lifetime = Mathf.Max(0.08f, lifetime);
            _baseScale = Mathf.Max(scale, 0.2f);
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                _velocities.Add(new Vector3(Mathf.Cos(angle), Random.Range(0.3f, 1.1f), Mathf.Sin(angle)) * (speed * Random.Range(0.65f, 1.25f)));
            }
            _mesh = new Mesh();
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Inks.Tiles;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Draw();
        }

        private void Draw()
        {
            // The first step already shows them on their way.
            float time = Mathf.Min(Inks.Step(_elapsed) + 0.03f, _lifetime);
            if (time == _shown) return;
            _shown = time;
            float half = _baseScale * 0.5f * Mathf.Lerp(1f, 0.45f, time / _lifetime);
            foreach (var velocity in _velocities)
                _tiles.Add(velocity * time + Vector3.down * (7f * time * time), Vector2.zero, half, Color, false, Mathf.Max(0.5f, 1f - 0.035f / half));
            _tiles.Build(_mesh);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            if (_elapsed >= _lifetime) Destroy(gameObject);
            else Draw();
        }

        private void OnDestroy() => Destroy(_mesh);
    }
}
