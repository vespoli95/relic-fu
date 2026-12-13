using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RelicFu.Config
{
    /// <summary>
    /// Loads, hot-reloads, applies presets, and saves game_config.json so designers can tune sliders
    /// in a text editor, in the Unity Editor Window, or live in-game.
    /// </summary>
    public static class ConfigManager
    {
        public const string ConfigFileName = "game_config.json";

        private static GameConfigData _current;
        private static DateTime _lastWriteUtc;
        private static string _activeConfigPath;

        public static event Action<GameConfigData> OnConfigChanged;

        public static GameConfigData Current
        {
            get
            {
                if (_current == null)
                {
                    Load();
                }
                return _current;
            }
        }

        public static string StreamingConfigPath =>
            Path.Combine(Application.streamingAssetsPath, ConfigFileName);

        public static string PersistentConfigPath =>
            Path.Combine(Application.persistentDataPath, ConfigFileName);

        public static string ActiveConfigPath
        {
            get
            {
                if (string.IsNullOrEmpty(_activeConfigPath))
                {
                    _activeConfigPath = ResolveReadPath();
                }
                return _activeConfigPath;
            }
        }

        private static string ResolveReadPath()
        {
#if UNITY_EDITOR
            if (File.Exists(StreamingConfigPath))
                return StreamingConfigPath;
#endif
            if (File.Exists(PersistentConfigPath))
                return PersistentConfigPath;

            if (File.Exists(StreamingConfigPath))
                return StreamingConfigPath;

            return StreamingConfigPath;
        }

        private static string ResolveWritePath()
        {
#if UNITY_EDITOR
            return StreamingConfigPath;
#else
            return PersistentConfigPath;
#endif
        }

        public static GameConfigData Load()
        {
            _activeConfigPath = ResolveReadPath();
            GameConfigData loaded = null;

            try
            {
                if (File.Exists(_activeConfigPath))
                {
                    string json = File.ReadAllText(_activeConfigPath);
                    loaded = JsonUtility.FromJson<GameConfigData>(json);
                    _lastWriteUtc = File.GetLastWriteTimeUtc(_activeConfigPath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RelicFu] Failed to parse {_activeConfigPath}, using defaults. Error: {ex.Message}");
            }

            if (loaded == null)
            {
                loaded = GameConfigData.CreateDefault();
            }

            Sanitize(loaded);
            _current = loaded;
            OnConfigChanged?.Invoke(_current);
            return _current;
        }

        public static void Save(GameConfigData config = null)
        {
            if (config != null) _current = config;
            if (_current == null) _current = GameConfigData.CreateDefault();

            Sanitize(_current);
            string targetPath = ResolveWritePath();

            try
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(_current, true);
                File.WriteAllText(targetPath, json);
                _activeConfigPath = targetPath;
                _lastWriteUtc = File.GetLastWriteTimeUtc(targetPath);
                OnConfigChanged?.Invoke(_current);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[RelicFu] Failed to save config to {targetPath}: {ex.Message}");
            }
        }

        public static void ApplyPreset(string presetName, bool saveToDisk = false)
        {
            switch (presetName)
            {
                case "HyperChaos":
                    _current = GameConfigData.CreateHyperChaosPreset();
                    break;
                case "TacticalDuel":
                    _current = GameConfigData.CreateTacticalDuelPreset();
                    break;
                default:
                    _current = GameConfigData.CreateDefault();
                    break;
            }

            Sanitize(_current);
            if (saveToDisk) Save(_current);
            else OnConfigChanged?.Invoke(_current);
        }

        public static void ResetToDefaults(bool saveToDisk = true)
        {
            ApplyPreset("Default", saveToDisk);
        }

        public static void NotifyLiveEdit()
        {
            if (_current != null)
            {
                Sanitize(_current);
                OnConfigChanged?.Invoke(_current);
            }
        }

        public static bool PollExternalFileChange()
        {
            if (string.IsNullOrEmpty(_activeConfigPath) || !File.Exists(_activeConfigPath))
                return false;

            DateTime writeUtc = File.GetLastWriteTimeUtc(_activeConfigPath);
            if (writeUtc > _lastWriteUtc)
            {
                Load();
                return true;
            }
            return false;
        }

        public static void Sanitize(GameConfigData cfg)
        {
            if (cfg.match == null) cfg.match = new MatchConfig();
            if (cfg.movement == null) cfg.movement = new MovementConfig();
            if (cfg.boomerang == null) cfg.boomerang = new BoomerangConfig();
            if (cfg.arena == null) cfg.arena = new ArenaConfig();
            if (cfg.audio == null) cfg.audio = new AudioConfig();
            if (cfg.classes == null) cfg.classes = GameConfigData.CreateDefault().classes;

            cfg.match.pointsToWin = Mathf.Clamp(cfg.match.pointsToWin, 1, 15);
            cfg.match.roundTimeSeconds = Mathf.Clamp(cfg.match.roundTimeSeconds, 15f, 180f);
            cfg.match.botCount = Mathf.Clamp(cfg.match.botCount, 0, 5);
            cfg.match.botDifficulty = Mathf.Clamp01(cfg.match.botDifficulty);
            cfg.match.shrineSpawnInterval = Mathf.Clamp(cfg.match.shrineSpawnInterval, 3f, 30f);
            cfg.match.finalKillSlowMoScale = Mathf.Clamp(cfg.match.finalKillSlowMoScale, 0.1f, 1f);
            cfg.match.finalKillSlowMoDuration = Mathf.Clamp(cfg.match.finalKillSlowMoDuration, 0f, 1.5f);

            cfg.movement.baseMoveSpeed = Mathf.Clamp(cfg.movement.baseMoveSpeed, 2f, 20f);
            cfg.movement.dashSpeed = Mathf.Clamp(cfg.movement.dashSpeed, 6f, 40f);
            cfg.movement.dashCooldown = Mathf.Clamp(cfg.movement.dashCooldown, 0.2f, 5f);

            cfg.boomerang.minThrowSpeed = Mathf.Clamp(cfg.boomerang.minThrowSpeed, 4f, 40f);
            cfg.boomerang.maxThrowSpeed = Mathf.Clamp(cfg.boomerang.maxThrowSpeed, cfg.boomerang.minThrowSpeed, 50f);
            cfg.boomerang.maxBounces = Mathf.Clamp(cfg.boomerang.maxBounces, 0, 8);

            cfg.arena.arenaPreset = Mathf.Clamp(cfg.arena.arenaPreset, 0, 4);
            cfg.arena.arenaWidth = Mathf.Clamp(cfg.arena.arenaWidth, 14f, 40f);
            cfg.arena.arenaDepth = Mathf.Clamp(cfg.arena.arenaDepth, 10f, 30f);
            cfg.arena.pillarCount = Mathf.Clamp(cfg.arena.pillarCount, 0, 14);
            cfg.arena.destructibleCrateCount = Mathf.Clamp(cfg.arena.destructibleCrateCount, 0, 14);

            cfg.audio.masterVolume = Mathf.Clamp01(cfg.audio.masterVolume);
        }

        public static List<SliderDescriptor> BuildSliderDescriptors()
        {
            var list = new List<SliderDescriptor>
            {
                // Match
                new SliderDescriptor { Category = "Match", Label = "Points To Win", Min = 1, Max = 10, WholeNumbers = true, Getter = c => c.match.pointsToWin, Setter = (c, v) => c.match.pointsToWin = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Match", Label = "Round Time (s)", Min = 20, Max = 120, WholeNumbers = true, Getter = c => c.match.roundTimeSeconds, Setter = (c, v) => c.match.roundTimeSeconds = v },
                new SliderDescriptor { Category = "Match", Label = "Bot Count", Min = 0, Max = 5, WholeNumbers = true, Getter = c => c.match.botCount, Setter = (c, v) => c.match.botCount = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Match", Label = "Bot Difficulty", Min = 0.1f, Max = 1.0f, Getter = c => c.match.botDifficulty, Setter = (c, v) => c.match.botDifficulty = v },
                new SliderDescriptor { Category = "Match", Label = "2v2 Team Mode", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.teamMode ? 1f : 0f, Setter = (c, v) => c.match.teamMode = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Friendly Fire (Teams)", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.friendlyFire ? 1f : 0f, Setter = (c, v) => c.match.friendlyFire = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Relic Shrines Enabled", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.enableRelicShrines ? 1f : 0f, Setter = (c, v) => c.match.enableRelicShrines = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Shrine Spawn Interval (s)", Min = 4f, Max = 25f, Getter = c => c.match.shrineSpawnInterval, Setter = (c, v) => c.match.shrineSpawnInterval = v },
                new SliderDescriptor { Category = "Match", Label = "Hit-Stop (s)", Min = 0f, Max = 0.15f, Getter = c => c.match.hitStopDuration, Setter = (c, v) => c.match.hitStopDuration = v },
                new SliderDescriptor { Category = "Match", Label = "Final Kill Slow-Mo", Min = 0.15f, Max = 1.0f, Getter = c => c.match.finalKillSlowMoScale, Setter = (c, v) => c.match.finalKillSlowMoScale = v },
                new SliderDescriptor { Category = "Match", Label = "Screen Shake", Min = 0f, Max = 1.2f, Getter = c => c.match.screenShakeIntensity, Setter = (c, v) => c.match.screenShakeIntensity = v },
                new SliderDescriptor { Category = "Match", Label = "Master Audio Volume", Min = 0f, Max = 1.0f, Getter = c => c.audio.masterVolume, Setter = (c, v) => c.audio.masterVolume = v },

                // Movement
                new SliderDescriptor { Category = "Movement", Label = "Base Move Speed", Min = 4f, Max = 14f, Getter = c => c.movement.baseMoveSpeed, Setter = (c, v) => c.movement.baseMoveSpeed = v },
                new SliderDescriptor { Category = "Movement", Label = "Dash Speed", Min = 10f, Max = 32f, Getter = c => c.movement.dashSpeed, Setter = (c, v) => c.movement.dashSpeed = v },
                new SliderDescriptor { Category = "Movement", Label = "Dash Duration (s)", Min = 0.08f, Max = 0.35f, Getter = c => c.movement.dashDuration, Setter = (c, v) => c.movement.dashDuration = v },
                new SliderDescriptor { Category = "Movement", Label = "Dash Cooldown (s)", Min = 0.3f, Max = 2.5f, Getter = c => c.movement.dashCooldown, Setter = (c, v) => c.movement.dashCooldown = v },

                // Boomerang
                new SliderDescriptor { Category = "Boomerang", Label = "Min Throw Speed", Min = 6f, Max = 22f, Getter = c => c.boomerang.minThrowSpeed, Setter = (c, v) => c.boomerang.minThrowSpeed = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Max Throw Speed", Min = 14f, Max = 38f, Getter = c => c.boomerang.maxThrowSpeed, Setter = (c, v) => c.boomerang.maxThrowSpeed = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Flight Time (s)", Min = 0.25f, Max = 1.4f, Getter = c => c.boomerang.flightDuration, Setter = (c, v) => c.boomerang.flightDuration = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Recall Speed", Min = 12f, Max = 40f, Getter = c => c.boomerang.recallSpeed, Setter = (c, v) => c.boomerang.recallSpeed = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Curve Strength", Min = 0f, Max = 14f, Getter = c => c.boomerang.curveStrength, Setter = (c, v) => c.boomerang.curveStrength = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Max Wall Bounces", Min = 0, Max = 6, WholeNumbers = true, Getter = c => c.boomerang.maxBounces, Setter = (c, v) => c.boomerang.maxBounces = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Boomerang", Label = "Melee Range", Min = 1.2f, Max = 3.5f, Getter = c => c.boomerang.meleeRange, Setter = (c, v) => c.boomerang.meleeRange = v },
                new SliderDescriptor { Category = "Boomerang", Label = "Melee Cooldown (s)", Min = 0.2f, Max = 1.0f, Getter = c => c.boomerang.meleeCooldown, Setter = (c, v) => c.boomerang.meleeCooldown = v },

                // Arena
                new SliderDescriptor { Category = "Arena", Label = "Arena Map (0=Rot,1-4)", Min = 0, Max = 4, WholeNumbers = true, Getter = c => c.arena.arenaPreset, Setter = (c, v) => c.arena.arenaPreset = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Arena Width", Min = 16f, Max = 34f, WholeNumbers = true, Getter = c => c.arena.arenaWidth, Setter = (c, v) => c.arena.arenaWidth = v },
                new SliderDescriptor { Category = "Arena", Label = "Arena Depth", Min = 12f, Max = 24f, WholeNumbers = true, Getter = c => c.arena.arenaDepth, Setter = (c, v) => c.arena.arenaDepth = v },
                new SliderDescriptor { Category = "Arena", Label = "Pillar Count", Min = 0, Max = 12, WholeNumbers = true, Getter = c => c.arena.pillarCount, Setter = (c, v) => c.arena.pillarCount = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Destructible Crates", Min = 0, Max = 12, WholeNumbers = true, Getter = c => c.arena.destructibleCrateCount, Setter = (c, v) => c.arena.destructibleCrateCount = Mathf.RoundToInt(v) },
            };

            AddClassSliders(list, "Templar", c => c.classes.templar);
            AddClassSliders(list, "Druid", c => c.classes.druid);
            AddClassSliders(list, "Necromancer", c => c.classes.necromancer);
            AddClassSliders(list, "Pyromancer", c => c.classes.pyromancer);
            AddClassSliders(list, "Shadowblade", c => c.classes.shadowblade);

            return list;
        }

        private static void AddClassSliders(List<SliderDescriptor> list, string name, Func<GameConfigData, ClassTuning> pick)
        {
            string cat = $"Class: {name}";
            list.Add(new SliderDescriptor { Category = cat, Label = "Move Speed Mult", Min = 0.7f, Max = 1.4f, Getter = c => pick(c).moveSpeedMultiplier, Setter = (c, v) => pick(c).moveSpeedMultiplier = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Throw Speed Mult", Min = 0.7f, Max = 1.5f, Getter = c => pick(c).throwSpeedMultiplier, Setter = (c, v) => pick(c).throwSpeedMultiplier = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Cooldown (s)", Min = 1.5f, Max = 12f, Getter = c => pick(c).abilityCooldown, Setter = (c, v) => pick(c).abilityCooldown = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Duration (s)", Min = 0.5f, Max = 6f, Getter = c => pick(c).abilityDuration, Setter = (c, v) => pick(c).abilityDuration = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Radius / Range", Min = 1.0f, Max = 8.0f, Getter = c => pick(c).abilityRadius, Setter = (c, v) => pick(c).abilityRadius = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Power", Min = 0.2f, Max = 2.5f, Getter = c => pick(c).abilityPower, Setter = (c, v) => pick(c).abilityPower = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Starting Ward Charges", Min = 0, Max = 2, WholeNumbers = true, Getter = c => pick(c).startingShieldCharges, Setter = (c, v) => pick(c).startingShieldCharges = Mathf.RoundToInt(v) });
        }
    }
}
