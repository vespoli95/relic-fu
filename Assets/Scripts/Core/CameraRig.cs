using System.Collections.Generic;
using RelicFu.Combat;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Core
{
    /// <summary>
    /// Boomerang Fu-style angled top-down arena camera with gentle dynamic framing and screen shake.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        private Camera _cam;
        private float _shakeRemaining;
        private float _shakeMagnitude;
        private Vector3 _currentFocus;
        private float _currentDistance = 20f;
        private readonly List<FighterController> _targets = new List<FighterController>();

        public static CameraRig Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = gameObject.AddComponent<Camera>();
            _cam.fieldOfView = 42f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.08f, 0.09f, 0.13f, 1f);
        }

        public void SetTargets(IEnumerable<FighterController> fighters)
        {
            _targets.Clear();
            if (fighters != null)
            {
                _targets.AddRange(fighters);
            }
        }

        public void AddShake(float intensityMultiplier = 1f, float duration = 0.16f)
        {
            float baseIntensity = ConfigManager.Current.match.screenShakeIntensity;
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, baseIntensity * intensityMultiplier);
            _shakeRemaining = Mathf.Max(_shakeRemaining, duration);
        }

        private void LateUpdate()
        {
            var arena = ConfigManager.Current.arena;
            Vector3 focus = Vector3.zero;
            float maxSpread = Mathf.Max(arena.arenaWidth * 0.42f, arena.arenaDepth * 0.55f);

            int aliveCount = 0;
            Vector3 minPos = new Vector3(float.MaxValue, 0f, float.MaxValue);
            Vector3 maxPos = new Vector3(float.MinValue, 0f, float.MinValue);

            for (int i = 0; i < _targets.Count; i++)
            {
                var f = _targets[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 p = f.transform.position;
                focus += p;
                minPos = Vector3.Min(minPos, p);
                maxPos = Vector3.Max(maxPos, p);
                aliveCount++;
            }

            if (aliveCount > 0)
            {
                focus /= aliveCount;
                focus *= 0.38f; // Keep arena largely centered like Boomerang Fu
                float span = Vector3.Distance(minPos, maxPos);
                maxSpread = Mathf.Clamp(span * 0.52f + arena.cameraZoomPadding, 9f, Mathf.Max(arena.arenaWidth, arena.arenaDepth) * 0.85f);
            }

            float tilt = Mathf.Clamp(arena.cameraTiltDegrees, 35f, 80f);
            float targetDist = Mathf.Clamp(maxSpread * 1.45f, 14f, 34f);

            _currentFocus = Vector3.Lerp(_currentFocus, focus, Time.unscaledDeltaTime * 5f);
            _currentDistance = Mathf.Lerp(_currentDistance, targetDist, Time.unscaledDeltaTime * 4f);

            Quaternion rot = Quaternion.Euler(tilt, 0f, 0f);
            Vector3 basePos = _currentFocus - (rot * Vector3.forward) * _currentDistance;

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeRemaining > 0f)
            {
                _shakeRemaining -= Time.unscaledDeltaTime;
                shakeOffset = Random.insideUnitSphere * _shakeMagnitude;
                shakeOffset.z *= 0.4f;
                if (_shakeRemaining <= 0f) _shakeMagnitude = 0f;
            }

            transform.position = basePos + shakeOffset;
            transform.rotation = rot;
        }
    }
}
