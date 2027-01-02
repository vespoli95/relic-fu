using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>Clicks through the real menus. Positions are the ones in the menu code, at 1280 by 720.</summary>
    public class MenuTests : GameTest
    {
        private static PartyHudUI Ui => Object.FindAnyObjectByType<PartyHudUI>();
        private static SettingsMenu Drawer => Object.FindAnyObjectByType<SettingsMenu>();

        [UnityTest] public IEnumerator MenuCuesFollowLocalActions() => Play(MenuSounds());
        private IEnumerator MenuSounds()
        {
            var keyboard = Plug<Keyboard>();
            var pad = Plug<Gamepad>();
            var fx = SoundFX.Instance;
            var voices = Get<System.Collections.Generic.List<AudioSource>>(fx, "_voices");
            void Heard(string name)
            {
                var active = voices.Where(v => v.clip != null).ToArray();
                Assert.AreEqual(name == null ? 0 : 1, active.Length, name ?? "expected silence");
                if (name == null) return;
                Assert.AreEqual("menu-" + name, active[0].clip.name);
                Assert.AreEqual(.25f, active[0].volume, .001f);
                Assert.Zero(active[0].panStereo);
                active[0].clip = null;
            }
            PersonalSettings.Current.masterVolume = PersonalSettings.Current.effectsVolume = .5f;
            PersonalSettings.Current.musicVolume = 0;
            Draw(Ui);
            Draw(Ui, Details.x, Details.y);
            Heard("move");
            float cooldown = Get<float>(fx, "_nextMove") - Time.unscaledTime;
            Assert.AreEqual(.105f, cooldown, .001f);
            yield return Frames(1);
            // A cold Editor can spend longer than the entire cooldown on its first repaint.
            // Model a 30 Hz pointer sweep independently of that wall-clock delay.
            Set(fx, "_nextMove", Time.unscaledTime + cooldown - 1f / 30f);
            Draw(Ui, 390, 640);
            Heard(null); // Sweeping over adjacent items is throttled.
            yield return Until(() => Time.unscaledTime >= Get<float>(fx, "_nextMove"), "the pluck stayed muted");
            Draw(Ui, 391, 640);
            Heard(null);
            Draw(Ui, Details.x, Details.y);
            Heard("move");
            yield return Frames(1);
            Click(Ui, Details.x, Details.y);
            Heard("confirm");
            yield return Press(keyboard, Key.Escape);
            Heard("back");
            yield return Press(pad, GamepadButton.Select);
            Assert.IsTrue(Drawer.IsOpen);
            Heard("confirm");
            yield return Press(pad, GamepadButton.DpadUp);
            Heard(null); // Already on the first setting.
            yield return Press(pad, GamepadButton.DpadDown);
            Heard("move");
            Assert.AreEqual(1, Get<int>(Drawer, "_focus"));
            yield return Press(keyboard, Key.RightArrow);
            Assert.AreEqual(.05f, PersonalSettings.Current.musicVolume, .001f);
            Heard("move");
            yield return Press(pad, GamepadButton.East);
            Heard("back");
            PersonalSettings.Current.effectsVolume = 0;
            yield return Press(keyboard, Key.Tab);
            Heard(null);
        }

        private static void EmptySeats()
        {
            foreach (var slot in Match.Slots) Match.Remove(slot);
        }

        /// <summary>Position among occupied seats, independent of the original slot index.</summary>
        private static float RowY(int row) => 274 + row * 36;

        [UnityTest] public IEnumerator TheLobbyFillsSeatsAndStartsAMatch() => Play(Lobby());
        private IEnumerator Lobby()
        {
            EmptySeats();
            Click(Ui, 260, 230); // + ADD BOT
            Assert.IsTrue(Match.Slots[1].IsJoined && Match.Slots[1].IsBot, "+ ADD BOT did nothing");
            Click(Ui, 100, 230);
            Assert.IsTrue(Match.Slots[0].IsJoined && !Match.Slots[0].IsBot, "the first seat did not open");

            // The first seat has the spotlight. Pick a class from the portraits, then step on with the arrow.
            var second = ClassCatalog.GetByIndex(1).Id;
            Click(Ui, 880, 662);
            Assert.AreEqual(second, Match.Slots[0].SelectedClass);
            Click(Ui, 1195, 541);
            Assert.AreEqual(ClassCatalog.GetByIndex(2).Id, Match.Slots[0].SelectedClass);
            Click(Ui, 842, 541);
            Assert.AreEqual(second, Match.Slots[0].SelectedClass);

            Click(Ui, 100, 230); // An open seat
            Assert.IsTrue(Match.Slots[2].IsJoined);
            Click(Ui, 482, RowY(2)); // Its ×
            Assert.IsFalse(Match.Slots[2].IsJoined, "× did not empty the seat");
            Click(Ui, 160, 640); // START MATCH
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
        }

        [UnityTest] public IEnumerator CompactRowsKeepTheirSeats() => Play(CompactRows());
        private IEnumerator CompactRows()
        {
            EmptySeats();
            Click(Ui, 825, 662);
            Assert.IsTrue(Match.Slots[0].IsJoined);
            for (int i = 1; i < 8; i++) Click(Ui, 100, 230);
            Assert.IsTrue(Match.Slots.All(s => s.IsJoined));
            Click(Ui, 251, 230); // + KEYBOARD 2
            Assert.IsFalse(Match.Slots[1].IsBot, "no second keyboard");
            Click(Ui, 482, RowY(3));
            Assert.IsFalse(Match.Slots[3].IsJoined);
            Click(Ui, 139, RowY(3));
            Click(Ui, 935, 662);
            Assert.AreEqual(4, Get<int>(Ui, "_focusedSlotIndex"));
            Assert.AreEqual(ClassCatalog.GetByIndex(2).Id, Match.Slots[4].SelectedClass);
            Click(Ui, 100, 230);
            Assert.IsTrue(Match.Slots[3].IsBot && Match.Slots[3].IsJoined);
            Assert.AreEqual(3, Get<int>(Ui, "_focusedSlotIndex"));
            yield return null;
        }

        // "More details" follows the fighter's description, so it is somewhere else for each fighter.
        private static Vector2 Details => Ui.DetailsLink.center;

        private static List<string> Texts()
        {
            var texts = new List<string>();
            PartyHudUI.Drawn = (text, _, _, _) => texts.Add(text);
            Draw(Ui);
            PartyHudUI.Drawn = null;
            return texts;
        }

        [UnityTest] public IEnumerator BotsAreCalledBotAndTheSecondKeyboardHasAButton() => Play(BotLabels());
        private IEnumerator BotLabels()
        {
            EmptySeats();
            CollectionAssert.DoesNotContain(Texts(), "+ KEYBOARD 2", "the first keyboard comes first");
            Match.ToggleSlotMode(0);
            Match.ToggleSlotMode(1);
            CollectionAssert.Contains(Texts(), "BOT");
            CollectionAssert.DoesNotContain(Texts(), "KEYS 2", "the first bot looks like a keyboard");
            Click(Ui, 251, 230);
            Assert.AreEqual((true, false, "Player 2"), (Match.Slots[1].IsJoined, Match.Slots[1].IsBot, Match.Slots[1].Name));
            CollectionAssert.Contains(Texts(), "KEYS 2");
            CollectionAssert.DoesNotContain(Texts(), "+ KEYBOARD 2");
            // It also works without a bot in that seat.
            Match.Remove(Match.Slots[1]);
            Click(Ui, 251, 230);
            Assert.IsTrue(Match.Slots[1].IsJoined && !Match.Slots[1].IsBot);
            yield return null;
        }

        [UnityTest] public IEnumerator TheLobbySaysWhatEachFighterDoes() => Play(Summaries());
        private IEnumerator Summaries()
        {
            EmptySeats();
            Match.ToggleSlotMode(0);
            foreach (var def in ClassCatalog.All)
            {
                Match.SetSlotClass(0, def.Id);
                var texts = Texts();
                CollectionAssert.Contains(texts, def.Summary);
                CollectionAssert.Contains(texts, "More details");
                CollectionAssert.IsSubsetOf(new[] { "ATTACK", "SPEED", "ABILITY CD" }, texts);
            }
            Assert.AreEqual(8, ClassCatalog.All.Select(c => c.Summary).Distinct().Count());
            yield return null;
        }

        [UnityTest] public IEnumerator MoreDetailsFollowsTheDescriptionInEveryLanguage() => Play(InlineDetails());
        private IEnumerator InlineDetails()
        {
            EmptySeats();
            Match.ToggleSlotMode(0);
            var box = new Rect(828, 565, 380, 46);
            // The font is another one in some languages.
            var measure = typeof(PartyHudUI).GetMethod("Measure", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            float Width(string text, int size) => ((Vector2)measure.Invoke(Ui, new object[] { text, size, Get<Font>(Ui, "_medium"), 0f })).x;
            foreach (var language in Words.Languages)
                foreach (var def in ClassCatalog.All)
                {
                    PersonalSettings.Current.language = language.Code;
                    Match.SetSlotClass(0, def.Id);
                    string where = $"{def.Id} in {language.Code}", link = Words.Show("More details"), all = Words.Show(def.Summary) + " " + link;
                    int size = 0;
                    PartyHudUI.Drawn = (text, _, got, _) => { if (text == link) size = got; };
                    Draw(Ui);
                    PartyHudUI.Drawn = null;
                    var spot = Ui.DetailsLink;
                    Assert.GreaterOrEqual(size, 12, $"the description is too small for the {where}");
                    Assert.AreEqual(Width(link, size), spot.width, .1f, where);
                    Assert.IsTrue(spot.yMin > box.yMin - 2 && spot.yMax < box.yMax + 2, $"the link is at {spot} for the {where}");
                    // Lines are centered, so the link ends half of its line's width from the middle.
                    Assert.IsTrue(Enumerable.Range(0, all.Length - link.Length + 1).Any(i =>
                        Mathf.Abs(box.center.x + Width(all.Substring(i), size) / 2 - spot.xMax) < 2.5f), $"the link is not at the end of a line for the {where}: {spot}");
                    Click(Ui, spot.center.x, spot.center.y);
                    Assert.AreEqual(PartyHudUI.LobbySheet.Details, Get<PartyHudUI.LobbySheet>(Ui, "_lobbySheet"), $"the link does nothing for the {where}");
                    Set(Ui, "_lobbySheet", PartyHudUI.LobbySheet.None);
                }
            PersonalSettings.Current.language = "en";
            yield return null;
        }

        [UnityTest] public IEnumerator LobbyPanelsKeepFocusAndBlockStart() => Play(LobbyPanels());
        private IEnumerator LobbyPanels()
        {
            EmptySeats();
            Match.ToggleSlotMode(0);
            Match.ToggleSlotMode(3);
            Click(Ui, 100, RowY(1));
            var picked = Match.Slots[3].SelectedClass;
            var keyboard = Plug<Keyboard>();
            foreach (var sheet in new[] { PartyHudUI.LobbySheet.Details, PartyHudUI.LobbySheet.Rules })
            {
                if (sheet == PartyHudUI.LobbySheet.Details) Click(Ui, Details.x, Details.y);
                else Click(Ui, 390, 640);
                Assert.AreEqual(sheet, Get<PartyHudUI.LobbySheet>(Ui, "_lobbySheet"));
                yield return Press(keyboard, Key.Enter, Key.D);
                Assert.AreEqual(MatchState.Lobby, Match.State);
                yield return Press(keyboard, Key.Escape);
                Assert.AreEqual(PartyHudUI.LobbySheet.None, Get<PartyHudUI.LobbySheet>(Ui, "_lobbySheet"));
                Assert.AreEqual(MatchState.Lobby, Match.State);
                Assert.AreEqual(picked, Match.Slots[3].SelectedClass);
                Assert.AreEqual(3, Get<int>(Ui, "_focusedSlotIndex"));
            }
        }

        [UnityTest] public IEnumerator TheRulesCanBeChanged() => Play(Rules());
        private IEnumerator Rules()
        {
            var cfg = Config;
            cfg.match.teamMode = false;
            Click(Ui, 390, 640);
            Assert.AreEqual(PartyHudUI.LobbySheet.Rules, Get<PartyHudUI.LobbySheet>(Ui, "_lobbySheet"));
            int goal = cfg.match.pointsToWin;
            Click(Ui, 305, 222);
            Assert.IsTrue(cfg.match.teamMode);
            Click(Ui, 305, 368);
            Assert.AreEqual(goal >= 10 ? 1 : goal + 1, cfg.match.pointsToWin);
            Click(Ui, 305, 295);
            Assert.IsTrue(Ui.PickingArena);
            Draw(Ui, 170, 280);
            Click(Ui, 1202, 126); // ×
            Assert.IsFalse(Ui.PickingArena);
            Assert.AreEqual(PartyHudUI.LobbySheet.Rules, Get<PartyHudUI.LobbySheet>(Ui, "_lobbySheet"));
            Click(Ui, 104, 39); // Back

            Ui.PickingArena = true;
            Click(Ui, 170, 280); // The first arena
            Assert.AreEqual(1, cfg.arena.arenaPreset);
            Ui.PickingArena = true;
            Click(Ui, 890, 126); // Previous is disabled on page one.
            Assert.AreEqual(0, Get<int>(Ui, "_arenaPage"));
            Click(Ui, 1010, 126); // Next page
            Click(Ui, 1010, 126);
            Assert.AreEqual(1, Get<int>(Ui, "_arenaPage"));
            for (int i = 0; i < 4; i++)
            {
                Click(Ui, 210 + i % 2 * 588, 250 + i / 2 * 225);
                Assert.AreEqual(11 + i, cfg.arena.arenaPreset);
                Assert.IsFalse(Ui.PickingArena);
                Ui.PickingArena = true; // Reopen on the selected page
            }
            Click(Ui, 895, 126);
            Click(Ui, 170, 280);
            Assert.AreEqual(1, cfg.arena.arenaPreset);
            Ui.PickingArena = true;
            Click(Ui, 1115, 126); // Rotate all
            Assert.AreEqual(0, cfg.arena.arenaPreset);
            Ui.PickingArena = true;
            yield return Press(Plug<Keyboard>(), Key.Escape);
            Assert.IsFalse(Ui.PickingArena);

            // Team seats show a Sun or Moon badge that switches sides.
            cfg.match.teamMode = true;
            EmptySeats();
            Match.ToggleSlotMode(0);
            Match.ToggleSlotMode(1);
            int team = Match.Slots[0].TeamIndex;
            Click(Ui, 437, RowY(0));
            Assert.AreEqual(1 - team, Match.Slots[0].TeamIndex);
            Match.Slots[1].Pad = 0;
            Match.Slots[1].IsBot = false;
            Draw(Ui);
        }

        [UnityTest] public IEnumerator TheTopButtonsWork() => Play(TopButtons());
        private IEnumerator TopButtons()
        {
            float volume = AudioListener.volume;
            // From the right: quit, fullscreen, audio, config.
            Click(Ui, 1241 - 62 - 8 - 104 - 8 - 45, 46);
            Assert.AreEqual(volume > 0 ? 0 : 1, AudioListener.volume);
            Click(Ui, 1241 - 62 - 8 - 104 - 8 - 45, 46);
            Click(Ui, 1241 - 62 - 8 - 104 - 8 - 90 - 8 - 48, 46);
            Assert.IsTrue(Drawer.IsOpen, "SETTINGS did not open the settings");
            Drawer.SetOpen(false);
            Click(Ui, 104, 39);
            Assert.AreEqual(MatchState.Title, Match.State);
            yield return Frames(3);
            Draw(Ui);
        }

        [UnityTest] public IEnumerator TheSettingsDrawerEditsTheRules() => Play(Settings());
        private IEnumerator Settings()
        {
            var keyboard = Plug<Keyboard>();
            yield return Press(keyboard, Key.F1);
            Assert.IsTrue(Drawer.IsOpen);
            Assert.AreEqual(SettingsMenu.Page.Tuning, Drawer.Current);
            Assert.IsTrue(Match.IsFrozen);
            Draw(Ui); // Hidden behind the drawer
            for (int tab = 5; tab >= 0; tab--) Click(Drawer, 159 + tab * 161.35f + 70, 124);
            Click(Drawer, 159 + 161.35f + 70, 124); // Match
            int goal = Config.match.pointsToWin;
            bool teams = Config.match.teamMode;
            for (float y = 200; y < 590; y += 33)
            {
                Click(Drawer, 700, y); // The sliders
                Click(Drawer, 490, y); // The switches
            }
            Assert.AreNotEqual(goal, Config.match.pointsToWin, "a slider did not move");
            Assert.AreNotEqual(teams, Config.match.teamMode, "a switch did not switch");

            Click(Drawer, 967, 630); // Hyper Chaos
            string chaos = JsonUtility.ToJson(Config);
            Click(Drawer, 1070, 630); // Tactical Duel
            Assert.AreNotEqual(chaos, JsonUtility.ToJson(Config));
            Config.match.pointsToWin = 8;
            Click(Drawer, 220, 630); // SAVE CONFIG
            Config.match.pointsToWin = 2;
            Click(Drawer, 380, 630); // RELOAD FROM DISK
            Assert.AreEqual(8, Config.match.pointsToWin);
            Click(Drawer, 540, 630); // REBUILD ARENA
            Click(Drawer, 680, 630); // RESET DEFAULTS
            Assert.AreEqual(GameConfigData.CreateDefault().match.pointsToWin, Config.match.pointsToWin);
            yield return Press(keyboard, Key.Escape);
            Assert.IsFalse(Drawer.IsOpen);
            Drawer.SetOpen(true);
            Click(Drawer, 1070, 72); // CLOSE
            Assert.IsFalse(Drawer.IsOpen);
            yield return Until(() => Get<string>(Drawer, "_toastMessage") == "", "the message in the drawer never went away", 5);
        }

        /// <summary>The middle of a row on the Sound, Screen and Controls pages.</summary>
        private static float SettingY(int row) => 147 + row * 58 + 28;

        [UnityTest] public IEnumerator PersonalSettingsWorkWithTheMouse() => Play(PersonalPages());
        private IEnumerator PersonalPages()
        {
            var mine = PersonalSettings.Current;
            string rules = JsonUtility.ToJson(Config);
            Drawer.SetOpen(true);
            Click(Drawer, 159 + 700, SettingY(0));
            Assert.AreNotEqual(new PersonalSettings().masterVolume, mine.masterVolume, "the volume slider did not move");
            Click(Drawer, 159 + 600, SettingY(2));
            Assert.Less(mine.effectsVolume, 1);
            Click(Drawer, 240, 630); // RESET THIS PAGE
            Assert.AreEqual((.65f, 1f), (mine.masterVolume, mine.effectsVolume));

            Click(Drawer, 534, 72); // Screen
            Assert.AreEqual(SettingsMenu.Page.Screen, Drawer.Current);
            Click(Drawer, 159 + 733, SettingY(0)); // The next language
            Assert.AreEqual(Words.Languages[1].Code, mine.language);
            Click(Drawer, 159 + 540, SettingY(1));
            Assert.IsTrue(mine.fullscreen);
            Click(Drawer, 159 + 733, SettingY(2)); // The next resolution
            Assert.AreEqual((1280, 720), (mine.width, mine.height));
            Click(Drawer, 159 + 733, SettingY(4));
            Assert.AreEqual(60, mine.frameLimit, "V-Sync should lock the frame limit");
            Click(Drawer, 159 + 540, SettingY(3));
            Click(Drawer, 159 + 733, SettingY(4));
            Assert.AreEqual((0, 90), (QualitySettings.vSyncCount, Application.targetFrameRate));
            Click(Drawer, 159 + 517, SettingY(4));
            Assert.AreEqual(60, mine.frameLimit);
            Click(Drawer, 159 + 540, SettingY(5));
            Assert.IsFalse(mine.showFps);
            Click(Drawer, 240, 630);
            Assert.AreEqual(Words.Languages[1].Code, mine.language, "RESET THIS PAGE should leave the language alone");
            mine.language = "en";
            Assert.IsTrue(mine.vSync && mine.showFps && !mine.fullscreen && mine.width == 0);

            Click(Drawer, 672, 72); // Controls
            Click(Drawer, 159 + 540, SettingY(0));
            Assert.IsFalse(mine.vibration);
            Drawer.SetOpen(false);
            mine = PersonalSettings.Load();
            Assert.IsFalse(mine.vibration, "closing did not save");
            Drawer.SetOpen(true, SettingsMenu.Page.Controls);
            Click(Drawer, 240, 630);
            Assert.IsTrue(PersonalSettings.Current.vibration);
            yield return Frames(20);

            Assert.IsTrue(mine.shake == 1 && !mine.reducedFlashing && mine.textScale == 1 && !mine.teamMarks, "accessibility should start off");
            Click(Drawer, 810, 72); // Accessibility
            Click(Drawer, 159 + 503, SettingY(0));
            Assert.Less(mine.shake, .05f);
            Click(Drawer, 159 + 540, SettingY(1));
            Click(Drawer, 159 + 850, SettingY(2));
            Assert.Greater(mine.textScale, 1.2f);
            Click(Drawer, 159 + 540, SettingY(3));
            Assert.IsTrue(mine.reducedFlashing && mine.teamMarks);
            Click(Drawer, 240, 630);
            Assert.IsTrue(mine.shake == 1 && !mine.reducedFlashing && mine.textScale == 1 && !mine.teamMarks, "RESET THIS PAGE missed one");
            Drawer.SetOpen(false);
            Assert.AreEqual(rules, JsonUtility.ToJson(Config), "personal settings changed the rules");
        }

        [UnityTest] public IEnumerator SettingsWorkWithOnlyAGamepad() => Play(SettingsByPad());
        private IEnumerator SettingsByPad()
        {
            var pad = Plug<Gamepad>();
            var mine = PersonalSettings.Current;
            yield return Press(pad, GamepadButton.Select);
            Assert.IsTrue(Drawer.IsOpen);
            yield return Press(pad, GamepadButton.DpadRight);
            Assert.AreEqual(.7f, mine.masterVolume, .001f);
            yield return Press(pad, GamepadButton.RightShoulder);
            for (int i = 0; i < 3; i++) yield return Press(pad, GamepadButton.DpadDown);
            yield return Press(pad, GamepadButton.South);
            Assert.IsFalse(mine.vSync, "A did not switch V-Sync");
            yield return Press(pad, GamepadButton.DpadDown);
            yield return Press(pad, GamepadButton.South);
            Assert.AreEqual(90, mine.frameLimit);
            for (int i = 0; i < 3; i++) yield return Press(pad, GamepadButton.DpadDown);
            yield return Press(pad, GamepadButton.South); // RESET THIS PAGE
            Assert.IsTrue(mine.vSync);

            yield return Press(pad, GamepadButton.LeftShoulder);
            yield return Press(pad, GamepadButton.LeftShoulder);
            Assert.AreEqual(SettingsMenu.Page.Tuning, Drawer.Current);
            yield return Press(pad, GamepadButton.DpadUp);
            yield return Press(pad, GamepadButton.DpadRight); // The Match group
            yield return Press(pad, GamepadButton.DpadDown);
            yield return Press(pad, GamepadButton.DpadDown);
            int goal = Config.match.pointsToWin;
            yield return Press(pad, GamepadButton.DpadLeft);
            Assert.AreEqual(goal - 1, Config.match.pointsToWin);
            for (int i = 0; i < 12; i++) yield return Press(pad, GamepadButton.DpadDown);
            Draw(Drawer);
            for (int i = 0; i < 6; i++) yield return Press(pad, GamepadButton.DpadRight);
            float volume = mine.masterVolume;
            yield return Press(pad, GamepadButton.South); // Tactical Duel
            var duel = GameConfigData.CreateTacticalDuelPreset();
            ConfigManager.Sanitize(duel);
            Assert.AreEqual(JsonUtility.ToJson(duel), JsonUtility.ToJson(Config));
            Assert.AreEqual(volume, mine.masterVolume, "a preset changed the volume");
            yield return Press(pad, GamepadButton.East);
            Assert.IsFalse(Drawer.IsOpen);
            Assert.AreEqual(MatchState.Lobby, Match.State);
        }

        [UnityTest] public IEnumerator ControlsCanBeRemappedWithMouseKeyboardAndGamepad() => Play(RemapUi());
        private IEnumerator RemapUi()
        {
            var kb = Plug<Keyboard>();
            var mouse = Plug<Mouse>();
            var pad = Plug<Gamepad>();
            var mine = PersonalSettings.Current;
            Drawer.SetOpen(true, SettingsMenu.Page.Controls);
            yield return Frames(2);

            // Row 0 = Vibration (58px), Row 1 = Controls for (58px), Category (42px), then 7 K1 bind rows (33px each).
            // Attack is bind index 4 (MoveUp..MoveRight = 0..3, Attack = 4). Center Y = 147 + 58 + 58 + 42 + 4*33 + 16.5 = 453.5.
            float BindY(int index) => 147 + 58 + 58 + 42 + index * 33 + 16.5f;

            // Remap K1 Attack to F via mouse click + key press.
            Click(Drawer, 159 + 625, BindY(4));
            Assert.IsTrue(Drawer.IsListening, "clicking Attack did not start listening");
            Draw(Drawer);
            yield return Press(kb, Key.F);
            Assert.IsFalse(Drawer.IsListening);
            Assert.AreEqual("F", mine.controls.k1Attack);

            // Clash refusal: trying to bind K1 Leap (index 5) to F is refused.
            Click(Drawer, 159 + 625, BindY(5));
            yield return Press(kb, Key.F);
            Assert.AreEqual("Space", mine.controls.k1Jump, "clashing key should be refused");
            Assert.AreEqual("That key is already used.", Get<string>(Drawer, "_toastMessage"));

            // Reserved key refusal: trying to bind K1 Leap to F1 is refused (and does not close Settings).
            Click(Drawer, 159 + 625, BindY(5));
            yield return Press(kb, Key.F1);
            Assert.IsTrue(Drawer.IsOpen, "F1 while listening should not close Settings");
            Assert.AreEqual("Space", mine.controls.k1Jump);
            Assert.AreEqual("That key can't be used.", Get<string>(Drawer, "_toastMessage"));

            // Escape cancels listening without closing Settings.
            Click(Drawer, 159 + 625, BindY(5));
            yield return Press(kb, Key.Escape);
            Assert.IsTrue(Drawer.IsOpen && !Drawer.IsListening, "Esc should cancel listening, not close Settings");

            // Bind K1 Ability (index 6) to Right mouse button.
            Click(Drawer, 159 + 625, BindY(6));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return Frames(2);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return Frames(2);
            Assert.AreEqual(ControlBindings.MouseRight, mine.controls.k1Ability);

            // Switch to Keyboard 2 (Controls for >) and remap Attack (index 4) to O.
            Click(Drawer, 159 + 733, SettingY(1));
            Click(Drawer, 159 + 625, BindY(4));
            yield return Press(kb, Key.O);
            Assert.AreEqual("O", mine.controls.k2Attack);

            // Navigate strictly with Gamepad: switch Controls for to Gamepad, cancel with Start, bind Attack to RightShoulder, refuse clash on Leap.
            yield return Press(pad, GamepadButton.DpadDown); // Row 1 (Controls for)
            yield return Press(pad, GamepadButton.DpadLeft); // Keyboard 1
            yield return Press(pad, GamepadButton.DpadLeft); // Gamepad
            yield return Press(pad, GamepadButton.DpadDown); // Attack
            yield return Press(pad, GamepadButton.South); // Start listening
            Assert.IsTrue(Drawer.IsListening);
            Draw(Drawer);
            yield return Press(pad, GamepadButton.Start); // Cancel listening
            Assert.IsFalse(Drawer.IsListening);
            yield return Press(pad, GamepadButton.South); // Listen again
            yield return Press(pad, GamepadButton.RightShoulder);
            Assert.AreEqual("RightShoulder", mine.controls.padAttack);
            yield return Press(pad, GamepadButton.DpadDown); // Leap
            yield return Press(pad, GamepadButton.South);
            yield return Press(pad, GamepadButton.RightShoulder); // Clash!
            Assert.AreEqual("West", mine.controls.padJump, "clashing gamepad button should be refused");
            Assert.AreEqual("That button is already used.", Get<string>(Drawer, "_toastMessage"));

            // Verify match HUD follows the remapped K1 Attack key ([F]).
            Drawer.SetOpen(false);
            Playtest.Seat(Match, ClassId.Templar, ClassId.Ranger);
            Match.Slots[0].IsBot = false;
            Match.StartNewMatch();
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
            var seen = new System.Collections.Generic.List<string>();
            PartyHudUI.Drawn = (text, _, _, _) => seen.Add(text);
            try { Draw(Ui); }
            finally { PartyHudUI.Drawn = null; }
            Assert.IsTrue(seen.Any(t => t.StartsWith("[F] ")), "match HUD did not show remapped [F] attack hint");
            Match.ReturnToLobby();

            // RESET THIS PAGE restores all remapped bindings back to defaults.
            Drawer.SetOpen(true, SettingsMenu.Page.Controls);
            Click(Drawer, 240, 630);
            Assert.AreEqual(ControlBindings.MouseLeft, mine.controls.k1Attack);
            Assert.AreEqual("RightShift", mine.controls.k2Attack);
            Assert.AreEqual("South", mine.controls.padAttack);
            Drawer.SetOpen(false);
        }

        [UnityTest] public IEnumerator BugReportOpensCopiesAndClosesByMouseKeyboardAndGamepad() => Play(BugReportUi());
        private IEnumerator BugReportUi()
        {
            var pad = Plug<Gamepad>();
            var opened = new System.Collections.Generic.List<string>();
            BugReport.OpenUrl = opened.Add;
            try
            {
                Drawer.SetOpen(true, SettingsMenu.Page.Sound);
                yield return Frames(2);

                // Mouse flow: click REPORT A BUG, open email & logs, copy email, back.
                Click(Drawer, 1020, 630);
                Assert.IsTrue(Drawer.IsBugReportOpen, "REPORT A BUG did not open the modal");
                Draw(Drawer);
                Click(Drawer, 415, 529); // Open email & logs
                Assert.AreEqual(2, opened.Count, "Open email & logs should open mailto and log folder");
                StringAssert.StartsWith("mailto:" + BugReport.Email, opened[0]);
                Draw(Drawer);
                Click(Drawer, 660, 529); // Copy email
                Assert.AreEqual(BugReport.Email, GUIUtility.systemCopyBuffer);
                Click(Drawer, 886, 529); // Back
                Assert.IsFalse(Drawer.IsBugReportOpen);
                Assert.IsTrue(Drawer.IsOpen, "closing bug report should stay in Settings");

                // Gamepad flow: down to bottom bar, right to REPORT A BUG, confirm, copy email, East to close.
                for (int i = 0; i < 3; i++) yield return Press(pad, GamepadButton.DpadDown);
                yield return Press(pad, GamepadButton.DpadRight);
                yield return Press(pad, GamepadButton.South);
                Assert.IsTrue(Drawer.IsBugReportOpen, "gamepad did not open Report a bug");
                GUIUtility.systemCopyBuffer = "";
                yield return Press(pad, GamepadButton.DpadRight);
                yield return Press(pad, GamepadButton.South);
                Assert.AreEqual(BugReport.Email, GUIUtility.systemCopyBuffer, "gamepad did not copy email");
                yield return Press(pad, GamepadButton.East);
                Assert.IsFalse(Drawer.IsBugReportOpen, "B did not close Report a bug");
                Drawer.SetOpen(false);
            }
            finally { BugReport.OpenUrl = null; }
        }

        [UnityTest] public IEnumerator ThePrivacyNoticeComesBeforeAnythingOnline() => Play(Notice());
        private IEnumerator Notice()
        {
            var keyboard = Plug<Keyboard>();
            PersonalSettings.Current.privacySeen = 0;
            int opened = 0;
            Ui.AfterNotice(() => opened++);
            Draw(Ui);
            yield return Press(keyboard, Key.RightArrow);
            yield return Press(keyboard, Key.Enter); // Privacy page
            Assert.IsTrue(Get<bool>(Ui, "_legalOpen"));
            Draw(Ui);
            yield return Press(keyboard, Key.Escape);
            Assert.IsFalse(Get<bool>(Ui, "_legalOpen"));
            Click(Ui, 610, 522); // Back
            Assert.AreEqual((0, 0, MatchState.Title), (opened, PersonalSettings.Current.privacySeen, Match.State));

            // From the phone room, Back returns to the phone room.
            Match.OpenLobby();
            PhoneRoom.Instance.Visible = true;
            Ui.AfterNotice(() => opened++);
            yield return Frames(2);
            yield return Press(keyboard, Key.Escape);
            Assert.AreEqual((0, MatchState.Lobby), (opened, Match.State));
            PhoneRoom.Instance.Visible = false;

            Ui.AfterNotice(() => opened++);
            Click(Ui, 188, 522); // Continue
            Assert.AreEqual(1, opened);
            Assert.AreEqual(PersonalSettings.PrivacyVersion, PersonalSettings.Load().privacySeen);
            Ui.AfterNotice(() => opened++);
            Assert.AreEqual(2, opened, "the notice should show once");

            PersonalSettings.Current.privacySeen = PersonalSettings.PrivacyVersion - 1;
            Ui.AfterNotice(() => opened++);
            Assert.AreEqual(2, opened, "someone who read an older text should see the new one");
            Click(Ui, 188, 522); // Continue
            Assert.AreEqual(3, opened);
        }

        [UnityTest] public IEnumerator CreditsPrivacyAndLicencesCanBeRead() => Play(Legal());
        private IEnumerator Legal()
        {
            var keyboard = Plug<Keyboard>();
            PersonalSettings.Current.onlineId = "test-id";
            Set(Ui, "_installationId", "test-installation");
            foreach (var page in new[] { PartyHudUI.LegalPage.Credits, PartyHudUI.LegalPage.Privacy, PartyHudUI.LegalPage.Licences })
            {
                string text = Resources.Load<TextAsset>("Legal/" + page).text;
                Assert.Greater(text.Length, 200, page.ToString());
                if (page != PartyHudUI.LegalPage.Licences) StringAssert.Contains("antvespolidev@gmail.com", text);
                Ui.OpenLegal(page);
                Draw(Ui);
                yield return Frames(2);
                yield return Hold(keyboard, Key.DownArrow);
                yield return Frames(20);
                yield return Press(keyboard);
                Draw(Ui);
                Assert.Greater(Get<float>(Ui, "_legalScroll"), 0, page + " did not scroll");
            }
            yield return Press(keyboard, Key.E);
            Assert.AreEqual(PartyHudUI.LegalPage.Credits, Get<PartyHudUI.LegalPage>(Ui, "_legalPage"));
            Click(Ui, 624, 72); // Privacy
            Click(Ui, 1070, 634); // COPY ID
            Assert.AreEqual("test-id", GUIUtility.systemCopyBuffer);
            Click(Ui, 1070, 600); // COPY ID, for crash reports
            Assert.AreEqual("test-installation", GUIUtility.systemCopyBuffer);
            Click(Ui, 1070, 72); // CLOSE
            Assert.IsFalse(Get<bool>(Ui, "_legalOpen"));
        }

        [UnityTest] public IEnumerator TheMatchScreensShowEveryClassAndCanPause() => Play(MatchScreens());
        private IEnumerator MatchScreens()
        {
            Config.match.battleTitleSeconds = .25f;
            Config.match.roundStartCountdown = .25f;
            foreach (var def in ClassCatalog.All)
            {
                // Keep the full drawbridge/walk-in entrance on the first class; the others still draw and transition cleanly.
                Config.match.entranceSeconds = def.Id == ClassCatalog.All[0].Id ? 4f : .4f;
                // The person at this PC has the first seat.
                Playtest.Seat(Match, def.Id, ClassId.Templar);
                Match.Slots[0].IsBot = false;
                Match.StartNewMatch();
                yield return Frames(4);
                Draw(Ui);
                yield return Until(() => Match.EntranceRemaining <= 0, "the entrance never ended");
                yield return Frames(3);
                Draw(Ui); // A number
                yield return Until(() => Match.IsGameplayActive, "the match did not start");
                Draw(Ui); // BATTLE!
                var relic = Relics.All[(int)def.Id % Relics.All.Length];
                RelicShrine.Spawn(Vector3.zero, relic);
                Draw(Ui); // Its picture
                Match.Fighters[0].TakeRelic(relic);
                if (def.Id == ClassId.Bandit) Match.Fighters[0].ActivateStealth(2);
                yield return Frames(2);
                Draw(Ui);
                Draw(Object.FindAnyObjectByType<FloatingTextOverlay>());
                Match.ReturnToLobby();
                yield return null;
            }

            Config.match.entranceSeconds = Config.match.battleTitleSeconds = Config.match.roundStartCountdown = 0;
            Playtest.StartMatch(Match, ClassCatalog.All.Select(c => c.Id).ToArray());
            yield return Wait(1);
            Match.Fighters[7].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
            yield return Frames(2);
            Draw(Ui);
            Click(Ui, 1096, 80); // Pause
            Assert.IsTrue(Match.IsPaused);
            Click(Ui, 260, 353); // Resume
            Assert.IsFalse(Match.IsPaused);
            var measured = Get<System.Collections.IDictionary>(Ui, "_measured");
            Draw(Ui);
            int texts = measured.Count;
            Draw(Ui);
            Assert.Greater(texts, 0);
            Assert.AreEqual(texts, measured.Count, "drawing the same screen again should measure nothing new");
            Match.Pause(true);
            Click(Ui, 260, 406); // Settings
            Assert.IsTrue(Drawer.IsOpen);
            Drawer.SetOpen(false);
            Click(Ui, 260, 459); // Return to party
            Assert.AreEqual(MatchState.Lobby, Match.State);
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            Click(Ui, 1210, 80); // Lobby
            Assert.AreEqual(MatchState.Lobby, Match.State);
        }

        [UnityTest] public IEnumerator LargerTextAndTeamMarksFitTheMatch() => Play(LargeText());
        private IEnumerator LargeText()
        {
            var mine = PersonalSettings.Current;
            Config.match.teamMode = true;
            foreach (int fighters in new[] { 4, 8 })
            {
                Playtest.StartMatch(Match, ClassCatalog.All.Take(fighters).Select(c => c.Id).ToArray());
                yield return Until(() => Match.IsGameplayActive, "the match did not start");
                Draw(Ui);
                var tags = Get<Rect[]>(Ui, "_healthLabels");
                Assert.AreEqual(100, tags[0].width, "the tags should not change by themselves");
                mine.textScale = PersonalSettings.MaxTextScale;
                mine.teamMarks = true;
                Draw(Ui);
                int shown = Get<int>(Ui, "_labelCount");
                Assert.AreEqual(fighters, shown);
                for (int i = 0; i < shown; i++)
                {
                    Assert.AreEqual(128 * 1.3f, tags[i].width, .01f);
                    Assert.IsTrue(tags[i].xMin >= 0 && tags[i].xMax <= 1280 && tags[i].yMax <= 720, "a tag is off the screen");
                    for (int j = 0; j < i; j++) Assert.IsFalse(tags[i].Overlaps(tags[j]), "two tags cover each other");
                }
                Assert.IsTrue(Get<Texture2D>(Ui, "_sun") != null && Get<Texture2D>(Ui, "_moon") != null, "no team marks");
                mine.textScale = 1;
                mine.teamMarks = false;
                Match.ReturnToLobby();
                yield return null;
            }
        }

        [UnityTest] public IEnumerator TheLeaderboardOffersARematch() => Play(Leaderboard());
        private IEnumerator Leaderboard()
        {
            var keyboard = Plug<Keyboard>();
            Config.match.pointsToWin = 2;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            yield return Wait(.5f);
            for (int round = 1; round <= 2; round++)
            {
                yield return Until(() => Match.IsGameplayActive, "the round did not start");
                yield return Wait(.5f);
                Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
                yield return Until(() => Match.State == MatchState.Standings || Match.State == MatchState.MatchOver, "no scores", 15);
                Draw(Ui);
            }
            Click(Ui, 522, 596); // Rematch
            Assert.AreEqual(1, Match.RoundNumber);
            Set(Match.Slots[0], "Score", 1);
            yield return Until(() => Match.IsGameplayActive, "the rematch did not start");
            yield return Wait(.5f);
            Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.MatchOver, "the match did not end", 15);
            yield return Press(keyboard, Key.Escape);
            Assert.AreEqual(MatchState.Lobby, Match.State);
        }

        [UnityTest] public IEnumerator MashingJumpDoesNotSkipTheResults() => Play(ResultsStay());
        private IEnumerator ResultsStay()
        {
            var keyboard = Plug<Keyboard>();
            Config.match.pointsToWin = 1;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            yield return Wait(.5f);
            Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.MatchOver, "the match did not end", 15);
            for (int i = 0; i < 4; i++) yield return Press(keyboard, Key.Space);
            Assert.AreEqual(MatchState.MatchOver, Match.State, "the results were skipped at once");
            float shown = Time.unscaledTime;
            yield return Until(() => Time.unscaledTime - shown > 1.6f, "time stood still", 5);
            yield return Press(keyboard, Key.Space);
            Assert.AreNotEqual(MatchState.MatchOver, Match.State, "Space should start a rematch after a moment");
        }

        [UnityTest] public IEnumerator KeysAndGamepadsWorkInTheLobby() => Play(LobbyInput());
        private IEnumerator LobbyInput()
        {
            EmptySeats();
            Match.ToggleSlotMode(0);
            Match.SetSlotClass(0, ClassCatalog.GetByIndex(3).Id);
            Draw(Ui);
            var keyboard = Plug<Keyboard>();
            yield return Press(keyboard, Key.D);
            Assert.AreEqual(ClassCatalog.GetByIndex(4).Id, Match.Slots[0].SelectedClass);
            yield return Press(keyboard, Key.A);
            Assert.AreEqual(ClassCatalog.GetByIndex(3).Id, Match.Slots[0].SelectedClass);

            var pad = Plug<Gamepad>();
            yield return Press(pad, GamepadButton.South);
            var seat = Match.Slots.Find(s => s.Pad >= 0);
            Assert.IsNotNull(seat, "the gamepad did not join");
            var picked = seat.SelectedClass;
            yield return Press(pad, GamepadButton.DpadRight);
            Assert.AreNotEqual(picked, seat.SelectedClass);
            yield return Press(pad, GamepadButton.DpadLeft);
            Assert.AreEqual(picked, seat.SelectedClass);
            int team = seat.TeamIndex;
            yield return Press(pad, GamepadButton.West);
            Assert.AreEqual(1 - team, seat.TeamIndex);
            yield return Press(pad, GamepadButton.East);
            Assert.IsFalse(seat.IsJoined);
            yield return Press(pad, GamepadButton.South);
            yield return Press(pad, GamepadButton.Start);
            Assert.AreNotEqual(MatchState.Lobby, Match.State, "Start did not start");
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
            yield return Press(pad, GamepadButton.Start);
            Assert.IsTrue(Match.IsPaused);
            yield return Press(keyboard, Key.Escape);
            Assert.IsFalse(Match.IsPaused);
        }

        [UnityTest] public IEnumerator ThePhoneRoomOpensAndCloses() => Play(PhoneScreen());
        private IEnumerator PhoneScreen()
        {
            var room = PhoneRoom.Instance;
            Click(Ui, 420, 230); // PHONE QR
            Assert.IsTrue(room.Visible && room.Room.Length == 4, room.Error);
            Draw(Ui);
            string url = room.Url;
            Click(Ui, 278, 593); // COPY LINK
            Assert.AreEqual(url, GUIUtility.systemCopyBuffer);
            Click(Ui, 660, 492); // SWITCH NETWORK
            StringAssert.Contains(room.Room, room.Url);
            Match.ToggleSlotMode(0);
            Click(Ui, 800, 456); // Clear bots and free all seats
            Assert.IsTrue(Match.Slots.All(s => !s.IsJoined));
            Click(Ui, 1025, 127); // CLOSE (ESC)
            Assert.IsFalse(room.Visible);
            Draw(Ui);
            room.Open();
            yield return Press(Plug<Keyboard>(), Key.Escape);
            Assert.IsFalse(room.Visible);
            room.Open();
            Match.ToggleSlotMode(0);
            Match.ToggleSlotMode(1);
            Click(Ui, 940, 528); // START BRAWL
            Assert.AreNotEqual(MatchState.Lobby, Match.State);
            Match.ReturnToLobby();
            room.Open();
            Click(Ui, 660, 528); // CLOSE ROOM
            Assert.IsNull(room.Room);
        }

        [UnityTest] public IEnumerator PlayOnlineShowsTheCode() => Play(OnlinePanel());
        private IEnumerator OnlinePanel()
        {
            var room = OnlineRoom.Instance;
            string name = room.PlayerName;
            Set(Ui, "_onlineOpen", true);
            Set(Ui, "_onlineCode", "NOPE22");
            Draw(Ui);
            Click(Ui, 570, 456); // Join game
            yield return Until(() => room.Notice != null, "a wrong code gave no message", 5);
            yield return Frames(2);
            Draw(Ui);
            Assert.AreEqual(OnlineRoom.NoSuchGame, room.Notice);
            Set(Ui, "_onlineCode", "AB");
            Click(Ui, 570, 456);
            Assert.AreEqual(OnlineStatus.Off, room.Status, "a short code should not even try");
            Click(Ui, 230, 456); // Create private game
            yield return Until(() => room.IsHost, "could not host", 5);
            yield return Frames(2);
            Set(Ui, "_onlineOpen", true);
            Click(Ui, 400, 409); // COPY CODE
            Assert.AreEqual(room.Code, GUIUtility.systemCopyBuffer);
            Click(Ui, 284, 510); // Back to the lobby
            Draw(Ui);
            GUIUtility.systemCopyBuffer = "";
            Click(Ui, 464, 230); // COPY, in the lobby
            Assert.AreEqual(room.Code, GUIUtility.systemCopyBuffer);
            Click(Ui, 110, 39); // ONLINE 1/8
            Assert.IsTrue(Get<bool>(Ui, "_onlineOpen"));
            Click(Ui, 516, 510); // Close game
            Assert.AreEqual(OnlineStatus.Off, room.Status);
            Assert.AreEqual(MatchState.Title, Match.State);

            Match.OpenLobby();
            Set(Ui, "_onlineOpen", true);
            Click(Ui, 660, 190); // BACK
            Assert.AreEqual(MatchState.Title, Match.State);
            room.PlayerName = name;
        }
    }

    /// <summary>The opening, the title fight and the main menu.</summary>
    public class TitleTests : GameTest
    {
        protected override bool StartsOnTitle => true;
        private static PartyHudUI Ui => Object.FindAnyObjectByType<PartyHudUI>();

        [UnityTest] public IEnumerator TheTitleLeadsToALocalGame() => Play(Local());
        private IEnumerator Local()
        {
            Config.title.introSeconds = 1;
            Draw(Ui);
            yield return Frames(3);
            Set(Ui, "_titleTime", 6f);
            yield return Frames(3);
            Draw(Ui);
            var battle = Object.FindAnyObjectByType<TitleBattle>();
            Assert.IsTrue(battle != null && battle.Picture != null, "nobody fights on the title");
            var keyboard = Plug<Keyboard>();
            yield return Press(keyboard, Key.Space);
            Assert.IsTrue(Get<bool>(Ui, "_menuOpen"));
            Set(Ui, "_menuTime", 1f);
            yield return Press(keyboard, Key.RightArrow);
            Assert.AreEqual(1, Get<int>(Ui, "_menuPick"));
            yield return Press(keyboard, Key.DownArrow);
            Assert.AreEqual(2, Get<int>(Ui, "_menuPick")); // Tutorial
            yield return Press(keyboard, Key.UpArrow);
            yield return Press(keyboard, Key.LeftArrow);
            Assert.AreEqual(0, Get<int>(Ui, "_menuPick"));
            yield return Press(keyboard, Key.DownArrow);
            Assert.AreEqual(1, Get<int>(Ui, "_menuPick"), "Down skipped Play online");
            yield return Press(keyboard, Key.DownArrow);
            yield return Press(keyboard, Key.RightArrow);
            yield return Press(keyboard, Key.Enter);
            var settings = Object.FindAnyObjectByType<SettingsMenu>();
            Assert.IsTrue(settings.IsOpen, "Settings did not open from the main menu");
            yield return Press(keyboard, Key.Escape);
            Assert.IsTrue(!settings.IsOpen && Get<bool>(Ui, "_menuOpen"));
            Click(Ui, 235, 534); // Credits & legal
            Assert.IsTrue(Get<bool>(Ui, "_legalOpen"));
            yield return Frames(2);
            yield return Press(keyboard, Key.Escape);
            Draw(Ui, 234, 534);
            Assert.AreEqual(4, Get<int>(Ui, "_menuPick"));
            yield return Press(keyboard, Key.DownArrow);
            yield return Press(keyboard, Key.RightArrow); // Past Quit, to the language
            Assert.AreEqual(6, Get<int>(Ui, "_menuPick"));
            yield return Press(keyboard, Key.Enter);
            Assert.IsTrue(settings.IsOpen && settings.Current == SettingsMenu.Page.Screen, "the language button did not open its setting");
            yield return Press(keyboard, Key.Escape);
            Draw(Ui, 272, 295);
            Assert.AreEqual(1, Get<int>(Ui, "_menuPick"), "the mouse should pick what it is over");
            Click(Ui, 271, 181); // Local game
            Draw(Ui);
            yield return Until(() => Match.State == MatchState.Lobby, "the lobby did not open", 5);
            yield return Frames(2);
            Assert.IsNull(Object.FindAnyObjectByType<TitleBattle>(), "the title fight should be gone");
            for (int i = 0; i < 40; i++) { Draw(Ui); yield return null; }
            Assert.Less(Get<float>(Ui, "_titleFade"), 0, "the lobby stayed dark");
        }

        [UnityTest] public IEnumerator TheMenuWaitsForTheFadeAndKeepsFocus() => Play(MenuFocus());
        private IEnumerator MenuFocus()
        {
            var pad = Plug<Gamepad>();
            yield return Frames(3);
            yield return Press(pad, GamepadButton.South);
            Set(Ui, "_menuTime", 0f);
            Click(Ui, 273, 181);
            Assert.Less(Get<float>(Ui, "_titleFade"), 0, "an invisible choice was activated");
            Set(Ui, "_menuTime", 1f);
            Draw(Ui, 255, 290);
            yield return Press(pad, GamepadButton.DpadDown);
            Draw(Ui, 255, 290);
            Assert.AreEqual(2, Get<int>(Ui, "_menuPick"), "a stationary pointer took focus back");
            yield return Press(pad, GamepadButton.DpadUp);
            Assert.AreEqual(1, Get<int>(Ui, "_menuPick"));
            Click(Ui, 236, 486);
            Assert.IsTrue(Object.FindAnyObjectByType<SettingsMenu>().IsOpen);
            yield return Press(pad, GamepadButton.East);
            Assert.IsFalse(Object.FindAnyObjectByType<SettingsMenu>().IsOpen);
            Assert.IsTrue(Get<bool>(Ui, "_menuOpen"));
        }

        [UnityTest] public IEnumerator TheMenuOpensOnlinePlayWithAGamepad() => Play(OnlineByPad());
        private IEnumerator OnlineByPad()
        {
            var pad = Plug<Gamepad>();
            yield return Frames(3);
            yield return Press(pad, GamepadButton.South);
            Assert.IsTrue(Get<bool>(Ui, "_menuOpen"));
            Set(Ui, "_menuTime", 1f);
            yield return Press(pad, GamepadButton.DpadRight);
            yield return Press(pad, GamepadButton.South);
            yield return Until(() => Match.State == MatchState.Lobby, "the lobby did not open", 5);
            Assert.IsTrue(Get<bool>(Ui, "_onlineOpen"));
        }
    }
}
