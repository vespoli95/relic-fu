#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using RelicRumble.Net;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// Basic staging fuzzer: throws malformed/extreme inputs at config, settings, text, online sanitizers and bug report
    /// URLs, then runs randomized chaotic combat matches checking for exceptions, NaN/Inf physics, and stuck rounds.
    /// Unity -batchmode -projectPath . -executeMethod RelicRumble.EditorTools.Playtest.RunFuzzFromCli (without -quit)
    /// </summary>
    public static partial class Playtest
    {
        private const int ParserIterations = 500;
        private const int FuzzMatches = 8;

        private static string FuzzReport => Path.Combine(Application.dataPath, "..", "Logs", "fuzz.md");

        public static void RunFuzzFromCli() => EnterGame(FuzzKey);

        private static int ResolveFuzzSeed()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fuzzSeed" && int.TryParse(args[i + 1], out int explicitSeed)) return explicitSeed;
            string run = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
            if (!string.IsNullOrEmpty(run) && int.TryParse(run, out int runSeed)) return runSeed * 7919 + 1337;
            return 1337;
        }

        private static IEnumerator RunFuzz(MatchManager match)
        {
            Results.Clear();
            Failures.Clear();
            Outcomes.Clear();
            int seed = ResolveFuzzSeed();
            var rng = new System.Random(seed);
            Debug.Log($"[Fuzz] Starting staging fuzz run with seed {seed}");

            Time.captureDeltaTime = 1f / 30f;
            UnityEngine.Random.InitState(seed);
            if (Camera.main != null) Camera.main.cullingMask = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            OnDemandRendering.renderFrameInterval = 100;

            yield return Attempt(match, "Title screen", LeaveTitle(match));
            yield return Attempt(match, $"Config & settings fuzz ({ParserIterations}x)", FuzzConfigAndSettings(rng));
            yield return Attempt(match, $"Text, online & bug-report fuzz ({ParserIterations}x)", FuzzStringsAndNet(rng));

            var cfg = ConfigManager.Current;
            cfg.match.entranceSeconds = cfg.match.battleTitleSeconds = cfg.match.roundStartCountdown = cfg.match.hitStopDuration = 0f;
            cfg.match.roundTimeSeconds = 25f;
            cfg.match.pointsToWin = 1;

            var allClasses = ClassCatalog.All;
            for (int m = 0; m < FuzzMatches; m++)
            {
                int fighters = rng.Next(2, 9);
                int arena = rng.Next(1, ArenaThemeBlueprints.Count + 1);
                bool teams = rng.Next(2) == 0;
                bool shrines = rng.Next(2) == 0;
                int traps = rng.Next(0, 4);
                var classes = new ClassId[fighters];
                for (int i = 0; i < fighters; i++)
                    classes[i] = allClasses[(m * 3 + i + rng.Next(allClasses.Count)) % allClasses.Count].Id;
                string label = $"Match {m + 1}/{FuzzMatches} ({fighters}p, arena {arena}, {(teams ? "teams" : "FFA")})";
                yield return Attempt(match, label, FuzzCombatMatch(match, rng, classes, arena, teams, shrines, traps));
            }

            ConfigManager.ResetToDefaults(false);
            WriteFuzzReport(seed);
            foreach (string failure in Failures) Debug.Log("::error title=Fuzz failed::" + failure);
            bool passed = Failures.Count == 0;
            if (passed) Debug.Log($"::notice title=Fuzz passed::Seed {seed}: {Outcomes.Count} checks passed ({ParserIterations}x parser fuzz + {FuzzMatches} chaotic matches).");
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static IEnumerator FuzzConfigAndSettings(System.Random rng)
        {
            string baseConfig = JsonUtility.ToJson(GameConfigData.CreateDefault());
            for (int i = 0; i < ParserIterations; i++)
            {
                string mutated = MutateString(rng, baseConfig);
                ConfigManager.Borrow(mutated);
                var cur = ConfigManager.Current;
                Check(cur != null && cur.match != null && cur.combat != null && cur.arena != null, "borrowed config had null section");
                Check(cur.match.pointsToWin >= 1 && cur.match.roundTimeSeconds >= 15f, "borrowed match config out of range");
                Check(cur.combat.fighterMaxHealth >= 1 && cur.combat.arrowMaxSpeed >= cur.combat.arrowMinSpeed, "borrowed combat config invalid");
                ConfigManager.Return();
            }

            string prevFolder = PersonalSettings.Folder;
            string tempDir = Path.Combine(Application.temporaryCachePath, "fuzz-settings-" + rng.Next(100000));
            try
            {
                PersonalSettings.Folder = tempDir;
                Directory.CreateDirectory(tempDir);
                string baseSettings = JsonUtility.ToJson(new PersonalSettings());
                var devices = (BindDevice[])Enum.GetValues(typeof(BindDevice));
                var actions = (BindAction[])Enum.GetValues(typeof(BindAction));
                for (int i = 0; i < ParserIterations; i++)
                {
                    File.WriteAllText(PersonalSettings.FilePath, MutateString(rng, baseSettings));
                    var loaded = PersonalSettings.Load();
                    Check(loaded.masterVolume >= 0f && loaded.masterVolume <= 1f, "fuzzed masterVolume out of range");
                    Check(loaded.textScale >= 1f && loaded.textScale <= PersonalSettings.MaxTextScale, "fuzzed textScale out of range");
                    Check(loaded.controls != null, "fuzzed controls was null");

                    // Try random rebinding calls and ensure no duplicate/invalid bindings ever appear.
                    var dev = devices[rng.Next(devices.Length)];
                    var act = actions[rng.Next(actions.Length)];
                    loaded.controls.TrySet(dev, act, RandomGarbage(rng, 24));
                    var kbSeen = new HashSet<string>();
                    foreach (var d in new[] { BindDevice.Keyboard1, BindDevice.Keyboard2 })
                        foreach (var a in ControlBindings.KeyboardActions)
                            Check(kbSeen.Add(loaded.controls.Get(d, a)), "duplicate keyboard binding after fuzz");
                    var padSeen = new HashSet<string>();
                    foreach (var a in ControlBindings.GamepadActions)
                        Check(padSeen.Add(loaded.controls.Get(BindDevice.Gamepad, a)), "duplicate gamepad binding after fuzz");
                }
            }
            finally
            {
                PersonalSettings.Folder = prevFolder;
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                PersonalSettings.Load();
            }
            yield return null;
        }

        private static IEnumerator FuzzStringsAndNet(System.Random rng)
        {
            for (int i = 0; i < ParserIterations; i++)
            {
                string s = RandomGarbage(rng, 64);
                string cleanName = OnlineRoom.CleanName(s, "Fallback");
                Check(!string.IsNullOrEmpty(cleanName) && cleanName.Length <= 14, $"CleanName invariant broken: '{cleanName}'");

                string cleanCode = OnlineRoom.CleanCode(s);
                foreach (char c in cleanCode)
                    Check((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'), $"CleanCode leaked char '{c}'");

                // Exercise packed/control/private-use chars through Words.Show and Words.Read.
                _ = Words.Show(s);
                _ = Words.Read(s);

                string mailto = BugReport.BuildMailtoUrl(s, RandomGarbage(rng, 32), RandomGarbage(rng, 32), s);
                Check(mailto.StartsWith("mailto:" + BugReport.Email + "?subject="), "mailto prefix broken");
                string query = mailto.Substring(mailto.IndexOf('?') + 1);
                Check(query.Split('&').Length == 2 && !query.Contains("#"), "mailto query encoding broken");
            }
            yield return null;
        }

        private static IEnumerator FuzzCombatMatch(
            MatchManager match, System.Random rng, ClassId[] classes, int arena, bool teams, bool shrines, int traps)
        {
            var cfg = ConfigManager.Current;
            cfg.arena.arenaPreset = arena;
            cfg.match.teamMode = teams;
            cfg.match.enableRelicShrines = shrines;
            cfg.arena.trapCount = traps;

            StartMatch(match, classes);
            for (int i = 0; i < match.Fighters.Count; i++)
                if (i % 2 == 0) Control(match.Fighters[i], new ChaoticFuzzInput(rng.Next()));

            int frames = 0;
            for (float end = Time.time + 35f; match.State == MatchState.Playing && Time.time < end;)
            {
                frames++;
                if (frames % 5 == 0)
                {
                    foreach (var f in match.Fighters)
                    {
                        if (f == null || !f.IsAlive) continue;
                        Vector3 p = f.transform.position;
                        Check(IsFinite(p), $"{f.name} had non-finite position {p}");
                        Check(p.magnitude < 120f, $"{f.name} flew out of bounds to {p}");
                    }
                }
                yield return null;
            }
            Check(_gameException == null, _gameException);
            match.ReturnToLobby();
            yield return null;
        }

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
            !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
            !float.IsNaN(v.z) && !float.IsInfinity(v.z);

        private static string MutateString(System.Random rng, string input)
        {
            int mode = rng.Next(6);
            if (mode == 0) return "";
            if (mode == 1) return RandomGarbage(rng, 48);
            if (mode == 2) return input.Substring(0, rng.Next(input.Length));
            var sb = new StringBuilder(input);
            int edits = rng.Next(1, 12);
            for (int e = 0; e < edits && sb.Length > 0; e++)
            {
                int at = rng.Next(sb.Length);
                if (rng.Next(3) == 0) sb.Remove(at, Math.Min(rng.Next(1, 10), sb.Length - at));
                else if (rng.Next(2) == 0) sb.Insert(at, rng.Next(2) == 0 ? "-999999" : "999999");
                else sb[at] = (char)rng.Next(32, 126);
            }
            return sb.ToString();
        }

        private static string RandomGarbage(System.Random rng, int maxLen)
        {
            const string pool = "abcXYZ0123456789 \n\r\t{}[]\"'&?#+=%<>\\/\uE000\uE001\uE002\uE003\uE004éü日한Ж";
            int len = rng.Next(0, maxLen + 1);
            var sb = new StringBuilder(len);
            for (int i = 0; i < len; i++) sb.Append(pool[rng.Next(pool.Length)]);
            return sb.ToString();
        }

        private static void WriteFuzzReport(int seed)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"### Staging Fuzz Report (seed `{seed}`)");
            sb.AppendLine();
            sb.AppendLine("| Check | Result | Time | Detail |");
            sb.AppendLine("| --- | --- | --- | --- |");
            foreach (var (name, passed, seconds, detail) in Outcomes)
                sb.AppendLine($"| {name} | {(passed ? "PASS" : "FAIL")} | {seconds:0.0}s | {detail ?? ""} |");
            Directory.CreateDirectory(Path.GetDirectoryName(FuzzReport));
            File.WriteAllText(FuzzReport, sb.ToString());
        }

        /// <summary>Deterministic chaotic input source that mashes movement, aim, attacks, jumps, dashes and abilities.</summary>
        private sealed class ChaoticFuzzInput : IInputSource
        {
            private readonly System.Random _rng;
            private bool _holding;

            public ChaoticFuzzInput(int seed) => _rng = new System.Random(seed);

            public FighterInputFrame PollInput(FighterController self)
            {
                bool prevHold = _holding;
                if (_rng.Next(6) == 0) _holding = !_holding;
                float scale = _rng.Next(10) == 0 ? 5f : 1f; // Occasional unnormalized vector to test clamping
                var move = new Vector2((float)(_rng.NextDouble() * 2 - 1), (float)(_rng.NextDouble() * 2 - 1)) * scale;
                var aim = new Vector2((float)(_rng.NextDouble() * 2 - 1), (float)(_rng.NextDouble() * 2 - 1));
                if (_rng.Next(8) == 0) aim = Vector2.zero;

                return new FighterInputFrame
                {
                    Move = move,
                    Aim = aim,
                    HasCursorWorldPos = _rng.Next(4) == 0,
                    CursorWorldPos = new Vector3((float)(_rng.NextDouble() * 40 - 20), 0f, (float)(_rng.NextDouble() * 40 - 20)),
                    ThrowHeld = _holding,
                    ThrowPressed = _holding && !prevHold,
                    ThrowReleased = !_holding && prevHold,
                    JumpPressed = _rng.Next(12) == 0,
                    DashPressed = _rng.Next(12) == 0,
                    AbilityPressed = _rng.Next(15) == 0
                };
            }
        }
    }
}
#endif
