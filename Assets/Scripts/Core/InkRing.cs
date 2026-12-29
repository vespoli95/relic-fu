using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.Core
{
    /// <summary>A flat mark on the ground, drawn in tiles at its true size in meters whatever it is attached to.</summary>
    public sealed class InkRing : MonoBehaviour
    {
        public enum Kind { Ring, Danger, Outside, Dashes }
        private static readonly int RadiusId = Shader.PropertyToID("_Radius"), FadeId = Shader.PropertyToID("_Fade");
        private static Material[] _paints;
        private static Mesh _square;

        public Color Color { get; private set; }
        public float Radius { get; private set; }
        private MaterialPropertyBlock _props;
        private MeshRenderer _renderer;
        private bool _ownShape;

        /// <summary>The danger edge is for anything that is about to hurt or slow you, with its outer edge at the exact radius.</summary>
        public static InkRing Create(Transform parent, string name, Kind kind, Color color, float y, float radius, Mesh shape = null)
        {
            if (_paints == null || _paints[0] == null)
            {
                _paints = new Material[4];
                for (int i = 0; i < _paints.Length; i++)
                {
                    _paints[i] = new Material(Resources.Load<Shader>("InkGround"));
                    _paints[i].SetFloat("_Kind", i);
                }
            }
            if (_square == null)
            {
                _square = new Mesh {
                    vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
                    triangles = new[] { 0, 1, 2, 0, 2, 3 }
                };
                _square.RecalculateNormals();
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * y;
            var ring = go.AddComponent<InkRing>();
            ring._ownShape = shape != null;
            go.AddComponent<MeshFilter>().sharedMesh = shape != null ? shape : _square;
            ring._renderer = go.AddComponent<MeshRenderer>();
            ring._renderer.sharedMaterial = _paints[(int)kind];
            ring._renderer.shadowCastingMode = ShadowCastingMode.Off;
            ring._renderer.receiveShadows = false;
            ring._props = new MaterialPropertyBlock();
            ring.Color = color;
            ring._props.SetColor("_Color", color);
            ring.SetRadius(radius);
            return ring;
        }

        public void SetRadius(float radius)
        {
            Radius = radius;
            // Some room for the outline, and for a parent that is a little smaller than life.
            if (!_ownShape) transform.localScale = new Vector3(radius * 1.5f + .3f, 1, radius * 1.5f + .3f);
            _props.SetFloat(RadiusId, radius);
            _renderer.SetPropertyBlock(_props);
        }

        /// <summary>For dashes, which run forward from the middle of their near end.</summary>
        public void SetLength(float length)
        {
            transform.localScale = new Vector3(.4f, 1, length + .2f);
            _props.SetFloat(RadiusId, length);
            _renderer.SetPropertyBlock(_props);
        }

        /// <summary>Takes tiles away one by one, from 0 (all there) to 1 (gone).</summary>
        public void SetFade(float fade)
        {
            _props.SetFloat(FadeId, fade);
            _renderer.SetPropertyBlock(_props);
        }
    }

    public class TransientRingPulse : MonoBehaviour
    {
        private InkRing _ring;
        private float _startR, _endR, _duration, _elapsed;

        public static void Spawn(Vector3 position, Color ink, float startR, float endR, float duration)
        {
            var ring = InkRing.Create(null, "VFX_Ring", InkRing.Kind.Ring, ink, 0, startR);
            ring.transform.position = position;
            var pulse = ring.gameObject.AddComponent<TransientRingPulse>();
            pulse._ring = ring;
            pulse._startR = startR;
            pulse._endR = endR;
            pulse._duration = Mathf.Max(.08f, duration);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            _ring.SetRadius(Mathf.Lerp(_startR, _endR, 1f - (1f - t) * (1f - t)));
            _ring.SetFade(Mathf.Clamp01(Inks.Step(_elapsed) / _duration * 1.6f - .6f));
            if (_elapsed >= _duration) Destroy(gameObject);
        }
    }
}
