using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RelicRumble.AI;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using UnityEditor;
using UnityEngine;

namespace RelicRumble.Tests
{
    /// <summary>Rules that need no running game: settings, scoring, codes, bot routes and online messages.</summary>
    public class RulesTests
    {
        private byte[] _saved;

        [SetUp]
        public void Keep()
        {
            _saved = File.ReadAllBytes(ConfigManager.StreamingConfigPath);
            GameTest.UseTestSettings();
        }

        [TearDown]
        public void Restore()
        {
            ConfigManager.Return();
            File.WriteAllBytes(ConfigManager.StreamingConfigPath, _saved);
            ConfigManager.Load();
            PersonalSettings.Folder = null;
            PersonalSettings.Load();
        }

        // ---- The build ----

        [Test]
        public void TheGameHasAnIconForEverySize()
        {
            var icons = AppIcon.Load();
            Assert.IsNotEmpty(icons);
            for (int i = 0; i < icons.Length; i++)
            {
                int size = AppIcon.Sizes[i];
                Assert.IsNotNull(icons[i], $"Assets/Icon has no {size}.png");
                Assert.AreEqual((size, size), (icons[i].width, icons[i].height));
            }
        }

        [Test]
        public void TheDesktopPointerClicksAtTheSwordTip()
        {
            var cursor = PlayerSettings.defaultCursor;
            Assert.IsNotNull(cursor);
            var path = AssetDatabase.GetAssetPath(cursor);
            Assert.AreEqual("Assets/KnightCursor.png", path);
            Assert.AreEqual((32, 32), (cursor.width, cursor.height));
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(TextureImporterType.Cursor, importer.textureType);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.IsFalse(importer.mipmapEnabled);

            var tip = PlayerSettings.cursorHotspot;
            Assert.AreEqual(Vector2.one, tip);
            // The hotspot counts down from the top, but GetPixel counts up from the bottom.
            Assert.Greater(cursor.GetPixel((int)tip.x, cursor.height - 1 - (int)tip.y).a, .9f);
        }

        // ---- Arenas ----

        [Test]
        public void EveryArenaHasItsOwnWalls()
        {
            string Shape(WallPlacement wall) => string.Join(" ", wall.Sections.Select(s => $"{s.X:0.0},{s.Z:0.0},{s.AlongZ},{s.Short}"));
            var layouts = Enumerable.Range(1, ArenaThemeBlueprints.Count).Select(ArenaThemeBlueprints.Get).ToArray();
            Assert.AreEqual(layouts.Length, layouts.Select(bp => string.Join(" | ", bp.Walls.Select(Shape))).Distinct().Count());
            // The host sends sixteen sections at most.
            foreach (var bp in layouts) Assert.LessOrEqual(bp.Walls.Sum(wall => wall.Sections.Length), 16, bp.Name);
        }

        // ---- Settings ----

        [Test]
        public void EveryClassHasItsOwnTuning()
        {
            var cfg = GameConfigData.CreateDefault();
            foreach (var def in ClassCatalog.All) Assert.AreEqual(def.Id == ClassId.Warlord ? "Dwarf" : def.Id.ToString(), cfg.GetClassTuning(def.Id).displayName);
            Assert.AreSame(cfg.classes.templar, cfg.GetClassTuning((ClassId)99));
        }

        [Test]
        public void SettingsOutOfRangeAreClamped()
        {
            var cfg = GameConfigData.CreateDefault();
            cfg.match.pointsToWin = 99;
            cfg.match.roundTimeSeconds = 1;
            cfg.combat.fighterMaxHealth = 0;
            cfg.combat.arrowMinSpeed = 30;
            cfg.combat.arrowMaxSpeed = 10;
            foreach (int id in new[] { 0, 10, 11, 12, 13, 14 })
            {
                cfg.arena.arenaPreset = id;
                ConfigManager.Sanitize(cfg);
                Assert.AreEqual(id, cfg.arena.arenaPreset);
            }
            cfg.arena.arenaPreset = 15;
            cfg.arena.trapCount = 9;
            ConfigManager.Sanitize(cfg);
            Assert.AreEqual(15, cfg.match.pointsToWin);
            Assert.AreEqual(15f, cfg.match.roundTimeSeconds);
            Assert.AreEqual(1, cfg.combat.fighterMaxHealth);
            Assert.AreEqual(30f, cfg.combat.arrowMaxSpeed, "arrows can't have a top speed below their lowest");
            Assert.AreEqual(14, cfg.arena.arenaPreset);
            Assert.AreEqual(3, cfg.arena.trapCount);
        }

