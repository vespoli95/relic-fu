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
        protected override bool StartsOnTitle => true;

        private static (float peak, float loudness) Measure(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(samples, 0), clip.name);
            float peak = 0, sum = 0;
            foreach (float s in samples)
            {
                if (float.IsNaN(s) || float.IsInfinity(s)) Assert.Fail(clip.name + " is damaged");
                peak = Mathf.Max(peak, Mathf.Abs(s));
                sum += s * s;
            }
            return (peak, Mathf.Sqrt(sum / samples.Length));
        }

        private static void CheckLoop(AudioSource source, string name, int frames)
        {
            var clip = source.clip;
            Assert.IsTrue(source.loop, name);
            Assert.AreSame(Resources.Load<AudioClip>("Media/" + name), clip);
            Assert.AreEqual(44100, clip.frequency);
            Assert.AreEqual(2, clip.channels);
            Assert.AreEqual(frames, clip.samples, name);
            var (peak, loudness) = Measure(clip);
            Assert.That(peak, Is.InRange(.1f, 1f), name);
            Assert.That(loudness, Is.InRange(.085f, .155f), name);
            var ends = new float[4];
            Assert.IsTrue(clip.GetData(ends, clip.samples - 1));
            for (int i = 0; i < 2; i++)
                Assert.Less(Mathf.Abs(ends[i] - ends[i + 2]), .08f, name + " has a jump at the loop");
        }

        [UnityTest] public IEnumerator ThemesAndEffectsAreAudibleAndFollowTheMatch() => Play(Sounds());
        private IEnumerator Sounds()
        {
            var music = MusicPlayer.Instance;
            var title = Get<AudioSource>(music, "_titleSource");
            var lobby = Get<AudioSource>(music, "_lobbySource");
            var battle = Get<AudioSource>(music, "_battleSource");
            CheckLoop(title, "title", 882000);
            CheckLoop(lobby, "lobby", 1365677);
            CheckLoop(battle, "battle", 962182); // Tavern Brawl
            foreach (var clip in Get<AudioClip[]>(SoundFX.Instance, "_menuClips"))
            {
                Assert.That(clip.length, Is.InRange(.2f, .8f));
                var measured = Measure(clip);
                Assert.That(measured.peak, Is.InRange(.035f, .25f));
                Assert.Greater(measured.loudness, .01f);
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
            // Everyone has a voice of their own, for everything they say.
            foreach (string action in new[] { "Attack", "Ability", "Hurt", "Death", "Victory" })
            {
                var names = new HashSet<string>();
                foreach (var def in ClassCatalog.All)
                {
                    Set(SoundFX.Instance, "_nextVoice", 0f);
                    string name = Heard(() => SoundFX.Voice(def.Id, action, 0));
                    StringAssert.EndsWith(action, name, $"{def.Id} has no voice for {action}");
                    Assert.IsTrue(names.Add(name), $"{def.Id} shares the voice \"{name}\"");
                }
            }
            Heard(() => SoundFX.Voice(ClassId.Templar, "Death", 0));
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
            float playing = battle.volume;
            Match.Pause(true);
            yield return Frames(2);
            Assert.AreEqual(playing * .55f, battle.volume, .005f);
            Match.Pause(false);
            yield return Frames(2);
            Assert.AreEqual(playing, battle.volume, .005f);
            Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            yield return Frames(3);
            Assert.AreEqual(MatchState.RoundOver, Match.State);
            Assert.AreEqual(playing, battle.volume, .005f, "battle music faded before the scores");
            Assert.Less(lobby.volume, .001f);
            Match.ReturnToLobby();
            yield return Until(() => lobby.volume > 0 && battle.volume < .001f, "the lobby theme did not come back", 8);
        }
    }
}
