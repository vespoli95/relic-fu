using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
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

            // Whoever sits down next starts with another fighter.
            for (int i = 0; i < 20; i++)
            {
                var before = Match.Slots[3].SelectedClass;
                Match.ToggleSlotMode(3);
                Assert.AreEqual(before, Match.Slots[3].SelectedClass);
                Match.Remove(Match.Slots[3]);
                Assert.AreNotEqual(before, Match.Slots[3].SelectedClass);
            }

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

        // How far the camera is from a fighter's chest, and how many degrees the chest is from the middle of the screen.
        private static (float distance, float angle) Shot(FighterController fighter)
        {
            var cam = CameraRig.Instance.transform;
            var way = fighter.transform.position + Vector3.up * (.8f * fighter.FighterScale) - cam.position;
            return (way.magnitude, Vector3.Angle(cam.forward, way));
        }

        private static IEnumerator ArriveAtTheWinner() =>
            Until(() => Match.State != MatchState.RoundOver || Match.WinnerZoom == 1, "the camera never arrived", 5);

        [UnityTest] public IEnumerator TheCameraClosesInOnTheWinner() => Play(WinnerCloseUp());
        private IEnumerator WinnerCloseUp()
        {
            Config.match.screenShakeIntensity = 0;
            Fight(ClassId.Bandit);
            yield return Settle();
            Mine.Frame.AbilityPressed = true;
            yield return Until(() => Hero.IsStealthed, "did not vanish", 1);
            Mine.Frame.LeapPressed = true;
            yield return Until(() => Hero.transform.position.y > .5f, "did not leap", 1);
            float usual = Shot(Hero).distance;
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 1);
            yield return Frames(2);
            Assert.IsFalse(Hero.IsStealthed, "a hidden winner can't be seen");
            Assert.AreEqual(0, Match.WinnerZoom, "the last blow comes first");
            Assert.Greater(Shot(Hero).distance, usual * .8f);

            yield return Until(() => Match.WinnerZoom > .3f, "the camera never left", 3);
            Match.Pause(true);
            yield return Frames(2);
            var held = CameraRig.Instance.transform.position;
            float zoom = Match.WinnerZoom;
            yield return Frames(5);
            Assert.AreEqual(zoom, Match.WinnerZoom, "pausing should hold the camera");
            Assert.Less((CameraRig.Instance.transform.position - held).magnitude, .5f);
            Match.Pause(false);

            bool cast = false;
            yield return Until(() =>
            {
                cast |= Get<string>(Hero, "_pose") == "Cast";
                return cast && Match.WinnerZoom == 1;
            }, "the winner did not do a victory move", 3);
            Assert.AreEqual(MatchState.RoundOver, Match.State);
            yield return Frames(2);
            var (distance, angle) = Shot(Hero);
            Assert.AreEqual(Config.arena.winnerZoomDistance, distance, .1f);
            Assert.Less(angle, .5f, "the winner should be in the middle");
            Assert.AreEqual(0, Hero.transform.position.y, .01f, "the winner hangs in the air");
            Assert.Less(Vector3.Angle(Hero.transform.forward, Vector3.back), 1, "the winner looks away");
            Assert.IsFalse(Hero.IsStealthed || Hero.AbilityActiveSecondsRemaining > 0, "the move should come without the ability");

            Assert.AreEqual(0, Match.RoundFade, "the screen went dark before anyone could see the winner");
            float darkest = 0;
            yield return Until(() =>
            {
                if (Match.State == MatchState.RoundOver) darkest = Match.RoundFade;
                return Match.State == MatchState.Standings;
            }, "the scores never came", 6);
            Assert.Greater(darkest, .5f, "the scores cut in without a fade");
            Assert.Greater(Match.RoundFade, .5f);
            yield return Until(() => Match.RoundFade == 0, "the scores stayed dark", 2);
            Assert.Greater(Shot(Hero).distance, usual * .8f, "the usual view should be back behind the scores");
        }

        [UnityTest] public IEnumerator TheCameraShowsEveryWinnerInATeam() => Play(TeamCloseUp());
        private IEnumerator TeamCloseUp()
        {
            Config.match.teamMode = true;
            Config.match.screenShakeIntensity = 0;
            Config.arena.pillarCount = Config.arena.wallCount = Config.arena.destructibleCrateCount = 0;
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger, ClassId.Witch, ClassId.Priest, ClassId.Warlord, ClassId.Bandit);
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new Hands());
            // Two of the Moon team stand well apart. The third falls far away from both.
            Match.Fighters[1].TeleportTo(Here);
            Match.Fighters[3].TeleportTo(Here + Vector3.left * 9);
            yield return Settle();
            foreach (int fallen in new[] { 5, 0, 2, 4 }) Match.Fighters[fallen].ReceiveLethalHit(null, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            yield return ArriveAtTheWinner();
            yield return Frames(2);
            var (first, second) = (Shot(Match.Fighters[1]), Shot(Match.Fighters[3]));
            Assert.AreEqual(first.angle, second.angle, .5f, "both should be as far from the middle");
            Assert.Less(first.angle, 30, "a winner is off the screen");
            Assert.Less(first.distance, 30, "the camera stayed far away");
        }

        [UnityTest] public IEnumerator TheBottomWallDoesNotHideTheWinner() => Play(WinnerByTheWall());
        private IEnumerator WinnerByTheWall()
        {
            Config.match.screenShakeIntensity = 0;
            Fight(ClassId.Templar);
            Hero.TeleportTo(new Vector3(12, 0, .6f - ArenaBuilder.Depth * .5f)); // As close as a fighter gets
            yield return Settle();
            // How steeply the camera looks down on the hero, from straight ahead of the wall.
            float Steepness()
            {
                var way = CameraRig.Instance.transform.position - Hero.transform.position;
                return Mathf.Atan2(way.y, -way.z) * Mathf.Rad2Deg;
            }
            float usual = Steepness();
            Assert.AreEqual(.6f, ArenaBuilder.Instance.FloorBelow(Hero.transform.position, 3), .06f);
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            yield return ArriveAtTheWinner();
            yield return Frames(2);
            Assert.Greater(ArenaBuilder.Instance.FloorBelow(Hero.transform.position, 3), 1.9f, "the winner should step out from the wall");
            Assert.Greater(Steepness(), usual - 8, "the wall is in the way");
            Assert.Less(Shot(Hero).angle, .5f);
        }

        [UnityTest] public IEnumerator PortalsAndPillarsDoNotHideTheWinner() => Play(WinnerBehindAPortal());
        private IEnumerator WinnerBehindAPortal()
        {
            Fight(ClassId.Templar, cover: true);
            yield return Settle();
            var arena = ArenaBuilder.Instance;
            var pillars = Object.FindObjectsByType<BoxCollider>().Where(c => c.name.StartsWith("Pillar_")).ToArray();
            Assert.IsNotEmpty(pillars);
            foreach (var pillar in pillars)
            {
                var at = pillar.transform.position;
                Assert.AreNotEqual(0, arena.WayIntoView(at + new Vector3(.2f, 0, 1.6f)).x, "a pillar hides a winner behind it");
                Assert.AreEqual(0, arena.WayIntoView(at + Vector3.back * 1.6f).x, "nothing hides a winner in front of it");
            }

            var portal = Object.FindObjectsByType<RunicPortal>()[0].transform.position;
            Hero.TeleportTo(portal + new Vector3(.2f, 0, 1.3f));
            yield return Settle();
            Assert.AreNotEqual(0, arena.WayIntoView(Hero.transform.position).x);
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            bool cast = false;
            yield return Until(() => (cast |= Get<string>(Hero, "_pose") == "Cast") || Match.State != MatchState.RoundOver, "the round never ended", 5);
            Assert.IsTrue(cast, "the winner did not do a victory move");
            Assert.AreEqual(Vector2.zero, arena.WayIntoView(Hero.transform.position), "the portal hides the winner");
        }

        [UnityTest] public IEnumerator TheCameraStaysAfterADraw() => Play(DrawView());
        private IEnumerator DrawView()
        {
            Config.match.screenShakeIntensity = 0;
            Fight(ClassId.Templar);
            yield return Settle();
            float height = CameraRig.Instance.transform.position.y;
            Hero.ReceiveLethalHit(Rival, Vector3.left, "test");
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 2);
            yield return ArriveAtTheWinner();
            Assert.Greater(CameraRig.Instance.transform.position.y, height * .85f);

            // 0 turns the zoom off.
            Config.match.winnerZoomSeconds = 0;
            Assert.AreEqual(0, Match.WinnerZoom);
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
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new RelicRumble.Input.HumanInputSource(-1));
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
            Config.arena.trapCount = 3;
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
