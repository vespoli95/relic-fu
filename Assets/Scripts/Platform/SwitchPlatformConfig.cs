using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.Platform
{
    /// <summary>
    /// Nintendo Switch & Couch-Party Platform Helper.
    /// Configures 60 FPS frame pacing, safe area info, and controller rumble abstraction.
    /// </summary>
    public class SwitchPlatformConfig : MonoBehaviour
    {
        public static SwitchPlatformConfig Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            ApplyPlatformDefaults();
        }

        public static void ApplyPlatformDefaults()
        {
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;

#if UNITY_STANDALONE
            Application.runInBackground = true;
            QualitySettings.antiAliasing = 4;
#endif

#if UNITY_SWITCH
            // Nintendo Switch handheld (720p) & docked (1080p) optimization defaults:
            // Keep shadows crisp & lightweight and disable sleep while players are in a party match.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            QualitySettings.shadowDistance = 32f;
#endif
        }

        /// <summary>
        /// Triggers light tactile rumble on a player's gamepad (or Switch HD Rumble when Switch SDK is linked).
        /// </summary>
        public void PulseRumble(int slotIndex, float lowFreq = 0.25f, float highFreq = 0.5f, float duration = 0.1f)
        {
#if ENABLE_INPUT_SYSTEM
            if (slotIndex >= 0 && slotIndex < Gamepad.all.Count)
            {
                var pad = Gamepad.all[slotIndex];
                if (pad != null)
                {
                    pad.SetMotorSpeeds(lowFreq, highFreq);
                    StartCoroutine(StopRumbleAfter(pad, duration));
                }
            }
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private System.Collections.IEnumerator StopRumbleAfter(Gamepad pad, float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            if (pad != null)
            {
                pad.SetMotorSpeeds(0f, 0f);
            }
        }
#endif
    }
}
