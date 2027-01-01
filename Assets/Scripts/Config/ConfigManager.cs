using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using RelicRumble.Arena;
using UnityEngine;

namespace RelicRumble.Config
{
    /// <summary>
    /// Loads, hot-reloads, applies presets, and saves game_config.json so designers can tune sliders
    /// in a text editor, in the Unity Editor Window, or live in-game.
    /// </summary>
    public static class ConfigManager
    {
        public const string ConfigFileName = "game_config.json";

        private static GameConfigData _current;
        private static GameConfigData _own; // Set aside while a guest plays by the host's settings.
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
                Debug.LogWarning($"[RelicRumble] Failed to parse {_activeConfigPath}, using defaults. Error: {ex.Message}");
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

        /// <summary>Plays by an online host's rules. The title stays this player's own, and nothing is saved.</summary>
        public static void Borrow(string json)
        {
            GameConfigData host = null;
            try { host = JsonUtility.FromJson<GameConfigData>(json); }
            catch (ArgumentException) { }
            if (host == null) return;
            Sanitize(host);
            _own ??= Current;
            host.title = _own.title;
            _current = host;
            OnConfigChanged?.Invoke(_current);
        }

        /// <summary>Goes back to this player's own settings.</summary>
        public static void Return()
        {
            if (_own == null) return;
            _current = _own;
            _own = null;
            OnConfigChanged?.Invoke(_current);
        }

        public static void Save(GameConfigData config = null)
        {
            if (_own != null) return;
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
                Debug.LogError($"[RelicRumble] Failed to save config to {targetPath}: {ex.Message}");
            }
        }

