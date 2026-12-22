import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { ConfigManager } from '../../src/config/configManager';
import {
  ARENA_COUNT,
  createDefaultConfig,
  createHyperChaosPreset,
  createTacticalDuelPreset,
  ClassId,
  getClassTuning,
} from '../../src/config/types';
import { KILL_POINTS, rankStandings, totalPoints, WIN_POINTS } from '../../src/core/scoring';
import { CameraRig } from '../../src/core/cameraRig';
import {
  rgb,
  setUnityEuler,
  toCssRgba,
  toThreeColor,
  VisualFactory,
} from '../../src/core/visualFactory';
import { patina, projectWear, weathered, weatherGround } from '../../src/core/weathering';

describe('scoring', () => {
  it('computes points using win, kill, and survival weights', () => {
    expect(totalPoints(2, 3, 5)).toBe(2 * WIN_POINTS + 3 * KILL_POINTS + 5);
    expect(totalPoints(0, 0, 0)).toBe(0);
  });

  it('ranks standings descending with shared ranks for ties and slot tie-breaking', () => {
    const ranked = rankStandings([
      {
        slotIndex: 3,
        name: 'Charlie',
        classId: 2,
        teamIndex: 1,
        wonRound: false,
        wins: 0,
        kills: 2,
        outlasted: 0,
        points: 20,
        gained: 10,
      },
      {
        slotIndex: 1,
        name: 'Alice',
        classId: 0,
        teamIndex: 0,
        wonRound: true,
        wins: 1,
        kills: 1,
        outlasted: 1,
        points: 111,
        gained: 111,
      },
      {
        slotIndex: 0,
        name: 'Bob',
        classId: 1,
        teamIndex: 0,
        wonRound: false,
        wins: 0,
        kills: 2,
        outlasted: 0,
        points: 20,
        gained: 20,
      },
      {
        slotIndex: 2,
        name: 'Dana',
        classId: 3,
        teamIndex: 1,
        wonRound: false,
        wins: 0,
        kills: 0,
        outlasted: 1,
        points: 1,
        gained: 1,
      },
    ]);

    expect(ranked.map((r) => [r.name, r.rank])).toEqual([
      ['Alice', 1],
      ['Bob', 2],
      ['Charlie', 2],
      ['Dana', 4],
    ]);
  });
});

