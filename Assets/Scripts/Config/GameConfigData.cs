using System;

namespace RelicRumble.Config
{
    public enum ClassId
    {
        Templar = 0,
        Ranger = 1,
        Necromancer = 2,
        Pyromancer = 3,
        Bandit = 4,
        Warlord = 5,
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

    [Serializable]
    public class GameConfigData
    {
        public int configVersion = 10;
        public MatchConfig match = new MatchConfig();
        public MovementConfig movement = new MovementConfig();
        public CombatConfig combat = new CombatConfig();
        public RelicsConfig relics = new RelicsConfig();
        public ArenaConfig arena = new ArenaConfig();
        public TitleConfig title = new TitleConfig();
        public OnlineConfig online = new OnlineConfig();
        public VisualsConfig visuals = new VisualsConfig();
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
                case ClassId.Warlord: return classes.warlord;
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
                displayName = "Templar",
                title = "Oathbound Paladin",
                weaponName = "Radiant Greatsword",
                abilityName = "Aegis Slam",
                abilityDescription = "4.0m golden shockwave blasts foes (1 dmg), reflects projectiles, & grants 3.2s shield + haste.",
                moveSpeedMultiplier = 0.9f,
                attackSpeedMultiplier = 0.8f,
                abilityCooldown = 7,
                abilityDuration = 3.2f,
                abilityRadius = 4.0f,
                abilityPower = 1.4f,
                startingShieldCharges = 0
            };

            cfg.classes.ranger = new ClassTuning
            {
                displayName = "Ranger",
                title = "Sylvan Marksman",
                weaponName = "Recurve Longbow",
                abilityName = "Hunter's Volley",
                abilityDescription = "Fires a 5-arrow piercing fan (center 2 dmg, outer 1 dmg) & hops backward to safety.",
                moveSpeedMultiplier = 1.14f,
                attackSpeedMultiplier = 1.4f,
                abilityCooldown = 3.0f,
                abilityDuration = 1.0f,
                abilityRadius = 18.0f,
                abilityPower = 1.0f,
                startingShieldCharges = 0
            };

            cfg.classes.necromancer = new ClassTuning
            {
                displayName = "Necromancer",
                title = "Gravelord",
                weaponName = "Bone Reaper Scythe",
                abilityName = "Soul Blink",
                abilityDescription = "Teleports through walls, drops a 2-dmg Wraith Bomb, & blasts/slows foes on arrival.",
                moveSpeedMultiplier = 0.98f,
                attackSpeedMultiplier = 1.0f,
                abilityCooldown = 4.5f,
                abilityDuration = 2.2f,
                abilityRadius = 7.5f,
                abilityPower = 1.0f,
                startingShieldCharges = 0
            };

            cfg.classes.pyromancer = new ClassTuning
            {
                displayName = "Pyromancer",
                title = "Ember Witch",
                weaponName = "Phoenix Flame Staff",
                abilityName = "Cinder Nova",
                abilityDescription = "4.8m inferno blast deals 2 dmg + heavy knockback & scatters 6 blazing fire pools.",
                moveSpeedMultiplier = 0.99f,
                attackSpeedMultiplier = 0.96f,
                abilityCooldown = 5.0f,
                abilityDuration = 3.6f,
                abilityRadius = 4.8f,
                abilityPower = 1.35f,
                startingShieldCharges = 0
            };

            cfg.classes.bandit = new ClassTuning
            {
                displayName = "Bandit",
                title = "Highwayman",
                weaponName = "Twin Steel Daggers",
                abilityName = "Smoke Bomb",
                abilityDescription = "Vanish, slow nearby foes and gain 48% speed. Strike from stealth for 5 damage.",
                moveSpeedMultiplier = 1.0f,
                attackSpeedMultiplier = 0.85f,
                abilityCooldown = 8.0f,
                abilityDuration = 2.0f,
                abilityRadius = 2.8f,
                abilityPower = 1,
                startingShieldCharges = 0
            };

