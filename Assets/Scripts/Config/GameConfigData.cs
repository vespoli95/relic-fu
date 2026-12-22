using System;
using UnityEngine;

namespace RelicFu.Config
{
    public enum ClassId
    {
        Templar = 0,
        Ranger = 1,
        Necromancer = 2,
        Pyromancer = 3,
        Bandit = 4,
        // ID 5 is reserved for the browser Warlord.
        Witch = 6,
        Priest = 7
    }

    public enum AttackArchetype
    {
        Melee = 0,
        RangedBow = 1,
        RangedFireball = 2,
        RangedSoulBolt = 3,
        RangedIce = 4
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
        public int configVersion = 4;
        public MatchConfig match = new MatchConfig();
        public MovementConfig movement = new MovementConfig();
        public CombatConfig combat = new CombatConfig();
        public ArenaConfig arena = new ArenaConfig();
        public AudioConfig audio = new AudioConfig();
        public ClassesConfig classes = new ClassesConfig();

        public ClassTuning GetClassTuning(ClassId id)
        {
            switch (id)
            {
                case ClassId.Templar: return classes.templar;
                case ClassId.Ranger: return classes.ranger;
                case ClassId.Necromancer: return classes.necromancer;
                case ClassId.Pyromancer: return classes.pyromancer;
                case ClassId.Bandit: return classes.bandit;
                case ClassId.Witch: return classes.witch;
                case ClassId.Priest: return classes.priest;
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
                weaponName = "Radiant Greatsword",
                abilityName = "Aegis Ward",
                abilityDescription = "Summons 4 orbiting golden shields that block 1 hit and reflect enemy projectiles.",
                moveSpeedMultiplier = 0.90f,
                attackSpeedMultiplier = 0.88f,
                abilityCooldown = 6.5f,
                abilityDuration = 1.9f,
                abilityRadius = 2.1f,
                abilityPower = 1.20f,
                startingShieldCharges = 0
            };

            cfg.classes.ranger = new ClassTuning
            {
                enabled = true,
                displayName = "Ranger",
                title = "Sylvan Marksman",
                weaponName = "Recurve Longbow",
                abilityName = "Hunter's Volley",
                abilityDescription = "Looses a wide fan of 3 emerald arrows simultaneously to zone and punish rivals.",
                moveSpeedMultiplier = 1.03f,
                attackSpeedMultiplier = 1.05f,
                abilityCooldown = 4.2f,
                abilityDuration = 1.0f,
                abilityRadius = 16.0f,
                abilityPower = 1.0f,
                startingShieldCharges = 0
            };

            cfg.classes.necromancer = new ClassTuning
            {
                enabled = true,
                displayName = "Necromancer",
                title = "Gravelord",
                weaponName = "Bone Reaper Scythe",
                abilityName = "Soul Blink",
                abilityDescription = "Teleports toward your cursor through pillars and moats, leaving a spectral decoy behind.",
                moveSpeedMultiplier = 0.98f,
                attackSpeedMultiplier = 1.0f,
                abilityCooldown = 4.0f,
                abilityDuration = 2.0f,
                abilityRadius = 6.2f,
                abilityPower = 1.0f,
                startingShieldCharges = 0
            };

            cfg.classes.pyromancer = new ClassTuning
            {
                enabled = true,
                displayName = "Pyromancer",
                title = "Ember Witch",
                weaponName = "Phoenix Flame Staff",
                abilityName = "Cinder Nova",
                abilityDescription = "Erupts a blazing ring of fire around you (2 dmg) and scatters burning ember pools.",
                moveSpeedMultiplier = 0.99f,
                attackSpeedMultiplier = 0.96f,
                abilityCooldown = 4.8f,
                abilityDuration = 2.8f,
                abilityRadius = 3.6f,
                abilityPower = 1.25f,
                startingShieldCharges = 0
            };

            cfg.classes.bandit = new ClassTuning
            {
                enabled = true,
                displayName = "Bandit",
                title = "Highwayman",
                weaponName = "Twin Steel Daggers",
                abilityName = "Smoke Bomb",
                abilityDescription = "Vanish, slow nearby foes and gain 48% speed. Strike from stealth for a one-hit KO.",
                moveSpeedMultiplier = 1.1f,
                attackSpeedMultiplier = 1.18f,
                abilityCooldown = 4.8f,
                abilityDuration = 3.0f,
                abilityRadius = 2.8f,
                abilityPower = 1,
                startingShieldCharges = 0
            };

            cfg.classes.witch = new ClassTuning
            {
                enabled = true,
                displayName = "Witch",
                title = "Frostweaver",
                weaponName = "Crescent Staff",
                abilityName = "Winter Hex",
                abilityDescription = "Pull nearby rivals together ahead of you for 1 damage and slow them.",
                moveSpeedMultiplier = 1.0f,
                attackSpeedMultiplier = 1.06f,
                abilityCooldown = 5,
                abilityDuration = 1.55f,
                abilityRadius = 4,
                abilityPower = 1.1f,
                startingShieldCharges = 0
            };

            cfg.classes.priest = new ClassTuning
            {
                enabled = true,
                displayName = "Priest",
                title = "Dawnkeeper",
                weaponName = "Sunburst Mace",
                abilityName = "Holy Volley",
                abilityDescription = "Cast seven bolts of light for 1 damage each and gain a burst of speed.",
                moveSpeedMultiplier = 1.08f,
                attackSpeedMultiplier = 1.13f,
                abilityCooldown = 4.6f,
                abilityDuration = 1.65f,
                abilityRadius = 8,
                abilityPower = 1,
                startingShieldCharges = 0
            };

            return cfg;
        }

