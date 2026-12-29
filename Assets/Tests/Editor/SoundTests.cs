using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    public class SoundTests : GameTest
    {
        protected override bool WithMusic => true;
        protected override bool StartsOnTitle => true;

        private float[] _lobbyWritten, _battleWritten;

        /// <summary>The game composes on other threads. The coverage tool only counts code that first ran on this one, so this has to come before the game.</summary>
        [OneTimeSetUp]
        public void Compose()
        {
            _lobbyWritten = MusicPlayer.ComposeMedievalTavernLobbyTheme();
            _battleWritten = MusicPlayer.ComposeMedievalSiegeBattleTheme();
        }

        private static (float peak, float loudness) Measure(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            float peak = 0, sum = 0;
            foreach (float s in samples)
            {
                Assert.IsFalse(float.IsNaN(s) || float.IsInfinity(s), clip.name + " is damaged");
                peak = Mathf.Max(peak, Mathf.Abs(s));
                sum += s * s;
            }
            return (peak, Mathf.Sqrt(sum / samples.Length));
        }

        [UnityTest] public IEnumerator ThemesAndEffectsAreAudibleAndFollowTheMatch() => Play(Sounds());
        private IEnumerator Sounds()
        {
            var music = MusicPlayer.Instance;
            var title = Get<AudioSource>(music, "_titleSource");
            var lobby = Get<AudioSource>(music, "_lobbySource");
            var battle = Get<AudioSource>(music, "_battleSource");
            Time.captureDeltaTime = 0; // They are composed in real time.
            yield return Until(() => lobby.clip != null && battle.clip != null, "the themes were never finished", 60);
            Time.captureDeltaTime = 1f / 30f;
            foreach (var (theme, written) in new[] { (lobby.clip, _lobbyWritten), (battle.clip, _battleWritten) })
            {
                var played = new float[theme.samples];
                theme.GetData(played, 0);
                Assert.AreEqual(written.Length, played.Length, theme.name);
                float off = 0;
                for (int i = 0; i < written.Length; i++) off = Mathf.Max(off, Mathf.Abs(written[i] - played[i]));
                Assert.Less(off, .001f, theme.name + " came out differently on another thread");
                var (peak, loudness) = Measure(theme);
                Assert.That(peak, Is.InRange(.1f, 1f), theme.name);
                Assert.Greater(loudness, .01f, theme.name);
            }

            // What a player hears: a recorded take, or the generated sound.
            foreach (SfxType type in System.Enum.GetValues(typeof(SfxType)))
            {
                var clip = SoundFX.Instance.ClipFor(type);
                Assert.IsNotNull(clip, type + " has no sound");
                // Unity keeps the horns compressed, so they can't be measured.
                if (type != SfxType.BattleHorns) Assert.Greater(Measure(clip).peak, .02f, type + " is silent");
            }
            var voices = Get<List<AudioSource>>(SoundFX.Instance, "_voices");
            string Heard(System.Action play)
            {
                foreach (var voice in voices) voice.clip = null;
                play();
                return voices.Find(voice => voice.clip != null)?.clip.name;
            }
            foreach (var def in ClassCatalog.All)
                StringAssert.EndsWith("Death", Heard(() => SoundFX.Voice(def.Id, "Death", 3)), def.Id + " falls in silence");
            Assert.IsNull(Heard(() => SoundFX.Voice(ClassId.Templar, "Attack", 0)), "a new voice should wait for the last one");
            Assert.IsNotNull(Heard(() => SoundFX.Play(SfxType.Kill)));
            PersonalSettings.Current.effectsVolume = 0;
            Assert.IsNull(Heard(() => SoundFX.Play(SfxType.Clash)), "muted, but it still plays");
            PersonalSettings.Current.effectsVolume = 1;
            Assert.IsNotNull(Heard(SoundFX.Sample), "the effects slider plays no example");

            // Title, then lobby, then battle, then back to the lobby.
            yield return Frames(3);
            Assert.IsTrue(title.volume > 0 && lobby.volume < .01f);
            float loud = title.volume;
            PersonalSettings.Current.musicVolume /= 2;
            yield return Frames(2);
            Assert.AreEqual(loud / 2, title.volume, .02f, "the music slider did not halve the music");
            Match.OpenLobby();
            yield return Until(() => lobby.volume > 0 && title.clip == null, "the lobby theme did not take over", 8);
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            yield return Until(() => battle.volume > 0 && lobby.volume < .001f, "the battle theme did not take over", 8);
            Match.ReturnToLobby();
            yield return Until(() => lobby.volume > 0 && battle.volume < .001f, "the lobby theme did not come back", 8);
        }
    }
}
