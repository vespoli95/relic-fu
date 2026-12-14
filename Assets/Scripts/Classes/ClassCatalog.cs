using System.Collections.Generic;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Classes
{
    public class ClassDefinition
    {
        public ClassId Id;
        public AttackArchetype Archetype;
        public bool IsMelee => Archetype == AttackArchetype.MeleeOneShot;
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
                Archetype = AttackArchetype.MeleeOneShot,
                PrimaryColor = new Color(0.84f, 0.87f, 0.92f),
                SecondaryColor = new Color(0.18f, 0.30f, 0.56f),
                AccentColor = new Color(1.0f, 0.80f, 0.24f),
                LoreBlurb = "Sworn guardian of the Sun Citadel. Cleaves rivals in one mighty greatsword strike.",
                BasicAttackName = "Radiant Cleave",
                BasicAttackSummary = "1-SHOT MELEE: Wide golden greatsword slash that cleaves rivals in 1 hit.",
                AbilityRoleTag = "SHIELD • REFLECT",
                AbilityShortHint = "4 orbiting golden shields block 1 hit & reflect incoming projectiles."
            },
            new ClassDefinition
            {
                Id = ClassId.Ranger,
                Archetype = AttackArchetype.RangedBow,
                PrimaryColor = new Color(0.20f, 0.52f, 0.28f),
                SecondaryColor = new Color(0.42f, 0.28f, 0.16f),
                AccentColor = new Color(0.54f, 0.96f, 0.42f),
                LoreBlurb = "Eagle-eyed warden of the Elderwood. Draws deadly arrows from afar.",
                BasicAttackName = "Longbow Arrow",
                BasicAttackSummary = "RANGED BOW: Hold to draw — quick shot (1 dmg) or full draw (2 dmg!).",
                AbilityRoleTag = "3-ARROW VOLLEY",
                AbilityShortHint = "Fires a wide fan of 3 fast emerald arrows (1 dmg each)."
            },
            new ClassDefinition
            {
                Id = ClassId.Necromancer,
                Archetype = AttackArchetype.RangedSoulBolt,
                PrimaryColor = new Color(0.26f, 0.16f, 0.38f),
                SecondaryColor = new Color(0.14f, 0.12f, 0.18f),
                AccentColor = new Color(0.68f, 0.38f, 1.0f),
                LoreBlurb = "Sovereign of the Whispering Crypt. Unleashes curving soul bolts and blinks through stone.",
                BasicAttackName = "Soul Bolt",
                BasicAttackSummary = "RANGED HOMING: Fires a spectral bolt that curves toward rivals (1 dmg).",
                AbilityRoleTag = "TELEPORT • DECOY",
                AbilityShortHint = "Teleports toward cursor through walls/moats & leaves a wraith decoy."
            },
            new ClassDefinition
            {
                Id = ClassId.Pyromancer,
                Archetype = AttackArchetype.RangedFireball,
                PrimaryColor = new Color(0.76f, 0.18f, 0.14f),
                SecondaryColor = new Color(0.22f, 0.13f, 0.14f),
                AccentColor = new Color(1.0f, 0.50f, 0.12f),
                LoreBlurb = "Acolyte of the Ashen Spire. Hurls explosive fireballs and scorches the courtyard.",
                BasicAttackName = "Fireball",
                BasicAttackSummary = "RANGED SPLASH: Hurls an explosive fireball that blasts an area (1 dmg).",
                AbilityRoleTag = "FIRE BLAST • BURN",
                AbilityShortHint = "Erupts a massive fire ring around you (2 dmg) + burning ember pools."
            },
            new ClassDefinition
            {
                Id = ClassId.Shadowblade,
                Archetype = AttackArchetype.MeleeOneShot,
                PrimaryColor = new Color(0.15f, 0.22f, 0.42f),
                SecondaryColor = new Color(0.09f, 0.11f, 0.18f),
                AccentColor = new Color(0.32f, 0.90f, 1.0f),
                LoreBlurb = "Whisper of the Moonlit Court. Lunges from the mist for instant twin-dagger kills.",
                BasicAttackName = "Twin Dagger Slash",
                BasicAttackSummary = "1-SHOT MELEE: Fast lunging X-slash that executes rivals instantly.",
                AbilityRoleTag = "STEALTH • LUNGE",
                AbilityShortHint = "Cloaks you in mist + burst speed; next dagger strike lunges twice as far!"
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
