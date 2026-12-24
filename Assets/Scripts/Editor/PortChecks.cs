#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Config;
using RelicFu.Core;
using UnityEditor;
using UnityEngine;

namespace RelicFu.EditorTools
{
    public static class PortChecks
    {
        private static void Check(bool ok, string subject)
        {
            if (!ok) throw new InvalidOperationException("Relic Fu validation failed for " + subject);
        }

        [MenuItem("Tools/RelicFu/Validate port")]
        public static void Validate()
        {
            var config = JsonUtility.FromJson<GameConfigData>(
                File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ConfigManager.ConfigFileName)));
            Check(ClassCatalog.All.Count == 8, "class count");
            foreach (var def in ClassCatalog.All)
            {
                string name = def.Id.ToString();
                Check(config.GetClassTuning(def.Id).displayName == name, name + " tuning");
                Check(Resources.Load<TextAsset>("Fighters/" + name) != null, name + " mesh");
                Check(Resources.Load<TextAsset>("Scenery/Effects/" + (int)def.Id) != null, name + " defeat");
                Check(Resources.Load<TextAsset>("Scenery/Rigs/" + (int)def.Id) != null, name + " animation");
                Check(Resources.Load<Texture2D>("Scenery/Hud/" + name) != null, name + " score card");
                Check(Resources.Load<Texture2D>("Media/" + name.ToLowerInvariant()) != null, name + " portrait");
                Check(Resources.Load<Texture2D>("Scenery/Menus/Row" + name) != null, name + " party row");
            }
            foreach (string name in new[] { "Lobby", "Arenas", "ArenasSelected", "Phones", "Settings" })
            {
                var art = Resources.Load<Texture2D>("Scenery/Menus/" + name);
                Check(art != null && art.width == 2560 && art.height == 1440, name + " menu");
            }
            foreach (string name in new[] { "Alegreya", "AlegreyaMedium", "AlegreyaItalic", "Grenze" })
                Check(Resources.Load<Font>("Scenery/" + name) != null, name + " font");
            Check(Resources.Load<AudioClip>("Media/combat") != null, "audio bank");
            Check(Resources.Load<AudioClip>("Media/horns") != null, "battle horns");
            Check(Resources.Load<AudioClip>("Media/title") != null, "title theme");
            Check(Resources.Load<Texture2D>("Media/citadel") != null, "title backdrop");
            foreach (string name in new[] { "Fighters/FighterPaint", "Fighters/Portrait", "Elemental", "Scenery/Surface", "Scenery/Water", "Scenery/Portal" })
            {
                var shader = Resources.Load<Shader>(name);
                Check(shader != null && shader.isSupported, name + " shader");
            }

            Check(ArenaThemeBlueprints.Count == 10, "arena count");
            for (int i = 1; i <= ArenaThemeBlueprints.Count; i++)
            {
                var arena = ArenaThemeBlueprints.Get(i);
                Check(arena.Id == i && arena.SpawnLayout.Length == 8 && arena.Pads.Length >= 2, arena.Name);
                Check(Resources.Load<Texture2D>("Arenas/" + i) != null, arena.Name + " floor");
                Check(Resources.Load<TextAsset>("Scenery/" + i) != null, arena.Name + " scenery");
                Check(Resources.Load<Texture2D>("Scenery/Terrain" + i) != null, arena.Name + " terrain");
                Check(Resources.Load<Texture2D>("Media/" + i) != null, arena.Name + " preview");
            }

