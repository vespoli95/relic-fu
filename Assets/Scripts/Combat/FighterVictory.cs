using RelicFu.Arena;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEngine;

namespace RelicFu.Combat
{
    // Whoever still stands when a round ends has won it. The camera shows them from close up, see CameraRig.
    public partial class FighterController
    {
        private bool _celebrated;

        /// <summary>Lands, comes out of hiding, steps out from behind the bottom wall, turns to the camera, then does the ability's move without the ability.</summary>
        private void Celebrate(MatchManager match)
        {
            float dt = Time.deltaTime;
            BreakStealth();
            _isDrawingBow = false;
            UpdateTimers(dt);

            var cfg = ConfigManager.Current.match;
            float since = match.WinnerSeconds - cfg.finalKillSlowMoDuration;
            // The wall at the bottom of the screen would hide most of them. Something in the way may stop them, so not for long.
            bool step = since > 0f && since < 1f && !_celebrated && ArenaBuilder.Instance != null &&
                ArenaBuilder.Instance.FloorBelow(transform.position, 2f) < 2f;
            UpdateMovement(new FighterInputFrame { Move = step ? Vector2.up : Vector2.zero }, dt);
            if (since > 0f)
            {
                _facing = step ? Vector3.forward : Vector3.back;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(_facing), 540f * Time.unscaledDeltaTime);
            }
            // As the camera arrives.
            bool ready = !step && !_isAirborne && Vector3.Angle(transform.forward, Vector3.back) < 45f;
            if (!_celebrated && ready && since >= cfg.winnerZoomSeconds * .7f)
            {
                _celebrated = true;
                _attackAnimTimer = 0f;
                _castTimer = CastDuration;
            }
            UpdateVisualStates(dt);
        }
    }
}