            cfg.classes.warlord = new ClassTuning
            {
                displayName = "Dwarf",
                title = "Breaker of the Forge",
                weaponName = "Basalt Maul",
                abilityName = "Fault Line",
                abilityDescription = "Crack the ground ahead for 2 damage and knock rivals back.",
                moveSpeedMultiplier = 0.91f,
                attackSpeedMultiplier = 0.85f,
                abilityCooldown = 5.5f,
                abilityDuration = 1.3f,
                abilityRadius = 7,
                abilityPower = 1.25f,
                startingShieldCharges = 0
            };

            cfg.classes.witch = new ClassTuning
            {
                displayName = "Witch",
                title = "Frostweaver",
                weaponName = "Crescent Staff",
                abilityName = "Winter Hex",
                abilityDescription = "Pull nearby rivals together ahead of you for 2 damage and slow them.",
                moveSpeedMultiplier = 1.1f,
                attackSpeedMultiplier = 1.3f,
                abilityCooldown = 3.6f,
                abilityDuration = 1.55f,
                abilityRadius = 4,
                abilityPower = 1.1f,
                startingShieldCharges = 0
            };

            cfg.classes.priest = new ClassTuning
            {
                displayName = "Priest",
                title = "Dawnkeeper",
                weaponName = "Sunburst Mace",
                abilityName = "Holy Volley",
                abilityDescription = "Cast seven bolts of light for 1 damage each and gain a burst of speed.",
                moveSpeedMultiplier = 1.03f,
                attackSpeedMultiplier = 0.97f,
                abilityCooldown = 5.2f,
                abilityDuration = 1.45f,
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
            cfg.match.roundTimeSeconds = 25f;
            cfg.match.gamePaceScale = 0.95f;
            cfg.match.enableRelicShrines = true;
            cfg.match.shrineSpawnInterval = 6.5f;
            cfg.movement.baseMoveSpeed = 8.8f;
            cfg.movement.dashSpeed = 14f;
            cfg.movement.dashRecoveryDelay = 0.3f;
            cfg.combat.arrowMaxSpeed = 30f;
            cfg.combat.fireballSpeed = 18f;
            cfg.combat.soulBoltSpeed = 16f;
            cfg.classes.templar.abilityCooldown = 4.8f;
            cfg.classes.ranger.abilityCooldown = 2.1f;
            cfg.classes.necromancer.abilityCooldown = 2.5f;
            cfg.classes.pyromancer.abilityCooldown = 3.0f;
            cfg.classes.bandit.abilityCooldown = 4.4f;
            cfg.classes.witch.abilityCooldown = 2.2f;
            cfg.classes.warlord.abilityCooldown = 3.5f;
            cfg.classes.priest.abilityCooldown = 3.2f;
            return cfg;
        }

        public static GameConfigData CreateTacticalDuelPreset()
        {
            var cfg = CreateDefault();
            cfg.match.pointsToWin = 5;
            cfg.match.gamePaceScale = 0.68f;
            cfg.match.enableRelicShrines = false;
            cfg.movement.baseMoveSpeed = 6.2f;
            cfg.movement.dashRecoveryDelay = 0.675f;
            return cfg;
        }
    }

    [Serializable]
    public class MatchConfig
    {
        public int pointsToWin = 5;
        public float roundTimeSeconds = 30f;
        public float suddenDeathShrinkSpeed = 1f;
        public float entranceSeconds = 7f; // The walk over the drawbridge before round 1. 0 turns it off.
        public float roundStartCountdown = 3f;
        public float battleTitleSeconds = 1.2f; // Over the start of each round. 0 turns it and its horns off.
        public float roundEndDelay = 3.4f; // From the last knockout to the scores. The fade is its last part.
        public float roundFadeSeconds = 0.5f; // To black before the scores, and again as long to show them. 0 turns it off.
        public float hitStopDuration = 0.065f;
        public float screenShakeIntensity = 0.45f;
        public int botCount = 0;
        public float botDifficulty = 0.55f;
        public bool teamMode = false;
        public bool friendlyFire = false;
        public bool enableRelicShrines = true;
        public float shrineSpawnInterval = 10f;
        public float finalKillSlowMoScale = 0.25f;
        public float finalKillSlowMoDuration = 0.55f;
        public float winnerZoomSeconds = 0.6f; // How long the camera takes to reach the winner, after the slow motion. 0 turns it off.
        public float gamePaceScale = 0.72f;
    }

