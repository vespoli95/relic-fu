import {
  ARENA_COUNT,
  ClassTuning,
  createDefaultConfig,
  createHyperChaosPreset,
  createTacticalDuelPreset,
  GameConfigData,
  SliderDescriptor,
} from './types';

const STORAGE_KEY = 'relic_fu_config_v8';
const V7_STORAGE_KEY = 'relic_fu_config_v7';
const PREVIOUS_STORAGE_KEY = 'relic_fu_config_v6';

type ConfigListener = (cfg: GameConfigData) => void;

function clamp(v: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, v));
}

function clamp01(v: number): number {
  return clamp(v, 0, 1);
}

class ConfigManagerImpl {
  private _current: GameConfigData = createDefaultConfig();
  private _listeners = new Set<ConfigListener>();
  private _activeSourceLabel = './game_config.json (bundled)';

  get current(): GameConfigData {
    return this._current;
  }

  get activeSourceLabel(): string {
    return this._activeSourceLabel;
  }

  onConfigChanged(listener: ConfigListener): () => void {
    this._listeners.add(listener);
    return () => this._listeners.delete(listener);
  }

  private emit(): void {
    for (const listener of this._listeners) {
      listener(this._current);
    }
  }

  async init(): Promise<GameConfigData> {
    const base = await this.fetchBundledConfig();
    const override = this.loadLocalOverride();
    if (override) {
      this._current = this.mergeWithDefaults(override, base);
      this._activeSourceLabel = 'Browser LocalStorage (overrides game_config.json)';
    } else {
      this._current = base;
      this._activeSourceLabel = './game_config.json (bundled)';
    }
    this.sanitize(this._current);
    this.emit();
    return this._current;
  }

  private async fetchBundledConfig(): Promise<GameConfigData> {
    const fallback = createDefaultConfig();
    try {
      const resp = await fetch('./game_config.json', { cache: 'no-store' });
      if (!resp.ok) return fallback;
      const parsed = (await resp.json()) as Partial<GameConfigData>;
      return this.mergeWithDefaults(parsed, fallback);
    } catch {
      return fallback;
    }
  }

  private loadLocalOverride(): Partial<GameConfigData> | null {
    try {
      const latest = localStorage.getItem(STORAGE_KEY);
      const current = latest ?? localStorage.getItem(V7_STORAGE_KEY);
      const raw = current ?? localStorage.getItem(PREVIOUS_STORAGE_KEY);
      if (!raw) return null;
      const saved = JSON.parse(raw) as Partial<GameConfigData>;
      const defaults = createDefaultConfig();
      const match = saved.match;
      const legacy = match && 'devUnkillablePlayer' in match;
      if (legacy) delete match.devUnkillablePlayer;
      if (!current && match?.botCount === 3) match.botCount = defaults.match.botCount;
      if (!latest && saved.combat?.fighterMaxHealth === 3) saved.combat.fighterMaxHealth = defaults.combat.fighterMaxHealth;
      if (!latest && saved.movement?.dashRecoveryDelay === 0.12) saved.movement.dashRecoveryDelay = defaults.movement.dashRecoveryDelay;
      const arena = saved.arena;
      if (arena && ((legacy && arena.arenaWidth === 39 && arena.arenaDepth === 25) ||
          (!current && arena.arenaWidth === 44 && arena.arenaDepth === 28) ||
          (arena.arenaWidth === 46 && arena.arenaDepth === 30))) {
        arena.arenaWidth = defaults.arena.arenaWidth;
        arena.arenaDepth = defaults.arena.arenaDepth;
      }
      if (saved.combat?.fireballCooldown === 0.68) {
        saved.combat.fireballCooldown = defaults.combat.fireballCooldown;
      }
      if (saved.combat?.soulBoltCooldown === 0.56) {
        saved.combat.soulBoltCooldown = defaults.combat.soulBoltCooldown;
      }
      return saved;
    } catch {
      return null;
    }
  }