describe('ConfigManager & presets', () => {
  beforeEach(() => {
    localStorage.clear();
    ConfigManager.resetToDefaults(false);
    vi.restoreAllMocks();
  });

  it('provides distinct presets and class tuning lookup for all 8 classes', () => {
    const def = createDefaultConfig();
    const chaos = createHyperChaosPreset();
    const duel = createTacticalDuelPreset();
    expect(chaos.match.gamePaceScale).toBeGreaterThan(def.match.gamePaceScale);
    expect(duel.arena.arenaWidth).toBeLessThanOrEqual(def.arena.arenaWidth);
    expect(ARENA_COUNT).toBe(10);

    for (let id = 0; id < 8; id++) {
      const tuning = getClassTuning(def, id as ClassId);
      expect(tuning.displayName.length).toBeGreaterThan(0);
    }
  });

  it('initializes from fetch, handles failures, and persists/reloads localStorage overrides', async () => {
    const listener = vi.fn();
    const unsubscribe = ConfigManager.onConfigChanged(listener);

    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ match: { pointsToWin: 7 } }),
      })
    );

    const loaded = await ConfigManager.init();
    expect(loaded.match.pointsToWin).toBe(7);
    expect(ConfigManager.activeSourceLabel).toContain('game_config.json');
    expect(listener).toHaveBeenCalled();

    loaded.match.pointsToWin = 9;
    ConfigManager.save(loaded);
    expect(ConfigManager.activeSourceLabel).toContain('LocalStorage');

    const reloaded = await ConfigManager.init();
    expect(reloaded.match.pointsToWin).toBe(9);

    // Fetch error falls back gracefully
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
    await ConfigManager.reloadFromDefault();
    expect(ConfigManager.current.match.pointsToWin).toBe(createDefaultConfig().match.pointsToWin);

    unsubscribe();
  });

  it('keeps the old roster slots and saved tuning while replacing class descriptions', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false }));
    localStorage.setItem('relic_fu_config_v8', JSON.stringify({
      classes: {
        shadowblade: { displayName: 'Shadowblade', abilityCooldown: 7 },
        oracle: { title: 'Seer of the Fjord', weaponName: 'Scepter', abilityPower: 1.4 },
        kitsune: { abilityName: 'Petal Dance', abilityDescription: 'Petals', abilityRadius: 9 },
      },
    }));
    const cfg = await ConfigManager.init();
    const defaults = createDefaultConfig().classes;
    expect(getClassTuning(cfg, 4)).toEqual({ ...defaults.bandit, abilityCooldown: 7 });
    expect(getClassTuning(cfg, 6)).toEqual({ ...defaults.witch, abilityPower: 1.4 });
    expect(getClassTuning(cfg, 7)).toEqual({ ...defaults.priest, abilityRadius: 9 });
    expect(Object.keys(cfg.classes)).toHaveLength(8);
  });

  it('migrates legacy v6/v7 localStorage overrides and handles corrupt JSON', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false }));

    localStorage.setItem(
      'relic_fu_config_v6',
      JSON.stringify({
        match: { devUnkillablePlayer: true, botCount: 3 },
        combat: { fighterMaxHealth: 3, fireballCooldown: 0.68, soulBoltCooldown: 0.56 },
        movement: { dashRecoveryDelay: 0.12 },
        arena: { arenaWidth: 39, arenaDepth: 25 },
      })
    );
    const migrated = await ConfigManager.init();
    expect(migrated.arena.arenaWidth).toBe(createDefaultConfig().arena.arenaWidth);
    expect(migrated.combat.fighterMaxHealth).toBe(createDefaultConfig().combat.fighterMaxHealth);
    expect(migrated.combat.fireballCooldown).toBe(createDefaultConfig().combat.fireballCooldown);
    expect(migrated.combat.soulBoltCooldown).toBe(createDefaultConfig().combat.soulBoltCooldown);

    localStorage.clear();
    localStorage.setItem('relic_fu_config_v8', '{broken-json');
    const fallback = await ConfigManager.init();
    expect(fallback.match.pointsToWin).toBe(createDefaultConfig().match.pointsToWin);
  });

  it('sanitizes out-of-range values, applies presets, exports JSON, and builds sliders', () => {
    const cfg = ConfigManager.current;
    cfg.match.pointsToWin = 999;
    cfg.match.roundTimeSeconds = -5;
    cfg.match.botCount = 99;
    cfg.combat.fighterMaxHealth = 0;
    cfg.combat.arrowMinSpeed = 20;
    cfg.combat.arrowMaxSpeed = 5;
    cfg.arena.arenaPreset = 50;
    cfg.arena.cameraTiltDegrees = 10;
    cfg.audio.masterVolume = 3;
    cfg.audio.musicVolume = -1;
    ConfigManager.notifyLiveEdit();

    expect(cfg.match.pointsToWin).toBe(15);
    expect(cfg.match.roundTimeSeconds).toBe(15);
    expect(cfg.match.botCount).toBe(7);
    expect(cfg.combat.fighterMaxHealth).toBe(1);
    expect(cfg.combat.arrowMaxSpeed).toBe(cfg.combat.arrowMinSpeed);
    expect(cfg.arena.arenaPreset).toBe(ARENA_COUNT);
    expect(cfg.arena.cameraTiltDegrees).toBe(35);
    expect(cfg.audio.masterVolume).toBe(1);
    expect(cfg.audio.musicVolume).toBe(0);

    ConfigManager.applyPreset('HyperChaos', true);
    expect(ConfigManager.current.match.gamePaceScale).toBe(createHyperChaosPreset().match.gamePaceScale);
    ConfigManager.applyPreset('TacticalDuel', false);
    expect(ConfigManager.current.arena.arenaWidth).toBe(createTacticalDuelPreset().arena.arenaWidth);
    ConfigManager.applyPreset('Default', false);

    const clickSpy = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});
    ConfigManager.exportConfigJson();
    expect(clickSpy).toHaveBeenCalledTimes(1);

    const sliders = ConfigManager.buildSliderDescriptors();
    expect(sliders.length).toBeGreaterThan(50);
    for (const s of sliders) {
      const value = s.getter(ConfigManager.current);
      s.setter(ConfigManager.current, value);
      expect(s.getter(ConfigManager.current)).toBe(value);
    }
  });
});

