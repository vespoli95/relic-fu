#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// Headless combat playtest for GitHub. Plays the real game with scripted input:
    /// every class must move, land its basic attack, use its ability and win a duel,
    /// then every arena is built at both sizes, and four and eight bots each fight one full round. Last, scripted players join online games on this PC, and a fight has to
    /// end the same way for the host and the guest, also with lag and lost messages.
    /// Unity -batchmode -projectPath . -executeMethod RelicRumble.EditorTools.Playtest.RunFromCli (without -quit)
    /// </summary>
    public static partial class Playtest
    {
        private const string RequestKey = "RelicRumble.Playtest", BalanceKey = "RelicRumble.BalancePlaytest", FuzzKey = "RelicRumble.FuzzPlaytest";
        // A clear lane in arena 1, away from the fountain, pools, platforms and sun seals.
        private static readonly Vector3 Near = new(6.5f, 0f, 3.5f), Far = new(9f, 0f, 3.5f), Mark = new(4f, 0f, 3.5f);
        private static readonly List<string> Results = new(), Failures = new();
        private static readonly List<(string Name, bool Passed, float Seconds, string Detail)> Outcomes = new();
        private static string PlaytestReport => Path.Combine(Application.dataPath, "..", "Logs", "playtest.md");
        private static string _gameException;

        public static void RunFromCli() => EnterGame(RequestKey);

        private static void EnterGame(string key)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity");
            // Entering play mode reloads scripts, so leave a note for the hook below.
            SessionState.SetBool(key, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            if (SessionState.GetBool(RequestKey, false) || SessionState.GetBool(BalanceKey, false) || SessionState.GetBool(FuzzKey, false))
                EditorApplication.update += Begin;
        }

        private static void Begin()
        {
            if (!Application.isPlaying || MatchManager.Instance == null) return;
            EditorApplication.update -= Begin;
            bool balance = SessionState.GetBool(BalanceKey, false);
            bool fuzz = SessionState.GetBool(FuzzKey, false);
            SessionState.EraseBool(RequestKey);
            SessionState.EraseBool(BalanceKey);
            SessionState.EraseBool(FuzzKey);
            Application.logMessageReceived += (message, stack, type) =>
            {
                // The Editor logs harmless exceptions of its own when it runs headless.
                if (type == LogType.Exception && stack.Contains("RelicRumble.")) _gameException ??= $"{message} {stack.Split('\n')[0]}";
            };
            MatchManager.Instance.StartCoroutine(
                fuzz ? RunFuzz(MatchManager.Instance) :
                balance ? RunBalance(MatchManager.Instance) :
                RunAll(MatchManager.Instance));
        }

        private static IEnumerator RunAll(MatchManager match)
        {
            Results.Clear();
            Failures.Clear();
            Outcomes.Clear();
            // Fixed steps run as fast as the machine allows and play out the same on a slow one.
            Time.captureDeltaTime = 1f / 30f;
            UnityEngine.Random.InitState(1);
            if (Camera.main != null) Camera.main.cullingMask = 0;
            yield return Attempt(match, "Title screen", LeaveTitle(match));
            var cfg = ConfigManager.Current;
            cfg.match.entranceSeconds = cfg.match.battleTitleSeconds = cfg.match.roundStartCountdown = cfg.match.hitStopDuration = 0f;
            cfg.match.teamMode = false;
            cfg.arena.arenaPreset = 1;

            yield return Attempt(match, "Lobby seats", LobbySeats(match));

            int pillars = cfg.arena.pillarCount, crates = cfg.arena.destructibleCrateCount, walls = cfg.arena.wallCount, traps = cfg.arena.trapCount;
            bool shrines = cfg.match.enableRelicShrines;
            cfg.arena.pillarCount = cfg.arena.destructibleCrateCount = cfg.arena.wallCount = cfg.arena.trapCount = 0;
            cfg.match.enableRelicShrines = false;
            // The duels use spots measured on the full-size arena.
            int small = cfg.arena.smallMaxFighters;
            cfg.arena.smallMaxFighters = 0;
            foreach (var def in ClassCatalog.All)
                yield return Attempt(match, def.Id.ToString(), Duel(match, def.Id));

            cfg.arena.pillarCount = pillars;
            cfg.arena.wallCount = walls;
            cfg.arena.trapCount = traps;
            cfg.arena.destructibleCrateCount = crates;
            cfg.match.enableRelicShrines = shrines;
            cfg.arena.smallMaxFighters = small;
            yield return Attempt(match, "Arena sizes", BothSizes(match));
            yield return Attempt(match, "Open edges", OpenEdges(match));
            yield return Attempt(match, "Breakable wall", BreakWall(match));
            yield return Attempt(match, "Walking in", WalkIn(match));
            cfg.match.entranceSeconds = cfg.match.battleTitleSeconds = cfg.match.roundStartCountdown = 0f;
            yield return Attempt(match, "Four-bot round", Brawl(match, 4));
            yield return Attempt(match, "Eight-bot round", Brawl(match, 8));

            // Connections need real time to answer.
            Time.captureDeltaTime = 0f;
            OnlineRoom.Codes = new LocalCodes();
            yield return Attempt(match, "Hosting online", HostOnline(match));
            CloseOnline();
            yield return Attempt(match, "Joining online", JoinOnline(match));
            CloseOnline();

            cfg.match.roundTimeSeconds = 90f;
            yield return Attempt(match, "Dropping out of an online fight", DropOut(match));
            CloseOnline();
            // A short round, one win. Sudden death makes sure it ends.
            cfg.match.pointsToWin = 1;
            cfg.match.roundTimeSeconds = 8f;
            cfg.match.suddenDeathShrinkSpeed = 8f;
            cfg.combat.fighterMaxHealth = 5; // With the usual health, 8 seconds can pass without a knockout.
            yield return Attempt(match, "Hosting an online fight", HostFight(match));
            CloseOnline();
            yield return Attempt(match, "Watching an online fight", WatchFight(match));
            CloseOnline();

            // 150 ms there and back, and one message in twenty lost each way.
            OnlineLink.TestLine = (5f, 75, 25);
            yield return Attempt(match, "Pressing buttons on a bad connection", PressButtons(match));
            CloseOnline();
            yield return Attempt(match, "Hosting on a bad connection", HostFight(match));
            CloseOnline();
            yield return Attempt(match, "Watching on a bad connection", WatchFight(match));
            CloseOnline();
            OnlineLink.TestLine = null;

            WritePlaytestReport();
            // GitHub turns these lines into notes on the run's page.
            foreach (string failure in Failures) Debug.Log("::error title=Playtest failed::" + failure);
            if (Failures.Count == 0) Debug.Log("::notice title=Playtest passed::" + string.Join(" | ", Results));
            EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
        }

        private static void WritePlaytestReport()
        {
            try
            {
                int passed = Outcomes.Count(o => o.Passed);
                float total = Outcomes.Sum(o => o.Seconds);
                var md = new StringBuilder();
                md.AppendLine($"## Playtest: {passed}/{Outcomes.Count} checks passed in {total:0.0}s");
                md.AppendLine();
                md.AppendLine("| Check | Result | Time | Details |");
                md.AppendLine("| --- | --- | ---: | --- |");
                foreach (var (name, ok, seconds, detail) in Outcomes)
                {
                    string safeDetail = (detail ?? "").Replace("\r", " ").Replace("\n", " ").Replace("|", "\\|");
                    md.AppendLine($"| {name} | {(ok ? "Pass" : "Fail")} | {seconds:0.0}s | {safeDetail} |");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(PlaytestReport));
                File.WriteAllText(PlaytestReport, md.ToString());
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not write playtest report: " + e.Message);
            }
        }

        /// <summary>Runs one test. A failed check or a game exception fails it, and the next one still runs.</summary>
        private static IEnumerator Attempt(MatchManager match, string name, IEnumerator test)
        {
            _gameException = null;
            _checkTheme = false;
            int resultsBefore = Results.Count;
            float started = Time.realtimeSinceStartup;
            string failure = null;
            var steps = new Stack<IEnumerator>();
            steps.Push(test);
            while (steps.Count > 0)
            {
                string error = _gameException;
                bool more = false;
                try { if (error == null) more = steps.Peek().MoveNext(); }
                catch (Exception e) { error = e.Message; }
                if (error != null)
                {
                    failure = error;
                    Failures.Add($"{name}: {error}");
                    break;
                }
                if (!more) steps.Pop();
                else if (steps.Peek().Current is IEnumerator inner) steps.Push(inner);
                else yield return null;
            }
            float elapsed = Time.realtimeSinceStartup - started;
            if (failure != null) Outcomes.Add((name, false, elapsed, failure));
            else Outcomes.Add((name, true, elapsed, string.Join("; ", Results.Skip(resultsBefore))));
            match.ReturnToLobby();
            yield return null;
        }

        /// <summary>Take the settings detour, then follow the local game button through the title fade.</summary>
        private static IEnumerator LeaveTitle(MatchManager match)
        {
            var music = MusicPlayer.Instance.GetComponents<AudioSource>();
            foreach (string name in new[] { "title", "lobby", "battle" })
                Check(music.Any(a => a.loop && a.clip != null && a.clip.name == name), "Missing loop " + name);
            foreach (string name in new[] { "menu-move", "menu-confirm", "menu-back" })
                Check(Resources.Load<AudioClip>("Media/" + name) != null, "Missing cue " + name);
            var cursor = PlayerSettings.defaultCursor;
            Check(cursor != null && new Rect(0, 0, cursor.width, cursor.height).Contains(PlayerSettings.cursorHotspot),
                "The desktop pointer is missing or its click point falls outside the texture");
            var ui = UnityEngine.Object.FindAnyObjectByType<PartyHudUI>();
            var fade = typeof(PartyHudUI).GetField("_titleFade", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(ui != null && fade != null, "PartyHudUI._titleFade was renamed, so update Playtest.cs");
            yield return null;
            var seats = match.Slots.Select(s => (s.IsJoined, s.IsBot, s.Name, s.SelectedClass)).ToArray();
            var settings = UnityEngine.Object.FindAnyObjectByType<SettingsMenu>();
            const BindingFlags method = BindingFlags.Instance | BindingFlags.NonPublic;
            var choose = typeof(PartyHudUI).GetMethod("ChooseFromMenu", method);
            typeof(PartyHudUI).GetMethod("OpenMainMenu", method).Invoke(ui, null);
            choose.Invoke(ui, new object[] { 3 }); // Settings
            Check(settings.IsOpen && match.State == MatchState.Title, "Settings left the title menu");
            settings.SetOpen(false);
            yield return null;
            choose.Invoke(ui, new object[] { 0 }); // Local game
            Check((float)fade.GetValue(ui) >= 0, "Local game did not start the fade");
            yield return Online(() => match.State == MatchState.Lobby, 10f, "a button press did not open the lobby");
            float gain = PersonalSettings.Current.masterVolume * PersonalSettings.Current.musicVolume;
            yield return Online(() => music.Any(a => a.clip != null && a.clip.name == "lobby" && a.volume >= gain * .95f),
                5f, "the lobby music did not fade in");
            Check(seats.SequenceEqual(match.Slots.Select(s => (s.IsJoined, s.IsBot, s.Name, s.SelectedClass))),
                "the settings detour changed the party");
        }

        private static IEnumerator LobbySeats(MatchManager match)
        {
            foreach (var slot in match.Slots) match.Remove(slot);
            match.ToggleSlotMode(0);
            match.ToggleSlotMode(1);
            match.ToggleSlotMode(5);
            match.Remove(match.Slots[1]);
            match.SetSlotClass(0, ClassId.Templar);
            match.SetSlotClass(5, ClassId.Ranger);
            match.StartFromLobby();
            yield return Until(() => match.IsGameplayActive, 6f, "a party with a gap failed to start");
            Check(match.Fighters.Count == 2 &&
                match.Fighters.Any(f => f.SlotIndex == 0 && f.ClassDef.Id == ClassId.Templar) &&
                match.Fighters.Any(f => f.SlotIndex == 5 && f.ClassDef.Id == ClassId.Ranger),
                "the party lost its seats or classes on match start");
        }

        private static IEnumerator Duel(MatchManager match, ClassId id)
        {
            StartMatch(match, id, ClassId.Templar);
            _checkTheme = true;
            FighterController hero = match.Fighters[0], dummy = match.Fighters[1];
            var input = new ScriptedInput { Target = dummy };
            Control(hero, input);
            Control(dummy, new ScriptedInput());

            // Walk in and land a basic attack.
            hero.TeleportTo(Far);
            dummy.TeleportTo(Mark);
            input.Walk = input.Attack = true;
            yield return Until(() => dummy.CurrentHealth < dummy.MaxHealth, 6f, "the basic attack never landed");
            Check(Vector3.Distance(hero.transform.position, Far) > .5f, "did not move");
            int basic = dummy.MaxHealth - dummy.CurrentHealth;

            // Stand still and use the ability.
            input.Walk = input.Attack = false;
            CombatProjectile.ClearAll();
            hero.TeleportTo(Near);
            dummy.TeleportTo(Mark);
            yield return Wait(.6f);
            int before = dummy.CurrentHealth;
            input.Ability = true;
            yield return Until(() => hero.AbilityCooldownNormalized > 0f, 1f, "the ability did not activate");
            input.Ability = false;
            if (id == ClassId.Bandit) Check(hero.IsAmbushReady, "Smoke Bomb did not hide him");
            else yield return Until(() => dummy.CurrentHealth < before, 2f, "the ability never hit");
            string ability = id == ClassId.Bandit ? "stealth" : (before - dummy.CurrentHealth).ToString();

            // Finish the fight.
            hero.TeleportTo(Far);
            dummy.TeleportTo(Mark);
            input.Walk = input.Attack = true;
            yield return Until(() => !dummy.IsAlive, 12f, "could not knock out the target");
            yield return null;
            var slot = match.Slots[0];
            Check(match.State == MatchState.RoundOver && slot.Score == 1 && slot.MatchKills == 1,
                $"the win was not counted ({match.State}, score {slot.Score}, knockouts {slot.MatchKills})");
            _checkTheme = false;
            Results.Add($"{id} attack {basic}, ability {ability}");
        }

        /// <summary>Builds every arena for four fighters and for eight, and checks that nothing is in the way.</summary>
        private static IEnumerator BothSizes(MatchManager match)
        {
            var cfg = ConfigManager.Current.arena;
            var arena = ArenaBuilder.Instance;
            int preset = cfg.arenaPreset;
            for (int id = 1; id <= ArenaThemeBlueprints.Count; id++)
            foreach (int fighters in new[] { 4, 8 })
            {
                cfg.arenaPreset = id;
                Seat(match, ClassCatalog.All.Take(fighters).Select(def => def.Id).ToArray());
                arena.BuildArena();
                CheckSize(fighters);
                string place = $"{arena.CurrentArenaName} for {fighters}: ";
                CheckLayout(arena, ArenaThemeBlueprints.Get(id), place);
                yield return null;
            }
            cfg.arenaPreset = preset;
            Results.Add($"{ArenaThemeBlueprints.Count} arenas fit at both sizes");
        }

        private static IEnumerator OpenEdges(MatchManager match)
        {
            var cfg = ConfigManager.Current.arena;
            int preset = cfg.arenaPreset, small = cfg.smallMaxFighters;
            foreach (int size in new[] { 0, 4 })
            foreach (int id in new[] { 11, 14 })
            {
                cfg.smallMaxFighters = size;
                cfg.arenaPreset = id;
                StartMatch(match, ClassId.Ranger, ClassId.Templar, ClassId.Ranger, ClassId.Templar);
                foreach (var f in match.Fighters) Control(f, new ScriptedInput());
                // Both channels, or just off a satellite and the side of a diagonal crossing.
                var a = match.Fighters[0];
                var b = match.Fighters[1];
                float w = ArenaBuilder.Width, d = ArenaBuilder.Depth;
                a.TeleportTo(new Vector3((id == 11 ? -.18f : -.32f)*w, 0, 0));
                b.TeleportTo(new Vector3(.18f*w, 0, id == 11 ? 0 : -.035f*d));
                yield return Until(() => !a.IsAlive && !b.IsAlive, .5f, "both falls should knock out");
                Check(a.Falling && b.Falling && match.Fighters.Count(f => f.IsAlive) == 2, "missing fall or extra knockout");
                var first = a.transform.Find($"Visual_{a.ClassDef.Id}");
                var second = b.transform.Find($"Visual_{b.ClassDef.Id}");
                bool VisibleExit(Transform body) => body.gameObject.activeInHierarchy &&
                    (id == 11 ? body.position.z < -4f : body.position.y < -.75f);
                yield return Until(() => VisibleExit(first) && VisibleExit(second), 1, "fighters disappeared without being swept away or dropping");
                yield return Until(() => !a.Falling && !b.Falling, 2, "the fall did not finish");
                Check(!first.gameObject.activeSelf && !second.gameObject.activeSelf, "a fallen fighter stayed visible");
                Check(match.IsGameplayActive && a.CurrentHealth == 0 && b.CurrentHealth == 0, "a fall changed the wrong result");
                match.ReturnToLobby();
                yield return null;
            }
            cfg.arenaPreset = preset;
            cfg.smallMaxFighters = small;
        }

        private static void CheckSize(int fighters)
        {
            var cfg = ConfigManager.Current.arena;
            bool small = fighters <= cfg.smallMaxFighters;
            Check(ArenaBuilder.Width == (small ? cfg.smallArenaWidth : cfg.arenaWidth) && ArenaBuilder.Depth == (small ? cfg.smallArenaDepth : cfg.arenaDepth),
                $"{fighters} fighters got a {ArenaBuilder.Width} by {ArenaBuilder.Depth} arena");
        }

        private static void CheckLayout(ArenaBuilder arena, ArenaThemeBlueprint bp, string place)
        {
            float w = ArenaBuilder.Width, d = ArenaBuilder.Depth;
            Physics.SyncTransforms();
            var goals = new List<(string name, Vector3 at)>();
            for (int i = 0; i < 8; i++) goals.Add(($"spawn {i + 1}", arena.GetSpawnPoint(i)));

            // You can stand on the platform you see, and walk to the foot of its stairs.
            foreach (var e in bp.ElevatedStructures)
            {
                var top = new Vector3(e.Nx * w, e.TopY, -e.Nz * d);
                Check(Mathf.Abs(arena.SampleGroundElevation(top.x, top.z, 10f) - e.TopY) < .01f, $"{place}{e.Name} can't be stood on");
                var bounds = GameObject.Find(e.Name).GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds);
                Check(bounds.Any(b => b.size.x > e.Width * .8f && b.size.z > e.Depth * .8f && new Vector2(b.center.x - top.x, b.center.z - top.z).magnitude < .1f),
                    $"{place}{e.Name} is drawn somewhere else");
                float alongX = e.Width * .5f + e.StairsLength + .6f, alongZ = e.Depth * .5f + e.StairsLength + .6f;
                goals.Add((e.Name + "'s stairs", new Vector3(top.x, 0, top.z) + e.StairsSide switch {
                    StairSide.PosX => Vector3.right * alongX, StairSide.NegX => Vector3.left * alongX,
                    StairSide.PosZ => Vector3.back * alongZ, _ => Vector3.forward * alongZ // The layout's Z points the other way.
                }));
            }
            foreach (var p in bp.Portals)
                foreach (string end in new[] { "_A", "_B" })
                {
                    var at = GameObject.Find(p.Name + end).transform.position;
                    foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        Check(Physics.Raycast(at + side * .9f + Vector3.up * 5f, Vector3.down, 10f, 1 << 1), $"{place}{p.Name + end} is not on the floor");
                    goals.Add((p.Name + end, new Vector3(at.x, 0, at.z)));
                }
            foreach (var box in arena.GetComponentsInChildren<BoxCollider>())
            {
                if (!box.name.StartsWith("Pillar_") && !box.name.StartsWith("Crate_") && !box.name.StartsWith("AlchemistBarrel_")) continue;
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    Check(arena.SampleGroundElevation(box.bounds.center.x + x * box.bounds.extents.x, box.bounds.center.z + z * box.bounds.extents.z, 10f) < .01f,
                        $"{place}{box.name} touches a platform");
            }

            if (bp.Id >= 11) goals.Add(("emblem", Vector3.zero));
            if (bp.Id == 13)
                foreach (int side in new[] { -1, 1 }) goals.Add(("flank", new Vector3(w * .34f * side, 0, 0)));
            foreach (var span in arena.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Crossing")))
            {
                goals.Add((span.name, span.position));
                Check(!arena.OverGap(span.position, 1.1f), place + "narrow or missing " + span.name);
            }
            if (bp.Fall != FallKind.None)
                Check(goals.Count(g => g.name.StartsWith("Crossing")) == 4, place + "missing crossing");
            CheckProps(arena, place);
            CheckWalls(arena, bp, place);
            CheckGate(arena, bp, place);
            CheckEmblem(arena, bp, place);
            CheckTraps(arena, bp, place, goals);
            // A pillar that doesn't fit takes the ring on the floor with it. The floor's picture has no rings on the emblem. The arena before this one is switched off, but still there until the frame ends.
            foreach (var t in arena.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RunePillar_") && !t.gameObject.activeSelf && t.parent.gameObject.activeInHierarchy &&
                    bp.KeepPillars.Contains(int.Parse(t.name.Substring(11))) && !PillarOnEmblem(bp, int.Parse(t.name.Substring(11))))
                    Check(arena.GetComponentsInChildren<Transform>().Any(c => c.name == "BareFloor_" + t.name.Substring(11)), $"{place}{t.name} is gone but its ring is still on the floor");

            // Spread out from the first spawn over the open floor, half a metre at a time.
            const float step = .5f;
            var reached = new HashSet<Vector2Int>();
            var open = new Queue<Vector2Int>();
            var first = Vector2Int.RoundToInt(new Vector2(goals[0].at.x, goals[0].at.z) / step);
            open.Enqueue(first);
            reached.Add(first);
            while (open.Count > 0)
            {
                var cell = open.Dequeue();
                foreach (var way in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    var next = cell + way;
                    var at = new Vector3(next.x * step, 0, next.y * step);
                    if (reached.Contains(next) || arena.OverGap(at, .45f) || arena.SampleGroundElevation(at.x, at.z, 10f) > .15f ||
                        Physics.CheckSphere(at + Vector3.up * .6f, .45f, 1 << 0, QueryTriggerInteraction.Ignore)) continue;
                    reached.Add(next);
                    open.Enqueue(next);
                }
                Check(reached.Count < w * d / (step * step), place + "the walls have a gap");
            }
            foreach (var (name, at) in goals)
                Check(reached.Any(cell => new Vector2(cell.x * step - at.x, cell.y * step - at.z).magnitude < .8f), $"{place}{name} can't be reached");
        }

        /// <summary>The right number of pillars and walls stand, and each wall is drawn where it blocks, clear of what it could spoil.</summary>
        private static void CheckWalls(ArenaBuilder arena, ArenaThemeBlueprint bp, string place)
        {
            int pillars = arena.GetComponentsInChildren<BoxCollider>().Count(box => box.name.StartsWith("Pillar_"));
            var walls = arena.GetComponentsInChildren<BreakableWall>().Where(wall => !wall.IsTower).ToArray();
            Check(arena.GetComponentsInChildren<BreakableWall>().Count(wall => wall.IsTower) == pillars, place + "a pillar can't be broken");
            Check(pillars == bp.KeepPillars.Take(ArenaBuilder.IsSmall ? 2 : 3).Count(i => !PillarOnEmblem(bp, i)), $"{place}{pillars} pillars stand");
            // A small arena may lose a section that would cross the emblem.
            int sections = bp.Walls.Take(ArenaBuilder.IsSmall ? 2 : 4).Sum(wall => wall.Sections.Length);
            Check(ArenaBuilder.IsSmall ? walls.Length > 0 && walls.Length <= sections : walls.Length == sections, $"{place}{walls.Length} wall sections stand");
            var joined = new HashSet<char>();
            foreach (var wall in walls)
            {
                var at = wall.transform.position;
                var seen = wall.GetComponent<MeshRenderer>().bounds;
                bool alongZ = seen.size.z > seen.size.x;
                Check(Mathf.Abs(arena.SampleGroundElevation(at.x, at.z, 10f) - BreakableWall.Height) < .01f, $"{place}{wall.name} can't be stood on");
                // From end to end, but not past it.
                foreach (float end in new[] { -1f, 1f })
                {
                    var along = (alongZ ? Vector3.forward : Vector3.right) * end;
                    Check(wall.Distance(at + along * (wall.Length * .5f - .05f)) == 0 && wall.Distance(at + along * (wall.Length * .5f + .2f)) > 0,
                        $"{place}{wall.name} is turned the wrong way");
                    if (Physics.OverlapSphere(at + along * (wall.Length * .5f) + Vector3.up, .2f, 1 << 0).Any(c => c.name.StartsWith("Wall_")))
                        joined.Add(wall.name["BreakableWall_".Length]);
                }
                Check(Mathf.Abs(Mathf.Max(seen.size.x, seen.size.z) - wall.Length) < .3f && Mathf.Abs(Mathf.Min(seen.size.x, seen.size.z) - BreakableWall.Depth) < .3f,
                    $"{place}{wall.name} is drawn {seen.size.x:0.0} by {seen.size.z:0.0} m");
                var rest = walls.Where(other => other != wall && other.name[14] == wall.name[14]).ToArray();
                Check(rest.Length == 0 || rest.Any(other => Touch(wall, other)), $"{place}{wall.name} is apart from the rest of its wall");
                for (int i = 0; i < 8; i++) Check(wall.Distance(arena.GetSpawnPoint(i)) > .9f, $"{place}{wall.name} stands at spawn {i + 1}");
                foreach (var rune in arena.GetComponentsInChildren<ArenaRune>()) Check(wall.Distance(rune.transform.position) > .9f, $"{place}{wall.name} covers a seal");
                foreach (var gate in arena.GetComponentsInChildren<RunicPortal>()) Check(wall.Distance(gate.transform.position) > 1.4f, $"{place}{wall.name} blocks {gate.name}");
            }
            Check(joined.Contains('0'), $"{place}the first wall does not touch the border");
            foreach (string gone in bp.LeftOut ?? Array.Empty<string>())
                Check(arena.GetComponentsInChildren<Transform>().All(t => t.name != gone), $"{place}{gone} should be gone");
        }

        /// <summary>Only three arenas have spike traps. Each is drawn as big as it is, and there is room to walk around it to everywhere.</summary>
        private static void CheckTraps(ArenaBuilder arena, ArenaThemeBlueprint bp, string place, List<(string name, Vector3 at)> goals)
        {
            var traps = arena.GetComponentsInChildren<SpikeTrap>();
            int wanted = bp.Id is 1 or 4 or 9 ? ArenaBuilder.IsSmall ? 2 : 3 : 0;
            Check(traps.Length == wanted, $"{place}{traps.Length} spike traps, not {wanted}");
            foreach (var trap in traps)
            {
                var at = trap.transform.position;
                var seen = trap.GetComponent<MeshRenderer>().bounds;
                Check(Mathf.Abs(seen.size.x - SpikeTrap.Size) < .2f && Mathf.Abs(seen.size.z - SpikeTrap.Size) < .2f && seen.max.y < .1f, $"{place}{trap.name} is drawn {seen.size}");
                // A fighter's width of dry, flat floor all around.
                const float reach = SpikeTrap.Size * .5f + 1f;
                for (float x = -reach; x <= reach; x += reach * .25f)
                for (float z = -reach; z <= reach; z += reach * .25f)
                {
                    var spot = at + new Vector3(x, 0, z);
                    Check(Physics.Raycast(spot + Vector3.up * 5, Vector3.down, 10, 1 << 1) && arena.SampleGroundElevation(spot.x, spot.z, 10f) < .15f && !arena.IsInMoat(spot) &&
                        !Physics.CheckSphere(spot + Vector3.up * .6f, .05f, 1 << 0, QueryTriggerInteraction.Ignore), $"{place}something is in the way beside {trap.name} at {spot}");
                }
                foreach (var (name, goal) in goals) Check(name.EndsWith("stairs") || (goal - at).magnitude > 2.8f, $"{place}{trap.name} is too close to {name}");
            }
            if (wanted == 0) return;
            for (int i = 1; i < 8; i++)
            {
                Vector3 now = goals[0].at, spawn = goals[i].at;
                now.y = spawn.y = 0;
                for (int step = 0; step < 200 && (now - spawn).magnitude > 1.1f; step++)
                {
                    now = arena.Routes.Next(now, spawn);
                    Check(!traps.Any(trap => trap.Covers(now)), $"{place}bots walk over a spike trap to spawn {i + 1}");
                }
                Check((now - spawn).magnitude <= 1.1f, $"{place}bots can't get around the spike traps to spawn {i + 1}");
            }
        }

        /// <summary>The drawbridge is in a bottom wall with nothing in its way, and there is a dry way from it to every spawn.</summary>
        private static void CheckGate(ArenaBuilder arena, ArenaThemeBlueprint bp, string place)
        {
            var bridge = arena.GetComponentInChildren<Drawbridge>();
            Check(bridge != null && bridge.Open == 0, place + "there is no raised drawbridge");
            Check(bridge.transform.position == arena.Gate && arena.Gate.z < ArenaBuilder.Depth * -.3f, place + "the drawbridge is not at the bottom");
            if (bp.Id >= 11)
            {
                var moat = arena.GetComponentInChildren<ArenaMoat>();
                Check(moat != null, place + "missing outer moat");
                float middle = arena.Gate.z - Drawbridge.Hinge - Drawbridge.Length * .5f;
                float water = moat.Beyond(arena.Gate.x, middle);
                Check(water > 0 && water < ArenaMoat.Width, place + "the drawbridge does not cross the moat");
            }
            // The wall is closed behind it, and goes on for at least a tower's width on both sides.
            const float side = Drawbridge.HalfWidth + 1.1f;
            for (float x = -side; x <= side; x += side * .5f)
                Check(Physics.OverlapSphere(arena.Gate + new Vector3(x, 1, -.5f), .2f, 1 << 0).Any(c => c.name.StartsWith("Wall_")), place + "the drawbridge is not in a wall");
            foreach (var part in arena.GetComponentsInChildren<MeshRenderer>())
            {
                if (part.GetComponentInParent<Drawbridge>() != null || part.name.StartsWith("AmbientMote_")) continue;
                var box = part.bounds;
                // Where the opening is, only the ground may be lower than a fighter's knee.
                Check(box.max.y < .5f || box.min.y > 5 || box.size.z > 9 || Mathf.Abs(box.center.x - arena.Gate.x) >= box.extents.x + Drawbridge.HalfWidth - .1f ||
                    Mathf.Abs(box.center.z - (arena.Gate.z - .9f)) >= box.extents.z + .4f, $"{place}{part.name} stands in the opening");
            }
            for (float x = -1; x <= 1; x++)
            for (float z = 1; z <= 2; z++)
            {
                var at = arena.Gate + new Vector3(x, 0, z);
                Check(!Physics.CheckSphere(at + Vector3.up * .8f, .5f, 1 << 0, QueryTriggerInteraction.Ignore) && arena.SampleGroundElevation(at.x, at.z, 10f) < .15f,
                    place + "something stands behind the drawbridge");
            }
            for (int i = 0; i < 8; i++)
            {
                var spawn = arena.GetSpawnPoint(i);
                var way = arena.WayIn(arena.Gate + Vector3.forward, spawn);
                Check(way[^1] == new Vector3(spawn.x, 0, spawn.z), $"{place}the way to spawn {i + 1} ends somewhere else");
                for (int k = 1; k < way.Count; k++)
                {
                    int count = Mathf.CeilToInt((way[k] - way[k - 1]).magnitude / .25f);
                    for (int j = 0; j <= count; j++)
                    {
                        var at = Vector3.Lerp(way[k - 1], way[k], j / (float)count);
                        Check(!arena.IsInMoat(at) && !arena.OverGap(at) && arena.SampleGroundElevation(at.x, at.z, 10f) < .15f && !Physics.CheckSphere(at + Vector3.up * .8f, .2f, 1 << 0, QueryTriggerInteraction.Ignore),
                            $"{place}something is in the way to spawn {i + 1}");
                    }
                }
            }
        }

        /// <summary>
        /// Round 1 starts outside the gate, then counts 3, 2, 1. Later rounds only count. These clocks run in real time,
        /// which the fixed steps of the other tests don't speed up.
        /// </summary>
        private static IEnumerator WalkIn(MatchManager match)
        {
            var rules = ConfigManager.Current.match;
            (rules.entranceSeconds, rules.roundStartCountdown, rules.battleTitleSeconds) = (7, 3, 1.2f);
            Seat(match, ClassCatalog.All.Select(def => def.Id).ToArray());
            match.StartNewMatch();
            var arena = ArenaBuilder.Instance;
            var bridge = arena.GetComponentInChildren<Drawbridge>();
            var spawns = Enumerable.Range(0, 8).Select(arena.GetSpawnPoint).ToArray();
            float outside = arena.Gate.z - Drawbridge.Hinge - Drawbridge.Length;
            Check(match.State == MatchState.Countdown && match.EntranceRemaining == 7, "the first round did not start with the entrance");
            foreach (var f in match.Fighters) Check(f.transform.position.z < outside, f.DisplayName + " did not start outside");
            bool open = false;
            var before = match.Fighters.Select(f => f.transform.position).ToArray();
            yield return Online(() =>
            {
                open |= bridge.Open > .9f;
                for (int i = 0; i < 8; i++)
                {
                    var at = match.Fighters[i].transform.position;
                    Check((at - before[i]).magnitude < 1, match.Fighters[i].DisplayName + " jumped ahead");
                    before[i] = at;
                    if (at.z > outside + .3f && at.z < arena.Gate.z)
                        Check(Entrance.BridgeAt(match.EntranceElapsed, 8) > .9f && Mathf.Abs(at.x - arena.Gate.x) < Drawbridge.HalfWidth - .5f, match.Fighters[i].DisplayName + " did not walk over the bridge");
                }
                Check(!match.IsGameplayActive, "the fight started during the entrance");
                return match.EntranceRemaining <= 0;
            }, 20f, "the entrance never ended");
            yield return null;
            float gain = PersonalSettings.Current.masterVolume * PersonalSettings.Current.musicVolume;
            Check(MusicPlayer.Instance.GetComponents<AudioSource>().Any(a =>
                a.clip != null && a.clip.name == "battle" && a.loop && a.volume >= gain * .95f),
                "Tavern Brawl did not take over during the entrance");
            Check(open && bridge.Open == 0, "the bridge did not come down and go up again");
            for (int i = 0; i < 8; i++) Check((match.Fighters[i].transform.position - spawns[i]).magnitude < .05f, match.Fighters[i].DisplayName + " is not at its spawn");
            yield return CountIn(match);

            // Later rounds have no entrance.
            for (int i = 1; i < 8; i++) match.Fighters[i].ReceiveLethalHit(match.Fighters[0], Vector3.left, "test");
            yield return Online(() => match.RoundNumber == 2, 20f, "the second round never came");
            Check(match.EntranceRemaining == 0 && match.State == MatchState.Countdown, "the second round has an entrance too");
            yield return CountIn(match);
            Results.Add("Eight fighters walked in");
        }

        private static IEnumerator CountIn(MatchManager match)
        {
            var heard = new List<int>();
            yield return Online(() =>
            {
                int number = Mathf.CeilToInt(match.CountdownRemaining);
                if (match.State == MatchState.Countdown && (heard.Count == 0 || heard[^1] != number)) heard.Add(number);
                if (match.State == MatchState.Countdown) Check(match.TitleRemaining == 0, "BATTLE! came before the countdown");
                return match.State == MatchState.Playing;
            }, 10f, "the countdown never ended");
            Check(heard.SequenceEqual(new[] { 3, 2, 1 }), "it counted " + string.Join(", ", heard));
            Check(match.IsGameplayActive && match.TitleRemaining > 0, "the fight did not start with BATTLE!");
        }

        private static Rect Around(Vector3 at, float size) => new(at.x - size * .5f, at.z - size * .5f, size, size);

        private static bool PillarOnEmblem(ArenaThemeBlueprint bp, int i) => ArenaBuilder.OnEmblem(Around(
            new Vector3(bp.PillarLayout[i].x * ArenaBuilder.Width, 0, -bp.PillarLayout[i].y * ArenaBuilder.Depth), ArenaBuilder.PillarWidth(bp, i)));

        /// <summary>Only a fountain stands on the emblem in the middle of the floor.</summary>
        private static void CheckEmblem(ArenaBuilder arena, ArenaThemeBlueprint bp, string place)
        {
            float w = ArenaBuilder.Width, d = ArenaBuilder.Depth;
            Check(ArenaBuilder.OnEmblem(Around(new Vector3(w * .1f, 0, 0), .1f)) && !ArenaBuilder.OnEmblem(Around(new Vector3(0, 0, d * .18f), .1f)), place + "the emblem is somewhere else");
            var on = new List<(string name, Rect box)>();
            foreach (var box in arena.GetComponentsInChildren<BoxCollider>())
            {
                if (!box.name.StartsWith("Pillar_") && !box.name.StartsWith("Crate_") && !box.name.StartsWith("AlchemistBarrel_")) continue;
                // Crates stand a little turned, so follow their own outline. The upright box around one is bigger than the crate.
                for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    on.Add((box.name, Around(box.transform.TransformPoint(box.center + Vector3.Scale(box.size, new Vector3(x, 0, z) * .125f)), 0)));
            }
            foreach (var wall in arena.GetComponentsInChildren<BreakableWall>().Where(wall => !wall.IsTower))
            {
                var seen = wall.GetComponent<MeshRenderer>().bounds;
                on.Add((wall.name, new Rect(seen.center.x - seen.extents.x + .1f, seen.center.z - seen.extents.z + .1f, seen.size.x - .2f, seen.size.z - .2f)));
            }
            foreach (var rune in arena.GetComponentsInChildren<ArenaRune>()) on.Add(("a seal", Around(rune.transform.position, 1.5f)));
            foreach (var trap in arena.GetComponentsInChildren<SpikeTrap>()) on.Add((trap.name, Around(trap.transform.position, SpikeTrap.Size)));
            foreach (var gate in arena.GetComponentsInChildren<RunicPortal>()) on.Add((gate.name, Around(gate.transform.position, 1f)));
            foreach (var pool in bp.Moats)
            {
                float x = pool.Width * Mathf.Min(1, w / 36), z = pool.DepthFrac * d;
                on.Add((pool.Name, new Rect(pool.Nx * w - x * .5f, -pool.Nz * d - z * .5f, x, z)));
            }
            foreach (var (name, box) in on) Check(!ArenaBuilder.OnEmblem(box), $"{place}{name} crosses the emblem");
        }

        /// <summary>Do two sections meet? One of them ends at the other's side or end.</summary>
        private static bool Touch(BreakableWall a, BreakableWall b)
        {
            bool Ends(BreakableWall one, BreakableWall other) =>
                other.Distance(one.transform.position + one.transform.right * (one.Length * .5f)) < .05f ||
                other.Distance(one.transform.position - one.transform.right * (one.Length * .5f)) < .05f;
            return Ends(a, b) || Ends(b, a);
        }

        /// <summary>Sunstone's free wall has open floor on both sides.</summary>
        internal static BreakableWall FreeWall() =>
            ArenaBuilder.Instance.GetComponentsInChildren<BreakableWall>().FirstOrDefault(wall => wall.name == "BreakableWall_2_0");

        /// <summary>A wall stops a fighter and shots. The third hit breaks it, and then the way is open.</summary>
        private static IEnumerator BreakWall(MatchManager match)
        {
            ConfigManager.Current.arena.arenaPreset = 1;
            // Small arenas don't have the free wall.
            int small = ConfigManager.Current.arena.smallMaxFighters;
            ConfigManager.Current.arena.smallMaxFighters = 0;
            StartMatch(match, ClassId.Ranger, ClassId.Templar);
            ConfigManager.Current.arena.smallMaxFighters = small;
            FighterController hero = match.Fighters[0], dummy = match.Fighters[1];
            var input = new ScriptedInput { Target = dummy, Walk = true };
            Control(hero, input);
            Control(dummy, new ScriptedInput());
            var wall = FreeWall();
            Check(wall != null, "there is no wall");
            Vector3 at = wall.transform.position, across = -wall.transform.forward;
            float Past() => Vector3.Dot(hero.transform.position - at, across);
            hero.TeleportTo(at - across * 1.8f);
            dummy.TeleportTo(at + across * 4.2f);
            yield return Wait(1f);
            Check(Past() < BreakableWall.Depth * -.5f && Past() > -1.6f, "the wall did not stop a walking fighter");
            for (int hit = 1; hit <= BreakableWall.Strength; hit++)
            {
                Check(wall.gameObject.activeInHierarchy, $"the wall broke after {hit - 1} hits");
                CombatProjectile.Spawn(hero, ProjectileKind.Arrow, at - across * 1.4f + Vector3.up * .85f, across, 15f, 12f, 1, "test");
                int left = BreakableWall.Strength - hit;
                yield return Until(() => wall.Left == left, 1f, $"shot {hit} did not hurt the wall");
                yield return Wait(.3f);
            }
            Check(!wall.gameObject.activeInHierarchy && dummy.CurrentHealth == dummy.MaxHealth, "the wall did not break, or let a shot through");
            yield return Until(() => Past() > 0, 2f, "a fighter could not walk where the wall had been");

            var tower = ArenaBuilder.Instance.GetComponentsInChildren<BreakableWall>().First(w => w.IsTower);
            at = tower.transform.position;
            for (int hit = 1; hit <= BreakableWall.Strength; hit++)
            {
                Check(tower.gameObject.activeInHierarchy, $"the tower broke after {hit - 1} hits");
                CombatProjectile.Spawn(hero, ProjectileKind.Arrow, at + new Vector3(0, .85f, -2.2f), Vector3.forward, 15f, 12f, 1, "test");
                int left = BreakableWall.Strength - hit;
                yield return Until(() => tower.Left == left, 1f, $"shot {hit} did not hurt the tower");
                yield return Wait(.3f);
            }
            Check(!tower.gameObject.activeInHierarchy, "the tower did not break");
            Results.Add("A wall and a tower broke after 3 hits each");
        }

        /// <summary>Every bush and fountain can be seen and has the parts the game moves.</summary>
        private static void CheckProps(ArenaBuilder arena, string place)
        {
            foreach (var t in arena.GetComponentsInChildren<Transform>())
            {
                string[] parts = t.name.StartsWith("ArenaFoliage_") ? new[] { "Sway" } : t.name == "SunstoneFountain" ? new[] { "Water" } : null;
                if (parts == null) continue;
                foreach (string part in parts) Check(t.Find(part) != null, $"{place}{t.name} has no {part}");
                var shapes = t.GetComponentsInChildren<MeshRenderer>();
                Check(shapes.Any(s => s.enabled && s.sharedMaterial != null && s.GetComponent<MeshFilter>().sharedMesh != null), $"{place}{t.name} can't be seen");
            }
        }

        private static bool _checkTheme;

        /// <summary>Effects keep to the theme: its inks only, and no plain spheres or capsules. The Priest's bolt is the one exception.</summary>
        private static void CheckTheme()
        {
            foreach (var shape in UnityEngine.Object.FindObjectsByType<MeshFilter>())
                Check(shape.name == "Holy Bolt" || shape.sharedMesh == null || (shape.sharedMesh.name != "Sphere" && shape.sharedMesh.name != "Capsule"), $"{shape.name} is a plain {shape.sharedMesh?.name}");
            foreach (var burst in UnityEngine.Object.FindObjectsByType<TransientBurstEffect>())
                Check(IsInk(burst.Color), "a burst is not in one of the theme's inks: " + burst.Color);
            foreach (var ring in UnityEngine.Object.FindObjectsByType<InkRing>())
                Check(ring.name == "BowAimLine" || ring.Color == Inks.Danger || IsInk(ring.Color), $"{ring.name} is not in one of the theme's inks: {ring.Color}");
        }

        /// <summary>One of the theme's inks, or the color of a relic.</summary>
        private static bool IsInk(Color color) => Inks.All.Contains(color) || Inks.Pastels.Any(pastel => pastel.Main == color);

        /// <summary>In sudden death, the edge you see is where it starts to kill.</summary>
        private static void CheckSuddenDeath(float radius)
        {
            var edge = GameObject.Find("SuddenDeathRing");
            Check(edge != null && edge.GetComponent<InkRing>().Radius == radius, "the sudden death edge is not where it kills");
        }

        private static IEnumerator Brawl(MatchManager match, int fighters)
        {
            StartMatch(match, ClassCatalog.All.Take(fighters).Select(def => def.Id).ToArray());
            CheckSize(fighters);
            float start = Time.time;
            // Sudden death closes the arena, so every round has to end.
            yield return Until(() =>
            {
                if (match.IsSuddenDeath) CheckSuddenDeath(match.CurrentSuddenDeathRadius);
                return match.State != MatchState.Playing;
            }, 150f, "the round never ended");
            ArenaBuilder.Instance.UpdateSuddenDeathVisual(true, 7.5f);
            CheckSuddenDeath(7.5f);
            int alive = match.Fighters.Count(f => f.IsAlive), knockouts = match.Slots.Sum(s => s.MatchKills);
            Check(match.State == MatchState.RoundOver && alive <= 1, $"ended with {alive} fighters standing");
            Check(knockouts > 0, "no bot knocked out another");
            Results.Add($"{fighters}-bot round {knockouts} knockouts in {Time.time - start:0}s");
        }

        // ---- Online lobby. LocalCodes stands in for Unity Relay, and everything else is what players use. ----

        private const string Code = "PLAY22";
        private static readonly List<OnlineGuest> Guests = new();
        private static OnlineLink _host;

        internal class LocalCodes : IOnlineCodes
        {
            public static readonly OnlineRoute Route = new() { Code = Code, Port = 47822 };
            public Task<OnlineRoute> Create(int guests) => Task.FromResult(Route);
            public Task<OnlineRoute> Join(string code) =>
                code == Code ? Task.FromResult(Route) : throw new OnlineException(OnlineRoom.NoSuchGame);
        }

        /// <summary>Stands in for GitHub. The download goes on until Finish is called.</summary>
        internal sealed class LocalUpdates : IUpdates
        {
            public string Version = "999.0";
            public bool IsDown;
            public int Downloads, Restarts;
            public Action<float> Say;
            private TaskCompletionSource<bool> _work;

            public string Page => "https://example.com/releases";
            public Task<string> Newest() => IsDown ? throw new IOException("Nobody answers.") : Task.FromResult(Version);
            public async Task Prepare(Action<float> progress, System.Threading.CancellationToken stop)
            {
                Downloads++;
                Say = progress;
                var work = _work = new TaskCompletionSource<bool>();
                using (stop.Register(() => work.TrySetCanceled())) await work.Task;
            }
            public void Restart() => Restarts++;
            public void Finish(Exception problem = null)
            {
                if (problem == null) _work?.TrySetResult(true);
                else _work?.TrySetException(problem);
            }
        }

        /// <summary>The game hosts, and scripted guests join, get refused, drop out and come back.</summary>
        private static IEnumerator HostOnline(MatchManager match)
        {
            var room = OnlineRoom.Instance;
            foreach (var slot in match.Slots) match.Remove(slot);
            match.ToggleSlotMode(3);
            room.Create();
            yield return Online(() => room.IsHost, 5f, "could not host", () => room.Notice);
            Check(room.Code == Code && !match.Slots[0].IsBot && match.Slots[0].IsJoined, "the host did not get a seat");

            var ada = Guest("ada", "Ada");
            yield return Online(() => ada.Joined, 10f, "the right code did not work", () => ada.Ended);
            var seat = match.Slots[ada.Seat];
            Check(seat.Name == "Ada" && !seat.IsBot && match.Slots[3].IsBot, "the guest did not get an open seat");
            match.OpenMenu();
            Check(match.State == MatchState.Lobby, "the main menu opened over an online game");
            yield return Online(() => ada.Config != null, 5f, "the match rules did not arrive");

            // A guest changes their own seat, and everyone sees it.
            var pick = seat.SelectedClass == ClassId.Witch ? ClassId.Templar : ClassId.Witch;
            int team = seat.TeamIndex;
            ada.PickClass(pick);
            ada.SwitchTeam();
            yield return Online(() => ada.Lobby[ada.Seat].classId == (int)pick && ada.Lobby[ada.Seat].team != team, 5f, "a guest could not change class and team");
            match.SetSlotClass(ada.Seat, ClassId.Ranger);
            Check(seat.SelectedClass == pick, "the host changed a guest's class");
            CompareLobby(match, ada.Lobby);

            var old = Guest("old", "Old", "another build");
            yield return Online(() => old.Ended != null, 10f, "a different build was not refused");
            Check(old.Ended == OnlineRoom.Explain("build"), "a different build was told: " + old.Ended);

            // Seven guests and the host fill the game. The sixth new one takes the bot's seat.
            for (int i = 2; i <= 7; i++)
            {
                var guest = Guest("guest" + i, "Guest " + i);
                yield return Online(() => guest.Joined, 10f, $"guest {i} could not join", () => guest.Ended);
            }
            Check(match.Slots.All(s => s.IsJoined && !s.IsBot), "eight players did not fill the game");
            var ninth = Guest("ninth", "Ninth");
            yield return Online(() => ninth.Ended != null, 10f, "a ninth player was not refused");
            Check(ninth.Ended == OnlineRoom.Explain("full"), "a ninth player was told: " + ninth.Ended);

            // Dropping out holds the seat, and the same player gets it back.
            int index = ada.Seat;
            ada.Dispose();
            yield return Online(() => !seat.Online.Connected, 15f, "the host did not notice a guest dropping out");
            ada = Guest("ada", "Ada");
            yield return Online(() => ada.Joined, 10f, "a guest could not rejoin", () => ada.Ended);
            Check(ada.Seat == index && seat.Online.Connected && seat.SelectedClass == pick, "a guest did not get their seat back");

            match.Remove(match.Slots[Guests[2].Seat]);
            yield return Online(() => Guests[2].Ended != null, 5f, "a removed guest was not told");
            Check(Guests[2].Ended == OnlineRoom.Kicked, "a removed guest was told: " + Guests[2].Ended);

            room.Leave();
            yield return Online(() => ada.Ended != null, 15f, "guests did not notice the host leaving");
            Check(ada.Ended == OnlineRoom.HostLeft, "after the host left, a guest was told: " + ada.Ended);
            Check(match.Slots.All(s => s.Online == null), "guests kept their seats after the game closed");
            Results.Add("Online host 8 players, ninth refused");
        }

        /// <summary>The game joins a scripted host, copies its lobby, and goes back to its own when the host quits.</summary>
        private static IEnumerator JoinOnline(MatchManager match)
        {
            var room = OnlineRoom.Instance;
            foreach (var slot in match.Slots) match.Remove(slot);
            room.Join("WRNG22");
            yield return Online(() => room.Status == OnlineStatus.Off && room.Notice != null, 5f, "a wrong code gave no message");
            Check(room.Notice == OnlineRoom.NoSuchGame, "a wrong code was told: " + room.Notice);

            int ownGoal = ConfigManager.Current.match.pointsToWin, hostGoal = ownGoal == 7 ? 3 : 7;
            var theirs = JsonUtility.FromJson<GameConfigData>(JsonUtility.ToJson(ConfigManager.Current));
            theirs.match.pointsToWin = hostGoal;
            theirs.arena.arenaPreset = 14;
            var seats = Enumerable.Range(0, OnlineRoom.Seats).Select(i => new OnlineSeatInfo {
                joined = i < 3, bot = i == 1 || i > 2, online = i == 2, connected = true, name = "Seat " + i, classId = 7 - i, team = i % 2
            }).ToArray();

            _host = new OnlineLink(LocalCodes.Route, true);
            room.Join(" play-22 ");
            string asked = null;
            int guest = 0;
            yield return Online(() => TryRead(ref guest, ref asked), 10f, "the game did not say hello");
            var hello = OnlineMessage.Parse(asked);
            Check(hello.type == "hello" && hello.build == OnlineRoom.Build && hello.id.Length > 0, "the game's hello was wrong: " + asked);
            _host.Send(guest, new OnlineMessage { type = "seat", value = 2 }.Json());
            _host.Send(guest, new OnlineMessage { type = "config", config = JsonUtility.ToJson(theirs) }.Json());
            _host.Send(guest, new OnlineMessage { type = "lobby", seats = seats }.Json());
            yield return Online(() => room.IsGuest, 5f, "the game did not join", () => room.Notice);
            CompareLobby(match, seats);
            Check(room.OwnSeat == 2 && ConfigManager.Current.match.pointsToWin == hostGoal, "the game did not take the host's rules");

            Check(ConfigManager.Current.arena.arenaPreset == 14, "the guest lost the host's Orrery selection");

            // Only the guest's own seat can change, and only by asking the host.
            match.SetSlotClass(1, ClassId.Ranger);
            match.SetSlotClass(2, ClassId.Ranger);
            yield return Online(() => TryRead(ref guest, ref asked), 5f, "the game did not ask for a class");
            Check(OnlineMessage.Parse(asked) is { type: "class", value: (int)ClassId.Ranger }, "the game asked for: " + asked);
            CompareLobby(match, seats);

            // The guest builds the arena that fits the host's seats, first for three fighters and then for five.
            for (int round = 1; round <= 2; round++)
            {
                int fighters = round == 1 ? 3 : 5;
                for (int i = 0; i < seats.Length; i++) seats[i].joined = i < fighters;
                _host.Send(guest, new OnlineMessage { type = "lobby", seats = seats }.Json());
                _host.Send(guest, new OnlineMessage { type = "match", match = new OnlineMatchInfo { state = (int)MatchState.Playing, roundNumber = round, countRound = round } }.Json());
                yield return Online(() => match.Fighters.Count == fighters, 5f, $"the game did not follow the host into a fight with {fighters}");
                CheckSize(fighters);
            }

            _host.Dispose();
            yield return Online(() => room.Status == OnlineStatus.Off, 15f, "the game did not notice the host leaving");
            Check(room.Notice == OnlineRoom.HostLeft, "after the host left, the game said: " + room.Notice);
            Check(match.Slots.All(s => !s.IsJoined) && ConfigManager.Current.match.pointsToWin == ownGoal, "the game did not get its own lobby back");
            match.OpenMenu();
            Check(match.State == MatchState.Title, "the main menu did not open after an online game");
            match.OpenLobby();
            Check(match.State == MatchState.Lobby, "the main menu did not open the lobby");
            Results.Add("Online guest joined and returned");
        }

        /// <summary>A guest steers their fighter, drops out so that a bot takes over, and comes back mid-match.</summary>
        private static IEnumerator DropOut(MatchManager match)
        {
            var room = OnlineRoom.Instance;
            foreach (var slot in match.Slots) match.Remove(slot);
            room.Create();
            var ada = Guest("ada", "Ada");
            yield return Online(() => ada.Joined, 10f, "could not join", () => WhyNot(ada));
            match.StartFromLobby();
            yield return Online(() => match.IsGameplayActive && ada.Match?.countRound == match.CountRound && ada.Frames.Count > 0, 10f, "the guest did not see the match start");

            var fighter = match.Fighters.Find(f => f.SlotIndex == ada.Seat);
            Vector3 start = fighter.transform.position;
            var inward = new Vector2(-start.x, -start.z).normalized;
            yield return Online(() =>
            {
                ada.Steer(new FighterInputFrame { Move = inward, Aim = inward }, match.CountRound, true);
                return Vector3.Distance(fighter.transform.position, start) > 1.5f;
            }, 10f, "a guest's controls did not move their fighter");
            int taps = 0;
            yield return Online(() =>
            {
                ada.Steer(new FighterInputFrame { LeapPressed = taps++ == 3 }, match.CountRound, true);
                return fighter.IsAirborne;
            }, 5f, "a guest's leap did not arrive");

            var late = Guest("late", "Late");
            yield return Online(() => late.Ended != null, 10f, "a new player was not refused mid-match");
            Check(late.Ended == OnlineRoom.Explain("started"), "a new player mid-match was told: " + late.Ended);

            ada.Dispose();
            yield return Online(() => !match.Slots[ada.Seat].Online.Connected, 15f, "the host did not notice a guest dropping out");
            var host = match.Fighters.Find(f => f.SlotIndex == 0);
            yield return Online(() => host.CurrentHealth < host.MaxHealth, 25f, "no bot took over for a guest who dropped out");
            Check(match.State == MatchState.Playing, "the fight stopped when a guest dropped out");

            int seat = ada.Seat;
            ada = Guest("ada", "Ada");
            yield return Online(() => ada.Joined && ada.Match != null && ada.Frames.Count > 0, 10f, "a guest could not come back mid-match", () => ada.Ended);
            Check(ada.Seat == seat && match.Slots[seat].Online.Connected && ada.Match.countRound == match.CountRound, "a guest did not come back to their own fighter");
            Results.Add("Online guest steered, dropped and returned");
        }

        /// <summary>How far each end got, for a guest who never made it in.</summary>
        private static string WhyNot(OnlineGuest guest) => guest.Ended ??
            $"the host was {OnlineRoom.Instance.Status} in {MatchManager.Instance.State} with {MatchManager.Instance.Slots.Count(s => s.Online != null)} guests, and the guest had seat {guest.Seat} and {(guest.Lobby == null ? "no lobby" : "a lobby")}";

        private static string Line => OnlineLink.TestLine == null ? "" : " on a bad connection";

        /// <summary>Every press has to reach the fighter exactly once, even when messages go missing.</summary>
        private static IEnumerator PressButtons(MatchManager match)
        {
            foreach (var slot in match.Slots) match.Remove(slot);
            OnlineRoom.Instance.Create();
            var ada = Guest("ada", "Ada");
            yield return Online(() => ada.Joined, 10f, "could not join", () => WhyNot(ada));
            match.StartFromLobby();
            yield return Online(() => match.IsGameplayActive && ada.Match?.countRound == match.CountRound && ada.Frames.Count > 0, 10f, "the guest did not see the match start");
            var fighter = match.Fighters.Find(f => f.SlotIndex == ada.Seat);
            var ears = new Listener { Source = (IInputSource)InputOf.GetValue(fighter) };
            Control(fighter, ears);

            const int presses = 10;
            int pressed = 0;
            float begin = Time.realtimeSinceStartup, nextSend = 0;
            var pressedAt = new List<float>();
            yield return Online(() =>
            {
                float now = Time.realtimeSinceStartup;
                bool press = pressed < presses && now > begin + .5f + pressed * .3f;
                if (press) { pressed++; pressedAt.Add(now); }
                bool send = now >= nextSend;
                if (send) nextSend = now + 1f / 30f;
                ada.Steer(new FighterInputFrame { AbilityPressed = press }, match.CountRound, send);
                return pressed == presses && now > pressedAt.Last() + 1f;
            }, 10f, "the presses took too long");
            Check(ears.Heard.Count == presses, $"{ears.Heard.Count} of {presses} button presses arrived");
            Results.Add($"{presses} of {presses} presses arrived{Line}, after {ears.Heard.Select((t, i) => t - pressedAt[i]).Average() * 1000:0} ms");
        }

        private class Listener : IInputSource
        {
            public IInputSource Source;
            public readonly List<float> Heard = new();

            public FighterInputFrame PollInput(FighterController self)
            {
                var frame = Source.PollInput(self);
                if (frame.AbilityPressed) Heard.Add(Time.realtimeSinceStartup);
                return frame;
            }
        }

        private static readonly List<(float at, string text, byte[] bytes)> Recording = new();
        private static readonly List<(int slot, int health, bool alive, Vector3 at)> Ending = new();
        private static int[] _endingScores;

        /// <summary>Eight fighters finish a match, and what a guest received matches the host's.</summary>
        internal static IEnumerator HostFight(MatchManager match)
        {
            var room = OnlineRoom.Instance;
            foreach (var slot in match.Slots)
            {
                match.Remove(slot);
                // One of each, because an emptied seat gets a random fighter. Some mixes don't knock anyone out in 8 seconds.
                slot.SelectedClass = ClassCatalog.GetByIndex(slot.SlotIndex).Id;
            }
            room.Create();
            var ada = Guest("ada", "Ada");
            Recording.Clear();
            _endingScores = null;
            ada.Recorder = (text, bytes) => Recording.Add((Time.realtimeSinceStartup, text, bytes));
            yield return Online(() => ada.Joined, 10f, "could not join", () => WhyNot(ada));
            for (int i = 2; i < 8; i++) match.ToggleSlotMode(i);
            match.StartNewMatch();
            int most = 0;
            yield return Online(() =>
            {
                most = Mathf.Max(most, CombatProjectile.AllActive.Count);
                return match.State == MatchState.MatchOver;
            }, 90f, "the online match never ended");
            yield return Online(() => ada.Match.state == (int)MatchState.MatchOver, 5f, "the guest did not hear about the end");
            // On a slow line, everyone has to stand still first.
            float end = Time.realtimeSinceStartup + (OnlineLink.TestLine == null ? 0f : 1f);
            yield return Online(() => ada.Frames.Count > 0 && ada.Frames.Last().Time > end, 5f, "the guest stopped receiving frames");

            var last = ada.Frames.Last();
            Check(last.Fighters.Count == 8, $"the guest saw {last.Fighters.Count} fighters");
            Ending.Clear();
            foreach (var f in match.Fighters)
            {
                var seen = last.Fighters.Find(x => x.Slot == f.SlotIndex);
                Check(seen.Health == f.CurrentHealth && seen.Has(FighterFlags.Alive) == f.IsAlive,
                    $"{f.DisplayName} had {f.CurrentHealth} health, but the guest saw {seen.Health}");
                Check(Vector3.Distance(seen.Position, f.transform.position) < .1f, $"{f.DisplayName} stood somewhere else for the guest");
                Ending.Add((f.SlotIndex, f.CurrentHealth, f.IsAlive, f.transform.position));
            }
            foreach (var slot in match.Slots)
            {
                var seen = ada.Match.scores.First(s => s.seat == slot.SlotIndex);
                Check(seen.kills == slot.MatchKills && seen.wins == slot.Score && seen.points == slot.Points && seen.rank == slot.Rank,
                    $"{slot.Name}'s score was different for the guest");
            }
            Check(ada.Match.standings.SequenceEqual(match.Standings.Select(s => s.SlotIndex)), "the guest saw another leaderboard");
            _endingScores = match.Slots.Select(s => s.Points).ToArray();
            int knockouts = match.Slots.Sum(s => s.MatchKills);
            Check(knockouts > 0 && most > 0, $"the test fight had {knockouts} knockouts and {most} shots at once");
            Results.Add($"Online fight matched{Line}, {Recording.Sum(r => r.text?.Length ?? r.bytes.Length) / 1024} KB in {end - Recording[0].at:0}s");
        }

        /// <summary>Plays that recording to this game as a guest. Its own fighters must end up where the host's did.</summary>
        internal static IEnumerator WatchFight(MatchManager match)
        {
            Check(Recording.Count > 0 && Ending.Count == 8 && _endingScores != null, "there was no recorded fight to watch");
            var room = OnlineRoom.Instance;
            foreach (var slot in match.Slots) match.Remove(slot);
            _host = new OnlineLink(LocalCodes.Route, true);
            room.Join(Code);
            string asked = null;
            int guest = 0;
            yield return Online(() => TryRead(ref guest, ref asked), 10f, "the game did not say hello");

            int next = 0, shots = 0, bursts = 0, rings = 0;
            float begin = Time.realtimeSinceStartup, first = Recording[0].at;
            yield return Online(() =>
            {
                for (; next < Recording.Count && Recording[next].at - first <= Time.realtimeSinceStartup - begin; next++)
                {
                    var (_, text, bytes) = Recording[next];
                    if (text != null) _host.Send(guest, text);
                    else if (bytes[0] == 1) _host.SendFast(guest, bytes);
                    else _host.Send(guest, bytes);
                }
                shots = Mathf.Max(shots, CombatProjectile.AllActive.Count);
                if (UnityEngine.Object.FindAnyObjectByType<TransientBurstEffect>() != null) bursts++;
                if (UnityEngine.Object.FindAnyObjectByType<TransientRingPulse>() != null) rings++;
                if (Time.frameCount % 10 == 0) CheckTheme();
                if (match.IsSuddenDeath) CheckSuddenDeath(match.CurrentSuddenDeathRadius);
                Check(next == 0 || room.Status != OnlineStatus.Off, "the game left the fight: " + room.Notice);
                return next == Recording.Count;
            }, 120f, "the recording did not finish");
            yield return Online(() => match.State == MatchState.MatchOver, 5f, "the game did not see the match end",
                () => $"it was {room.Status} in {match.State} of round {match.RoundNumber}, with {match.RoundTimerRemaining:0.0} s on the clock");
            yield return Online(() => Ending.All(e => match.Fighters.Any(f => f.SlotIndex == e.slot && f.CurrentHealth == e.health && f.IsAlive == e.alive)), 5f,
                "health looked different on the guest's screen", () => string.Join(", ", match.Fighters.Select(f => $"{f.SlotIndex}:{f.CurrentHealth}")));
            foreach (var e in Ending)
            {
                var f = match.Fighters.Find(x => x.SlotIndex == e.slot);
                Check(Vector3.Distance(f.transform.position, e.at) < .1f, $"{f.DisplayName} stood somewhere else on the guest's screen");
            }
            Check(match.Slots.Select(s => s.Points).SequenceEqual(_endingScores), "the scores were different on the guest's screen");
            Check(shots > 0, "the guest's screen never showed a shot");
            Check(bursts > 0 && rings > 0, "the guest's screen never showed sparks or rings");

            _host.Dispose();
            yield return Online(() => room.Status == OnlineStatus.Off, 15f, "the game did not notice the host leaving");
            Check(match.State == MatchState.Lobby && match.Fighters.Count == 0 && Time.timeScale > .3f, "the game did not come back from the fight");
            Results.Add("Online fight looked the same to a guest" + Line);
        }

        private static OnlineGuest Guest(string id, string name, string build = null)
        {
            var guest = new OnlineGuest(LocalCodes.Route, build ?? OnlineRoom.Build, id, name);
            Guests.Add(guest);
            return guest;
        }

        private static bool TryRead(ref int peer, ref string text)
        {
            _host.Update();
            if (_host.Inbox.Count == 0) return false;
            (peer, text) = _host.Inbox.Dequeue();
            return true;
        }

        private static void CompareLobby(MatchManager match, OnlineSeatInfo[] seats)
        {
            for (int i = 0; i < seats.Length; i++)
            {
                var slot = match.Slots[i];
                Check(slot.IsJoined == seats[i].joined && slot.IsBot == seats[i].bot && slot.Name == seats[i].name &&
                    (int)slot.SelectedClass == seats[i].classId && slot.TeamIndex == seats[i].team, $"seat {i + 1} looked different to the guest");
            }
        }

        private static IEnumerator Online(Func<bool> done, float seconds, string failure, Func<string> reason = null)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done();)
            {
                if (Time.realtimeSinceStartup > end) Check(false, reason == null ? failure : $"{failure}: {reason()}");
                // Queued messages only leave on an update.
                foreach (var guest in Guests) guest.Update();
                _host?.Update();
                yield return null;
            }
        }

        internal static void CloseOnline()
        {
            OnlineRoom.Instance.Leave();
            if (MatchManager.Instance.State != MatchState.Lobby) MatchManager.Instance.ReturnToLobby();
            foreach (var guest in Guests) guest.Dispose();
            Guests.Clear();
            _host?.Dispose();
            _host = null;
        }

        internal static void Seat(MatchManager match, params ClassId[] classes)
        {
            for (int i = 0; i < match.Slots.Count; i++)
                match.Slots[i] = new PlayerSlotSetup {
                    SlotIndex = i, Name = "Bot " + (i + 1), IsBot = true, IsJoined = i < classes.Length,
                    TeamIndex = i % 2, SelectedClass = classes[Mathf.Min(i, classes.Length - 1)]
                };
        }

        internal static void StartMatch(MatchManager match, params ClassId[] classes)
        {
            Seat(match, classes);
            match.StartNewMatch();
            Check(match.IsGameplayActive && match.Fighters.Count == classes.Length, "the match did not start");
        }

        private static readonly FieldInfo InputOf = typeof(FighterController).GetField("_input", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static void Control(FighterController fighter, IInputSource input)
        {
            Check(InputOf != null, "FighterController._input was renamed, so update Playtest.cs");
            InputOf.SetValue(fighter, input);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string failure)
        {
            for (float end = Time.time + seconds; !done();)
            {
                Check(Time.time < end, failure);
                if (_checkTheme && Time.frameCount % 5 == 0) CheckTheme();
                yield return null;
            }
        }

        private static void Check(bool ok, string failure)
        {
            _checks++;
            if (!ok) throw new InvalidOperationException(failure);
        }

        /// <summary>Presses the same buttons a player would, aimed at the target. With no target it stands still.</summary>
        private class ScriptedInput : IInputSource
        {
            public FighterController Target;
            public bool Walk, Attack, Ability;

            public FighterInputFrame PollInput(FighterController self)
            {
                FighterInputFrame frame = default;
                if (Target == null) return frame;
                Vector3 to = Target.transform.position - self.transform.position;
                frame.Aim = new Vector2(to.x, to.z).normalized;
                if (Walk && new Vector2(to.x, to.z).magnitude > 1.6f) frame.Move = frame.Aim;
                frame.HasCursorWorldPos = true;
                frame.CursorWorldPos = Target.transform.position;
                // Hold, then let go, so the Ranger's bow draws and fires.
                frame.ThrowPressed = frame.ThrowHeld = Attack && Mathf.Repeat(Time.time, .6f) < .4f;
                frame.AbilityPressed = Ability;
                return frame;
            }
        }
    }
}
#endif