        public static GameConfigData CreateHyperChaosPreset()
        {
            var cfg = CreateDefault();
            cfg.match.pointsToWin = 7;
            cfg.match.roundTimeSeconds = 50f;
            cfg.match.gamePaceScale = 0.95f;
            cfg.match.enableRelicShrines = true;
            cfg.match.shrineSpawnInterval = 6.5f;
            cfg.movement.baseMoveSpeed = 8.8f;
            cfg.movement.dashSpeed = 22f;
            cfg.movement.dashCooldown = 0.6f;
            cfg.combat.arrowMaxSpeed = 30f;
            cfg.combat.fireballSpeed = 18f;
            cfg.combat.soulBoltSpeed = 16f;
            cfg.classes.templar.abilityCooldown = 3.8f;
            cfg.classes.ranger.abilityCooldown = 2.6f;
            cfg.classes.necromancer.abilityCooldown = 2.5f;
            cfg.classes.pyromancer.abilityCooldown = 3.0f;
            cfg.classes.bandit.abilityCooldown = 3.0f;
            cfg.classes.witch.abilityCooldown = 3.0f;
            cfg.classes.priest.abilityCooldown = 2.8f;
            return cfg;
        }

        public static GameConfigData CreateTacticalDuelPreset()
        {
            var cfg = CreateDefault();
            cfg.match.pointsToWin = 5;
            cfg.match.gamePaceScale = 0.68f;
            cfg.match.enableRelicShrines = false;
            cfg.movement.baseMoveSpeed = 6.2f;
            cfg.movement.dashCooldown = 1.35f;
            return cfg;
        }
    }

    [Serializable]
    public class MatchConfig
    {
        public int pointsToWin = 5;
        public float roundTimeSeconds = 75f;
        public float suddenDeathShrinkSpeed = 1.0f;
        public float roundStartCountdown = 2.0f;
        public float roundEndDelay = 2.2f;
        public float hitStopDuration = 0.065f;
        public float screenShakeIntensity = 0.45f;
        public int botCount = 3;
        public float botDifficulty = 0.25f;
        public bool teamMode = false;
        public bool friendlyFire = false;
        public bool enableRelicShrines = true;
        public float shrineSpawnInterval = 11.0f;
        public float finalKillSlowMoScale = 0.25f;
        public float finalKillSlowMoDuration = 0.55f;
        public bool devUnkillablePlayer = true;
        public float gamePaceScale = 0.72f;
    }

    [Serializable]
    public class MovementConfig
    {
        public float baseMoveSpeed = 6.8f;
        public float acceleration = 44.0f;
        public float dashSpeed = 17.5f;
        public float dashDuration = 0.18f;
        public float dashCooldown = 1.1f;
        public float dashInvulnDuration = 0.20f;
        public float knockbackForce = 10.0f;
    }

    [Serializable]
    public class CombatConfig
    {
        public int fighterMaxHealth = 3;
        public float hitInvulnDuration = 0.42f;

        // Melee strike tuning
        public float meleeRange = 2.55f;
        public float meleeCooldown = 0.52f;
        public float meleeArcDegrees = 135.0f;
        public float meleeLungeDistance = 1.45f;

        // Ranger Longbow Arrow tuning
        public float arrowMinSpeed = 16.0f;
        public float arrowMaxSpeed = 26.0f;
        public float arrowMaxChargeTime = 0.65f;
        public float arrowCooldown = 0.45f;
        public float arrowRange = 22.0f;

        // Pyromancer Fireball tuning
        public float fireballSpeed = 13.5f;
        public float fireballCooldown = 0.68f;
        public float fireballSplashRadius = 2.0f;
        public float fireballRange = 19.0f;

        // Necromancer Soul Bolt tuning
        public float soulBoltSpeed = 12.0f;
        public float soulBoltCooldown = 0.56f;
        public float soulBoltTurnRate = 2.6f;
        public float soulBoltRange = 20.0f;
    }

    [Serializable]
    public class ArenaConfig
    {
        public int arenaPreset = 0; // 0=Rotate, 1=Courtyard, 2=Moat Keep, 3=Portal Sanctum, 4=Bramble Ruin
        public float arenaWidth = 34.0f;
        public float arenaDepth = 22.0f;
        public int pillarCount = 8;
        public int destructibleCrateCount = 8;
        public float fighterScale = 0.72f;
        public float cameraTiltDegrees = 58.0f;
        public float cameraZoomPadding = 7.0f;
    }

    [Serializable]
    public class AudioConfig
    {
        public float masterVolume = 0.65f;
        public float musicVolume = 0.45f;
    }

    [Serializable]
    public class ClassesConfig
    {
        public ClassTuning templar = new ClassTuning();
        public ClassTuning ranger = new ClassTuning();
        public ClassTuning necromancer = new ClassTuning();
        public ClassTuning pyromancer = new ClassTuning();
        [UnityEngine.Serialization.FormerlySerializedAs("shadowblade")]
        public ClassTuning bandit;
        public ClassTuning witch;
        public ClassTuning priest;
    }

    [Serializable]
    public class ClassTuning
    {
        public bool enabled = true;
        public string displayName = "Hero";
        public string title = "Adventurer";
        public string weaponName = "Weapon";
        public string abilityName = "Skill";
        public string abilityDescription = "";
        public float moveSpeedMultiplier = 1.0f;
        public float attackSpeedMultiplier = 1.0f;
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
