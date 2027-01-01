using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
using UnityEngine.TestTools;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace RelicRumble.Tests
{
    /// <summary>The language files and the text system, without starting the game.</summary>
    public class LanguageFileTests
    {
        internal static IEnumerable<string> Translated => Words.Languages.Skip(1).Select(l => l.Code);

        [SetUp] public void Fresh() => GameTest.UseTestSettings();

        [TearDown]
        public void Back()
        {
            Words.Missing = null;
            PersonalSettings.Folder = null;
            PersonalSettings.Load();
        }

        private static Dictionary<string, string> Phones(string code) =>
            Words.Read(Resources.Load<TextAsset>("Languages/Phones/" + code).text);

        private static string[] Values(string text) => Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToArray();

        [Test]
        public void EveryLanguageHasTheSameTextsAndValues()
        {
            foreach (var load in new Func<string, Dictionary<string, string>>[] { Words.Load, Phones })
            {
                var first = load("fr");
                Assert.Greater(first.Count, 90);
                Assert.IsTrue(first.Keys.Any(k => k.Contains("Relic Rumble")), "missing Relic Rumble key");
                foreach (string code in Translated)
                {
                    var texts = load(code);
                    CollectionAssert.AreEquivalent(first.Keys, texts.Keys, code);
                    foreach (var pair in texts)
                    {
                        CollectionAssert.AreEqual(Values(pair.Key), Values(pair.Value), $"{code}: {pair.Key}");
                        StringAssert.DoesNotContain("Relic Fu", pair.Key, code);
                        StringAssert.DoesNotContain("Relic Fu", pair.Value, code);
                    }
                }
            }
        }

        [Test]
        public void TheFontsHaveEveryLetter()
        {
            FontEngine.InitializeFontEngine();
            foreach (string code in Words.Languages.Select(l => l.Code))
            {
                // Every language shows the names of the others.
                var letters = new HashSet<char>(string.Concat(Words.Languages.Select(l => l.Name)));
                foreach (string text in Words.Load(code).Values) letters.UnionWith(text + text.ToUpperInvariant());
                foreach (string page in new[] { "Credits", "Privacy" })
                    letters.UnionWith(Resources.Load<TextAsset>(code == "en" ? "Legal/" + page : $"Legal/{code}/{page}").text);
                letters.RemoveWhere(char.IsControl);
                PersonalSettings.Current.language = code;
                foreach (string name in new[] { "Alegreya", "AlegreyaMedium", "AlegreyaItalic", "Grenze" })
                {
                    var font = Words.LoadFont(name);
                    Assert.AreEqual(!Words.Dense, font == Resources.Load<Font>("Scenery/" + name), $"{code} uses the wrong {name}");
                    Assert.AreEqual(FontEngineError.Success, FontEngine.LoadFontFace(font, 20), name);
                    string lost = string.Concat(letters.Where(c => !FontEngine.TryGetGlyphWithUnicodeValue(c, GlyphLoadFlags.LOAD_NO_BITMAP, out Glyph _)));
                    Assert.IsEmpty(lost, $"{name} can't draw these in {code}");
                }
            }
        }

        [Test]
        public void EveryLanguageHasItsLegalPages()
        {
            foreach (string page in new[] { "Credits", "Privacy" })
            {
                string english = Resources.Load<TextAsset>("Legal/" + page).text;
                StringAssert.Contains("Relic Rumble", english, $"en {page}");
                StringAssert.DoesNotContain("Relic Fu", english, $"en {page}");
                foreach (string code in Translated)
                {
                    string text = Resources.Load<TextAsset>($"Legal/{code}/{page}").text;
                    Assert.AreNotEqual(english, text);
                    StringAssert.Contains("antvespolidev@gmail.com", text);
                    StringAssert.Contains("Relic Rumble", text, $"{code} {page}");
                    StringAssert.DoesNotContain("Relic Fu", text, $"{code} {page}");
                    Assert.AreEqual(Regex.Matches(english, "(?m)^# ").Count, Regex.Matches(text, "(?m)^# ").Count, $"{code} {page} misses a part");
                }
            }
        }

        [Test]
        public void TheChoiceIsKeptAndBadFilesFallBackToEnglish()
        {
            PersonalSettings.Current.language = "fr";
            PersonalSettings.Save();
            PersonalSettings.Load();
            Assert.AreEqual("fr", Words.Code);
            Assert.AreEqual("Réglages", Words.Show("Settings"));
            Assert.AreEqual("Not in the file", Words.Show("Not in the file"));
            PersonalSettings.Current.language = "xx";
            Assert.AreEqual(Words.For(Application.systemLanguage), Words.Code, "an unknown language should mean Windows' own");

            var damaged = Words.Read("Settings\r\nRéglages\r\n\r\nNo translation\n\nThree\nlines\nhere\n\nEmpty\n  \n\nQuit\nQuitter");
            CollectionAssert.AreEquivalent(new[] { "Settings", "Quit" }, damaged.Keys);
            Assert.IsEmpty(Words.Read(null));

            Assert.AreEqual(("de", "es", "fr", "it", "pl", "pt-BR"), (Words.For(SystemLanguage.German), Words.For(SystemLanguage.Spanish),
                Words.For(SystemLanguage.French), Words.For(SystemLanguage.Italian), Words.For(SystemLanguage.Polish), Words.For(SystemLanguage.Portuguese)));
            Assert.AreEqual(("ru", "zh-Hans", "zh-Hans", "ja", "ko"), (Words.For(SystemLanguage.Russian), Words.For(SystemLanguage.Chinese),
                Words.For(SystemLanguage.ChineseSimplified), Words.For(SystemLanguage.Japanese), Words.For(SystemLanguage.Korean)));
            Assert.AreEqual("en", Words.For(SystemLanguage.Finnish));
            Assert.AreEqual("en", Words.For(SystemLanguage.ChineseTraditional), "it is read by other people than Simplified Chinese");
        }

        [Test]
        public void PackedTextsReadWellInEveryLanguage()
        {
            string feed = Words.Pack("{0} felled {1} ({2})", Words.Name("Priest"), Words.Name("Bot 3"), "Fireball");
            string round = Words.Pack("ROUND {0} • {1}", 2, Words.Upper("Cinder Forge"));
            Assert.AreEqual("Priest felled Bot 3 (Fireball)", Words.Show(feed));
            Assert.AreEqual("ROUND 2 • CINDER FORGE", Words.Show(round));
            Assert.AreEqual("Player 2", Words.Show(Words.Name("Player 2")));

            PersonalSettings.Current.language = "fr";
            Assert.AreEqual("Priest a terrassé Bot 3 (Boule de feu)", Words.Show(feed), "a typed name must not be translated");
            Assert.AreEqual("MANCHE 2 • FORGE DES BRAISES", Words.Show(round));
            Assert.AreEqual("Joueur 2", Words.Show(Words.Name("Player 2")));
            Assert.AreEqual("Prêtre", Words.Show("Priest"));
            Assert.AreEqual("Quit", Words.Show(Words.Raw("Quit")));
            Assert.AreEqual("", Words.Show(null));

            // Another PC can send anything.
            for (int length = 0; length < feed.Length; length++) Assert.DoesNotThrow(() => Words.Show(feed.Substring(0, length)));
            string deep = "x";
            for (int i = 0; i < 40; i++) deep = Words.Upper(deep);
            Assert.AreEqual("", Words.Show(deep));
        }

        [Test]
        public void ThePhonePageSpeaksTheLanguageOfThisPc()
        {
            CollectionAssert.AreEqual(Resources.Load<TextAsset>("Controller").bytes, PhonePage.Controller(), "English should be served as it is");
            string english = PhonePage.Unzip(PhonePage.Controller());
            StringAssert.Contains("Relic Rumble", english);
            StringAssert.Contains("relicrumble-room-", english);
            StringAssert.DoesNotContain("Relic Fu", english);
            StringAssert.DoesNotContain("relicfu-", english);
            StringAssert.DoesNotContain("relicfu_", english);
            string bridge = PhonePage.Unzip(Resources.Load<TextAsset>("Bridge").bytes);
            StringAssert.Contains("Relic Rumble", bridge);
            StringAssert.Contains("relicrumble-room-", bridge);
            StringAssert.DoesNotContain("Relic Fu", bridge);
            StringAssert.DoesNotContain("relicfu-", bridge);
            foreach (string code in Translated)
            {
                PersonalSettings.Current.language = code;
                string page = PhonePage.Unzip(PhonePage.Controller());
                StringAssert.Contains($"<html lang=\"{code}\">", page);
                StringAssert.Contains(Phones(code)["JOIN ARENA"], page);
                StringAssert.DoesNotContain("TEXTS;", page);
                Assert.Less(page.IndexOf("MutationObserver(changes", StringComparison.Ordinal), page.IndexOf("<body", StringComparison.Ordinal), "the script has to come first");
                StringAssert.Contains(@"/[^\p{L}\p{N}_\s\-'.!]/gu", page);
                // The page can change without this game noticing, so make sure its texts are still there.
                foreach (string text in new[] { "JOIN ARENA", "TAP WHEN READY", "MOVE & AIM", "ELIMINATED", "Reconnecting to host..." }) StringAssert.Contains(text, english);
            }
        }
    }

    /// <summary>Draws the real screens in every language.</summary>
    public class LanguageScreenTests : GameTest
    {
        private static PartyHudUI Ui => UnityEngine.Object.FindAnyObjectByType<PartyHudUI>();
        private static SettingsMenu Drawer => UnityEngine.Object.FindAnyObjectByType<SettingsMenu>();

        private readonly struct Label
        {
            public readonly string Text;
            public readonly int Wanted, Size;
            public readonly bool Fits;
            public Label(string text, int wanted, int size, bool fits) { Text = text; Wanted = wanted; Size = size; Fits = fits; }
        }

        [TearDown]
        public void StopListening()
        {
            Words.Missing = null;
            PartyHudUI.Drawn = null;
        }

        private static List<Label> Read(string code, MonoBehaviour menu)
        {
            var labels = new List<Label>();
            PersonalSettings.Current.language = code;
            PartyHudUI.Drawn = (text, wanted, size, fits) => labels.Add(new Label(text, wanted, size, fits));
            Draw(menu);
            PartyHudUI.Drawn = null;
            PersonalSettings.Current.language = "en";
            return labels;
        }

        private static float Width(string text)
        {
            var measure = typeof(PartyHudUI).GetMethod("Measure", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(measure, "PartyHudUI.Measure was renamed, so update this test");
            return ((Vector2)measure.Invoke(Ui, new object[] { text, 12, null, 0f })).x;
        }

        /// <summary>Draws one screen in English and in every other language, and compares them text by text.</summary>
        private static void Compare(string screen, MonoBehaviour menu, bool sizes = true)
        {
            var english = Read("en", menu);
            Assert.IsNotEmpty(english, screen + " drew nothing");
            foreach (var label in english) StringAssert.DoesNotContain("Relic Fu", label.Text, screen);
            foreach (string code in LanguageFileTests.Translated) CompareWith(code, screen, menu, sizes, english);
        }

        private static void CompareWith(string code, string screen, MonoBehaviour menu, bool sizes, List<Label> english)
        {
            var missing = new List<string>();
            Words.Missing = missing;
            var other = Read(code, menu);
            Words.Missing = null;
            Assert.IsEmpty(string.Join(" | ", missing.Distinct()), $"{screen} has no {code} for these");
            foreach (var label in other) StringAssert.DoesNotContain("Relic Fu", label.Text, $"{screen} ({code})");
            if (!sizes) return;
            Assert.AreEqual(english.Count, other.Count, $"{screen} draws other things in {code}");
            for (int i = 0; i < other.Count; i++)
            {
                Assert.GreaterOrEqual(other[i].Size, english[i].Size * .75f, $"{screen}: \"{other[i].Text}\" gets too small in {code}");
                Assert.IsTrue(other[i].Fits || !english[i].Fits, $"{screen}: \"{other[i].Text}\" is cut off in {code}");
            }
        }

        [UnityTest] public IEnumerator EveryMenuIsTranslatedAndFits() => Play(Menus());
        private IEnumerator Menus()
        {
            foreach (var slot in Match.Slots) Match.Remove(slot);
            Compare("the empty lobby", Ui);
            var lobbyTitle = Read("en", Ui).FirstOrDefault(l => l.Text == "Relic Rumble");
            Assert.AreEqual("Relic Rumble", lobbyTitle.Text, "the lobby did not show Relic Rumble");
            Assert.AreEqual(lobbyTitle.Wanted, lobbyTitle.Size, "the lobby title shrank");
            Assert.IsTrue(lobbyTitle.Fits, "the lobby title did not fit");
            Match.ToggleSlotMode(0);
            Match.ToggleSlotMode(1);
            Match.ToggleSlotMode(2);
            foreach (var def in ClassCatalog.All)
            {
                Match.SetSlotClass(0, def.Id);
                Compare("the lobby with " + def.Id, Ui);
                Set(Ui, "_lobbySheet", PartyHudUI.LobbySheet.Details);
                Compare("the details for " + def.Id, Ui);
                Set(Ui, "_lobbySheet", PartyHudUI.LobbySheet.None);
            }
            Match.Slots[1].Pad = 0;
            Match.Slots[1].IsBot = false;
            Match.Slots[1].Name = "Gamepad 1";
            Config.match.teamMode = true;
            Config.match.pointsToWin = 1;
            Compare("team selection", Ui);
            Set(Ui, "_lobbySheet", PartyHudUI.LobbySheet.Rules);
            for (int arena = 0; arena <= ArenaThemeBlueprints.Count; arena++)
            {
                Config.arena.arenaPreset = arena;
                Compare("the lobby in teams", Ui);
            }
            Config.match.teamMode = false;
            Config.match.pointsToWin = 10;
            Compare("free-for-all rules", Ui);
            Config.match.teamMode = true;
            Config.match.pointsToWin = 1;
            Set(Ui, "_lobbySheet", PartyHudUI.LobbySheet.None);
            Ui.PickingArena = true;
            Compare("the new arenas", Ui);
            Set(Ui, "_arenaPage", 0);
            Compare("the arenas", Ui);
            Ui.PickingArena = false;

            PhoneRoom.Instance.Open();
            Compare("the phone room", Ui);
            PhoneRoom.Instance.CloseRoom();
            Set(Ui, "_onlineOpen", true);
            Compare("online play", Ui);
            var notice = typeof(OnlineRoom).GetProperty("Notice");
            notice.SetValue(OnlineRoom.Instance, OnlineRoom.Explain("build"));
            Compare("another version", Ui);
            notice.SetValue(OnlineRoom.Instance, null);

            var updates = new Playtest.LocalUpdates { Version = "1.0.1234" };
            GameUpdater.Source = updates;
            _ = GameUpdater.Instance.Check();
            yield return Until(() => updates.Downloads == 1, "the update did not start");
            Compare("an update", Ui);
            updates.Finish(new IOException("test"));
            yield return Until(() => GameUpdater.Instance.Stage == UpdateStage.Failed, "the update did not fail");
            Compare("a failed update", Ui);
            GameUpdater.Instance.Forget();
            Set(Ui, "_onlineOpen", false);

            Drawer.SetOpen(true);
            foreach (SettingsMenu.Page page in Enum.GetValues(typeof(SettingsMenu.Page)))
            {
                Drawer.SetOpen(true, page);
                if (page == SettingsMenu.Page.Controls)
                {
                    foreach (BindDevice device in Enum.GetValues(typeof(BindDevice)))
                    {
                        Set(Drawer, "_controlDevice", device);
                        Compare("settings: Controls " + device, Drawer);
                    }
                    Set(Drawer, "_controlDevice", BindDevice.Keyboard1);
                    Set(Drawer, "_listening", true);
                    Set(Drawer, "_listenDevice", BindDevice.Keyboard1);
                    Set(Drawer, "_listenAction", BindAction.Attack);
                    Compare("settings: listening key", Drawer);
                    Set(Drawer, "_controlDevice", BindDevice.Gamepad);
                    Set(Drawer, "_listenDevice", BindDevice.Gamepad);
                    Compare("settings: listening pad", Drawer);
                    Set(Drawer, "_listening", false);
                    foreach (string msg in new[] { "That key is already used.", "That button is already used.", "That key can't be used." })
                    {
                        Set(Drawer, "_toastMessage", msg);
                        Compare("settings: toast " + msg, Drawer);
                    }
                    Set(Drawer, "_toastMessage", "");
                }
                else Compare("settings: " + page, Drawer);
            }
            Drawer.SetOpen(true, SettingsMenu.Page.Sound);
            Drawer.OpenBugReport();
            Compare("report a bug", Drawer);
            Set(Drawer, "_bugOpened", true);
            Compare("report a bug opened", Drawer);
            Set(Drawer, "_bugOpen", false);
            Drawer.SetOpen(false);

            PersonalSettings.Current.privacySeen = 0;
            Ui.AfterNotice(() => { });
            Compare("the privacy notice", Ui);
            Set(Ui, "_noticeThen", null);
            Set(Ui, "_installationId", "test-installation");
            foreach (PartyHudUI.LegalPage page in Enum.GetValues(typeof(PartyHudUI.LegalPage)))
            {
                Ui.OpenLegal(page);
                Compare("legal: " + page, Ui, false);
                if (page == PartyHudUI.LegalPage.Credits)
                    Assert.IsTrue(Read("en", Ui).Any(l => l.Text == "Relic Rumble"), "Credits did not show Relic Rumble");
            }
            Set(Ui, "_legalOpen", false);

            Match.OpenMenu();
            yield return Frames(3);
            Set(Ui, "_titleTime", 6f);
            yield return Frames(2);
            var titleLabels = Read("en", Ui);
            Assert.IsTrue(titleLabels.Any(l => l.Text == "Relic Rumble"), "the title screen did not show Relic Rumble");
            foreach (var label in titleLabels) StringAssert.DoesNotContain("Relic Fu", label.Text, "the title screen");
            Match.OpenLobby();
            yield return null;
        }

        [UnityTest] public IEnumerator EveryFightIsTranslatedAndFits() => Play(Fights());
        private IEnumerator Fights()
        {
            Config.match.battleTitleSeconds = .25f;
            Config.match.roundStartCountdown = .35f;
            Config.match.roundEndDelay = .2f;
            Config.match.pointsToWin = 2;
            foreach (var def in ClassCatalog.All)
            {
                Playtest.Seat(Match, def.Id, ClassId.Templar);
                Match.Slots[0].IsBot = false;
                Match.StartNewMatch();
                yield return Frames(4);
                Compare("the countdown", Ui);
                yield return Until(() => Match.IsGameplayActive, "the match did not start");
                yield return Frames(2);
                Compare("BATTLE!", Ui);
                yield return Until(() => Match.TitleRemaining <= 0, "BATTLE! never went");
                var relic = Relics.All[(int)def.Id % Relics.All.Length];
                RelicShrine.Spawn(new Vector3(-4, 0, -4), relic);
                Compare("a new relic", Ui);
                Match.Fighters[0].TakeRelic(relic);
                if (def.Id == ClassId.Bandit) Match.Fighters[0].ActivateStealth(2);
                yield return Frames(2);
                Compare("a fight with " + def.Id, Ui);
                Assert.IsNotNull(Resources.Load<Texture2D>("Scenery/Hud/Crest" + def.Id), def.Id + " has no crest");
                foreach (var language in Words.Languages)
                {
                    PersonalSettings.Current.language = language.Code;
                    string hint = Words.Show(def.AbilityShortHint);
                    Assert.Less(Width(hint), 388, $"\"{hint}\" needs a second line in {language.Code}");
                }
                PersonalSettings.Current.language = "en";
                Match.ReturnToLobby();
                yield return null;
            }
            Config.match.battleTitleSeconds = Config.match.roundStartCountdown = 0;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            Match.Pause(true);
            Compare("the pause menu", Ui);
            Match.Pause(false);
            for (int round = 1; round <= 2; round++)
            {
                yield return Until(() => Match.IsGameplayActive, "the round did not start");
                yield return Wait(.5f);
                Match.Fighters[1].ReceiveLethalHit(round == 1 ? Match.Fighters[0] : null, Vector3.left, "Fireball");
                yield return Frames(2);
                Compare("a knockout", Ui);
                yield return Until(() => Match.State == MatchState.Standings || Match.State == MatchState.MatchOver, "no scores", 15);
                Compare("the scores", Ui);
            }
        }

        [UnityTest] public IEnumerator TheTutorialIsTranslatedAndFits() => Play(Lessons());
        private IEnumerator Lessons()
        {
            Match.OpenMenu();
            yield return Frames(3);
            Set(Ui, "_titleTime", 6f);
            Set(Ui, "_menuOpen", true);
            Set(Ui, "_menuTime", 1f);
            Compare("the main menu", Ui);
            Set(Ui, "_menuPick", 1);
            Compare("the main menu with Play online selected", Ui);
            Set(Ui, "_menuOpen", false);
            foreach (bool onPad in new[] { false, true })
            {
                Match.StartTutorial(onPad);
                yield return Frames(3);
                foreach (Lesson lesson in Enum.GetValues(typeof(Lesson)))
                {
                    typeof(Tutorial).GetProperty("Lesson").SetValue(Match.Tutorial, lesson);
                    Compare($"lesson {lesson}, gamepad: {onPad}", Ui);
                }
                Match.Pause(true);
                Compare("the tutorial's pause", Ui);
                Match.Pause(false);
                // It still teaches the last lesson, so this knockout ends it.
                Match.Tutorial.Bot.ReceiveLethalHit(Match.Tutorial.Player, Vector3.left, "Fireball");
                yield return Until(() => Match.IsTutorialOver, "the tutorial did not end");
                Compare("the tutorial's end", Ui);
                Match.ReturnToLobby();
                Match.OpenMenu();
            }
        }

        [UnityTest] public IEnumerator HostAndGuestEachReadTheirOwnLanguage() => Play(TwoLanguages());
        private IEnumerator TwoLanguages()
        {
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
            yield return Wait(.5f);
            OnlineFx.Set(OnlineFx.Mode.Record);
            FloatingTextOverlay.Spawn(Vector3.zero, Words.Upper("Winter Hex"), Color.white);
            var callouts = OnlineFx.Take();
            OnlineFx.Set(OnlineFx.Mode.Normal);
            Match.Slots[0].Name = "Ranger"; // Typed by a player
            Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "Fireball");
            yield return Frames(2);

            PersonalSettings.Current.language = "fr";
            var sent = JsonUtility.FromJson<OnlineMatchInfo>(JsonUtility.ToJson(Match.DescribeMatch()));
            StringAssert.Contains("(Boule de feu)", Match.KillFeedText);
            StringAssert.StartsWith("Ranger (Templier) GAGNE LA MANCHE 1", Match.StatusBanner);

            PersonalSettings.Current.language = "ja";
            Set(Match, "_shownRound", sent.countRound); // The arena is already there.
            Match.Follow(sent);
            StringAssert.Contains("（火の玉）", Match.KillFeedText);
            Assert.AreEqual("Ranger（テンプル騎士）がラウンド1を制した！", Match.StatusBanner);
            var overlay = UnityEngine.Object.FindAnyObjectByType<FloatingTextOverlay>();
            Get<IList>(overlay, "_entries").Clear();
            OnlineFx.Replay(callouts, Match.Fighters);
            Assert.AreEqual("冬の呪い", Get<GUIContent>(Get<IList>(overlay, "_entries")[0], "Text").text);
        }
    }
}
