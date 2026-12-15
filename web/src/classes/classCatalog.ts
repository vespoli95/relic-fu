import { ConfigManager } from '../config/configManager';
import { AttackArchetype, ClassId, ClassTuning, getClassTuning } from '../config/types';
import { rgb, RgbaColor } from '../core/visualFactory';

export interface ClassDefinition {
  id: ClassId;
  archetype: AttackArchetype;
  isMelee: boolean;
  primaryColor: RgbaColor;
  secondaryColor: RgbaColor;
  accentColor: RgbaColor;
  loreBlurb: string;
  basicAttackName: string;
  basicAttackSummary: string;
  abilityRoleTag: string;
  abilityShortHint: string;
  readonly tuning: ClassTuning;
}

const rawDefinitions: Array<Omit<ClassDefinition, 'tuning'>> = [
  {
    id: ClassId.Templar,
    archetype: AttackArchetype.MeleeOneShot,
    isMelee: true,
    primaryColor: rgb(0.84, 0.87, 0.92),
    secondaryColor: rgb(0.18, 0.3, 0.56),
    accentColor: rgb(1.0, 0.8, 0.24),
    loreBlurb:
      'Sworn guardian of the Sun Citadel. Cleaves rivals in one mighty greatsword strike.',
    basicAttackName: 'Radiant Cleave',
    basicAttackSummary: '1-SHOT MELEE: Wide golden greatsword slash that cleaves rivals in 1 hit.',
    abilityRoleTag: 'SHIELD • REFLECT',
    abilityShortHint: '4 orbiting golden shields block 1 hit & reflect incoming projectiles.',
  },
  {
    id: ClassId.Ranger,
    archetype: AttackArchetype.RangedBow,
    isMelee: false,
    primaryColor: rgb(0.2, 0.52, 0.28),
    secondaryColor: rgb(0.42, 0.28, 0.16),
    accentColor: rgb(0.54, 0.96, 0.42),
    loreBlurb: 'Eagle-eyed warden of the Elderwood. Draws deadly arrows from afar.',
    basicAttackName: 'Longbow Arrow',
    basicAttackSummary: 'RANGED BOW: Hold to draw — quick shot (1 dmg) or full draw (2 dmg!).',
    abilityRoleTag: '3-ARROW VOLLEY',
    abilityShortHint: 'Fires a wide fan of 3 fast emerald arrows (1 dmg each).',
  },
  {
    id: ClassId.Necromancer,
    archetype: AttackArchetype.RangedSoulBolt,
    isMelee: false,
    primaryColor: rgb(0.26, 0.16, 0.38),
    secondaryColor: rgb(0.14, 0.12, 0.18),
    accentColor: rgb(0.68, 0.38, 1.0),
    loreBlurb:
      'Sovereign of the Whispering Crypt. Unleashes curving soul bolts and blinks through stone.',
    basicAttackName: 'Soul Bolt',
    basicAttackSummary: 'RANGED HOMING: Fires a spectral bolt that curves toward rivals (1 dmg).',
    abilityRoleTag: 'TELEPORT • DECOY',
    abilityShortHint: 'Teleports toward cursor through walls/moats & leaves a wraith decoy.',
  },
  {
    id: ClassId.Pyromancer,
    archetype: AttackArchetype.RangedFireball,
    isMelee: false,
    primaryColor: rgb(0.76, 0.18, 0.14),
    secondaryColor: rgb(0.22, 0.13, 0.14),
    accentColor: rgb(1.0, 0.5, 0.12),
    loreBlurb:
      'Acolyte of the Ashen Spire. Hurls explosive fireballs and scorches the courtyard.',
    basicAttackName: 'Fireball',
    basicAttackSummary: 'RANGED SPLASH: Hurls an explosive fireball that blasts an area (1 dmg).',
    abilityRoleTag: 'FIRE BLAST • BURN',
    abilityShortHint: 'Erupts a massive fire ring around you (2 dmg) + burning ember pools.',
  },
  {
    id: ClassId.Shadowblade,
    archetype: AttackArchetype.MeleeOneShot,
    isMelee: true,
    primaryColor: rgb(0.15, 0.22, 0.42),
    secondaryColor: rgb(0.09, 0.11, 0.18),
    accentColor: rgb(0.32, 0.9, 1.0),
    loreBlurb:
      'Whisper of the Moonlit Court. Lunges from the mist for instant twin-dagger kills.',
    basicAttackName: 'Twin Dagger Slash',
    basicAttackSummary: '1-SHOT MELEE: Fast lunging X-slash that executes rivals instantly.',
    abilityRoleTag: 'STEALTH • LUNGE',
    abilityShortHint: 'Cloaks you in mist + burst speed; next dagger strike lunges twice as far!',
  },
];

const definitions: ClassDefinition[] = rawDefinitions.map((def) => ({
  ...def,
  get tuning(): ClassTuning {
    return getClassTuning(ConfigManager.current, def.id);
  },
}));

export const ClassCatalog = {
  all: definitions as readonly ClassDefinition[],

  get(id: ClassId): ClassDefinition {
    return definitions.find((d) => d.id === id) ?? definitions[0];
  },

  getByIndex(index: number): ClassDefinition {
    const count = definitions.length;
    const wrapped = ((index % count) + count) % count;
    return definitions[wrapped];
  },

  getTuning(id: ClassId): ClassTuning {
    return getClassTuning(ConfigManager.current, id);
  },
};
