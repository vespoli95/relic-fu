#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// The fuzz test. It feeds the game random and damaged input, and checks after each piece that the rules still hold: nobody is
    /// nowhere, no health is impossible, no seat is lost, nothing throws. PlaytestFuzzData.cs has the targets that only read
    /// something, and PlaytestFuzzPlay.cs those that play.
    /// GitHub runs it on three computers with different seeds. Each writes Logs/fuzz/shard-N.json, and .github/scripts/fuzz.py
    /// makes one report of them.
    /// Unity -batchmode -projectPath . -executeMethod RelicRumble.EditorTools.Playtest.RunFuzzFromCli (without -quit)
    ///   -fuzzShard 1/3      which computer this is
    ///   -fuzzSeed anything  the same seed gives the same input. A replay number from a report runs only that one case, ten times.
    ///   -enableCodeCoverage -debugCodeOptimization   to see which lines ran
    /// </summary>
    public static partial class Playtest
    {
        private static string FuzzFolder => Path.Combine(Application.dataPath, "..", "Logs", "fuzz");

        /// <summary>One part of the game, and how to throw random input at it.</summary>
        private sealed class FuzzTarget
        {
            public string Id, Name;
            public int Cases;
            /// <summary>It stops after this, so one slow target can't take the time of the others.</summary>
            public float MostSeconds = 60f;
            public Func<MatchManager, FuzzInput, int, IEnumerator> Run;

            public int Done;
            public long Inputs, Checks;
            public float Seconds;
            /// <summary>What went wrong, the first case that shows it, and how many did.</summary>
            public readonly Dictionary<string, (string text, string replay, int times)> Bugs = new();
        }

        /// <summary>Situations that should come up, such as each character in each arena, and the ones that did.</summary>
        private static readonly SortedDictionary<string, (SortedSet<string> all, SortedSet<string> seen)> Situations = new(StringComparer.Ordinal);
        private static FuzzTarget _target;
        private const int ReplayTries = 10;
        private static long _checks;

        public static void RunFuzzFromCli() => EnterGame(FuzzKey);

        private static void Expect(string group, IEnumerable<string> all) =>
            Situations[group] = (new SortedSet<string>(all, StringComparer.Ordinal), new SortedSet<string>(StringComparer.Ordinal));

        private static void Seen(string group, string what)
        {
            if (Situations.TryGetValue(group, out var s) && s.all.Contains(what)) s.seen.Add(what);
            else throw new InvalidOperationException($"'{what}' is not one of the situations in '{group}', so update the fuzz test");
        }

        /// <summary>Counts pieces of input. A case can be one piece, or a whole fight of them.</summary>
        private static void Tried(int count = 1) => _target.Inputs += count;

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1].Trim() : "";
        }

        /// <summary>The same number on every PC, unlike GetHashCode.</summary>
        private static int Mix(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text) hash = (hash ^ c) * 16777619;
            return (int)(hash & 0x7fffffff);
        }

        private static IEnumerator RunFuzz(MatchManager match)
        {
            Results.Clear();
            Failures.Clear();
            Outcomes.Clear();
            Situations.Clear();

            // A replay number is seed.shard.target.case.
            string seed = Argument("-fuzzSeed"), shard = Argument("-fuzzShard"), onlyTarget = null;
            int onlyCase = -1;
            var replay = Regex.Match(seed, @"^(.+)\.(\d+)\.([a-z-]+)\.(\d+)$");
            if (replay.Success)
                (seed, shard, onlyTarget, onlyCase) = (replay.Groups[1].Value, replay.Groups[2].Value, replay.Groups[3].Value, int.Parse(replay.Groups[4].Value));
            if (seed.Length == 0) seed = DateTime.Now.Ticks.ToString();
            shard = shard.Split('/')[0];
            if (!int.TryParse(shard, out int computer)) computer = 1;
            Debug.Log($"[Fuzz] Seed {seed} on computer {computer}. Counting lines: {FuzzCoverage.IsOn}");

            Time.captureDeltaTime = 1f / 30f;
            if (Camera.main != null) Camera.main.cullingMask = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            OnDemandRendering.renderFrameInterval = 100;
            OnlineRoom.Codes = new LocalCodes();
            BugReport.OpenUrl = _ => { };
            Application.logMessageReceived += HearErrors;

            // Nothing here may touch the real settings and rules.
            byte[] rules = File.ReadAllBytes(ConfigManager.StreamingConfigPath);
            string settings = Path.Combine(Application.temporaryCachePath, "fuzz-settings");
            if (Directory.Exists(settings)) Directory.Delete(settings, true);
            Directory.CreateDirectory(settings);
            PersonalSettings.Folder = settings;
            PersonalSettings.Load();

            // What the game runs just to start is no credit to the fuzz test.
            FuzzCoverage.Stop("start");
            match.OpenLobby();
            yield return null;

            var targets = DataTargets().Concat(PlayTargets(computer)).ToList();
            foreach (var target in targets)
            {
                if (onlyTarget != null && target.Id != onlyTarget) continue;
                yield return RunTarget(match, target, $"{seed}.{computer}.{target.Id}", onlyCase, rules);
                Debug.Log($"[Fuzz] {target.Name}: {target.Done} of {target.Cases} cases, {target.Inputs} inputs, {target.Checks} checks, {target.Bugs.Count} bugs, {target.Seconds:0.0} s");
            }

            Application.logMessageReceived -= HearErrors;
            BugReport.OpenUrl = null;
            PersonalSettings.Folder = null;
            File.WriteAllBytes(ConfigManager.StreamingConfigPath, rules);
            Directory.CreateDirectory(FuzzFolder);
            File.WriteAllText(Path.Combine(FuzzFolder, $"shard-{computer}.json"), FuzzJson(seed, computer, targets));
            int bugs = 0;
            foreach (var target in targets)
                foreach (var (text, number, times) in target.Bugs.Values)
                {
                    bugs++;
                    Debug.Log($"::error title=Fuzzing found a bug::{target.Name}: {text} ({times} times). Replay it with fuzz_seed {number}. The log says what was going on.");
                }
            if (bugs == 0) Debug.Log($"::notice title=Fuzzing found nothing::Computer {computer}, seed {seed}: {targets.Sum(t => t.Inputs)} inputs, {targets.Sum(t => t.Checks)} checks");
            EditorApplication.Exit(bugs == 0 ? 0 : 1);
        }

        /// <summary>Runs every case of one target. A case that fails is noted, and the next one starts clean.</summary>
        private static IEnumerator RunTarget(MatchManager match, FuzzTarget target, string name, int only, byte[] rules)
        {
            _target = target;
            var clock = Stopwatch.StartNew();
            long checks = _checks;
            FuzzCoverage.Start();
            // A replay tries its one case again and again, because fights also follow the real clock and don't always go the same way.
            int cases = only >= 0 ? ReplayTries : target.Cases;
            for (int turn = 0; turn < cases && clock.Elapsed.TotalSeconds < target.MostSeconds; turn++)
            {
                int i = only >= 0 ? only : turn;
                string number = $"{name}.{i}";
                var fuzz = new FuzzInput(Mix(number));
                UnityEngine.Random.InitState(fuzz.Int(int.MaxValue));
                _gameException = null;
                string failure = null;
                var steps = new Stack<IEnumerator>();
                steps.Push(target.Run(match, fuzz, i));
                bool waited = false;
                while (steps.Count > 0)
                {
                    bool more = false;
                    try { more = steps.Peek().MoveNext(); }
                    catch (InvalidOperationException e) when (e.StackTrace.Contains("Playtest.Check")) { failure = e.Message; }
                    catch (Exception e) { failure = $"{e.GetType().Name}: {e.Message} {Where(e.StackTrace)}"; }
                    failure ??= _gameException;
                    if (failure != null) break;
                    if (!more) steps.Pop();
                    else if (steps.Peek().Current is IEnumerator inner) steps.Push(inner);
                    else { waited = true; yield return null; }
                }
                target.Done++;
                if (failure != null)
                {
                    // The same bug shows up with other numbers and names in other cases. Checks put those in brackets.
                    string key = Regex.Replace(Regex.Replace(failure, @"\([^()]*\)", ""), @"-?\d+([.,]\d+)?(E[+-]\d+)?", "#");
                    target.Bugs[key] = target.Bugs.TryGetValue(key, out var known) ? (known.text, known.replay, known.times + 1) : (failure, number, 1);
                    Debug.Log($"[Fuzz] {number}: {failure}\n{Moment(match)}");
                }
                if (!waited && failure == null) continue;
                // Whatever a failed case left behind must not fail the next one.
                CleanUp(match, rules);
                yield return null;
                yield return null;
            }
            CleanUp(match, rules);
            target.Checks = _checks - checks;
            target.Seconds = (float)clock.Elapsed.TotalSeconds;
            FuzzCoverage.Stop(target.Id);
            yield return null;
        }

        /// <summary>What was going on when something failed. A rare bug may not come back, so this has to be enough to find it.</summary>
        private static string Moment(MatchManager match)
        {
            var moment = new StringBuilder($"[Fuzz]   {match.State}, round {match.RoundNumber}, {match.RoundTimerRemaining:0.0} s left, {(match.IsFrozen ? "paused, " : "")}arena {ConfigManager.Current.arena.arenaPreset}");
            foreach (var f in match.Fighters)
                if (f != null)
                    moment.Append($"\n[Fuzz]   seat {f.SlotIndex + 1}: {f.ClassDef.Id}, team {f.TeamIndex}, {f.CurrentHealth} of {f.MaxHealth} health, at {f.transform.position}, relic {f.ActiveRelic}" +
                        $"{(f.IsAirborne ? ", in the air" : "")}{(f.IsDashing ? ", leaping" : "")}{(f.IsStealthed ? ", hidden" : "")}{(f.IsSwimming ? ", swimming" : "")}{(f.IsAlive ? "" : ", down")}");
            return moment.ToString();
        }

        private static void CleanUp(MatchManager match, byte[] rules)
        {
            try
            {
                Time.captureDeltaTime = 1f / 30f;
                OnlineLink.TestLine = null;
                GameUpdater.Instance.Forget();
                Debug.unityLogger.filterLogType = LogType.Log;
                UnplugAll();
                CloseOnline();
                if (PhoneRoom.Instance.Room != null) PhoneRoom.Instance.CloseRoom();
                CloseMenus();
                match.Pause(false);
                match.ReturnToLobby();
                for (int i = 0; i < match.Slots.Count; i++) match.Remove(match.Slots[i]);
                ConfigManager.Return();
                File.WriteAllBytes(ConfigManager.StreamingConfigPath, rules);
                ConfigManager.Load();
                if (File.Exists(PersonalSettings.FilePath)) File.Delete(PersonalSettings.FilePath);
                PersonalSettings.Load().language = "en";
                PersonalSettings.Current.privacySeen = PersonalSettings.PrivacyVersion;
                AudioListener.volume = 1;
            }
            catch (Exception e) { Debug.Log($"::error title=The fuzz test could not clean up::{e}"); }
        }

        /// <summary>The first line of the game's own code in a stack trace.</summary>
        private static string Where(string stack) =>
            stack?.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Contains("RelicRumble.") && !line.Contains("EditorTools")) ?? "";

        // Unity logs an error instead of throwing when a position is not a number, for example.
        private static void HearErrors(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Assert) return;
            string where = Where(stack);
            if (where.Length > 0) _gameException ??= $"{message} {where}";
        }

        // ---- The report ----

        private static string FuzzJson(string seed, int computer, List<FuzzTarget> targets)
        {
            string Quote(string text) => FuzzInput.Quote(text);
            string List(IEnumerable<string> items) => "[" + string.Join(",", items) + "]";
            string Map(IEnumerable<KeyValuePair<string, string>> items) => "{" + string.Join(",", items.Select(i => Quote(i.Key) + ":" + i.Value)) + "}";
            string Files(SortedDictionary<string, SortedSet<int>> files) =>
                Map(files.Select(f => new KeyValuePair<string, string>(f.Key, List(f.Value.Select(line => line.ToString())))));
            string Number(float value) => value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

            var json = new StringBuilder("{");
            json.Append($"\"seed\":{Quote(seed)},\"shard\":{computer},\"targets\":");
            json.Append(List(targets.Select(t =>
                $"{{\"id\":{Quote(t.Id)},\"name\":{Quote(t.Name)},\"cases\":{t.Cases},\"done\":{t.Done},\"inputs\":{t.Inputs},\"checks\":{t.Checks},\"seconds\":{Number(t.Seconds)},\"bugs\":" +
                List(t.Bugs.Select(b => $"{{\"key\":{Quote(b.Key)},\"text\":{Quote(b.Value.text)},\"replay\":{Quote(b.Value.replay)},\"times\":{b.Value.times}}}")) + "}")));
            json.Append(",\"situations\":").Append(Map(Situations.Select(s => new KeyValuePair<string, string>(s.Key,
                $"{{\"all\":{List(s.Value.all.Select(Quote))},\"seen\":{List(s.Value.seen.Select(Quote))}}}"))));
            json.Append(",\"lines\":").Append(Files(FuzzCoverage.Lines));
            json.Append(",\"ran\":").Append(Map(FuzzCoverage.Ran.Select(r => new KeyValuePair<string, string>(r.Key, Files(r.Value)))));
            return json.Append("}").ToString();
        }
    }
}
#endif