        [Test]
        public void MissingSectionsAreFilledIn()
        {
            var cfg = new GameConfigData { match = null, movement = null, combat = null, arena = null, title = null, online = null, classes = null };
            ConfigManager.Sanitize(cfg);
            Assert.IsNotNull(cfg.match);
            Assert.IsNotNull(cfg.online);
            Assert.AreEqual("Witch", cfg.classes.witch.displayName);

            cfg.classes = new ClassesConfig { templar = null, ranger = null, necromancer = null, pyromancer = null, bandit = null, warlord = null, witch = null, priest = null };
            ConfigManager.Sanitize(cfg);
            foreach (var def in ClassCatalog.All) Assert.AreEqual(def.Id == ClassId.Warlord ? "Dwarf" : def.Id.ToString(), cfg.GetClassTuning(def.Id).displayName);
        }

        [Test]
        public void OldSavesKeepTheirNumbersButGetTheNewNames()
        {
            var cfg = GameConfigData.CreateDefault();
            cfg.configVersion = 5;
            cfg.classes.bandit.displayName = "Shadowblade";
            cfg.classes.bandit.abilityCooldown = 7.5f;
            cfg.classes.ranger.abilityName = "Old name";
            cfg.classes.bandit.abilityDescription = cfg.classes.witch.abilityDescription = "Old text";
            (cfg.match.battleTitleSeconds, cfg.match.roundStartCountdown) = (3.2f, 4);
            ConfigManager.Sanitize(cfg);
            Assert.AreEqual("Bandit", cfg.classes.bandit.displayName);
            Assert.AreEqual(7.5f, cfg.classes.bandit.abilityCooldown);
            Assert.AreEqual("Hunter's Volley", cfg.classes.ranger.abilityName);
            StringAssert.Contains("5 damage", cfg.classes.bandit.abilityDescription);
            StringAssert.Contains("2 damage", cfg.classes.witch.abilityDescription);
            Assert.AreEqual((1.2f, 4f), (cfg.match.battleTitleSeconds, cfg.match.roundStartCountdown), "only the old standard should change");
            Assert.AreEqual(GameConfigData.CreateDefault().configVersion, cfg.configVersion);
        }

        [Test]
        public void SavesFromBeforeTheLeapGetItsSpeedAndKeepTheirButtons()
        {
            foreach (var (old, now) in new[] { (17.5f, new MovementConfig().dashSpeed), (22f, GameConfigData.CreateHyperChaosPreset().movement.dashSpeed), (25f, 25f) })
            {
                var cfg = GameConfigData.CreateDefault();
                (cfg.configVersion, cfg.movement.dashSpeed) = (8, old);
                ConfigManager.Sanitize(cfg);
                Assert.AreEqual(now, cfg.movement.dashSpeed, "only the game's own speeds should change");
            }

            // The jump button someone chose is their leap button now. Their dash button is free again.
            PersonalSettings.Save();
            string file = File.ReadAllText(PersonalSettings.FilePath);
            StringAssert.Contains("\"k1Jump\": \"Space\"", file);
            File.WriteAllText(PersonalSettings.FilePath, file.Replace("\"k1Jump\": \"Space\"", "\"k1Jump\": \"C\", \"k1Dash\": \"V\""));
            var binds = PersonalSettings.Load().controls;
            Assert.AreEqual("C", binds.Get(BindDevice.Keyboard1, BindAction.Leap));
            Assert.IsFalse(binds.UsesKeyboard("V"));
        }

        [Test]
        public void SettingsSaveReloadAndReset()
        {
            ConfigManager.Load();
            ConfigManager.Current.match.pointsToWin = 9;
            ConfigManager.Save();
            ConfigManager.Current.match.pointsToWin = 2;
            Assert.AreEqual(9, ConfigManager.Load().match.pointsToWin);

            ConfigManager.ResetToDefaults();
            Assert.AreEqual(GameConfigData.CreateDefault().match.pointsToWin, ConfigManager.Load().match.pointsToWin);
        }