            var rows = new List<PlayerSlotSetup> {
                new() { SlotIndex = 0, TeamIndex = 0, Score = 1, MatchKills = 2, KnockoutFrame = int.MaxValue },
                new() { SlotIndex = 2, TeamIndex = 1, KnockoutFrame = 55 },
                new() { SlotIndex = 1, TeamIndex = 1, KnockoutFrame = 55 },
                new() { SlotIndex = 3, TeamIndex = 0, KnockoutFrame = 25 }
            };
            MatchManager.ScoreRound(rows, false);
            Check(rows[0].Points == 123 && rows[1].SlotIndex == 1 && rows[1].Points == 1 &&
                rows[2].Rank == 2 && rows[3].Rank == 4, "ties and survival");
            MatchManager.ScoreRound(rows, true);
            Check(rows[0].Points == 125 && rows[0].Gained == 2 && rows[1].Gained == 1, "team survival");
            Debug.Log("Relic Fu validated eight fighter packs, ten arenas, audio, shaders and standings.");
        }

        [MenuItem("Tools/RelicFu/Capture every screen", true)]
        private static bool CanCapture() => CanRun() ||
            Application.isPlaying && MatchManager.Instance != null && MatchManager.Instance.State == MatchState.Title;

        [MenuItem("Tools/RelicFu/Capture every screen")]
        public static void Capture() => new GameObject("Screen captures").AddComponent<LocalGraphicsProbe>();

        [MenuItem("Tools/RelicFu/Playtest all arenas", true)]
        private static bool CanRun()
        {
            var match = MatchManager.Instance;
            return Application.isPlaying && match != null && match.State == MatchState.Lobby &&
                !match.IsFrozen && !match.Slots.Exists(s => s.IsJoined);
        }

        [MenuItem("Tools/RelicFu/Playtest all arenas")]
        public static void Run()
        {
            Validate();
            MatchManager.Instance.StartCoroutine(Exercise(MatchManager.Instance));
        }

        private static IEnumerator Exercise(MatchManager match)
        {
            var cfg = ConfigManager.Current;
            var previous = match.Slots.ToArray();
            int preset = cfg.arena.arenaPreset;
            float countdown = cfg.match.roundStartCountdown;
            float title = cfg.match.battleTitleSeconds;
            Directory.CreateDirectory("screenshots/unity");
            try
            {
                cfg.match.roundStartCountdown = .1f;
                cfg.match.battleTitleSeconds = 0f;
                for (int i = 0; i < previous.Length; i++)
                    match.Slots[i] = new PlayerSlotSetup {
                        SlotIndex = i, Name = "Bot " + (i + 1), IsBot = true, IsJoined = true,
                        SelectedClass = ClassCatalog.GetByIndex(i).Id, TeamIndex = i % 2
                    };
                for (int id = 1; id <= ArenaThemeBlueprints.Count; id++)
                {
                    cfg.arena.arenaPreset = id;
                    match.StartNewMatch();
                    // A cold import or shader warmup can make the first frame unusually long.
                    for (int frame = 0; frame < 300 && match.State == MatchState.Countdown; frame++)
                        yield return null;
                    var arena = ArenaBuilder.Instance;
                    Check(arena.CurrentArenaThemeIndex == id && match.Fighters.Count == 8, arena.CurrentArenaName);
                    Check(match.IsGameplayActive, arena.CurrentArenaName + " countdown");
                    foreach (var fighter in match.Fighters)
                    {
                        Check(fighter.GetComponentInChildren<MeshFilter>() != null, fighter.DisplayName);
                        Check(fighter.GetComponent<ClassAbilityRunner>().TryActivate(), fighter.ClassDef.Id.ToString());
                    }
                    yield return new WaitForSecondsRealtime(.2f);
                    yield return new WaitForEndOfFrame();
                    var capture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                    try
                    {
                        capture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                        File.WriteAllBytes($"screenshots/unity/arena-{id}.png", capture.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(capture); }
                    match.ReturnToLobby();
                    yield return null;
                }
                Debug.Log("Relic Fu exercised eight bot classes on every arena.");
            }
            finally
            {
                match.ReturnToLobby();
                match.Slots.Clear();
                match.Slots.AddRange(previous);
                cfg.arena.arenaPreset = preset;
                cfg.match.roundStartCountdown = countdown;
                cfg.match.battleTitleSeconds = title;
                ArenaBuilder.Instance.BuildArena();
            }
        }
    }
}
#endif
