#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEditor;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    public static class PortChecks
    {
        private static void Check(bool ok, string subject)
        {
            if (!ok) throw new InvalidOperationException("Relic Rumble validation failed for " + subject);
        }

        [MenuItem("Tools/RelicRumble/Validate port")]
        public static void Validate() => ValidateAssets(true);

        public static void ValidateAssets(bool checkShaderSupport = true)
        {
            var config = JsonUtility.FromJson<GameConfigData>(
                File.ReadAllText(Path.Combine(Application.streamingAssetsPath, ConfigManager.ConfigFileName)));
            Check(ClassCatalog.All.Count == 8, "class count");
            foreach (var def in ClassCatalog.All)
            {
                string name = def.Id.ToString();
                Check(config.GetClassTuning(def.Id).displayName == GameConfigData.CreateDefault().GetClassTuning(def.Id).displayName, name + " tuning");
                Check(Resources.Load<TextAsset>("Scenery/Effects/" + (int)def.Id) != null, name + " defeat");
                Check(Resources.Load<TextAsset>("Scenery/Rigs/" + (int)def.Id) != null, name + " animation");
                Check(Resources.Load<Texture2D>("Scenery/Hud/Crest" + name) != null, name + " crest");
                Check(Resources.Load<Texture2D>("Scenery/Menus/Row" + name) != null, name + " party row");
            }
            foreach (string name in new[] { "Lobby", "Phones", "Settings" })
            {
                var art = Resources.Load<Texture2D>("Scenery/Menus/" + name);
                Check(art != null && art.width == 2560 && art.height == 1440, name + " menu");
            }
            foreach (string name in new[] { "Alegreya", "AlegreyaMedium", "AlegreyaItalic", "Grenze" })
                Check(Resources.Load<Font>("Scenery/" + name) != null, name + " font");
            foreach (string name in new[] { "Card", "CardSmall" })
                Check(Resources.Load<Texture2D>("Scenery/Hud/" + name) != null, name + " score card");
            Check(Resources.Load<AudioClip>("Media/combat") != null, "audio bank");
            Check(Resources.Load<AudioClip>("Media/abilities") != null, "ability sounds");
            Check(Resources.Load<AudioClip>("Media/horns") != null, "battle horns");
            Check(Resources.Load<AudioClip>("Media/title") != null, "title theme");
            Check(Resources.Load<Texture2D>("Media/citadel") != null, "title backdrop");
            foreach (string name in new[] { "Fighters/Portrait", "Elemental", "Scenery/Surface", "Scenery/Water", "Scenery/Portal" })
            {
                var shader = Resources.Load<Shader>(name);
                Check(shader != null && (!checkShaderSupport || shader.isSupported), name + " shader");
            }

            Check(ArenaThemeBlueprints.Count == 14, "arena count");
            for (int i = 1; i <= ArenaThemeBlueprints.Count; i++)
            {
                var arena = ArenaThemeBlueprints.Get(i);
                Check(arena.Id == i && arena.SpawnLayout.Length == 8 && arena.Pads.Length >= 2 == arena.Hazard, arena.Name);
                Check(Resources.Load<Texture2D>("Scenery/Menus/Realm" + i) != null, arena.Name + " preview");
                Check(Resources.Load<Texture2D>("Arenas/" + i) != null, arena.Name + " floor");
                Check(Resources.Load<TextAsset>("Scenery/" + i) != null, arena.Name + " scenery");
                Check(Resources.Load<Texture2D>("Scenery/Terrain" + i) != null, arena.Name + " terrain");
            }

            Debug.Log("Relic Rumble validated eight fighter packs, fourteen arenas, audio and shaders.");
        }

        [MenuItem("Tools/RelicRumble/Capture every screen", true)]
        private static bool CanCapture() => CanRun() ||
            Application.isPlaying && MatchManager.Instance != null && MatchManager.Instance.State == MatchState.Title;

        [MenuItem("Tools/RelicRumble/Capture every screen")]
        public static void Capture() => new GameObject("Screen captures").AddComponent<LocalGraphicsProbe>();

        [MenuItem("Tools/RelicRumble/Playtest all arenas", true)]
        private static bool CanRun()
        {
            var match = MatchManager.Instance;
            return Application.isPlaying && match != null && match.State == MatchState.Lobby &&
                !match.IsFrozen && !match.Slots.Exists(s => s.IsJoined);
        }

        [MenuItem("Tools/RelicRumble/Playtest all arenas")]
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
            float title = cfg.match.battleTitleSeconds, entrance = cfg.match.entranceSeconds;
            Directory.CreateDirectory("screenshots/unity");
            try
            {
                cfg.match.roundStartCountdown = .1f;
                cfg.match.battleTitleSeconds = cfg.match.entranceSeconds = 0f;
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
                Debug.Log("Relic Rumble exercised eight bot classes on every arena.");
            }
            finally
            {
                match.ReturnToLobby();
                match.Slots.Clear();
                match.Slots.AddRange(previous);
                cfg.arena.arenaPreset = preset;
                cfg.match.roundStartCountdown = countdown;
                cfg.match.battleTitleSeconds = title;
                cfg.match.entranceSeconds = entrance;
                ArenaBuilder.Instance.BuildArena();
            }
        }
    }
}
#endif
