using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Core
{
    public enum SfxType
    {
        BowRelease,
        FireballCast,
        FireballExplode,
        SoulBoltCast,
        HeavySlash,
        QuickSlash,
        HitDamage,
        Slash,
        Clash,
        Dash,
        Jump,
        Ability,
        AbilityTemplar,
        AbilityRanger,
        AbilityNecromancer,
        AbilityPyromancer,
        AbilityBandit,
        Kill,
        Portal,
        CrateBreak,
        ShrinePickup,
        CountdownTick,
        RoundWin,
        BattleHorns
    }

    /// <summary>
    /// Clean 44.1 kHz voice-pooled procedural SFX synthesizer.
    /// Uses dedicated AudioSource voices (so pitch jitter never warps overlapping sounds),
    /// click-free envelopes, filtered air/wood/fire noise, and distinct medieval audio for each class ability.
    /// </summary>
    public class SoundFX : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const int VoicePoolSize = 10;

        public static SoundFX Instance { get; private set; }

        private readonly List<AudioSource> _voices = new List<AudioSource>();
        private int _nextVoiceIndex;
        private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>();
        private readonly Dictionary<SfxType, float> _lastPlayedTime = new Dictionary<SfxType, float>();

        private void Awake()
        {
            Instance = this;
            for (int i = 0; i < VoicePoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices.Add(src);
            }
            GenerateAllClips();
            LoadCombatBank();
        }

        [System.Serializable]
        private class Cues { public Cue[] cues = null; }
        [System.Serializable]
        private class Cue { public string name = ""; public int ms = 0, length = 0; }
        private readonly Dictionary<string, List<AudioClip>> _samples = new();
        private float _nextVoice;

        // Slice the original mono bank once. Pitch changes and overlapping
        // Play calls then stay inside their respective clips.
        private void LoadCombatBank()
        {
            var bank = Resources.Load<AudioClip>("Media/combat");
            var table = JsonUtility.FromJson<Cues>(Resources.Load<TextAsset>("Media/Clips").text);
            foreach (var cue in table.cues)
            {
                int start = Mathf.RoundToInt(cue.ms * .001f * bank.frequency);
                int frames = Mathf.Min(bank.samples - start, Mathf.RoundToInt(cue.length * .001f * bank.frequency));
                if (frames <= 0) continue;
                var samples = new float[frames * bank.channels];
                if (!bank.GetData(samples, start)) break;
                var clip = AudioClip.Create(cue.name, frames, bank.channels, bank.frequency, false);
                clip.SetData(samples, 0);
                if (!_samples.TryGetValue(cue.name, out var clips)) _samples.Add(cue.name, clips = new List<AudioClip>());
                clips.Add(clip);
            }
        }

        private AudioClip Pick(string key) => key != null && _samples.TryGetValue(key, out var clips)
            ? clips[Random.Range(0, clips.Count)] : null;

        public static void Voice(ClassId id, string action, float x)
        {
            if (!Net.OnlineFx.Voice(id, action, x)) return;
            if (Instance == null || (Time.unscaledTime < Instance._nextVoice && action != "Death" && action != "Victory")) return;
            string bank = id switch
            {
                ClassId.Ranger => "ranger",
                ClassId.Necromancer => "necro",
                ClassId.Witch or ClassId.Pyromancer => "pyro",
                ClassId.Bandit => "shadow",
                _ => "templar"
            };
            var clip = Instance.Pick(bank + action);
            if (clip == null) return;
            var source = Instance.AcquireVoice();
            source.pitch = id == ClassId.Warlord ? .84f : id == ClassId.Priest ? 1.12f : 1f;
            source.panStereo = Mathf.Clamp(1.5f * x / ArenaBuilder.Width, -.8f, .8f);
            source.volume = ConfigManager.Current.audio.masterVolume * .74f;
            source.clip = clip;
            source.Play();
            Instance._nextVoice = Time.unscaledTime + Mathf.Min(.95f, clip.length + .1f);
        }

        public static void Play(SfxType type, float volumeScale = 1f, float pitchJitter = 0.05f)
        {
            if (!Net.OnlineFx.Sound(type, volumeScale, pitchJitter)) return;
            if (Instance == null || Instance._voices.Count == 0) return;
            float master = ConfigManager.Current.audio != null ? ConfigManager.Current.audio.masterVolume : 0.65f;
            if (master <= 0.001f) return;

            // Gentle anti-spam guard so identical clips never stack on the same millisecond
            float now = Time.unscaledTime;
            if (Instance._lastPlayedTime.TryGetValue(type, out float prev) && (now - prev) < 0.035f)
                return;
            Instance._lastPlayedTime[type] = now;

            var clip = Instance.Pick(type switch
            {
                SfxType.HeavySlash or SfxType.QuickSlash => "blade",
                SfxType.Clash => "steel",
                SfxType.HitDamage => "hit",
                SfxType.Dash => "cloth",
                SfxType.BowRelease => "bow",
                SfxType.CrateBreak => "wood",
                SfxType.AbilityTemplar => "ward",
                SfxType.FireballExplode => "blast",
                SfxType.FireballCast => "fire",
                SfxType.Portal => "warp",
                _ => null
            });
            if (clip == null) Instance._clips.TryGetValue(type, out clip);
            if (clip != null)
            {
                AudioSource voice = Instance.AcquireVoice();
                voice.panStereo = 0f;
                voice.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
                voice.volume = Mathf.Clamp01(master * volumeScale);
                voice.clip = clip;
                voice.Play();
            }
        }

        private AudioSource AcquireVoice()
        {
            for (int i = 0; i < _voices.Count; i++)
            {
                int idx = (_nextVoiceIndex + i) % _voices.Count;
                if (!_voices[idx].isPlaying)
                {
                    _nextVoiceIndex = (idx + 1) % _voices.Count;
                    return _voices[idx];
                }
            }

            AudioSource fallback = _voices[_nextVoiceIndex];
            _nextVoiceIndex = (_nextVoiceIndex + 1) % _voices.Count;
            fallback.Stop();
            return fallback;
        }

        private void GenerateAllClips()
        {
            _clips[SfxType.BowRelease] = SynthBowRelease("BowRelease", 0.16f, 101);
            _clips[SfxType.FireballCast] = SynthAirWhoosh("FireballCast", 0.18f, 520f, 240f, 140f, 88f, 0.32f, 102);
            _clips[SfxType.FireballExplode] = SynthPyroNova("FireballExplode", 0.28f, 108);
            _clips[SfxType.SoulBoltCast] = SynthNecroBlink("SoulBoltCast", 0.20f, 109);
            _clips[SfxType.HeavySlash] = SynthHeavyCleave("HeavySlash", 0.20f, 110);
            _clips[SfxType.QuickSlash] = SynthSteelSlash("QuickSlash", 0.12f, 111);
            _clips[SfxType.HitDamage] = SynthSoftCatch("HitDamage", 0.13f, 112);

            _clips[SfxType.Slash] = SynthSteelSlash("Slash", 0.14f, 103);
            _clips[SfxType.Clash] = SynthSteelClash("Clash", 0.24f, 104);
            _clips[SfxType.Dash] = SynthAirWhoosh("Dash", 0.14f, 340f, 880f, 120f, 75f, 0.26f, 105);
            _clips[SfxType.Jump] = SynthAirWhoosh("Jump", 0.12f, 260f, 720f, 190f, 430f, 0.25f, 113);

            _clips[SfxType.Ability] = SynthHarpArpeggio("Ability", 0.30f, new[] { 392f, 493.88f, 587.33f }, 0.045f, 0.24f);
            _clips[SfxType.AbilityTemplar] = SynthTemplarWard("AbilityTemplar", 0.42f);
            _clips[SfxType.AbilityRanger] = SynthRangerVolley("AbilityRanger", 0.32f, 202);
            _clips[SfxType.AbilityNecromancer] = SynthNecroBlink("AbilityNecromancer", 0.34f, 203);
            _clips[SfxType.AbilityPyromancer] = SynthPyroNova("AbilityPyromancer", 0.44f, 204);
            _clips[SfxType.AbilityBandit] = SynthShadowMist("AbilityBandit", 0.32f, 205);

            _clips[SfxType.Kill] = SynthKillImpact("Kill", 0.36f, 106);
            _clips[SfxType.Portal] = SynthPortalWarp("Portal", 0.28f);
            _clips[SfxType.CrateBreak] = SynthWoodShatter("CrateBreak", 0.22f, 107);
            _clips[SfxType.ShrinePickup] = SynthHarpArpeggio("ShrinePickup", 0.48f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.055f, 0.26f);
            _clips[SfxType.CountdownTick] = SynthWoodTick("CountdownTick", 0.11f, 440f);
            _clips[SfxType.RoundWin] = SynthHarpArpeggio("RoundWin", 0.65f, new[] { 392f, 493.88f, 587.33f, 783.99f }, 0.075f, 0.28f);
            // Recorded French horns and trombone: three uneven blasts, a lone horn climbing over a held D, then a full close on D.
            _clips[SfxType.BattleHorns] = Resources.Load<AudioClip>("Media/horns");
        }

        private static AudioClip SynthBowRelease(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.28f * (white - lp);

                // Taut bowstring twang + whistling arrow air zip
                float strFreq = Mathf.Lerp(290f, 175f, t);
                phase += (2f * Mathf.PI * strFreq) / SampleRate;
                float twang = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2.02f) * 0.22f) * Mathf.Exp(-time * 22f);
                float zip = lp * Mathf.Sin(t * Mathf.PI) * 0.65f;

                data[i] = (twang + zip) * SmoothEnvelope(t, 0.03f, 1.5f) * 0.34f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthRangerVolley(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.30f * (white - lp);

                float sum = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float lt = time - k * 0.045f;
                    if (lt < 0f) continue;
                    float f = 260f + k * 55f;
                    sum += Mathf.Sin(2f * Mathf.PI * f * lt) * Mathf.Exp(-lt * 24f) * 0.45f;
                }
                float air = lp * Mathf.Sin(t * Mathf.PI) * 0.85f;
                data[i] = (sum + air) * SmoothEnvelope(t, 0.04f, 1.4f) * 0.34f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthHeavyCleave(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = Mathf.Lerp(1400f, 340f, t);
                float alpha = Mathf.Clamp(cut / (cut + SampleRate / (2f * Mathf.PI)), 0.02f, 0.8f);
                lp += alpha * (white - lp);

                float f = Mathf.Lerp(180f, 74f, t);
                phase += (2f * Mathf.PI * f) / SampleRate;
                float weight = Mathf.Sin(phase) * 0.50f;
                float glint = Mathf.Sin(2f * Mathf.PI * 1180f * time) * Mathf.Exp(-time * 26f) * 0.16f;

                data[i] = (lp * 1.45f + weight + glint) * SmoothEnvelope(t, 0.06f, 1.6f) * 0.36f;
            }
            return MakeClip(name, data);
        }

        private static float SmoothEnvelope(float t, float attackFrac = 0.08f, float releasePower = 2.0f)
        {
            float attack = attackFrac > 0.0001f ? Mathf.Clamp01(t / attackFrac) : 1f;
            float release = Mathf.Pow(Mathf.Clamp01(1f - t), releasePower);
            float endFade = t > 0.94f ? Mathf.Clamp01((1f - t) / 0.06f) : 1f;
            return attack * release * endFade;
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            // Soft-limit to keep everything warm and prevent digital clipping
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (float)System.Math.Tanh(data[i] * 1.15f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Band-pass filtered air whoosh paired with a subtle warm body tone (no harsh static or laser beep).
        /// </summary>
        private static AudioClip SynthAirWhoosh(string name, float duration, float noiseStartHz, float noiseEndHz, float toneStartHz, float toneEndHz, float amp, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float hp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                float cutoff = Mathf.Lerp(noiseStartHz, noiseEndHz, t);
                float alphaLp = Mathf.Clamp(cutoff / (cutoff + SampleRate / (2f * Mathf.PI)), 0.01f, 0.85f);
                lp += alphaLp * (white - lp);

                float hpCut = cutoff * 0.35f;
                float alphaHp = Mathf.Clamp(hpCut / (hpCut + SampleRate / (2f * Mathf.PI)), 0.005f, 0.5f);
                hp += alphaHp * (lp - hp);
                float bandNoise = lp - hp;

                float toneFreq = Mathf.Lerp(toneStartHz, toneEndHz, t);
                phase += (2f * Mathf.PI * toneFreq) / SampleRate;
                float warmBody = Mathf.Sin(phase) * 0.25f;

                float env = Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI) * SmoothEnvelope(t, 0.12f, 1.3f);
                data[i] = (bandNoise * 1.6f + warmBody) * env * amp;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthSoftCatch(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float freq = Mathf.Lerp(210f, 105f, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float thump = Mathf.Sin(phase) * 0.75f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.12f * (white - lp);
                float tap = lp * Mathf.Pow(1f - t, 5f) * 0.5f;

                data[i] = (thump + tap) * SmoothEnvelope(t, 0.06f, 2.2f) * 0.30f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthSteelSlash(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                float cutoff = Mathf.Lerp(2400f, 620f, t);
                float aLp = Mathf.Clamp(cutoff / (cutoff + SampleRate / (2f * Mathf.PI)), 0.02f, 0.9f);
                lp += aLp * (white - lp);
                hp += (aLp * 0.4f) * (lp - hp);
                float sliceAir = (lp - hp) * 1.45f;

                // Subtle brief steel sheen
                float sheen = (Mathf.Sin(2f * Mathf.PI * 1680f * time) * 0.14f + Mathf.Sin(2f * Mathf.PI * 2510f * time) * 0.08f)
                            * Mathf.Pow(1f - t, 3.2f);

                data[i] = (sliceAir + sheen) * SmoothEnvelope(t, 0.08f, 1.8f) * 0.32f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthSteelClash(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.32f * (white - lp);
                float strikeClick = lp * Mathf.Exp(-time * 85f) * 0.85f;

                // Damped steel partials (warm mid-bell frequencies, decaying faster at high partials)
                float p1 = Mathf.Sin(2f * Mathf.PI * 660f * time) * Mathf.Exp(-time * 13f) * 0.42f;
                float p2 = Mathf.Sin(2f * Mathf.PI * 1045f * time) * Mathf.Exp(-time * 18f) * 0.28f;
                float p3 = Mathf.Sin(2f * Mathf.PI * 1580f * time) * Mathf.Exp(-time * 26f) * 0.16f;

                float env = SmoothEnvelope(t, 0.015f, 1.0f);
                data[i] = (strikeClick + p1 + p2 + p3) * env * 0.36f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthTemplarWard(string name, float duration)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            float[] freqs = { 329.63f, 493.88f, 659.25f, 987.77f }; // E major fifths golden bell

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    float decay = Mathf.Exp(-time * (4.5f + k * 2.2f));
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[k] * time) * decay * (0.45f / (k + 1));
                }
                data[i] = sum * SmoothEnvelope(t, 0.04f, 1.1f) * 0.42f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthDruidSnare(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.16f * (white - lp);

                // Rustling leaves + rhythmic vine snaps
                float snapPulse = Mathf.Abs(Mathf.Sin(time * 38f));
                float rustle = lp * (0.55f + snapPulse * 0.7f);

                // Warm earthy wooden tone rising slightly
                float f = Mathf.Lerp(160f, 260f, t);
                phase += (2f * Mathf.PI * f) / SampleRate;
                float wood = Mathf.Sin(phase) * 0.35f * Mathf.Exp(-time * 7f);

                data[i] = (rustle + wood) * SmoothEnvelope(t, 0.08f, 1.5f) * 0.34f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthNecroBlink(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phaseA = 0f;
            float phaseB = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.10f * (white - lp);

                // Eerie hollow spectral glide
                float fA = Mathf.Lerp(260f, 520f, t * t);
                float fB = Mathf.Lerp(311.13f, 622.25f, t * t); // minor third
                phaseA += (2f * Mathf.PI * fA) / SampleRate;
                phaseB += (2f * Mathf.PI * fB) / SampleRate;

                float wraith = (Mathf.Sin(phaseA) * 0.45f + Mathf.Sin(phaseB) * 0.35f) * Mathf.Sin(t * Mathf.PI);
                float breath = lp * 0.9f * Mathf.Sin(t * Mathf.PI);
                data[i] = (wraith + breath) * SmoothEnvelope(t, 0.10f, 1.3f) * 0.30f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthPyroNova(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float subPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Warm rolling fire roar (low-passed noise sweeping down)
                float cut = Mathf.Lerp(1100f, 240f, t);
                float alpha = Mathf.Clamp(cut / (cut + SampleRate / (2f * Mathf.PI)), 0.01f, 0.7f);
                lp += alpha * (white - lp);

                // Low ignition boom
                float subFreq = Mathf.Lerp(135f, 48f, Mathf.Sqrt(t));
                subPhase += (2f * Mathf.PI * subFreq) / SampleRate;
                float boom = Mathf.Sin(subPhase) * Mathf.Exp(-time * 9f) * 0.65f;

                // Subtle crackling sparks
                float crackle = (rng.NextDouble() > 0.992) ? (float)(rng.NextDouble() * 0.7) : 0f;

                data[i] = (lp * 1.4f + boom + crackle) * SmoothEnvelope(t, 0.05f, 1.6f) * 0.36f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthShadowMist(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                float cut = Mathf.Lerp(1500f, 520f, t);
                float aLp = Mathf.Clamp(cut / (cut + SampleRate / (2f * Mathf.PI)), 0.01f, 0.75f);
                lp += aLp * (white - lp);
                hp += (aLp * 0.45f) * (lp - hp);
                float mist = (lp - hp) * 1.5f;

                float shimmer = Mathf.Sin(2f * Mathf.PI * 880f * time) * Mathf.Exp(-time * 10f) * 0.12f;
                data[i] = (mist + shimmer) * SmoothEnvelope(t, 0.14f, 1.5f) * 0.28f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthKillImpact(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float freq = Mathf.Lerp(150f, 44f, Mathf.Pow(t, 0.65f));
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float punch = Mathf.Sin(phase) * Mathf.Exp(-time * 8f) * 0.75f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.18f * (white - lp);
                float burst = lp * Mathf.Exp(-time * 20f) * 0.5f;

                float chime = Mathf.Sin(2f * Mathf.PI * 587.33f * time) * Mathf.Exp(-time * 12f) * 0.16f;
                data[i] = (punch + burst + chime) * SmoothEnvelope(t, 0.02f, 1.3f) * 0.44f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthPortalWarp(string name, float duration)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            float p1 = 0f, p2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float f1 = Mathf.Lerp(320f, 640f, t);
                float f2 = Mathf.Lerp(480f, 960f, t);
                p1 += (2f * Mathf.PI * f1) / SampleRate;
                p2 += (2f * Mathf.PI * f2) / SampleRate;
                float s = Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.35f;
                data[i] = s * Mathf.Sin(t * Mathf.PI) * SmoothEnvelope(t, 0.12f, 1.2f) * 0.24f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthWoodShatter(string name, float duration, int seed)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float lp = 0f;
            float phase = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.22f * (white - lp);

                // Hollow wood knock + 3 quick snaps
                float f = Mathf.Lerp(175f, 82f, t);
                phase += (2f * Mathf.PI * f) / SampleRate;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-time * 18f) * 0.55f;

                float snap1 = Mathf.Exp(-Mathf.Abs(time - 0.01f) * 140f);
                float snap2 = Mathf.Exp(-Mathf.Abs(time - 0.045f) * 120f) * 0.7f;
                float snap3 = Mathf.Exp(-Mathf.Abs(time - 0.085f) * 110f) * 0.45f;
                float cracks = lp * (snap1 + snap2 + snap3) * 1.15f;

                data[i] = (thud + cracks) * SmoothEnvelope(t, 0.02f, 1.5f) * 0.36f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthWoodTick(string name, float duration, float freq)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float s = Mathf.Sin(2f * Mathf.PI * freq * time) * 0.7f
                        + Mathf.Sin(2f * Mathf.PI * (freq * 2f) * time) * 0.22f * Mathf.Exp(-time * 28f);
                data[i] = s * SmoothEnvelope(t, 0.04f, 2.6f) * 0.22f;
            }
            return MakeClip(name, data);
        }

        private static AudioClip SynthHarpArpeggio(string name, float duration, float[] freqs, float staggerSeconds, float amp)
        {
            int len = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float time = i / (float)SampleRate;
                float sum = 0f;

                for (int k = 0; k < freqs.Length; k++)
                {
                    float localT = time - k * staggerSeconds;
                    if (localT < 0f) continue;

                    float noteAttack = Mathf.Clamp01(localT / 0.008f);
                    float noteDecay = Mathf.Exp(-localT * 6.5f);
                    float fund = Mathf.Sin(2f * Mathf.PI * freqs[k] * localT);
                    float harmonic = Mathf.Sin(2f * Mathf.PI * freqs[k] * 2f * localT) * 0.25f * Mathf.Exp(-localT * 12f);
                    sum += (fund + harmonic) * noteAttack * noteDecay;
                }

                float endFade = t > 0.90f ? Mathf.Clamp01((1f - t) / 0.10f) : 1f;
                data[i] = (sum / Mathf.Sqrt(freqs.Length)) * endFade * amp;
            }
            return MakeClip(name, data);
        }
    }
}
