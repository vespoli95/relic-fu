using System;
using System.Threading.Tasks;
using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Core
{
    /// <summary>
    /// Procedural 44.1 kHz acoustic medieval soundtrack engine using Karplus-Strong physical string modeling
    /// and Schroeder stone-hall reverberation across two seamlessly looping themes:
    /// 1. Menu / Lobby Theme ("Harp of the Golden Keep" in 6/8 D Dorian: Celtic harp, wooden flute, bowed cello, lute, bodhran, timbrel).
    /// 2. Battle Theme ("Knights of the Sunstone" in 4/4 D Minor: Celtic harp cascades, lute, medieval fiddle, hunting horns, cello, nakers, tabor, chapel bell).
    /// The title theme ("The Gate Opens", also D Dorian) is a finished file. The others are composed on other threads while it plays.
    /// Smoothly crossfades between themes as matches begin and end.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const int SampleRate = 44100;

        public static MusicPlayer Instance { get; private set; }
        /// <summary>For tests: starts without composing the lobby and battle themes, which takes seconds.</summary>
        internal static bool Quiet;

        private AudioSource _titleSource;
        private AudioSource _lobbySource;
        private AudioSource _battleSource;
        private AudioClip _titleClip;
        private Task<float[]> _lobbyMix, _battleMix; // Null once the source has its clip.

        private float _titleBlend = 1f; // 1 = title theme, 0 = the themes below
        private float _battleBlend; // 0 = lobby theme, 1 = battle theme
        private bool _wasInBattle;

        private struct NoteEvent
        {
            public float Beat;
            public float DurationBeats;
            public int Midi;
            public float Velocity;
            public int GraceMidi;

            public NoteEvent(float beat, float dur, int midi, float vel = 1f, int graceMidi = -1)
            {
                Beat = beat;
                DurationBeats = dur;
                Midi = midi;
                Velocity = vel;
                GraceMidi = graceMidi;
            }
        }

        private void Awake()
        {
            Instance = this;

            _titleSource = gameObject.AddComponent<AudioSource>();
            _titleSource.loop = true;
            _titleSource.playOnAwake = false;
            _titleSource.spatialBlend = 0f;
            _titleSource.volume = 0f;

            _lobbySource = gameObject.AddComponent<AudioSource>();
            _lobbySource.loop = true;
            _lobbySource.playOnAwake = false;
            _lobbySource.spatialBlend = 0f;
            _lobbySource.volume = 0f;

            _battleSource = gameObject.AddComponent<AudioSource>();
            _battleSource.loop = true;
            _battleSource.playOnAwake = false;
            _battleSource.spatialBlend = 0f;
            _battleSource.volume = 0f;

            _titleClip = Resources.Load<AudioClip>("Media/title");
            if (!Quiet)
            {
                _lobbyMix = Task.Run(ComposeMedievalTavernLobbyTheme);
                _battleMix = Task.Run(ComposeMedievalSiegeBattleTheme);
            }

            _titleSource.clip = _titleClip;

            _titleSource.Play();
            _battleBlend = 0f;
            _wasInBattle = false;
        }

        private void Update()
        {
            bool inBattle = MatchManager.Instance != null &&
                (MatchManager.Instance.State == MatchState.Countdown ||
                 MatchManager.Instance.State == MatchState.Playing ||
                 MatchManager.Instance.State == MatchState.RoundOver);
            bool onTitle = MatchManager.Instance == null || MatchManager.Instance.State == MatchState.Title;
            TakeTheme(ref _lobbyMix, _lobbySource, "RelicRumble_LobbyTheme_MedievalHarp", !onTitle);
            TakeTheme(ref _battleMix, _battleSource, "RelicRumble_BattleTheme_MedievalTourney", inBattle);

            if (inBattle && !_wasInBattle)
            {
                _battleSource.time = 0f;
                if (!_battleSource.isPlaying) _battleSource.Play();
            }
            else if (!inBattle && _wasInBattle)
            {
                if (!_lobbySource.isPlaying) _lobbySource.Play();
            }
            _wasInBattle = inBattle;

            if (_titleBlend > 0f && MatchManager.Instance != null && MatchManager.Instance.State != MatchState.Title)
            {
                if (!inBattle && !_lobbySource.isPlaying) _lobbySource.Play();
                _titleBlend = Mathf.MoveTowards(_titleBlend, 0f, Time.unscaledDeltaTime / ConfigManager.Current.title.fadeSeconds);
            }

            float targetBlend = inBattle ? 1f : 0f;
            _battleBlend = Mathf.MoveTowards(_battleBlend, targetBlend, Time.unscaledDeltaTime * 1.15f);

            float baseGain = Mathf.Clamp01(PersonalSettings.Current.masterVolume * PersonalSettings.Current.musicVolume);

            // Quieter while paused, but not on the Settings screen, where people set the volume by ear.
            if (Time.timeScale <= 0.001f && !(MatchManager.Instance != null && MatchManager.Instance.IsTuningMenuOpen)) baseGain *= 0.55f;

            float titleGain = Mathf.Sin(_titleBlend * Mathf.PI * 0.5f) * baseGain;
            baseGain *= Mathf.Cos(_titleBlend * Mathf.PI * 0.5f);
            float lobbyGain = Mathf.Cos(_battleBlend * Mathf.PI * 0.5f) * baseGain;
            float battleGain = Mathf.Sin(_battleBlend * Mathf.PI * 0.5f) * baseGain;

            _titleSource.volume = titleGain;
            _lobbySource.volume = lobbyGain;
            _battleSource.volume = battleGain;

            if (_battleBlend <= 0.001f && _battleSource.isPlaying) _battleSource.Pause();
            if (_battleBlend >= 0.999f && _lobbySource.isPlaying) _lobbySource.Pause();
            if (_titleBlend <= 0f && _titleClip != null)
            {
                // The title never returns, so release its theme.
                _titleSource.Stop();
                _titleSource.clip = null;
                Resources.UnloadAsset(_titleClip);
                _titleClip = null;
            }
        }

        /// <summary>Makes a clip of a theme that is finished, or waits for it if it has to play now.</summary>
        private static void TakeTheme(ref Task<float[]> mix, AudioSource source, string name, bool now)
        {
            if (mix == null || (!now && !mix.IsCompleted)) return;
            var samples = mix.Result;
            mix = null;
            source.clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            source.clip.SetData(samples, 0);
        }

        private static float MidiToFreq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        private static void AddSample(float[] mix, int rawIdx, float val)
        {
            int len = mix.Length;
            int idx = ((rawIdx % len) + len) % len;
            mix[idx] += val;
        }

        // =========================================================================
        // TRACK 1: MENU / LOBBY THEME ("Harp of the Golden Keep")
        // Key: D Dorian | Meter: 6/8 Flowing Medieval Ballad (186 8ths/min) | 16 Bars (96 steps)
        // =========================================================================
        internal static float[] ComposeMedievalTavernLobbyTheme()
        {
            const float stepsPerMin = 186f;
            const int totalSteps = 96;
            float secPerStep = 60f / stepsPerMin;
            int totalSamples = Mathf.RoundToInt(totalSteps * secPerStep * SampleRate);
            float[] mix = new float[totalSamples];
            var rng = new System.Random(1404);

            // [lowRoot, lowFifth, midRoot, midThird, highFifth, highOct]
            int[][] chords =
            {
                new[] { 50, 57, 62, 65, 69, 74 }, // 0: Dm
                new[] { 48, 55, 60, 64, 67, 72 }, // 1: C
                new[] { 50, 57, 62, 65, 69, 74 }, // 2: Dm
                new[] { 45, 52, 57, 60, 64, 69 }, // 3: Am
                new[] { 41, 48, 53, 57, 60, 65 }, // 4: F
                new[] { 43, 50, 55, 59, 62, 67 }, // 5: G (Dorian IV)
                new[] { 48, 55, 60, 64, 67, 72 }, // 6: C
                new[] { 45, 52, 57, 60, 64, 69 }, // 7: Am

                new[] { 41, 48, 53, 57, 60, 65 }, // 8: F
                new[] { 48, 55, 60, 64, 67, 72 }, // 9: C
                new[] { 43, 50, 55, 59, 62, 67 }, // 10: G (Dorian IV)
                new[] { 50, 57, 62, 65, 69, 74 }, // 11: Dm
                new[] { 41, 48, 53, 57, 60, 65 }, // 12: F
                new[] { 43, 50, 55, 59, 62, 67 }, // 13: G
                new[] { 48, 55, 60, 64, 67, 72 }, // 14: C (modal bVII)
                new[] { 50, 57, 62, 65, 69, 74 }, // 15: Dm
            };

            float[] harpVels = { 0.22f, 0.16f, 0.19f, 0.21f, 0.17f, 0.15f };

            for (int bar = 0; bar < 16; bar++)
            {
                float barStep = bar * 6f;
                int[] ch = chords[bar];

                // 1. Celtic / Medieval Harp (Star Voice): rolled chord anchor + sweeping 6/8 arpeggio
                RenderHarpRoll(mix, barStep + 0.0f, 5.5f, ch[0], ch[1], ch[2], 0.14f, secPerStep, rng);
                for (int s = 0; s < 6; s++)
                {
                    RenderCelticHarp(mix, barStep + s, 4.5f, ch[s], harpVels[s], secPerStep, rng);
                }

                if (bar == 1 || bar == 3 || bar == 6 || bar == 7)
                {
                    RenderCelticHarp(mix, barStep + 4.0f, 3.8f, ch[4] + 12, 0.13f, secPerStep, rng);
                    RenderCelticHarp(mix, barStep + 5.0f, 3.5f, ch[5] + 12, 0.11f, secPerStep, rng);
                }

                // 2. Warm bowed cello / vielle bass accompaniment
                RenderBowedVielle(mix, barStep + 0.0f, 3.0f, ch[0] - 12, 0.14f, secPerStep, 0.12f, rng);
                RenderBowedVielle(mix, barStep + 3.0f, 2.8f, ch[1] - 12, 0.11f, secPerStep, 0.12f, rng);

                // 3. Delicate Renaissance lute counterpoint in Phrase B
                if (bar >= 8)
                {
                    RenderMedievalLute(mix, barStep + 1.5f, 1.5f, ch[3], 0.11f, secPerStep, rng);
                    RenderMedievalLute(mix, barStep + 3.0f, 1.8f, ch[2], 0.12f, secPerStep, rng);
                    RenderMedievalLute(mix, barStep + 4.5f, 1.4f, ch[4], 0.10f, secPerStep, rng);
                }

                // 4. Understated warm bodhran & soft timbrel
                RenderBodhran(mix, barStep + 0.0f, true, 0.13f, secPerStep, rng);
                RenderBodhran(mix, barStep + 3.0f, false, 0.065f, secPerStep, rng);
                RenderBodhran(mix, barStep + 5.0f, false, 0.055f, secPerStep, rng);
                if (bar >= 8)
                {
                    RenderTimbrel(mix, barStep + 3.0f, 0.045f, secPerStep, rng);
                }
            }

            // 5. Lyrical D Dorian Wooden Celtic Flute Melody with medieval grace ornaments
            NoteEvent[] melody =
            {
                // Bar 0 (Dm)
                new NoteEvent(0.0f, 1.5f, 74, 0.94f),
                new NoteEvent(1.5f, 0.5f, 76, 0.88f),
                new NoteEvent(2.0f, 1.0f, 77, 0.92f),
                new NoteEvent(3.0f, 2.0f, 81, 0.98f, 79),
                new NoteEvent(5.0f, 1.0f, 79, 0.90f),

                // Bar 1 (C)
                new NoteEvent(6.0f, 2.0f, 79, 0.94f),
                new NoteEvent(8.0f, 1.0f, 76, 0.88f),
                new NoteEvent(9.0f, 2.0f, 72, 0.90f),
                new NoteEvent(11.0f, 1.0f, 76, 0.86f),

                // Bar 2 (Dm)
                new NoteEvent(12.0f, 1.5f, 77, 0.95f),
                new NoteEvent(13.5f, 0.5f, 79, 0.88f),
                new NoteEvent(14.0f, 1.0f, 81, 0.96f),
                new NoteEvent(15.0f, 2.0f, 77, 0.92f),
                new NoteEvent(17.0f, 1.0f, 74, 0.86f),

                // Bar 3 (Am)
                new NoteEvent(18.0f, 3.0f, 76, 0.94f, 77),
                new NoteEvent(21.0f, 2.0f, 72, 0.86f),
                new NoteEvent(23.0f, 1.0f, 74, 0.88f),

                // Bar 4 (F)
                new NoteEvent(24.0f, 2.0f, 81, 0.96f),
                new NoteEvent(26.0f, 1.0f, 79, 0.90f),
                new NoteEvent(27.0f, 2.0f, 77, 0.92f),
                new NoteEvent(29.0f, 1.0f, 81, 0.94f),

                // Bar 5 (G - Dorian natural B5=83)
                new NoteEvent(30.0f, 2.0f, 83, 0.98f, 81),
                new NoteEvent(32.0f, 1.0f, 81, 0.92f),
                new NoteEvent(33.0f, 2.0f, 79, 0.94f),
                new NoteEvent(35.0f, 1.0f, 81, 0.92f),

                // Bar 6 (C)
                new NoteEvent(36.0f, 1.5f, 79, 0.94f),
                new NoteEvent(37.5f, 0.5f, 81, 0.90f),
                new NoteEvent(38.0f, 1.0f, 79, 0.92f),
                new NoteEvent(39.0f, 2.0f, 76, 0.88f),
                new NoteEvent(41.0f, 1.0f, 79, 0.90f),

                // Bar 7 (Am)
                new NoteEvent(42.0f, 3.0f, 81, 0.96f),
                new NoteEvent(45.0f, 2.0f, 76, 0.88f),
                new NoteEvent(47.0f, 1.0f, 79, 0.90f),

                // Phrase B: Soaring Court Ballad
                // Bar 8 (F)
                new NoteEvent(48.0f, 2.0f, 84, 1.00f, 81),
                new NoteEvent(50.0f, 1.0f, 81, 0.94f),
                new NoteEvent(51.0f, 1.5f, 77, 0.92f),
                new NoteEvent(52.5f, 0.5f, 79, 0.88f),
                new NoteEvent(53.0f, 1.0f, 81, 0.94f),

                // Bar 9 (C)
                new NoteEvent(54.0f, 2.0f, 79, 0.94f),
                new NoteEvent(56.0f, 1.0f, 76, 0.88f),
                new NoteEvent(57.0f, 2.0f, 84, 0.98f),
                new NoteEvent(59.0f, 1.0f, 83, 0.94f),

                // Bar 10 (G)
                new NoteEvent(60.0f, 1.5f, 83, 0.98f),
                new NoteEvent(61.5f, 0.5f, 84, 0.94f),
                new NoteEvent(62.0f, 1.0f, 86, 1.00f, 84),
                new NoteEvent(63.0f, 2.0f, 83, 0.94f),
                new NoteEvent(65.0f, 1.0f, 79, 0.90f),

                // Bar 11 (Dm)
                new NoteEvent(66.0f, 3.0f, 81, 0.98f),
                new NoteEvent(69.0f, 2.0f, 77, 0.90f),
                new NoteEvent(71.0f, 1.0f, 79, 0.92f),

                // Bar 12 (F)
                new NoteEvent(72.0f, 2.0f, 81, 0.96f),
                new NoteEvent(74.0f, 1.0f, 84, 0.98f),
                new NoteEvent(75.0f, 2.0f, 81, 0.94f),
                new NoteEvent(77.0f, 1.0f, 77, 0.88f),

                // Bar 13 (G)
                new NoteEvent(78.0f, 2.0f, 79, 0.94f),
                new NoteEvent(80.0f, 1.0f, 83, 0.96f),
                new NoteEvent(81.0f, 2.0f, 86, 1.00f, 83),
                new NoteEvent(83.0f, 1.0f, 83, 0.94f),

                // Bar 14 (C)
                new NoteEvent(84.0f, 1.5f, 84, 0.98f),
                new NoteEvent(85.5f, 0.5f, 83, 0.92f),
                new NoteEvent(86.0f, 1.0f, 81, 0.94f),
                new NoteEvent(87.0f, 2.0f, 79, 0.92f),
                new NoteEvent(89.0f, 1.0f, 76, 0.88f),

                // Bar 15 (Dm - gentle modal resolve)
                new NoteEvent(90.0f, 4.8f, 74, 0.96f),
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                RenderMedievalFlute(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.21f, secPerStep, rng, n.GraceMidi);
                if (n.Beat >= 48f && Mathf.Approximately(n.Beat % 3f, 0f))
                {
                    RenderCelticHarp(mix, n.Beat, Mathf.Max(2.5f, n.DurationBeats), n.Midi, n.Velocity * 0.14f, secPerStep, rng);
                }
            }

            ApplyCathedralReverb(mix, 0.24f);
            NormalizeAndSoftLimit(mix, 0.76f);

            return mix;
        }

        // =========================================================================
        // TRACK 2: IN-GAME BATTLE THEME ("Tourney of the Iron Crown")
        // Key: D Dorian | Meter: 4/4 Energetic Medieval Battle Dance | 138 BPM | 16 Bars (64 Beats)
        // =========================================================================
        internal static float[] ComposeMedievalSiegeBattleTheme()
        {
            const float bpm = 138f;
            const int totalBeats = 64;
            float secPerBeat = 60f / bpm;
            int totalSamples = Mathf.RoundToInt(totalBeats * secPerBeat * SampleRate);
            float[] mix = new float[totalSamples];
            var rng = new System.Random(1909);

            int[][] chords =
            {
                new[] { 38, 45, 50, 53 }, // 0: Dm
                new[] { 38, 45, 50, 53 }, // 1: Dm
                new[] { 36, 43, 48, 52 }, // 2: C (bVII)
                new[] { 38, 45, 50, 53 }, // 3: Dm
                new[] { 43, 50, 55, 59 }, // 4: G (Dorian IV with natural B)
                new[] { 41, 48, 53, 57 }, // 5: F
                new[] { 36, 43, 48, 52 }, // 6: C
                new[] { 38, 45, 50, 53 }, // 7: Dm

                new[] { 41, 48, 53, 57 }, // 8: F
                new[] { 36, 43, 48, 52 }, // 9: C
                new[] { 43, 50, 55, 59 }, // 10: G (Dorian IV)
                new[] { 38, 45, 50, 53 }, // 11: Dm
                new[] { 41, 48, 53, 57 }, // 12: F
                new[] { 43, 50, 55, 59 }, // 13: G
                new[] { 36, 43, 48, 52 }, // 14: C
                new[] { 38, 45, 50, 53 }, // 15: Dm
            };

            // 1. Continuous Hurdy-Gurdy D2+A2 open-fifth modal drone
            RenderHurdyGurdyDrone(mix, 0.0f, 32.0f, 38, 0.11f, secPerBeat, rng);
            RenderHurdyGurdyDrone(mix, 32.0f, 32.0f, 38, 0.145f, secPerBeat, rng);

            for (int bar = 0; bar < 16; bar++)
            {
                float barBeat = bar * 4f;
                int[] ch = chords[bar];

                // 2. Energetic Medieval Lute "Tourdion / Saltarello" open-fifth strum & arpeggio
                for (int s = 0; s < 8; s++)
                {
                    float b = barBeat + s * 0.5f;
                    int note = ch[2];
                    if (s == 1 || s == 5) note = ch[2] + 7;
                    else if (s == 2 || s == 6) note = ch[2] + 12;
                    else if (s == 3 || s == 7) note = ch[3] + 12;
                    float amp = (s == 0 || s == 3 || s == 6) ? 0.165f : 0.11f;
                    RenderMedievalLute(mix, b, 0.85f, note, amp, secPerBeat, rng);
                    if (s == 0 || s == 4)
                    {
                        RenderMedievalLute(mix, b + 0.02f, 1.0f, ch[2] + 7, 0.10f, secPerBeat, rng);
                    }
                }

                // 3. Hammered Dulcimer sparkling medieval ostinato on off-beats & 8ths
                for (int s = 0; s < 8; s++)
                {
                    if (s == 1 || s == 3 || s == 4 || s == 6 || s == 7)
                    {
                        int dNote = s == 4 ? ch[2] + 19 : (s == 7 ? ch[3] + 12 : ch[2] + 12);
                        RenderHammeredDulcimer(mix, barBeat + s * 0.5f, 1.1f, dNote, 0.095f, secPerBeat, rng);
                    }
                }

                // 4. Celtic Harp rolled modal chords on phrase entrances
                if (bar == 0 || bar == 4 || bar == 8 || bar == 12 || bar == 14)
                {
                    RenderHarpRoll(mix, barBeat, 2.5f, ch[2], ch[2] + 7, ch[2] + 12, 0.135f, secPerBeat, rng);
                }

                // 5. Bowed Cello / Vielle open-fifth medieval bass ostinato
                RenderBowedVielle(mix, barBeat + 0.0f, 0.90f, ch[0], 0.19f, secPerBeat, 0.12f, rng);
                RenderBowedVielle(mix, barBeat + 1.0f, 0.45f, ch[1], 0.16f, secPerBeat, 0.12f, rng);
                RenderBowedVielle(mix, barBeat + 1.5f, 0.45f, ch[0], 0.17f, secPerBeat, 0.12f, rng);
                RenderBowedVielle(mix, barBeat + 2.0f, 0.90f, ch[0], 0.19f, secPerBeat, 0.12f, rng);
                RenderBowedVielle(mix, barBeat + 3.0f, 0.45f, ch[1], 0.17f, secPerBeat, 0.12f, rng);
                RenderBowedVielle(mix, barBeat + 3.5f, 0.45f, ch[2], 0.16f, secPerBeat, 0.12f, rng);

                // 6. Noble Hunting Horn open-fifth fanfare swells on phrase entrances
                if (bar == 0 || bar == 4 || bar == 8 || bar == 10 || bar == 12 || bar == 14)
                {
                    float hornAmp = bar >= 8 ? 0.135f : 0.11f;
                    RenderMedievalHorn(mix, barBeat, 1.4f, ch[2], hornAmp, secPerBeat);
                    RenderMedievalHorn(mix, barBeat, 1.4f, ch[2] + 7, hornAmp * 0.80f, secPerBeat);
                }

                // 7. Authentic Medieval Dance/March Percussion
                RenderNakerDrum(mix, barBeat + 0.0f, 118f, 48f, 0.25f, secPerBeat, rng);
                RenderBodhran(mix, barBeat + 0.0f, true, 0.21f, secPerBeat, rng);
                RenderBodhran(mix, barBeat + 0.75f, false, 0.11f, secPerBeat, rng);
                RenderNakerDrum(mix, barBeat + 1.5f, 114f, 50f, 0.20f, secPerBeat, rng);
                RenderNakerDrum(mix, barBeat + 2.0f, 122f, 48f, 0.23f, secPerBeat, rng);
                RenderBodhran(mix, barBeat + 2.5f, false, 0.12f, secPerBeat, rng);
                RenderNakerDrum(mix, barBeat + 3.25f, 128f, 52f, 0.18f, secPerBeat, rng);

                RenderFieldTabor(mix, barBeat + 1.0f, 0.15f, secPerBeat, rng);
                RenderFieldTabor(mix, barBeat + 1.5f, 0.11f, secPerBeat, rng);
                RenderFieldTabor(mix, barBeat + 2.75f, 0.13f, secPerBeat, rng);
                RenderFieldTabor(mix, barBeat + 3.0f, 0.16f, secPerBeat, rng);

                if (bar % 4 == 3)
                {
                    RenderFieldTabor(mix, barBeat + 3.25f, 0.15f, secPerBeat, rng);
                    RenderFieldTabor(mix, barBeat + 3.5f, 0.19f, secPerBeat, rng);
                    RenderNakerDrum(mix, barBeat + 3.75f, 134f, 54f, 0.24f, secPerBeat, rng);
                }

                float timbrelAmp = bar >= 8 ? 0.088f : 0.055f;
                RenderTimbrel(mix, barBeat + 0.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 1.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 2.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 3.5f, timbrelAmp, secPerBeat, rng);
                if (bar >= 8)
                {
                    RenderTimbrel(mix, barBeat + 3.75f, timbrelAmp * 0.85f, secPerBeat, rng);
                }
            }

            // 8. Solemn Bronze Chapel Bell tolls
            RenderChapelBell(mix, 32.0f, 5.5f, 62, 0.13f, secPerBeat); // D4
            RenderChapelBell(mix, 48.0f, 5.0f, 69, 0.12f, secPerBeat); // A4
            RenderChapelBell(mix, 60.0f, 4.0f, 62, 0.14f, secPerBeat); // D4

            // 9. Ornamented D Dorian Medieval Battle Dance Melody
            NoteEvent[] melody =
            {
                // Phrase A (Bars 0-7)
                new NoteEvent(0.0f, 1.0f, 74, 0.98f, 72),
                new NoteEvent(1.0f, 0.5f, 77, 0.92f),
                new NoteEvent(1.5f, 0.5f, 79, 0.94f),
                new NoteEvent(2.0f, 1.0f, 81, 1.00f, 79),
                new NoteEvent(3.0f, 0.5f, 79, 0.90f),
                new NoteEvent(3.5f, 0.5f, 77, 0.90f),

                new NoteEvent(4.0f, 0.5f, 76, 0.92f),
                new NoteEvent(4.5f, 0.5f, 77, 0.94f),
                new NoteEvent(5.0f, 1.0f, 74, 0.98f),
                new NoteEvent(6.0f, 1.0f, 81, 1.00f, 79),
                new NoteEvent(7.0f, 1.0f, 74, 0.92f),

                new NoteEvent(8.0f, 1.0f, 79, 0.98f, 77),
                new NoteEvent(9.0f, 0.5f, 76, 0.90f),
                new NoteEvent(9.5f, 0.5f, 79, 0.94f),
                new NoteEvent(10.0f, 1.0f, 84, 1.00f, 83),
                new NoteEvent(11.0f, 0.5f, 83, 0.94f),
                new NoteEvent(11.5f, 0.5f, 81, 0.92f),

                new NoteEvent(12.0f, 1.5f, 79, 0.96f, 81),
                new NoteEvent(13.5f, 0.5f, 77, 0.92f),
                new NoteEvent(14.0f, 1.0f, 76, 0.94f),
                new NoteEvent(15.0f, 1.0f, 74, 0.98f),

                new NoteEvent(16.0f, 1.0f, 83, 1.00f, 81),
                new NoteEvent(17.0f, 0.5f, 81, 0.94f),
                new NoteEvent(17.5f, 0.5f, 79, 0.92f),
                new NoteEvent(18.0f, 1.0f, 83, 1.00f),
                new NoteEvent(19.0f, 1.0f, 86, 1.00f, 84),

                new NoteEvent(20.0f, 1.0f, 84, 0.98f),
                new NoteEvent(21.0f, 0.5f, 81, 0.94f),
                new NoteEvent(21.5f, 0.5f, 79, 0.92f),
                new NoteEvent(22.0f, 1.5f, 77, 0.96f, 79),
                new NoteEvent(23.5f, 0.5f, 79, 0.92f),

                new NoteEvent(24.0f, 0.5f, 79, 0.94f),
                new NoteEvent(24.5f, 0.5f, 81, 0.96f),
                new NoteEvent(25.0f, 1.0f, 83, 0.98f),
                new NoteEvent(26.0f, 1.0f, 84, 1.00f, 83),
                new NoteEvent(27.0f, 1.0f, 79, 0.94f),

                new NoteEvent(28.0f, 1.5f, 81, 1.00f, 79),
                new NoteEvent(29.5f, 0.5f, 77, 0.92f),
                new NoteEvent(30.0f, 1.0f, 76, 0.94f),
                new NoteEvent(31.0f, 1.0f, 74, 0.98f),

                // Phrase B (Bars 8-15)
                new NoteEvent(32.0f, 1.0f, 86, 1.00f, 84),
                new NoteEvent(33.0f, 0.5f, 84, 0.94f),
                new NoteEvent(33.5f, 0.5f, 81, 0.92f),
                new NoteEvent(34.0f, 1.0f, 84, 0.98f),
                new NoteEvent(35.0f, 1.0f, 81, 0.96f),

                new NoteEvent(36.0f, 1.0f, 79, 0.98f, 81),
                new NoteEvent(37.0f, 0.5f, 76, 0.92f),
                new NoteEvent(37.5f, 0.5f, 79, 0.94f),
                new NoteEvent(38.0f, 1.5f, 84, 1.00f, 83),
                new NoteEvent(39.5f, 0.5f, 83, 0.94f),

                new NoteEvent(40.0f, 1.0f, 83, 1.00f),
                new NoteEvent(41.0f, 0.5f, 84, 0.96f),
                new NoteEvent(41.5f, 0.5f, 86, 1.00f),
                new NoteEvent(42.0f, 1.0f, 83, 0.98f, 84),
                new NoteEvent(43.0f, 1.0f, 79, 0.94f),

                new NoteEvent(44.0f, 1.5f, 81, 1.00f, 79),
                new NoteEvent(45.5f, 0.5f, 77, 0.92f),
                new NoteEvent(46.0f, 1.0f, 79, 0.94f),
                new NoteEvent(47.0f, 1.0f, 81, 0.98f),

                new NoteEvent(48.0f, 0.5f, 81, 0.96f),
                new NoteEvent(48.5f, 0.5f, 84, 0.98f),
                new NoteEvent(49.0f, 1.0f, 86, 1.00f, 84),
                new NoteEvent(50.0f, 1.0f, 84, 0.96f),
                new NoteEvent(51.0f, 1.0f, 81, 0.94f),

                new NoteEvent(52.0f, 1.0f, 83, 1.00f, 81),
                new NoteEvent(53.0f, 0.5f, 81, 0.94f),
                new NoteEvent(53.5f, 0.5f, 79, 0.92f),
                new NoteEvent(54.0f, 1.0f, 83, 0.98f),
                new NoteEvent(55.0f, 1.0f, 86, 1.00f),

                new NoteEvent(56.0f, 1.0f, 84, 1.00f, 86),
                new NoteEvent(57.0f, 0.5f, 83, 0.96f),
                new NoteEvent(57.5f, 0.5f, 81, 0.94f),
                new NoteEvent(58.0f, 1.0f, 79, 0.98f),
                new NoteEvent(59.0f, 1.0f, 84, 1.00f),

                new NoteEvent(60.0f, 2.5f, 86, 1.00f, 84),
                new NoteEvent(62.5f, 0.5f, 81, 0.94f),
                new NoteEvent(63.0f, 1.0f, 79, 0.92f),
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                if (n.Beat < 32f)
                {
                    RenderMedievalFlute(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.21f, secPerBeat, rng, n.GraceMidi);
                    RenderHammeredDulcimer(mix, n.Beat, Mathf.Max(0.8f, n.DurationBeats), n.Midi, n.Velocity * 0.12f, secPerBeat, rng);
                    RenderBowedVielle(mix, n.Beat, n.DurationBeats, n.Midi - 12, n.Velocity * 0.11f, secPerBeat, 0.24f, rng);
                }
                else
                {
                    int graceBelow = n.GraceMidi >= 0 ? n.GraceMidi - 12 : -1;
                    RenderMedievalShawm(mix, n.Beat, n.DurationBeats, n.Midi - 12, n.Velocity * 0.14f, secPerBeat, rng, graceBelow);
                    RenderMedievalFlute(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.19f, secPerBeat, rng, n.GraceMidi);
                    RenderBowedVielle(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.16f, secPerBeat, 0.26f, rng);
                }
            }

            ApplyCathedralReverb(mix, 0.22f);
            NormalizeAndSoftLimit(mix, 0.82f);

            return mix;
        }

        // =========================================================================
        // PHYSICAL-MODELING MEDIEVAL ACOUSTIC SYNTHESIZERS
        // =========================================================================

        private static void RenderKarplusString(
            float[] mix,
            float startBeat,
            float durBeats,
            int midi,
            float amp,
            float secPerBeat,
            float decaySec,
            float brightness,
            float pluckPos,
            System.Random rng)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            float period = SampleRate / freq;
            int bufLen = Mathf.Max(4, Mathf.FloorToInt(period));
            float frac = period - bufLen;

            float[] raw = new float[bufLen];
            float[] delay = new float[bufLen];

            float prevNoise = 0f;
            for (int k = 0; k < bufLen; k++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float smooth = 0.65f * white + 0.35f * prevNoise;
                prevNoise = white;
                float arch = Mathf.Sin(((k + 0.5f) / bufLen) * Mathf.PI);
                raw[k] = smooth * (0.45f + 0.55f * arch);
            }

            int pluckOffset = Mathf.Max(1, Mathf.RoundToInt(bufLen * pluckPos));
            float mean = 0f;
            for (int k = 0; k < bufLen; k++)
            {
                float notch = raw[(k + pluckOffset) % bufLen];
                float v = raw[k] - notch * 0.55f;
                delay[k] = v;
                mean += v;
            }
            mean /= bufLen;
            for (int k = 0; k < bufLen; k++)
            {
                delay[k] -= mean;
            }

            float decayFactor = Mathf.Clamp(Mathf.Pow(0.001f, 1f / Mathf.Max(8f, decaySec * freq)), 0.985f, 0.9992f);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteSec = durBeats * secPerBeat + Mathf.Min(0.6f, decaySec * 0.25f);
            int count = Mathf.Max(16, Mathf.RoundToInt(noteSec * SampleRate));
            int attackSamples = Mathf.Max(1, Mathf.RoundToInt(0.0025f * SampleRate));
            int tailSamples = Mathf.Max(1, Mathf.RoundToInt(0.04f * SampleRate));
            int tailStart = Mathf.Max(0, count - tailSamples);

            int ptr = 0;
            float prevSample = delay[bufLen - 1];
            float bodyLp = 0f;

            for (int i = 0; i < count; i++)
            {
                int nextPtr = ptr + 1 < bufLen ? ptr + 1 : 0;
                float cur = delay[ptr];
                float next = delay[nextPtr];
                float interp = cur * (1f - frac) + next * frac;
                float filtered = (interp * brightness + prevSample * (1f - brightness)) * decayFactor;
                prevSample = filtered;
                delay[ptr] = filtered;
                ptr = nextPtr;

                bodyLp += 0.22f * (interp - bodyLp);
                float sampleOut = interp * 0.72f + bodyLp * 0.28f;
                float att = i < attackSamples ? i / (float)attackSamples : 1f;
                float rel = i > tailStart ? (count - i) / (float)tailSamples : 1f;

                AddSample(mix, start + i, sampleOut * att * rel * amp);
            }
        }

        private static void RenderCelticHarp(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng)
        {
            RenderKarplusString(mix, startBeat, durBeats, midi, amp, secPerBeat, 2.7f, 0.50f, 0.28f, rng);
        }

        private static void RenderHarpRoll(float[] mix, float startBeat, float durBeats, int m0, int m1, int m2, float amp, float secPerBeat, System.Random rng)
        {
            float staggerBeats = 0.042f / secPerBeat;
            RenderCelticHarp(mix, startBeat, durBeats, m0, amp, secPerBeat, rng);
            RenderCelticHarp(mix, startBeat + staggerBeats, durBeats, m1, amp, secPerBeat, rng);
            RenderCelticHarp(mix, startBeat + staggerBeats * 2f, durBeats, m2, amp, secPerBeat, rng);
        }

        private static void RenderMedievalLute(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng)
        {
            RenderKarplusString(mix, startBeat, durBeats, midi, amp, secPerBeat, 1.05f, 0.64f, 0.14f, rng);
        }

        private static void RenderMedievalFlute(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng, int graceMidi = -1)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            float graceFreq = graceMidi >= 0 ? MidiToFreq(graceMidi) : freq;
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.085f) * SampleRate);
            float phase = 0f;
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.028f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.085f) : 1f;
                float sustain = Mathf.Lerp(1f, 0.84f, Mathf.Clamp01(t / Mathf.Max(0.18f, noteDur)));
                float env = attack * release * sustain;

                float baseFreq = (graceMidi >= 0 && t < 0.045f)
                    ? Mathf.Lerp(graceFreq, freq, Mathf.Clamp01(t / 0.045f))
                    : freq;
                float vibDepth = Mathf.Clamp01((t - 0.15f) / 0.18f) * 0.004f;
                float instFreq = baseFreq * (1f + Mathf.Sin(2f * Mathf.PI * 5.1f * t) * vibDepth);
                phase += (2f * Mathf.PI * instFreq) / SampleRate;

                float tone = Mathf.Sin(phase) * 0.78f
                           + Mathf.Sin(phase * 2f) * 0.16f
                           + Mathf.Sin(phase * 3f) * 0.045f
                           + Mathf.Sin(phase * 4f) * 0.015f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.36f * (white - lp);
                hp += 0.11f * (lp - hp);
                float bandAir = lp - hp;
                float breath = bandAir * (0.042f + 0.11f * Mathf.Exp(-t * 38f));

                AddSample(mix, start + i, (tone + breath) * env * amp);
            }
        }

        private static void RenderBowedVielle(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, float brightnessAlpha, System.Random rng)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.065f) * SampleRate);
            float attackSec = brightnessAlpha > 0.2f ? 0.018f : 0.032f;

            float phase = 0f;
            float bodyLp = 0f;
            float rosinLp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / attackSec);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.065f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.85f, Mathf.Clamp01(t / Mathf.Max(0.14f, noteDur)));

                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 5.4f * t) * Mathf.Clamp01((t - 0.10f) / 0.14f) * 0.0045f;
                phase += (2f * Mathf.PI * freq * vib) / SampleRate;

                float harmonicSum = Mathf.Sin(phase) * 0.48f
                                  + Mathf.Sin(phase * 2f) * 0.24f
                                  + Mathf.Sin(phase * 3f) * 0.14f
                                  + Mathf.Sin(phase * 4f) * 0.08f
                                  + Mathf.Sin(phase * 5f) * 0.045f
                                  + Mathf.Sin(phase * 6f) * 0.025f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                rosinLp += 0.28f * (white - rosinLp);
                float raw = harmonicSum + rosinLp * 0.02f;
                bodyLp += brightnessAlpha * (raw - bodyLp);

                AddSample(mix, start + i, bodyLp * env * amp);
            }
        }

        private static void RenderMedievalHorn(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.075f) * SampleRate);
            float p1 = 0f;
            float p2 = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.028f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.075f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.84f, Mathf.Clamp01(t / Mathf.Max(0.16f, noteDur)));
                float bloom = Mathf.Clamp01(t / 0.04f) * (0.55f + 0.45f * Mathf.Exp(-t * 3.0f));

                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 5.0f * t) * Mathf.Clamp01((t - 0.12f) / 0.16f) * 0.0036f;
                p1 += (2f * Mathf.PI * freq * vib) / SampleRate;
                p2 += (2f * Mathf.PI * freq * 1.0018f * vib) / SampleRate;

                float fund = (Mathf.Sin(p1) + Mathf.Sin(p2)) * 0.29f;
                float sample = fund
                             + Mathf.Sin(p1 * 2f) * (0.26f + 0.08f * bloom)
                             + Mathf.Sin(p1 * 3f) * (0.12f + 0.06f * bloom)
                             + Mathf.Sin(p1 * 4f) * (0.04f * bloom);

                AddSample(mix, start + i, (float)Math.Tanh(sample * 1.1) * env * amp);
            }
        }

        private static void RenderBodhran(float[] mix, float startBeat, bool isAccent, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float dur = isAccent ? 0.20f : 0.10f;
            int count = Mathf.RoundToInt(dur * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float f = isAccent ? Mathf.Lerp(108f, 55f, Mathf.Clamp01(t / 0.075f)) : Mathf.Lerp(210f, 132f, Mathf.Clamp01(t / 0.04f));
                phase += (2f * Mathf.PI * f) / SampleRate;
                float skin = Mathf.Sin(phase) * Mathf.Exp(-t * (isAccent ? 17f : 34f));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.20f * (white - lp);
                float tap = lp * Mathf.Exp(-t * 50f) * (isAccent ? 0.24f : 0.52f);

                AddSample(mix, start + i, (skin * 0.80f + tap) * Mathf.Clamp01(t / 0.003f) * amp);
            }
        }

        private static void RenderNakerDrum(float[] mix, float startBeat, float startHz, float endHz, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.25f * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 13.5f);
                float freq = Mathf.Lerp(startHz, endHz, Mathf.Pow(Mathf.Clamp01(t / 0.09f), 0.7f));
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float body = (float)Math.Tanh(Math.Sin(phase) * 1.25);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.24f * (white - lp);
                float beater = lp * Mathf.Exp(-t * 60f) * 0.38f;

                AddSample(mix, start + i, (body * 0.88f + beater) * env * amp);
            }
        }

        private static void RenderFieldTabor(float[] mix, float startBeat, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.15f * SampleRate);
            float lp = 0f;
            float hp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float shellFreq = Mathf.Lerp(198f, 134f, Mathf.Clamp01(t / 0.045f));
                phase += (2f * Mathf.PI * shellFreq) / SampleRate;
                float shell = Mathf.Sin(phase) * Mathf.Exp(-t * 23f) * 0.64f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.44f * (white - lp);
                hp += 0.16f * (lp - hp);
                float gutBuzz = (lp - hp) * Mathf.Exp(-t * 26f) * 0.66f;

                AddSample(mix, start + i, (shell + gutBuzz) * Mathf.Clamp01(t / 0.002f) * amp);
            }
        }

        private static void RenderTimbrel(float[] mix, float startBeat, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.095f * SampleRate);
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.0025f) * Mathf.Exp(-t * 40f);

                float jingles = Mathf.Sin(2f * Mathf.PI * 3080f * t) * 0.26f
                              + Mathf.Sin(2f * Mathf.PI * 4260f * t) * 0.22f
                              + Mathf.Sin(2f * Mathf.PI * 5590f * t) * 0.16f
                              + Mathf.Sin(2f * Mathf.PI * 6910f * t) * 0.10f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.70f * (white - lp);
                hp += 0.45f * (lp - hp);
                float shimmer = (lp - hp) * 0.55f;

                AddSample(mix, start + i, (jingles + shimmer) * env * amp);
            }
        }

        private static void RenderChapelBell(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(durBeats * secPerBeat * SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.004f);
                float bell = Mathf.Sin(2f * Mathf.PI * freq * 1.0f * t) * Mathf.Exp(-t * 1.8f) * 0.46f
                           + Mathf.Sin(2f * Mathf.PI * freq * 2.0f * t) * Mathf.Exp(-t * 3.2f) * 0.28f
                           + Mathf.Sin(2f * Mathf.PI * freq * 2.4f * t) * Mathf.Exp(-t * 4.0f) * 0.18f
                           + Mathf.Sin(2f * Mathf.PI * freq * 3.0f * t) * Mathf.Exp(-t * 5.5f) * 0.11f
                           + Mathf.Sin(2f * Mathf.PI * freq * 4.2f * t) * Mathf.Exp(-t * 7.5f) * 0.06f;

                AddSample(mix, start + i, bell * attack * amp);
            }
        }

        private static void RenderHurdyGurdyDrone(float[] mix, float startBeat, float durBeats, int rootMidi, float amp, float secPerBeat, System.Random rng)
        {
            if (amp <= 0.0001f) return;
            float f1 = MidiToFreq(rootMidi);
            float f5 = MidiToFreq(rootMidi + 7);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.08f) * SampleRate);
            float p1 = 0f, p5 = 0f, lp = 0f, rosinLp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.045f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.08f) : 1f;
                float beatPos = t / secPerBeat;
                float trompette = 1f + Mathf.Max(0f, Mathf.Sin(Mathf.PI * beatPos * 2f)) * 0.14f;

                p1 += (2f * Mathf.PI * f1) / SampleRate;
                p5 += (2f * Mathf.PI * f5) / SampleRate;

                float rootHarm = Mathf.Sin(p1) * 0.45f + Mathf.Sin(p1 * 2f) * 0.28f + Mathf.Sin(p1 * 3f) * 0.16f + Mathf.Sin(p1 * 4f) * 0.08f;
                float fifthHarm = Mathf.Sin(p5) * 0.34f + Mathf.Sin(p5 * 2f) * 0.16f + Mathf.Sin(p5 * 3f) * 0.07f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                rosinLp += 0.22f * (white - rosinLp);
                float raw = (rootHarm + fifthHarm * 0.72f) * trompette + rosinLp * 0.03f;
                lp += 0.14f * (raw - lp);

                AddSample(mix, start + i, lp * attack * release * amp);
            }
        }

        private static void RenderMedievalShawm(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng, int graceMidi = -1)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            float graceFreq = graceMidi >= 0 ? MidiToFreq(graceMidi) : freq;
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.06f) * SampleRate);
            float phase = 0f, bodyLp = 0f, bodyHp = 0f, reedLp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.016f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.06f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.88f, Mathf.Clamp01(t / Mathf.Max(0.14f, noteDur)));

                float baseFreq = (graceMidi >= 0 && t < 0.036f)
                    ? Mathf.Lerp(graceFreq, freq, Mathf.Clamp01(t / 0.036f))
                    : freq;
                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 5.6f * t) * Mathf.Clamp01((t - 0.12f) / 0.15f) * 0.0042f;
                phase += (2f * Mathf.PI * baseFreq * vib) / SampleRate;

                float reed = Mathf.Sin(phase) * 0.34f
                           + Mathf.Sin(phase * 2f) * 0.36f
                           + Mathf.Sin(phase * 3f) * 0.25f
                           + Mathf.Sin(phase * 4f) * 0.15f
                           + Mathf.Sin(phase * 5f) * 0.08f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                reedLp += 0.30f * (white - reedLp);
                float raw = reed + reedLp * (0.03f + 0.06f * Mathf.Exp(-t * 36f));
                bodyLp += 0.32f * (raw - bodyLp);
                bodyHp += 0.04f * (bodyLp - bodyHp);
                float shaped = (float)Math.Tanh((bodyLp - bodyHp * 0.35f) * 1.15f);

                AddSample(mix, start + i, shaped * env * amp);
            }
        }

        private static void RenderHammeredDulcimer(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng)
        {
            RenderKarplusString(mix, startBeat, durBeats, midi, amp * 0.78f, secPerBeat, 1.55f, 0.76f, 0.18f, rng);
            RenderKarplusString(mix, startBeat + 0.008f, durBeats, midi + 12, amp * 0.32f, secPerBeat, 1.15f, 0.80f, 0.22f, rng);
        }

        private static void ApplyCathedralReverb(float[] mix, float wet)
        {
            int n = mix.Length;
            float[] dry = (float[])mix.Clone();

            const int comb0Len = 1310;
            const int comb1Len = 1636;
            const int comb2Len = 1813;
            const int comb3Len = 1927;
            const float feedback = 0.74f;
            const float damp = 0.36f;
            const float dampInv = 1f - damp;

            float[] c0 = new float[comb0Len];
            float[] c1 = new float[comb1Len];
            float[] c2 = new float[comb2Len];
            float[] c3 = new float[comb3Len];
            int p0 = 0, p1 = 0, p2 = 0, p3 = 0;
            float lp0 = 0f, lp1 = 0f, lp2 = 0f, lp3 = 0f;

            const int apLen0 = 221;
            const int apLen1 = 75;
            const float apGain = 0.5f;
            float[] ap0 = new float[apLen0];
            float[] ap1 = new float[apLen1];
            int apPtr0 = 0, apPtr1 = 0;

            int warmSamples = Mathf.Min(n, Mathf.RoundToInt(1.8f * SampleRate));
            int totalPass = warmSamples + n;

            for (int step = 0; step < totalPass; step++)
            {
                int idx = step < warmSamples ? n - warmSamples + step : step - warmSamples;
                float x = dry[idx];

                float y0 = c0[p0];
                lp0 = y0 * dampInv + lp0 * damp;
                c0[p0] = x + lp0 * feedback;
                p0 = p0 + 1 < comb0Len ? p0 + 1 : 0;

                float y1 = c1[p1];
                lp1 = y1 * dampInv + lp1 * damp;
                c1[p1] = x + lp1 * feedback;
                p1 = p1 + 1 < comb1Len ? p1 + 1 : 0;

                float y2 = c2[p2];
                lp2 = y2 * dampInv + lp2 * damp;
                c2[p2] = x + lp2 * feedback;
                p2 = p2 + 1 < comb2Len ? p2 + 1 : 0;

                float y3 = c3[p3];
                lp3 = y3 * dampInv + lp3 * damp;
                c3[p3] = x + lp3 * feedback;
                p3 = p3 + 1 < comb3Len ? p3 + 1 : 0;

                float combSum = (y0 + y1 + y2 + y3) * 0.25f;

                float bufA = ap0[apPtr0];
                float outA = -combSum + bufA;
                ap0[apPtr0] = combSum + bufA * apGain;
                apPtr0 = apPtr0 + 1 < apLen0 ? apPtr0 + 1 : 0;

                float bufB = ap1[apPtr1];
                float outB = -outA + bufB;
                ap1[apPtr1] = outA + bufB * apGain;
                apPtr1 = apPtr1 + 1 < apLen1 ? apPtr1 + 1 : 0;

                if (step >= warmSamples)
                {
                    mix[idx] = x * (1f - wet * 0.35f) + outB * wet;
                }
            }
        }

        private static void NormalizeAndSoftLimit(float[] mix, float targetPeak)
        {
            float peak = 0.001f;
            for (int i = 0; i < mix.Length; i++)
            {
                float a = Mathf.Abs(mix[i]);
                if (a > peak) peak = a;
            }
            float gain = targetPeak / peak;
            for (int i = 0; i < mix.Length; i++)
            {
                mix[i] = (float)Math.Tanh(mix[i] * gain);
            }
        }
    }
}
