using System;
using UnityEngine;

namespace RelicFu.Config
{
    public enum ClassId
    {
        Templar = 0,
        Druid = 1,
        Necromancer = 2,
        Pyromancer = 3,
        Shadowblade = 4
    }

    public enum ArenaPresetMode
    {
        RotateEveryRound = 0,
        SunstoneCourtyard = 1,
        SunkenMoatKeep = 2,
        ArcanePortalSanctum = 3,
        BrambleRuin = 4
    }

    [Serializable]
    public class GameConfigData
    {
        public int configVersion = 2;
        public MatchConfig match = new MatchConfig();
        public MovementConfig movement = new MovementConfig();
        public BoomerangConfig boomerang = new BoomerangConfig();
        public ArenaConfig arena = new ArenaConfig();
        public AudioConfig audio = new AudioConfig();
        public ClassesConfig classes = new ClassesConfig();

        public ClassTuning GetClassTuning(ClassId id)
        {
            switch (id)
            {
                case ClassId.Templar: return classes.templar;
                case ClassId.Druid: return classes.druid;
                case ClassId.Necromancer: return classes.necromancer;
                case ClassId.Pyromancer: return classes.pyromancer;
                case ClassId.Shadowblade: return classes.shadowblade;
                default: return classes.templar;
            }
        }

        public static GameConfigData CreateDefault()
        {
            var cfg = new GameConfigData();

            cfg.classes.templar = new ClassTuning
            {
                enabled = true,
                displayName = "Templar",
                title = "Oathbound Paladin",
                weaponName = "Sunforged Chakram",
                abilityName = "Aegis Ward",
                abilityDescription = "Summons a golden ward that blocks 1 hit and reflects boomerangs.",
                moveSpeedMultiplier = 0.94f,
                throwSpeedMultiplier = 1.0f,
                abilityCooldown = 5.0f,
                abilityDuration = 2.2f,
                abilityRadius = 2.6f,
                abilityPower = 1.35f,
                startingShieldCharges = 0
            };

            cfg.classes.druid = new ClassTuning
            {
                enabled = true,
                displayName = "Druid",
                title = "Thornweaver",
                weaponName = "Briar Sickle",
                abilityName = "Bramble Snare",
                abilityDescription = "Sprouts a ring of mystical thorns that slows and snares rivals.",
                moveSpeedMultiplier = 1.0f,
                throwSpeedMultiplier = 1.02f,
                abilityCooldown = 4.5f,
                abilityDuration = 3.5f,
                abilityRadius = 3.2f,
                abilityPower = 0.35f,
                startingShieldCharges = 0
            };

            cfg.classes.necromancer = new ClassTuning
            {
                enabled = true,
                displayName = "Necromancer",
                title = "Gravelord",
                weaponName = "Bone Scythe",
                abilityName = "Soul Blink",
                abilityDescription = "Teleports through obstacles (or toward your flying scythe) leaving a wraith decoy.",
                moveSpeedMultiplier = 0.98f,
                throwSpeedMultiplier = 1.04f,
                abilityCooldown = 4.0f,
                abilityDuration = 1.6f,
                abilityRadius = 5.2f,
                abilityPower = 1.0f,
                startingShieldCharges = 0
            };

            cfg.classes.pyromancer = new ClassTuning
            {
                enabled = true,
                displayName = "Pyromancer",
                title = "Ember Witch",
                weaponName = "Phoenix Glaive",
                abilityName = "Cinder Nova",
                abilityDescription = "Ignites your glaive and erupts an arcane ember burst around it.",
                moveSpeedMultiplier = 1.0f,
                throwSpeedMultiplier = 1.06f,
                abilityCooldown = 4.8f,
                abilityDuration = 2.6f,
                abilityRadius = 2.8f,
                abilityPower = 1.25f,
                startingShieldCharges = 0
            };

            cfg.classes.shadowblade = new ClassTuning
            {
                enabled = true,
                displayName = "Shadowblade",
                title = "Fae Assassin",
                weaponName = "Moonsteel Crescent",
                abilityName = "Veil of Mist",
                abilityDescription = "Vanishes into fae mist with burst speed; next throw strikes faster.",
                moveSpeedMultiplier = 1.08f,
                throwSpeedMultiplier = 1.05f,
                abilityCooldown = 5.2f,
                abilityDuration = 2.0f,
                abilityRadius = 1.5f,
                abilityPower = 1.4f,
                startingShieldCharges = 0
            };

            return cfg;
        }