  private mergeWithDefaults(
    partial: Partial<GameConfigData>,
    defaults: GameConfigData
  ): GameConfigData {
    return {
      configVersion: partial.configVersion ?? defaults.configVersion,
      match: { ...defaults.match, ...(partial.match ?? {}) },
      movement: { ...defaults.movement, ...(partial.movement ?? {}) },
      combat: { ...defaults.combat, ...(partial.combat ?? {}) },
      arena: { ...defaults.arena, ...(partial.arena ?? {}) },
      audio: { ...defaults.audio, ...(partial.audio ?? {}) },
      classes: {
        templar: { ...defaults.classes.templar, ...(partial.classes?.templar ?? {}) },
        ranger: { ...defaults.classes.ranger, ...(partial.classes?.ranger ?? {}) },
        necromancer: { ...defaults.classes.necromancer, ...(partial.classes?.necromancer ?? {}) },
        pyromancer: { ...defaults.classes.pyromancer, ...(partial.classes?.pyromancer ?? {}) },
        shadowblade: { ...defaults.classes.shadowblade, ...(partial.classes?.shadowblade ?? {}) },
        warlord: { ...defaults.classes.warlord, ...(partial.classes?.warlord ?? {}) },
        oracle: { ...defaults.classes.oracle, ...(partial.classes?.oracle ?? {}) },
        kitsune: { ...defaults.classes.kitsune, ...(partial.classes?.kitsune ?? {}) },
      },
    };
  }

