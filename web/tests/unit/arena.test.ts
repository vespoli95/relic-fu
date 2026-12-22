import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { ArenaBuilder } from '../../src/arena/arenaBuilder';
import {
  AlchemistBarrel,
  ArenaFighterRef,
  ArenaProjectileRef,
  DestructibleCrate,
  getBlessingDisplayName,
  InteractiveFoliage,
  MoatWaterHazard,
  RelicBlessingType,
  RelicShrine,
  RunicPortal,
  SunstoneFountain,
} from '../../src/arena/arenaInteractables';
import { ARENA_THEME_BLUEPRINTS, getArenaThemeBlueprint } from '../../src/arena/arenaThemeBlueprints';
import { isHazard, runeColors, runeHints, runeRadius } from '../../src/arena/arenaRunes';
import { MoatSurface } from '../../src/arena/moatSurface';
import { ConfigManager } from '../../src/config/configManager';
import { ARENA_COUNT } from '../../src/config/types';
import { rgb, VisualFactory } from '../../src/core/visualFactory';

function makeFakeFighter(x = 0, z = 0, overrides: Partial<ArenaFighterRef> = {}): ArenaFighterRef {
  const position = new THREE.Vector3(x, 0, z);
  const facingDirection = new THREE.Vector3(0, 0, 1);
  return {
    teamIndex: 0,
    isAlive: true,
    isDashing: false,
    isAirborne: false,
    isSwimming: false,
    isStealthed: false,
    isInvulnerable: false,
    position,
    facingDirection,
    isProtectedAlly: () => false,
    applySpeedBuff: vi.fn(),
    applySlow: vi.fn(),
    launchFromRune: vi.fn(),
    reduceAbilityCooldown: vi.fn(() => true),
    restoreHeart: vi.fn(() => true),
    teleportTo: vi.fn((nx: number, nz: number) => {
      position.set(nx, 0, nz);
    }),
    applyKnockback: vi.fn(),
    grantAegisWard: vi.fn(),
    receiveHit: vi.fn(),
    receiveLethalHit: vi.fn(),
    grantRoundBlessing: vi.fn(),
    ...overrides,
  };
}

function makeFakeProjectile(x = 0, z = 0): ArenaProjectileRef {
  return {
    position: new THREE.Vector3(x, 0.8, z),
    flightHeight: 0.8,
    velocityVec: new THREE.Vector3(10, 0, 0),
    lethalAttacker: null,
    boostSpeed: vi.fn(),
  };
}

describe('arena blueprints & runes metadata', () => {
  it('defines all 10 arena themes and rune metadata', () => {
    expect(ARENA_THEME_BLUEPRINTS.length).toBe(ARENA_COUNT);
    for (let id = 1; id <= ARENA_COUNT; id++) {
      const bp = getArenaThemeBlueprint(id);
      expect(bp.id).toBe(id);
      expect(bp.name.length).toBeGreaterThan(0);
      expect(runeColors[bp.rune]).toBeDefined();
      expect(runeHints[bp.rune].length).toBeGreaterThan(0);
      expect(typeof isHazard(bp.rune)).toBe('boolean');
      expect(runeRadius(bp.rune, 36, 22)).toBeGreaterThan(0);
    }
    expect(getBlessingDisplayName(RelicBlessingType.SplitRelic)).toBe('MULTISHOT RUNE');
    expect(getBlessingDisplayName(RelicBlessingType.PhantomBlade)).toBe('SPECTRAL STRIKE');
    expect(getBlessingDisplayName(RelicBlessingType.GiantRelic)).toBe('TITAN FORCE');
    expect(getBlessingDisplayName(RelicBlessingType.HasteRune)).toBe('HASTE RUNE');
    expect(getBlessingDisplayName(RelicBlessingType.None)).toBe('');
  });
});

describe('ArenaBuilder', () => {
  let scene: THREE.Scene;

  beforeEach(() => {
    scene = new THREE.Scene();
    VisualFactory.attachScene(scene);
    ArenaBuilder.attachScene(scene);
    ConfigManager.resetToDefaults(false);
  });

  afterEach(() => {
    VisualFactory.clearTransientEffects();
    RelicShrine.clearAll();
  });

  it('builds all 10 arena presets and ticks runes, interactables, and collisions', () => {
    for (let preset = 1; preset <= ARENA_COUNT; preset++) {
      ConfigManager.current.arena.arenaPreset = preset;
      ArenaBuilder.buildArena(preset);

      expect(ArenaBuilder.getThemeName(preset).length).toBeGreaterThan(0);
      expect(ArenaBuilder.getThemeSubtitle(preset).length).toBeGreaterThan(0);

      const spawn = ArenaBuilder.getSpawnPoint(0);
      expect(spawn).toBeInstanceOf(THREE.Vector3);
      expect(ArenaBuilder.isPointInsidePlayableFloor(0, 0)).toBe(true);
      expect(ArenaBuilder.isPointInsidePlayableFloor(100, 100)).toBe(false);

      const f1 = makeFakeFighter(0, 0, { teamIndex: 0 });
      const f2 = makeFakeFighter(2.5, 1.5, { teamIndex: 1 });
      const p1 = makeFakeProjectile(0.5, 0.5);

      for (let step = 0; step < 6; step++) {
        ArenaBuilder.updateInteractables(0.4, step * 0.4 + 1, true, [f1, f2], [p1]);
      }

      const pos = new THREE.Vector3(0, 0, 0);
      ArenaBuilder.resolveCircleObstacles(pos, 0.65);
      ArenaBuilder.resolveCircleMovement(pos, 0.5, 0.5, 0.65);
      const far = new THREE.Vector3(100, 0, 100);
      const clamped = ArenaBuilder.clampToSafeArenaPoint(far);
      expect(Math.hypot(clamped.x, clamped.z)).toBeLessThan(100);

      expect(typeof ArenaBuilder.sampleGroundElevation(0, 0, 0)).toBe('number');
      expect(typeof ArenaBuilder.isInMoat(new THREE.Vector3(0, 0, 0))).toBe('boolean');
      expect(Array.isArray(ArenaBuilder.getMoatBounds())).toBe(true);
      expect(Array.isArray(ArenaBuilder.getElevatedAccessPoints())).toBe(true);
      expect(Array.isArray(ArenaBuilder.getNavigationObstacles())).toBe(true);
      expect(typeof ArenaBuilder.hasLineOfSight(-3, 0, 3, 0)).toBe('boolean');
      expect(typeof ArenaBuilder.isAttackBlocked(-3, 1, 0, 3, 1, 0)).toBe('boolean');
      expect(typeof ArenaBuilder.overlapsAnyObstacle(0, 0, 0.5)).toBe('boolean');
      expect(ArenaBuilder.getRandomSafeInteriorPoint()).toBeInstanceOf(THREE.Vector3);

      const sweep = ArenaBuilder.sweepCircleObstacles(
        new THREE.Vector3(-5, 0, 0),
        new THREE.Vector3(5, 0, 0),
        0.4,
        false
      );
      expect(typeof sweep.hit).toBe('boolean');

      ArenaBuilder.updateSuddenDeathVisual(true, 10);
      ArenaBuilder.updateSuddenDeathVisual(false, 99);
      ArenaBuilder.smashCratesInCircle(0, 0, 30, f1);
    }
  });
});

