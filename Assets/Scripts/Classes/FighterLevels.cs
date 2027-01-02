using RelicRumble.Config;
using UnityEngine;

namespace RelicRumble.Classes
{
    /// <summary>How strong a fighter is at a few things, from 0 to 1, for the bars in the lobby. They follow the rules in use.</summary>
    public static class FighterLevels
    {
        // The Attack bar is full at this much damage per second.
        private const float MostDamage = 3.5f;

        /// <summary>The damage per second of the basic attack. Abilities, splash and a fully drawn bow don't count.</summary>
        public static float Attack(ClassDefinition hero)
        {
            // A rival can't be hurt again right after a hit, however fast the attacks come.
            float wait = Mathf.Max(.05f, AttackWait(hero), ConfigManager.Current.combat.hitInvulnDuration);
            return Mathf.Clamp01((hero.IsMelee ? 2 : 1) / wait / MostDamage);
        }

        public static float Speed(ClassDefinition hero) =>
            Mathf.Clamp01(Mathf.Max(.2f, (hero.Tuning.moveSpeedMultiplier - .85f) * 3.2f));

        /// <summary>More is a shorter wait for the ability.</summary>
        public static float Recharge(ClassDefinition hero) =>
            Mathf.Clamp01(Mathf.Max(.25f, (6.5f - hero.Tuning.abilityCooldown) * .32f));

        /// <summary>Seconds from one basic attack to the next, as in FighterController. A unit test compares them.</summary>
        internal static float AttackWait(ClassDefinition hero)
        {
            var combat = ConfigManager.Current.combat;
            float wait = hero.Archetype switch
            {
                AttackArchetype.Melee => combat.meleeCooldown * (hero.Id is ClassId.Templar or ClassId.Warlord ? 1.28f : 1.14f),
                AttackArchetype.RangedBow => combat.arrowCooldown,
                AttackArchetype.RangedFireball => combat.fireballCooldown,
                _ => combat.soulBoltCooldown
            };
            return wait / Mathf.Max(.4f, hero.Tuning.attackSpeedMultiplier);
        }
    }
}
