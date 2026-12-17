export enum ClassId {
  Templar = 0,
  Ranger = 1,
  Necromancer = 2,
  Pyromancer = 3,
  Shadowblade = 4,
}

export enum AttackArchetype {
  MeleeOneShot = 0,
  RangedBow = 1,
  RangedFireball = 2,
  RangedSoulBolt = 3,
}

export enum ArenaPresetMode {
  RotateEveryRound = 0,
  SunstoneCourtyard = 1,
  SunkenMoatKeep = 2,
  ArcanePortalSanctum = 3,
  BrambleRuin = 4,
}

export interface MatchConfig {
  pointsToWin: number;
  roundTimeSeconds: number;
  suddenDeathShrinkSpeed: number;
  roundStartCountdown: number;
  roundEndDelay: number;
  hitStopDuration: number;
  screenShakeIntensity: number;
  botCount: number;
  botDifficulty: number;
  teamMode: boolean;
  friendlyFire: boolean;
  enableRelicShrines: boolean;
  shrineSpawnInterval: number;
  finalKillSlowMoScale: number;
  finalKillSlowMoDuration: number;
  devUnkillablePlayer: boolean;
  gamePaceScale: number;
}

export interface MovementConfig {
  baseMoveSpeed: number;
  acceleration: number;
  dashSpeed: number;
  dashDuration: number;
  /** Grace delay (s) after a dash finishes before the next dash can start. */
  dashRecoveryDelay: number;
  dashInvulnDuration: number;
  knockbackForce: number;
}

export interface CombatConfig {
  fighterMaxHealth: number;
  hitInvulnDuration: number;
  meleeRange: number;
  meleeCooldown: number;
  meleeArcDegrees: number;
  meleeLungeDistance: number;
  arrowMinSpeed: number;
  arrowMaxSpeed: number;
  arrowMaxChargeTime: number;
  arrowCooldown: number;
  arrowRange: number;
  fireballSpeed: number;
  fireballCooldown: number;
  fireballSplashRadius: number;
  fireballRange: number;
  soulBoltSpeed: number;
  soulBoltCooldown: number;
  soulBoltTurnRate: number;
  soulBoltRange: number;
}

export interface ArenaConfig {
  arenaPreset: number;
  arenaWidth: number;
  arenaDepth: number;
  pillarCount: number;
  destructibleCrateCount: number;
  fighterScale: number;
  cameraTiltDegrees: number;
  cameraZoomPadding: number;
}

export interface AudioConfig {
  masterVolume: number;
  musicVolume: number;
}

export interface ClassTuning {
  enabled: boolean;
  displayName: string;
  title: string;
  weaponName: string;
  abilityName: string;
  abilityDescription: string;
  moveSpeedMultiplier: number;
  attackSpeedMultiplier: number;
  abilityCooldown: number;
  abilityDuration: number;
  abilityRadius: number;
  abilityPower: number;
  startingShieldCharges: number;
}

export interface ClassesConfig {
  templar: ClassTuning;
  ranger: ClassTuning;
  necromancer: ClassTuning;
  pyromancer: ClassTuning;
  shadowblade: ClassTuning;
}

export interface GameConfigData {
  configVersion: number;
  match: MatchConfig;
  movement: MovementConfig;
  combat: CombatConfig;
  arena: ArenaConfig;
  audio: AudioConfig;
  classes: ClassesConfig;
}

export interface SliderDescriptor {
  category: string;
  label: string;
  min: number;
  max: number;
  wholeNumbers: boolean;
  isToggle: boolean;
  getter: (cfg: GameConfigData) => number;
  setter: (cfg: GameConfigData, value: number) => void;
}

export function getClassTuning(cfg: GameConfigData, id: ClassId): ClassTuning {
  switch (id) {
    case ClassId.Templar:
      return cfg.classes.templar;
    case ClassId.Ranger:
      return cfg.classes.ranger;
    case ClassId.Necromancer:
      return cfg.classes.necromancer;
    case ClassId.Pyromancer:
      return cfg.classes.pyromancer;
    case ClassId.Shadowblade:
      return cfg.classes.shadowblade;
    default:
      return cfg.classes.templar;
  }
}

