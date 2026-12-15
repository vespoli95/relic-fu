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
  dashCooldown: number;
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
    configVersion: 3,
    match: {
      pointsToWin: 5,
      roundTimeSeconds: 75,
      suddenDeathShrinkSpeed: 1.0,
      roundStartCountdown: 2.0,
      roundEndDelay: 2.2,
      hitStopDuration: 0.065,
      screenShakeIntensity: 0.45,
      botCount: 3,
      botDifficulty: 0.391,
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
      dashCooldown: 1.1,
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
      arenaWidth: 34.0,
      arenaDepth: 22.0,
      pillarCount: 8,
      destructibleCrateCount: 8,
      fighterScale: 0.72,
      cameraTiltDegrees: 58.0,
      cameraZoomPadding: 7.0,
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
        abilityName: 'Aegis Ward',
        abilityDescription:
          'Summons 4 orbiting golden shields that block 1 hit and reflect enemy projectiles.',
        moveSpeedMultiplier: 0.96,
        attackSpeedMultiplier: 0.95,
        abilityCooldown: 5.0,
        abilityDuration: 2.6,
        abilityRadius: 2.6,
        abilityPower: 1.35,
        startingShieldCharges: 0,
      },
      ranger: {
        enabled: true,
        displayName: 'Ranger',
        title: 'Sylvan Marksman',
        weaponName: 'Recurve Longbow',
        abilityName: "Hunter's Volley",
        abilityDescription:
          'Looses a wide fan of 3 emerald arrows simultaneously to zone and punish rivals.',
        moveSpeedMultiplier: 1.03,
        attackSpeedMultiplier: 1.05,
        abilityCooldown: 4.2,
        abilityDuration: 1.0,
        abilityRadius: 16.0,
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
          'Teleports toward your cursor through pillars and moats, leaving a spectral decoy behind.',
        moveSpeedMultiplier: 0.98,
        attackSpeedMultiplier: 1.0,
        abilityCooldown: 4.0,
        abilityDuration: 2.0,
        abilityRadius: 6.2,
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
          'Erupts a blazing ring of fire around you (2 dmg) and scatters burning ember pools.',
        moveSpeedMultiplier: 0.99,
        attackSpeedMultiplier: 0.96,
        abilityCooldown: 4.8,
        abilityDuration: 2.8,
        abilityRadius: 3.6,
        abilityPower: 1.25,
        startingShieldCharges: 0,
      },
      shadowblade: {
        enabled: true,
        displayName: 'Shadowblade',
        title: 'Fae Assassin',
        weaponName: 'Twin Moonsteel Daggers',
        abilityName: 'Veil of Mist',
        abilityDescription:
          'Cloaks you in swirling mist with burst speed; your next 1-shot dagger strike lunges far.',
        moveSpeedMultiplier: 1.1,
        attackSpeedMultiplier: 1.18,
        abilityCooldown: 5.0,
        abilityDuration: 2.4,
        abilityRadius: 2.0,
        abilityPower: 1.65,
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
  cfg.movement.dashCooldown = 0.6;
  cfg.combat.arrowMaxSpeed = 30;
  cfg.combat.fireballSpeed = 18;
  cfg.combat.soulBoltSpeed = 16;
  cfg.classes.templar.abilityCooldown = 3.0;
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
  cfg.movement.dashCooldown = 1.35;
  return cfg;
}