        public static void ApplyPreset(string presetName, bool saveToDisk = false)
        {
            if (_own != null) return;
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
            if (_own != null || string.IsNullOrEmpty(_activeConfigPath) || !File.Exists(_activeConfigPath))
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
            if (cfg.combat == null) cfg.combat = new CombatConfig();
            if (cfg.relics == null) cfg.relics = new RelicsConfig();
            if (cfg.arena == null) cfg.arena = new ArenaConfig();
            if (cfg.title == null) cfg.title = new TitleConfig();
            if (cfg.online == null) cfg.online = new OnlineConfig();
            if (cfg.visuals == null) cfg.visuals = new VisualsConfig();
            if (cfg.classes == null) cfg.classes = GameConfigData.CreateDefault().classes;
            if (cfg.classes.templar == null) cfg.classes.templar = GameConfigData.CreateDefault().classes.templar;
            if (cfg.classes.ranger == null) cfg.classes.ranger = GameConfigData.CreateDefault().classes.ranger;
            if (cfg.classes.necromancer == null) cfg.classes.necromancer = GameConfigData.CreateDefault().classes.necromancer;
            if (cfg.classes.pyromancer == null) cfg.classes.pyromancer = GameConfigData.CreateDefault().classes.pyromancer;
            // JsonUtility can leave omitted inline objects empty on older saves.
            bool Missing(ClassTuning t) => t == null || string.IsNullOrEmpty(t.displayName) || t.displayName == "Hero";
            if (Missing(cfg.classes.templar) || Missing(cfg.classes.ranger) || Missing(cfg.classes.necromancer) || Missing(cfg.classes.pyromancer) ||
                Missing(cfg.classes.warlord) || Missing(cfg.classes.bandit) || Missing(cfg.classes.witch) || Missing(cfg.classes.priest) ||
                cfg.classes.bandit.displayName == "Shadowblade")
            {
                var defaults = GameConfigData.CreateDefault().classes;
                if (Missing(cfg.classes.templar)) cfg.classes.templar = defaults.templar;
                if (Missing(cfg.classes.ranger)) cfg.classes.ranger = defaults.ranger;
                if (Missing(cfg.classes.necromancer)) cfg.classes.necromancer = defaults.necromancer;
                if (Missing(cfg.classes.pyromancer)) cfg.classes.pyromancer = defaults.pyromancer;
                if (Missing(cfg.classes.bandit)) cfg.classes.bandit = defaults.bandit;
                if (Missing(cfg.classes.warlord)) cfg.classes.warlord = defaults.warlord;
                if (Missing(cfg.classes.witch)) cfg.classes.witch = defaults.witch;
                if (Missing(cfg.classes.priest)) cfg.classes.priest = defaults.priest;
                // Keep the old slot's numeric tuning without its retired class text.
                var bandit = cfg.classes.bandit;
                if (bandit.displayName == "Shadowblade")
                {
                    bandit.displayName = defaults.bandit.displayName;
                    bandit.title = defaults.bandit.title;
                    bandit.weaponName = defaults.bandit.weaponName;
                    bandit.abilityName = defaults.bandit.abilityName;
                    bandit.abilityDescription = defaults.bandit.abilityDescription;
                }
            }

            if (cfg.configVersion < 6)
            {
                var defaults = GameConfigData.CreateDefault();
                foreach (var id in new[] { ClassId.Templar, ClassId.Ranger, ClassId.Pyromancer, ClassId.Necromancer })
                {
                    var old = cfg.GetClassTuning(id);
                    var current = defaults.GetClassTuning(id);
                    old.abilityName = current.abilityName;
                    old.abilityDescription = current.abilityDescription;
                }
            }
            if (cfg.configVersion < 7)
            {
                // "BATTLE!" used to come before a shorter countdown. Now it is over the start of the fight.
                var defaults = new MatchConfig();
                if (Mathf.Approximately(cfg.match.battleTitleSeconds, 3.2f)) cfg.match.battleTitleSeconds = defaults.battleTitleSeconds;
                if (Mathf.Approximately(cfg.match.roundStartCountdown, 2f)) cfg.match.roundStartCountdown = defaults.roundStartCountdown;
                cfg.configVersion = 7;
            }
            if (cfg.configVersion < 8)
            {
                // Smoke Bomb no longer knocks out in one hit, and Winter Hex hits harder.
                var defaults = GameConfigData.CreateDefault().classes;
                cfg.classes.bandit.abilityDescription = defaults.bandit.abilityDescription;
                cfg.classes.witch.abilityDescription = defaults.witch.abilityDescription;
                cfg.configVersion = 8;
            }
            if (cfg.configVersion < 9)
            {
                // A leap goes half as far as the dash did. Only the two speeds the game itself used are changed.
                if (Mathf.Approximately(cfg.movement.dashSpeed, 17.5f)) cfg.movement.dashSpeed = new MovementConfig().dashSpeed;
                else if (Mathf.Approximately(cfg.movement.dashSpeed, 22f)) cfg.movement.dashSpeed = GameConfigData.CreateHyperChaosPreset().movement.dashSpeed;
                cfg.configVersion = 9;
            }

            if (cfg.configVersion < 10)
            {
                // A longer round end, leaps twice as often, and the Warlord is a Dwarf now. Values that players chose stay.
                var defaults = new GameConfigData();
                if (Mathf.Approximately(cfg.match.roundEndDelay, 2.2f)) cfg.match.roundEndDelay = defaults.match.roundEndDelay;
                foreach (float old in new[] { 1f, .6f, 1.35f })
                    if (Mathf.Approximately(cfg.movement.dashRecoveryDelay, old)) { cfg.movement.dashRecoveryDelay = old * .5f; break; }
                if (cfg.classes.warlord.displayName == "Warlord") cfg.classes.warlord.displayName = "Dwarf";
                cfg.configVersion = 10;
            }

            ReplaceBrokenNumbers(cfg, GameConfigData.CreateDefault());
            cfg.match.pointsToWin = Mathf.Clamp(cfg.match.pointsToWin, 1, 15);
            cfg.match.roundTimeSeconds = Mathf.Clamp(cfg.match.roundTimeSeconds, 15f, 180f);
            // Any quicker and they would have to sprint.
            if (cfg.match.entranceSeconds != 0f) cfg.match.entranceSeconds = Mathf.Clamp(cfg.match.entranceSeconds, 4f, 10f);
            cfg.match.botCount = Mathf.Clamp(cfg.match.botCount, 0, 7);
            cfg.match.botDifficulty = Mathf.Clamp01(cfg.match.botDifficulty);
            cfg.match.shrineSpawnInterval = Mathf.Clamp(cfg.match.shrineSpawnInterval, 3f, 30f);
            cfg.match.finalKillSlowMoScale = Mathf.Clamp(cfg.match.finalKillSlowMoScale, 0.1f, 1f);
            cfg.match.finalKillSlowMoDuration = Mathf.Clamp(cfg.match.finalKillSlowMoDuration, 0f, 1.5f);
            cfg.match.roundFadeSeconds = Mathf.Clamp(cfg.match.roundFadeSeconds, 0f, 2f);
            cfg.match.winnerZoomSeconds = Mathf.Clamp(cfg.match.winnerZoomSeconds, 0f, 3f);
            cfg.match.gamePaceScale = Mathf.Clamp(cfg.match.gamePaceScale, 0.35f, 1.5f);

            cfg.movement.baseMoveSpeed = Mathf.Clamp(cfg.movement.baseMoveSpeed, 2f, 20f);
            cfg.movement.dashSpeed = Mathf.Clamp(cfg.movement.dashSpeed, 6f, 40f);
            cfg.movement.dashRecoveryDelay = Mathf.Clamp(cfg.movement.dashRecoveryDelay, 0f, 3f);

            cfg.combat.fighterMaxHealth = Mathf.Clamp(cfg.combat.fighterMaxHealth, 1, 12);
            cfg.combat.hitMargin = Mathf.Clamp(cfg.combat.hitMargin, 0f, 1f);
            cfg.combat.meleeRange = Mathf.Clamp(cfg.combat.meleeRange, 1.5f, 4.5f);
            cfg.combat.meleeCooldown = Mathf.Clamp(cfg.combat.meleeCooldown, 0.2f, 1.4f);
            cfg.combat.arrowMinSpeed = Mathf.Clamp(cfg.combat.arrowMinSpeed, 8f, 36f);
            cfg.combat.arrowMaxSpeed = Mathf.Clamp(cfg.combat.arrowMaxSpeed, cfg.combat.arrowMinSpeed, 48f);
            cfg.combat.fireballSpeed = Mathf.Clamp(cfg.combat.fireballSpeed, 6f, 32f);
            cfg.combat.soulBoltSpeed = Mathf.Clamp(cfg.combat.soulBoltSpeed, 6f, 30f);

            cfg.relics.armDistance = Mathf.Clamp(cfg.relics.armDistance, 1f, 9f);
            cfg.relics.phialSeconds = Mathf.Clamp(cfg.relics.phialSeconds, 0f, 10f);
            cfg.relics.angelSeconds = Mathf.Clamp(cfg.relics.angelSeconds, 1f, 30f);

            cfg.arena.arenaPreset = Mathf.Clamp(cfg.arena.arenaPreset, 0, ArenaThemeBlueprints.Count);
            cfg.arena.arenaWidth = Mathf.Clamp(cfg.arena.arenaWidth, 14f, 52f);
            cfg.arena.arenaDepth = Mathf.Clamp(cfg.arena.arenaDepth, 10f, 36f);
            cfg.arena.smallMaxFighters = Mathf.Clamp(cfg.arena.smallMaxFighters, 0, 8);
            cfg.arena.smallArenaWidth = Mathf.Clamp(cfg.arena.smallArenaWidth, 14f, 52f);
            cfg.arena.smallArenaDepth = Mathf.Clamp(cfg.arena.smallArenaDepth, 10f, 36f);
            cfg.arena.pillarCount = Mathf.Clamp(cfg.arena.pillarCount, 0, 3);
            cfg.arena.wallCount = Mathf.Clamp(cfg.arena.wallCount, 0, 4);
            cfg.arena.destructibleCrateCount = Mathf.Clamp(cfg.arena.destructibleCrateCount, 0, 14);
            cfg.arena.trapCount = Mathf.Clamp(cfg.arena.trapCount, 0, 3);
            cfg.arena.fighterScale = Mathf.Clamp(cfg.arena.fighterScale, 0.45f, 1.4f);
            cfg.arena.cameraTiltDegrees = Mathf.Clamp(cfg.arena.cameraTiltDegrees, 35f, 80f);
            cfg.arena.cameraZoomPadding = Mathf.Clamp(cfg.arena.cameraZoomPadding, 0f, 20f);
            cfg.arena.winnerZoomDistance = Mathf.Clamp(cfg.arena.winnerZoomDistance, 6f, 40f);

            cfg.online.updatesPerSecond = Mathf.Clamp(cfg.online.updatesPerSecond, 10, 60);
            cfg.online.smoothingMs = Mathf.Clamp(cfg.online.smoothingMs, 0, 500);

            cfg.visuals.effectStepsPerSecond = Mathf.Clamp(cfg.visuals.effectStepsPerSecond, 0, 60);
            cfg.visuals.effectTileMeters = Mathf.Clamp(cfg.visuals.effectTileMeters, 0.05f, 0.5f);

            // Far beyond what Tuning offers. They only stop a damaged file from throwing fighters out of the arena, or waiting forever.
            cfg.match.suddenDeathShrinkSpeed = Mathf.Clamp(cfg.match.suddenDeathShrinkSpeed, 0.1f, 50f);
            cfg.match.roundStartCountdown = Mathf.Clamp(cfg.match.roundStartCountdown, 0f, 30f);
            cfg.match.battleTitleSeconds = Mathf.Clamp(cfg.match.battleTitleSeconds, 0f, 30f);
            cfg.match.roundEndDelay = Mathf.Clamp(cfg.match.roundEndDelay, 0f, 30f);
            cfg.match.hitStopDuration = Mathf.Clamp(cfg.match.hitStopDuration, 0f, 1f);
            cfg.match.screenShakeIntensity = Mathf.Clamp(cfg.match.screenShakeIntensity, 0f, 5f);
            cfg.movement.acceleration = Mathf.Clamp(cfg.movement.acceleration, 1f, 500f);
            cfg.movement.dashDuration = Mathf.Clamp(cfg.movement.dashDuration, 0.02f, 1f);
            cfg.movement.dashInvulnDuration = Mathf.Clamp(cfg.movement.dashInvulnDuration, 0f, 5f);
            cfg.movement.knockbackForce = Mathf.Clamp(cfg.movement.knockbackForce, 0f, 40f);
            cfg.combat.hitInvulnDuration = Mathf.Clamp(cfg.combat.hitInvulnDuration, 0f, 5f);
            cfg.combat.meleeArcDegrees = Mathf.Clamp(cfg.combat.meleeArcDegrees, 10f, 360f);
            cfg.combat.meleeLungeDistance = Mathf.Clamp(cfg.combat.meleeLungeDistance, 0f, 10f);
            cfg.combat.arrowMaxChargeTime = Mathf.Clamp(cfg.combat.arrowMaxChargeTime, 0.05f, 10f);
            cfg.combat.arrowCooldown = Mathf.Clamp(cfg.combat.arrowCooldown, 0.05f, 30f);
            cfg.combat.fireballCooldown = Mathf.Clamp(cfg.combat.fireballCooldown, 0.05f, 30f);
            cfg.combat.soulBoltCooldown = Mathf.Clamp(cfg.combat.soulBoltCooldown, 0.05f, 30f);
            cfg.combat.arrowRange = Mathf.Clamp(cfg.combat.arrowRange, 1f, 100f);
            cfg.combat.fireballRange = Mathf.Clamp(cfg.combat.fireballRange, 1f, 100f);
            cfg.combat.soulBoltRange = Mathf.Clamp(cfg.combat.soulBoltRange, 1f, 100f);
            cfg.combat.fireballSplashRadius = Mathf.Clamp(cfg.combat.fireballSplashRadius, 0f, 20f);
            cfg.combat.soulBoltTurnRate = Mathf.Clamp(cfg.combat.soulBoltTurnRate, 0f, 50f);
            cfg.relics.footReach = Mathf.Clamp(cfg.relics.footReach, 0f, 20f);
            cfg.relics.angelRange = Mathf.Clamp(cfg.relics.angelRange, 0f, 100f);
            foreach (ClassId id in Enum.GetValues(typeof(ClassId)))
            {
                var hero = cfg.GetClassTuning(id);
                hero.moveSpeedMultiplier = Mathf.Clamp(hero.moveSpeedMultiplier, 0.1f, 4f);
                hero.attackSpeedMultiplier = Mathf.Clamp(hero.attackSpeedMultiplier, 0.1f, 10f);
                hero.abilityCooldown = Mathf.Clamp(hero.abilityCooldown, 0.1f, 60f);
                hero.abilityDuration = Mathf.Clamp(hero.abilityDuration, 0f, 60f);
                hero.abilityRadius = Mathf.Clamp(hero.abilityRadius, 0.1f, 60f);
                hero.abilityPower = Mathf.Clamp(hero.abilityPower, 0f, 10f);
                hero.startingShieldCharges = Mathf.Clamp(hero.startingShieldCharges, 0, 20);
            }

            cfg.title.introSeconds = Mathf.Clamp(cfg.title.introSeconds, 0f, 10f);
            cfg.title.promptPulseSeconds = Mathf.Clamp(cfg.title.promptPulseSeconds, 0.5f, 5f);
            cfg.title.fadeSeconds = Mathf.Clamp(cfg.title.fadeSeconds, 0.1f, 3f);
        }

