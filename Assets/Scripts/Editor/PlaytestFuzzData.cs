#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RelicRumble.EditorTools
{
    // Fuzz targets that only read something: files, messages and texts. Each case is over at once, so there are thousands.
    public static partial class Playtest
    {
        private const string LanguageGroup = "Languages", MessageGroup = "Online messages, whole and damaged", UpdateGroup = "Updates";
        private static readonly string[] UpdateKinds = { "installed", "refused", "could not be installed" };
        private static readonly string[] Packets = { "frame", "effects", "controls" }, Damage = { "whole", "damaged", "noise" };

        private static IEnumerable<FuzzTarget> DataTargets()
        {
            Expect(LanguageGroup, Words.Languages.Select(l => l.Code));
            Expect(MessageGroup, from packet in Packets from damage in Damage select $"{packet}, {damage}");
            yield return new FuzzTarget { Id = "rules-file", Name = "Rules file (game_config.json)", Cases = 2500, Run = FuzzRulesFile };
            yield return new FuzzTarget { Id = "settings-file", Name = "Settings file and remapped buttons", Cases = 2500, Run = FuzzSettingsFile };
            yield return new FuzzTarget { Id = "texts", Name = "Names, codes and packed texts", Cases = 8000, Run = FuzzTexts };
            yield return new FuzzTarget { Id = "packets", Name = "Online packets", Cases = 8000, Run = FuzzPackets };
            Expect(UpdateGroup, UpdateKinds);
            yield return new FuzzTarget { Id = "updates", Name = "Update files (latest.json and the .zip)", Cases = 900, Run = FuzzUpdates };
            yield return new FuzzTarget { Id = "room-code", Name = "QR codes", Cases = 600, Run = FuzzRoomCode };
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        /// <summary>Every number in the rules is a real one, in every section.</summary>
        private static void CheckNumbers(object section, string path)
        {
            foreach (var field in section.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object value = field.GetValue(section);
                if (value is float number) Check(IsFinite(number), $"a rule is not a real number ({path}{field.Name} is {number})");
                else if (value != null && field.FieldType.IsClass && field.FieldType.Namespace == typeof(GameConfigData).Namespace) CheckNumbers(value, $"{path}{field.Name}.");
                else if (field.FieldType.IsClass) Check(value != null, $"a rule is missing ({path}{field.Name})");
            }
        }

        private static void CheckRules(GameConfigData rules)
        {
            CheckNumbers(rules, "");
            void Between(float value, float low, float high, string name) => Check(value >= low && value <= high, $"a rule is out of range ({name} is {value}, not {low} to {high})");
            Between(rules.match.pointsToWin, 1, 15, "pointsToWin");
            Between(rules.match.roundTimeSeconds, 15, 180, "roundTimeSeconds");
            Between(rules.match.gamePaceScale, .35f, 1.5f, "gamePaceScale");
            Between(rules.match.botCount, 0, 7, "botCount");
            Between(rules.match.roundFadeSeconds, 0, 2, "roundFadeSeconds");
            Between(rules.combat.fighterMaxHealth, 1, 12, "fighterMaxHealth");
            Between(rules.combat.hitMargin, 0, 1, "hitMargin");
            Between(rules.combat.arrowMaxSpeed, rules.combat.arrowMinSpeed, 48, "arrowMaxSpeed");
            Between(rules.arena.arenaPreset, 0, ArenaThemeBlueprints.Count, "arenaPreset");
            Between(rules.arena.fighterScale, .45f, 1.4f, "fighterScale");
            Between(rules.online.updatesPerSecond, 10, 60, "updatesPerSecond");
            foreach (var hero in ClassCatalog.All) Check(!string.IsNullOrEmpty(rules.GetClassTuning(hero.Id)?.displayName), $"a character has no name ({hero.Id})");
        }

        private static IEnumerator FuzzRulesFile(MatchManager match, FuzzInput fuzz, int i)
        {
            Debug.unityLogger.filterLogType = LogType.Error; // It warns about every file it can't read.
            Tried();
            var from = fuzz.Int(3) switch { 0 => GameConfigData.CreateHyperChaosPreset(), 1 => GameConfigData.CreateTacticalDuelPreset(), _ => GameConfigData.CreateDefault() };
            from.configVersion = fuzz.Int(0, 12); // Old files are brought up to date, and a newer game may have left one.
            string json = JsonUtility.ToJson(from);
            json = fuzz.Chance(.75f) ? fuzz.MutateJson(json, 12) : fuzz.Mutate(json);
            // One in five goes through the file on disk, the others the way an online host's rules arrive.
            if (i % 5 == 0)
            {
                byte[] before = File.ReadAllBytes(ConfigManager.StreamingConfigPath);
                try
                {
                    File.WriteAllText(ConfigManager.StreamingConfigPath, json);
                    CheckRules(ConfigManager.Load());
                    string first = JsonUtility.ToJson(ConfigManager.Current);
                    ConfigManager.Save();
                    Check(JsonUtility.ToJson(ConfigManager.Load()) == first, "the rules changed when they were saved and read again");
                }
                finally
                {
                    File.WriteAllBytes(ConfigManager.StreamingConfigPath, before);
                    ConfigManager.Load();
                }
            }
            else
            {
                var own = ConfigManager.Current;
                try
                {
                    ConfigManager.Borrow(json);
                    CheckRules(ConfigManager.Current);
                }
                finally { ConfigManager.Return(); }
                Check(ConfigManager.Current == own, "this player's own rules did not come back");
            }
            Debug.unityLogger.filterLogType = LogType.Log;
            yield break;
        }

        private static readonly string[] KeyNames = Enum.GetNames(typeof(Key)), PadNames = Enum.GetNames(typeof(GamepadButton));

        /// <summary>A button as a settings file might have it: right, a number, in small letters, with spaces, or nonsense.</summary>
        private static string AnyButton(FuzzInput fuzz) => fuzz.Int(8) switch
        {
            0 => fuzz.Int(-3, 200).ToString(),
            1 => fuzz.Pick(KeyNames).ToLowerInvariant(),
            2 => " " + fuzz.Pick(KeyNames),
            3 => fuzz.Pick(PadNames),
            4 => fuzz.Pick(new[] { ControlBindings.MouseLeft, ControlBindings.MouseRight, ControlBindings.MouseMiddle }),
            5 => fuzz.Garbage(12),
            _ => fuzz.Pick(KeyNames)
        };

        /// <summary>The real button behind a name, so that two names for one button count as the same.</summary>
        private static string RealButton(BindDevice device, string code)
        {
            if (device == BindDevice.Gamepad)
            {
                Check(Enum.TryParse(code, out GamepadButton button) && Array.IndexOf(ControlBindings.PadButtons, button) >= 0, $"no gamepad has this button ({code})");
                return "pad " + (int)button;
            }
            if (code == ControlBindings.MouseLeft || code == ControlBindings.MouseRight || code == ControlBindings.MouseMiddle) return code;
            // The game asks the keyboard for this key in every frame, and the keyboard throws if it has no such key.
            bool exists = Enum.TryParse(code, out Key key);
            try { exists &= (Keyboard.current ?? InputSystem.AddDevice<Keyboard>())[key] != null; }
            catch (ArgumentOutOfRangeException) { exists = false; }
            Check(exists, $"no keyboard has this key ({code})");
            return "key " + (int)key;
        }

        private static void CheckControls(ControlBindings controls)
        {
            var keys = new Dictionary<string, string>();
            var buttons = new Dictionary<string, string>();
            foreach (BindDevice device in Enum.GetValues(typeof(BindDevice)))
                foreach (var action in ControlBindings.ActionsFor(device))
                {
                    string code = controls.Get(device, action), real = RealButton(device, code), what = $"{device} {action}";
                    var taken = device == BindDevice.Gamepad ? buttons : keys;
                    Check(!taken.ContainsKey(real), $"one button does two things ({what} and {(taken.TryGetValue(real, out string other) ? other : "")})");
                    taken[real] = what;
                    Check(!string.IsNullOrEmpty(Words.Show(controls.ActionCap(device, action))) && !string.IsNullOrEmpty(Words.Show(controls.DockCap(device, action))) &&
                        !string.IsNullOrEmpty(Words.Show(controls.DockTitle(device, action, "Attack"))) && !string.IsNullOrEmpty(Words.Show(ControlBindings.ButtonLabel(code))), $"{what} has no label");
                }
            Check(!string.IsNullOrEmpty(Words.Show(controls.MoveCap())), "walking has no label");
        }

        private static IEnumerator FuzzSettingsFile(MatchManager match, FuzzInput fuzz, int i)
        {
            Debug.unityLogger.filterLogType = LogType.Error;
            Tried();
            var from = new PersonalSettings();
            if (fuzz.Chance(.6f))
                foreach (var field in typeof(ControlBindings).GetFields(BindingFlags.Instance | BindingFlags.Public))
                    if (fuzz.Chance(.2f)) field.SetValue(from.controls, AnyButton(fuzz));
            string json = JsonUtility.ToJson(from);
            if (fuzz.Chance(.5f)) json = fuzz.Chance(.75f) ? fuzz.MutateJson(json) : fuzz.Mutate(json);
            File.WriteAllText(PersonalSettings.FilePath, json);

            var mine = PersonalSettings.Load();
            foreach (var (name, value, low, high) in new[] { ("masterVolume", mine.masterVolume, 0f, 1f), ("musicVolume", mine.musicVolume, 0f, 1f), ("effectsVolume", mine.effectsVolume, 0f, 1f),
                ("shake", mine.shake, 0f, 1f), ("textScale", mine.textScale, 1f, PersonalSettings.MaxTextScale) })
                Check(value >= low && value <= high, $"{name} is {value}, not {low} to {high}");
            Check(Array.IndexOf(PersonalSettings.FrameLimits, mine.frameLimit) >= 0, $"the frame limit is {mine.frameLimit}");
            var size = mine.PictureSize(fuzz.Int(0, 8000), fuzz.Int(0, 5000));
            Check(size.x >= 640 && size.y >= 360 && size.x <= 8000 && size.y <= 5000, $"the picture is {size.x} by {size.y}");
            Check(Array.Exists(Words.Languages, l => l.Code == Words.Code), $"the language is '{Words.Code}'");
            CheckControls(mine.controls);

            // Then someone remaps buttons in the menu.
            for (int change = 0; change < 4; change++)
            {
                var device = (BindDevice)fuzz.Int(3);
                var action = fuzz.Pick(ControlBindings.KeyboardActions);
                string code = AnyButton(fuzz);
                if (mine.controls.TrySet(device, action, code)) Check(mine.controls.Get(device, action) == code, $"{device} {action} did not become '{code}'");
                CheckControls(mine.controls);
            }
            string before = JsonUtility.ToJson(mine);
            PersonalSettings.Save();
            Check(JsonUtility.ToJson(PersonalSettings.Load()) == before, "the settings changed when they were saved and read again");
            Debug.unityLogger.filterLogType = LogType.Log;
            yield break;
        }

        // ---- Texts ----

        /// <summary>Without halves of characters, which can't be sent at all.</summary>
        private static string Whole(string text) => new(text.Where(c => !char.IsSurrogate(c)).ToArray());

        private static string AnyPack(FuzzInput fuzz, int depth) => fuzz.Int(depth > 0 ? 7 : 3) switch
        {
            0 => fuzz.Garbage(24),
            1 => fuzz.Pick(new[] { "ROUND {0} • {1}", "{0} felled {1} ({2})", "Bot {0}", "DOUBLE KO! DRAW ROUND", "{0} WINS", "{9}{0}{0}" }),
            2 => Words.Name(fuzz.Chance(.5f) ? "Bot " + fuzz.Int(-5, 99) : fuzz.Garbage(14)),
            3 => Words.Raw(fuzz.Garbage(14)),
            4 => Words.Upper(AnyPack(fuzz, depth - 1)),
            _ => Words.Pack(AnyPack(fuzz, 0), AnyPack(fuzz, depth - 1), fuzz.WildInt(), AnyPack(fuzz, depth - 1))
        };

        private static IEnumerator FuzzTexts(MatchManager match, FuzzInput fuzz, int i)
        {
            Tried();
            // Changing the language reads its file again, so it only happens now and then.
            if (i % 200 == 0)
            {
                string code = Words.Languages[i / 200 % Words.Languages.Length].Code;
                PersonalSettings.Current.language = code;
                Check(Words.Code == code, $"the language stayed {Words.Code}");
                Seen(LanguageGroup, code);
            }
            string text = fuzz.Garbage(64);
            string name = OnlineRoom.CleanName(text, "Fallback");
            Check(name.Length > 0 && name.Length <= 14, $"a name has {name.Length} letters");
            Check(name.Trim() == name || name.Length == 14, $"the name '{name}' has spaces around it");
            Check(OnlineRoom.CleanName(name, "Fallback") == name.Trim(), $"the name '{name}' changes when it is cleaned twice");
            Check(OnlineRoom.CleanCode(text).All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9'), "an invite code has more than letters and numbers");

            string pack = AnyPack(fuzz, 4);
            if (fuzz.Chance(.3f)) pack = fuzz.Mutate(pack);
            string shown = Words.Show(pack);
            Check(shown != null && !shown.Any(c => c >= '\uE000' && c <= '\uE004'), "a text shows the game's own marks");
            Check(Words.Show(pack) == shown, "the same text was shown differently the second time");

            foreach (var pair in Words.Read(fuzz.Chance(.5f) ? text : fuzz.Mutate("ROUND {0}\nMANCHE {0}\n\nBattle\nBataille\n\nReady\nPrêt\n")))
                Check(pair.Key != null && pair.Value.Trim().Length > 0, "a translation is empty");

            string system = Whole(fuzz.Garbage(32));
            string mail = BugReport.BuildMailtoUrl(system, system, fuzz.Chance(.1f) ? null : system, Words.Code);
            Check(mail.StartsWith($"mailto:{BugReport.Email}?subject="), "the bug report goes to someone else");
            string query = mail.Substring(mail.IndexOf('?') + 1);
            Check(query.Count(c => c == '&') == 1 && query.Count(c => c == '=') == 2 && !query.Any(c => c == '#' || c == ' ' || c == '\n'), "the bug report's text breaks its link");
            yield break;
        }

        // ---- Online packets ----

        private static Vector3 AnySpot(FuzzInput fuzz) => fuzz.Chance(.9f)
            ? new Vector3(fuzz.Float(-24, 24), fuzz.Float(0, 3), fuzz.Float(-15, 15)) : new Vector3(fuzz.Float(-320, 320), fuzz.Float(-320, 320), fuzz.Float(-320, 320)); // Packets go up to 327 m.

        private static void AddThings(FuzzInput fuzz, List<ThingFrame> to)
        {
            for (int i = fuzz.Chance(.02f) ? 255 : fuzz.Int(6); i > 0; i--)
                to.Add(new ThingFrame {
                    Id = fuzz.Int(0, 65535), Kind = fuzz.Chance(.8f) ? fuzz.Int(8) : fuzz.Int(256), Owner = fuzz.Int(-1, 8), Position = AnySpot(fuzz), Yaw = fuzz.Float(0, 359),
                    Radius = fuzz.Float(0, 5), Duration = fuzz.Float(0, 5), Elapsed = fuzz.Float(0, 5)
                });
        }

        /// <summary>A moment of a fight that could be real, apart from the odd number.</summary>
        private static OnlineFrame AnyFrame(FuzzInput fuzz, byte round)
        {
            var frame = new OnlineFrame {
                Time = Time.realtimeSinceStartup + fuzz.Float(-.1f, .1f), Round = round, Frozen = fuzz.Chance(.1f), TimeScale = fuzz.Float(0, 1.5f),
                RoundTimer = fuzz.Float(-5, 60), Entrance = fuzz.Chance(.2f) ? fuzz.Float(0, 10) : 0, Countdown = fuzz.Float(0, 3), Title = fuzz.Float(0, 2), DeathRadius = fuzz.Float(0, 99),
                Crates = (uint)fuzz.WildInt(), Walls = (uint)fuzz.WildInt()
            };
            for (int i = fuzz.Int(0, 9); i > 0; i--)
                frame.Fighters.Add(new FighterFrame {
                    Slot = fuzz.Chance(.95f) ? fuzz.Int(8) : fuzz.Int(256), Health = fuzz.Chance(.9f) ? fuzz.Int(11) : fuzz.Int(256), Pose = fuzz.Chance(.9f) ? fuzz.Int(14) : fuzz.Int(256),
                    Relic = fuzz.Chance(.9f) ? fuzz.Int(7) : fuzz.Int(256), Position = AnySpot(fuzz), Ground = fuzz.Float(0, 2), Yaw = fuzz.Float(0, 359), Progress = fuzz.Float(0, 1),
                    Primary = fuzz.Float(0, 1), Ability = fuzz.Float(0, 1), Dash = fuzz.Float(0, 1), Charge = fuzz.Float(0, 1), ActiveSeconds = fuzz.Float(0, 20), Flags = (FighterFlags)fuzz.Int(256)
                });
            AddThings(fuzz, frame.Shots);
            AddThings(fuzz, frame.Zones);
            AddThings(fuzz, frame.Shrines);
            for (int i = fuzz.Int(6); i > 0; i--) frame.Barrels.Add(new BarrelFrame { Alive = fuzz.Chance(.8f), Ignited = fuzz.Chance(.3f), Position = AnySpot(fuzz), Fuse = fuzz.Float(0, 1) });
            for (int i = fuzz.Int(8); i > 0; i--) frame.Runes.Add(fuzz.Float(0, 15));
            for (int i = fuzz.Int(5); i > 0; i--) frame.Traps.Add(fuzz.Float(0, 5));
            return frame;
        }

        /// <summary>Effects as the host records them: a kind, and then what that kind needs. See OnlineFx.</summary>
        private static byte[] AnyEffects(FuzzInput fuzz)
        {
            var stream = new MemoryStream();
            var to = new BinaryWriter(stream);
            for (int i = fuzz.Int(1, 8); i > 0; i--)
            {
                int kind = fuzz.Int(10);
                to.Write((byte)kind);
                void Point() => to.Point(AnySpot(fuzz));
                void Small(int count) { for (; count > 0; count--) to.Write((byte)fuzz.Int(256)); }
                switch (kind)
                {
                    case 0: Point(); Small(4); Small(4); break; // A burst
                    case 1: Point(); Small(4); to.Meters(fuzz.Float(0, 5)); to.Meters(fuzz.Float(0, 9)); Small(1); break; // A ring
                    case 2: to.Write((byte)(fuzz.Chance(.9f) ? fuzz.Int(40) : fuzz.Int(256))); Small(1); to.Meters(.1f); break; // A sound
                    case 3: to.Write((byte)(fuzz.Chance(.9f) ? fuzz.Int(8) : fuzz.Int(256))); to.Write((byte)fuzz.Int(6)); to.Meters(fuzz.Float(-20, 20)); break; // A voice
                    case 4: to.Write((byte)fuzz.Int(12)); to.Write((sbyte)fuzz.Int(-1, 8)); Point(); Point(); to.Point(Vector3.one * fuzz.Float(0, 2)); break; // A clip
                    case 5: Point(); to.Write(Whole(fuzz.Chance(.5f) ? AnyPack(fuzz, 2) : fuzz.Garbage(40))); Small(4); Small(1); break; // A callout
                    case 6: Small(2); break; // A shake
                    case 7: Point(); Point(); to.Meters(fuzz.Float(0, 3)); break; // A tether
                    case 8: Point(); to.Meters(fuzz.Float(0, 8)); break; // A nova
                    default: to.Write((byte)fuzz.Int(9)); Point(); break; // An angel
                }
            }
            return stream.ToArray();
        }

        private static IEnumerator FuzzPackets(MatchManager match, FuzzInput fuzz, int i)
        {
            Tried();
            int kind = i % 3, damage = fuzz.Int(3);
            byte[] bytes;
            switch (kind)
            {
                case 0:
                    var sent = AnyFrame(fuzz, (byte)fuzz.Int(256));
                    bytes = sent.Write();
                    if (damage == 1) bytes = fuzz.Mutate(bytes);
                    else if (damage == 2) bytes = fuzz.Bytes(600);
                    var got = OnlineFrame.Read(bytes);
                    if (damage == 0)
                    {
                        Check(got != null && got.Fighters.Count == sent.Fighters.Count && got.Shots.Count == sent.Shots.Count && got.Zones.Count == sent.Zones.Count &&
                            got.Shrines.Count == sent.Shrines.Count && got.Barrels.Count == sent.Barrels.Count && got.Crates == sent.Crates && got.Walls == sent.Walls, "something got lost on the way");
                        for (int f = 0; f < sent.Fighters.Count; f++)
                            Check((got.Fighters[f].Position - sent.Fighters[f].Position).magnitude < .02f && got.Fighters[f].Flags == sent.Fighters[f].Flags &&
                                got.Fighters[f].Health == sent.Fighters[f].Health, "a fighter arrived different");
                    }
                    if (got == null) break;
                    Check(IsFinite(got.Time), $"a frame's time is {got.Time}");
                    Check(got.Fighters.All(f => IsFinite(f.Position) && IsFinite(f.Yaw)) && got.Shots.Concat(got.Zones).Concat(got.Shrines).All(t => IsFinite(t.Position)), "something is nowhere");
                    Check(got.Write().Length <= bytes.Length, "a frame grew when it was sent on");
                    break;
                case 1:
                    bytes = AnyEffects(fuzz);
                    if (damage == 1) bytes = fuzz.Mutate(bytes);
                    else if (damage == 2) bytes = fuzz.Bytes(80);
                    OnlineFx.Replay(bytes, match.Fighters);
                    Check(OnlineFx.Now == OnlineFx.Mode.Normal, "playing effects changed whether they are recorded");
                    // They would pile up, because no frame passes between cases.
                    if (i % 60 == 1) yield return null;
                    break;
                default:
                    var controls = new ControlsFrame { Round = (byte)fuzz.Int(256) };
                    for (int press = fuzz.Int(1, 5); press > 0; press--)
                        controls.Add(new FighterInputFrame {
                            Move = fuzz.Direction(), Aim = fuzz.Direction() * fuzz.Float(0, 1), HasCursorWorldPos = fuzz.Chance(.5f), CursorWorldPos = AnySpot(fuzz),
                            ThrowPressed = fuzz.Chance(.3f), ThrowReleased = fuzz.Chance(.3f), LeapPressed = fuzz.Chance(.3f), AbilityPressed = fuzz.Chance(.3f)
                        });
                    bytes = controls.Write();
                    if (damage == 1) bytes = fuzz.Mutate(bytes);
                    else if (damage == 2) bytes = fuzz.Chance(.5f) ? fuzz.Bytes(40) : fuzz.Bytes(400).Take(19).ToArray();
                    bool read = ControlsFrame.TryRead(bytes, out var heard);
                    if (damage == 0) Check(read && heard.Press == controls.Press && heard.Leap == controls.Leap && heard.Ability == controls.Ability && (heard.Move - controls.Move).magnitude < .02f, "a press got lost on the way");
                    Check(heard.Move.magnitude <= 1.001f && heard.Aim.magnitude <= 1.001f && IsFinite(heard.Cursor), $"a guest pushes the stick {heard.Move.magnitude} far");
                    break;
            }
            Seen(MessageGroup, $"{Packets[kind]}, {Damage[damage]}");

            string json = new OnlineMessage { type = "lobby", name = fuzz.Garbage(20), seats = new[] { new OnlineSeatInfo() }, match = new OnlineMatchInfo { scores = new[] { new OnlineScore() } } }.Json();
            _ = OnlineMessage.Parse(fuzz.Chance(.5f) ? fuzz.MutateJson(json) : fuzz.Mutate(json));
        }

        // ---- Updates ----

        private static readonly string[] GameFiles = { "RelicRumble.exe", "UnityPlayer.dll", "RelicRumble_Data/app.info" };
        private static readonly string[] BadPaths = { "../x", "a/../../x", "..\\x", "/x", "C:\\x", "C:x", ".update/x", ".UPDATE", "a//b", ".", "..", "a/.", "a./b", "nul:", "RelicRumble_Data", "RelicRumble.exe/x" };

        /// <summary>Whatever arrives, the game ends up whole: the old one or the new one. Nothing else in or around its folder changes.</summary>
        private static IEnumerator FuzzUpdates(MatchManager match, FuzzInput fuzz, int i)
        {
            Debug.unityLogger.filterLogType = LogType.Error;
            Tried();
            string json = JsonUtility.ToJson(new GameRelease { version = "1.0." + fuzz.Int(999), tag = "staging-v1", file = "game.zip", bytes = fuzz.Int(1, 99999), sha256 = new string('a', 64) });
            var release = GameRelease.Parse(fuzz.Chance(.1f) ? json : fuzz.Chance(.6f) ? fuzz.MutateJson(json) : fuzz.Mutate(json));
            if (release != null)
                foreach (string name in new[] { release.version, release.tag, release.file })
                    Check(name.Length > 0 && name[0] != '.' && name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '_' or '-'), $"a release can be called '{name}'");

            string around = Path.Combine(Application.temporaryCachePath, "fuzz-update"), root = Path.Combine(around, "game");
            if (Directory.Exists(around)) Directory.Delete(around, true);
            Directory.CreateDirectory(Path.Combine(root, "RelicRumble_Data"));
            foreach (string name in GameFiles) File.WriteAllText(Path.Combine(root, name), "old");
            File.WriteAllText(Path.Combine(root, "photo.txt"), "mine");

            var names = new List<string>(GameFiles);
            for (int extra = fuzz.Int(4); extra > 0; extra--)
                names.Add(fuzz.Chance(.5f) ? "RelicRumble_Data/level" + extra : fuzz.Chance(.5f) ? fuzz.Pick(BadPaths) : Whole(fuzz.Garbage(12)) + "x");
            if (fuzz.Chance(.1f)) names.RemoveAt(fuzz.Int(3));
            string zip = Path.Combine(around, "game.zip");
            using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
                foreach (string name in names)
                {
                    using var to = new StreamWriter(archive.CreateEntry(name).Open());
                    to.Write("new");
                }
            if (fuzz.Chance(.3f)) File.WriteAllBytes(zip, fuzz.Mutate(File.ReadAllBytes(zip)));

            string kind = "refused";
            string[] now = null;
            try
            {
                string fresh = UpdateFiles.In(root, UpdateFiles.New);
                UpdateFiles.Unpack(zip, fresh, _ => { }, default);
                // A damaged .zip can hold other texts. The checksum comes before this, so the real game never gets that far.
                now = GameFiles.Select(name => File.ReadAllText(Path.Combine(fresh, name))).ToArray();
            }
            catch (Exception) { }
            if (now != null)
            {
                // Sometimes a file is in use, or all of them are gone by the time they are installed.
                string started = null;
                int stuck = fuzz.Chance(.3f) ? fuzz.Int(1, 8) : 0;
                UpdateFiles.Moving = _ => { if (--stuck == 0) throw new IOException("test"); };
                bool worked;
                try { worked = UpdateFiles.Finish(root, () => { if (fuzz.Chance(.1f)) Directory.Delete(UpdateFiles.In(root, UpdateFiles.New), true); return true; }, (exe, _) => started = exe, 0); }
                finally { UpdateFiles.Moving = null; }
                Check(started == Path.Combine(root, "RelicRumble.exe"), "the game did not start again");
                kind = worked ? "installed" : "could not be installed";
            }
            Seen(UpdateGroup, kind);
            for (int f = 0; f < GameFiles.Length; f++)
                Check(File.ReadAllText(Path.Combine(root, GameFiles[f])) == (kind == "installed" ? now[f] : "old"), $"{GameFiles[f]} is from the wrong version after an update was {kind}");
            Check(File.ReadAllText(Path.Combine(root, "photo.txt")) == "mine", "an update changed someone's own file");
            Check(Directory.GetFileSystemEntries(around).Length == 2, "an update wrote outside the game's folder");
            Directory.Delete(around, true);
            Debug.unityLogger.filterLogType = LogType.Log;
            yield break;
        }

        private static IEnumerator FuzzRoomCode(MatchManager match, FuzzInput fuzz, int i)
        {
            Tried();
            string url = fuzz.Chance(.5f) ? $"http://{fuzz.Int(256)}.{fuzz.Int(256)}.{fuzz.Int(256)}.{fuzz.Int(256)}:{fuzz.Int(1, 65535)}/?room={OnlineRoom.CleanCode(fuzz.Garbage(12)).PadRight(4, 'A').Substring(0, 4)}&t=ws"
                : new string(Enumerable.Range(0, fuzz.Int(0, 60)).Select(_ => (char)fuzz.Int(32, 126)).ToArray());
            bool[,] code;
            try { code = RoomCode.Encode(url); }
            catch (ArgumentException)
            {
                Check(url.Length > 53, $"an address of {url.Length} letters was refused");
                yield break;
            }
            Check(url.Length <= 53 && code.GetLength(0) == 29 && code.GetLength(1) == 29, $"an address of {url.Length} letters made a code of {code.GetLength(0)}");
            // The three big squares that a phone looks for, and the light line around each.
            foreach (var (x, y) in new[] { (0, 0), (22, 0), (0, 22) })
                for (int a = 0; a < 7; a++)
                for (int b = 0; b < 7; b++)
                {
                    int ring = Mathf.Max(Mathf.Abs(a - 3), Mathf.Abs(b - 3));
                    Check(code[x + a, y + b] == (ring != 2), "a phone would not find the code");
                }
            for (int at = 8; at < 21; at++) Check(code[at, 6] == (at % 2 == 0) && code[6, at] == (at % 2 == 0), "a phone could not measure the code");
        }
    }
}
#endif
