using System.Collections.Generic;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// Creates shared runtime materials, simple shapes, and lightweight procedural VFX bursts for hits, clashes, slashes, and abilities.
    /// </summary>
    public static class VisualFactory
    {
        // Both shaders are in the project's Always Included Shaders.
        private static readonly Dictionary<(Color, float, float, Color?), Material> LitMaterials = new();
        // Only share fixed colors. Pulses and other animated fades own their materials.
        private static readonly Dictionary<Color, Material> TransparentMaterials = new();

        public static Material CreateLitMaterial(Color color, float metallic = 0.15f, float smoothness = 0.45f, Color? emission = null)
        {
            var key = (color, metallic, smoothness, emission);
            if (LitMaterials.TryGetValue(key, out var mat) && mat != null) return mat;
            mat = new Material(Shader.Find("Standard")) { color = color };
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            return LitMaterials[key] = mat;
        }

        public static Material SharedTransparentMaterial(Color color)
        {
            if (!TransparentMaterials.TryGetValue(color, out var mat) || mat == null)
                TransparentMaterials[color] = mat = CreateTransparentMaterial(color);
            return mat;
        }

        public static Material CreateTransparentMaterial(Color color) => new(Shader.Find("Sprites/Default")) { color = color };

        public static GameObject CreatePrimitiveVisual(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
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
        private Vector3[] _velocities;
        private Mesh _mesh;
        private float _elapsed, _lifetime, _baseScale, _shown = -1f;

        public Color Color { get; private set; }

        public void Init(Color ink, int count, float speed, float lifetime, float scale)
        {
            Color = ink;
            _lifetime = Mathf.Max(0.08f, lifetime);
            _baseScale = Mathf.Max(scale, 0.2f);
            _velocities = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                _velocities[i] = new Vector3(Mathf.Cos(angle), Random.Range(0.3f, 1.1f), Mathf.Sin(angle)) * (speed * Random.Range(0.65f, 1.25f));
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
            var tiles = CombatShapes.TileMesh.Shared;
            foreach (var velocity in _velocities)
                tiles.Add(velocity * time + Vector3.down * (7f * time * time), Vector2.zero, half, Color, false, Mathf.Max(0.5f, 1f - 0.035f / half));
            tiles.Build(_mesh);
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
