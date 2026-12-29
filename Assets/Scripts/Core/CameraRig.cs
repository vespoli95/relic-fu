using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// Angled top-down arena camera with gentle dynamic framing and screen shake.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        private Camera _cam;
        private float _shakeRemaining;
        private float _shakeMagnitude;
        private Vector3 _currentFocus;
        private float _currentDistance = 38f;
        private bool _hasInitializedPose, _onGate;
        private readonly List<FighterController> _targets = new List<FighterController>();

        public static CameraRig Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = gameObject.AddComponent<Camera>();
            _cam.fieldOfView = 42f;
            _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 220f);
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
            if (!OnlineFx.Shake(intensityMultiplier, duration)) return;
            float baseIntensity = ConfigManager.Current.match.screenShakeIntensity * PersonalSettings.Current.shake;
            if (baseIntensity <= 0) return;
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, baseIntensity * intensityMultiplier);
            _shakeRemaining = Mathf.Max(_shakeRemaining, duration);
        }

        private void LateUpdate()
        {
            var arena = ConfigManager.Current.arena;
            Vector3 focus = Vector3.zero;

            int aliveCount = 0;
            Vector3 minPos = new Vector3(float.MaxValue, 0f, float.MaxValue);
            Vector3 maxPos = new Vector3(float.MinValue, 0f, float.MinValue);

            for (int i = 0; i < _targets.Count; i++)
            {
                var f = _targets[i];
                if (f == null || !f.IsAlive) continue;
                Vector3 p = f.transform.position;
                p.y = 0;
                focus += p;
                minPos = Vector3.Min(minPos, p);
                maxPos = Vector3.Max(maxPos, p);
                aliveCount++;
            }

            float tilt = Mathf.Clamp(arena.cameraTiltDegrees, 35f, 80f);
            float halfFovRad = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float tiltRad = tilt * Mathf.Deg2Rad;
            float aspect = Mathf.Max(1.0f, _cam.aspect);

            // Frame the entire playing surface cleanly (including outer perimeter walls)
            float halfW = ArenaBuilder.Width * 0.5f + 1.3f;
            float halfD = ArenaBuilder.Depth * 0.5f + 1.3f;
            float bottomAngleRad = Mathf.Min(tiltRad + halfFovRad, 86f * Mathf.Deg2Rad);
            float denomDepth = Mathf.Max(0.15f, Mathf.Sin(halfFovRad) / Mathf.Sin(bottomAngleRad));
            float distForDepth = halfD / denomDepth;
            float distForWidth = (halfW / (Mathf.Tan(halfFovRad) * aspect)) + halfD * Mathf.Cos(tiltRad);
            float fullArenaDist = Mathf.Max(distForDepth, distForWidth) + arena.cameraZoomPadding * 0.7f;

            float targetDist = fullArenaDist;
            if (aliveCount > 0)
            {
                focus /= aliveCount;
                focus *= 0.16f; // Subtle follow while keeping the full larger arena framed
                float span = Vector3.Distance(minPos, maxPos);
                float diag = Mathf.Max(1f, new Vector2(ArenaBuilder.Width, ArenaBuilder.Depth).magnitude);
                float spanNorm = Mathf.Clamp01(span / diag);
                targetDist = fullArenaDist * Mathf.Lerp(0.95f, 1.08f, spanNorm);
            }

            // While fighters walk in, look a little lower to see the drawbridge. It goes back to normal during the countdown.
            var match = MatchManager.Instance;
            bool wasOnGate = _onGate;
            _onGate = match != null && match.EntranceRemaining > 0f;
            if (_onGate)
            {
                focus = new Vector3(0f, 0f, -.135f * ArenaBuilder.Depth);
                targetDist = fullArenaDist * 1.03f;
            }

            targetDist = Mathf.Clamp(targetDist, 18f, 80f);

            if (!_hasInitializedPose || (_onGate && !wasOnGate))
            {
                _currentFocus = focus;
                _currentDistance = targetDist;
                _hasInitializedPose = true;
            }
            else
            {
                _currentFocus = Vector3.Lerp(_currentFocus, focus, Time.unscaledDeltaTime * 5f);
                _currentDistance = Mathf.Lerp(_currentDistance, targetDist, Time.unscaledDeltaTime * 4f);
            }

            // The usual view carries on underneath, so it is back the moment the scores cover the arena.
            Vector3 lookAt = _currentFocus;
            float distance = _currentDistance;
            if (match != null && match.WinnerZoom > 0f) CloseUp(match, halfFovRad, aspect, ref tilt, ref lookAt, ref distance);

            Quaternion rot = Quaternion.Euler(tilt, 0f, 0f);
            Vector3 basePos = lookAt - (rot * Vector3.forward) * distance;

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

        /// <summary>Glides in on everyone still standing on the winning side. After a draw there is nobody, so the view stays.</summary>
        private void CloseUp(MatchManager match, float halfFov, float aspect, ref float tilt, ref Vector3 focus, ref float distance)
        {
            const float margin = 2f;
            const float clearHeight = .55f; // Of the half above the middle. The scroll that names the winner covers the rest.
            const float wallHeight = 3.3f; // With the battlements on top.
            Bounds? winners = null;
            float room = 3f; // Between the lowest winner and the wall at the bottom of the screen.
            foreach (var f in _targets)
            {
                if (f == null || !f.IsAlive || !match.Slots[f.SlotIndex].WonRound) continue;
                var chest = new Bounds(f.transform.position + Vector3.up * (.8f * f.FighterScale), Vector3.zero);
                if (winners.HasValue) chest.Encapsulate(winners.Value);
                winners = chest;
                if (ArenaBuilder.Instance != null) room = ArenaBuilder.Instance.FloorBelow(f.transform.position, room);
            }
            if (!winners.HasValue) return;

            // The usual view looks down more steeply on the bottom of the arena. Keep that angle, and look over the wall there
            // if they stand right behind it.
            Vector3 middle = winners.Value.center, half = winners.Value.extents;
            Vector3 way = middle + Vector3.back * half.z - (focus - Quaternion.Euler(tilt, 0f, 0f) * Vector3.forward * distance);
            float steep = Mathf.Max(Mathf.Atan2(-way.y, way.z), Mathf.Atan2(wallHeight, room + .15f)) * Mathf.Rad2Deg;
            steep = Mathf.Clamp(steep, tilt, 85f);

            // Teammates can stand far apart, so stay back as far as it takes to see them all.
            float sin = Mathf.Sin(steep * Mathf.Deg2Rad), cos = Mathf.Cos(steep * Mathf.Deg2Rad), view = Mathf.Tan(halfFov);
            float fit = half.y * sin + half.z * cos + Mathf.Max((half.x + margin) / (view * aspect),
                (half.y * cos + half.z * sin + margin) / (view * clearHeight));
            float close = Mathf.Min(distance, Mathf.Max(ConfigManager.Current.arena.winnerZoomDistance, fit));

            // They grow at an even pace, and move to the middle of the screen in a straight line.
            float t = match.WinnerZoom, from = distance;
            distance = from * Mathf.Pow(close / from, t);
            focus = Vector3.LerpUnclamped(middle, focus, (1f - t) * distance / from);
            tilt = Mathf.Lerp(tilt, steep, t);
        }
    }
}