        [Test]
        public void PersonalSettingsAreKeptAndNothingElseChangesThem()
        {
            var mine = PersonalSettings.Current;
            Assert.AreEqual(0, mine.privacySeen, "a new player has not read the notice");
            mine.masterVolume = .41f;
            mine.musicVolume = 3;
            mine.vibration = mine.showFps = false;
            mine.frameLimit = 77;
            mine.width = 1600;
            mine.height = 900;
            mine.onlineId = "abc";
            PersonalSettings.Save();
            mine = PersonalSettings.Load();
            Assert.AreEqual(.41f, mine.masterVolume, .0001f);
            Assert.AreEqual(1f, mine.musicVolume);
            Assert.IsFalse(mine.vibration || mine.showFps);
            Assert.AreEqual(60, mine.frameLimit, "a limit that isn't on the list");
            Assert.AreEqual((1600, "abc"), (mine.width, mine.onlineId));

            string before = JsonUtility.ToJson(mine);
            ConfigManager.ApplyPreset("HyperChaos");
            ConfigManager.ResetToDefaults(false);
            ConfigManager.Borrow(JsonUtility.ToJson(GameConfigData.CreateDefault()));
            Assert.AreEqual(before, JsonUtility.ToJson(PersonalSettings.Current));
        }

        [Test]
        public void ADamagedSettingsFileStartsOver()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PersonalSettings.FilePath));
            File.WriteAllText(PersonalSettings.FilePath, "{ not json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("can't be read"));
            Assert.AreEqual(new PersonalSettings().masterVolume, PersonalSettings.Load().masterVolume);
        }

        [Test]
        public void ControlBindingsSurviveRestartRefuseClashesAndSanitize()
        {
            var mine = PersonalSettings.Current;
            var b = mine.controls;

            // Valid remaps across all three devices survive Save/Load.
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard1, BindAction.Attack, "F"));
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard1, BindAction.Ability, ControlBindings.MouseRight));
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard2, BindAction.Attack, "O"));
            Assert.IsTrue(b.TrySet(BindDevice.Gamepad, BindAction.Attack, "RightShoulder"));
            // Setting the same binding again is a no-op success.
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard1, BindAction.Attack, "F"));

            // Clashes on same device and across Keyboard 1 / Keyboard 2 are refused.
            Assert.IsFalse(b.TrySet(BindDevice.Keyboard1, BindAction.Leap, "F"), "same-device clash should be refused");
            Assert.IsFalse(b.TrySet(BindDevice.Keyboard2, BindAction.Leap, "F"), "cross-keyboard clash should be refused");
            Assert.IsFalse(b.TrySet(BindDevice.Gamepad, BindAction.Leap, "RightShoulder"), "gamepad clash should be refused");
            // Reserved keys and invalid inputs are refused.
            Assert.IsFalse(b.TrySet(BindDevice.Keyboard1, BindAction.Leap, "Escape"));
            Assert.IsFalse(b.TrySet(BindDevice.Keyboard2, BindAction.Attack, ControlBindings.MouseLeft));
            Assert.IsFalse(b.TrySet(BindDevice.Gamepad, BindAction.MoveUp, "South"));
            Assert.IsFalse(b.TrySet(BindDevice.Gamepad, BindAction.Attack, "Start"));
            Assert.IsFalse(ControlBindings.IsValid(BindDevice.Keyboard1, ""));

            // Labels reflect remapped keys, digits, numpad, mouse, and custom movement keys.
            Assert.AreEqual("F", Words.Show(b.ActionCap(BindDevice.Keyboard1, BindAction.Attack)));
            Assert.AreEqual("RMB", Words.Show(b.ActionCap(BindDevice.Keyboard1, BindAction.Ability)));
            Assert.AreEqual("RB", Words.Show(b.ActionCap(BindDevice.Gamepad, BindAction.Attack)));
            Assert.AreEqual("Right click", Words.Show(ControlBindings.ButtonLabel(ControlBindings.MouseRight)));
            Assert.AreEqual("5", Words.Show(ControlBindings.ShortLabel("Digit5")));
            Assert.AreEqual("Num 1", Words.Show(ControlBindings.ShortLabel("Numpad1")));
            Assert.AreEqual("WASD", Words.Show(b.MoveCap()));
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard1, BindAction.MoveUp, "I"));
            Assert.AreEqual("IASD", Words.Show(b.MoveCap()));
            Assert.IsTrue(b.TrySet(BindDevice.Keyboard1, BindAction.MoveUp, "F2"));
            StringAssert.Contains("F2", Words.Show(b.MoveCap()));

            PersonalSettings.Save();
            var reloaded = PersonalSettings.Load().controls;
            Assert.AreEqual("F", reloaded.k1Attack);
            Assert.AreEqual(ControlBindings.MouseRight, reloaded.k1Ability);
            Assert.AreEqual("O", reloaded.k2Attack);
            Assert.AreEqual("RightShoulder", reloaded.padAttack);

            // Clashing or invalid entries in settings.json reset that group back to defaults on Load.
            reloaded.k1Attack = reloaded.k1Jump = "W";
            reloaded.padAttack = "NotAButton";
            File.WriteAllText(PersonalSettings.FilePath, JsonUtility.ToJson(PersonalSettings.Current, true));
            var fixedBinds = PersonalSettings.Load().controls;
            Assert.AreEqual(ControlBindings.MouseLeft, fixedBinds.k1Attack);
            Assert.AreEqual("Space", fixedBinds.k1Jump);
            Assert.AreEqual("South", fixedBinds.padAttack);
        }

        [Test]
        public void BugReportMailtoEncodesSpecialCharactersAndFindsLogFolder()
        {
            string url = BugReport.BuildMailtoUrl(
                "1.2.3+beta&rc#1",
                "Windows 11 (10.0.22631) 64bit & Pro",
                "NVIDIA GeForce RTX 4070 / Direct3D 11?",
                "pt-BR");

            StringAssert.StartsWith("mailto:" + BugReport.Email + "?subject=", url);
            StringAssert.Contains("&body=", url);
            // Special characters inside values must be percent-encoded so they don't break query parsing.
            string query = url.Substring(url.IndexOf('?') + 1);
            var parts = query.Split('&');
            Assert.AreEqual(2, parts.Length, "raw & leaked into mailto query");
            StringAssert.DoesNotContain("#", query, "raw # leaked into mailto query");

            string subject = System.Uri.UnescapeDataString(parts[0].Substring("subject=".Length));
            string body = System.Uri.UnescapeDataString(parts[1].Substring("body=".Length));
            StringAssert.Contains("1.2.3+beta&rc#1", subject);
            StringAssert.Contains("Version: 1.2.3+beta&rc#1", body);
            StringAssert.Contains("Windows 11 (10.0.22631) 64bit & Pro", body);
            StringAssert.Contains("NVIDIA GeForce RTX 4070 / Direct3D 11?", body);
            StringAssert.Contains("Language: pt-BR", body);
            StringAssert.Contains("Windows user name", body);

            string folder = BugReport.LogFolder(Path.Combine(Path.GetTempPath(), "RelicLogs", "Player.log"), "/fallback");
            Assert.AreEqual(Path.Combine(Path.GetTempPath(), "RelicLogs"), folder);
            Assert.AreEqual("/fallback", BugReport.LogFolder("", "/fallback"));
            StringAssert.StartsWith("file://", BugReport.FolderUri(Path.GetTempPath()));

            var opened = new List<string>();
            BugReport.OpenUrl = opened.Add;
            try
            {
                BugReport.OpenReport();
                Assert.AreEqual(2, opened.Count);
                StringAssert.StartsWith("mailto:" + BugReport.Email, opened[0]);
                StringAssert.StartsWith("file://", opened[1]);
            }
            finally { BugReport.OpenUrl = null; }
        }

        [Test]
        public void ThePictureFitsTheDisplay()
        {
            var s = new PersonalSettings();
            Assert.AreEqual(new Vector2Int(1280, 720), s.PictureSize(2560, 1440));
            s.fullscreen = true;
            Assert.AreEqual(new Vector2Int(2560, 1440), s.PictureSize(2560, 1440));
            s.width = 3840;
            s.height = 2160;
            Assert.AreEqual(new Vector2Int(1920, 1080), s.PictureSize(1920, 1080), "a size kept from a larger display");
            s.width = 1600;
            s.height = 900;
            Assert.AreEqual(new Vector2Int(1600, 900), s.PictureSize(1920, 1080));
        }

        [Test]
        public void EditingTheFileReloadsIt()
        {
            ConfigManager.Load();
            Assert.IsFalse(ConfigManager.PollExternalFileChange());
            var edited = GameConfigData.CreateDefault();
            edited.match.pointsToWin = 11;
            File.WriteAllText(ConfigManager.StreamingConfigPath, JsonUtility.ToJson(edited));
            File.SetLastWriteTimeUtc(ConfigManager.StreamingConfigPath, System.DateTime.UtcNow.AddSeconds(5));
            Assert.IsTrue(ConfigManager.PollExternalFileChange());
            Assert.AreEqual(11, ConfigManager.Current.match.pointsToWin);
        }

        [Test]
        public void ABrokenFileFallsBackToTheDefaults()
        {
            File.WriteAllText(ConfigManager.StreamingConfigPath, "{ not json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Failed to parse"));
            Assert.AreEqual(GameConfigData.CreateDefault().match.pointsToWin, ConfigManager.Load().match.pointsToWin);
        }

        [Test]
        public void PresetsChangeTheRules()
        {
            int changes = 0;
            void Count(GameConfigData _) => changes++;
            ConfigManager.OnConfigChanged += Count;
            ConfigManager.ApplyPreset("Default");
            string normal = JsonUtility.ToJson(ConfigManager.Current);
            ConfigManager.ApplyPreset("HyperChaos");
            string chaos = JsonUtility.ToJson(ConfigManager.Current);
            ConfigManager.ApplyPreset("TacticalDuel");
            string duel = JsonUtility.ToJson(ConfigManager.Current);
            ConfigManager.OnConfigChanged -= Count;
            Assert.AreEqual(3, new HashSet<string> { normal, chaos, duel }.Count, "two presets are the same");
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void AGuestBorrowsTheHostsRules()
        {
            ConfigManager.Load();
            int own = ConfigManager.Current.match.pointsToWin;
            var host = GameConfigData.CreateDefault();
            host.match.pointsToWin = own == 7 ? 3 : 7;
            ConfigManager.Borrow("not json");
            Assert.AreEqual(own, ConfigManager.Current.match.pointsToWin);
            ConfigManager.Borrow(JsonUtility.ToJson(host));
            Assert.AreEqual(host.match.pointsToWin, ConfigManager.Current.match.pointsToWin);

            // Nothing a guest does may touch their own file.
            ConfigManager.ApplyPreset("HyperChaos", true);
            ConfigManager.Save();
            Assert.IsFalse(ConfigManager.PollExternalFileChange());
            Assert.AreEqual(_saved, File.ReadAllBytes(ConfigManager.StreamingConfigPath));
            ConfigManager.Return();
            Assert.AreEqual(own, ConfigManager.Current.match.pointsToWin);
        }

        [Test]
        public void EverySliderReadsBackWhatItWrites()
        {
            var cfg = GameConfigData.CreateDefault();
            var sliders = ConfigManager.BuildSliderDescriptors();
            Assert.Greater(sliders.Count, 80);
            foreach (var slider in sliders)
                foreach (float value in new[] { slider.Min, slider.Max })
                {
                    slider.Setter(cfg, value);
                    Assert.AreEqual(value, slider.Getter(cfg), .001f, slider.Category + ": " + slider.Label);
                }
        }

        // ---- What the fuzz test found. See PlaytestFuzz.cs. ----

        [Test]
        public void BrokenNumbersAndNamesGoBackToTheUsualOnes()
        {
            var cfg = GameConfigData.CreateDefault();
            var usual = GameConfigData.CreateDefault();
            cfg.movement.knockbackForce = float.NaN;
            cfg.match.gamePaceScale = float.NaN;
            cfg.classes.witch.abilityPower = float.NegativeInfinity;
            cfg.classes.ranger.displayName = "";
            cfg.combat.meleeArcDegrees = 90;
            ConfigManager.Sanitize(cfg);
            Assert.AreEqual(usual.movement.knockbackForce, cfg.movement.knockbackForce);
            Assert.AreEqual(usual.match.gamePaceScale, cfg.match.gamePaceScale);
            Assert.AreEqual(usual.classes.witch.abilityPower, cfg.classes.witch.abilityPower);
            Assert.AreEqual(usual.classes.ranger.displayName, cfg.classes.ranger.displayName);
            Assert.AreEqual(90, cfg.combat.meleeArcDegrees, "a good number changed too");

            cfg.movement.knockbackForce = cfg.classes.priest.moveSpeedMultiplier = 1e30f;
            cfg.match.roundStartCountdown = 1e30f;
            ConfigManager.Sanitize(cfg);
            Assert.AreEqual((40f, 4f, 30f), (cfg.movement.knockbackForce, cfg.classes.priest.moveSpeedMultiplier, cfg.match.roundStartCountdown));
            // None of the game's own rules, and nothing Tuning offers, is anywhere near the limits.
            foreach (var preset in new[] { GameConfigData.CreateDefault(), GameConfigData.CreateHyperChaosPreset(), GameConfigData.CreateTacticalDuelPreset() })
            {
                string before = JsonUtility.ToJson(preset);
                ConfigManager.Sanitize(preset);
                Assert.AreEqual(before, JsonUtility.ToJson(preset));
            }
            foreach (var slider in ConfigManager.BuildSliderDescriptors().Where(s => s.Category is "Movement" or "Combat" || s.Category.StartsWith("Class")))
                foreach (float value in new[] { slider.Min, slider.Max })
                {
                    var tuned = GameConfigData.CreateDefault();
                    slider.Setter(tuned, value);
                    ConfigManager.Sanitize(tuned);
                    if (slider.Label != "Arrow Max Speed") Assert.AreEqual(value, slider.Getter(tuned), .001f, slider.Category + ": " + slider.Label);
                }
        }

        [Test]
        public void DamagedVolumesGoBackToTheUsualOnes()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PersonalSettings.FilePath));
            File.WriteAllText(PersonalSettings.FilePath, "{\"masterVolume\":NaN,\"textScale\":NaN,\"shake\":0.5}");
            var mine = PersonalSettings.Load();
            Assert.AreEqual((.65f, 1f, .5f), (mine.masterVolume, mine.textScale, mine.shake));
        }

        [Test]
        public void ButtonsHaveToExistAndOneButtonDoesOneThing()
        {
            foreach (string odd in new[] { "15", "191", " A", "A,B", "a", "IMESelected" })
                Assert.IsFalse(ControlBindings.IsValid(BindDevice.Keyboard1, odd), $"'{odd}' is no key");
            Assert.IsFalse(ControlBindings.IsValid(BindDevice.Gamepad, "3"));
            // South, A and Cross are one button.
            var controls = new ControlBindings();
            Assert.IsFalse(controls.TrySet(BindDevice.Gamepad, BindAction.Leap, "Cross"), "South already attacks");
            controls.padJump = "A";
            controls.k1Jump = "191";
            controls.Sanitize();
            Assert.AreEqual(("West", "Space"), (controls.padJump, controls.k1Jump));
        }

        [Test]
        public void DamagedTextsShowNoMarks()
        {
            foreach (string text in new[] { Words.Raw("a\uE000b"), "a\uE002b", Words.Pack("a{0}b", "\uE003") })
                Assert.AreEqual("ab", Words.Show(text));
        }

        // ---- Scoring ----

        private static PlayerSlotSetup Row(int slot, int team, int wins, int kills, int outAt) =>
            new() { SlotIndex = slot, TeamIndex = team, Score = wins, MatchKills = kills, KnockoutFrame = outAt, IsJoined = true };

        [Test]
        public void PointsRewardWinsThenKnockoutsThenOutlasting()
        {
            var winner = Row(0, 0, 1, 1, int.MaxValue);
            var killer = Row(1, 1, 0, 2, 50);
            var first = Row(2, 0, 0, 0, 10);
            var rows = new List<PlayerSlotSetup> { first, killer, winner };
            MatchManager.ScoreRound(rows, false);
            Assert.AreEqual(new[] { 112, 21, 0 }, rows.Select(r => r.Points).ToArray());
            Assert.AreEqual(new[] { 0, 1, 2 }, rows.Select(r => r.SlotIndex).ToArray());
            Assert.AreEqual(new[] { 1, 2, 3 }, rows.Select(r => r.Rank).ToArray());

            // Only the points from this round count as gained.
            winner.MatchKills++;
            MatchManager.ScoreRound(rows, false);
            Assert.AreEqual(12, winner.Gained);
        }

        [Test]
        public void TeammatesDontOutlastEachOtherAndTiesShareARank()
        {
            var rows = new List<PlayerSlotSetup> { Row(3, 0, 0, 0, 90), Row(1, 0, 0, 0, 10), Row(2, 1, 0, 0, 10) };
            MatchManager.ScoreRound(rows, true);
            Assert.AreEqual(new[] { 3, 1, 2 }, rows.Select(r => r.SlotIndex).ToArray());
            Assert.AreEqual(new[] { 1, 0, 0 }, rows.Select(r => r.Outlasted).ToArray());
            Assert.AreEqual(new[] { 1, 2, 2 }, rows.Select(r => r.Rank).ToArray());
        }

        // ---- Codes and names ----

        [Test]
        public void QrCodesHaveTheirFixedPatterns()
        {
            var code = RoomCode.Encode("http://192.168.1.20:8787/?room=ABCD&t=ws");
            Assert.AreEqual(29, code.GetLength(0));
            foreach (var (x, y) in new[] { (3, 3), (25, 3), (3, 25), (22, 22), (8, 21) }) Assert.IsTrue(code[x, y], $"{x},{y} should be dark");
            foreach (var (x, y) in new[] { (7, 7), (21, 7), (1, 1) }) Assert.IsFalse(code[x, y], $"{x},{y} should be light");
            Assert.IsTrue(Enumerable.Range(8, 13).All(i => code[6, i] == (i % 2 == 0)), "the timing line is broken");
            Assert.Throws<System.ArgumentException>(() => RoomCode.Encode(new string('a', 54)));
        }

        [Test]
        public void OnlineNamesAndCodesAreCleaned()
        {
            Assert.AreEqual("Zoé O'Hara", OnlineRoom.CleanName(" Zoé <b>O'Hara".Replace("<b>", "<>"), "x"));
            Assert.AreEqual("Player", OnlineRoom.CleanName("<>", "Player"));
            Assert.AreEqual("Player", OnlineRoom.CleanName(null, "Player"));
            Assert.AreEqual(14, OnlineRoom.CleanName(new string('a', 40), "").Length);
            Assert.AreEqual("PLAY22", OnlineRoom.CleanCode(" play-22 "));
            Assert.AreEqual("", OnlineRoom.CleanCode(null));
            Assert.AreEqual(4, new[] { "build", "full", "started", "other" }.Select(OnlineRoom.Explain).Distinct().Count());
        }

        // ---- Title fight ----

        [Test]
        public void TheTitleFightNeverStopsOrLeavesTheScreen()
        {
            var actors = new UI.TitleFight.Actor[8];
            var shards = new List<UI.TitleFight.Shard>();
            var poses = new HashSet<string>();
            int most = 0;
            for (float time = 0; time < 40; time += .04f)
            {
                UI.TitleFight.Evaluate(time, actors, shards);
                most = Mathf.Max(most, shards.Count);
                foreach (var actor in actors)
                {
                    poses.Add(actor.Pose);
                    Assert.That(actor.Progress, Is.InRange(0f, 1f), actor.Pose + " at " + time);
                    if (time > 4) Assert.Less(Mathf.Abs(actor.Position.x), 6, "a fighter left the screen at " + time);
                }
                foreach (var shard in shards) Assert.IsFalse(float.IsNaN(shard.Position.x) || shard.Alpha > 1.01f, "a broken spark at " + time);
            }
            Assert.Greater(most, 20, "no sparks flew");
            foreach (string pose in new[] { "Run", "Idle", "Attack1", "Cast", "Draw", "Jump0" }) CollectionAssert.Contains(poses, pose);
        }

        [Test]
        public void SavesFromBeforeTheDwarfGetTheNewNumbers()
        {
            var fresh = GameConfigData.CreateDefault();
            foreach (var (recharge, now) in new[] { (1f, .5f), (.6f, .3f), (1.35f, .675f), (2f, 2f) })
            {
                var cfg = GameConfigData.CreateDefault();
                (cfg.configVersion, cfg.movement.dashRecoveryDelay, cfg.match.roundEndDelay) = (9, recharge, recharge == 2f ? 5f : 2.2f);
                cfg.classes.warlord.displayName = "Warlord";
                ConfigManager.Sanitize(cfg);
                Assert.AreEqual(now, cfg.movement.dashRecoveryDelay, .0001f, "leaps recharge in half the time, unless someone chose their own");
                Assert.AreEqual(recharge == 2f ? 5f : fresh.match.roundEndDelay, cfg.match.roundEndDelay);
                Assert.AreEqual("Dwarf", cfg.classes.warlord.displayName);
                ConfigManager.Sanitize(cfg);
                Assert.AreEqual(now, cfg.movement.dashRecoveryDelay, .0001f, "it was halved twice");
            }
            Assert.AreEqual(.5f, fresh.movement.dashRecoveryDelay);
        }

        [Test]
        public void LoopsEndWhereTheyStart([Values] ClassId id)
        {
            var parent = new GameObject("Loop test").transform;
            var paints = new List<Material>();
            try
            {
                var rig = ClassVisualBuilder.BuildCharacterMesh(parent, ClassCatalog.Get(id), new List<Renderer>(), paints, false);
                var parts = rig.Root.GetComponentsInChildren<Transform>();
                foreach (string loop in FighterMotion.Loops)
                {
                    if (loop == "Ambush" && id != ClassId.Bandit) continue;
                    // Past the short blend from the motion before.
                    for (int i = 0; i < 4; i++) rig.Motion.Pose(loop, 0, 1);
                    var start = parts.Select(p => (p.localPosition, p.localRotation, p.localScale)).ToArray();
                    rig.Motion.Pose(loop, 1, 1);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        Assert.Less((parts[i].localPosition - start[i].localPosition).magnitude, .002f, $"{parts[i].name} jumps when {loop} starts over");
                        Assert.Less(Quaternion.Angle(parts[i].localRotation, start[i].localRotation), .3f, $"{parts[i].name} turns when {loop} starts over");
                        Assert.Less((parts[i].localScale - start[i].localScale).magnitude, .002f, $"{parts[i].name} grows when {loop} starts over");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
                foreach (var paint in paints) Object.DestroyImmediate(paint);
            }
        }

        // ---- Bot routes ----

        [Test]
        public void BotsWalkAroundAWall()
        {
            // A wall across the middle, open on the right.
            var routes = new ArenaRoutes(14, 14, p => Mathf.Abs(p.z) > .8f || p.x > 4);
            Vector3 at = new(-4, 0, -4), goal = new(-4, 0, 4);
            bool wentAround = false;
            for (int i = 0; i < 80 && (at - goal).magnitude > 1; i++)
            {
                at = routes.Next(at, goal);
                wentAround |= at.x > 4;
                Assert.IsTrue(Mathf.Abs(at.z) > .8f || at.x > 4, $"the route crossed the wall at {at}");
            }
            Assert.Less((at - goal).magnitude, 1.01f, "the route never arrived");
            Assert.IsTrue(wentAround);
        }

        [Test]
        public void BotsWithNowhereToWalkHeadStraightThere() =>
            Assert.AreEqual(new Vector3(3, 0, 1), new ArenaRoutes(6, 6, _ => false).Next(Vector3.zero, new Vector3(3, 2, 1)));

        [Test]
        public void AllPortAssetsLoadCleanly() => PortChecks.ValidateAssets(checkShaderSupport: false);
    }
}
