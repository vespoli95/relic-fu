import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { ArenaBuilder } from '../../src/arena/arenaBuilder';
import { RelicBlessingType } from '../../src/arena/arenaInteractables';
import { ClassCatalog } from '../../src/classes/classCatalog';
import { ClassVisualBuilder } from '../../src/classes/classVisualBuilder';
import { updateCharacterAnimation } from '../../src/classes/classAnimator';
import { spawnClassDeathSpectacle } from '../../src/classes/classDeathEffects';
import { CombatProjectile, ProjectileKind } from '../../src/combat/combatProjectile';
import {
  FighterController,
  FighterMatchHooks,
  resolveFighterSeparation,
} from '../../src/combat/fighterController';
import { HazardZone } from '../../src/combat/hazardZone';
import { ConfigManager } from '../../src/config/configManager';
import { ClassId } from '../../src/config/types';
import { VisualFactory } from '../../src/core/visualFactory';
import { createEmptyInputFrame, FighterInputFrame, IInputSource } from '../../src/input/types';

class ScriptedInput implements IInputSource {
  readonly kind = 'bot' as const;
  next: FighterInputFrame = createEmptyInputFrame();
  pollInput(): FighterInputFrame {
    const out = { ...this.next };
    this.next = createEmptyInputFrame();
    return out;
  }
}

function makeHooks(fighters: FighterController[]): FighterMatchHooks {
  return {
    getFighters: () => fighters,
    triggerHitStop: vi.fn(),
    recordDeflect: vi.fn(),
    onFighterHit: vi.fn(),
    onFighterDash: vi.fn(),
    onFighterAbility: vi.fn(),
    onFighterEliminated: vi.fn(),
  };
}

describe('classes, visuals, animation, and death effects', () => {
  let scene: THREE.Scene;

  beforeEach(() => {
    scene = new THREE.Scene();
    VisualFactory.attachScene(scene);
    ArenaBuilder.attachScene(scene);
    ConfigManager.resetToDefaults(false);
  });

  afterEach(() => {
    VisualFactory.clearTransientEffects();
    CombatProjectile.clearAll();
    HazardZone.clearAll();
  });

  it('builds rigs, animates states, and spawns death spectacles for all 8 classes', () => {
    expect(ClassCatalog.all.length).toBe(8);
    for (const def of ClassCatalog.all) {
      expect(ClassCatalog.get(def.id).id).toBe(def.id);
      const group = new THREE.Group();
      const rig = ClassVisualBuilder.buildCharacterMesh(group, def, true);
      scene.add(group);

      const baseState = {
        dt: 0.05,
        classId: def.id,
        walkPhase: 1.2,
        speedRatio: 0.8,
        aimAngleY: 0.3,
        isDashing: false,
        isAirborne: false,
        jumpFlipProgress: 0,
        jumpAnimVariant: 0,
        isSwimming: false,
        isDrawingBow: false,
        bowChargeNorm: 0,
        attackAnimNorm: 0,
        attackSwingParity: 1,
        abilityAnimNorm: 0,
        hitFlashActive: false,
        isStealthed: false,
      };

      updateCharacterAnimation(rig, baseState);
      updateCharacterAnimation(rig, {
        ...baseState,
        isDashing: true,
        isAirborne: true,
        jumpFlipProgress: 0.5,
        jumpAnimVariant: 1,
      });
      updateCharacterAnimation(rig, {
        ...baseState,
        isSwimming: true,
        attackAnimNorm: 0.5,
        abilityAnimNorm: 0.4,
      });
      updateCharacterAnimation(rig, {
        ...baseState,
        isDrawingBow: true,
        bowChargeNorm: 0.9,
        hitFlashActive: true,
        isStealthed: true,
      });

      spawnClassDeathSpectacle(
        scene,
        def,
        new THREE.Vector3(0, 0.5, 0),
        new THREE.Vector3(1, 0, 0),
        1
      );
    }

    VisualFactory.updateEffects(0.1, 0.1);
    VisualFactory.updateEffects(0.5, 0.5);
  });
});