describe('VisualFactory & weathering', () => {
  it('converts colors and Euler rotations cleanly', () => {
    const obj = new THREE.Object3D();
    setUnityEuler(obj, 90, 45, 0);
    expect(obj.rotation.order).toBe('YXZ');
    expect(obj.rotation.x).toBeCloseTo(Math.PI / 2, 5);

    const c = rgb(0.5, 1.2, -0.2, 0.75);
    expect(toThreeColor(c)).toBeInstanceOf(THREE.Color);
    expect(toCssRgba(c)).toBe('rgba(128, 255, 0, 0.750)');
    expect(toCssRgba(c, 0.5)).toBe('rgba(128, 255, 0, 0.500)');
  });

  it('caches lit materials, creates primitives, and updates/clears transient effects', () => {
    const scene = new THREE.Scene();
    VisualFactory.attachScene(scene);

    const matA = VisualFactory.createLitMaterial(rgb(0.2, 0.4, 0.6), 0.3, 0.7);
    const matB = VisualFactory.createLitMaterial(rgb(0.2, 0.4, 0.6), 0.3, 0.7);
    expect(matA).toBe(matB);

    const emissiveMat = VisualFactory.createUniqueLitMaterial(
      rgb(1, 0.5, 0.2),
      0.1,
      0.8,
      rgb(2, 1, 0.4)
    );
    expect(emissiveMat.emissiveIntensity).toBeGreaterThan(0);

    const dimEmissive = VisualFactory.createUniqueLitMaterial(
      rgb(0.1, 0.2, 0.3),
      0.1,
      0.5,
      rgb(0.2, 0.4, 0.6)
    );
    expect(dimEmissive.emissiveIntensity).toBeCloseTo(0.65, 3);

    const transparent = VisualFactory.createTransparentMaterial(rgb(0.2, 0.9, 0.5, 0.4));
    const mesh = VisualFactory.createPrimitiveVisual(
      'sphere',
      scene,
      'test_sphere',
      [1, 2, 3],
      [1, 1, 1],
      transparent
    );
    expect(mesh.castShadow).toBe(false);
    expect(VisualFactory.getGeometry('cube')).toBeInstanceOf(THREE.BufferGeometry);

    const customFx = { update: vi.fn().mockReturnValueOnce(true).mockReturnValueOnce(false), dispose: vi.fn() };
    VisualFactory.registerEffect(customFx);
    VisualFactory.spawnBurst(new THREE.Vector3(0, 1, 0), rgb(1, 0.4, 0.1), 6, 6, 0.12, 0.2);
    VisualFactory.spawnRingPulse(new THREE.Vector3(0, 0, 0), rgb(0.2, 0.8, 1, 0.6), 0.5, 2.5, 0.12);

    VisualFactory.updateEffects(0.05, 0.05);
    VisualFactory.updateEffects(0.2, 0.2);
    expect(customFx.dispose).toHaveBeenCalledTimes(1);

    VisualFactory.spawnBurst(new THREE.Vector3(0, 0, 0), rgb(1, 1, 1), 3);
    VisualFactory.clearTransientEffects();
  });

  it('projects wear UVs, caches weathered materials, and applies weatherGround', () => {
    expect(patina).toBeInstanceOf(THREE.CanvasTexture);
    const geo = new THREE.BoxGeometry(1, 1, 1);
    projectWear(geo, 0.5);
    expect(geo.getAttribute('uv')).toBeDefined();

    const base = new THREE.MeshStandardMaterial({ color: 0x888888, roughness: 0.2 });
    const w1 = weathered(base);
    const w2 = weathered(base);
    expect(w1).toBe(w2);
    expect(w1.roughness).toBeGreaterThanOrEqual(0.53);

    const canvas = document.createElement('canvas');
    canvas.width = 64;
    canvas.height = 64;
    weatherGround(canvas.getContext('2d')!, 32, 0.5);
  });
});

describe('CameraRig', () => {
  it('tracks targets, applies shake, and projects groundDirection accurately across tilt angles', () => {
    const camera = new THREE.PerspectiveCamera(42, 16 / 9);
    CameraRig.attach(camera);
    CameraRig.setTargets([
      { isAlive: true, position: new THREE.Vector3(-4, 0, -2) },
      { isAlive: true, position: new THREE.Vector3(4, 0, 2) },
      { isAlive: false, position: new THREE.Vector3(50, 0, 50) },
    ]);
    CameraRig.addShake(1.2, 0.2);

    let worstError = 0;
    for (const tilt of [35, 58, 80]) {
      ConfigManager.current.arena.cameraTiltDegrees = tilt;
      CameraRig.update(0.1);
      CameraRig.update(0.25);
      camera.updateMatrixWorld();

      for (const [x, z] of [
        [-10, -5],
        [0, 0],
        [10, 5],
      ]) {
        const start = new THREE.Vector3(x, 0, z);
        for (let i = 0; i < 8; i++) {
          const angle = (i * Math.PI) / 4;
          const dir = new THREE.Vector3();
          CameraRig.groundDirection(start, Math.cos(angle), Math.sin(angle), dir);
          const projected = dir
            .clone()
            .add(start)
            .project(camera)
            .sub(start.clone().project(camera));
          const err = Math.atan2(-projected.y, projected.x * camera.aspect) - angle;
          worstError = Math.max(worstError, Math.abs(Math.atan2(Math.sin(err), Math.cos(err))));
        }
      }
    }
    // Slight allowance for active shake during the first tick
    expect(worstError).toBeLessThan(0.05);
    ConfigManager.current.arena.cameraTiltDegrees = 58;

    const zero = new THREE.Vector3();
    CameraRig.groundDirection(new THREE.Vector3(0, 0, 0), 0, 0, zero);
    expect(zero.length()).toBe(0);
  });
});
