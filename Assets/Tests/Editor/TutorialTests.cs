using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>The tutorial, from its glowing button to the end, played with real keys and buttons.</summary>
    public class TutorialTests : GameTest
    {
        protected override bool StartsOnTitle => true;
        private static PartyHudUI Ui => UnityEngine.Object.FindAnyObjectByType<PartyHudUI>();
        private static Tutorial Tutorial => Match.Tutorial;
        private static FighterController Player => Tutorial.Player;
        private static FighterController Bot => Tutorial.Bot;

        private Keyboard _keys;
        private Gamepad _pad;
        private Mouse _mouse;

        // Unity may reuse the fixture after GameTest removes its input devices.
        [SetUp]
        public void ClearDevices() => (_keys, _pad, _mouse) = (null, null, null);

        /// <summary>Holds a direction on the ground, and maybe one button.</summary>
        private void Hold(Vector3 way, Key key = Key.None, GamepadButton? button = null)
        {
            way.y = 0;
            way = way.normalized;
            if (_pad != null)
            {
                var state = button.HasValue ? new GamepadState(button.Value) : new GamepadState();
                state.leftStick = new Vector2(way.x, way.z);
                InputSystem.QueueStateEvent(_pad, state);
                return;
            }
            var down = new List<Key>();
            if (key != Key.None) down.Add(key);
            if (way.x > .38f) down.Add(Key.D);
            if (way.x < -.38f) down.Add(Key.A);
            if (way.z > .38f) down.Add(Key.W);
            if (way.z < -.38f) down.Add(Key.S);
            InputSystem.QueueStateEvent(_keys, new KeyboardState(down.ToArray()));
        }

        private IEnumerator WalkTo(Func<Vector3> goal, Func<bool> done, string failure)
        {
            yield return Until(() =>
            {
                if (done()) return true;
                Vector3 at = Player.transform.position, to = goal();
                Hold((Vector3.Distance(at, to) > 2.4f ? ArenaBuilder.Instance.Routes.Next(at, to) : to) - at);
                return false;
            }, failure, 20);
            Hold(Vector3.zero);
            yield return Frames(2);
        }

        /// <summary>Walks up to the bot and swings until something happens.</summary>
        private IEnumerator HitUntil(Func<bool> done, string failure)
        {
            yield return Until(() =>
            {
                if (done()) return true;
                Vector3 at = Player.transform.position, way = Bot.transform.position - at;
                bool swing = way.magnitude < 2f && Time.frameCount % 20 < 4;
                if (_mouse != null)
                {
                    // Fighters face the mouse, so point at the bot like a player would.
                    var aim = new MouseState { position = Camera.main.WorldToScreenPoint(Bot.transform.position) };
                    InputSystem.QueueStateEvent(_mouse, swing ? aim.WithButton(MouseButton.Left) : aim);
                }
                if (way.magnitude > 2.4f) way = ArenaBuilder.Instance.Routes.Next(at, Bot.transform.position) - at;
                Hold(way, Key.None, swing ? GamepadButton.South : null);
                return false;
            }, failure, 60);
            Hold(Vector3.zero);
            yield return Frames(2);
        }

        private IEnumerator Use(Key key, GamepadButton button)
        {
            Hold(Vector3.left, key, button);
            yield return Frames(3);
            Hold(Vector3.zero);
            yield return Frames(2);
        }

        /// <summary>Waits for a lesson, and checks that it doesn't pass by itself.</summary>
        private static IEnumerator Reach(Lesson lesson)
        {
            yield return Until(() => Tutorial.Lesson == lesson && !Tutorial.IsLessonDone, lesson + " did not start");
            yield return Wait(.7f);
            Draw(Ui);
            Assert.IsTrue(Tutorial.Lesson == lesson && !Tutorial.IsLessonDone, lesson + " passed without the player");
        }

        private static void Passed(Lesson lesson)
        {
            Assert.IsTrue(Tutorial.Lesson > lesson || Tutorial.IsLessonDone, lesson + " did not notice the move");
            Draw(Ui);
        }

        private IEnumerator PlayThrough()
        {
            yield return Reach(Lesson.Move);
            yield return WalkTo(() => new Vector3(-3.5f, 0, 2.6f), () => Tutorial.IsLessonDone || Player.transform.position.x < -3, "did not walk");
            yield return WalkTo(() => new Vector3(3, 0, 2.6f), () => Tutorial.IsLessonDone, "walking did not count");
            yield return Reach(Lesson.Attack);
            yield return HitUntil(() => Tutorial.IsLessonDone, "never hit the bot");
            yield return Reach(Lesson.Jump);
            yield return Use(Key.Space, GamepadButton.West);
            Passed(Lesson.Jump);
            yield return Reach(Lesson.Dash);
            yield return Use(Key.LeftShift, GamepadButton.East);
            Passed(Lesson.Dash);
            yield return Reach(Lesson.Ability);
            yield return Use(Key.E, GamepadButton.North);
            Passed(Lesson.Ability);
            yield return Reach(Lesson.TakeRelic);
            Assert.AreEqual(RelicKind.SilverArm, RelicShrine.Active.Single().Kind);
            var relic = RelicShrine.Active[0].transform.position;
            yield return WalkTo(() => relic, () => Tutorial.IsLessonDone, "could not take the relic");
            Assert.AreEqual(RelicKind.SilverArm, Player.ActiveRelic);
            yield return Reach(Lesson.Throw);
            Vector3 stood = default;
            yield return HitUntil(() =>
            {
                if (!Tutorial.IsLessonDone) stood = Bot.transform.position;
                return Tutorial.IsLessonDone;
            }, "never hit the bot with the relic");
            yield return Wait(.6f);
            Assert.Greater(Vector3.Distance(stood, Bot.transform.position), 2, "the bot did not fly");
            yield return Reach(Lesson.Fight);
            yield return HitUntil(() => Match.State == MatchState.RoundOver, "did not win the last fight");
            Draw(Ui);
            yield return Until(() => Match.IsTutorialOver, "the end did not show");
            Draw(Ui);
        }

        /// <summary>The last screen ignores buttons for a moment, by the clock on the wall.</summary>
        private static IEnumerator RealWait(float seconds)
        {
            float from = Time.unscaledTime;
            yield return Until(() => Time.unscaledTime - from > seconds, "time stood still", 5);
        }

        private static string Lobby() => string.Join("|", Match.Slots.Select(s =>
            $"{s.IsJoined} {s.IsBot} {s.Name} {s.TeamIndex} {s.SelectedClass} {s.Pad}")) + JsonUtility.ToJson(Config);

        /// <summary>A lobby that is nothing like the tutorial's.</summary>
        private static string ChangeTheLobby()
        {
            Config.match.teamMode = true;
            Config.match.pointsToWin = 3;
            Config.arena.arenaPreset = 7;
            Config.combat.fighterMaxHealth = 2;
            var slot = Match.Slots[4];
            (slot.IsJoined, slot.IsBot, slot.Name, slot.Pad) = (true, false, "Gamepad 1", 0);
            return Lobby();
        }

        private static void OpenMenu()
        {
            Set(Ui, "_titleTime", 6f);
            Ui.GetType().GetMethod("OpenMainMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(Ui, null);
            Set(Ui, "_menuTime", 1f);
        }

        [UnityTest] public IEnumerator TheButtonGlowsOnlyTheFirstTime() => Play(Glow());
        private IEnumerator Glow()
        {
            _keys = Plug<Keyboard>();
            OpenMenu();
            Assert.IsTrue(Get<bool>(Ui, "_tutorialGlows"), "the button does not glow on the first launch");
            for (int i = 0; i < 40; i++) { Draw(Ui); yield return null; }
            PersonalSettings.Current.reducedFlashing = true;
            Draw(Ui);
            Click(Ui, 380, 660);
            Assert.IsFalse(Get<bool>(Ui, "_tutorialGlows"), "it still glows after it was opened");
            yield return Until(() => Tutorial != null, "the button did not open the tutorial");
            Assert.IsFalse(Tutorial.OnPad);

            // The next launch reads the settings again.
            PersonalSettings.Load();
            Match.ReturnToLobby();
            Match.OpenMenu();
            OpenMenu();
            Assert.IsFalse(Get<bool>(Ui, "_tutorialGlows"), "it glows on the second launch");
        }

        [UnityTest] public IEnumerator AKeyboardPlayerFinishes() => Play(ByKeyboard());
        private IEnumerator ByKeyboard()
        {
            string before = ChangeTheLobby();
            _keys = Plug<Keyboard>();
            _mouse = Plug<Mouse>();
            Match.StartTutorial();
            yield return PlayThrough();
            Assert.IsFalse(Tutorial.OnPad);
            yield return Press(_keys, Key.Enter);
            Assert.IsTrue(Match.IsTutorialOver, "the last blow also chose a button");
            yield return RealWait(1.6f);
            yield return Press(_keys, Key.RightArrow);
            yield return Press(_keys, Key.Enter);
            Assert.IsTrue(Match.State == MatchState.Playing && Tutorial.Lesson == Lesson.Move, "Again did not start over");
            Match.TeachFrom(Lesson.Fight);
            Click(Ui, 1210, 80); // Pause
            Assert.IsTrue(Match.IsPaused);
            Click(Ui, 640, 458); // Leave tutorial
            Assert.AreEqual(MatchState.Title, Match.State);
            Assert.AreEqual(before, Lobby(), "the lobby is not as it was");
        }

        [UnityTest] public IEnumerator AGamepadPlayerFinishes() => Play(ByGamepad());
        private IEnumerator ByGamepad()
        {
            string before = ChangeTheLobby();
            _pad = Plug<Gamepad>();
            yield return Frames(3);
            OpenMenu();
            yield return Press(_pad, GamepadButton.DpadDown);
            yield return Press(_pad, GamepadButton.South);
            yield return Until(() => Tutorial != null, "the gamepad did not open the tutorial");
            Assert.IsTrue(Tutorial.OnPad, "it shows keys to someone with a gamepad");
            yield return PlayThrough();
            yield return RealWait(1.6f);
            yield return Press(_pad, GamepadButton.South);
            Assert.AreEqual(MatchState.Lobby, Match.State, "Play a local game did not open the lobby");
            Assert.AreEqual(before, Lobby(), "the lobby is not as it was");
            Assert.IsTrue(Match.Fighters.Count == 0 && RelicShrine.Active.Count == 0);

            // The next match is an ordinary one.
            Config.match.teamMode = false;
            Config.combat.fighterMaxHealth = 5;
            Match.StartFromLobby();
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
            Assert.AreEqual(7, ArenaBuilder.Instance.CurrentArenaThemeIndex);
            float left = Match.RoundTimerRemaining;
            yield return Wait(.5f);
            Assert.Less(Match.RoundTimerRemaining, left, "the clock stands still");
        }

        [UnityTest] public IEnumerator PlayersCanLeaveAtAnyTime() => Play(Leave());
        private IEnumerator Leave()
        {
            string before = ChangeTheLobby();
            _pad = Plug<Gamepad>();
            yield return Frames(3);
            var settings = UnityEngine.Object.FindAnyObjectByType<SettingsMenu>();
            foreach (Lesson lesson in Enum.GetValues(typeof(Lesson)))
            {
                Match.StartTutorial(true);
                Match.TeachFrom(lesson);
                yield return Frames(5);
                yield return Press(_pad, GamepadButton.Start);
                Assert.IsTrue(Match.IsPaused, "Start did not pause");
                Draw(Ui);
                yield return Press(_pad, GamepadButton.DpadDown);
                if (lesson == Lesson.Move)
                {
                    yield return Press(_pad, GamepadButton.South);
                    Assert.IsTrue(settings.IsOpen, "Settings did not open");
                    settings.SetOpen(true, SettingsMenu.Page.Tuning);
                    Assert.AreNotEqual(SettingsMenu.Page.Tuning, settings.Current, "the tutorial's rules can be tuned");
                    settings.SetOpen(false);
                    yield return Press(_pad, GamepadButton.East);
                    Assert.IsFalse(Match.IsPaused, "B did not resume");
                    yield return Press(_pad, GamepadButton.Start);
                    yield return Press(_pad, GamepadButton.DpadDown);
                }
                yield return Press(_pad, GamepadButton.DpadDown);
                yield return Press(_pad, GamepadButton.South);
                Assert.AreEqual(MatchState.Title, Match.State, "could not leave " + lesson);
                Assert.IsTrue(Tutorial == null && !Match.IsPaused && Time.timeScale > 0);
                Assert.AreEqual(before, Lobby(), "the lobby changed after " + lesson);
            }
        }

        [UnityTest] public IEnumerator NobodyFallsBeforeTheLastFight() => Play(Safety());
        private IEnumerator Safety()
        {
            Match.StartTutorial();
            for (int i = 0; i < 9; i++)
            {
                Player.ReceiveHit(Bot, Vector3.left, 2, "test");
                Bot.ReceiveHit(Player, Vector3.right, 2, "test");
                yield return Wait(.5f);
            }
            Assert.IsTrue(Player.IsAlive && Bot.IsAlive);
            Assert.AreEqual(Lesson.Move, Tutorial.Lesson);

            // The bot walks back to its place.
            Bot.TeleportTo(new Vector3(-6, 0, -4));
            yield return Until(() => Vector3.Distance(Bot.transform.position, Tutorial.Home) < 1, "the bot did not come back", 20);

            // Even a hit that is harder than any in the game only starts the lesson again.
            Bot.ReceiveLethalHit(null, Vector3.left, "test");
            yield return Frames(3);
            Assert.IsTrue(Match.State == MatchState.Playing && Bot.IsAlive);

            Match.TeachFrom(Lesson.Fight);
            yield return Frames(2);
            Assert.AreEqual(Lesson.TakeRelic, Tutorial.Lesson, "the last fight needs the relic");
            Bot.TakeRelic(RelicKind.Angel);
            RelicShrine.ClearAll();
            yield return Frames(3);
            Assert.AreEqual(RelicKind.None, Bot.ActiveRelic, "the bot keeps the player's relic");
            Assert.AreEqual(1, RelicShrine.Active.Count);
        }
    }
}