        /// <summary>A damaged file can hold NaN or Infinity, and clamping lets NaN through. Those go back to the usual number.</summary>
        private static void ReplaceBrokenNumbers(object section, object usual)
        {
            foreach (var field in section.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object value = field.GetValue(section);
                if (value is float number)
                {
                    if (float.IsNaN(number) || float.IsInfinity(number)) field.SetValue(section, field.GetValue(usual));
                }
                else if (value != null && field.FieldType.IsClass && field.FieldType != typeof(string)) ReplaceBrokenNumbers(value, field.GetValue(usual));
            }
        }

        public static List<SliderDescriptor> BuildSliderDescriptors()
        {
            var list = new List<SliderDescriptor>
            {
                // Match
                new SliderDescriptor { Category = "Match", Label = "Game Pace Scale", Min = 0.4f, Max = 1.3f, Getter = c => c.match.gamePaceScale, Setter = (c, v) => c.match.gamePaceScale = v },
                new SliderDescriptor { Category = "Match", Label = "Points To Win", Min = 1, Max = 10, WholeNumbers = true, Getter = c => c.match.pointsToWin, Setter = (c, v) => c.match.pointsToWin = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Match", Label = "Round Time (s)", Min = 20, Max = 120, WholeNumbers = true, Getter = c => c.match.roundTimeSeconds, Setter = (c, v) => c.match.roundTimeSeconds = v },
                new SliderDescriptor { Category = "Match", Label = "Bots on startup", Min = 0, Max = 7, WholeNumbers = true, Getter = c => c.match.botCount, Setter = (c, v) => c.match.botCount = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Match", Label = "Bot Difficulty", Min = 0.1f, Max = 1.0f, Getter = c => c.match.botDifficulty, Setter = (c, v) => c.match.botDifficulty = v },
                new SliderDescriptor { Category = "Match", Label = "Team Mode", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.teamMode ? 1f : 0f, Setter = (c, v) => c.match.teamMode = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Friendly Fire (Teams)", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.friendlyFire ? 1f : 0f, Setter = (c, v) => c.match.friendlyFire = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Relic Shrines Enabled", Min = 0, Max = 1, WholeNumbers = true, IsToggle = true, Getter = c => c.match.enableRelicShrines ? 1f : 0f, Setter = (c, v) => c.match.enableRelicShrines = v > 0.5f },
                new SliderDescriptor { Category = "Match", Label = "Shrine Spawn Interval (s)", Min = 4f, Max = 25f, Getter = c => c.match.shrineSpawnInterval, Setter = (c, v) => c.match.shrineSpawnInterval = v },
                new SliderDescriptor { Category = "Match", Label = "Hit-Stop (s)", Min = 0f, Max = 0.15f, Getter = c => c.match.hitStopDuration, Setter = (c, v) => c.match.hitStopDuration = v },
                new SliderDescriptor { Category = "Match", Label = "Final Kill Slow-Mo", Min = 0.15f, Max = 1.0f, Getter = c => c.match.finalKillSlowMoScale, Setter = (c, v) => c.match.finalKillSlowMoScale = v },

                // Movement
                new SliderDescriptor { Category = "Movement", Label = "Base Move Speed", Min = 4f, Max = 14f, Getter = c => c.movement.baseMoveSpeed, Setter = (c, v) => c.movement.baseMoveSpeed = v },
                new SliderDescriptor { Category = "Movement", Label = "Leap Speed", Min = 6f, Max = 32f, Getter = c => c.movement.dashSpeed, Setter = (c, v) => c.movement.dashSpeed = v },
                new SliderDescriptor { Category = "Movement", Label = "Leap Duration (s)", Min = 0.08f, Max = 0.35f, Getter = c => c.movement.dashDuration, Setter = (c, v) => c.movement.dashDuration = v },
                new SliderDescriptor { Category = "Movement", Label = "Leap Recovery (s)", Min = 0f, Max = 3f, Getter = c => c.movement.dashRecoveryDelay, Setter = (c, v) => c.movement.dashRecoveryDelay = v },

                // Combat
                new SliderDescriptor { Category = "Combat", Label = "Fighter Max HP", Min = 1, Max = 12, WholeNumbers = true, Getter = c => c.combat.fighterMaxHealth, Setter = (c, v) => c.combat.fighterMaxHealth = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Combat", Label = "Melee Reach", Min = 1.6f, Max = 4.0f, Getter = c => c.combat.meleeRange, Setter = (c, v) => c.combat.meleeRange = v },
                new SliderDescriptor { Category = "Combat", Label = "Melee Cooldown (s)", Min = 0.25f, Max = 1.2f, Getter = c => c.combat.meleeCooldown, Setter = (c, v) => c.combat.meleeCooldown = v },
                new SliderDescriptor { Category = "Combat", Label = "Arrow Max Speed", Min = 14f, Max = 40f, Getter = c => c.combat.arrowMaxSpeed, Setter = (c, v) => c.combat.arrowMaxSpeed = v },
                new SliderDescriptor { Category = "Combat", Label = "Fireball Speed", Min = 8f, Max = 26f, Getter = c => c.combat.fireballSpeed, Setter = (c, v) => c.combat.fireballSpeed = v },
                new SliderDescriptor { Category = "Combat", Label = "Fireball Splash Radius", Min = 1.0f, Max = 3.8f, Getter = c => c.combat.fireballSplashRadius, Setter = (c, v) => c.combat.fireballSplashRadius = v },
                new SliderDescriptor { Category = "Combat", Label = "Soul Bolt Speed", Min = 8f, Max = 24f, Getter = c => c.combat.soulBoltSpeed, Setter = (c, v) => c.combat.soulBoltSpeed = v },
                new SliderDescriptor { Category = "Combat", Label = "Soul Bolt Curve/Homing", Min = 0f, Max = 6f, Getter = c => c.combat.soulBoltTurnRate, Setter = (c, v) => c.combat.soulBoltTurnRate = v },

                // Arena
                new SliderDescriptor { Category = "Arena", Label = "Arena Map (0=Rot,1-14)", Min = 0, Max = ArenaThemeBlueprints.Count, WholeNumbers = true, Getter = c => c.arena.arenaPreset, Setter = (c, v) => c.arena.arenaPreset = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Arena Width", Min = 16f, Max = 48f, WholeNumbers = true, Getter = c => c.arena.arenaWidth, Setter = (c, v) => c.arena.arenaWidth = v },
                new SliderDescriptor { Category = "Arena", Label = "Arena Depth", Min = 12f, Max = 32f, WholeNumbers = true, Getter = c => c.arena.arenaDepth, Setter = (c, v) => c.arena.arenaDepth = v },
                new SliderDescriptor { Category = "Arena", Label = "Small Arena Up To (fighters)", Min = 0, Max = 8, WholeNumbers = true, Getter = c => c.arena.smallMaxFighters, Setter = (c, v) => c.arena.smallMaxFighters = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Small Arena Width", Min = 16f, Max = 48f, WholeNumbers = true, Getter = c => c.arena.smallArenaWidth, Setter = (c, v) => c.arena.smallArenaWidth = v },
                new SliderDescriptor { Category = "Arena", Label = "Small Arena Depth", Min = 12f, Max = 32f, WholeNumbers = true, Getter = c => c.arena.smallArenaDepth, Setter = (c, v) => c.arena.smallArenaDepth = v },
                new SliderDescriptor { Category = "Arena", Label = "Fighter Scale", Min = 0.5f, Max = 1.25f, Getter = c => c.arena.fighterScale, Setter = (c, v) => c.arena.fighterScale = v },
                new SliderDescriptor { Category = "Arena", Label = "Camera Zoom Padding", Min = 0f, Max = 16f, Getter = c => c.arena.cameraZoomPadding, Setter = (c, v) => c.arena.cameraZoomPadding = v },
                new SliderDescriptor { Category = "Arena", Label = "Camera Tilt (deg)", Min = 40f, Max = 75f, WholeNumbers = true, Getter = c => c.arena.cameraTiltDegrees, Setter = (c, v) => c.arena.cameraTiltDegrees = v },
                new SliderDescriptor { Category = "Arena", Label = "Pillar Count", Min = 0, Max = 3, WholeNumbers = true, Getter = c => c.arena.pillarCount, Setter = (c, v) => c.arena.pillarCount = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Breakable Walls", Min = 0, Max = 4, WholeNumbers = true, Getter = c => c.arena.wallCount, Setter = (c, v) => c.arena.wallCount = Mathf.RoundToInt(v) },
                new SliderDescriptor { Category = "Arena", Label = "Destructible Crates", Min = 0, Max = 12, WholeNumbers = true, Getter = c => c.arena.destructibleCrateCount, Setter = (c, v) => c.arena.destructibleCrateCount = Mathf.RoundToInt(v) },
            };

            AddClassSliders(list, "Templar", c => c.classes.templar);
            AddClassSliders(list, "Ranger", c => c.classes.ranger);
            AddClassSliders(list, "Necromancer", c => c.classes.necromancer);
            AddClassSliders(list, "Pyromancer", c => c.classes.pyromancer);
            AddClassSliders(list, "Bandit", c => c.classes.bandit);
            AddClassSliders(list, "Dwarf", c => c.classes.warlord);
            AddClassSliders(list, "Witch", c => c.classes.witch);
            AddClassSliders(list, "Priest", c => c.classes.priest);

            return list;
        }

        private static void AddClassSliders(List<SliderDescriptor> list, string name, Func<GameConfigData, ClassTuning> pick)
        {
            string cat = $"Class: {name}";
            list.Add(new SliderDescriptor { Category = cat, Label = "Move Speed Mult", Min = 0.7f, Max = 1.4f, Getter = c => pick(c).moveSpeedMultiplier, Setter = (c, v) => pick(c).moveSpeedMultiplier = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Attack Speed Mult", Min = 0.7f, Max = 1.5f, Getter = c => pick(c).attackSpeedMultiplier, Setter = (c, v) => pick(c).attackSpeedMultiplier = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Cooldown (s)", Min = 1.5f, Max = 12f, Getter = c => pick(c).abilityCooldown, Setter = (c, v) => pick(c).abilityCooldown = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Duration (s)", Min = 0.5f, Max = 6f, Getter = c => pick(c).abilityDuration, Setter = (c, v) => pick(c).abilityDuration = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Radius / Range", Min = 1.0f, Max = 24.0f, Getter = c => pick(c).abilityRadius, Setter = (c, v) => pick(c).abilityRadius = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Ability Power", Min = 0.2f, Max = 2.5f, Getter = c => pick(c).abilityPower, Setter = (c, v) => pick(c).abilityPower = v });
            list.Add(new SliderDescriptor { Category = cat, Label = "Starting Ward Charges", Min = 0, Max = 2, WholeNumbers = true, Getter = c => pick(c).startingShieldCharges, Setter = (c, v) => pick(c).startingShieldCharges = Mathf.RoundToInt(v) });
        }
    }
}
