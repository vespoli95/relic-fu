using System.Collections.Generic;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Classes
{
    public class ClassDefinition
    {
        public ClassId Id;
        public AttackArchetype Archetype;
        public bool IsMelee => Archetype == AttackArchetype.Melee;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public Color AccentColor;
        public string LoreBlurb;
        public string BasicAttackName;
        public string BasicAttackSummary;
        public string AbilityRoleTag;
        public string AbilityShortHint;

        public ClassTuning Tuning => ConfigManager.Current.GetClassTuning(Id);
    }

    public static class ClassCatalog
    {
        private static readonly List<ClassDefinition> _definitions = new List<ClassDefinition>
        {
            new ClassDefinition
            {
                Id = ClassId.Templar,
                Archetype = AttackArchetype.Melee,
                PrimaryColor = new Color(0.84f, 0.87f, 0.92f),
                SecondaryColor = new Color(0.18f, 0.30f, 0.56f),
                AccentColor = new Color(1.0f, 0.84f, 0.24f),
                LoreBlurb = "Sworn guardian of the Sun Citadel. Breaks through enemy lines with a greatsword and shield.",
                BasicAttackName = "Radiant Cleave",
                BasicAttackSummary = "MELEE: A wide greatsword swing deals 2 damage to each foe in front.",
                AbilityRoleTag = "SHOCKWAVE • SHIELD",
                AbilityShortHint = "4.0m golden slam blasts enemies (1 dmg), reflects projectiles, & grants 3.2s shield + haste."
            },
            new ClassDefinition
            {
                Id = ClassId.Ranger,
                Archetype = AttackArchetype.RangedBow,
                PrimaryColor = new Color(0.20f, 0.52f, 0.28f),
                SecondaryColor = new Color(0.42f, 0.28f, 0.16f),
                AccentColor = new Color(0.56f, 1.0f, 0.44f),
                LoreBlurb = "Eagle-eyed warden of the Elderwood. Draws deadly arrows from afar.",
                BasicAttackName = "Longbow Arrow",
                BasicAttackSummary = "RANGED BOW: Hold to draw — quick shot (1 dmg) or full draw (2 dmg!).",
                AbilityRoleTag = "5-ARROW BARRAGE",
                AbilityShortHint = "Fires 5 piercing arrows (center 2 dmg, outer 1 dmg) & hops backward to safety."
            },
            new ClassDefinition
            {
                Id = ClassId.Necromancer,
                Archetype = AttackArchetype.RangedSoulBolt,
                PrimaryColor = new Color(0.26f, 0.16f, 0.38f),
                SecondaryColor = new Color(0.14f, 0.12f, 0.18f),
                AccentColor = new Color(0.76f, 0.44f, 1.0f),
                LoreBlurb = "Sovereign of the Whispering Crypt. Unleashes curving soul bolts and blinks through stone.",
                BasicAttackName = "Soul Bolt",
                BasicAttackSummary = "RANGED HOMING: Fires a spectral bolt that curves toward rivals (1 dmg).",
                AbilityRoleTag = "BLINK • WRAITH BOMB",
                AbilityShortHint = "Teleports through walls, drops a 2-dmg Wraith Bomb & blasts/slows on arrival."
            },
            new ClassDefinition
            {
                Id = ClassId.Pyromancer,
                Archetype = AttackArchetype.RangedFireball,
                PrimaryColor = new Color(0.76f, 0.18f, 0.14f),
                SecondaryColor = new Color(0.22f, 0.13f, 0.14f),
                AccentColor = new Color(1.0f, 0.56f, 0.14f),
                LoreBlurb = "Acolyte of the Ashen Spire. Hurls explosive fireballs and scorches the courtyard.",
                BasicAttackName = "Fireball",
                BasicAttackSummary = "RANGED SPLASH: Hurls an explosive fireball that blasts an area (1 dmg).",
                AbilityRoleTag = "MEGA BLAST • FIRE",
                AbilityShortHint = "4.8m inferno ring deals 2 dmg + heavy knockback & scatters 6 blazing fire pools."
            },
            new ClassDefinition
            {
                Id = ClassId.Bandit,
                Archetype = AttackArchetype.Melee,
                PrimaryColor = new Color(.2f, .34f, .64f),
                SecondaryColor = new Color(.12f, .16f, .26f),
                AccentColor = new Color(.3f, .96f, 1f),
                LoreBlurb = "A rooftop thief who vanishes in a puff of smoke and strikes with twin daggers.",
                BasicAttackName = "Twin Dagger Slash",
                BasicAttackSummary = "MELEE: Twin daggers deal 2 damage. Strike from stealth for a one-hit KO.",
                AbilityRoleTag = "STEALTH • AMBUSH",
                AbilityShortHint = "Vanish, slow nearby foes and gain 48% speed. Strike from stealth for a one-hit KO."
            },
            new ClassDefinition
            {
                Id = ClassId.Warlord,
                Archetype = AttackArchetype.Melee,
                PrimaryColor = new Color(.9f, .34f, .08f),
                SecondaryColor = new Color(.26f, .14f, .12f),
                AccentColor = new Color(1f, .48f, .09f),
                LoreBlurb = "The last smith of Cinder Forge. Each hammer blow rings like a siege bell.",
                BasicAttackName = "Maul Sweep",
                BasicAttackSummary = "A slow, long-reaching hammer swing deals 2 damage.",
                AbilityRoleTag = "LINE BREAK • PUSH",
                AbilityShortHint = "Crack the ground ahead for 2 damage and knock rivals back."
            },
            new ClassDefinition
            {
                Id = ClassId.Witch,
                Archetype = AttackArchetype.RangedIce,
                PrimaryColor = new Color(.26f, .8f, .98f),
                SecondaryColor = new Color(.08f, .29f, .48f),
                AccentColor = new Color(.62f, .96f, 1f),
                LoreBlurb = "A winter witch from Frostglass Fjord. She binds her foes in a whirl of ice.",
                BasicAttackName = "Ice Lance",
                BasicAttackSummary = "Fire a fast, straight shard that pierces crates and deals 1 damage.",
                AbilityRoleTag = "PULL • SLOW",
                AbilityShortHint = "Pull nearby rivals together ahead of you for 1 damage and slow them."
            },
            new ClassDefinition
            {
                Id = ClassId.Priest,
                Archetype = AttackArchetype.Melee,
                PrimaryColor = new Color(.74f, .13f, .22f),
                SecondaryColor = new Color(1f, .94f, .78f),
                AccentColor = new Color(1f, .85f, .39f),
                LoreBlurb = "Keeper of the dawn rite at Lantern Grove. His prayers call down the morning light.",
                BasicAttackName = "Mace Sweep",
                BasicAttackSummary = "Swing the mace in a wide, short arc for 2 damage.",
                AbilityRoleTag = "HOLY BOLTS • HASTE",
                AbilityShortHint = "Cast seven bolts of light for 1 damage each and gain a burst of speed."
            }
        };

        public static IReadOnlyList<ClassDefinition> All => _definitions;

        public static ClassDefinition Get(ClassId id)
        {
            for (int i = 0; i < _definitions.Count; i++)
            {
                if (_definitions[i].Id == id) return _definitions[i];
            }
            return _definitions[0];
        }

        public static ClassDefinition GetByIndex(int index)
        {
            int wrapped = ((index % _definitions.Count) + _definitions.Count) % _definitions.Count;
            return _definitions[wrapped];
        }
    }
}