  save(cfg?: GameConfigData): void {
    if (cfg) this._current = cfg;
    this.sanitize(this._current);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this._current, null, 2));
      this._activeSourceLabel = 'Browser LocalStorage (saved)';
    } catch {
      // Ignore storage quota errors
    }
    this.emit();
  }

  async reloadFromDefault(): Promise<void> {
    try {
      localStorage.removeItem(STORAGE_KEY);
      localStorage.removeItem(V7_STORAGE_KEY);
      localStorage.removeItem(PREVIOUS_STORAGE_KEY);
    } catch {
      // Ignore
    }
    this._current = await this.fetchBundledConfig();
    this._activeSourceLabel = './game_config.json (bundled)';
    this.sanitize(this._current);
    this.emit();
  }

  exportConfigJson(): void {
    this.sanitize(this._current);
    const json = JSON.stringify(this._current, null, 4);
    const blob = new Blob([json], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'game_config.json';
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
  }

  applyPreset(presetName: 'Default' | 'HyperChaos' | 'TacticalDuel', saveToStorage = false): void {
    if (presetName === 'HyperChaos') {
      this._current = createHyperChaosPreset();
    } else if (presetName === 'TacticalDuel') {
      this._current = createTacticalDuelPreset();
    } else {
      this._current = createDefaultConfig();
    }
    this.sanitize(this._current);
    if (saveToStorage) {
      this.save(this._current);
    } else {
      this.emit();
    }
  }

  resetToDefaults(saveToStorage = true): void {
    this.applyPreset('Default', saveToStorage);
  }

  notifyLiveEdit(): void {
    this.sanitize(this._current);
    this.emit();
  }

  sanitize(cfg: GameConfigData): void {
    const def = createDefaultConfig();
    cfg.match = { ...def.match, ...(cfg.match ?? {}) };
    cfg.movement = { ...def.movement, ...(cfg.movement ?? {}) };
    cfg.combat = { ...def.combat, ...(cfg.combat ?? {}) };
    cfg.arena = { ...def.arena, ...(cfg.arena ?? {}) };
    cfg.audio = { ...def.audio, ...(cfg.audio ?? {}) };
    cfg.classes = {
      templar: { ...def.classes.templar, ...(cfg.classes?.templar ?? {}) },
      ranger: { ...def.classes.ranger, ...(cfg.classes?.ranger ?? {}) },
      necromancer: { ...def.classes.necromancer, ...(cfg.classes?.necromancer ?? {}) },
      pyromancer: { ...def.classes.pyromancer, ...(cfg.classes?.pyromancer ?? {}) },
      shadowblade: { ...def.classes.shadowblade, ...(cfg.classes?.shadowblade ?? {}) },
      warlord: { ...def.classes.warlord, ...(cfg.classes?.warlord ?? {}) },
      oracle: { ...def.classes.oracle, ...(cfg.classes?.oracle ?? {}) },
      kitsune: { ...def.classes.kitsune, ...(cfg.classes?.kitsune ?? {}) },
    };

    cfg.match.pointsToWin = clamp(Math.round(cfg.match.pointsToWin), 1, 15);
    cfg.match.roundTimeSeconds = clamp(cfg.match.roundTimeSeconds, 15, 180);
    cfg.match.botCount = clamp(Math.round(cfg.match.botCount), 0, 7);
    cfg.match.botDifficulty = clamp01(cfg.match.botDifficulty);
    cfg.match.shrineSpawnInterval = clamp(cfg.match.shrineSpawnInterval, 3, 30);
    cfg.match.finalKillSlowMoScale = clamp(cfg.match.finalKillSlowMoScale, 0.1, 1);
    cfg.match.finalKillSlowMoDuration = clamp(cfg.match.finalKillSlowMoDuration, 0, 1.5);
    cfg.match.gamePaceScale = clamp(cfg.match.gamePaceScale, 0.35, 1.5);

    cfg.movement.baseMoveSpeed = clamp(cfg.movement.baseMoveSpeed, 2, 20);
    cfg.movement.dashSpeed = clamp(cfg.movement.dashSpeed, 6, 40);
    cfg.movement.dashRecoveryDelay = clamp(cfg.movement.dashRecoveryDelay, 0, 3);

    cfg.combat.fighterMaxHealth = clamp(Math.round(cfg.combat.fighterMaxHealth), 1, 6);
    cfg.combat.meleeRange = clamp(cfg.combat.meleeRange, 1.5, 4.5);
    cfg.combat.meleeCooldown = clamp(cfg.combat.meleeCooldown, 0.2, 1.4);
    cfg.combat.arrowMinSpeed = clamp(cfg.combat.arrowMinSpeed, 8, 36);
    cfg.combat.arrowMaxSpeed = clamp(cfg.combat.arrowMaxSpeed, cfg.combat.arrowMinSpeed, 48);
    cfg.combat.fireballSpeed = clamp(cfg.combat.fireballSpeed, 6, 32);
    cfg.combat.soulBoltSpeed = clamp(cfg.combat.soulBoltSpeed, 6, 30);

    cfg.arena.arenaPreset = clamp(Math.round(cfg.arena.arenaPreset), 0, ARENA_COUNT);
    cfg.arena.arenaWidth = clamp(cfg.arena.arenaWidth, 14, 52);
    cfg.arena.arenaDepth = clamp(cfg.arena.arenaDepth, 10, 36);
    cfg.arena.pillarCount = clamp(Math.round(cfg.arena.pillarCount), 0, 14);
    cfg.arena.destructibleCrateCount = clamp(Math.round(cfg.arena.destructibleCrateCount), 0, 14);
    cfg.arena.fighterScale = clamp(cfg.arena.fighterScale, 0.45, 1.4);
    cfg.arena.cameraTiltDegrees = clamp(cfg.arena.cameraTiltDegrees, 35, 80);
    cfg.arena.cameraZoomPadding = clamp(cfg.arena.cameraZoomPadding, 0, 20);

    cfg.audio.masterVolume = clamp01(cfg.audio.masterVolume);
    cfg.audio.musicVolume = clamp01(cfg.audio.musicVolume);
  }

  buildSliderDescriptors(): SliderDescriptor[] {
    const list: SliderDescriptor[] = [
      // Match
      {
        category: 'Match',
        label: 'Game Pace Scale',
        min: 0.4,
        max: 1.3,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.gamePaceScale,
        setter: (c, v) => (c.match.gamePaceScale = v),
      },
      {
        category: 'Match',
        label: 'Points To Win',
        min: 1,
        max: 10,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.match.pointsToWin,
        setter: (c, v) => (c.match.pointsToWin = Math.round(v)),
      },
      {
        category: 'Match',
        label: 'Round Time (s)',
        min: 20,
        max: 120,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.match.roundTimeSeconds,
        setter: (c, v) => (c.match.roundTimeSeconds = v),
      },
      {
        category: 'Match',
        label: 'Bot Count',
        min: 0,
        max: 7,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.match.botCount,
        setter: (c, v) => (c.match.botCount = Math.round(v)),
      },
      {
        category: 'Match',
        label: 'Bot Difficulty',
        min: 0.1,
        max: 1.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.botDifficulty,
        setter: (c, v) => (c.match.botDifficulty = v),
      },
      {
        category: 'Match',
        label: '2v2 Team Mode',
        min: 0,
        max: 1,
        wholeNumbers: true,
        isToggle: true,
        getter: (c) => (c.match.teamMode ? 1 : 0),
        setter: (c, v) => (c.match.teamMode = v > 0.5),
      },
      {
        category: 'Match',
        label: 'Friendly Fire (Teams)',
        min: 0,
        max: 1,
        wholeNumbers: true,
        isToggle: true,
        getter: (c) => (c.match.friendlyFire ? 1 : 0),
        setter: (c, v) => (c.match.friendlyFire = v > 0.5),
      },
      {
        category: 'Match',
        label: 'Relic Shrines Enabled',
        min: 0,
        max: 1,
        wholeNumbers: true,
        isToggle: true,
        getter: (c) => (c.match.enableRelicShrines ? 1 : 0),
        setter: (c, v) => (c.match.enableRelicShrines = v > 0.5),
      },
      {
        category: 'Match',
        label: 'Shrine Spawn Interval (s)',
        min: 4,
        max: 25,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.shrineSpawnInterval,
        setter: (c, v) => (c.match.shrineSpawnInterval = v),
      },
      {
        category: 'Match',
        label: 'Hit-Stop (s)',
        min: 0,
        max: 0.15,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.hitStopDuration,
        setter: (c, v) => (c.match.hitStopDuration = v),
      },
      {
        category: 'Match',
        label: 'Final Kill Slow-Mo',
        min: 0.15,
        max: 1.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.finalKillSlowMoScale,
        setter: (c, v) => (c.match.finalKillSlowMoScale = v),
      },
      {
        category: 'Match',
        label: 'Screen Shake',
        min: 0,
        max: 1.2,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.match.screenShakeIntensity,
        setter: (c, v) => (c.match.screenShakeIntensity = v),
      },
      {
        category: 'Match',
        label: 'Master Audio Volume',
        min: 0,
        max: 1.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.audio.masterVolume,
        setter: (c, v) => (c.audio.masterVolume = v),
      },
      {
        category: 'Match',
        label: 'Music Volume',
        min: 0,
        max: 1.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.audio.musicVolume,
        setter: (c, v) => (c.audio.musicVolume = v),
      },

      // Movement
      {
        category: 'Movement',
        label: 'Base Move Speed',
        min: 4,
        max: 14,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.movement.baseMoveSpeed,
        setter: (c, v) => (c.movement.baseMoveSpeed = v),
      },
      {
        category: 'Movement',
        label: 'Dash Speed',
        min: 10,
        max: 32,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.movement.dashSpeed,
        setter: (c, v) => (c.movement.dashSpeed = v),
      },
      {
        category: 'Movement',
        label: 'Dash Duration (s)',
        min: 0.08,
        max: 0.35,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.movement.dashDuration,
        setter: (c, v) => (c.movement.dashDuration = v),
      },
      {
        category: 'Movement',
        label: 'Dash Cooldown (s)',
        min: 0,
        max: 3,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.movement.dashRecoveryDelay,
        setter: (c, v) => (c.movement.dashRecoveryDelay = v),
      },

      // Combat
      {
        category: 'Combat',
        label: 'Fighter Max HP',
        min: 1,
        max: 5,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.combat.fighterMaxHealth,
        setter: (c, v) => (c.combat.fighterMaxHealth = Math.round(v)),
      },
      {
        category: 'Combat',
        label: 'Melee Reach',
        min: 1.6,
        max: 4.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.meleeRange,
        setter: (c, v) => (c.combat.meleeRange = v),
      },
      {
        category: 'Combat',
        label: 'Melee Cooldown (s)',
        min: 0.25,
        max: 1.2,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.meleeCooldown,
        setter: (c, v) => (c.combat.meleeCooldown = v),
      },
      {
        category: 'Combat',
        label: 'Arrow Max Speed',
        min: 14,
        max: 40,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.arrowMaxSpeed,
        setter: (c, v) => (c.combat.arrowMaxSpeed = v),
      },
      {
        category: 'Combat',
        label: 'Fireball Speed',
        min: 8,
        max: 26,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.fireballSpeed,
        setter: (c, v) => (c.combat.fireballSpeed = v),
      },
      {
        category: 'Combat',
        label: 'Fireball Splash Radius',
        min: 1.0,
        max: 3.8,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.fireballSplashRadius,
        setter: (c, v) => (c.combat.fireballSplashRadius = v),
      },
      {
        category: 'Combat',
        label: 'Soul Bolt Speed',
        min: 8,
        max: 24,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.soulBoltSpeed,
        setter: (c, v) => (c.combat.soulBoltSpeed = v),
      },
      {
        category: 'Combat',
        label: 'Soul Bolt Curve/Homing',
        min: 0,
        max: 6,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.combat.soulBoltTurnRate,
        setter: (c, v) => (c.combat.soulBoltTurnRate = v),
      },

      // Arena
      {
        category: 'Arena',
        label: 'Arena Map (0 = rotate)',
        min: 0,
        max: ARENA_COUNT,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.arenaPreset,
        setter: (c, v) => (c.arena.arenaPreset = Math.round(v)),
      },
      {
        category: 'Arena',
        label: 'Arena Width',
        min: 16,
        max: 52,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.arenaWidth,
        setter: (c, v) => (c.arena.arenaWidth = v),
      },
      {
        category: 'Arena',
        label: 'Arena Depth',
        min: 12,
        max: 36,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.arenaDepth,
        setter: (c, v) => (c.arena.arenaDepth = v),
      },
      {
        category: 'Arena',
        label: 'Fighter Scale',
        min: 0.5,
        max: 1.25,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.arena.fighterScale,
        setter: (c, v) => (c.arena.fighterScale = v),
      },
      {
        category: 'Arena',
        label: 'Camera Zoom Padding',
        min: 0,
        max: 16,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => c.arena.cameraZoomPadding,
        setter: (c, v) => (c.arena.cameraZoomPadding = v),
      },
      {
        category: 'Arena',
        label: 'Camera Tilt (deg)',
        min: 40,
        max: 75,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.cameraTiltDegrees,
        setter: (c, v) => (c.arena.cameraTiltDegrees = v),
      },
      {
        category: 'Arena',
        label: 'Pillar Count',
        min: 0,
        max: 12,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.pillarCount,
        setter: (c, v) => (c.arena.pillarCount = Math.round(v)),
      },
      {
        category: 'Arena',
        label: 'Destructible Crates',
        min: 0,
        max: 12,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => c.arena.destructibleCrateCount,
        setter: (c, v) => (c.arena.destructibleCrateCount = Math.round(v)),
      },
    ];

    this.addClassSliders(list, 'Templar', (c) => c.classes.templar);
    this.addClassSliders(list, 'Ranger', (c) => c.classes.ranger);
    this.addClassSliders(list, 'Necromancer', (c) => c.classes.necromancer);
    this.addClassSliders(list, 'Pyromancer', (c) => c.classes.pyromancer);
    this.addClassSliders(list, 'Shadowblade', (c) => c.classes.shadowblade);
    this.addClassSliders(list, 'Warlord', (c) => c.classes.warlord);
    this.addClassSliders(list, 'Oracle', (c) => c.classes.oracle);
    this.addClassSliders(list, 'Kitsune', (c) => c.classes.kitsune);

    return list;
  }

  private addClassSliders(
    list: SliderDescriptor[],
    name: string,
    pick: (c: GameConfigData) => ClassTuning
  ): void {
    const cat = `Class: ${name}`;
    list.push(
      {
        category: cat,
        label: 'Move Speed Mult',
        min: 0.7,
        max: 1.4,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).moveSpeedMultiplier,
        setter: (c, v) => (pick(c).moveSpeedMultiplier = v),
      },
      {
        category: cat,
        label: 'Attack Speed Mult',
        min: 0.7,
        max: 1.5,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).attackSpeedMultiplier,
        setter: (c, v) => (pick(c).attackSpeedMultiplier = v),
      },
      {
        category: cat,
        label: 'Ability Cooldown (s)',
        min: 1.5,
        max: 12,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).abilityCooldown,
        setter: (c, v) => (pick(c).abilityCooldown = v),
      },
      {
        category: cat,
        label: 'Ability Duration (s)',
        min: 0.5,
        max: 6,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).abilityDuration,
        setter: (c, v) => (pick(c).abilityDuration = v),
      },
      {
        category: cat,
        label: 'Ability Radius / Range',
        min: 1.0,
        max: 8.0,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).abilityRadius,
        setter: (c, v) => (pick(c).abilityRadius = v),
      },
      {
        category: cat,
        label: 'Ability Power',
        min: 0.2,
        max: 2.5,
        wholeNumbers: false,
        isToggle: false,
        getter: (c) => pick(c).abilityPower,
        setter: (c, v) => (pick(c).abilityPower = v),
      },
      {
        category: cat,
        label: 'Starting Ward Charges',
        min: 0,
        max: 2,
        wholeNumbers: true,
        isToggle: false,
        getter: (c) => pick(c).startingShieldCharges,
        setter: (c, v) => (pick(c).startingShieldCharges = Math.round(v)),
      }
    );
  }
}

export const ConfigManager = new ConfigManagerImpl();