export function createDefaultConfig(): GameConfigData {
  return {
    configVersion: 6,
    match: {
      pointsToWin: 5,
      roundTimeSeconds: 75,
      suddenDeathShrinkSpeed: 1.0,
      roundStartCountdown: 2.0,
      roundEndDelay: 2.2,
      hitStopDuration: 0.065,
      screenShakeIntensity: 0.45,
      botCount: 3,
      botDifficulty: 0.55,
      teamMode: false,
      friendlyFire: false,
      enableRelicShrines: true,
      shrineSpawnInterval: 11.0,
      finalKillSlowMoScale: 0.25,
      finalKillSlowMoDuration: 0.55,
      devUnkillablePlayer: true,
      gamePaceScale: 0.72,
    },
    movement: {
      baseMoveSpeed: 6.8,
      acceleration: 44.0,
      dashSpeed: 17.5,
      dashDuration: 0.18,
      dashRecoveryDelay: 0.12,
      dashInvulnDuration: 0.2,
      knockbackForce: 10.0,
    },
    combat: {
      fighterMaxHealth: 3,
      hitInvulnDuration: 0.42,
      meleeRange: 2.55,
      meleeCooldown: 0.52,
      meleeArcDegrees: 135.0,
      meleeLungeDistance: 1.45,
      arrowMinSpeed: 16.0,
      arrowMaxSpeed: 26.0,
      arrowMaxChargeTime: 0.65,
      arrowCooldown: 0.45,
      arrowRange: 22.0,
      fireballSpeed: 13.5,
      fireballCooldown: 0.68,
      fireballSplashRadius: 2.0,
      fireballRange: 19.0,
      soulBoltSpeed: 12.0,
      soulBoltCooldown: 0.56,
      soulBoltTurnRate: 2.6,
      soulBoltRange: 20.0,
    },
    arena: {
      arenaPreset: 0,
      arenaWidth: 39.0,
      arenaDepth: 25.0,
      pillarCount: 8,
      destructibleCrateCount: 8,
      fighterScale: 0.86,
      cameraTiltDegrees: 58.0,
      cameraZoomPadding: 6.0,
    },
    audio: {
      masterVolume: 0.65,
      musicVolume: 0.3,
    },
    classes: {
      templar: {
        enabled: true,
        displayName: 'Templar',
        title: 'Oathbound Paladin',
        weaponName: 'Radiant Greatsword',
        abilityName: 'Aegis Slam',
        abilityDescription:
          '4.0m golden shockwave blasts foes (1 dmg), reflects projectiles, & grants 3.2s shield + haste.',
        moveSpeedMultiplier: 0.9,
        attackSpeedMultiplier: 0.88,
        abilityCooldown: 5.5,
        abilityDuration: 3.2,
        abilityRadius: 4.0,
        abilityPower: 1.4,
        startingShieldCharges: 0,
      },
      ranger: {
        enabled: true,
        displayName: 'Ranger',
        title: 'Sylvan Marksman',
        weaponName: 'Recurve Longbow',
        abilityName: "Hunter's Volley",
        abilityDescription:
          'Fires a 5-arrow piercing fan (center 2 dmg, outer 1 dmg) & hops backward to safety.',
        moveSpeedMultiplier: 1.03,
        attackSpeedMultiplier: 1.05,
        abilityCooldown: 4.2,
        abilityDuration: 1.0,
        abilityRadius: 18.0,
        abilityPower: 1.0,
        startingShieldCharges: 0,
      },
      necromancer: {
        enabled: true,
        displayName: 'Necromancer',
        title: 'Gravelord',
        weaponName: 'Bone Reaper Scythe',
        abilityName: 'Soul Blink',
        abilityDescription:
          'Teleports through walls, drops a 2-dmg Wraith Bomb, & blasts/slows foes on arrival.',
        moveSpeedMultiplier: 0.98,
        attackSpeedMultiplier: 1.0,
        abilityCooldown: 4.5,
        abilityDuration: 2.2,
        abilityRadius: 7.5,
        abilityPower: 1.0,
        startingShieldCharges: 0,
      },
      pyromancer: {
        enabled: true,
        displayName: 'Pyromancer',
        title: 'Ember Witch',
        weaponName: 'Phoenix Flame Staff',
        abilityName: 'Cinder Nova',
        abilityDescription:
          '4.8m inferno blast deals 2 dmg + heavy knockback & scatters 6 blazing fire pools.',
        moveSpeedMultiplier: 0.99,
        attackSpeedMultiplier: 0.96,
        abilityCooldown: 5.0,
        abilityDuration: 3.6,
        abilityRadius: 4.8,
        abilityPower: 1.35,
        startingShieldCharges: 0,
      },
      shadowblade: {
        enabled: true,
        displayName: 'Shadowblade',
        title: 'Fae Assassin',
        weaponName: 'Twin Moonsteel Daggers',
        abilityName: 'Veil of Mist',
        abilityDescription:
          'Slows nearby foes, cloaks +48% speed, & empowers next 1-shot slash with 2.5x lunge!',
        moveSpeedMultiplier: 1.1,
        attackSpeedMultiplier: 1.18,
        abilityCooldown: 4.8,
        abilityDuration: 3.0,
        abilityRadius: 2.8,
        abilityPower: 2.5,
        startingShieldCharges: 0,
      },
    },
  };
}

export function createHyperChaosPreset(): GameConfigData {
  const cfg = createDefaultConfig();
  cfg.match.pointsToWin = 7;
  cfg.match.roundTimeSeconds = 50;
  cfg.match.gamePaceScale = 0.95;
  cfg.match.enableRelicShrines = true;
  cfg.match.shrineSpawnInterval = 6.5;
  cfg.movement.baseMoveSpeed = 8.8;
  cfg.movement.dashSpeed = 22;
  cfg.movement.dashRecoveryDelay = 0.08;
  cfg.combat.arrowMaxSpeed = 30;
  cfg.combat.fireballSpeed = 18;
  cfg.combat.soulBoltSpeed = 16;
  cfg.classes.templar.abilityCooldown = 3.8;
  cfg.classes.ranger.abilityCooldown = 2.6;
  cfg.classes.necromancer.abilityCooldown = 2.5;
  cfg.classes.pyromancer.abilityCooldown = 3.0;
  cfg.classes.shadowblade.abilityCooldown = 3.0;
  return cfg;
}

export function createTacticalDuelPreset(): GameConfigData {
  const cfg = createDefaultConfig();
  cfg.match.pointsToWin = 5;
  cfg.match.gamePaceScale = 0.68;
  cfg.match.enableRelicShrines = false;
  cfg.movement.baseMoveSpeed = 6.2;
  cfg.movement.dashRecoveryDelay = 0.2;
  return cfg;
}