describe('FighterController, abilities, projectiles, and hazards', () => {
  let scene: THREE.Scene;

  beforeEach(() => {
    scene = new THREE.Scene();
    VisualFactory.attachScene(scene);
    ArenaBuilder.attachScene(scene);
    ConfigManager.current.arena.arenaPreset = 1;
    ArenaBuilder.buildArena(1);
    ConfigManager.resetToDefaults(false);
  });

  afterEach(() => {
    VisualFactory.clearTransientEffects();
    CombatProjectile.clearAll();
    HazardZone.clearAll();
  });

  it('exercises movement, jump, dash, primary attack, special ability, damage, and death for all 8 classes', () => {
    const allIds: ClassId[] = [
      ClassId.Templar,
      ClassId.Ranger,
      ClassId.Necromancer,
      ClassId.Pyromancer,
      ClassId.Shadowblade,
      ClassId.Warlord,
      ClassId.Oracle,
      ClassId.Kitsune,
    ];

    for (const id of allIds) {
      const fighters: FighterController[] = [];
      const hooks = makeHooks(fighters);
      const inputA = new ScriptedInput();
      const inputB = new ScriptedInput();
      const a = new FighterController(
        scene,
        0,
        'Hero',
        ClassCatalog.get(id),
        inputA,
        false,
        new THREE.Vector3(-2, 0, 0),
        0,
        hooks
      );
      const b = new FighterController(
        scene,
        1,
        'Dummy',
        ClassCatalog.get(ClassId.Ranger),
        inputB,
        true,
        new THREE.Vector3(0, 0, 0),
        1,
        hooks
      );
      fighters.push(a, b);

      // Move + aim + attack press & hold/release
      inputA.next = { ...createEmptyInputFrame(), moveX: 1, aimX: 1, throwPressed: true, throwHeld: true };
      a.update(1 / 60, 1 / 60, true);
      inputA.next = { ...createEmptyInputFrame(), aimX: 1, throwHeld: true };
      a.update(0.3, 0.3, true);
      inputA.next = { ...createEmptyInputFrame(), aimX: 1, throwReleased: true };
      a.update(0.05, 0.05, true);

      // Jump, dash, and special ability
      inputA.next = { ...createEmptyInputFrame(), moveX: 1, jumpPressed: true };
      a.update(0.05, 0.05, true);
      inputA.next = { ...createEmptyInputFrame(), moveX: 1, dashPressed: true };
      a.update(0.05, 0.05, true);
      inputA.next = { ...createEmptyInputFrame(), aimX: 1, abilityPressed: true };
      a.update(0.05, 0.05, true);

      // Step timers so cooldowns, dash, jump, and active abilities progress
      for (let i = 0; i < 6; i++) {
        a.update(0.15, 0.15, true);
        b.update(0.15, 0.15, true);
        CombatProjectile.updateAll(0.1, fighters);
        HazardZone.updateAll(0.1, fighters);
      }

      // Status effects, blessings, separation, damage, and lethal hit
      a.applySpeedBuff(1.3, 1.0);
      a.applySlow(0.5, 1.0);
      a.grantAegisWard(1.0);
      a.grantRoundBlessing(RelicBlessingType.SplitRelic);
      a.grantRoundBlessing(RelicBlessingType.PhantomBlade);
      a.grantRoundBlessing(RelicBlessingType.GiantRelic);
      a.grantRoundBlessing(RelicBlessingType.HasteRune);
      a.launchFromRune();
      a.reduceAbilityCooldown(0.5);
      a.teleportTo(0.2, 0.2);
      resolveFighterSeparation(fighters);

      b.receiveHit(a, new THREE.Vector3(1, 0, 0), 1, 'TestHit');
      b.restoreHeart();
      // Exhaust invuln/shield before confirming lethal KO
      for (let k = 0; k < 10 && b.isAlive; k++) {
        b.update(0.8, 0.8, true);
        b.receiveLethalHit(a, new THREE.Vector3(1, 0, 0), 'TestKO');
      }
      expect(b.isAlive).toBe(false);
      b.update(0.3, 0.3, true);
      b.update(0.8, 0.8, true);

      a.dispose();
      b.dispose();
      CombatProjectile.clearAll();
      HazardZone.clearAll();
    }
  });

  it('spawns and updates all ProjectileKind variants and HazardZone types', () => {
    const fighters: FighterController[] = [];
    const hooks = makeHooks(fighters);
    const owner = new FighterController(
      scene,
      0,
      'P1',
      ClassCatalog.get(ClassId.Pyromancer),
      new ScriptedInput(),
      false,
      new THREE.Vector3(-4, 0, 0),
      0,
      hooks
    );
    const target = new FighterController(
      scene,
      1,
      'P2',
      ClassCatalog.get(ClassId.Templar),
      new ScriptedInput(),
      true,
      new THREE.Vector3(0, 0, 0),
      1,
      hooks
    );
    fighters.push(owner, target);

    const kinds: ProjectileKind[] = [
      ProjectileKind.Arrow,
      ProjectileKind.ChargedArrow,
      ProjectileKind.Fireball,
      ProjectileKind.SoulBolt,
      ProjectileKind.Ice,
      ProjectileKind.Petal,
    ];

    for (const kind of kinds) {
      const proj = CombatProjectile.spawn(
        scene,
        owner,
        kind,
        new THREE.Vector3(-3, 0.8, 0),
        new THREE.Vector3(1, 0, 0),
        18,
        18,
        1,
        kind,
        hooks
      );
      proj.boostSpeed(1.2);
      proj.deflect(target, new THREE.Vector3(-1, 0, 0));
    }

    HazardZone.spawnBrambleSnare(scene, new THREE.Vector3(0, 0, 0), owner, 3.0, 2.0, 0.5);
    HazardZone.spawnFireEmber(scene, new THREE.Vector3(0, 0, 0), owner, 3.0, 2.0, 1);
    HazardZone.spawnWraithDecoy(scene, new THREE.Vector3(0, 0, 0), owner, 2.5, 1.5, 1);

    for (let i = 0; i < 15; i++) {
      CombatProjectile.updateAll(0.1, fighters);
      HazardZone.updateAll(0.2, fighters);
    }

    owner.dispose();
    target.dispose();
  });
});
