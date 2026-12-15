using System;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Core
{
    /// <summary>
    /// Procedural 44.1 kHz medieval fantasy soundtrack engine with two seamlessly looping themes:
    /// 1. Medieval tavern / minstrel Saltarello theme ("The Bard's Hearth" in 6/8 D Dorian: wooden recorder,
    ///    medieval lute, wire-strung harp, hurdy-gurdy drone, bodhran frame drum, and bronze timbrel) for Lobby & menus.
    /// 2. Medieval siege battle theme ("Siege of the Iron Keep" in 4/4 D Minor: heraldic war horn, double-reed shawm,
    ///    galloping lute ostinato, bass viol, hurdy-gurdy drone, war drums, field tabor, timbrel, and castle bronze bell) during matches.
    /// Smoothly crossfades between themes as matches begin and end.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        private const int SampleRate = 44100;

        public static MusicPlayer Instance { get; private set; }

        private AudioSource _lobbySource;
        private AudioSource _battleSource;
        private AudioClip _lobbyClip;
        private AudioClip _battleClip;

        private float _battleBlend; // 0 = medieval tavern lobby theme, 1 = medieval siege battle theme
        private bool _wasInBattle;

        private struct NoteEvent
        {
            public float Beat;
            public float DurationBeats;
            public int Midi;
            public float Velocity;

            public NoteEvent(float beat, float dur, int midi, float vel = 1f)
            {
                Beat = beat;
                DurationBeats = dur;
                Midi = midi;
                Velocity = vel;
            }
        }

        private void Awake()
        {
            Instance = this;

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

            _lobbyClip = ComposeMedievalTavernLobbyTheme();
            _battleClip = ComposeMedievalSiegeBattleTheme();

            _lobbySource.clip = _lobbyClip;
            _battleSource.clip = _battleClip;

            _lobbySource.Play();
            _battleBlend = 0f;
            _wasInBattle = false;
        }

        private void Update()
        {
            bool inBattle = MatchManager.Instance != null &&
                (MatchManager.Instance.State == MatchState.Countdown ||
                 MatchManager.Instance.State == MatchState.Playing ||
                 MatchManager.Instance.State == MatchState.RoundOver);

            if (inBattle && !_wasInBattle)
            {
                // Start siege battle track cleanly on the downbeat when a match begins
                _battleSource.time = 0f;
                if (!_battleSource.isPlaying) _battleSource.Play();
            }
            else if (!inBattle && _wasInBattle)
            {
                if (!_lobbySource.isPlaying) _lobbySource.Play();
            }
            _wasInBattle = inBattle;

            float targetBlend = inBattle ? 1f : 0f;
            _battleBlend = Mathf.MoveTowards(_battleBlend, targetBlend, Time.unscaledDeltaTime * 1.15f);

            float master = ConfigManager.Current.audio != null ? ConfigManager.Current.audio.masterVolume : 0.65f;
            float musicVol = ConfigManager.Current.audio != null ? ConfigManager.Current.audio.musicVolume : 0.42f;
            float baseGain = Mathf.Clamp01(master * musicVol);

            // Slight tasteful volume duck while sliders menu is open
            if (Time.timeScale <= 0.001f) baseGain *= 0.55f;

            // Equal-power crossfade for smooth musical transitions
            float lobbyGain = Mathf.Cos(_battleBlend * Mathf.PI * 0.5f) * baseGain;
            float battleGain = Mathf.Sin(_battleBlend * Mathf.PI * 0.5f) * baseGain;

            _lobbySource.volume = lobbyGain;
            _battleSource.volume = battleGain;

            if (_battleBlend <= 0.001f && _battleSource.isPlaying) _battleSource.Pause();
            if (_battleBlend >= 0.999f && _lobbySource.isPlaying) _lobbySource.Pause();
        }

        private static float MidiToFreq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        private static void AddSample(float[] mix, int rawIdx, float val)
        {
            int len = mix.Length;
            int idx = ((rawIdx % len) + len) % len;
            mix[idx] += val;
        }

        // =========================================================================
        // TRACK 1: MEDIEVAL TAVERN / MINSTREL LOBBY THEME ("The Bard's Hearth")
        // Key: D Dorian | Meter: 6/8 Saltarello (216 eighth-notes/min) | 16 Bars (96 steps)
        // =========================================================================
        private static AudioClip ComposeMedievalTavernLobbyTheme()
        {
            const float stepsPerMin = 216f;
            const int totalSteps = 96;
            float secPerStep = 60f / stepsPerMin;
            int totalSamples = Mathf.RoundToInt(totalSteps * secPerStep * SampleRate);
            float[] mix = new float[totalSamples];
            var rng = new System.Random(404);

            // D Dorian 16-bar progression [root, fifth, octave, third]:
            // Dm, C, Dm, Am | F, G, C, Am | F, C, G, Dm | F, G, C, Dm
            int[][] chords =
            {
                new[] { 50, 57, 62, 65 }, // Dm
                new[] { 48, 55, 60, 64 }, // C
                new[] { 50, 57, 62, 65 }, // Dm
                new[] { 45, 52, 57, 60 }, // Am
                new[] { 41, 48, 53, 57 }, // F
                new[] { 43, 50, 55, 59 }, // G (Dorian major IV)
                new[] { 48, 55, 60, 64 }, // C
                new[] { 45, 52, 57, 60 }, // Am

                new[] { 41, 48, 53, 57 }, // F
                new[] { 48, 55, 60, 64 }, // C
                new[] { 43, 50, 55, 59 }, // G (Dorian IV)
                new[] { 50, 57, 62, 65 }, // Dm
                new[] { 41, 48, 53, 57 }, // F
                new[] { 43, 50, 55, 59 }, // G
                new[] { 48, 55, 60, 64 }, // C (modal bVII)
                new[] { 50, 57, 62, 65 }, // Dm
            };

            int[] harpDanceCycle = { 1, 2, 3, 2, 1, 2 };

            for (int bar = 0; bar < 16; bar++)
            {
                float barStep = bar * 6f;
                int[] ch = chords[bar];

                // 1. Hurdy-gurdy open-fifth wheel drone
                int droneRoot = ch[0] >= 48 ? ch[0] - 12 : ch[0];
                RenderHurdyGurdyDrone(mix, barStep, 6.0f, droneRoot, 0.065f, secPerStep);
                RenderHurdyGurdyDrone(mix, barStep, 6.0f, droneRoot + 7, 0.042f, secPerStep);

                // 2. Lilting 6/8 Medieval Lute accompaniment & rolled downbeat chords
                RenderLutePluck(mix, barStep + 0f, 2.2f, ch[0], 0.20f, secPerStep, rng);
                RenderLuteStrum(mix, barStep + 0f, 1.8f, ch[1], ch[2], ch[3], 0.10f, secPerStep, rng);
                RenderLutePluck(mix, barStep + 2f, 1.4f, ch[2], 0.12f, secPerStep, rng);
                RenderLutePluck(mix, barStep + 3f, 1.8f, ch[1], 0.15f, secPerStep, rng);
                RenderLutePluck(mix, barStep + 3f, 1.5f, ch[3], 0.11f, secPerStep, rng);
                RenderLutePluck(mix, barStep + 4f, 1.3f, ch[2], 0.095f, secPerStep, rng);
                RenderLutePluck(mix, barStep + 5f, 1.3f, ch[3], 0.105f, secPerStep, rng);

                // 3. Medieval Harp / Psaltery sparkle
                if (bar < 8)
                {
                    if (bar % 2 == 0)
                    {
                        RenderMedievalHarp(mix, barStep + 0.0f, 2.4f, ch[1] + 12, 0.08f, secPerStep);
                        RenderMedievalHarp(mix, barStep + 0.5f, 2.2f, ch[2] + 12, 0.08f, secPerStep);
                        RenderMedievalHarp(mix, barStep + 1.0f, 2.0f, ch[3] + 12, 0.08f, secPerStep);
                    }
                }
                else
                {
                    for (int s = 0; s < 6; s++)
                    {
                        RenderMedievalHarp(
                            mix,
                            barStep + s,
                            1.9f,
                            ch[harpDanceCycle[s]] + 12,
                            s % 3 == 0 ? 0.095f : 0.075f,
                            secPerStep
                        );
                    }
                }

                // 4. Bodhran frame drum & bronze timbrel
                RenderFrameDrum(mix, barStep + 0.0f, true, 0.19f, secPerStep, rng);
                RenderFrameDrum(mix, barStep + 2.0f, false, 0.09f, secPerStep, rng);
                RenderFrameDrum(mix, barStep + 3.0f, true, 0.13f, secPerStep, rng);
                RenderFrameDrum(mix, barStep + 5.0f, false, 0.095f, secPerStep, rng);
                if (bar == 7 || bar == 15)
                {
                    RenderFrameDrum(mix, barStep + 5.5f, false, 0.11f, secPerStep, rng);
                }

                if (bar >= 8)
                {
                    RenderTimbrel(mix, barStep + 0.0f, 0.05f, secPerStep, rng);
                    RenderTimbrel(mix, barStep + 3.0f, 0.08f, secPerStep, rng);
                }
            }

            // 5. Wooden Recorder Minstrel Lead Melody (D Dorian)
            NoteEvent[] melody =
            {
                // Bar 0 (Dm)
                new NoteEvent(0.0f, 1.5f, 74, 0.94f),
                new NoteEvent(1.5f, 0.5f, 76, 0.88f),
                new NoteEvent(2.0f, 1.0f, 77, 0.92f),
                new NoteEvent(3.0f, 2.0f, 81, 0.98f),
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
                new NoteEvent(18.0f, 3.0f, 76, 0.94f),
                new NoteEvent(21.0f, 2.0f, 72, 0.86f),
                new NoteEvent(23.0f, 1.0f, 74, 0.88f),

                // Bar 4 (F)
                new NoteEvent(24.0f, 2.0f, 81, 0.96f),
                new NoteEvent(26.0f, 1.0f, 79, 0.90f),
                new NoteEvent(27.0f, 2.0f, 77, 0.92f),
                new NoteEvent(29.0f, 1.0f, 81, 0.94f),

                // Bar 5 (G - Dorian natural B5=83)
                new NoteEvent(30.0f, 2.0f, 83, 0.98f),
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

                // Phrase B: Merry Saltarello Dance
                // Bar 8 (F)
                new NoteEvent(48.0f, 2.0f, 84, 1.00f),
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
                new NoteEvent(62.0f, 1.0f, 86, 1.00f),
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
                new NoteEvent(81.0f, 2.0f, 86, 1.00f),
                new NoteEvent(83.0f, 1.0f, 83, 0.94f),

                // Bar 14 (C)
                new NoteEvent(84.0f, 1.5f, 84, 0.98f),
                new NoteEvent(85.5f, 0.5f, 83, 0.92f),
                new NoteEvent(86.0f, 1.0f, 81, 0.94f),
                new NoteEvent(87.0f, 2.0f, 79, 0.92f),
                new NoteEvent(89.0f, 1.0f, 76, 0.88f),

                // Bar 15 (Dm - cozy minstrel cadence)
                new NoteEvent(90.0f, 4.8f, 74, 0.96f),
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                RenderWoodenRecorder(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.24f, secPerStep, rng);
                if (n.Beat >= 48f && Mathf.Approximately(n.Beat % 3f, 0f))
                {
                    RenderMedievalHarp(mix, n.Beat, Mathf.Max(1.5f, n.DurationBeats), n.Midi - 12, n.Velocity * 0.08f, secPerStep);
                }
            }

            ApplyStoneHallReverb(mix, 0.083f, 0.149f, 0.237f, 0.18f);
            NormalizeAndSoftLimit(mix, 0.76f);

            var clip = AudioClip.Create("RelicFu_LobbyTheme_MedievalTavern", totalSamples, 1, SampleRate, false);
            clip.SetData(mix, 0);
            return clip;
        }

        // =========================================================================
        // TRACK 2: MEDIEVAL SIEGE BATTLE THEME ("Siege of the Iron Keep")
        // Key: D Minor / Dorian | Meter: 4/4 War March & Gallop | 142 BPM | 16 Bars (64 Beats)
        // =========================================================================
        private static AudioClip ComposeMedievalSiegeBattleTheme()
        {
            const float bpm = 142f;
            const int totalBeats = 64;
            float secPerBeat = 60f / bpm;
            int totalSamples = Mathf.RoundToInt(totalBeats * secPerBeat * SampleRate);
            float[] mix = new float[totalSamples];
            var rng = new System.Random(909);

            // [lowRoot, lowFifth, midRoot, midThird]
            int[][] chords =
            {
                new[] { 38, 45, 50, 53 }, // 0: Dm
                new[] { 38, 45, 50, 53 }, // 1: Dm
                new[] { 36, 43, 48, 52 }, // 2: C
                new[] { 38, 45, 50, 53 }, // 3: Dm
                new[] { 34, 41, 46, 50 }, // 4: Bb
                new[] { 36, 43, 48, 52 }, // 5: C
                new[] { 43, 50, 55, 58 }, // 6: Gm
                new[] { 45, 52, 57, 61 }, // 7: A

                new[] { 34, 41, 46, 50 }, // 8: Bb
                new[] { 36, 43, 48, 52 }, // 9: C
                new[] { 38, 45, 50, 53 }, // 10: Dm
                new[] { 41, 48, 53, 57 }, // 11: F
                new[] { 43, 50, 55, 58 }, // 12: Gm
                new[] { 38, 45, 50, 53 }, // 13: Dm
                new[] { 36, 43, 48, 52 }, // 14: C -> splits to A on beat 2
                new[] { 38, 45, 50, 53 }, // 15: Dm
            };
            int[] bar14SecondHalf = { 45, 52, 57, 61 }; // A

            for (int bar = 0; bar < 16; bar++)
            {
                float barBeat = bar * 4f;
                int[] ch = chords[bar];
                bool isSplitBar = bar == 14;
                int[] ch2 = isSplitBar ? bar14SecondHalf : ch;

                // 1. Hurdy-gurdy drone
                if (isSplitBar)
                {
                    RenderHurdyGurdyDrone(mix, barBeat + 0.0f, 2.0f, ch[0], 0.075f, secPerBeat);
                    RenderHurdyGurdyDrone(mix, barBeat + 0.0f, 2.0f, ch[1], 0.050f, secPerBeat);
                    RenderHurdyGurdyDrone(mix, barBeat + 2.0f, 2.0f, ch2[0], 0.075f, secPerBeat);
                    RenderHurdyGurdyDrone(mix, barBeat + 2.0f, 2.0f, ch2[1], 0.050f, secPerBeat);
                }
                else
                {
                    RenderHurdyGurdyDrone(mix, barBeat, 4.0f, ch[0], 0.075f, secPerBeat);
                    RenderHurdyGurdyDrone(mix, barBeat, 4.0f, ch[1], 0.050f, secPerBeat);
                }

                // 2. Bowed Bass Viol gallop
                RenderBassViol(mix, barBeat + 0.0f, 0.85f, ch[0], 0.22f, secPerBeat);
                RenderBassViol(mix, barBeat + 1.0f, 0.45f, ch[0], 0.22f, secPerBeat);
                RenderBassViol(mix, barBeat + 1.5f, 0.45f, ch[1], 0.22f, secPerBeat);
                RenderBassViol(mix, barBeat + 2.0f, 0.85f, ch2[0], 0.22f, secPerBeat);
                RenderBassViol(mix, barBeat + 3.0f, 0.45f, ch2[2], 0.22f, secPerBeat);
                RenderBassViol(mix, barBeat + 3.5f, 0.45f, ch2[1], 0.22f, secPerBeat);

                // 3. Galloping medieval lute / cittern ostinato (3-3-2 accent)
                for (int step = 0; step < 8; step++)
                {
                    int[] c = (isSplitBar && step >= 4) ? ch2 : ch;
                    int note = c[2];
                    if (step == 1 || step == 4 || step == 7) note = c[3];
                    else if (step == 2 || step == 5) note = c[2] + 7;
                    else if (step == 3) note = c[2] + 12;

                    float accent = (step == 0 || step == 3 || step == 6) ? 0.14f : 0.09f;
                    RenderLutePluck(mix, barBeat + step * 0.5f, 0.68f, note, accent, secPerBeat, rng);
                }

                // 4. Heraldic War Horn open-fifth swells
                if (bar >= 8 || bar % 2 == 0)
                {
                    float hornAmp = bar >= 8 ? 0.12f : 0.11f;
                    RenderWarHorn(mix, barBeat + 0.0f, 1.4f, ch[2], hornAmp, secPerBeat);
                    RenderWarHorn(mix, barBeat + 0.0f, 1.4f, ch[2] + 7, hornAmp * 0.85f, secPerBeat);
                    if (isSplitBar)
                    {
                        RenderWarHorn(mix, barBeat + 2.0f, 1.4f, ch2[2], hornAmp, secPerBeat);
                        RenderWarHorn(mix, barBeat + 2.0f, 1.4f, ch2[2] + 7, hornAmp * 0.85f, secPerBeat);
                    }
                }

                // 5. Deep calfskin nakers / siege war drums
                RenderWarDrum(mix, barBeat + 0.0f, 122f, 48f, 0.34f, secPerBeat, rng);
                RenderWarDrum(mix, barBeat + 0.75f, 108f, 50f, 0.20f, secPerBeat, rng);
                RenderWarDrum(mix, barBeat + 1.5f, 116f, 48f, 0.26f, secPerBeat, rng);
                RenderWarDrum(mix, barBeat + 2.0f, 126f, 48f, 0.32f, secPerBeat, rng);
                RenderWarDrum(mix, barBeat + 3.0f, 134f, 52f, 0.26f, secPerBeat, rng);

                // 6. Marching wooden field tabor
                RenderTaborDrum(mix, barBeat + 1.0f, 0.19f, secPerBeat, rng);
                RenderTaborDrum(mix, barBeat + 2.5f, 0.13f, secPerBeat, rng);
                RenderTaborDrum(mix, barBeat + 3.0f, 0.21f, secPerBeat, rng);
                RenderTaborDrum(mix, barBeat + 3.5f, 0.15f, secPerBeat, rng);

                if (bar % 4 == 3)
                {
                    RenderTaborDrum(mix, barBeat + 3.25f, 0.18f, secPerBeat, rng);
                    RenderTaborDrum(mix, barBeat + 3.5f, 0.22f, secPerBeat, rng);
                    RenderWarDrum(mix, barBeat + 3.75f, 138f, 54f, 0.30f, secPerBeat, rng);
                }

                // 7. Off-beat bronze timbrel
                float timbrelAmp = bar >= 8 ? 0.095f : 0.055f;
                RenderTimbrel(mix, barBeat + 0.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 1.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 2.5f, timbrelAmp, secPerBeat, rng);
                RenderTimbrel(mix, barBeat + 3.5f, timbrelAmp, secPerBeat, rng);
            }

            // 8. Solemn Castle Bronze Bell tolls
            RenderCastleBell(mix, 32.0f, 5.5f, 62, 0.15f, secPerBeat); // D4
            RenderCastleBell(mix, 48.0f, 5.0f, 67, 0.13f, secPerBeat); // G4
            RenderCastleBell(mix, 60.0f, 4.0f, 62, 0.15f, secPerBeat); // D4

            // 9. Heroic Medieval Battle Melody (War Horn + Shawm)
            NoteEvent[] melody =
            {
                // Phrase A
                // Bar 0 (Dm)
                new NoteEvent(0.0f, 1.5f, 74, 1.00f),
                new NoteEvent(1.5f, 0.5f, 77, 0.94f),
                new NoteEvent(2.0f, 1.0f, 81, 1.00f),
                new NoteEvent(3.0f, 0.5f, 79, 0.92f),
                new NoteEvent(3.5f, 0.5f, 77, 0.90f),

                // Bar 1 (Dm)
                new NoteEvent(4.0f, 1.5f, 81, 1.00f),
                new NoteEvent(5.5f, 0.5f, 79, 0.92f),
                new NoteEvent(6.0f, 1.0f, 77, 0.96f),
                new NoteEvent(7.0f, 1.0f, 74, 0.94f),

                // Bar 2 (C)
                new NoteEvent(8.0f, 1.5f, 79, 0.98f),
                new NoteEvent(9.5f, 0.5f, 81, 0.94f),
                new NoteEvent(10.0f, 1.0f, 79, 0.96f),
                new NoteEvent(11.0f, 0.5f, 76, 0.90f),
                new NoteEvent(11.5f, 0.5f, 72, 0.88f),

                // Bar 3 (Dm)
                new NoteEvent(12.0f, 2.0f, 74, 0.98f),
                new NoteEvent(14.0f, 1.0f, 77, 0.94f),
                new NoteEvent(15.0f, 1.0f, 81, 0.98f),

                // Bar 4 (Bb)
                new NoteEvent(16.0f, 1.5f, 82, 1.00f),
                new NoteEvent(17.5f, 0.5f, 81, 0.94f),
                new NoteEvent(18.0f, 1.0f, 82, 0.98f),
                new NoteEvent(19.0f, 1.0f, 86, 1.00f),

                // Bar 5 (C)
                new NoteEvent(20.0f, 1.5f, 84, 1.00f),
                new NoteEvent(21.5f, 0.5f, 82, 0.94f),
                new NoteEvent(22.0f, 1.0f, 81, 0.96f),
                new NoteEvent(23.0f, 1.0f, 79, 0.92f),

                // Bar 6 (Gm)
                new NoteEvent(24.0f, 1.0f, 79, 0.96f),
                new NoteEvent(25.0f, 0.5f, 81, 0.94f),
                new NoteEvent(25.5f, 0.5f, 82, 0.98f),
                new NoteEvent(26.0f, 1.0f, 86, 1.00f),
                new NoteEvent(27.0f, 1.0f, 82, 0.94f),

                // Bar 7 (A)
                new NoteEvent(28.0f, 2.0f, 81, 1.00f),
                new NoteEvent(30.0f, 0.5f, 76, 0.90f),
                new NoteEvent(30.5f, 0.5f, 79, 0.94f),
                new NoteEvent(31.0f, 1.0f, 81, 0.98f),

                // Phrase B: Climax
                // Bar 8 (Bb)
                new NoteEvent(32.0f, 1.5f, 82, 1.00f),
                new NoteEvent(33.5f, 0.5f, 81, 0.94f),
                new NoteEvent(34.0f, 1.0f, 82, 0.98f),
                new NoteEvent(35.0f, 1.0f, 86, 1.00f),

                // Bar 9 (C)
                new NoteEvent(36.0f, 1.5f, 84, 1.00f),
                new NoteEvent(37.5f, 0.5f, 81, 0.94f),
                new NoteEvent(38.0f, 1.0f, 79, 0.96f),
                new NoteEvent(39.0f, 1.0f, 84, 0.98f),

                // Bar 10 (Dm)
                new NoteEvent(40.0f, 1.0f, 86, 1.00f),
                new NoteEvent(41.0f, 0.5f, 84, 0.96f),
                new NoteEvent(41.5f, 0.5f, 81, 0.94f),
                new NoteEvent(42.0f, 1.0f, 86, 1.00f),
                new NoteEvent(43.0f, 1.0f, 89, 1.00f),

                // Bar 11 (F)
                new NoteEvent(44.0f, 2.0f, 84, 1.00f),
                new NoteEvent(46.0f, 1.0f, 81, 0.96f),
                new NoteEvent(47.0f, 1.0f, 77, 0.92f),

                // Bar 12 (Gm)
                new NoteEvent(48.0f, 1.0f, 79, 0.98f),
                new NoteEvent(49.0f, 0.5f, 81, 0.94f),
                new NoteEvent(49.5f, 0.5f, 82, 0.98f),
                new NoteEvent(50.0f, 1.0f, 86, 1.00f),
                new NoteEvent(51.0f, 1.0f, 82, 0.94f),

                // Bar 13 (Dm)
                new NoteEvent(52.0f, 1.5f, 81, 0.98f),
                new NoteEvent(53.5f, 0.5f, 79, 0.94f),
                new NoteEvent(54.0f, 1.0f, 77, 0.96f),
                new NoteEvent(55.0f, 1.0f, 74, 0.94f),

                // Bar 14 (C -> A)
                new NoteEvent(56.0f, 0.5f, 76, 0.94f),
                new NoteEvent(56.5f, 0.5f, 79, 0.96f),
                new NoteEvent(57.0f, 1.0f, 84, 1.00f),
                new NoteEvent(58.0f, 0.5f, 81, 0.98f),
                new NoteEvent(58.5f, 0.5f, 83, 0.98f),
                new NoteEvent(59.0f, 1.0f, 85, 1.00f),

                // Bar 15 (Dm)
                new NoteEvent(60.0f, 3.0f, 86, 1.00f),
                new NoteEvent(63.0f, 1.0f, 81, 0.96f),
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                if (n.Beat < 32f)
                {
                    RenderWarHorn(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.21f, secPerBeat);
                    RenderShawmLead(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.095f, secPerBeat);
                }
                else
                {
                    RenderWarHorn(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.18f, secPerBeat);
                    RenderShawmLead(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.16f, secPerBeat);
                    RenderWarHorn(mix, n.Beat, n.DurationBeats, n.Midi - 12, n.Velocity * 0.11f, secPerBeat);
                }
            }

            ApplyStoneHallReverb(mix, 0.071f, 0.131f, 0.211f, 0.16f);
            NormalizeAndSoftLimit(mix, 0.82f);

            var clip = AudioClip.Create("RelicFu_BattleTheme_MedievalSiege", totalSamples, 1, SampleRate, false);
            clip.SetData(mix, 0);
            return clip;
        }

        // =========================================================================
        // MEDIEVAL ACOUSTIC INSTRUMENT SYNTHESIZERS
        // =========================================================================

        private static void RenderLutePluck(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(durBeats * secPerBeat * SampleRate);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 5.0f);
                float w = 2f * Mathf.PI * freq * t;

                float raw = Mathf.Sin(w) * 0.56f
                          + Mathf.Sin(w * 2f) * 0.28f * Mathf.Exp(-t * 11f)
                          + Mathf.Sin(w * 3f) * 0.14f * Mathf.Exp(-t * 19f)
                          + Mathf.Sin(w * 4f) * 0.07f * Mathf.Exp(-t * 28f);

                float pickNoise = (t < 0.0025f && rng != null)
                    ? (float)(rng.NextDouble() * 2.0 - 1.0) * (1f - t / 0.0025f) * 0.14f
                    : 0f;
                float combined = raw + pickNoise;
                lp += 0.34f * (combined - lp);

                AddSample(mix, start + i, (combined * 0.62f + lp * 0.38f) * env * amp);
            }
        }

        private static void RenderLuteStrum(float[] mix, float startBeat, float durBeats, int midi0, int midi1, int midi2, float amp, float secPerBeat, System.Random rng)
        {
            float staggerBeats = 0.018f / secPerBeat;
            RenderLutePluck(mix, startBeat, durBeats, midi0, amp, secPerBeat, rng);
            RenderLutePluck(mix, startBeat + staggerBeats, durBeats, midi1, amp, secPerBeat, rng);
            RenderLutePluck(mix, startBeat + staggerBeats * 2f, durBeats, midi2, amp, secPerBeat, rng);
        }

        private static void RenderMedievalHarp(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(durBeats * secPerBeat * SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 2.8f);
                float w1 = 2f * Mathf.PI * freq * t;
                float w2 = 2f * Mathf.PI * (freq * 1.0022f) * t;

                float sample = (Mathf.Sin(w1) + Mathf.Sin(w2)) * 0.38f
                             + Mathf.Sin(w1 * 2f) * 0.26f * Mathf.Exp(-t * 7.5f)
                             + Mathf.Sin(w1 * 3f) * 0.11f * Mathf.Exp(-t * 14f);

                AddSample(mix, start + i, sample * env * amp);
            }
        }

        private static void RenderWoodenRecorder(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat, System.Random rng)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.07f) * SampleRate);
            float phase = 0f;
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.022f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.07f) : 1f;
                float sustain = Mathf.Lerp(1f, 0.80f, Mathf.Clamp01(t / Mathf.Max(0.15f, noteDur)));
                float env = attack * release * sustain;

                float vibDepth = Mathf.Clamp01((t - 0.12f) / 0.16f) * 0.0042f;
                float instFreq = freq * (1f + Mathf.Sin(2f * Mathf.PI * 5.4f * t) * vibDepth);
                phase += (2f * Mathf.PI * instFreq) / SampleRate;

                float tone = Mathf.Sin(phase) * 0.76f
                           + Mathf.Sin(phase * 2f) * 0.17f
                           + Mathf.Sin(phase * 3f) * 0.06f
                           + Mathf.Sin(phase * 4f) * 0.025f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.35f * (white - lp);
                hp += 0.12f * (lp - hp);
                float chiff = (lp - hp) * Mathf.Exp(-t * 42f) * 0.12f;

                AddSample(mix, start + i, (tone * env + chiff * release) * amp);
            }
        }

        private static void RenderHurdyGurdyDrone(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float totalSec = durBeats * secPerBeat;
            int count = Mathf.RoundToInt(totalSec * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.16f);
                float release = Mathf.Clamp01((totalSec - t) / 0.20f);
                float swell = 1f + 0.08f * Mathf.Sin((2f * Mathf.PI * t) / (2f * secPerBeat));
                float env = attack * release * swell;

                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 3.8f * t) * 0.002f;
                phase = (phase + (freq * vib) / SampleRate) % 1f;
                float w = 2f * Mathf.PI * phase;
                float saw = phase * 2f - 1f;
                float raw = saw * 0.48f + Mathf.Sin(w) * 0.38f + Mathf.Sin(w * 2f) * 0.14f;
                lp += 0.09f * (raw - lp);

                AddSample(mix, start + i, lp * env * amp);
            }
        }

        private static void RenderShawmLead(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.055f) * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.012f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.055f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.86f, Mathf.Clamp01(t / Mathf.Max(0.12f, noteDur)));

                float vibDepth = Mathf.Clamp01((t - 0.08f) / 0.12f) * 0.0055f;
                float instFreq = freq * (1f + Mathf.Sin(2f * Mathf.PI * 5.8f * t) * vibDepth);
                phase += (2f * Mathf.PI * instFreq) / SampleRate;

                float raw = Mathf.Sin(phase) * 0.48f
                          + Mathf.Sin(phase * 2f) * 0.30f
                          + Mathf.Sin(phase * 3f) * 0.22f
                          + Mathf.Sin(phase * 4f) * 0.12f
                          + Mathf.Sin(phase * 5f) * 0.07f
                          + Mathf.Sin(phase * 6f) * 0.04f;

                float alpha = 0.28f + 0.16f * Mathf.Exp(-t * 5f);
                lp += alpha * (raw - lp);

                AddSample(mix, start + i, (float)Math.Tanh(lp * 1.2) * env * amp);
            }
        }

        private static void RenderWarHorn(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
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
                float attack = Mathf.Clamp01(t / 0.022f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.075f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.84f, Mathf.Clamp01(t / Mathf.Max(0.14f, noteDur)));
                float bloom = Mathf.Clamp01(t / 0.03f) * (0.55f + 0.45f * Mathf.Exp(-t * 3.2f));

                float vib = 1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * Mathf.Clamp01((t - 0.10f) / 0.15f) * 0.0038f;
                p1 += (2f * Mathf.PI * freq * vib) / SampleRate;
                p2 += (2f * Mathf.PI * freq * 1.0025f * vib) / SampleRate;

                float fund = (Mathf.Sin(p1) + Mathf.Sin(p2)) * 0.28f;
                float sample = fund
                             + Mathf.Sin(p1 * 2f) * (0.26f + 0.10f * bloom)
                             + Mathf.Sin(p1 * 3f) * (0.14f + 0.08f * bloom)
                             + Mathf.Sin(p1 * 4f) * (0.06f * bloom)
                             + Mathf.Sin(p1 * 5f) * (0.03f * bloom);

                AddSample(mix, start + i, (float)Math.Tanh(sample * 1.15) * env * amp);
            }
        }

        private static void RenderBassViol(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float noteDur = durBeats * secPerBeat;
            int count = Mathf.RoundToInt((noteDur + 0.04f) * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.010f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.04f) : 1f;
                float env = attack * release * Mathf.Exp(-t * 2.6f);

                phase = (phase + freq / SampleRate) % 1f;
                float w = 2f * Mathf.PI * phase;
                float saw = phase * 2f - 1f;
                float raw = saw * 0.45f + Mathf.Sin(w) * 0.45f + Mathf.Sin(w * 2f) * 0.10f;

                float alpha = Mathf.Lerp(0.18f, 0.07f, Mathf.Clamp01(t / 0.12f));
                lp += alpha * (raw - lp);

                AddSample(mix, start + i, lp * env * amp);
            }
        }

        private static void RenderFrameDrum(float[] mix, float startBeat, bool isAccent, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            float dur = isAccent ? 0.19f : 0.10f;
            int count = Mathf.RoundToInt(dur * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float f = isAccent ? Mathf.Lerp(112f, 56f, Mathf.Clamp01(t / 0.07f)) : Mathf.Lerp(215f, 135f, Mathf.Clamp01(t / 0.04f));
                phase += (2f * Mathf.PI * f) / SampleRate;
                float skin = Mathf.Sin(phase) * Mathf.Exp(-t * (isAccent ? 18f : 34f));

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.22f * (white - lp);
                float tap = lp * Mathf.Exp(-t * 48f) * (isAccent ? 0.28f : 0.55f);

                AddSample(mix, start + i, (skin * 0.78f + tap) * Mathf.Clamp01(t / 0.003f) * amp);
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
                float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 42f);

                float jingles = Mathf.Sin(2f * Mathf.PI * 3100f * t) * 0.28f
                              + Mathf.Sin(2f * Mathf.PI * 4280f * t) * 0.24f
                              + Mathf.Sin(2f * Mathf.PI * 5620f * t) * 0.18f
                              + Mathf.Sin(2f * Mathf.PI * 6950f * t) * 0.12f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.72f * (white - lp);
                hp += 0.45f * (lp - hp);
                float shimmer = (lp - hp) * 0.60f;

                AddSample(mix, start + i, (jingles + shimmer) * env * amp);
            }
        }

        private static void RenderWarDrum(float[] mix, float startBeat, float startHz, float endHz, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.24f * SampleRate);
            float phase = 0f;
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(startHz, endHz, Mathf.Pow(Mathf.Clamp01(t / 0.085f), 0.7f));
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float body = (float)Math.Tanh(Mathf.Sin(phase) * 1.35f);

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.26f * (white - lp);
                float beater = lp * Mathf.Exp(-t * 62f) * 0.42f;

                AddSample(mix, start + i, (body * 0.88f + beater) * env * amp);
            }
        }

        private static void RenderTaborDrum(float[] mix, float startBeat, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.15f * SampleRate);
            float lp = 0f;
            float hp = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float shellFreq = Mathf.Lerp(205f, 138f, Mathf.Clamp01(t / 0.045f));
                phase += (2f * Mathf.PI * shellFreq) / SampleRate;
                float shell = Mathf.Sin(phase) * Mathf.Exp(-t * 24f) * 0.62f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.48f * (white - lp);
                hp += 0.16f * (lp - hp);
                float gutBuzz = (lp - hp) * Mathf.Exp(-t * 26f) * 0.72f;

                AddSample(mix, start + i, (shell + gutBuzz) * Mathf.Clamp01(t / 0.002f) * amp);
            }
        }

        private static void RenderCastleBell(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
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

        private static void ApplyStoneHallReverb(float[] mix, float delaySecA, float delaySecB, float delaySecC, float wet)
        {
            int n = mix.Length;
            int dA = Mathf.RoundToInt(delaySecA * SampleRate);
            int dB = Mathf.RoundToInt(delaySecB * SampleRate);
            int dC = Mathf.RoundToInt(delaySecC * SampleRate);
            float[] dry = (float[])mix.Clone();

            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                int iA = (i - dA + n) % n;
                int iB = (i - dB + n) % n;
                int iC = (i - dC + n) % n;
                float tap = dry[iA] * 0.50f + dry[iB] * 0.32f + dry[iC] * 0.18f;
                lp += 0.24f * (tap - lp);
                mix[i] = dry[i] * (1f - wet * 0.36f) + lp * wet;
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
