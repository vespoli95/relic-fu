using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Core
{
    internal enum MenuCue { Move, Confirm, Back }

    public enum SfxType
    {
        BowRelease,
        FireballCast,
        FireballExplode,
        SoulBoltCast,
        HeavySlash,
        QuickSlash,
        HitDamage,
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
        WarDrum,
        Drawbridge,
        Footstep,
        BridgeStep,
        RoundWin,
        BattleHorns,
        RelicAppears,
        RelicArm,
        RelicPhial,
        RelicThorn,
        RelicSkull,
        RelicFoot,
        RelicAngel,
        TrapClick,
        TrapSpikes
    }

    /// <summary>
    /// Voice-pooled sound effects: recorded takes from one bank, and 44.1 kHz synthesized sounds for the rest.
    /// Uses dedicated AudioSource voices (so pitch jitter never warps overlapping sounds),
    /// click-free envelopes, and distinct medieval audio for each class ability.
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
        private AudioClip[] _menuClips;
        private float _nextMove;
        private int _lastMenuFrame = -1;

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
            _menuClips = new[]
            {
                Resources.Load<AudioClip>("Media/menu-move"),
                Resources.Load<AudioClip>("Media/menu-confirm"),
                Resources.Load<AudioClip>("Media/menu-back")
            };
        }

        // Local feedback only. It must never go through OnlineFx or use gameplay RNG.
        internal static void Menu(MenuCue cue, bool pressed = false)
        {
            var fx = Instance;
            if (fx == null || Loudness <= .001f || fx._lastMenuFrame == Time.frameCount) return;
            // Throttle sweeps, held keys and drags. A new press can follow a move immediately.
            if (cue == MenuCue.Move && !pressed && Time.unscaledTime < fx._nextMove) return;
            fx._lastMenuFrame = Time.frameCount;
            fx._nextMove = Time.unscaledTime + .105f;
            var voice = fx.AcquireVoice();
            voice.panStereo = 0f;
            voice.pitch = 1f;
            voice.volume = Loudness;
            voice.clip = fx._menuClips[(int)cue];
            voice.Play();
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

        private static float Loudness => PersonalSettings.Current.masterVolume * PersonalSettings.Current.effectsVolume;

        /// <summary>One blade, so people can hear how loud effects are. Online guests don't get it.</summary>
        public static void Sample()
        {
            var clip = Instance != null ? Instance.Pick("blade") : null;
            if (clip == null) return;
            var voice = Instance.AcquireVoice();
            voice.panStereo = 0f;
            voice.pitch = 1f;
            voice.volume = Loudness;
            voice.clip = clip;
            voice.Play();
        }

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
            source.volume = Loudness * .74f;
            source.clip = clip;
            source.Play();
            Instance._nextVoice = Time.unscaledTime + Mathf.Min(.95f, clip.length + .1f);
        }

        public static void Play(SfxType type, float volumeScale = 1f, float pitchJitter = 0.05f)
        {
            if (!Net.OnlineFx.Sound(type, volumeScale, pitchJitter)) return;
            if (Instance == null || Instance._voices.Count == 0) return;
            float master = Loudness;
            if (master <= 0.001f) return;

            // Gentle anti-spam guard so identical clips never stack on the same millisecond
            float now = Time.unscaledTime;
            if (Instance._lastPlayedTime.TryGetValue(type, out float prev) && (now - prev) < 0.035f)
                return;
            Instance._lastPlayedTime[type] = now;

            var clip = Instance.ClipFor(type);
            if (clip != null)
            {
                AudioSource voice = Instance.AcquireVoice();
                voice.panStereo = 0f;
                // The recorded steps are heavy boots. Quicker and higher, they patter.
                voice.pitch = (type == SfxType.Footstep ? 1.45f : 1f) + Random.Range(-pitchJitter, pitchJitter);
                voice.volume = Mathf.Clamp01(master * volumeScale);
                voice.clip = clip;
                voice.Play();
            }
        }

        /// <summary>One of the recorded takes, or a generated sound where there is no recording.</summary>
        internal AudioClip ClipFor(SfxType type)
        {
            var clip = Pick(type switch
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
                SfxType.Footstep => "step",
                _ => null
            });
            if (clip == null) _clips.TryGetValue(type, out clip);
            return clip;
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
            _clips[SfxType.SoulBoltCast] = SynthNecroBlink("SoulBoltCast", 0.20f, 109);
            _clips[SfxType.Jump] = SynthAirWhoosh("Jump", 0.12f, 260f, 720f, 190f, 430f, 0.25f, 113);

            _clips[SfxType.Ability] = SynthHarpArpeggio("Ability", 0.30f, new[] { 392f, 493.88f, 587.33f }, 0.045f, 0.24f);
            _clips[SfxType.AbilityRanger] = SynthRangerVolley("AbilityRanger", 0.32f, 202);
            _clips[SfxType.AbilityNecromancer] = SynthNecroBlink("AbilityNecromancer", 0.34f, 203);
            _clips[SfxType.AbilityPyromancer] = SynthPyroNova("AbilityPyromancer", 0.44f, 204);
            _clips[SfxType.AbilityBandit] = SynthShadowMist("AbilityBandit", 0.32f, 205);

            _clips[SfxType.Kill] = SynthKillImpact("Kill", 0.36f, 106);
            _clips[SfxType.ShrinePickup] = SynthHarpArpeggio("ShrinePickup", 0.48f, new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.055f, 0.26f);
            _clips[SfxType.WarDrum] = SynthWarDrum("WarDrum", 0.62f, 301);
            _clips[SfxType.Drawbridge] = SynthDrawbridge("Drawbridge", 302);
            _clips[SfxType.BridgeStep] = SynthWoodStep("BridgeStep", 0.09f, 303);
            _clips[SfxType.RoundWin] = SynthHarpArpeggio("RoundWin", 0.65f, new[] { 392f, 493.88f, 587.33f, 783.99f }, 0.075f, 0.28f);
            // Each strike is a list of partials: frequency, loudness, and how fast it fades.
            _clips[SfxType.RelicAppears] = SynthStruck("RelicAppears", 2.6f, .30f, 0f, ChurchBell(293.66f), 401);
            _clips[SfxType.RelicArm] = SynthStruck("RelicArm", .5f, .5f, .5f, new[] { (92f, 1f, 9f), (187f, .5f, 14f), (1244f, .22f, 11f), (1967f, .15f, 15f), (3120f, .08f, 20f) }, 402);
            _clips[SfxType.RelicPhial] = SynthHarpArpeggio("RelicPhial", .42f, new[] { 1174.66f, 1479.98f, 1760f }, .05f, .2f);
            _clips[SfxType.RelicThorn] = SynthStruck("RelicThorn", .22f, .4f, .9f, new[] { (2210f, .6f, 38f), (3480f, .4f, 46f), (1130f, .4f, 30f) }, 403);
            _clips[SfxType.RelicSkull] = SynthChoir("RelicSkull", 1.5f, new[] { 293.66f, 369.99f, 440f, 587.33f }, .3f);
            _clips[SfxType.RelicFoot] = SynthStruck("RelicFoot", .36f, .6f, .8f, new[] { (70f, 1f, 12f), (128f, .6f, 18f), (880f, .16f, 24f) }, 404);
            _clips[SfxType.RelicAngel] = SynthHarpArpeggio("RelicAngel", .6f, new[] { 1760f, 1318.51f, 1108.73f, 880f }, .04f, .22f);
            _clips[SfxType.TrapClick] = SynthStruck("TrapClick", .2f, .5f, .8f, new[] { (410f, .7f, 34f), (1180f, .5f, 45f), (2650f, .3f, 60f) }, 405);
            _clips[SfxType.TrapSpikes] = SynthSpikes("TrapSpikes", .55f, 406);
            // Recorded French horns and trombone: three uneven blasts, a lone horn climbing over a held D, then a full close on D.
            _clips[SfxType.BattleHorns] = Resources.Load<AudioClip>("Media/horns");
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

        // A big skin drum: a low note that sags after the blow, with the slap of the stick on top.
        private static AudioClip SynthWarDrum(string name, float duration, int seed)
        {
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float turn = 0f, slap = 0f;
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate;
                turn += (62f + 78f * Mathf.Exp(-time * 26f)) / SampleRate;
                slap += 0.22f * ((float)(rng.NextDouble() * 2.0 - 1.0) - slap);
                float skin = Mathf.Sin(2f * Mathf.PI * turn) * Mathf.Exp(-time * 7.5f)
                           + Mathf.Sin(2f * Mathf.PI * turn * 1.59f) * 0.34f * Mathf.Exp(-time * 15f);
                data[i] = (skin * 0.82f + slap * 1.5f * Mathf.Exp(-time * 60f)) * SmoothEnvelope(i / (float)len, 0.004f, 0.6f);
            }
            return MakeClip(name, data);
        }

        // A toe on a hollow plank.
        private static AudioClip SynthWoodStep(string name, float duration, int seed)
        {
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float tap = 0f;
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate;
                tap += 0.35f * ((float)(rng.NextDouble() * 2.0 - 1.0) - tap);
                float wood = Mathf.Sin(2f * Mathf.PI * 330f * time) * Mathf.Exp(-time * 60f)
                           + Mathf.Sin(2f * Mathf.PI * 745f * time) * 0.45f * Mathf.Exp(-time * 95f);
                data[i] = (wood * 0.6f + tap * 0.5f * Mathf.Exp(-time * 220f)) * SmoothEnvelope(i / (float)len, 0.02f, 0.8f);
            }
            return MakeClip(name, data);
        }

        // Links of chain run over a ring for as long as the bridge moves, and then its planks land.
        private static AudioClip SynthDrawbridge(string name, int seed)
        {
            const float lands = 0.8f;
            int len = Mathf.RoundToInt(SampleRate * 1.35f);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            for (float at = 0.02f; at < lands - 0.05f; at += Mathf.Lerp(0.085f, 0.04f, at / lands))
            {
                float pitch = 1500f + (float)rng.NextDouble() * 1300f, loud = 0.10f + (float)rng.NextDouble() * 0.09f;
                int first = Mathf.RoundToInt(at * SampleRate);
                for (int i = first; i < len && i < first + 3500; i++)
                {
                    float time = (i - first) / (float)SampleRate;
                    data[i] += loud * Mathf.Min(1f, time * 1500f) * (Mathf.Sin(2f * Mathf.PI * pitch * time) * Mathf.Exp(-time * 70f)
                        + Mathf.Sin(2f * Mathf.PI * pitch * 1.47f * time) * 0.6f * Mathf.Exp(-time * 110f));
                }
            }
            float grit = 0f;
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate;
                grit += 0.05f * ((float)(rng.NextDouble() * 2.0 - 1.0) - grit);
                // The hinge groans, louder as it goes.
                if (time < lands) data[i] += grit * 0.9f * time / lands;
                float after = time - lands;
                if (after < 0f) continue;
                data[i] += Mathf.Min(1f, after * 900f) * (Mathf.Sin(2f * Mathf.PI * (74f + 46f * Mathf.Exp(-after * 30f)) * after) * 0.85f * Mathf.Exp(-after * 11f)
                    + Mathf.Sin(2f * Mathf.PI * 212f * after) * 0.3f * Mathf.Exp(-after * 26f) + grit * 3.2f * Mathf.Exp(-after * 22f));
            }
            for (int i = 0; i < 400; i++) data[len - 1 - i] *= i / 400f;
            return MakeClip(name, data);
        }

        // The partials of a cast bell: a hum an octave down, the strike note, a minor third, a fifth, the octave and more on top.
        private static (float hz, float loud, float fade)[] ChurchBell(float note) => new[]
        {
            (note * .5f, .55f, 1.1f), (note, 1f, 1.7f), (note * 1.19f, .7f, 2.1f), (note * 1.5f, .35f, 2.9f), (note * 2f, .6f, 2.6f),
            (note * 2.51f, .22f, 4.5f), (note * 3.01f, .2f, 5.5f), (note * 4.1f, .12f, 8f), (note * 5.4f, .06f, 11f)
        };

        // Something struck once: the partials ring on, over the short noise of the blow.
        private static AudioClip SynthStruck(string name, float duration, float amp, float knock, (float hz, float loud, float fade)[] partials, int seed)
        {
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float blow = 0f;
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate, sum = 0f;
                foreach (var (hz, loud, fade) in partials) sum += Mathf.Sin(2f * Mathf.PI * hz * time) * loud * Mathf.Exp(-time * fade);
                blow += .3f * ((float)(rng.NextDouble() * 2.0 - 1.0) - blow);
                sum = sum * Mathf.Clamp01(time / .003f) + blow * knock * 2f * Mathf.Exp(-time * 55f);
                data[i] = sum * amp * Mathf.Clamp01((duration - time) / (duration * .15f));
            }
            return MakeClip(name, data);
        }

        // Blades scrape up through the grate, stop with a clank, and ring on.
        private static AudioClip SynthSpikes(string name, float duration, int seed)
        {
            const float stops = .07f;
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];
            var rng = new System.Random(seed);
            float low = 0f, lower = 0f;
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate, after = time - stops;
                // The scrape is a band of noise that climbs with the blades.
                float cut = Mathf.Lerp(.25f, .7f, time / stops);
                low += cut * ((float)(rng.NextDouble() * 2.0 - 1.0) - low);
                lower += cut * .4f * (low - lower);
                data[i] = (low - lower) * .8f * (after < 0f ? time / stops : Mathf.Exp(-after * 45f));
                if (after < 0f) continue;
                data[i] += Mathf.Min(1f, after * 1500f) * (Mathf.Sin(2f * Mathf.PI * 118f * after) * .6f * Mathf.Exp(-after * 24f)
                    + Mathf.Sin(2f * Mathf.PI * 1460f * after) * .2f * Mathf.Exp(-after * 16f)
                    + Mathf.Sin(2f * Mathf.PI * 2290f * after) * .16f * Mathf.Exp(-after * 12f)
                    + Mathf.Sin(2f * Mathf.PI * 3730f * after) * .1f * Mathf.Exp(-after * 15f));
                data[i] *= Mathf.Clamp01((duration - time) / .1f);
            }
            return MakeClip(name, data);
        }

        // Voices on "ah": each note is a few slightly different singers, and only the overtones of the vowel come through.
        private static AudioClip SynthChoir(string name, float duration, float[] notes, float amp)
        {
            int len = Mathf.RoundToInt(SampleRate * duration);
            float[] data = new float[len];
            for (int n = 0; n < notes.Length; n++)
            for (int singer = 0; singer < 3; singer++)
            {
                float hz = notes[n] * (1f + (singer - 1) * .004f), wobble = 4.7f + singer * .6f + n * .3f;
                for (int overtone = 1; overtone <= 8 && hz * overtone < 3400f; overtone++)
                {
                    float f = hz * overtone;
                    float vowel = Mathf.Exp(-Mathf.Pow((f - 750f) / 380f, 2f)) + .55f * Mathf.Exp(-Mathf.Pow((f - 1250f) / 260f, 2f)) + .12f * Mathf.Exp(-Mathf.Pow((f - 2700f) / 450f, 2f)) + .08f;
                    float phase = n * 1.7f + singer * 2.3f + overtone;
                    for (int i = 0; i < len; i++)
                    {
                        float time = i / (float)SampleRate;
                        data[i] += vowel * Mathf.Sin(2f * Mathf.PI * f * time + phase + overtone * .05f * Mathf.Sin(2f * Mathf.PI * wobble * time));
                    }
                }
            }
            for (int i = 0; i < len; i++)
            {
                float time = i / (float)SampleRate;
                data[i] *= amp * .18f * Mathf.Clamp01(time / .06f) * Mathf.Exp(-time * 1.1f) * Mathf.Clamp01((duration - time) / .4f);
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
