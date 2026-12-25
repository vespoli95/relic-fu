using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicFu.Classes;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicFu.Tests
{
    public class SoundTests : GameTest
    {
        protected override bool WithMusic => true;
        protected override bool StartsOnTitle => true;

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

        [UnityTest] public IEnumerator EveryThemeAndEffectIsAudibleAndDoesNotClip() => Play(Sounds());
        private IEnumerator Sounds()
        {
            var music = MusicPlayer.Instance;
            foreach (string theme in new[] { "_lobbyClip", "_battleClip" })
            {
                var (peak, loudness) = Measure(Get<AudioClip>(music, theme));
                Assert.That(peak, Is.InRange(.1f, 1f), theme);
                Assert.Greater(loudness, .01f, theme);
            }
            var clips = Get<Dictionary<SfxType, AudioClip>>(SoundFX.Instance, "_clips");
            foreach (SfxType type in System.Enum.GetValues(typeof(SfxType)))
            {
                Assert.IsTrue(clips.TryGetValue(type, out var clip) && clip != null, type + " has no sound");
                // The horns are a recording that Unity keeps compressed.
                if (type != SfxType.BattleHorns) Assert.That(Measure(clip).peak, Is.InRange(.02f, 1f), type.ToString());
                SoundFX.Play(type);
            }
            foreach (var def in ClassCatalog.All)
                foreach (string action in new[] { "Attack", "Death", "Victory" }) SoundFX.Voice(def.Id, action, 3);
            SoundFX.Voice(ClassId.Templar, "Nothing", 0);
            Config.audio.masterVolume = 0;
            SoundFX.Play(SfxType.Kill);
            Config.audio.masterVolume = .8f;

            // Title, then lobby, then battle, then back to the lobby.
            var title = Get<AudioSource>(music, "_titleSource");
            var lobby = Get<AudioSource>(music, "_lobbySource");
            var battle = Get<AudioSource>(music, "_battleSource");
            yield return Frames(3);
            Assert.IsTrue(title.volume > 0 && lobby.volume < .01f);
            Match.OpenLobby();
            yield return Until(() => lobby.volume > 0 && title.clip == null, "the lobby theme did not take over", 8);
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            yield return Until(() => battle.volume > 0 && lobby.volume < .001f, "the battle theme did not take over", 8);
            Match.ReturnToLobby();
            yield return Until(() => lobby.volume > 0 && battle.volume < .001f, "the lobby theme did not come back", 8);
        }
    }
}