        public static GameConfigData CreateHyperChaosPreset()
        {
            var cfg = CreateDefault();
            cfg.match.pointsToWin = 7;
            cfg.match.roundTimeSeconds = 40f;
            cfg.match.enableRelicShrines = true;
            cfg.match.shrineSpawnInterval = 6.5f;
            cfg.movement.baseMoveSpeed = 9.5f;
            cfg.movement.dashSpeed = 24f;
            cfg.movement.dashCooldown = 0.55f;
            cfg.boomerang.minThrowSpeed = 16f;
            cfg.boomerang.maxThrowSpeed = 32f;
            cfg.boomerang.recallSpeed = 32f;
            cfg.boomerang.maxBounces = 5;
            cfg.boomerang.curveStrength = 8.5f;
            cfg.classes.templar.abilityCooldown = 3.0f;
            cfg.classes.druid.abilityCooldown = 2.8f;
            cfg.classes.necromancer.abilityCooldown = 2.5f;
            cfg.classes.pyromancer.abilityCooldown = 3.0f;
            cfg.classes.shadowblade.abilityCooldown = 3.2f;
            return cfg;
        }

        public static GameConfigData CreateTacticalDuelPreset()
        {
            var cfg = CreateDefault();
            cfg.match.pointsToWin = 5;
            cfg.match.enableRelicShrines = false;
            cfg.movement.baseMoveSpeed = 6.4f;
            cfg.movement.dashCooldown = 1.35f;
            cfg.boomerang.maxBounces = 1;
            cfg.boomerang.curveStrength = 9.5f;
            cfg.boomerang.deflectWindowSeconds = 0.28f;
            return cfg;
        }
    }

    [Serializable]
    public class MatchConfig
    {
        public int pointsToWin = 5;
        public float roundTimeSeconds = 60f;
        public float suddenDeathShrinkSpeed = 1.15f;
        public float roundStartCountdown = 2.0f;
        public float roundEndDelay = 2.2f;
        public float hitStopDuration = 0.065f;
        public float screenShakeIntensity = 0.45f;
        public int botCount = 3;
        public float botDifficulty = 0.65f;
        public bool teamMode = false;
        public bool friendlyFire = false;
        public bool enableRelicShrines = true;
        public float shrineSpawnInterval = 11.0f;
        public float finalKillSlowMoScale = 0.25f;
        public float finalKillSlowMoDuration = 0.55f;
    }

    [Serializable]
    public class MovementConfig
    {
        public float baseMoveSpeed = 7.5f;
        public float acceleration = 48.0f;
        public float dashSpeed = 19.5f;
        public float dashDuration = 0.16f;
        public float dashCooldown = 0.95f;
        public float dashInvulnDuration = 0.18f;
        public float knockbackForce = 10.0f;
    }

    [Serializable]
    public class BoomerangConfig
    {
        public float minThrowSpeed = 12.0f;
        public float maxThrowSpeed = 25.0f;
        public float maxChargeTime = 0.55f;
        public float flightDuration = 0.62f;
        public float hoverDuration = 0.25f;
        public float recallSpeed = 24.0f;
        public float curveStrength = 6.5f;
        public float spinSpeed = 720.0f;
        public int maxBounces = 2;
        public float pickupRadius = 1.35f;
        public float meleeRange = 2.15f;
        public float meleeCooldown = 0.42f;
        public float meleeArcDegrees = 130.0f;
        public float deflectWindowSeconds = 0.22f;
    }

    [Serializable]
    public class ArenaConfig
    {
        public int arenaPreset = 0; // 0=Rotate, 1=Courtyard, 2=Moat Keep, 3=Portal Sanctum, 4=Bramble Ruin
        public float arenaWidth = 22.0f;
        public float arenaDepth = 14.0f;
        public int pillarCount = 6;
        public int destructibleCrateCount = 6;
        public float cameraTiltDegrees = 54.0f;
        public float cameraZoomPadding = 5.5f;
    }

    [Serializable]
    public class AudioConfig
    {
        public float masterVolume = 0.65f;
    }

    [Serializable]
    public class ClassesConfig
    {
        public ClassTuning templar = new ClassTuning();
        public ClassTuning druid = new ClassTuning();
        public ClassTuning necromancer = new ClassTuning();
        public ClassTuning pyromancer = new ClassTuning();
        public ClassTuning shadowblade = new ClassTuning();
    }

    [Serializable]
    public class ClassTuning
    {
        public bool enabled = true;
        public string displayName = "Hero";
        public string title = "Adventurer";
        public string weaponName = "Relic";
        public string abilityName = "Skill";
        public string abilityDescription = "";
        public float moveSpeedMultiplier = 1.0f;
        public float throwSpeedMultiplier = 1.0f;
        public float abilityCooldown = 5.0f;
        public float abilityDuration = 2.0f;
        public float abilityRadius = 2.5f;
        public float abilityPower = 1.0f;
        public int startingShieldCharges = 0;
    }

    public class SliderDescriptor
    {
        public string Category;
        public string Label;
        public float Min;
        public float Max;
        public bool WholeNumbers;
        public bool IsToggle;
        public Func<GameConfigData, float> Getter;
        public Action<GameConfigData, float> Setter;
    }
}
