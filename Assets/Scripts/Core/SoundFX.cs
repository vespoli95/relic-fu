using System.Collections.Generic;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Core
{
    public enum SfxType
    {
        Throw,
        Catch,
        Slash,
        Clash,
        Dash,
        Ability,
        Kill,
        Portal,
        CrateBreak,
        ShrinePickup,
        CountdownTick,
        RoundWin
    }

    /// <summary>
    /// Procedural Web/Retro-Medieval AudioClip synthesizer so every throw, clash, deflect,
    /// slash, portal warp, and KO has punchy audio feedback with zero external audio files.
    /// </summary>
    public class SoundFX : MonoBehaviour
    {
        public static SoundFX Instance { get; private set; }

        private AudioSource _source;
        private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>();

        private void Awake()
        {
            Instance = this;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            GenerateAllClips();
        }

        public static void Play(SfxType type, float volumeScale = 1f, float pitchJitter = 0.08f)
        {
            if (Instance == null || Instance._source == null) return;
            float master = ConfigManager.Current.audio != null ? ConfigManager.Current.audio.masterVolume : 0.65f;
            if (master <= 0.001f) return;

            if (Instance._clips.TryGetValue(type, out var clip) && clip != null)
            {
                Instance._source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
                Instance._source.PlayOneShot(clip, Mathf.Clamp01(master * volumeScale));
            }
        }

        private void GenerateAllClips()
        {
            _clips[SfxType.Throw] = SynthSweep("Throw", 0.14f, 440f, 180f, 0.25f, addNoise: true);
            _clips[SfxType.Catch] = SynthSweep("Catch", 0.08f, 320f, 580f, 0.18f, addNoise: false);
            _clips[SfxType.Slash] = SynthSweep("Slash", 0.13f, 680f, 160f, 0.32f, addNoise: true);
            _clips[SfxType.Clash] = SynthMetallic("Clash", 0.22f, 940f, 1480f, 0.42f);
            _clips[SfxType.Dash] = SynthSweep("Dash", 0.12f, 220f, 520f, 0.22f, addNoise: true);
            _clips[SfxType.Ability] = SynthChord("Ability", 0.26f, new[] { 392f, 493.88f, 587.33f }, 0.28f);
            _clips[SfxType.Kill] = SynthKillImpact("Kill", 0.34f);
            _clips[SfxType.Portal] = SynthSweep("Portal", 0.20f, 280f, 880f, 0.28f, addNoise: false);
            _clips[SfxType.CrateBreak] = SynthSweep("CrateBreak", 0.16f, 210f, 70f, 0.35f, addNoise: true);
            _clips[SfxType.ShrinePickup] = SynthChord("ShrinePickup", 0.30f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.30f);
            _clips[SfxType.CountdownTick] = SynthSweep("Countdown", 0.09f, 540f, 540f, 0.24f, addNoise: false);
            _clips[SfxType.RoundWin] = SynthChord("RoundWin", 0.45f, new[] { 440f, 554.37f, 659.25f, 880f }, 0.34f);
        }

        private static AudioClip SynthSweep(string name, float duration, float fStart, float fEnd, float amp, bool addNoise)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] data = new float[len];
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = (1f - t) * (1f - t);
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float s = Mathf.Sin(phase);
                if (addNoise) s = s * 0.65f + (Random.value * 2f - 1f) * 0.35f;
                data[i] = s * env * amp;
            }

            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthMetallic(string name, float duration, float f1, float f2, float amp)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)sr;
                float env = Mathf.Pow(1f - t, 2.2f);
                float s = Mathf.Sin(2f * Mathf.PI * f1 * time) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * f2 * time) * 0.35f
                        + Mathf.Sin(2f * Mathf.PI * (f2 * 1.41f) * time) * 0.15f;
                data[i] = s * env * amp;
            }

            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthChord(string name, float duration, float[] freqs, float amp)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)sr;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * (1f - t);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[k] * time);
                }
                data[i] = (sum / freqs.Length) * env * amp;
            }

            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthKillImpact(string name, float duration)
        {
            const int sr = 22050;
            int len = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] data = new float[len];
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Pow(1f - t, 1.8f);
                float freq = Mathf.Lerp(190f, 52f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float punch = Mathf.Sin(phase) * 0.7f + (Random.value * 2f - 1f) * 0.3f * (1f - t);
                data[i] = punch * env * 0.48f;
            }

            var clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