    [Serializable]
    public class MovementConfig
    {
        public float baseMoveSpeed = 6.8f;
        public float acceleration = 44f;
        // The fast start of a leap. With braking it covers 3.3 m, half of what the old dash did.
        public float dashSpeed = 10.9f;
        public float dashDuration = 0.18f;
        [UnityEngine.Serialization.FormerlySerializedAs("dashCooldown")]
        public float dashRecoveryDelay = 0.5f;
        public float dashInvulnDuration = 0.2f;
        public float knockbackForce = 10f;
    }

    [Serializable]
    public class CombatConfig
    {
        public int fighterMaxHealth = 10;
        public float hitInvulnDuration = 0.42f;

        // Melee strike tuning
        public float hitMargin = 0.2f; // Every attack also hits this far outside its shape.
        public float meleeRange = 2.55f;
        public float meleeCooldown = 0.52f;
        public float meleeArcDegrees = 135f;
        public float meleeLungeDistance = 1.45f;

        // Ranger Longbow Arrow tuning
        public float arrowMinSpeed = 16f;
        public float arrowMaxSpeed = 26f;
        public float arrowMaxChargeTime = 0.5f;
        public float arrowCooldown = 0.45f;
        public float arrowRange = 22f;

        // Pyromancer Fireball tuning
        public float fireballSpeed = 13.5f;
        public float fireballCooldown = 0.58f;
        public float fireballSplashRadius = 2f;
        public float fireballRange = 19f;

        // Necromancer Soul Bolt tuning
        public float soulBoltSpeed = 12f;
        public float soulBoltCooldown = 0.5f;
        public float soulBoltTurnRate = 2.6f;
        public float soulBoltRange = 20f;
    }

    /// <summary>What each relic does. The texts players read name none of these numbers.</summary>
    [Serializable]
    public class RelicsConfig
    {
        public float armDistance = 3f; // Hits throw rivals this many times as far.
        public float phialSeconds = 2f; // A hit heals 1, but not more often than this.
        public int thornDamage = 1;
        public int skullHealth = 3; // What is left after the knockout it prevents.
        public int footDamage = 2;
        public float footReach = 1.5f; // From the middle of the fighter. Two of them touch at 1.04.
        public float angelSeconds = 5f;
        public float angelRange = 6f;
        public int angelDamage = 1;
    }

    [Serializable]
    public class ArenaConfig
    {
        public int arenaPreset = 0;
        public float arenaWidth = 47f;
        public float arenaDepth = 30f;
        // Matches with this many fighters or fewer, bots included, use the small size. 0 turns it off.
        public int smallMaxFighters = 4;
        public float smallArenaWidth = 34f;
        public float smallArenaDepth = 22f;
        public int pillarCount = 3; // One fewer in a small arena.
        public int wallCount = 4; // Two at most in a small arena.
        public int destructibleCrateCount = 8;
        public int trapCount = 3; // In the arenas that have spike traps. Two at most in a small arena.
        public float fighterScale = 0.86f;
        public float cameraTiltDegrees = 58f;
        public float cameraZoomPadding = 6f;
        public float winnerZoomDistance = 14f; // The usual view is 38 to 49 m away.
    }

    [Serializable]
    public class TitleConfig
    {
        public float introSeconds = 2.5f;
        public float promptPulseSeconds = 1.6f;
        public float fadeSeconds = 0.8f; // Screen and music
    }

    [Serializable]
    public class OnlineConfig
    {
        public int updatesPerSecond = 30;
        public int smoothingMs = 100; // Guests see the fight this much late, so uneven connections look smooth.
    }

    [Serializable]
    public class VisualsConfig
    {
        public int effectStepsPerSecond = 12; // Effects are drawn in steps, like a flip book. 0 is smooth.
        public float effectTileMeters = 0.15f;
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
        public ClassTuning warlord;
        public ClassTuning witch;
        public ClassTuning priest;
    }

    [Serializable]
    public class ClassTuning
    {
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
