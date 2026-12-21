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
    archetype: AttackArchetype.Melee,
    isMelee: true,
    primaryColor: rgb(0.92, 0.94, 0.98),
    secondaryColor: rgb(0.18, 0.38, 0.78),
    accentColor: rgb(1.0, 0.84, 0.24),
    loreBlurb:
      'Sworn guardian of the Sun Citadel. Breaks through enemy lines with a greatsword and shield.',
    basicAttackName: 'Radiant Cleave',
    basicAttackSummary: 'MELEE: A wide greatsword swing deals 2 damage to each foe in front.',
    abilityRoleTag: 'SHOCKWAVE • SHIELD',
    abilityShortHint:
      '4.0m golden slam blasts enemies (1 dmg), reflects projectiles, & grants 3.2s shield + haste.',
  },
  {
    id: ClassId.Ranger,
    archetype: AttackArchetype.RangedBow,
    isMelee: false,
    primaryColor: rgb(0.18, 0.68, 0.34),
    secondaryColor: rgb(0.52, 0.34, 0.18),
    accentColor: rgb(0.56, 1.0, 0.44),
    loreBlurb: 'Eagle-eyed warden of the Elderwood. Draws deadly arrows from afar.',
    basicAttackName: 'Longbow Arrow',
    basicAttackSummary: 'RANGED BOW: Hold to draw — quick shot (1 dmg) or full draw (2 dmg!).',
    abilityRoleTag: '5-ARROW BARRAGE',
    abilityShortHint:
      'Fires 5 piercing arrows (center 2 dmg, outer 1 dmg) & hops backward to safety.',
  },
  {
    id: ClassId.Necromancer,
    archetype: AttackArchetype.RangedSoulBolt,
    isMelee: false,
    primaryColor: rgb(0.42, 0.22, 0.62),
    secondaryColor: rgb(0.20, 0.15, 0.28),
    accentColor: rgb(0.76, 0.44, 1.0),
    loreBlurb:
      'Sovereign of the Whispering Crypt. Unleashes curving soul bolts and blinks through stone.',
    basicAttackName: 'Soul Bolt',
    basicAttackSummary: 'RANGED HOMING: Fires a spectral bolt that curves toward rivals (1 dmg).',
    abilityRoleTag: 'BLINK • WRAITH BOMB',
    abilityShortHint:
      'Teleports through walls, drops a 2-dmg Wraith Bomb & blasts/slows on arrival.',
  },
  {
    id: ClassId.Pyromancer,
    archetype: AttackArchetype.RangedFireball,
    isMelee: false,
    primaryColor: rgb(0.92, 0.22, 0.14),
    secondaryColor: rgb(0.28, 0.14, 0.16),
    accentColor: rgb(1.0, 0.56, 0.14),
    loreBlurb:
      'Acolyte of the Ashen Spire. Hurls explosive fireballs and scorches the courtyard.',
    basicAttackName: 'Fireball',
    basicAttackSummary: 'RANGED SPLASH: Hurls an explosive fireball that blasts an area (1 dmg).',
    abilityRoleTag: 'MEGA BLAST • FIRE',
    abilityShortHint:
      '4.8m inferno ring deals 2 dmg + heavy knockback & scatters 6 blazing fire pools.',
  },
  {
    id: ClassId.Shadowblade,
    archetype: AttackArchetype.Melee,
    isMelee: true,
    primaryColor: rgb(0.20, 0.34, 0.64),
    secondaryColor: rgb(0.12, 0.16, 0.26),
    accentColor: rgb(0.30, 0.96, 1.0),
    loreBlurb:
      'Whisper of the Moonlit Court. Lunges from the mist for instant twin-dagger kills.',
    basicAttackName: 'Twin Dagger Slash',
    basicAttackSummary: 'MELEE: Twin daggers deal 2 damage. Strike from stealth for a one-hit KO.',
    abilityRoleTag: 'SMOKE • MEGA LUNGE',
    abilityShortHint:
      'Slows nearby foes, cloaks +48% speed, & empowers next 1-shot slash with 2.5x lunge!',
  },
  {
    id: ClassId.Warlord,
    archetype: AttackArchetype.Melee,
    isMelee: true,
    primaryColor: rgb(0.9, 0.34, 0.08),
    secondaryColor: rgb(0.26, 0.14, 0.12),
    accentColor: rgb(1, 0.48, 0.09),
    loreBlurb: 'The last smith of Cinder Forge. Each hammer blow rings like a siege bell.',
    basicAttackName: 'Maul Sweep',
    basicAttackSummary: 'A slow, long-reaching hammer swing deals 2 damage.',
    abilityRoleTag: 'LINE BREAK • PUSH',
    abilityShortHint: 'Crack the ground ahead for 2 damage and knock rivals back.',
  },
  {
    id: ClassId.Oracle,
    archetype: AttackArchetype.RangedIce,
    isMelee: false,
    primaryColor: rgb(0.26, 0.8, 0.98),
    secondaryColor: rgb(0.08, 0.29, 0.48),
    accentColor: rgb(0.62, 0.96, 1),
    loreBlurb: 'Keeper of the northern lights. Reads the path of every star in the ice.',
    basicAttackName: 'Ice Lance',
    basicAttackSummary: 'Fire a fast, straight shard that pierces crates and deals 1 damage.',
    abilityRoleTag: 'PULL • SLOW',
    abilityShortHint: 'Pull nearby rivals together ahead of you for 1 damage and slow them.',
  },
  {
    id: ClassId.Kitsune,
    archetype: AttackArchetype.Melee,
    isMelee: true,
    primaryColor: rgb(0.95, 0.24, 0.54),
    secondaryColor: rgb(0.37, 0.08, 0.21),
    accentColor: rgb(1, 0.4, 0.76),
    loreBlurb: 'A masked dancer from Lantern Grove. Her fans turn falling blossoms into blades.',
    basicAttackName: 'Silk Flurry',
    basicAttackSummary: 'Sweep both fans in a wide, short arc for 2 damage.',
    abilityRoleTag: 'FAN VOLLEY • HASTE',
    abilityShortHint: 'Throw seven razor petals for 1 damage each and gain a burst of speed.',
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
