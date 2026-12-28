#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// The balance playtest. Every character fights every other one four times, bot against bot, in a random arena from random
    /// places. It fails when a character wins too many or too few duels. GitHub runs it when the characters change.
    /// Unity -batchmode -projectPath . -executeMethod RelicRumble.EditorTools.Playtest.RunBalanceFromCli (without -quit)
    /// </summary>
    public static partial class Playtest
    {
        private const int DuelsPerPair = 4;

        /// <summary>GitHub shows this table on the run's page. The Logs folder is not in git.</summary>
        private static string BalanceReport => Path.Combine(Application.dataPath, "..", "Logs", "balance.md");

        public static void RunBalanceFromCli() => EnterGame(BalanceKey);

        private static IEnumerator RunBalance(MatchManager match)
        {
            Time.captureDeltaTime = 1f / 30f;
            // The same random places every time, so running it again gives the same answer.
            Random.InitState(1);
            if (Camera.main != null) Camera.main.cullingMask = 0;
            // Nobody watches, so don't wait for a screen and hardly ever draw.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            OnDemandRendering.renderFrameInterval = 100;
            yield return Attempt(match, "Title screen", LeaveTitle(match));
            // Only the waiting goes. The fights keep the game's own rules, arenas and relics.
            var cfg = ConfigManager.Current;
            cfg.match.entranceSeconds = cfg.match.battleTitleSeconds = cfg.match.roundStartCountdown = cfg.match.hitStopDuration = 0f;
            cfg.match.teamMode = false;

            var score = new BalanceScore();
            for (int round = 1; round <= DuelsPerPair; round++)
            {
                yield return Attempt(match, "Duels, round " + round, DuelEveryone(match, score));
                Debug.Log($"Balance: {score.Duels} duels after {Time.realtimeSinceStartup:0} s and {Time.frameCount} frames");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(BalanceReport));
            File.WriteAllText(BalanceReport, score.Table());
            Debug.Log(score.Table());
            var problems = score.Problems();
            foreach (string failure in Failures) Debug.Log("::error title=Balance playtest failed::" + failure);
            foreach (string problem in problems) Debug.Log("::error title=Character out of balance::" + problem);
            bool passed = Failures.Count == 0 && problems.Count == 0;
            if (passed) Debug.Log("::notice title=Characters are balanced::" + score.Summary());
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static IEnumerator DuelEveryone(MatchManager match, BalanceScore score)
        {
            var all = ClassCatalog.All;
            for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
            {
                ClassId a = all[i].Id, b = all[j].Id;
                ConfigManager.Current.arena.arenaPreset = Random.Range(1, ArenaThemeBlueprints.Count + 1);
                StartMatch(match, a, b);
                PlaceAnywhere(match);
                // Sudden death leaves a small circle in the end, where two bots could still miss each other. That is a draw.
                for (float end = Time.time + 120f; match.State == MatchState.Playing && Time.time < end;) yield return null;
                if (match.Slots[0].Score > 0) score.Win(a, b);
                else if (match.Slots[1].Score > 0) score.Win(b, a);
                else score.Draw(a, b);
                match.ReturnToLobby();
                yield return null;
            }
        }

        /// <summary>Puts both fighters somewhere random, at least 6 metres apart if the arena has such a place.</summary>
        private static void PlaceAnywhere(MatchManager match)
        {
            var arena = ArenaBuilder.Instance;
            Vector3 first = arena.GetRandomSafeInteriorPoint(), second = arena.GetRandomSafeInteriorPoint();
            for (int i = 0; i < 50 && Vector3.Distance(first, second) < 6f; i++) second = arena.GetRandomSafeInteriorPoint();
            Check(Vector3.Distance(first, second) > 2f, "there was no room for two fighters in arena " + arena.CurrentArenaName);
            match.Fighters[0].TeleportTo(first);
            match.Fighters[1].TeleportTo(second);
        }
    }

    /// <summary>Who beat whom, and whether anyone wins too much or too little. Draws don't count towards the win rate.</summary>
    public class BalanceScore
    {
        /// <summary>Anthony's limits. Change a character to get within them, never the limits.</summary>
        public const float Highest = .75f, Lowest = .25f;

        private readonly Dictionary<(ClassId winner, ClassId loser), int> _wins = new();
        private readonly Dictionary<ClassId, int> _draws = new();

        public int Duels { get; private set; }

        public void Win(ClassId winner, ClassId loser)
        {
            _wins[(winner, loser)] = Wins(winner, loser) + 1;
            Duels++;
        }

        public void Draw(ClassId a, ClassId b)
        {
            _draws[a] = Draws(a) + 1;
            _draws[b] = Draws(b) + 1;
            Duels++;
        }

        private int Wins(ClassId winner, ClassId loser) => _wins.TryGetValue((winner, loser), out int count) ? count : 0;
        private int Draws(ClassId id) => _draws.TryGetValue(id, out int count) ? count : 0;
        private int Won(ClassId id) => ClassCatalog.All.Sum(other => Wins(id, other.Id));
        private int Decided(ClassId id) => Won(id) + ClassCatalog.All.Sum(other => Wins(other.Id, id));

        /// <summary>From 0 to 1, or nothing for a character who never won or lost.</summary>
        public float? WinRate(ClassId id) => Decided(id) == 0 ? (float?)null : Won(id) / (float)Decided(id);

        public List<string> Problems()
        {
            var problems = new List<string>();
            foreach (var def in ClassCatalog.All)
            {
                float? rate = WinRate(def.Id);
                string won = $"won {Won(def.Id)} of {Decided(def.Id)} duels ({Percent(rate)})";
                if (rate == null) problems.Add($"{def.Id} never won or lost a duel");
                else if (rate > Highest) problems.Add($"{def.Id} is too strong: {won}, and {Percent(Highest)} is the most");
                else if (rate < Lowest) problems.Add($"{def.Id} is too weak: {won}, and {Percent(Lowest)} is the least");
            }
            return problems;
        }

        private static string Percent(float? share) => share == null ? "none" : $"{share.Value * 100:0}%";

        private ClassId[] StrongestFirst() => ClassCatalog.All.Select(def => def.Id).OrderByDescending(id => WinRate(id) ?? -1f).ToArray();

        public string Summary() => string.Join(" | ", StrongestFirst().Select(id => $"{id} {Percent(WinRate(id))}"));

        /// <summary>Markdown: each character's win rate, then how many duels they won against each of the others.</summary>
        public string Table()
        {
            var ids = StrongestFirst();
            var text = new StringBuilder();
            text.Append($"## Character balance: {Duels} bot duels\n\n");
            text.Append($"Every character has to win {Percent(Lowest)} to {Percent(Highest)} of their duels. ");
            text.Append("Read across for the duels a character won against each of the others.\n\n");
            text.Append("| Character | Win rate | Draws | " + string.Join(" | ", ids) + " |\n");
            text.Append("| --- | ---: | ---: |" + string.Concat(ids.Select(_ => " ---: |")) + "\n");
            foreach (var id in ids)
            {
                text.Append($"| **{id}** | {Percent(WinRate(id))} | {Draws(id)} |");
                foreach (var other in ids) text.Append(other == id ? " |" : $" {Wins(id, other)} |");
                text.Append("\n");
            }
            return text.ToString();
        }
    }
}
#endif
