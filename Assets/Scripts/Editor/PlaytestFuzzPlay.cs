#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    // Fuzz targets that play: fights, arenas, menus, the tutorial, online games and phones.
    public static partial class Playtest
    {
        private const string ArenaGroup = "Each character in each arena", RelicGroup = "Each character with each relic", SliderGroup = "Each Tuning slider at both ends",
            StepGroup = "Each thing players can do, in each part of a match", ScreenGroup = "Screens", LessonGroup = "Each tutorial lesson, interrupted",
            HostGroup = "What a host can send a guest", GuestGroup = "What a guest can send a host", PhoneGroup = "What a phone can send";

        // What players can do in each part of a match. The names are methods of Step below.
        private static readonly (MatchState state, string[] steps)[] Steps =
        {
            (MatchState.Title, new[] { "open the lobby", "start the tutorial" }),
            (MatchState.Lobby, new[] { "start", "open the menu", "fill or empty a seat", "remove someone", "change class", "change team", "join with a gamepad", "join with a second keyboard", "change a rule", "use a preset", "open Tuning" }),
            (MatchState.Countdown, new[] { "pause", "leave", "change a rule", "rebuild the arena", "open Tuning" }),
            (MatchState.Playing, new[] { "pause", "leave", "change a rule", "rebuild the arena", "open Tuning", "use a preset", "knock someone out", "knock everyone out" }),
            (MatchState.RoundOver, new[] { "pause", "leave", "change a rule", "rebuild the arena", "open Tuning" }),
            (MatchState.Standings, new[] { "pause", "leave", "change a rule", "rebuild the arena", "open Tuning" }),
            (MatchState.MatchOver, new[] { "start", "leave", "change a rule", "rebuild the arena", "open Tuning" })
        };

        private static readonly string[] Screens =
        {
            "Title", "Main menu", "Lobby", "Lobby details", "Lobby rules", "Arena picker", "Phone room", "Play online", "Online notice", "Update", "Credits", "Privacy", "Licences",
            "Settings Sound", "Settings Screen", "Settings Controls", "Settings Accessibility", "Settings Tuning", "Remapping a button", "Report a bug",
            "Fight", "Pause", "Scores", "Results", "Tutorial", "Tutorial paused"
        };

        private static readonly string[] HostSays = { "seat", "config", "lobby", "match", "frame", "effects", "text noise", "byte noise" };
        private static readonly string[] GuestSays = { "hello", "class", "team", "controls", "text noise", "byte noise", "leaves" };
        private static readonly string[] PhoneSays = { "join", "input", "ping", "set_class", "cycle_class", "toggle_team", "toggle_ready", "toggle_qr", "request_start", "set_name", "pause", "resume", "noise", "leaves" };

        private static IEnumerable<FuzzTarget> PlayTargets(int computer)
        {
            Expect(ArenaGroup, from c in ClassCatalog.All from a in Enumerable.Range(1, ArenaThemeBlueprints.Count) select $"{c.Id} in {ArenaBuilder.GetThemeName(a)}");
            Expect(RelicGroup, from c in ClassCatalog.All from r in Relics.All select $"{c.Id} with {r}");
            Expect(SliderGroup, from s in ConfigManager.BuildSliderDescriptors() from end in new[] { "lowest", "highest" } select $"{s.Category}: {s.Label}, {end}");
            Expect(StepGroup, from s in Steps from step in s.steps select $"{s.state}: {step}");
            Expect(ScreenGroup, Screens);
            Expect(LessonGroup, from lesson in Enum.GetNames(typeof(Lesson)) from how in new[] { "paused", "left", "started again" } select $"{lesson}, {how}");
            Expect(HostGroup, HostSays);
            Expect(GuestGroup, GuestSays);
            Expect(PhoneGroup, PhoneSays);

            yield return new FuzzTarget { Id = "arenas", Name = "Arenas of every size", Cases = 84, MostSeconds = 45, Run = FuzzArena };
            yield return new FuzzTarget { Id = "fights", Name = "Fights with the usual rules", Cases = 26, MostSeconds = 110, Run = (m, f, i) => FuzzFight(m, f, i, computer) };
            yield return new FuzzTarget { Id = "tuned-fights", Name = "Fights with any Tuning", Cases = 24, MostSeconds = 50, Run = FuzzTunedFight };
            yield return new FuzzTarget { Id = "broken-rules", Name = "Fights with a damaged rules file", Cases = 16, MostSeconds = 50, Run = FuzzBrokenRules };
            yield return new FuzzTarget { Id = "match-steps", Name = "Pausing, leaving and changing rules at any time", Cases = 10, MostSeconds = 60, Run = FuzzMatchSteps };
            yield return new FuzzTarget { Id = "menus", Name = "Menus, keys and gamepads", Cases = 13, MostSeconds = 110, Run = (m, f, i) => FuzzMenus(m, f, i, computer) };
            yield return new FuzzTarget { Id = "tutorial", Name = "Tutorial", Cases = 21, MostSeconds = 30, Run = FuzzTutorial };
            yield return new FuzzTarget { Id = "online-guest", Name = "Playing with a broken host", Cases = 16, MostSeconds = 45, Run = FuzzGuest };
            yield return new FuzzTarget { Id = "online-host", Name = "Hosting broken guests", Cases = 10, MostSeconds = 40, Run = FuzzHost };
            yield return new FuzzTarget { Id = "phones", Name = "Phones as controllers", Cases = 16, MostSeconds = 30, Run = FuzzPhones };
            yield return new FuzzTarget { Id = "phone-server", Name = "Phone web server", Cases = 6, MostSeconds = 30, Run = FuzzPhoneServer };
        }

        // ---- Private parts of the game ----

        private static FieldInfo FieldOf(object target, string name)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Check(field != null, $"{target.GetType().Name}.{name} was renamed, so update the fuzz test");
            return field;
        }

        private static T Peek<T>(object target, string name) => (T)FieldOf(target, name).GetValue(target);
        private static void Poke(object target, string name, object value) => FieldOf(target, name).SetValue(target, value);

        private static PartyHudUI Hud => UnityEngine.Object.FindAnyObjectByType<PartyHudUI>();
        private static SettingsMenu Drawer => UnityEngine.Object.FindAnyObjectByType<SettingsMenu>();

        private static void CloseMenus()
        {
            if (Drawer.IsOpen) Drawer.SetOpen(false);
            MatchManager.Instance.SetTuningMenuOpen(false);
            var hud = Hud;
            foreach (string open in new[] { "_legalOpen", "_pickingArena", "_onlineOpen", "_leaving", "_menuOpen", "_wantsOnline", "_wantsTutorial", "_updateLater" }) Poke(hud, open, false);
            Poke(hud, "_noticeThen", null);
            Poke(hud, "_lobbySheet", PartyHudUI.LobbySheet.None);
            Poke(hud, "_titleFade", -1f);
        }

        private static void UnplugAll() => FuzzHands.Unplug();

        // ---- Rules that hold in every fight ----

        private static void CheckShare(float value, string name) => Check(value >= 0 && value <= 1, $"{name} is {value}, not 0 to 1");

        private static void CheckFight(MatchManager match, HashSet<FighterController> fallen)
        {
            float w = ArenaBuilder.Width * .5f + 1.5f, d = ArenaBuilder.Depth * .5f + 1.5f;
            foreach (var f in match.Fighters)
            {
                Vector3 at = f.transform.position;
                string who = $"the {f.ClassDef.Id}";
                Check(IsFinite(at) && IsFinite(f.transform.forward), $"a fighter is nowhere ({who})");
                Check(f.CurrentHealth >= 0 && f.CurrentHealth <= f.MaxHealth, $"a fighter's health is impossible ({who} has {f.CurrentHealth} of {f.MaxHealth})");
                Check(f.IsAlive == f.CurrentHealth > 0, $"a fighter is {(f.IsAlive ? "standing" : "down")} with {f.CurrentHealth} health ({who})");
                if (!f.IsAlive)
                {
                    // Nobody can see it, but everyone would walk into it.
                    Check(!f.GetComponent<CharacterController>().enabled, $"a fallen fighter is still in the way ({who})");
                    fallen.Add(f);
                    continue;
                }
                Check(!fallen.Contains(f), $"a fighter came back to life ({who})");
                Check(Mathf.Abs(at.x) < w && Mathf.Abs(at.z) < d, $"a fighter got out of the arena ({who} in {ArenaBuilder.Instance.CurrentArenaName}, to {at.x:0.0} and {at.z:0.0})");
                Check(at.y > -.5f && at.y < 9, $"a fighter is too high or too low ({who} at {at.y} m)");
                CheckShare(f.PrimaryCooldownNormalized, "the attack's wait");
                CheckShare(f.AbilityCooldownNormalized, "the ability's wait");
                CheckShare(f.DashCooldownNormalized, "the leap's wait");
                CheckShare(f.ChargeNormalized, "the bow's draw");
                if (f.ActiveRelic != RelicKind.None) Seen(RelicGroup, $"{f.ClassDef.Id} with {f.ActiveRelic}");
            }
            Check(CombatProjectile.AllActive.Count < 400, $"{CombatProjectile.AllActive.Count} shots are in the air");
            foreach (var shot in CombatProjectile.AllActive) Check(shot != null && IsFinite(shot.transform.position) && shot.transform.position.magnitude < 150, $"a {shot?.Kind} is at {shot?.transform.position}");
            foreach (var relic in RelicShrine.Active)
            {
                Check(relic != null && IsFinite(relic.transform.position), "a relic is nowhere");
                Check(!ArenaBuilder.Instance.IsInMoat(relic.transform.position), $"a relic lies in the water ({ArenaBuilder.Instance.CurrentArenaName})");
            }
        }

        /// <summary>No two relics of a match appear on one spot.</summary>
        private static void CheckRelicSpots(MatchManager match)
        {
            var spots = Peek<List<Vector3>>(match, "_relicSpots");
            for (int i = 0; i < spots.Count; i++)
                for (int j = 0; j < i; j++)
                    Check(new Vector2(spots[i].x - spots[j].x, spots[i].z - spots[j].z).magnitude > 1.19f, $"two relics shared a spot ({ArenaBuilder.Instance.CurrentArenaName})");
        }

        private static void CheckSeats(MatchManager match)
        {
            Check(match.Slots.Count == 8 && Enumerable.Range(0, 8).All(i => match.Slots[i].SlotIndex == i), "the seats are mixed up");
            Check(IsFinite(Time.timeScale) && Time.timeScale >= 0 && Time.timeScale <= 1.5f, $"time runs at {Time.timeScale}");
            CheckShare(match.RoundFade, "the fade between rounds");
            foreach (var hero in ClassCatalog.All)
            {
                CheckShare(FighterLevels.Attack(hero), $"the {hero.Id}'s attack bar");
                CheckShare(FighterLevels.Speed(hero), $"the {hero.Id}'s speed bar");
                CheckShare(FighterLevels.Recharge(hero), $"the {hero.Id}'s ability bar");
            }
            Check(match.RoundFade == 0 || match.State is MatchState.RoundOver or MatchState.Standings or MatchState.MatchOver, $"the screen is dark in the {match.State}");
        }

        /// <summary>What holds at any time, also outside a fight.</summary>
        private static void CheckMatch(MatchManager match)
        {
            CheckSeats(match);
            if (match.State == MatchState.Title || match.State == MatchState.Lobby)
            {
                Check(match.Fighters.Count == 0, $"{match.Fighters.Count} fighters are left in the {match.State}");
                Check(!match.IsPaused, $"the {match.State} is paused");
                return;
            }
            Check(match.Fighters.Count == match.Slots.Count(s => s.IsJoined), $"{match.Fighters.Count} fighters for {match.Slots.Count(s => s.IsJoined)} seats");
            for (int i = 1; i < match.Standings.Count && match.State is MatchState.Standings or MatchState.MatchOver; i++)
                Check(match.Standings[i - 1].Points >= match.Standings[i].Points && match.Standings[i - 1].Rank <= match.Standings[i].Rank, "the scores are in the wrong order");
        }

        /// <summary>Lets everyone fight at random until the match is over, or the time is.</summary>
        private static IEnumerator Brawl(MatchManager match, FuzzInput fuzz, float seconds)
        {
            var fallen = new HashSet<FighterController>();
            FighterController first = null;
            FuzzFighter.Frames = 0;
            var hud = Hud;
            var callouts = UnityEngine.Object.FindAnyObjectByType<FloatingTextOverlay>();
            // The fight runs on fixed steps, much faster than a clock. The waits between rounds run on the clock.
            int left = Mathf.RoundToInt(seconds * 30);
            float end = Time.realtimeSinceStartup + seconds;
            for (int frame = 0; left > 0 && Time.realtimeSinceStartup < end && match.State != MatchState.MatchOver; frame++)
            {
                if (match.IsGameplayActive) left--;
                // Each round has new fighters. Most play at random, and the rest are the game's own bots.
                if (match.Fighters.Count > 0 && match.Fighters[0] != first)
                {
                    first = match.Fighters[0];
                    foreach (var f in match.Fighters)
                        if (fuzz.Chance(.75f)) Control(f, new FuzzFighter(fuzz.Int(int.MaxValue)));
                }
                if (match.State == MatchState.Playing && fuzz.Chance(.02f))
                {
                    var f = fuzz.Pick(match.Fighters);
                    if (f.IsAlive) f.TakeRelic(fuzz.Pick(Relics.All));
                }
                if (fuzz.Chance(.002f)) FuzzHands.Replug(fuzz);
                if (fuzz.Chance(.004f)) match.Pause(!match.IsPaused);
                else if (match.IsPaused && fuzz.Chance(.2f)) match.Pause(false);
                if (match.State is MatchState.Playing or MatchState.RoundOver) CheckFight(match, fallen);
                if (frame % 10 == 0) CheckMatch(match);
                if (frame % 45 == 0)
                {
                    CheckRelicSpots(match);
                    FuzzHands.Show(hud);
                    FuzzHands.Show(callouts);
                }
                yield return null;
            }
            Tried(FuzzFighter.Frames);
            match.Pause(false);
        }

        private static void QuickRules(FuzzInput fuzz)
        {
            var rules = ConfigManager.Current.match;
            rules.entranceSeconds = rules.battleTitleSeconds = rules.roundStartCountdown = 0;
            rules.hitStopDuration = fuzz.Chance(.3f) ? .065f : 0;
            rules.roundEndDelay = fuzz.Chance(.3f) ? 1.6f : .4f; // Long enough for the camera to reach the winner, or not
            rules.roundTimeSeconds = 18;
            rules.suddenDeathShrinkSpeed = 4;
            rules.pointsToWin = fuzz.Chance(.3f) ? 2 : 1; // Two take a few seconds longer, for the scores in between.
            rules.teamMode = fuzz.Chance(.4f);
            rules.friendlyFire = fuzz.Chance(.5f);
            rules.enableRelicShrines = fuzz.Chance(.8f);
            var mine = PersonalSettings.Current;
            mine.language = fuzz.Pick(Words.Languages).Code;
            mine.reducedFlashing = fuzz.Chance(.3f);
            mine.teamMarks = fuzz.Chance(.3f);
            mine.textScale = fuzz.Float(1, PersonalSettings.MaxTextScale);
        }

        private static ClassId[] AnyParty(FuzzInput fuzz) => Enumerable.Range(0, fuzz.Int(2, 8)).Select(_ => fuzz.Pick(ClassCatalog.All).Id).ToArray();

        private static IEnumerator FuzzFight(MatchManager match, FuzzInput fuzz, int i, int computer)
        {
            QuickRules(fuzz);
            int arenas = ArenaThemeBlueprints.Count, arena = i % arenas + 1;
            ConfigManager.Current.arena.arenaPreset = arena;
            // The first matches go through the arenas in order, and the three computers share out the characters, so each fights in each arena.
            var party = i < arenas
                ? Enumerable.Range(0, fuzz.Int(3, 8)).Select(k => ClassCatalog.GetByIndex(i + (computer - 1) * 3 + k).Id).ToArray()
                : AnyParty(fuzz);
            if (fuzz.Chance(.5f)) FuzzHands.PlugIn();
            StartMatch(match, party);
            // Some hold a gamepad, which shakes at knockouts, also when someone just pulled its plug.
            for (int pad = 0; pad < 2; pad++) match.Slots[pad].Pad = fuzz.Int(-1, 3);
            foreach (var id in party) Seen(ArenaGroup, $"{id} in {ArenaBuilder.GetThemeName(arena)}");
            yield return Brawl(match, fuzz, 45);
        }

        private static IEnumerator FuzzTunedFight(MatchManager match, FuzzInput fuzz, int i)
        {
            QuickRules(fuzz);
            float share = fuzz.Float(.1f, 1);
            foreach (var slider in ConfigManager.BuildSliderDescriptors())
            {
                if (!fuzz.Chance(share)) continue;
                int end = fuzz.Int(3);
                float value = end == 0 ? slider.Min : end == 1 ? slider.Max : fuzz.Float(slider.Min, slider.Max);
                slider.Setter(ConfigManager.Current, slider.WholeNumbers ? Mathf.Round(value) : value);
                if (end < 2) Seen(SliderGroup, $"{slider.Category}: {slider.Label}, {(end == 0 ? "lowest" : "highest")}");
            }
            // Long rounds would only take time.
            ConfigManager.Current.match.pointsToWin = 1;
            ConfigManager.NotifyLiveEdit();
            StartMatch(match, AnyParty(fuzz));
            yield return Brawl(match, fuzz, 25);
        }

        private static IEnumerator FuzzBrokenRules(MatchManager match, FuzzInput fuzz, int i)
        {
            // As an online host's rules, so this player's own stay safe.
            ConfigManager.Borrow(fuzz.MutateJson(JsonUtility.ToJson(GameConfigData.CreateDefault()), 25));
            CheckNumbers(ConfigManager.Current, "");
            // A wait of any length is right if the file says so, but nobody has time for it here.
            var waits = ConfigManager.Current.match;
            waits.entranceSeconds = waits.roundStartCountdown = waits.battleTitleSeconds = 0;
            Seat(match, AnyParty(fuzz));
            match.StartNewMatch();
            Check(match.State == MatchState.Countdown || match.State == MatchState.Playing, $"the match did not start, it is {match.State}");
            yield return Brawl(match, fuzz, 7);
        }

        // ---- Arenas ----

        private static IEnumerator FuzzArena(MatchManager match, FuzzInput fuzz, int i)
        {
            Tried();
            int id = i % ArenaThemeBlueprints.Count + 1;
            var cfg = ConfigManager.Current.arena;
            cfg.arenaPreset = id;
            // As far as the Tuning sliders go.
            (cfg.arenaWidth, cfg.arenaDepth) = (Mathf.Round(fuzz.Float(16, 48)), Mathf.Round(fuzz.Float(12, 32)));
            (cfg.smallArenaWidth, cfg.smallArenaDepth) = (Mathf.Round(fuzz.Float(16, 48)), Mathf.Round(fuzz.Float(12, 32)));
            (cfg.pillarCount, cfg.wallCount, cfg.destructibleCrateCount, cfg.trapCount) = (fuzz.Int(0, 3), fuzz.Int(0, 4), fuzz.Int(0, 14), fuzz.Int(0, 3));
            cfg.fighterScale = fuzz.Float(.5f, 1.25f);
            ConfigManager.NotifyLiveEdit();
            Seat(match, AnyParty(fuzz));
            var arena = ArenaBuilder.Instance;
            arena.BuildArena(fuzz.Int(1, 99));
            yield return null;

            float w = ArenaBuilder.Width, d = ArenaBuilder.Depth;
            string place = $"({arena.CurrentArenaName} at {w} by {d} m)";
            Check(w >= 16 && w <= 48 && d >= 12 && d <= 32, $"an arena has the wrong size {place}");
            Physics.SyncTransforms();
            for (int s = 0; s < 8; s++)
            {
                var spawn = arena.GetSpawnPoint(s);
                Check(IsFinite(spawn) && Mathf.Abs(spawn.x) < w * .5f && Mathf.Abs(spawn.z) < d * .5f, $"a spawn is outside {place}");
                Check(!arena.OverGap(spawn), $"a spawn is over the edge {place}");
                Check(!Physics.CheckSphere(spawn + Vector3.up * .8f, .3f, 1 << 0, QueryTriggerInteraction.Ignore), $"a spawn is inside something {place}");
            }
            for (int k = 0; k < 40; k++)
            {
                Vector3 from = new(fuzz.Float(-w, w), fuzz.Float(0, 3), fuzz.Float(-d, d)), to = new(fuzz.Float(-w, w), fuzz.Float(0, 3), fuzz.Float(-d, d));
                float ground = arena.SampleGroundElevation(from.x, from.z, from.y);
                Check(ground >= 0 && ground < 5, $"the ground is at {ground} m {place}");
                Check(IsFinite(arena.ResolveElevatedWallCollision(from, .5f, from.y)), $"a wall pushes to nowhere {place}");
                arena.SweepElevatedWalls(from, to, .3f, from.y, out var hit);
                Check(IsFinite(hit), $"a shot hits nowhere {place}");
                var next = arena.Routes.Next(from, to);
                Check(IsFinite(next) && Mathf.Abs(next.x) < w && Mathf.Abs(next.z) < d, $"a bot's way leads outside {place}");
                var spot = arena.GetRandomSafeInteriorPoint();
                Check(IsFinite(spot) && !arena.OverGap(spot), $"a relic would fall over the edge {place}");
                Check(!arena.IsInMoat(spot), $"a relic would stand in the water {place}");
                Check(IsFinite(ArenaBuilder.ClampToSafeArenaPoint(from)), $"the closest safe place is nowhere {place}");
                var bank = ArenaBuilder.ClampToDryPoint(from);
                Check(IsFinite(bank) && !arena.IsInMoat(bank), $"a dropped relic would lie in the water {place}");
            }

            // Guests hear of broken walls and towers as one number. Random bits, and then everything is broken.
            BreakableWall.Follow((uint)fuzz.WildInt());
            BreakableWall.Follow(0);
            Check(BreakableWall.Capture() == 0 && arena.GetComponentsInChildren<BreakableWall>().Length == 0, $"a broken wall or tower still stands {place}");
        }

        // ---- A match, and everything players can do to it ----

        private static void Step(MatchManager match, FuzzInput fuzz, string step)
        {
            switch (step)
            {
                case "open the lobby": match.OpenLobby(); break;
                case "start the tutorial": match.StartTutorial(fuzz.Chance(.5f)); break;
                case "start": match.StartFromLobby(); break;
                case "open the menu": match.OpenMenu(); break;
                case "fill or empty a seat": match.ToggleSlotMode(fuzz.Int(8)); break;
                case "remove someone": match.Remove(fuzz.Pick(match.Slots)); break;
                case "change class": match.CycleSlotClass(fuzz.Int(-1, 8), fuzz.WildInt() % 1000); break;
                case "change team": match.ToggleSlotTeam(fuzz.Int(-1, 8)); break;
                case "join with a gamepad": match.JoinPad(fuzz.Int(4)); break;
                case "join with a second keyboard":
                    bool room = match.CanJoinSecondKeyboard;
                    match.JoinSecondKeyboard();
                    Check(!room || (match.Slots[1].IsJoined && !match.Slots[1].IsBot), "the second keyboard got no seat");
                    break;
                case "pause": match.Pause(!match.IsPaused); break;
                case "leave": match.ReturnToLobby(); break;
                case "rebuild the arena": ArenaBuilder.Instance.BuildArena(Mathf.Max(1, match.RoundNumber)); break;
                case "open Tuning": Drawer.SetOpen(!Drawer.IsOpen, SettingsMenu.Page.Tuning); break;
                case "use a preset": ConfigManager.ApplyPreset(fuzz.Pick(new[] { "Default", "HyperChaos", "TacticalDuel" })); break;
                case "change a rule":
                    var slider = fuzz.Pick(ConfigManager.BuildSliderDescriptors());
                    float value = fuzz.Float(slider.Min, slider.Max);
                    slider.Setter(ConfigManager.Current, slider.WholeNumbers ? Mathf.Round(value) : value);
                    ConfigManager.NotifyLiveEdit();
                    break;
                case "knock someone out":
                    fuzz.Pick(match.Fighters).ReceiveLethalHit(fuzz.Pick(match.Fighters), new Vector3(fuzz.Direction().x, 0, fuzz.Direction().y), "test");
                    break;
                case "knock everyone out":
                    foreach (var f in match.Fighters.ToArray()) f.ReceiveLethalHit(null, Vector3.left, "test");
                    break;
                default: throw new InvalidOperationException($"the fuzz test can't '{step}'");
            }
        }

        private static IEnumerator FuzzMatchSteps(MatchManager match, FuzzInput fuzz, int i)
        {
            var rules = ConfigManager.Current.match;
            // Presets bring their own waits, so set these again now and then.
            void Hurry()
            {
                rules = ConfigManager.Current.match;
                rules.entranceSeconds = fuzz.Chance(.15f) ? 4 : 0;
                rules.roundStartCountdown = fuzz.Chance(.3f) ? .6f : 0;
                rules.roundEndDelay = .3f;
                rules.pointsToWin = fuzz.Int(1, 2);
            }
            for (int step = 0; step < 90; step++)
            {
                if (match.Tutorial == null) Hurry();
                // Mostly stay in a match, or it would be over after a few steps.
                var choices = Steps.First(s => s.state == match.State).steps;
                string what = fuzz.Pick(choices);
                if ((what == "leave" || what == "open the menu") && fuzz.Chance(.7f)) what = match.State == MatchState.Lobby ? "start" : "open Tuning";
                if (match.State == MatchState.MatchOver && what is "start" or "leave" && fuzz.Chance(.6f)) what = fuzz.Pick(new[] { "change a rule", "rebuild the arena", "open Tuning" });
                // The tutorial has its own rules, and nobody can change them there.
                if (match.Tutorial != null && (what is "use a preset" or "change a rule" or "knock everyone out")) what = "pause";
                var state = match.State;
                Step(match, fuzz, what);
                if (match.Tutorial == null || state == MatchState.Title) Seen(StepGroup, $"{state}: {what}");
                Tried();
                CheckMatch(match);
                // Let it go on, and don't stand in a pause for long.
                if (fuzz.Chance(.6f)) match.Pause(false);
                if (fuzz.Chance(.6f) && Drawer.IsOpen) Drawer.SetOpen(false);
                for (int wait = fuzz.Chance(.2f) ? fuzz.Int(100) : fuzz.Int(12); wait > 0; wait--) yield return null;
                CheckMatch(match);
            }

            // Whatever happened, the game has to be playable afterwards.
            if (Drawer.IsOpen) Drawer.SetOpen(false);
            match.Pause(false);
            match.ReturnToLobby();
            Check(match.State == MatchState.Lobby && !match.IsFrozen, $"the lobby did not come back, the game is in {match.State}");
            Hurry();
            rules.teamMode = false;
            rules.entranceSeconds = 0;
            match.StartFromLobby();
            yield return Online(() => match.IsGameplayActive, 15f, "no match could be started any more");
            yield return null;
            CheckMatch(match);
        }

        // ---- Menus ----

        private static string ScreenNow(MatchManager match)
        {
            var hud = Hud;
            var drawer = Drawer;
            if (drawer.IsOpen) return drawer.IsListening ? "Remapping a button" : drawer.IsBugReportOpen ? "Report a bug" : "Settings " + drawer.Current;
            if (Peek<bool>(hud, "_legalOpen")) return Peek<PartyHudUI.LegalPage>(hud, "_legalPage").ToString();
            if (Peek<Action>(hud, "_noticeThen") != null) return "Online notice";
            if (hud.UpdateShows) return "Update";
            switch (match.State)
            {
                case MatchState.Title: return Peek<bool>(hud, "_menuOpen") ? "Main menu" : "Title";
                case MatchState.Lobby:
                    if (Peek<bool>(hud, "_onlineOpen")) return "Play online";
                    if (Peek<bool>(hud, "_pickingArena")) return "Arena picker";
                    if (PhoneRoom.Instance.Visible) return "Phone room";
                    var sheet = Peek<PartyHudUI.LobbySheet>(hud, "_lobbySheet");
                    return sheet == PartyHudUI.LobbySheet.None ? "Lobby" : "Lobby " + sheet.ToString().ToLowerInvariant();
                case MatchState.Standings: return "Scores";
                case MatchState.MatchOver: return "Results";
                default:
                    if (match.Tutorial != null) return match.IsPaused ? "Tutorial paused" : "Tutorial";
                    return match.IsPaused ? "Pause" : "Fight";
            }
        }

        // These open a web browser.
        private static readonly Rect[] BrowserButtons = { new(358, 579, 147, 28), new(804, 478, 271, 28) };

        /// <summary>Goes to the screen where this case starts, so that each screen gets its turn.</summary>
        private static void OpenScreen(MatchManager match, FuzzInput fuzz, string screen)
        {
            var hud = Hud;
            switch (screen)
            {
                case "Title": match.OpenMenu(); break;
                case "Main menu": match.OpenMenu(); Poke(hud, "_menuOpen", true); break;
                case "Lobby details": Poke(hud, "_lobbySheet", PartyHudUI.LobbySheet.Details); break;
                case "Lobby rules": Poke(hud, "_lobbySheet", PartyHudUI.LobbySheet.Rules); break;
                case "Arena picker": hud.PickingArena = true; break;
                case "Phone room": PhoneRoom.Instance.Open(); break;
                case "Play online": Poke(hud, "_onlineOpen", true); break;
                case "Online notice": PersonalSettings.Current.privacySeen = 0; hud.AfterNotice(() => { }); break;
                case "Update":
                    Poke(hud, "_onlineOpen", fuzz.Chance(.5f));
                    if (!Peek<bool>(hud, "_onlineOpen")) match.OpenMenu();
                    GameUpdater.Source = new LocalUpdates();
                    _ = GameUpdater.Instance.Check();
                    break;
                case "Credits": hud.OpenLegal(PartyHudUI.LegalPage.Credits); break;
                case "Privacy": hud.OpenLegal(PartyHudUI.LegalPage.Privacy); break;
                case "Licences": hud.OpenLegal(PartyHudUI.LegalPage.Licences); break;
                case "Remapping a button":
                    Drawer.SetOpen(true, SettingsMenu.Page.Controls);
                    Poke(Drawer, "_listenDevice", (BindDevice)fuzz.Int(3));
                    Poke(Drawer, "_listenAction", BindAction.Attack);
                    Poke(Drawer, "_listening", true);
                    break;
                case "Report a bug": Drawer.SetOpen(true); Drawer.OpenBugReport(); break;
                case "Tutorial": case "Tutorial paused": match.OpenMenu(); match.StartTutorial(); match.Pause(screen != "Tutorial"); break;
                case "Fight": case "Pause": case "Scores": case "Results":
                    ConfigManager.Current.match.pointsToWin = screen == "Results" ? 1 : 3;
                    StartMatch(match, AnyParty(fuzz));
                    if (screen is "Scores" or "Results") foreach (var f in match.Fighters.Skip(1)) f.ReceiveLethalHit(match.Fighters[0], Vector3.left, "test");
                    match.Pause(screen == "Pause");
                    break;
                default:
                    if (screen.StartsWith("Settings ")) Drawer.SetOpen(true, (SettingsMenu.Page)Enum.Parse(typeof(SettingsMenu.Page), screen.Substring(9)));
                    break;
            }
        }

        private static IEnumerator FuzzMenus(MatchManager match, FuzzInput fuzz, int i, int computer)
        {
            QuickRules(fuzz);
            ConfigManager.Current.match.teamMode = false;
            FuzzHands.PlugIn();
            for (int seat = fuzz.Int(5); seat > 0; seat--) match.ToggleSlotMode(fuzz.Int(8));
            // The three computers share out the screens, so each is a start at least once.
            OpenScreen(match, fuzz, Screens[(i + (computer - 1) * 9) % Screens.Length]);
            yield return null;
            var callouts = UnityEngine.Object.FindAnyObjectByType<FloatingTextOverlay>();
            for (int step = 0; step < 90; step++)
            {
                string screen = ScreenNow(match);
                Seen(ScreenGroup, screen);
                Tried();
                MonoBehaviour menu = Drawer.IsOpen ? Drawer : Hud;
                FuzzHands.Show(menu);
                int what = fuzz.Int(100);
                if (what < 50)
                {
                    FuzzHands.Mash(fuzz);
                    for (int wait = fuzz.Int(1, 3); wait > 0; wait--) yield return null;
                    FuzzHands.LetGo();
                }
                else if (what < 90)
                {
                    var at = new Vector2(fuzz.Float(0, 1280), fuzz.Float(0, 720));
                    if (!BrowserButtons.Any(r => r.Contains(at))) FuzzHands.ClickAt(menu, at.x, at.y);
                }
                else if (what < 94)
                {
                    Poke(Hud, "_onlineName", fuzz.Garbage(30));
                    Poke(Hud, "_onlineCode", fuzz.Chance(.3f) ? Code : fuzz.Garbage(12));
                }
                else if (what < 97) FuzzHands.Replug(fuzz);
                else if (GameUpdater.Source is LocalUpdates updates && GameUpdater.Instance.Stage == UpdateStage.Downloading && fuzz.Chance(.7f))
                {
                    updates.Say?.Invoke(fuzz.Float(0, 1));
                    updates.Finish(new IOException("test")); // Never a success, because that closes the game.
                }
                else for (int wait = fuzz.Int(40); wait > 0; wait--) yield return null;
                yield return null;
                FuzzHands.Show(callouts);
                CheckMatch(match);
                CheckControls(PersonalSettings.Current.controls);
                // Only Not now leads from an update to a local game, and nothing leads online.
                Check(!GameUpdater.Instance.IsOutdated || OnlineRoom.Instance.Status is OnlineStatus.Off or OnlineStatus.Creating or OnlineStatus.Joining, "an old version got online");
                Check(!Hud.UpdateShows || match.State is MatchState.Title or MatchState.Lobby, "an update covers a match");
            }
        }

        // ---- Tutorial ----

        private static IEnumerator FuzzTutorial(MatchManager match, FuzzInput fuzz, int i)
        {
            FuzzHands.PlugIn();
            for (int seat = fuzz.Int(6); seat > 0; seat--) match.ToggleSlotMode(fuzz.Int(8));
            var seats = match.Slots.Select(s => (s.IsJoined, s.IsBot, s.Name, s.TeamIndex, s.SelectedClass, s.Pad)).ToArray();
            string rules = JsonUtility.ToJson(ConfigManager.Current);
            match.OpenMenu();
            match.StartTutorial(fuzz.Chance(.5f));
            Check(match.Tutorial != null, "the tutorial did not start");
            var lesson = (Lesson)(i % Tutorial.Lessons);
            string how = (i / Tutorial.Lessons % 3) switch { 0 => "paused", 1 => "left", _ => "started again" };

            // The last two lessons come after the relic. Starting there saves walking through the others every time.
            if (lesson > Lesson.TakeRelic) match.TeachFrom(Lesson.TakeRelic);
            bool interrupted = false;
            for (int step = 0; step < 420 && match.Tutorial != null; step++)
            {
                var tutorial = match.Tutorial;
                if (step % 4 == 0) FuzzHands.Mash(fuzz);
                if (fuzz.Chance(.01f)) FuzzHands.Replug(fuzz);
                // Random hands would never get through it, so help with what the lesson wants.
                if (step % 6 == 0 && !tutorial.IsLessonDone && match.IsGameplayActive && !interrupted && tutorial.Lesson < lesson)
                {
                    if (tutorial.Lesson == Lesson.TakeRelic) tutorial.Player.TakeRelic(RelicKind.SilverArm);
                    else if (tutorial.Lesson is Lesson.Attack or Lesson.Throw)
                    {
                        // Random swings hardly ever face the bot, so let one that hit nothing hit it.
                        if (tutorial.Player.PrimaryCooldownNormalized > 0) tutorial.Bot.ReceiveHit(tutorial.Player, Vector3.forward, 1, "test");
                    }
                }
                if (!interrupted && (tutorial.Lesson == lesson || step == 330))
                {
                    if (tutorial.Lesson != lesson) match.TeachFrom(lesson);
                    interrupted = true;
                    var now = tutorial.Lesson;
                    Seen(LessonGroup, $"{now}, {how}");
                    if (how == "paused") match.Pause(true);
                    else if (how == "left") break;
                    else match.TeachFrom(Lesson.Move);
                }
                if (step % 20 == 0) FuzzHands.Show(Hud);
                Tried();
                CheckMatch(match);
                if (match.State == MatchState.Playing)
                    foreach (var f in match.Fighters) Check(IsFinite(f.transform.position) && f.CurrentHealth >= 0, $"the {f.ClassDef.Id} in the tutorial is nowhere");
                yield return null;
            }
            FuzzHands.LetGo();
            match.ReturnToLobby();
            Check(match.Tutorial == null, "the tutorial did not end");
            Check(match.Slots.Select(s => (s.IsJoined, s.IsBot, s.Name, s.TeamIndex, s.SelectedClass, s.Pad)).SequenceEqual(seats), "the lobby changed during the tutorial");
            Check(JsonUtility.ToJson(ConfigManager.Current) == rules, "the rules changed during the tutorial");
        }

        // ---- Online ----

        private static OnlineSeatInfo[] AnySeats(FuzzInput fuzz) => Enumerable.Range(0, fuzz.Chance(.9f) ? 8 : fuzz.Int(0, 20)).Select(_ => new OnlineSeatInfo {
            joined = fuzz.Chance(.7f), bot = fuzz.Chance(.5f), online = fuzz.Chance(.4f), connected = fuzz.Chance(.8f), name = fuzz.Garbage(30),
            classId = fuzz.Chance(.8f) ? fuzz.Int(8) : fuzz.WildInt(), team = fuzz.Chance(.8f) ? fuzz.Int(2) : fuzz.WildInt()
        }).ToArray();

        private static OnlineMatchInfo AnyMatch(FuzzInput fuzz, int round) => new() {
            state = fuzz.Chance(.9f) ? fuzz.Int(2, 6) : fuzz.WildInt(), roundNumber = fuzz.Chance(.8f) ? fuzz.Int(1, 20) : fuzz.WildInt(), countRound = round,
            titleSeconds = fuzz.Chance(.8f) ? 1 : fuzz.WildFloat(), banner = AnyPack(fuzz, 3), killFeed = AnyPack(fuzz, 3),
            standings = Enumerable.Range(0, fuzz.Int(0, 9)).Select(_ => fuzz.Chance(.9f) ? fuzz.Int(8) : fuzz.WildInt()).ToArray(),
            scores = Enumerable.Range(0, fuzz.Int(0, 9)).Select(_ => new OnlineScore {
                seat = fuzz.Chance(.9f) ? fuzz.Int(8) : fuzz.WildInt(), wins = fuzz.WildInt(), kills = fuzz.WildInt(), points = fuzz.WildInt(), rank = fuzz.WildInt(), wonRound = fuzz.Chance(.2f)
            }).ToArray()
        };

        /// <summary>The game is a guest, and its host sends anything.</summary>
        private static IEnumerator FuzzGuest(MatchManager match, FuzzInput fuzz, int i)
        {
            Time.captureDeltaTime = 0; // Connections need real time.
            var room = OnlineRoom.Instance;
            match.ToggleSlotMode(0);
            match.ToggleSlotMode(3);
            var own = match.Slots.ToArray();
            var rules = ConfigManager.Current;
            FuzzHands.PlugIn();
            _host = new OnlineLink(LocalCodes.Route, true);
            room.Join(Code);
            string asked = null;
            int guest = 0, round = 1;
            yield return Online(() => TryRead(ref guest, ref asked), 10f, "the game did not say hello");
            _host.Send(guest, new OnlineMessage { type = "seat", value = fuzz.Int(8) }.Json());
            _host.Send(guest, new OnlineMessage { type = "config", config = JsonUtility.ToJson(GameConfigData.CreateDefault()) }.Json());
            var seats = AnySeats(fuzz);
            if (seats.Length != 8) seats = new OnlineSeatInfo[8].Select(_ => new OnlineSeatInfo { joined = true, bot = true, name = "Bot 1" }).ToArray();
            _host.Send(guest, new OnlineMessage { type = "lobby", seats = seats }.Json());
            yield return Online(() => room.Status != OnlineStatus.Joining, 5f, "the game did not join", () => room.Notice);

            for (int step = 0; step < 90 && room.IsGuest; step++)
            {
                for (int message = fuzz.Int(1, 4); message > 0; message--)
                {
                    Tried();
                    string what = fuzz.Chance(.5f) ? "frame" : fuzz.Pick(HostSays);
                    // Every new round builds an arena, which takes a while.
                    if (what == "match" && fuzz.Chance(.3f)) round = fuzz.Chance(.9f) ? round + 1 : fuzz.WildInt();
                    string json = what switch {
                        "seat" => new OnlineMessage { type = "seat", value = fuzz.Chance(.7f) ? fuzz.Int(8) : fuzz.WildInt() }.Json(),
                        "config" => new OnlineMessage { type = "config", config = fuzz.MutateJson(JsonUtility.ToJson(GameConfigData.CreateDefault()), 12) }.Json(),
                        "lobby" => new OnlineMessage { type = "lobby", seats = AnySeats(fuzz) }.Json(),
                        "match" => new OnlineMessage { type = "match", match = AnyMatch(fuzz, round) }.Json(),
                        "text noise" => "{" + fuzz.Garbage(300),
                        _ => null
                    };
                    if (json != null)
                    {
                        if (fuzz.Chance(.2f)) json = fuzz.Chance(.7f) ? fuzz.MutateJson(json) : "{" + fuzz.Mutate(json);
                        _host.Send(guest, json);
                    }
                    else
                    {
                        byte[] bytes = what switch {
                            "frame" => AnyFrame(fuzz, match.CountRound).Write(),
                            "effects" => new[] { (byte)OnlinePacket.Effects }.Concat(BitConverter.GetBytes(Time.realtimeSinceStartup - .1f)).Append(match.CountRound).Concat(AnyEffects(fuzz)).ToArray(),
                            _ => fuzz.Bytes(300)
                        };
                        _host.Send(guest, fuzz.Chance(.2f) ? fuzz.Mutate(bytes) : bytes);
                    }
                    Seen(HostGroup, what);
                }
                for (int wait = fuzz.Int(1, 3); wait > 0; wait--)
                {
                    _host.Update();
                    yield return null;
                }
                if (!room.IsGuest) break;
                CheckSeats(match); // The fighters and scores are whatever the host says.
                Check(room.OwnSeat >= 0 && room.OwnSeat < 8, $"this player sits in seat {room.OwnSeat + 1} of 8");
                foreach (var f in match.Fighters) Check(IsFinite(f.transform.position), $"the host put the {f.ClassDef.Id} nowhere");
                if (step % 3 == 0) FuzzHands.Show(Hud);
                // Meanwhile, the player at this PC presses things, and may well leave.
                if (fuzz.Chance(.25f)) { FuzzHands.Mash(fuzz); yield return null; FuzzHands.LetGo(); }
                if (fuzz.Chance(.1f) && !Drawer.IsOpen) FuzzHands.ClickAt(Hud, fuzz.Float(0, 1280), fuzz.Float(0, 720));
            }

            CloseMenus();
            if (fuzz.Chance(.5f) || _host == null) room.Leave();
            else { _host.Dispose(); _host = null; }
            yield return Online(() => room.Status == OnlineStatus.Off, 15f, "the game did not notice the host leaving");
            yield return null;
            Check(match.Slots.SequenceEqual(own), "the game did not get its own seats back");
            Check(ConfigManager.Current == rules, "the game did not get its own rules back");
            CheckMatch(match);
            Check(match.State is MatchState.Lobby or MatchState.Title && Time.timeScale > .3f, $"the game did not come back to the lobby: {match.State}, and time runs at {Time.timeScale}");
        }

        /// <summary>The game is the host, and up to ten guests come, go and send anything.</summary>
        private static IEnumerator FuzzHost(MatchManager match, FuzzInput fuzz, int i)
        {
            Time.captureDeltaTime = 0;
            QuickRules(fuzz);
            ConfigManager.Current.match.teamMode = false;
            var room = OnlineRoom.Instance;
            room.Create();
            yield return Online(() => room.IsHost, 5f, "could not host", () => room.Notice);
            var links = new List<OnlineLink>();
            try
            {
                for (int step = 0; step < 300; step++)
                {
                    if (links.Count < 3 || (links.Count < 10 && fuzz.Chance(.08f)))
                    {
                        var link = new OnlineLink(LocalCodes.Route, false);
                        links.Add(link);
                        Say(link, "hello");
                    }
                    var from = fuzz.Pick(links);
                    string what = fuzz.Chance(.4f) ? "controls" : fuzz.Pick(GuestSays);
                    if (what == "leaves")
                    {
                        if (!fuzz.Chance(.2f)) what = "class";
                        else
                        {
                            links.Remove(from);
                            from.Dispose();
                            Seen(GuestGroup, what);
                            continue;
                        }
                    }
                    Say(from, what);
                    if (fuzz.Chance(.04f) && match.State == MatchState.Lobby) match.StartFromLobby();
                    else if (fuzz.Chance(.008f)) match.ReturnToLobby();
                    else if (match.IsPaused ? fuzz.Chance(.2f) : fuzz.Chance(.02f)) match.Pause(!match.IsPaused);
                    else if (match.State == MatchState.Lobby && fuzz.Chance(.05f)) Poke(Hud, "_onlineOpen", true);
                    else if (fuzz.Chance(.04f)) match.ToggleSlotMode(fuzz.Int(1, 7));
                    foreach (var link in links) { link.Update(); link.Inbox.Clear(); link.Packets.Clear(); }
                    yield return null;

                    CheckMatch(match);
                    Check(room.IsHost, "a guest closed the host's game: " + room.Notice);
                    Check(match.Slots[0].IsJoined && !match.Slots[0].IsBot && match.Slots[0].Online == null, "a guest took the host's seat");
                    foreach (var slot in match.Slots)
                        Check(slot.Name.Length > 0 && slot.Name.Length <= 14 && Enum.IsDefined(typeof(ClassId), slot.SelectedClass) && slot.TeamIndex is 0 or 1, $"a guest's seat is impossible (seat {slot.SlotIndex + 1} is '{slot.Name}', {slot.SelectedClass}, team {slot.TeamIndex})");
                    Check(match.Slots.Where(s => s.Online?.Connected == true).Select(s => s.Online.Peer).Distinct().Count() == match.Slots.Count(s => s.Online?.Connected == true), "one guest has two seats");
                    if (match.State == MatchState.Playing)
                        foreach (var f in match.Fighters) Check(IsFinite(f.transform.position), $"a guest sent the {f.ClassDef.Id} nowhere");
                    if (step % 10 == 0) FuzzHands.Show(Hud);
                }
            }
            finally { foreach (var link in links) link.Dispose(); }
            room.Leave();
            Check(match.Slots.All(s => s.Online == null), "guests kept their seats after the game closed");

            void Say(OnlineLink link, string what)
            {
                Tried();
                Seen(GuestGroup, what);
                if (what is "controls" or "byte noise")
                {
                    var controls = new ControlsFrame { Round = fuzz.Chance(.9f) ? match.CountRound : (byte)fuzz.Int(256), Press = (byte)fuzz.Int(256), Leap = (byte)fuzz.Int(256), Ability = (byte)fuzz.Int(256),
                        Held = fuzz.Chance(.5f), HasCursor = fuzz.Chance(.5f), Move = fuzz.Direction(), Aim = fuzz.Direction(), Cursor = AnySpot(fuzz) };
                    byte[] bytes = what == "controls" ? controls.Write() : fuzz.Bytes(60);
                    link.Send(OnlineLink.HostPeer, fuzz.Chance(.2f) ? fuzz.Mutate(bytes) : bytes);
                    return;
                }
                string json = what switch {
                    "hello" => new OnlineMessage { type = "hello", build = fuzz.Chance(.9f) ? OnlineRoom.Build : fuzz.Garbage(20), id = fuzz.Chance(.7f) ? "guest " + fuzz.Int(6) : fuzz.Garbage(150), name = fuzz.Garbage(40) }.Json(),
                    "class" => new OnlineMessage { type = "class", value = fuzz.Chance(.6f) ? fuzz.Int(8) : fuzz.WildInt() }.Json(),
                    "team" => new OnlineMessage { type = "team" }.Json(),
                    _ => "{" + fuzz.Garbage(200)
                };
                if (fuzz.Chance(.15f)) json = fuzz.Chance(.7f) ? fuzz.MutateJson(json) : "{" + fuzz.Mutate(json);
                link.Send(OnlineLink.HostPeer, json);
            }
        }

        // ---- Phones ----

        private static string PhoneJson(FuzzInput fuzz, string what, int seq)
        {
            string F(float value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            string B(float share) => fuzz.Chance(share) ? "true" : "false";
            string json = what switch {
                "join" => $"{{\"type\":\"join\",\"clientId\":{FuzzInput.Quote(fuzz.Chance(.8f) ? "phone " + fuzz.Int(10) : fuzz.Garbage(120))},\"name\":{FuzzInput.Quote(fuzz.Garbage(30))}}}",
                "input" => $"{{\"type\":\"input\",\"seq\":{(fuzz.Chance(.9f) ? seq : fuzz.WildInt())},\"moveX\":{F(fuzz.Float(-1, 1))},\"moveZ\":{F(fuzz.Float(-1, 1))},\"aimX\":{F(fuzz.Float(-1, 1))},\"aimZ\":{F(fuzz.Float(-1, 1))}," +
                    $"\"attackHeld\":{B(.5f)},\"attackPressed\":{B(.2f)},\"attackReleased\":{B(.2f)},\"leapPressed\":{B(.1f)},\"abilityPressed\":{B(.1f)}}}",
                "ping" => $"{{\"type\":\"ping\",\"t\":{F(fuzz.Float(0, 1e9f))}}}",
                "noise" => fuzz.Garbage(200),
                _ => $"{{\"type\":\"lobby_action\",\"action\":\"{what}\",\"classId\":{fuzz.WildInt()},\"delta\":{fuzz.WildInt()},\"name\":{FuzzInput.Quote(fuzz.Garbage(30))}}}"
            };
            return fuzz.Chance(.85f) ? json : fuzz.Chance(.7f) ? fuzz.MutateJson(json) : fuzz.Mutate(json);
        }

        /// <summary>Ten phones join, leave and send anything. Their messages skip the network, so there can be thousands.</summary>
        private static IEnumerator FuzzPhones(MatchManager match, FuzzInput fuzz, int i)
        {
            QuickRules(fuzz);
            ConfigManager.Current.match.teamMode = false;
            var room = PhoneRoom.Instance;
            room.Open();
            Check(room.Error == null && room.Room != null, "the phone room did not open: " + room.Error);
            var inbox = Peek<ControllerServer>(room, "_server").Inbox;
            var phones = Enumerable.Range(0, 10).Select(_ => NewPhone()).ToArray();
            int seq = 0;
            for (int step = 0; step < 260; step++)
            {
                for (int message = fuzz.Int(0, 12); message > 0; message--)
                {
                    Tried();
                    int index = fuzz.Int(phones.Length);
                    string what = fuzz.Chance(.4f) ? "input" : fuzz.Pick(PhoneSays);
                    if (what == "pause" && fuzz.Chance(.6f)) what = "resume";
                    if (what == "leaves")
                    {
                        if (!fuzz.Chance(.3f)) continue;
                        inbox.Enqueue((phones[index].client, null));
                        phones[index] = NewPhone();
                    }
                    else inbox.Enqueue((phones[index].client, PhoneJson(fuzz, what, seq++ % 100000)));
                    Seen(PhoneGroup, what);
                }
                yield return null;
                CheckMatch(match);
                Check(match.Slots.Count(s => s.Phone != null) <= 8, "more than eight phones play");
                foreach (var slot in match.Slots)
                {
                    Check(slot.Name.Length > 0 && slot.Name.Length <= 14, $"a phone's name is too long or empty (seat {slot.SlotIndex + 1} is called '{slot.Name}')");
                    Check(slot.Phone == null || (slot.IsJoined && !slot.IsBot), $"a phone has no fighter (seat {slot.SlotIndex + 1})");
                }
                foreach (var (_, socket) in phones)
                    Check(socket.Last.Length == 0 || (socket.Last[0] == '{' && socket.Last[^1] == '}'), "a phone heard something that is not JSON");
                if (match.State is MatchState.Playing)
                    foreach (var f in match.Fighters) Check(IsFinite(f.transform.position), $"a phone sent the {f.ClassDef.Id} nowhere");
                if (step % 25 == 0) FuzzHands.Show(Hud);
            }
            Check(phones.Sum(p => p.socket.Heard) > 0, "no phone ever heard anything");

            static (ControllerServer.Client client, FuzzSocket socket) NewPhone()
            {
                var socket = new FuzzSocket();
                return (new ControllerServer.Client(socket), socket);
            }
        }

        /// <summary>Broken web requests over the real network. Afterwards, the server still has to answer a good one.</summary>
        private static IEnumerator FuzzPhoneServer(MatchManager match, FuzzInput fuzz, int i)
        {
            Time.captureDeltaTime = 0;
            var room = PhoneRoom.Instance;
            room.Open();
            int port = new Uri(room.Url).Port;
            string good = $"GET / HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\n\r\n";
            string upgrade = $"GET /ws-relay?room={room.Room} HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nOrigin: http://127.0.0.1:{port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";
            for (int batch = 0; batch < 8; batch++)
            {
                var asking = new List<Task<string>>();
                for (int request = 0; request < 12; request++)
                {
                    Tried();
                    byte[] bytes = fuzz.Int(4) switch {
                        0 => fuzz.Bytes(3000),
                        1 => Encoding.UTF8.GetBytes(fuzz.Mutate(good)),
                        2 => Encoding.UTF8.GetBytes(fuzz.Mutate(upgrade)),
                        // A real connection, and then noise where messages should be.
                        _ => Encoding.ASCII.GetBytes(upgrade).Concat(fuzz.Bytes(200)).ToArray()
                    };
                    asking.Add(AskServer(port, bytes));
                }
                yield return Online(() => asking.All(a => a.IsCompleted), 12f, "the server kept a broken request open");
                Check(asking.All(a => a.Result.Length == 0 || a.Result.StartsWith("HTTP/1.1 ")), "the server answered with something else than HTTP");
                var answer = AskServer(port, Encoding.ASCII.GetBytes(good));
                yield return Online(() => answer.IsCompleted, 12f, "the server stopped answering");
                Check(answer.Result.StartsWith("HTTP/1.1 200"), $"the server no longer serves the page: '{answer.Result}'");
                yield return null;
                CheckMatch(match);
            }
        }

        private static Task<string> AskServer(int port, byte[] request) => Task.Run(() =>
        {
            try
            {
                using var tcp = new TcpClient("127.0.0.1", port) { ReceiveTimeout = 8000, SendTimeout = 8000 };
                var stream = tcp.GetStream();
                stream.Write(request, 0, request.Length);
                tcp.Client.Shutdown(SocketShutdown.Send);
                var answer = new byte[64];
                int read = stream.Read(answer, 0, answer.Length);
                return Encoding.ASCII.GetString(answer, 0, read);
            }
            // The server hangs up on nonsense, which is right.
            catch (Exception e) when (e is SocketException || e is System.IO.IOException) { return ""; }
        });
    }
}
#endif
