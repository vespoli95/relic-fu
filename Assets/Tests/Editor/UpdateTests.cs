using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RelicRumble.Tests
{
    /// <summary>A game folder and a release to update it with, both with tiny files.</summary>
    internal static class TestRelease
    {
        private static readonly string[] Files = { "RelicRumble.exe", "UnityPlayer.dll", "RelicRumble_Data/app.info", "RelicRumble_Data/StreamingAssets/channel.txt" };
        internal static string Folder => Path.Combine(Application.temporaryCachePath, "update-test");
        internal static string Game => Path.Combine(Folder, "game");
        internal static string Feed => Path.Combine(Folder, "feed");
        internal static string Zip => Path.Combine(Feed, "download/v2/game.zip");
        internal static string Latest => Path.Combine(Feed, "download/staging/latest.json");

        internal static void Write(string root, string version)
        {
            foreach (string name in Files)
            {
                string path = Path.Combine(root, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, version);
            }
        }

        /// <summary>The version of the game in a folder. Several if they are mixed up.</summary>
        internal static string Read(string root) =>
            string.Join(" ", Files.Select(name => Path.Combine(root, name)).Select(path => File.Exists(path) ? File.ReadAllText(path) : "gone").Distinct());

        internal static void Start()
        {
            Remove();
            Write(Game, "old");
            File.WriteAllText(Path.Combine(Game, "holiday.jpg"), "mine");
        }

        internal static void Publish(string version)
        {
            string fresh = Path.Combine(Folder, "fresh");
            Write(fresh, "new");
            foreach (string path in new[] { Zip, Latest }) Directory.CreateDirectory(Path.GetDirectoryName(path));
            ZipFile.CreateFromDirectory(fresh, Zip);
            byte[] zip = File.ReadAllBytes(Zip);
            using var sha = SHA256.Create();
            File.WriteAllText(Latest, JsonUtility.ToJson(new GameRelease {
                version = version, tag = "v2", file = "game.zip", bytes = zip.Length, sha256 = BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "").ToLowerInvariant()
            }));
        }

        internal static void Remove()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        }
    }

    /// <summary>The files of an update, without the game.</summary>
    public class UpdateFileTests
    {
        private static string Game => TestRelease.Game;

        [SetUp] public void Start() => TestRelease.Start();
        
        [TearDown]
        public void Remove()
        {
            UpdateFiles.Moving = null;
            TestRelease.Remove();
        }

        [Test]
        public void OnlyASoundReleaseIsRead()
        {
            string good = "{\"version\":\"1.0.58\",\"tag\":\"staging-v1.0.58\",\"file\":\"RelicRumble-Windows-x64.zip\",\"bytes\":922,\"sha256\":\"" + new string('a', 64) + "\"}";
            Assert.AreEqual("staging-v1.0.58", GameRelease.Parse(good).tag);
            foreach (var (part, damage) in new[] { ("staging-v", "../v"), ("staging-v", "a/b"), ("RelicRumble-", "https://example.com/"), (":922", ":0"), (":922", ":-5"), ("aaaa", "AAAA"), ("aaaa", "aaa"), ("\"1.0.58\"", "\"\""), ("}", "") })
                Assert.IsNull(GameRelease.Parse(good.Replace(part, damage)), damage);
            foreach (string other in new[] { "", "{}", "[]", "Not Found" }) Assert.IsNull(GameRelease.Parse(other), other);
        }

        [Test]
        public void AnUpdateReplacesTheGameAndNothingElse()
        {
            TestRelease.Write(UpdateFiles.In(Game, UpdateFiles.New), "new");
            UpdateFiles.KeepArguments(Game, new[] { "RelicRumble.exe", "-screen-width", "800", UpdateFiles.FailedFlag });
            (string exe, string line) started = default;
            Assert.IsTrue(UpdateFiles.Finish(Game, () => true, (exe, line) => started = (exe, line), 0));
            Assert.AreEqual("new", TestRelease.Read(Game));
            Assert.AreEqual("mine", File.ReadAllText(Path.Combine(Game, "holiday.jpg")));
            Assert.AreEqual((Path.Combine(Game, "RelicRumble.exe"), "\"-screen-width\" \"800\" \"-updated\""), started);
            UpdateFiles.Clean(Game, 1);
            CollectionAssert.AreEquivalent(new[] { "RelicRumble.exe", "UnityPlayer.dll", "RelicRumble_Data", "holiday.jpg" }, Directory.GetFileSystemEntries(Game).Select(Path.GetFileName));
        }

        [Test]
        public void AFailedUpdateLeavesTheOldGame()
        {
            // Something holds on to each file in turn, on its way out and on its way in.
            int moves = 0, stuck = 0;
            UpdateFiles.Moving = _ => { if (++moves == stuck) throw new IOException("in use"); };
            for (stuck = 1; ; stuck++)
            {
                TestRelease.Start();
                TestRelease.Write(UpdateFiles.In(Game, UpdateFiles.New), "new");
                moves = 0;
                bool worked = UpdateFiles.Finish(Game, () => true, (_, __) => { }, 0);
                Assert.AreEqual(worked ? "new" : "old", TestRelease.Read(Game), $"stuck at move {stuck}");
                Assert.AreEqual("mine", File.ReadAllText(Path.Combine(Game, "holiday.jpg")));
                if (worked) break;
            }
            Assert.AreEqual(7, stuck, "three old files go out and three new ones come in");
            // A file that is only busy for a moment doesn't stop it.
            TestRelease.Start();
            TestRelease.Write(UpdateFiles.In(Game, UpdateFiles.New), "new");
            (moves, stuck) = (0, 2);
            Assert.IsTrue(UpdateFiles.Finish(Game, () => true, (_, __) => { }, 5));
            UpdateFiles.Moving = null;

            // Without the new files there is nothing to install, so the old game starts again and says so.
            TestRelease.Start();
            string line = null;
            Assert.IsFalse(UpdateFiles.Finish(Game, () => true, (_, arguments) => line = arguments, 0));
            Assert.AreEqual(("old", "\"-updateFailed\""), (TestRelease.Read(Game), line));
            // A game that is still open is left alone, and no second one starts.
            line = null;
            Assert.IsFalse(UpdateFiles.Finish(Game, () => false, (_, arguments) => line = arguments, 0));
            Assert.IsNull(line);
        }

        [Test]
        public void APackageCantWriteAnywhereElse()
        {
            foreach (string name in new[] { "../evil.txt", "..\\evil.txt", "a/../../evil.txt", "/evil.txt", "C:\\evil.txt", ".update/evil.txt", "a//b", "a./b", "nul:", "a/.." })
            {
                string zip = Path.Combine(TestRelease.Folder, "evil.zip"), to = Path.Combine(TestRelease.Folder, "out/new");
                File.Delete(zip);
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                    foreach (string file in new[] { "RelicRumble.exe", "UnityPlayer.dll", "RelicRumble_Data/a", name }) archive.CreateEntry(file);
                Assert.Throws<InvalidDataException>(() => UpdateFiles.Unpack(zip, to, _ => { }, default), name);
                Assert.IsEmpty(Directory.GetFiles(TestRelease.Folder, "evil.txt", SearchOption.AllDirectories), name);
                Directory.Delete(Path.Combine(TestRelease.Folder, "out"), true);
            }
            string half = Path.Combine(TestRelease.Folder, "half.zip");
            using (var archive = ZipFile.Open(half, ZipArchiveMode.Create)) archive.CreateEntry("RelicRumble.exe");
            Assert.Throws<InvalidDataException>(() => UpdateFiles.Unpack(half, Path.Combine(TestRelease.Folder, "out"), _ => { }, default), "half a game");
        }

        [Test]
        public void TwoCopiesCantUpdateAtOnce()
        {
            using (UpdateFiles.Claim(Game))
            {
                Assert.Throws<IOException>(() => UpdateFiles.Claim(Game).Dispose());
                UpdateFiles.Clean(Game, 1);
                Assert.IsTrue(Directory.Exists(Path.Combine(Game, ".update")), "one copy tidied up what the other was using");
            }
            UpdateFiles.Clean(Game, 1);
            Assert.IsFalse(Directory.Exists(Path.Combine(Game, ".update")));
        }

        [Test]
        public void ArgumentsSurviveSpacesQuotesAndBackslashes() =>
            Assert.AreEqual("\"two words\" \"C:\\Games\\\\\" \"say \\\"hi\\\"\" \"\"", UpdateFiles.Line("two words", "C:\\Games\\", "say \"hi\"", ""));

        [Test]
        public void OnlyReleasesFollowUpdates()
        {
            Assert.IsNull(GameUpdater.Choose(null, Game, false, null), "a dev build");
            Assert.IsNull(GameUpdater.Choose("steam", Game, false, null), "Steam updates its own games");
            Assert.IsNull(GameUpdater.Choose("staging", Game, true, null), "GitHub's online tests");
            Assert.IsNotNull(GameUpdater.Choose("staging\n", Game, true, TestRelease.Feed), "GitHub's update test");
            Assert.AreEqual("https://github.com/vespoli95/relic-rumble/releases/download/staging/latest.json", ((GitHubUpdates)GameUpdater.Choose("staging\n", Game, false, null)).LatestUrl);
            Assert.AreEqual("https://github.com/vespoli95/relic-rumble/releases/latest/download/latest.json", ((GitHubUpdates)GameUpdater.Choose("prod", Game, false, null)).LatestUrl);
            Assert.IsNull(GameUpdater.Argument("-noSuchArgument"));
            using var self = System.Diagnostics.Process.GetCurrentProcess();
            Assert.IsFalse(GameUpdater.HasClosed(self.Id, 1));
            Assert.IsTrue(GameUpdater.HasClosed(int.MaxValue, 1));
        }
    }

    /// <summary>Updates in the running game.</summary>
    public class UpdateTests : GameTest
    {
        protected override bool StartsOnTitle => true;
        private static PartyHudUI Ui => Object.FindAnyObjectByType<PartyHudUI>();
        private static GameUpdater Updater => GameUpdater.Instance;
        private int _quits;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            Time.captureDeltaTime = 0; // Downloads need real time.
            _quits = 0;
            GameUpdater.Quit = () => _quits++;
            TestRelease.Start();
            yield return null;
        }

        [TearDown]
        public void Forget()
        {
            if (Updater != null) Updater.Forget();
            GameUpdater.Source = null;
            GameUpdater.Quit = () => Application.Quit();
            GitHubUpdates.Launch = null;
            BugReport.OpenUrl = null;
            TestRelease.Remove();
        }

        private static IEnumerator Find(IUpdates source)
        {
            GameUpdater.Source = source;
            _ = Updater.Check();
            yield return Until(() => Updater.IsOutdated, "the new version was not found");
        }

        // The screen ignores presses for a moment, in case someone was already pressing something.
        private static IEnumerator Settle()
        {
            yield return Frames(2);
            Set(Ui, "_updateSince", -99f);
        }

        [UnityTest] public IEnumerator TheGameUpdatesItself() => Play(WholeTrip());
        private IEnumerator WholeTrip()
        {
            TestRelease.Publish("999.0");
            (string exe, string line) started = default;
            GitHubUpdates.Launch = (exe, line) => started = (exe, line);
            yield return Find(new GitHubUpdates("staging", TestRelease.Game, TestRelease.Feed));
            Draw(Ui);
            yield return Until(() => _quits == 1, "the update never finished");
            Assert.AreEqual((UpdateStage.Restarting, 1f), (Updater.Stage, Updater.Progress));
            Draw(Ui);
            Assert.AreEqual(UpdateFiles.In(TestRelease.Game, "new/RelicRumble.exe").Replace('\\', '/'), started.exe.Replace('\\', '/'));
            StringAssert.Contains("\"-finishUpdate\"", started.line);
            Assert.AreEqual("old", TestRelease.Read(TestRelease.Game), "the game changed while it was still open");
            Assert.AreEqual("new", TestRelease.Read(UpdateFiles.In(TestRelease.Game, UpdateFiles.New)));
        }

        [UnityTest] public IEnumerator ADamagedDownloadIsNeverInstalled() => Play(Damaged());
        private IEnumerator Damaged()
        {
            foreach (string damage in new[] { "changed", "cut off", "too long", "missing" })
            {
                TestRelease.Start();
                TestRelease.Publish("999.0");
                var zip = File.ReadAllBytes(TestRelease.Zip);
                if (damage == "changed") zip[zip.Length / 2] ^= 1;
                if (damage == "missing") File.Delete(TestRelease.Zip);
                else File.WriteAllBytes(TestRelease.Zip, damage == "cut off" ? zip.Take(zip.Length / 2).ToArray() : damage == "too long" ? zip.Concat(new byte[99]).ToArray() : zip);
                yield return Find(new GitHubUpdates("staging", TestRelease.Game, TestRelease.Feed));
                yield return Until(() => Updater.Stage == UpdateStage.Failed, $"a download that was {damage} did not fail");
                Assert.AreEqual(0, _quits, damage);
                Assert.AreEqual("old", TestRelease.Read(TestRelease.Game), damage);
                Assert.IsFalse(File.Exists(UpdateFiles.In(TestRelease.Game, "new/RelicRumble.exe")), damage);
                Updater.Forget();
            }
            File.WriteAllText(TestRelease.Latest, "Not Found");
            GameUpdater.Source = new GitHubUpdates("staging", TestRelease.Game, TestRelease.Feed);
            var may = Updater.MayPlayOnline();
            yield return Until(() => may.IsCompleted, "the check never ended");
            Assert.IsTrue(may.Result && !Updater.IsOutdated, "a damaged latest.json should count as no answer");
        }

        [UnityTest] public IEnumerator LocalGamesCanWaitButOnlineGamesCant() => Play(NotNow());
        private IEnumerator NotNow()
        {
            var keyboard = Plug<Keyboard>();
            var updates = new Playtest.LocalUpdates();
            yield return Find(updates);
            yield return Until(() => updates.Downloads == 1, "it did not start by itself");
            Set(Ui, "_updateSince", Time.unscaledTime); // However slow this computer is
            yield return Press(keyboard, Key.Enter);
            Assert.AreEqual(UpdateStage.Downloading, Updater.Stage, "a press that was meant for the title stopped the update");
            updates.Say(.4f);
            Draw(Ui);
            yield return Settle();
            yield return Press(keyboard, Key.Enter); // Not now
            Assert.IsFalse(Ui.UpdateShows);
            Assert.AreEqual((UpdateStage.Found, 0, 0), (Updater.Stage, updates.Restarts, _quits));
            Match.OpenLobby();
            yield return Frames(2);
            Assert.IsFalse(Ui.UpdateShows, "the update covers a local lobby");

            // Play online brings it back, and Not now leads to the main menu.
            typeof(PartyHudUI).GetMethod("OpenOnlinePanel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(Ui, null);
            yield return Until(() => updates.Downloads == 2, "it did not start again");
            Assert.IsTrue(Ui.UpdateShows);
            yield return Settle();
            Click(Ui, 188, 522); // Not now
            Assert.IsFalse(Ui.UpdateShows || Get<bool>(Ui, "_onlineOpen"));
            Assert.AreEqual(MatchState.Title, Match.State);

            // Without the menu in between, the room itself refuses.
            Match.OpenLobby();
            OnlineRoom.Instance.Create();
            yield return Until(() => OnlineRoom.Instance.Status == OnlineStatus.Off, "an old version could host");
            Assert.IsFalse(OnlineRoom.Instance.IsHost);
            OnlineRoom.Instance.Join("PLAY22");
            yield return Until(() => OnlineRoom.Instance.Status == OnlineStatus.Off, "an old version could join");

            // A release that is taken back stops counting.
            updates.Version = Application.version;
            OnlineRoom.Instance.Create();
            yield return Until(() => OnlineRoom.Instance.IsHost, "the newest version could not host");
            Assert.AreEqual(UpdateStage.None, Updater.Stage);

            // A new release doesn't end a game that is going on.
            updates.Version = "999.0";
            _ = Updater.Check();
            yield return Until(() => Updater.IsOutdated, "the new version was not found");
            yield return Frames(3);
            Assert.IsTrue(OnlineRoom.Instance.IsHost && !Ui.UpdateShows, "the update got in the way of an online game");
        }

        [UnityTest] public IEnumerator WithoutAnAnswerOnlineGamesWork() => Play(NoAnswer());
        private IEnumerator NoAnswer()
        {
            Match.OpenLobby();
            GameUpdater.Source = new Playtest.LocalUpdates { IsDown = true };
            OnlineRoom.Instance.Create();
            yield return Until(() => OnlineRoom.Instance.IsHost, "could not host without an answer");
            Assert.IsFalse(Ui.UpdateShows);
        }

        [UnityTest] public IEnumerator AFailedUpdateOffersTheWayOn() => Play(Failed());
        private IEnumerator Failed()
        {
            var pad = Plug<Gamepad>();
            var opened = new List<string>();
            BugReport.OpenUrl = opened.Add;
            var updates = new Playtest.LocalUpdates();
            yield return Find(updates);
            yield return Until(() => updates.Downloads == 1, "it did not start by itself");
            updates.Finish(new IOException("test"));
            yield return Until(() => Updater.Stage == UpdateStage.Failed, "it did not fail");
            yield return Settle();
            yield return Frames(3);
            Assert.AreEqual(1, updates.Downloads, "it tried again by itself");
            Draw(Ui);
            yield return Press(pad, GamepadButton.DpadRight);
            yield return Press(pad, GamepadButton.South); // Download page
            CollectionAssert.AreEqual(new[] { updates.Page }, opened);
            yield return Press(pad, GamepadButton.DpadLeft);
            yield return Press(pad, GamepadButton.South); // Try again
            yield return Until(() => updates.Downloads == 2, "it did not try again");
            updates.Finish();
            yield return Until(() => _quits == 1, "the game did not close");
            Assert.AreEqual(1, updates.Restarts);
            yield return Settle();
            yield return Press(pad, GamepadButton.East);
            Assert.IsTrue(Ui.UpdateShows, "Not now came too late to stop it");

            // Back from an update that didn't work, it asks first.
            Updater.Forget();
            Set(Updater, "_askFirst", true);
            yield return Find(updates);
            yield return Frames(3);
            Assert.AreEqual((UpdateStage.Failed, 2), (Updater.Stage, updates.Downloads));
            yield return Settle();
            yield return Press(pad, GamepadButton.East); // Not now
            Assert.IsFalse(Ui.UpdateShows);
        }
    }
}