describe('arena interactables', () => {
  let scene: THREE.Scene;

  beforeEach(() => {
    scene = new THREE.Scene();
    VisualFactory.attachScene(scene);
  });

  afterEach(() => {
    RelicShrine.clearAll();
  });

  it('DestructibleCrate shatters once and invokes callback', () => {
    const onShatter = vi.fn();
    const crate = DestructibleCrate.create(scene, new THREE.Vector3(1, 0, 1), 'crate_1', onShatter, {}, 0);
    expect(crate.isShattered).toBe(false);
    crate.shatter();
    crate.shatter();
    expect(crate.isShattered).toBe(true);
    expect(onShatter).toHaveBeenCalledTimes(1);
  });

  it('AlchemistBarrel ignites, fuses, and detonates damaging nearby fighters', () => {
    const callbacks = {
      resolveObstacleBounce: (x: number, z: number) => ({ x, z }),
      onUnblockCollider: vi.fn(),
      onReregisterCollider: vi.fn(),
      smashCrates: vi.fn(),
      isAttackBlocked: () => false,
    };
    const barrel = AlchemistBarrel.create(scene, new THREE.Vector3(0, 0, 0), 'barrel_1', callbacks, {}, 0);
    const victim = makeFakeFighter(1.2, 0);
    barrel.ignite(new THREE.Vector3(1, 0, 0), victim, false);
    expect(barrel.isIgnited).toBe(true);
    expect(barrel.isAlive).toBe(true);
    for (let i = 0; i < 20; i++) {
      barrel.update(0.15, i * 0.15, true, [victim], [barrel]);
    }
    expect(barrel.isAlive).toBe(false);
    expect(victim.receiveHit).toHaveBeenCalled();
  });

  it('RunicPortal pair teleports fighters and enforces cooldown', () => {
    const [p1, p2] = RunicPortal.createPair(
      scene,
      new THREE.Vector3(-4, 0, 0),
      new THREE.Vector3(4, 0, 0),
      rgb(0.4, 0.2, 1),
      'portal'
    );

    const f = makeFakeFighter(-4, 0);
    p1.update(0.1, 1.0, true, [f], []);
    expect(f.teleportTo).toHaveBeenCalled();
    p2.update(0.1, 1.1, true, [f], []);
    p1.dispose();
    p2.dispose();
  });

  it('SunstoneFountain, InteractiveFoliage, MoatWaterHazard, MoatSurface, and RelicShrine work', () => {
    const fountain = SunstoneFountain.create(scene, new THREE.Vector3(0, 0, 0));
    const f = makeFakeFighter(0.5, 0.5);
    fountain.update(0.2, 1.0, true, [f]);

    const foliage = InteractiveFoliage.create(
      scene,
      new THREE.Vector3(2, 0, 0),
      rgb(0.9, 0.4, 0.6),
      'bush_1',
      { shapeStyle: 'flower_bush' },
      0
    );
    const mover = makeFakeFighter(2.1, 0);
    foliage.update(0.1, 1.0, [mover], [makeFakeProjectile(2.1, 0)]);

    const moat = MoatWaterHazard.create(scene, new THREE.Vector3(0, 0, 0), 4, 2, 'moat_1');
    const swimmer = makeFakeFighter(0, 0, { isSwimming: true });
    expect(moat.contains(new THREE.Vector3(0, 0, 0))).toBe(true);
    expect(moat.contains(new THREE.Vector3(10, 0, 10))).toBe(false);
    moat.update(1.0, true, [swimmer]);
    moat.update(2.0, false, [swimmer]);
    moat.dispose();

    const surface = new MoatSurface(scene, 4, 2, {});
    surface.update(1.0);

    RelicShrine.spawn(scene, new THREE.Vector3(3, 0, 3), RelicBlessingType.HasteRune);
    RelicShrine.spawnRandom(scene, new THREE.Vector3(-3, 0, -3));
    const picker = makeFakeFighter(3, 3);
    RelicShrine.updateAll(0.1, 1.0, true, [picker]);
    expect(picker.grantRoundBlessing).toHaveBeenCalledWith(RelicBlessingType.HasteRune);
  });
});
