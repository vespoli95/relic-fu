using System;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Core
{
    /// <summary>
    /// Procedural 44.1 kHz fantasy soundtrack engine with two seamlessly looping themes:
    /// 1. Cute Zelda-inspired village/meadow theme (D Major ocarina, harp arpeggios, fairy bells, pizzicato bass) for Lobby & menus.
    /// 2. Intense Zelda-inspired heroic battle theme (D Minor soaring horn/flute, galloping lute ostinato, war drums) during matches.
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

        private float _battleBlend; // 0 = cute lobby theme, 1 = intense battle theme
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

            _lobbyClip = ComposeCuteZeldaLobbyTheme();
            _battleClip = ComposeIntenseBattleTheme();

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
                // Start intense battle track cleanly on the downbeat when a match begins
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

        // =========================================================================
        // TRACK 1: CUTE ZELDA-LIKE LOBBY THEME ("Meadow of Relics")
        // Key: D Major | Tempo: 118 BPM | 16 Bars (64 Beats) seamless loop
        // =========================================================================
        private static AudioClip ComposeCuteZeldaLobbyTheme()
        {
            const float bpm = 118f;
            const int totalBeats = 64;
            float secPerBeat = 60f / bpm;
            int totalSamples = Mathf.RoundToInt(totalBeats * secPerBeat * SampleRate);
            float[] mix = new float[totalSamples];

            // 16-bar storybook progression (4 beats per chord):
            // D(62), A(57), Bm(59), F#m(54), G(55), D(62), Em(52), A7(57)
            // G(55), A(57), F#m(54), Bm(59), G(55), D(62), A7(57), D(62)
            int[][] chords =
            {
                new[] { 50, 57, 62, 66 }, // D
                new[] { 45, 52, 57, 61 }, // A
                new[] { 47, 54, 59, 62 }, // Bm
                new[] { 42, 49, 54, 57 }, // F#m
                new[] { 43, 50, 55, 59 }, // G
                new[] { 50, 57, 62, 66 }, // D
                new[] { 40, 47, 52, 55 }, // Em
                new[] { 45, 52, 55, 61 }, // A7

                new[] { 43, 50, 55, 59 }, // G
                new[] { 45, 52, 57, 61 }, // A
                new[] { 42, 49, 54, 57 }, // F#m
                new[] { 47, 54, 59, 62 }, // Bm
                new[] { 43, 50, 55, 59 }, // G
                new[] { 50, 57, 62, 66 }, // D
                new[] { 45, 52, 55, 61 }, // A7
                new[] { 50, 57, 62, 66 }, // D
            };

            // 1. Rippling Harp Arpeggios + Bouncy Pizzicato Bass + Fairy Bells
            int[] arpOrder = { 0, 1, 2, 3, 2, 1, 2, 3 };
            for (int bar = 0; bar < 16; bar++)
            {
                float barBeat = bar * 4f;
                int[] ch = chords[bar];

                // Bouncy pizzicato bass on beats 1 and 3 (root, then fifth)
                RenderPizzicatoBass(mix, barBeat, 1.4f, ch[0] - 12, 0.24f, secPerBeat);
                RenderPizzicatoBass(mix, barBeat + 2.0f, 1.2f, ch[1] - 12, 0.20f, secPerBeat);

                // Rippling 8th-note harp arpeggio
                for (int step = 0; step < 8; step++)
                {
                    int note = ch[arpOrder[step]] + (step == 7 ? 12 : 0);
                    float vel = (step % 2 == 0) ? 0.14f : 0.105f;
                    RenderHarpPluck(mix, barBeat + step * 0.5f, 1.35f, note, vel, secPerBeat);
                }

                // Delicate fairy bell sparkle on downbeats of odd bars
                if (bar % 2 == 0)
                {
                    RenderFairyBell(mix, barBeat, 2.2f, ch[3] + 12, 0.085f, secPerBeat);
                }
                else
                {
                    RenderFairyBell(mix, barBeat + 2.0f, 1.8f, ch[2] + 12, 0.065f, secPerBeat);
                }
            }

            // 2. Cute, Memorable Zelda-Style Ocarina Lead Melody (D Major)
            // D5=74, E5=76, F#5=78, G5=79, A5=81, B5=83, C#6=85, D6=86
            NoteEvent[] melody =
            {
                // Bar 1 (D)
                new NoteEvent(0.0f, 1.0f, 74, 0.92f),  // D5
                new NoteEvent(1.0f, 0.5f, 78, 0.90f),  // F#5
                new NoteEvent(1.5f, 0.5f, 81, 0.98f),  // A5
                new NoteEvent(2.0f, 1.25f, 86, 1.00f), // D6
                new NoteEvent(3.25f, 0.75f, 85, 0.88f),// C#6

                // Bar 2 (A)
                new NoteEvent(4.0f, 1.0f, 81, 0.94f),  // A5
                new NoteEvent(5.0f, 0.5f, 76, 0.86f),  // E5
                new NoteEvent(5.5f, 0.5f, 78, 0.90f),  // F#5
                new NoteEvent(6.0f, 1.5f, 76, 0.88f),  // E5

                // Bar 3 (Bm)
                new NoteEvent(8.0f, 0.75f, 78, 0.92f), // F#5
                new NoteEvent(8.75f, 0.25f, 79, 0.85f),// G5
                new NoteEvent(9.0f, 1.0f, 81, 0.96f),  // A5
                new NoteEvent(10.0f, 1.0f, 83, 1.00f), // B5
                new NoteEvent(11.0f, 1.0f, 78, 0.90f), // F#5

                // Bar 4 (F#m)
                new NoteEvent(12.0f, 2.0f, 81, 0.94f), // A5
                new NoteEvent(14.0f, 1.0f, 78, 0.85f), // F#5
                new NoteEvent(15.0f, 1.0f, 76, 0.82f), // E5

                // Bar 5 (G)
                new NoteEvent(16.0f, 1.0f, 79, 0.95f), // G5
                new NoteEvent(17.0f, 0.5f, 83, 0.92f), // B5
                new NoteEvent(17.5f, 0.5f, 86, 1.00f), // D6
                new NoteEvent(18.0f, 1.0f, 83, 0.94f), // B5
                new NoteEvent(19.0f, 1.0f, 79, 0.88f), // G5

                // Bar 6 (D)
                new NoteEvent(20.0f, 1.5f, 78, 0.94f), // F#5
                new NoteEvent(21.5f, 0.5f, 74, 0.86f), // D5
                new NoteEvent(22.0f, 1.5f, 81, 0.92f), // A5

                // Bar 7 (Em)
                new NoteEvent(24.0f, 0.75f, 79, 0.92f),// G5
                new NoteEvent(24.75f, 0.25f, 78, 0.86f),// F#5
                new NoteEvent(25.0f, 1.0f, 76, 0.90f), // E5
                new NoteEvent(26.0f, 1.0f, 79, 0.94f), // G5
                new NoteEvent(27.0f, 1.0f, 83, 0.96f), // B5

                // Bar 8 (A7)
                new NoteEvent(28.0f, 2.5f, 81, 0.96f), // A5
                new NoteEvent(30.5f, 0.5f, 78, 0.84f), // F#5
                new NoteEvent(31.0f, 0.5f, 79, 0.86f), // G5
                new NoteEvent(31.5f, 0.5f, 81, 0.90f), // A5

                // Phrase B (Bars 9-16): Playful skipping adventure motif
                // Bar 9 (G)
                new NoteEvent(32.0f, 1.0f, 83, 0.98f), // B5
                new NoteEvent(33.0f, 0.5f, 86, 1.00f), // D6
                new NoteEvent(33.5f, 0.5f, 83, 0.92f), // B5
                new NoteEvent(34.0f, 1.0f, 79, 0.92f), // G5
                new NoteEvent(35.0f, 1.0f, 83, 0.94f), // B5

                // Bar 10 (A)
                new NoteEvent(36.0f, 1.0f, 85, 0.98f), // C#6
                new NoteEvent(37.0f, 0.5f, 81, 0.90f), // A5
                new NoteEvent(37.5f, 0.5f, 76, 0.88f), // E5
                new NoteEvent(38.0f, 1.5f, 81, 0.94f), // A5

                // Bar 11 (F#m)
                new NoteEvent(40.0f, 1.0f, 81, 0.95f), // A5
                new NoteEvent(41.0f, 0.5f, 85, 0.94f), // C#6
                new NoteEvent(41.5f, 0.5f, 81, 0.90f), // A5
                new NoteEvent(42.0f, 1.0f, 78, 0.92f), // F#5
                new NoteEvent(43.0f, 1.0f, 81, 0.90f), // A5

                // Bar 12 (Bm)
                new NoteEvent(44.0f, 1.5f, 83, 0.98f), // B5
                new NoteEvent(45.5f, 0.5f, 81, 0.90f), // A5
                new NoteEvent(46.0f, 1.5f, 78, 0.92f), // F#5

                // Bar 13 (G)
                new NoteEvent(48.0f, 0.5f, 79, 0.92f), // G5
                new NoteEvent(48.5f, 0.5f, 81, 0.94f), // A5
                new NoteEvent(49.0f, 1.0f, 83, 0.98f), // B5
                new NoteEvent(50.0f, 1.0f, 86, 1.00f), // D6
                new NoteEvent(51.0f, 1.0f, 83, 0.94f), // B5

                // Bar 14 (D)
                new NoteEvent(52.0f, 1.0f, 81, 0.95f), // A5
                new NoteEvent(53.0f, 1.0f, 78, 0.92f), // F#5
                new NoteEvent(54.0f, 1.5f, 74, 0.90f), // D5

                // Bar 15 (A7)
                new NoteEvent(56.0f, 0.75f, 76, 0.92f),// E5
                new NoteEvent(56.75f, 0.25f, 78, 0.88f),// F#5
                new NoteEvent(57.0f, 1.0f, 79, 0.94f), // G5
                new NoteEvent(58.0f, 1.0f, 81, 0.96f), // A5
                new NoteEvent(59.0f, 1.0f, 76, 0.90f), // E5

                // Bar 16 (D - cozy resolve)
                new NoteEvent(60.0f, 3.2f, 74, 0.96f), // D5
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                RenderOcarinaNote(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.27f, secPerBeat);
            }

            ApplyWarmChamberReverb(mix, 0.17f, 0.27f, 0.18f);
            NormalizeAndSoftLimit(mix, 0.78f);

            var clip = AudioClip.Create("RelicFu_LobbyTheme_Meadow", totalSamples, 1, SampleRate, false);
            clip.SetData(mix, 0);
            return clip;
        }

        // =========================================================================
        // TRACK 2: INTENSE ZELDA-LIKE BATTLE THEME ("Trial of the Sunstone")
        // Key: D Minor / Dorian | Tempo: 148 BPM | 16 Bars (64 Beats) seamless loop
        // =========================================================================
        private static AudioClip ComposeIntenseBattleTheme()
        {
            const float bpm = 148f;
            const int totalBeats = 64;
            float secPerBeat = 60f / bpm;
            int totalSamples = Mathf.RoundToInt(totalBeats * secPerBeat * SampleRate);
            float[] mix = new float[totalSamples];

            // Dramatic heroic D minor progression:
            // Dm, C, Bb, A7 | Dm, F, Gm, A7 | Bb, C, Dm, F | Gm, Dm, A7, Dm
            int[][] chords =
            {
                new[] { 50, 53, 57, 62 }, // Dm
                new[] { 48, 52, 55, 60 }, // C
                new[] { 46, 50, 53, 58 }, // Bb
                new[] { 45, 49, 55, 57 }, // A7

                new[] { 50, 53, 57, 62 }, // Dm
                new[] { 53, 57, 60, 65 }, // F
                new[] { 43, 50, 55, 58 }, // Gm
                new[] { 45, 49, 55, 57 }, // A7

                new[] { 46, 50, 53, 58 }, // Bb
                new[] { 48, 52, 55, 60 }, // C
                new[] { 50, 53, 57, 62 }, // Dm
                new[] { 53, 57, 60, 65 }, // F

                new[] { 43, 50, 55, 58 }, // Gm
                new[] { 50, 53, 57, 62 }, // Dm
                new[] { 45, 49, 55, 57 }, // A7
                new[] { 50, 53, 57, 62 }, // Dm
            };

            var shakerRng = new System.Random(777);

            // 1. Driving Bass + Galloping String Ostinato + War Drums & Percussion
            int[] gallop = { 0, 2, 1, 3, 2, 3, 1, 2 };
            for (int bar = 0; bar < 16; bar++)
            {
                float barBeat = bar * 4f;
                int[] ch = chords[bar];

                // Driving octave bassline (beats 1, 2, 3, 3.5, 4)
                RenderPizzicatoBass(mix, barBeat + 0.0f, 0.85f, ch[0] - 12, 0.30f, secPerBeat);
                RenderPizzicatoBass(mix, barBeat + 1.0f, 0.70f, ch[0], 0.22f, secPerBeat);
                RenderPizzicatoBass(mix, barBeat + 2.0f, 0.85f, ch[0] - 12, 0.28f, secPerBeat);
                RenderPizzicatoBass(mix, barBeat + 3.0f, 0.45f, ch[0], 0.22f, secPerBeat);
                RenderPizzicatoBass(mix, barBeat + 3.5f, 0.45f, ch[1] - 12, 0.24f, secPerBeat);

                // Galloping 8th-note medieval lute/string ostinato
                for (int step = 0; step < 8; step++)
                {
                    int n = ch[gallop[step]];
                    float accent = (step == 0 || step == 3 || step == 6) ? 0.145f : 0.095f;
                    RenderHarpPluck(mix, barBeat + step * 0.5f, 0.65f, n, accent, secPerBeat);
                }

                // Medieval War Drum (Timpani / Bodhran) pattern
                RenderBattleDrum(mix, barBeat + 0.0f, 118f, 0.34f, secPerBeat);
                RenderBattleDrum(mix, barBeat + 1.5f, 98f, 0.22f, secPerBeat);
                RenderBattleDrum(mix, barBeat + 2.0f, 112f, 0.30f, secPerBeat);
                RenderBattleDrum(mix, barBeat + 3.0f, 132f, 0.26f, secPerBeat);
                if (bar % 4 == 3)
                {
                    // Dramatic fill roll into next phrase!
                    RenderBattleDrum(mix, barBeat + 3.25f, 124f, 0.22f, secPerBeat);
                    RenderBattleDrum(mix, barBeat + 3.5f, 114f, 0.26f, secPerBeat);
                    RenderBattleDrum(mix, barBeat + 3.75f, 102f, 0.30f, secPerBeat);
                }

                // Crisp tambourine / shaker pulses on off-beats
                for (int step = 0; step < 8; step++)
                {
                    float vel = (step % 2 == 1) ? 0.10f : 0.045f;
                    RenderShakerHit(mix, barBeat + step * 0.5f, vel, secPerBeat, shakerRng);
                }
            }

            // 2. Heroic Soaring Battle Melody (D Minor: D5=74, E5=76, F5=77, G5=79, A5=81, Bb5=82, C6=84, D6=86)
            NoteEvent[] melody =
            {
                // Bar 1 (Dm) - Bold call to arms!
                new NoteEvent(0.0f, 1.5f, 74, 1.00f),  // D5
                new NoteEvent(1.5f, 0.5f, 77, 0.92f),  // F5
                new NoteEvent(2.0f, 1.0f, 81, 1.00f),  // A5
                new NoteEvent(3.0f, 0.5f, 86, 1.00f),  // D6
                new NoteEvent(3.5f, 0.5f, 84, 0.94f),  // C6

                // Bar 2 (C)
                new NoteEvent(4.0f, 1.5f, 84, 0.98f),  // C6
                new NoteEvent(5.5f, 0.5f, 82, 0.90f),  // Bb5
                new NoteEvent(6.0f, 1.0f, 81, 0.96f),  // A5
                new NoteEvent(7.0f, 1.0f, 79, 0.92f),  // G5

                // Bar 3 (Bb)
                new NoteEvent(8.0f, 1.0f, 77, 0.96f),  // F5
                new NoteEvent(9.0f, 0.5f, 79, 0.92f),  // G5
                new NoteEvent(9.5f, 0.5f, 81, 0.96f),  // A5
                new NoteEvent(10.0f, 1.0f, 82, 1.00f), // Bb5
                new NoteEvent(11.0f, 1.0f, 77, 0.92f), // F5

                // Bar 4 (A7)
                new NoteEvent(12.0f, 2.0f, 81, 1.00f), // A5
                new NoteEvent(14.0f, 1.0f, 79, 0.90f), // G5
                new NoteEvent(15.0f, 1.0f, 76, 0.92f), // E5

                // Bar 5 (Dm)
                new NoteEvent(16.0f, 1.0f, 74, 0.98f), // D5
                new NoteEvent(17.0f, 0.5f, 76, 0.90f), // E5
                new NoteEvent(17.5f, 0.5f, 77, 0.94f), // F5
                new NoteEvent(18.0f, 1.0f, 81, 1.00f), // A5
                new NoteEvent(19.0f, 1.0f, 86, 1.00f), // D6

                // Bar 6 (F)
                new NoteEvent(20.0f, 1.5f, 84, 0.98f), // C6
                new NoteEvent(21.5f, 0.5f, 81, 0.92f), // A5
                new NoteEvent(22.0f, 2.0f, 77, 0.96f), // F5

                // Bar 7 (Gm)
                new NoteEvent(24.0f, 1.0f, 79, 0.96f), // G5
                new NoteEvent(25.0f, 0.5f, 81, 0.94f), // A5
                new NoteEvent(25.5f, 0.5f, 82, 0.98f), // Bb5
                new NoteEvent(26.0f, 1.0f, 86, 1.00f), // D6
                new NoteEvent(27.0f, 1.0f, 82, 0.94f), // Bb5

                // Bar 8 (A7)
                new NoteEvent(28.0f, 2.5f, 81, 1.00f), // A5
                new NoteEvent(30.5f, 0.5f, 79, 0.90f), // G5
                new NoteEvent(31.0f, 0.5f, 81, 0.92f), // A5
                new NoteEvent(31.5f, 0.5f, 82, 0.95f), // Bb5

                // Phrase B (Bars 9-16): Soaring heroic climax!
                // Bar 9 (Bb)
                new NoteEvent(32.0f, 1.5f, 82, 1.00f), // Bb5
                new NoteEvent(33.5f, 0.5f, 81, 0.94f), // A5
                new NoteEvent(34.0f, 1.0f, 82, 0.98f), // Bb5
                new NoteEvent(35.0f, 1.0f, 86, 1.00f), // D6

                // Bar 10 (C)
                new NoteEvent(36.0f, 1.5f, 84, 1.00f), // C6
                new NoteEvent(37.5f, 0.5f, 82, 0.92f), // Bb5
                new NoteEvent(38.0f, 2.0f, 79, 0.96f), // G5

                // Bar 11 (Dm)
                new NoteEvent(40.0f, 1.0f, 81, 1.00f), // A5
                new NoteEvent(41.0f, 0.5f, 86, 1.00f), // D6
                new NoteEvent(41.5f, 0.5f, 84, 0.96f), // C6
                new NoteEvent(42.0f, 1.0f, 86, 1.00f), // D6
                new NoteEvent(43.0f, 1.0f, 89, 1.00f), // F6

                // Bar 12 (F)
                new NoteEvent(44.0f, 2.0f, 88, 1.00f), // E6 -> resolves cleanly to C6!
                new NoteEvent(46.0f, 1.0f, 84, 0.96f), // C6
                new NoteEvent(47.0f, 1.0f, 81, 0.92f), // A5

                // Bar 13 (Gm)
                new NoteEvent(48.0f, 1.0f, 82, 0.98f), // Bb5
                new NoteEvent(49.0f, 0.5f, 81, 0.94f), // A5
                new NoteEvent(49.5f, 0.5f, 79, 0.92f), // G5
                new NoteEvent(50.0f, 1.0f, 82, 0.98f), // Bb5
                new NoteEvent(51.0f, 1.0f, 86, 1.00f), // D6

                // Bar 14 (Dm)
                new NoteEvent(52.0f, 1.5f, 81, 0.98f), // A5
                new NoteEvent(53.5f, 0.5f, 77, 0.92f), // F5
                new NoteEvent(54.0f, 2.0f, 74, 0.96f), // D5

                // Bar 15 (A7)
                new NoteEvent(56.0f, 0.5f, 76, 0.92f), // E5
                new NoteEvent(56.5f, 0.5f, 77, 0.94f), // F5
                new NoteEvent(57.0f, 1.0f, 79, 0.96f), // G5
                new NoteEvent(58.0f, 1.0f, 81, 1.00f), // A5
                new NoteEvent(59.0f, 1.0f, 85, 1.00f), // C#6 (leading tone!)

                // Bar 16 (Dm - triumphant loop turnaround)
                new NoteEvent(60.0f, 3.2f, 86, 1.00f), // D6
            };

            for (int i = 0; i < melody.Length; i++)
            {
                var n = melody[i];
                // Main heroic horn/flute voice + subtle octave-down harmony on climactic phrase B
                RenderHeroicLeadNote(mix, n.Beat, n.DurationBeats, n.Midi, n.Velocity * 0.25f, secPerBeat);
                if (n.Beat >= 32f)
                {
                    RenderOcarinaNote(mix, n.Beat, n.DurationBeats, n.Midi - 12, n.Velocity * 0.11f, secPerBeat);
                }
            }

            ApplyWarmChamberReverb(mix, 0.14f, 0.23f, 0.15f);
            NormalizeAndSoftLimit(mix, 0.84f);

            var clip = AudioClip.Create("RelicFu_BattleTheme_Sunstone", totalSamples, 1, SampleRate, false);
            clip.SetData(mix, 0);
            return clip;
        }

        // =========================================================================
        // WARM ACOUSTIC INSTRUMENT SYNTHESIZERS
        // =========================================================================

        private static void RenderOcarinaNote(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt((durBeats * secPerBeat + 0.08f) * SampleRate);
            float noteDur = durBeats * secPerBeat;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.028f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.08f) : 1f;
                float sustain = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(t / Mathf.Max(0.15f, noteDur)));
                float env = attack * release * sustain;

                // Gentle woodland ocarina vibrato swelling in slightly after attack
                float vibDepth = Mathf.Clamp01((t - 0.10f) / 0.18f) * 0.0045f;
                float instFreq = freq * (1f + Mathf.Sin(2f * Mathf.PI * 5.2f * t) * vibDepth);
                phase += (2f * Mathf.PI * instFreq) / SampleRate;

                float sample = Mathf.Sin(phase) * 0.86f
                             + Mathf.Sin(phase * 2f) * 0.11f
                             + Mathf.Sin(phase * 3f) * 0.03f;

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderHeroicLeadNote(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            if (amp <= 0.0001f) return;
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt((durBeats * secPerBeat + 0.06f) * SampleRate);
            float noteDur = durBeats * secPerBeat;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.018f);
                float release = t > noteDur ? Mathf.Clamp01(1f - (t - noteDur) / 0.06f) : 1f;
                float env = attack * release * Mathf.Lerp(1f, 0.82f, Mathf.Clamp01(t / Mathf.Max(0.12f, noteDur)));

                float vibDepth = Mathf.Clamp01((t - 0.12f) / 0.15f) * 0.0055f;
                float instFreq = freq * (1f + Mathf.Sin(2f * Mathf.PI * 5.8f * t) * vibDepth);
                phase += (2f * Mathf.PI * instFreq) / SampleRate;

                // Warm heroic French horn / strings blend (rich overtones that mellow smoothly)
                float bright = Mathf.Exp(-t * 3.5f);
                float sample = Mathf.Sin(phase) * 0.62f
                             + Mathf.Sin(phase * 2f) * (0.24f + 0.08f * bright)
                             + Mathf.Sin(phase * 3f) * (0.10f + 0.06f * bright)
                             + Mathf.Sin(phase * 4f) * (0.04f * bright);

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderHarpPluck(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt((durBeats * secPerBeat) * SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.005f);
                float env = attack * Mathf.Exp(-t * 4.2f);
                float h2 = Mathf.Exp(-t * 9.5f);
                float h3 = Mathf.Exp(-t * 16f);

                float w = 2f * Mathf.PI * freq * t;
                float sample = Mathf.Sin(w) * 0.72f
                             + Mathf.Sin(w * 2f) * 0.24f * h2
                             + Mathf.Sin(w * 3f) * 0.10f * h3;

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderFairyBell(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt((durBeats * secPerBeat) * SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.004f);
                float env = attack * Mathf.Exp(-t * 3.4f);
                float w = 2f * Mathf.PI * freq * t;
                float sample = Mathf.Sin(w) * 0.80f + Mathf.Sin(w * 2.0f) * 0.20f * Mathf.Exp(-t * 8f);

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderPizzicatoBass(float[] mix, float startBeat, float durBeats, int midi, float amp, float secPerBeat)
        {
            float freq = MidiToFreq(midi);
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt((durBeats * secPerBeat) * SampleRate);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.007f);
                float env = attack * Mathf.Exp(-t * 5.2f);
                float w = 2f * Mathf.PI * freq * t;
                float sample = Mathf.Sin(w) * 0.84f + Mathf.Sin(w * 2f) * 0.16f * Mathf.Exp(-t * 11f);

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderBattleDrum(float[] mix, float startBeat, float startHz, float amp, float secPerBeat)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.24f * SampleRate);
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float attack = Mathf.Clamp01(t / 0.003f);
                float env = attack * Mathf.Exp(-t * 15f);
                float freq = Mathf.Lerp(startHz, 50f, Mathf.Clamp01(t / 0.09f));
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float sample = Mathf.Sin(phase);

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += sample * env * amp;
            }
        }

        private static void RenderShakerHit(float[] mix, float startBeat, float amp, float secPerBeat, System.Random rng)
        {
            int start = Mathf.RoundToInt(startBeat * secPerBeat * SampleRate);
            int count = Mathf.RoundToInt(0.055f * SampleRate);
            float lp = 0f;
            float hp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.55f * (white - lp);
                hp += 0.22f * (lp - hp);
                float crisp = lp - hp;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 65f);

                int idx = (start + i) % mix.Length;
                if (idx < 0) idx += mix.Length;
                mix[idx] += crisp * env * amp;
            }
        }

        private static void ApplyWarmChamberReverb(float[] mix, float delaySecA, float delaySecB, float wet)
        {
            int n = mix.Length;
            int dA = Mathf.RoundToInt(delaySecA * SampleRate);
            int dB = Mathf.RoundToInt(delaySecB * SampleRate);
            float[] dry = (float[])mix.Clone();

            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                int iA = (i - dA + n) % n;
                int iB = (i - dB + n) % n;
                float tap = dry[iA] * 0.62f + dry[iB] * 0.38f;
                lp += 0.28f * (tap - lp);
                mix[i] = dry[i] * (1f - wet * 0.4f) + lp * wet;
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
