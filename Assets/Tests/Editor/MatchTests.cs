using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicFu.Tests
{
    /// <summary>Seats, rounds, scores and how a match ends.</summary>
    public class MatchTests : DuelTest
    {
        [UnityTest] public IEnumerator SeatsFillAndEmpty() => Play(Seats());
        private IEnumerator Seats()
        {
            foreach (var slot in Match.Slots) Match.Remove(slot);
            Assert.IsFalse(Match.CanStart());
            Match.ToggleSlotMode(0);
            Assert.IsTrue(Match.Slots[0].IsJoined && !Match.Slots[0].IsBot);
            Match.ToggleSlotMode(1);
            Assert.IsTrue(Match.Slots[1].IsBot);
            Match.ToggleSlotMode(1);
            Assert.IsFalse(Match.Slots[1].IsBot, "the second seat can use the keyboard too");
            Match.ToggleSlotMode(1);
            Assert.IsFalse(Match.Slots[1].IsJoined);
            Match.ToggleSlotMode(99);

            Match.JoinPad(0);
            Match.JoinPad(0);
            Assert.AreEqual(1, Match.Slots.Count(s => s.Pad == 0));

            Match.SetSlotClass(0, ClassId.Priest);
            Match.CycleSlotClass(0, 1);
            Assert.AreEqual(ClassId.Templar, Match.Slots[0].SelectedClass, "after the last class comes the first");
            Match.CycleSlotClass(0, -1);
            Assert.AreEqual(ClassId.Priest, Match.Slots[0].SelectedClass);
            Match.CycleSlotClass(-1, 1);
            Match.SetSlotClass(-1, ClassId.Witch);
            Match.ToggleSlotTeam(-1);

            // A team match needs both teams.
            Config.match.teamMode = true;
            Match.Slots[0].TeamIndex = Match.Slots[1].TeamIndex = 0;
            Assert.IsFalse(Match.CanStart());
            Match.ToggleSlotTeam(1);
            Assert.IsTrue(Match.CanStart());
            yield return null;
        }

        [UnityTest] public IEnumerator QuickMatchFindsAnOpponent() => Play(QuickMatch());
        private IEnumerator QuickMatch()
        {
            foreach (var slot in Match.Slots) Match.Remove(slot);
            Match.StartFromLobby();
            yield return Until(() => Match.IsGameplayActive, "the match did not start");
            Assert.AreEqual(2, Match.Fighters.Count);
            Match.OpenMenu();
            Assert.AreEqual(MatchState.Playing, Match.State, "the menu opened over a match");
        }

        [UnityTest] public IEnumerator AMatchRunsFromTheHornsToTheRematch() => Play(WholeMatch());
        private IEnumerator WholeMatch()
        {
            Config.match.battleTitleSeconds = 1;
            Config.match.roundStartCountdown = 1.2f;
            Config.match.hitStopDuration = .05f;
            Config.match.pointsToWin = 2;
            Playtest.Seat(Match, ClassId.Templar, ClassId.Ranger, ClassId.Witch);
            Match.StartNewMatch();
            Assert.AreEqual(MatchState.Countdown, Match.State);
            Assert.AreEqual(0, Match.TitleRemaining, "BATTLE! comes after the countdown");
            StringAssert.Contains("ROUND 1", Match.StatusBanner);
            for (int round = 1; round <= 2; round++)
            {
                yield return Until(() => Match.State == MatchState.Playing, "the round never began", 15);
                Assert.AreEqual(round, Match.RoundNumber);
                Assert.Greater(Match.TitleRemaining, 0, "every round starts with BATTLE!");
                foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new Hands());
                yield return Settle();
                Match.Fighters[1].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
                yield return Wait(.2f);
                Match.Fighters[2].ReceiveLethalHit(Match.Fighters[0], Vector3.left, "test");
                yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
                Assert.AreEqual(0, Match.TitleRemaining, "BATTLE! would hide who won");
                Assert.Less(Time.timeScale, 1, "the last knockout should be in slow motion");
                Assert.AreEqual(round, Match.Slots[0].Score);
                yield return Until(() => Match.State != MatchState.RoundOver, "the scores never came", 15);
                Assert.AreEqual(round == 1 ? MatchState.Standings : MatchState.MatchOver, Match.State);
                Assert.AreEqual(0, Match.Standings[0].SlotIndex);
            }
            StringAssert.Contains("CLAIMS THE RELIC CROWN", Match.StatusBanner);
            StringAssert.Contains("Slayer Award: Bot 1 (4 KOs)", Match.BuildAwardsSummary());
            Match.RecordDeflect(1);
            StringAssert.Contains("Deflect Master: Bot 2 (1 deflects)", Match.BuildAwardsSummary());
            Match.StartNewMatch();
            Assert.AreEqual(0, Match.Slots[0].Score, "a rematch should start from zero");
        }

        [UnityTest] public IEnumerator PausingHoldsTheEntranceAndTheCountdown() => Play(PausedEntrance());
        private IEnumerator PausedEntrance()
        {
            Config.match.entranceSeconds = 4;
            Config.match.roundStartCountdown = 3;
            Playtest.Seat(Match, ClassId.Witch, ClassId.Priest, ClassId.Bandit);
            Match.StartNewMatch();
            yield return Until(() => Match.EntranceRemaining < 2.5f, "nobody came in");
            Match.Pause(true);
            yield return Frames(2);
            var (left, at) = (Match.EntranceRemaining, Match.Fighters[0].transform.position);
            yield return Frames(5);
            Assert.AreEqual((left, at), (Match.EntranceRemaining, Match.Fighters[0].transform.position));
            Match.Pause(false);
            yield return Until(() => Match.CountdownRemaining < 2.5f, "the countdown never came");
            Match.Pause(true);
            yield return Frames(2);
            left = Match.CountdownRemaining;
            yield return Frames(5);
            Assert.AreEqual(left, Match.CountdownRemaining);
            // Leaving halfway leaves nothing behind.
            Match.StartNewMatch();
            Match.ReturnToLobby();
            Assert.AreEqual((MatchState.Lobby, 0f, 0f), (Match.State, Match.EntranceRemaining, Match.TitleRemaining));
        }

        [UnityTest] public IEnumerator TheLastTeamStandingWins() => Play(Teams());
        private IEnumerator Teams()
        {
            Config.match.teamMode = true;
            Config.match.pointsToWin = 1;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger, ClassId.Witch, ClassId.Priest);
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new Hands());
            yield return Settle();
            Match.Fighters[0].ReceiveLethalHit(Match.Fighters[1], Vector3.left, "test");
            yield return Frames(3);
            Assert.AreEqual(MatchState.Playing, Match.State, "one of the Sun team still stands");
            Match.Fighters[2].ReceiveLethalHit(Match.Fighters[1], Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.MatchOver, "the match did not end", 15);
            Assert.AreEqual(new[] { 0, 1, 0, 1 }, Match.Slots.Take(4).Select(s => s.Score).ToArray());
            StringAssert.Contains("MOON TEAM", Match.StatusBanner);
        }

        [UnityTest] public IEnumerator KnockingEachOtherOutIsADraw() => Play(Draw_());
        private IEnumerator Draw_()
        {
            Fight(ClassId.Templar);
            yield return Settle();
            Hero.ReceiveLethalHit(Rival, Vector3.left, "test");
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            StringAssert.Contains("DRAW", Match.StatusBanner);
            Assert.AreEqual(0, Match.Slots[0].Score + Match.Slots[1].Score);
        }

        [UnityTest] public IEnumerator SuddenDeathClosesIn() => Play(SuddenDeath());
        private IEnumerator SuddenDeath()
        {
            Config.match.roundTimeSeconds = .5f;
            Config.match.suddenDeathShrinkSpeed = 12;
            Fight(ClassId.Templar);
            Hero.TeleportTo(new Vector3(0, 0, 0));
            Rival.TeleportTo(new Vector3(9, 0, 3.5f));
            yield return Until(() => Match.IsSuddenDeath, "sudden death never came", 3);
            StringAssert.Contains("SUDDEN DEATH", Match.StatusBanner);
            yield return Until(() => !Rival.IsAlive, "the ring did not kill", 5);
            Assert.IsTrue(Hero.IsAlive, "the ring killed someone inside it");
        }

        [UnityTest] public IEnumerator PausingFreezesTheFight() => Play(Pause());
        private IEnumerator Pause()
        {
            Match.Pause(true);
            Assert.IsFalse(Match.IsPaused, "the lobby can't be paused");
            Fight(ClassId.Templar);
            Match.Pause(true);
            float clock = Match.RoundTimerRemaining;
            yield return Frames(5);
            Assert.AreEqual(0, Time.timeScale);
            Assert.AreEqual(clock, Match.RoundTimerRemaining);
            Match.Pause(false);
            Match.TriggerHitStop();
            yield return Wait(.2f);
            Assert.Less(Match.RoundTimerRemaining, clock);
        }

        [UnityTest] public IEnumerator EditingTheSettingsFileShowsInTheGame() => Play(HotReload());
        private IEnumerator HotReload()
        {
            var edited = GameConfigData.CreateDefault();
            edited.match.pointsToWin = 13;
            File.WriteAllText(ConfigManager.StreamingConfigPath, JsonUtility.ToJson(edited));
            File.SetLastWriteTimeUtc(ConfigManager.StreamingConfigPath, System.DateTime.UtcNow.AddSeconds(5));
            yield return Until(() => Config.match.pointsToWin == 13, "the file was not reloaded", 3);
            StringAssert.Contains("Hot-reloaded", Match.KillFeedText);
            yield return Until(() => Match.KillFeedText == "", "the message stayed", 5);
        }

        [UnityTest] public IEnumerator TheFirstRelicComesEarly() => Play(FirstRelic());
        private IEnumerator FirstRelic()
        {
            Config.match.enableRelicShrines = true;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger);
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new RelicFu.Input.HumanInputSource(-1));
            float start = Match.RoundTimerRemaining;
            yield return Until(() => Object.FindAnyObjectByType<RelicShrine>() != null, "no relic appeared", 30);
            Assert.Less(start - Match.RoundTimerRemaining, 5, "the first relic came too late to matter");
        }

        [UnityTest] public IEnumerator BotsFinishARoundInTeams() => Play(Bots());
        private IEnumerator Bots()
        {
            Config.match.teamMode = true;
            Config.match.botDifficulty = 1;
            Config.match.shrineSpawnInterval = 3;
            Config.arena.arenaPreset = 4;
            Playtest.StartMatch(Match, ClassCatalog.All.Select(c => c.Id).ToArray());
            bool shrine = false;
            yield return Until(() =>
            {
                shrine |= Object.FindAnyObjectByType<RelicShrine>() != null;
                return Match.State != MatchState.Playing;
            }, "the round never ended", 200);
            Assert.IsTrue(shrine, "no shrine appeared");
            Assert.Greater(Match.Slots.Sum(s => s.MatchKills), 0);
        }
    }
}
