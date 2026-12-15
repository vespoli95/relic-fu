import * as THREE from 'three';
import { SfxType, SoundFX } from '../audio/soundFX';
import { CameraRig } from '../core/cameraRig';
import { rgb, RgbaColor, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable } from '../input/types';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';

export enum RelicBlessingType {
  None = 0,
  SplitRelic = 1,
  PhantomBlade = 2,
  GiantRelic = 3,
  HasteRune = 4,
}

export interface ObstacleCollider {
  id: number;
  name: string;
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  isWall: boolean;
  crateRef?: DestructibleCrate;
  barrelRef?: AlchemistBarrel;
}

export interface ArenaFighterRef extends AllyComparable {
  readonly isAlive: boolean;
  readonly isDashing: boolean;
  readonly isInvulnerable: boolean;
  readonly position: THREE.Vector3;
  readonly facingDirection: THREE.Vector3;
  teleportTo(x: number, z: number): void;
  applyKnockback(impulse: THREE.Vector3): void;
  grantAegisWard(duration: number): void;
  receiveHit(
    attacker: AllyComparable | null,
    hitDir: THREE.Vector3,
    damage: number,
    sourceLabel: string
  ): void;
  receiveLethalHit(attacker: ArenaFighterRef | null, hitDir: THREE.Vector3, sourceLabel: string): void;
  grantRoundBlessing(blessing: RelicBlessingType): void;
}

export interface ArenaProjectileRef {
  readonly position: THREE.Vector3;
  readonly flightHeight: number;
  readonly velocityVec: THREE.Vector3;
  readonly lethalAttacker: AllyComparable | null;
  boostSpeed(multiplier: number): void;
}

export function getBlessingDisplayName(type: RelicBlessingType): string {
  switch (type) {
    case RelicBlessingType.SplitRelic:
      return 'MULTISHOT RUNE';
    case RelicBlessingType.PhantomBlade:
      return 'SPECTRAL STRIKE';
    case RelicBlessingType.GiantRelic:
      return 'TITAN FORCE';
    case RelicBlessingType.HasteRune:
      return 'HASTE RUNE';
    default:
      return '';
  }
}

export class DestructibleCrate {
  readonly mesh: THREE.Mesh;
  readonly position: THREE.Vector3;
  private shattered = false;
  private onShatterCallback: (crate: DestructibleCrate) => void;

  private constructor(
    mesh: THREE.Mesh,
    pos: THREE.Vector3,
    onShatter: (crate: DestructibleCrate) => void
  ) {
    this.mesh = mesh;
    this.position = pos.clone();
    this.onShatterCallback = onShatter;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    onShatter: (crate: DestructibleCrate) => void
  ): DestructibleCrate {
    const woodMat = VisualFactory.createLitMaterial(rgb(0.56, 0.36, 0.18), 0.05, 0.25);
    const bandMat = VisualFactory.createLitMaterial(rgb(0.28, 0.29, 0.33), 0.72, 0.55);

    const crate = VisualFactory.createPrimitiveVisual(
      'cube',
      parent,
      name,
      [pos.x, 0.65, pos.z],
      [1.25, 1.3, 1.25],
      woodMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      crate,
      'IronBandTop',
      [0, 0.34, 0],
      [1.04, 0.12, 1.04],
      bandMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      crate,
      'IronBandBot',
      [0, -0.34, 0],
      [1.04, 0.12, 1.04],
      bandMat,
      false
    );

    return new DestructibleCrate(crate, new THREE.Vector3(pos.x, 0.65, pos.z), onShatter);
  }

  get isShattered(): boolean {
    return this.shattered;
  }

  shatter(): void {
    if (this.shattered) return;
    this.shattered = true;
    VisualFactory.spawnBurst(this.position, rgb(0.58, 0.38, 0.2), 12, 8, 0.35, 0.22);
    SoundFX.play(SfxType.CrateBreak, 0.9);
    this.mesh.parent?.remove(this.mesh);
    this.onShatterCallback(this);
  }
}

export class RunicPortal {
  linkedPortal: RunicPortal | null = null;
  readonly portalColor: RgbaColor;
  readonly position: THREE.Vector3;
  private spinRing: THREE.Mesh;
  private cooldowns = new WeakMap<object, number>();

  private constructor(pos: THREE.Vector3, color: RgbaColor, spinRing: THREE.Mesh) {
    this.position = pos;
    this.portalColor = color;
    this.spinRing = spinRing;
  }

  static createPair(
    parent: THREE.Object3D,
    posA: THREE.Vector3,
    posB: THREE.Vector3,
    color: RgbaColor,
    pairName: string
  ): [RunicPortal, RunicPortal] {
    const pA = RunicPortal.createSingle(parent, posA, color, `${pairName}_A`);
    const pB = RunicPortal.createSingle(parent, posB, color, `${pairName}_B`);
    pA.linkedPortal = pB;
    pB.linkedPortal = pA;
    return [pA, pB];
  }

  private static createSingle(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    color: RgbaColor,
    name: string
  ): RunicPortal {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0.08, pos.z);
    parent.add(group);

    const rimMat = VisualFactory.createLitMaterial(
      color,
      0.4,
      0.8,
      rgb(color.r * 1.4, color.g * 1.4, color.b * 1.4)
    );
    const coreMat = VisualFactory.createTransparentMaterial(rgb(color.r, color.g, color.b, 0.45));

    const ring = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'PortalRim',
      [0, 0, 0],
      [2.0, 0.08, 2.0],
      rimMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'PortalCore',
      [0, 0.03, 0],
      [1.55, 0.09, 1.55],
      coreMat,
      false
    );

    return new RunicPortal(new THREE.Vector3(pos.x, 0.08, pos.z), color, ring);
  }

  update(
    dt: number,
    nowSec: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    this.spinRing.rotation.y += ((120 * Math.PI) / 180) * dt;
    if (!this.linkedPortal || !gameplayActive) return;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const readyAt = this.cooldowns.get(f) ?? 0;
      if (nowSec < readyAt) continue;

      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      if (Math.hypot(dx, dz) <= 0.95) {
        this.linkedPortal.cooldowns.set(f, nowSec + 0.9);
        this.cooldowns.set(f, nowSec + 0.9);
        f.teleportTo(this.linkedPortal.position.x, this.linkedPortal.position.z);
        VisualFactory.spawnRingPulse(this.position, this.portalColor, 0.2, 1.6, 0.25);
        VisualFactory.spawnRingPulse(this.linkedPortal.position, this.portalColor, 0.2, 1.6, 0.25);
        SoundFX.play(SfxType.Portal, 0.85);
      }
    }

    for (const p of projectiles) {
      const readyAt = this.cooldowns.get(p) ?? 0;
      if (nowSec < readyAt) continue;

      const dx = p.position.x - this.position.x;
      const dz = p.position.z - this.position.z;
      if (Math.hypot(dx, dz) <= 1.05) {
        this.linkedPortal.cooldowns.set(p, nowSec + 0.35);
        this.cooldowns.set(p, nowSec + 0.35);
        const exitPos = this.linkedPortal.position;
        p.position.set(exitPos.x, p.flightHeight, exitPos.z);
        VisualFactory.spawnBurst(
          new THREE.Vector3(exitPos.x, 0.8, exitPos.z),
          this.portalColor,
          8,
          6,
          0.22,
          0.16
        );
        SoundFX.play(SfxType.Portal, 0.65, 0.14);
      }
    }
  }
}

export class MoatWaterHazard {
  private center: THREE.Vector3;
  private halfExtentsX: number;
  private halfExtentsZ: number;

  private constructor(center: THREE.Vector3, width: number, depth: number) {
    this.center = center;
    this.halfExtentsX = width * 0.5 - 0.25;
    this.halfExtentsZ = depth * 0.5 - 0.25;
  }

  static create(
    parent: THREE.Object3D,
    center: THREE.Vector3,
    width: number,
    depth: number,
    name: string
  ): MoatWaterHazard {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(center.x, 0.02, center.z);
    parent.add(group);

    const waterMat = VisualFactory.createLitMaterial(
      rgb(0.08, 0.36, 0.56),
      0.2,
      0.85,
      rgb(0.05, 0.22, 0.38)
    );
    const rimMat = VisualFactory.createLitMaterial(rgb(0.28, 0.3, 0.34), 0.1, 0.3);

    VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'MoatRim',
      [0, 0.01, 0],
      [width + 0.35, 0.05, depth + 0.35],
      rimMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'MoatWater',
      [0, 0.03, 0],
      [width, 0.06, depth],
      waterMat,
      false
    );

    return new MoatWaterHazard(new THREE.Vector3(center.x, 0.02, center.z), width, depth);
  }

  update(gameplayActive: boolean, fighters: readonly ArenaFighterRef[]): void {
    if (!gameplayActive) return;

    for (const f of fighters) {
      if (!f.isAlive || f.isDashing || f.isInvulnerable) continue;
      const lx = Math.abs(f.position.x - this.center.x);
      const lz = Math.abs(f.position.z - this.center.z);
      if (lx < this.halfExtentsX && lz < this.halfExtentsZ) {
        VisualFactory.spawnBurst(
          new THREE.Vector3(f.position.x, f.position.y + 0.3, f.position.z),
          rgb(0.35, 0.78, 1),
          14,
          7,
          0.4,
          0.22
        );
        f.receiveLethalHit(null, new THREE.Vector3(0, 1, 0), 'Sunken Moat');
      }
    }
  }
}

/**
 * Interactive Central Solar Well on Sunstone Courtyard:
 * Standing inside charges the fountain over 1.6s, erupting in a Solar Pulse that grants Aegis Ward
 * and blasts nearby rivals outward before entering a 9s recharge.
 */
export class SunstoneFountain {
  private readonly center: THREE.Vector3;
  private readonly crystal: THREE.Mesh;
  private readonly crystalMat: THREE.MeshStandardMaterial;
  private readonly chargeRing: THREE.Mesh;
  private readonly chargeMat: THREE.MeshBasicMaterial;
  private readonly waterRing: THREE.Mesh;

  private charge = 0;
  private cooldown = 0;
  private chargingFighter: ArenaFighterRef | null = null;

  private constructor(
    center: THREE.Vector3,
    crystal: THREE.Mesh,
    crystalMat: THREE.MeshStandardMaterial,
    chargeRing: THREE.Mesh,
    chargeMat: THREE.MeshBasicMaterial,
    waterRing: THREE.Mesh
  ) {
    this.center = center;
    this.crystal = crystal;
    this.crystalMat = crystalMat;
    this.chargeRing = chargeRing;
    this.chargeMat = chargeMat;
    this.waterRing = waterRing;
  }

  static create(parent: THREE.Object3D, center: THREE.Vector3): SunstoneFountain {
    const group = new THREE.Group();
    group.name = 'SunstoneFountain';
    group.position.set(center.x, 0, center.z);
    parent.add(group);

    const goldMat = VisualFactory.createLitMaterial(rgb(0.95, 0.76, 0.24), 0.65, 0.78);
    const stoneMat = VisualFactory.createLitMaterial(rgb(0.86, 0.78, 0.62), 0.12, 0.4);
    const waterMat = VisualFactory.createLitMaterial(
      rgb(0.14, 0.78, 0.92),
      0.15,
      0.92,
      rgb(0.12, 0.56, 0.78)
    );
    const crystalMat = VisualFactory.createUniqueLitMaterial(
      rgb(1.0, 0.85, 0.25),
      0.35,
      0.9,
      rgb(1.3, 0.98, 0.25)
    );
    const chargeMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.86, 0.22, 0.55));

    // Walkable recessed turquoise basin & royal gold rim
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainOuterRim',
      [0, 0.02, 0],
      [4.4, 0.03, 4.4],
      goldMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainInnerStone',
      [0, 0.026, 0],
      [4.0, 0.03, 4.0],
      stoneMat,
      false
    );
    const waterRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainWater',
      [0, 0.034, 0],
      [3.6, 0.03, 3.6],
      waterMat,
      false
    );

    // 4 low golden corner spout inlays
    const spouts: Array<[number, number]> = [
      [-1.75, 0],
      [1.75, 0],
      [0, -1.75],
      [0, 1.75],
    ];
    for (let i = 0; i < spouts.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        `Spout_${i}`,
        [spouts[i][0], 0.065, spouts[i][1]],
        [0.42, 0.08, 0.42],
        goldMat,
        false
      );
    }

    // Hovering solar prism ornament (high enough not to clutter ground combat)
    const crystal = VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'SolarCrystal',
      [0, 0.52, 0],
      [0.42, 0.42, 0.42],
      crystalMat,
      false
    );
    setUnityEuler(crystal, 35, 45, 35);

    const chargeRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'SolarChargeRing',
      [0, 0.052, 0],
      [0.4, 0.025, 0.4],
      chargeMat,
      false
    );
    chargeRing.visible = false;

    return new SunstoneFountain(
      center.clone(),
      crystal,
      crystalMat,
      chargeRing,
      chargeMat,
      waterRing
    );
  }

  update(dt: number, elapsedScaled: number, gameplayActive: boolean, fighters: readonly ArenaFighterRef[]): void {
    this.crystal.rotation.y += ((85 * Math.PI) / 180) * dt;
    this.waterRing.rotation.y -= ((18 * Math.PI) / 180) * dt;

    if (this.cooldown > 0) {
      this.cooldown = Math.max(0, this.cooldown - dt);
      this.crystal.position.y = 0.34 + Math.sin(elapsedScaled * 2.5) * 0.05;
      this.crystalMat.color.setRGB(0.28, 0.65, 0.85);
      this.crystalMat.emissive.setRGB(0.12, 0.35, 0.55);
      this.crystalMat.emissiveIntensity = 0.45;
      this.chargeRing.visible = false;
      this.charge = 0;
      return;
    }

    this.crystal.position.y = 0.54 + Math.sin(elapsedScaled * 3.8) * 0.09;
    this.crystalMat.color.setRGB(1.0, 0.85, 0.25);
    this.crystalMat.emissive.setRGB(1.0, 0.78, 0.2);
    this.crystalMat.emissiveIntensity = 0.85 + Math.sin(elapsedScaled * 4.5) * 0.2;

    if (!gameplayActive) {
      this.chargeRing.visible = false;
      return;
    }

    let occupant: ArenaFighterRef | null = null;
    let occupantCount = 0;
    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dist = Math.hypot(f.position.x - this.center.x, f.position.z - this.center.z);
      if (dist <= 2.15) {
        occupant = f;
        occupantCount++;
      }
    }

    if (occupantCount === 1 && occupant) {
      if (this.chargingFighter !== occupant) {
        this.chargingFighter = occupant;
      }
      this.charge = Math.min(1, this.charge + dt / 1.6);
      this.chargeRing.visible = true;
      const ringSize = 0.8 + this.charge * 3.5;
      this.chargeRing.scale.set(ringSize, 0.025, ringSize);
      this.chargeMat.opacity = 0.35 + this.charge * 0.45;

      if (this.charge >= 1) {
        this.erupt(occupant, fighters);
      }
    } else if (occupantCount > 1) {
      // Contested — pause charge gently
      this.chargeRing.visible = this.charge > 0.02;
    } else {
      this.chargingFighter = null;
      this.charge = Math.max(0, this.charge - dt * 0.85);
      this.chargeRing.visible = this.charge > 0.02;
      if (this.chargeRing.visible) {
        const ringSize = 0.8 + this.charge * 3.5;
        this.chargeRing.scale.set(ringSize, 0.025, ringSize);
      }
    }
  }

  private erupt(champion: ArenaFighterRef, fighters: readonly ArenaFighterRef[]): void {
    this.charge = 0;
    this.cooldown = 9.0;
    this.chargingFighter = null;
    this.chargeRing.visible = false;

    champion.grantAegisWard(2.5);
    FloatingTextOverlay.spawn(champion.position, 'SOLAR WARD!', rgb(1, 0.88, 0.25), 1.15);
    VisualFactory.spawnRingPulse(this.center, rgb(1, 0.86, 0.22, 0.9), 0.6, 5.5, 0.42);
    VisualFactory.spawnBurst(
      new THREE.Vector3(this.center.x, 0.85, this.center.z),
      rgb(1, 0.84, 0.24),
      18,
      10,
      0.42,
      0.22
    );
    SoundFX.play(SfxType.AbilityTemplar, 0.88);
    CameraRig.addShake(0.35, 0.1);

    for (const f of fighters) {
      if (!f.isAlive || f === champion) continue;
      const dx = f.position.x - this.center.x;
      const dz = f.position.z - this.center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 5.5) {
        const nx = dist > 0.01 ? dx / dist : 0;
        const nz = dist > 0.01 ? dz / dist : 1;
        f.applyKnockback(new THREE.Vector3(nx * 13.0, 0, nz * 13.0));
        VisualFactory.spawnBurst(
          new THREE.Vector3(f.position.x, 0.6, f.position.z),
          rgb(1, 0.86, 0.3),
          8,
          6,
          0.25,
          0.16
        );
      }
    }
  }
}

/**
 * Quadrant Wind-Rune Boost Pad on Sunstone Courtyard:
 * Launches fighters along their facing direction and supercharges passing projectiles!
 */
export class SunstoneLaunchPad {
  private readonly position: THREE.Vector3;
  private readonly spinRune: THREE.Mesh;
  private readonly runeMat: THREE.MeshStandardMaterial;
  private cooldown = 0;
  private projectileCooldowns = new WeakMap<object, number>();

  private constructor(
    position: THREE.Vector3,
    spinRune: THREE.Mesh,
    runeMat: THREE.MeshStandardMaterial
  ) {
    this.position = position;
    this.spinRune = spinRune;
    this.runeMat = runeMat;
  }

  static create(parent: THREE.Object3D, pos: THREE.Vector3, name: string): SunstoneLaunchPad {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0.025, pos.z);
    parent.add(group);

    const rimMat = VisualFactory.createLitMaterial(rgb(0.92, 0.74, 0.25), 0.6, 0.75);
    const baseMat = VisualFactory.createLitMaterial(rgb(0.14, 0.56, 0.72), 0.25, 0.75);
    const runeMat = VisualFactory.createUniqueLitMaterial(
      rgb(0.26, 0.96, 0.88),
      0.3,
      0.85,
      rgb(0.28, 1.15, 0.98)
    );

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'PadRim',
      [0, 0, 0],
      [2.1, 0.025, 2.1],
      rimMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'PadBase',
      [0, 0.015, 0],
      [1.75, 0.025, 1.75],
      baseMat,
      false
    );
    const spinRune = VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'WindRuneCross',
      [0, 0.032, 0],
      [1.05, 0.02, 1.05],
      runeMat,
      false
    );

    return new SunstoneLaunchPad(new THREE.Vector3(pos.x, 0.05, pos.z), spinRune, runeMat);
  }

  update(
    dt: number,
    nowSec: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    const ready = this.cooldown <= 0;
    this.spinRune.rotation.y += (((ready ? 135 : 30) * Math.PI) / 180) * dt;

    if (this.cooldown > 0) {
      this.cooldown = Math.max(0, this.cooldown - dt);
      this.runeMat.color.setRGB(0.22, 0.42, 0.48);
      this.runeMat.emissiveIntensity = 0.2;
    } else {
      this.runeMat.color.setRGB(0.26, 0.96, 0.88);
      this.runeMat.emissiveIntensity = 0.85;
    }

    if (!gameplayActive) return;

    // Supercharge airborne projectiles passing over the wind rune
    for (const p of projectiles) {
      const readyAt = this.projectileCooldowns.get(p) ?? 0;
      if (nowSec < readyAt) continue;
      const dist = Math.hypot(p.position.x - this.position.x, p.position.z - this.position.z);
      if (dist <= 1.35) {
        this.projectileCooldowns.set(p, nowSec + 0.6);
        p.boostSpeed(1.38);
        VisualFactory.spawnRingPulse(this.position, rgb(0.28, 0.98, 0.9, 0.85), 0.25, 1.5, 0.24);
        SoundFX.play(SfxType.ShrinePickup, 0.42, 0.14);
      }
    }

    if (this.cooldown > 0) return;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dist = Math.hypot(f.position.x - this.position.x, f.position.z - this.position.z);
      if (dist <= 1.25) {
        const dir = f.facingDirection.clone();
        dir.y = 0;
        if (dir.lengthSq() < 0.01) dir.set(0, 0, 1);
        dir.normalize();

        f.applyKnockback(dir.multiplyScalar(16.5));
        this.cooldown = 2.8;
        VisualFactory.spawnBurst(
          new THREE.Vector3(this.position.x, 0.5, this.position.z),
          rgb(0.26, 0.96, 0.88),
          12,
          8,
          0.3,
          0.18
        );
        VisualFactory.spawnRingPulse(this.position, rgb(1, 0.86, 0.28, 0.9), 0.3, 2.0, 0.28);
        FloatingTextOverlay.spawn(f.position, 'WIND BOOST!', rgb(0.32, 0.96, 0.9), 0.85);
        SoundFX.play(SfxType.Dash, 0.85, 0.12);
        break;
      }
    }
  }
}

export interface BarrelCallbacks {
  resolveObstacleBounce(x: number, z: number, radius: number): { x: number; z: number };
  onUnblockCollider(barrel: AlchemistBarrel): void;
  onReregisterCollider(barrel: AlchemistBarrel): void;
  smashCrates(cx: number, cz: number, radius: number, instigator: AllyComparable | null): void;
}

/**
 * Volatile Crimson-Gold Alchemist Barrel on Sunstone Courtyard:
 * Striking or shooting it ignites the fuse and launches it sliding & ricocheting across the arena
 * before detonating for 1 damage + knockback, shattering nearby crates, and chain-igniting neighbors!
 */
export class AlchemistBarrel {
  readonly homePos: THREE.Vector3;
  readonly position: THREE.Vector3;
  readonly name: string;

  private readonly group: THREE.Group;
  private readonly bodyMesh: THREE.Mesh;
  private readonly bodyMat: THREE.MeshStandardMaterial;
  private readonly fuseSpark: THREE.Mesh;
  private readonly warningRing: THREE.Mesh;
  private readonly warningMat: THREE.MeshBasicMaterial;
  private readonly callbacks: BarrelCallbacks;

  private alive = true;
  private ignited = false;
  private fuseTimer = 0;
  private respawnTimer = 0;
  private slideVel = new THREE.Vector3();
  private instigator: AllyComparable | null = null;

  private constructor(
    homePos: THREE.Vector3,
    name: string,
    group: THREE.Group,
    bodyMesh: THREE.Mesh,
    bodyMat: THREE.MeshStandardMaterial,
    fuseSpark: THREE.Mesh,
    warningRing: THREE.Mesh,
    warningMat: THREE.MeshBasicMaterial,
    callbacks: BarrelCallbacks
  ) {
    this.homePos = homePos.clone();
    this.position = homePos.clone();
    this.name = name;
    this.group = group;
    this.bodyMesh = bodyMesh;
    this.bodyMat = bodyMat;
    this.fuseSpark = fuseSpark;
    this.warningRing = warningRing;
    this.warningMat = warningMat;
    this.callbacks = callbacks;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    callbacks: BarrelCallbacks
  ): AlchemistBarrel {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0, pos.z);
    parent.add(group);

    const bodyMat = VisualFactory.createUniqueLitMaterial(rgb(0.76, 0.16, 0.14), 0.12, 0.35);
    const hoopMat = VisualFactory.createLitMaterial(rgb(0.92, 0.72, 0.22), 0.72, 0.68);
    const sealMat = VisualFactory.createLitMaterial(
      rgb(1.0, 0.56, 0.12),
      0.2,
      0.8,
      rgb(1.4, 0.68, 0.12)
    );
    const warningMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.42, 0.1, 0.45));

    const bodyMesh = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'BarrelBody',
      [0, 0.68, 0],
      [1.08, 0.68, 1.08],
      bodyMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      bodyMesh,
      'BrassHoopTop',
      [0, 0.55, 0],
      [1.06, 0.12, 1.06],
      hoopMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      bodyMesh,
      'BrassHoopBot',
      [0, -0.55, 0],
      [1.06, 0.12, 1.06],
      hoopMat,
      false
    );
    const fuseSpark = VisualFactory.createPrimitiveVisual(
      'sphere',
      bodyMesh,
      'FuseSpark',
      [0, 1.15, 0],
      [0.26, 0.26, 0.26],
      sealMat,
      false
    );

    const warningRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'ExplosionWarning',
      [0, 0.04, 0],
      [6.8, 0.02, 6.8],
      warningMat,
      false
    );
    warningRing.visible = false;

    return new AlchemistBarrel(
      pos,
      name,
      group,
      bodyMesh,
      bodyMat,
      fuseSpark,
      warningRing,
      warningMat,
      callbacks
    );
  }

  get isAlive(): boolean {
    return this.alive;
  }

  get isIgnited(): boolean {
    return this.ignited;
  }

  ignite(
    hitDir: THREE.Vector3,
    instigator: AllyComparable | null,
    immediate = false,
    customFuseSec = 0.55
  ): void {
    if (!this.alive) return;

    if (immediate) {
      this.ignited = true;
      this.fuseTimer = 0.01;
      this.instigator = instigator;
      this.callbacks.onUnblockCollider(this);
      return;
    }

    if (this.ignited) {
      // Extra knock accelerates slide
      const dir = new THREE.Vector3(hitDir.x, 0, hitDir.z);
      if (dir.lengthSq() > 0.001) {
        dir.normalize();
        this.slideVel.addScaledVector(dir, 4.5);
      }
      return;
    }

    this.ignited = true;
    this.fuseTimer = customFuseSec;
    this.instigator = instigator;

    const dir = new THREE.Vector3(hitDir.x, 0, hitDir.z);
    if (dir.lengthSq() < 0.001) dir.set(0, 0, 1);
    dir.normalize();
    this.slideVel.copy(dir).multiplyScalar(8.5);

    this.warningRing.visible = true;
    this.callbacks.onUnblockCollider(this);
    SoundFX.play(SfxType.FireballCast, 0.52, 0.12);
    VisualFactory.spawnBurst(
      new THREE.Vector3(this.position.x, 1.15, this.position.z),
      rgb(1, 0.62, 0.14),
      6,
      5,
      0.22,
      0.14
    );
  }

  update(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    barrels: readonly AlchemistBarrel[]
  ): void {
    if (!this.alive) {
      if (!gameplayActive) return;
      this.respawnTimer -= dt;
      if (this.respawnTimer <= 0) {
        let blocked = false;
        for (const f of fighters) {
          if (!f.isAlive) continue;
          if (Math.hypot(f.position.x - this.homePos.x, f.position.z - this.homePos.z) < 1.5) {
            blocked = true;
            break;
          }
        }
        if (!blocked) {
          this.respawn();
        } else {
          this.respawnTimer = 0.5;
        }
      }
      return;
    }

    if (!this.ignited) {
      const sparkScale = 0.24 + Math.sin(elapsedScaled * 9) * 0.04;
      this.fuseSpark.scale.set(sparkScale, sparkScale, sparkScale);
      return;
    }

    if (!gameplayActive) return;

    this.fuseTimer -= dt;

    // Slide & ricochet off courtyard walls and pillars
    const nextX = this.position.x + this.slideVel.x * dt;
    const nextZ = this.position.z + this.slideVel.z * dt;
    const resolved = this.callbacks.resolveObstacleBounce(nextX, nextZ, 0.62);

    if (Math.abs(resolved.x - nextX) > 0.001) this.slideVel.x = -this.slideVel.x * 0.8;
    if (Math.abs(resolved.z - nextZ) > 0.001) this.slideVel.z = -this.slideVel.z * 0.8;

    this.position.set(resolved.x, 0, resolved.z);
    this.group.position.set(resolved.x, 0, resolved.z);
    this.slideVel.multiplyScalar(Math.max(0, 1 - 1.8 * dt));

    // Visual swell & flash before detonation
    const pulse = 0.5 + 0.5 * Math.sin(elapsedScaled * 34);
    const swell = 1.0 + (1 - Math.max(0, this.fuseTimer) / 0.55) * 0.22;
    this.bodyMesh.scale.set(1.08 * swell, 0.68 * swell, 1.08 * swell);
    this.bodyMat.emissive.setRGB(1.0, 0.36, 0.05);
    this.bodyMat.emissiveIntensity = 0.35 + pulse * 0.9;
    this.warningMat.opacity = 0.28 + pulse * 0.34;
    const ringScale = 4.6 + (1 - Math.max(0, this.fuseTimer) / 0.55) * 2.2;
    this.warningRing.scale.set(ringScale, 0.02, ringScale);

    // Impact detonation if sliding into a rival
    if (this.fuseTimer < 0.46) {
      for (const f of fighters) {
        if (!f.isAlive) continue;
        if (Math.hypot(f.position.x - this.position.x, f.position.z - this.position.z) <= 0.95) {
          this.fuseTimer = 0;
          break;
        }
      }
    }

    if (this.fuseTimer <= 0) {
      this.detonate(fighters, barrels);
    }
  }

  private detonate(fighters: readonly ArenaFighterRef[], barrels: readonly AlchemistBarrel[]): void {
    this.alive = false;
    this.ignited = false;
    this.respawnTimer = 14.0;
    this.group.visible = false;
    this.warningRing.visible = false;

    const r = 3.4;
    const center = new THREE.Vector3(this.position.x, 0.55, this.position.z);
    VisualFactory.spawnBurst(center, rgb(1.0, 0.48, 0.1), 18, 10.5, 0.38, 0.24);
    VisualFactory.spawnRingPulse(this.position, rgb(1.0, 0.38, 0.08, 0.9), 0.4, r, 0.32);
    SoundFX.play(SfxType.FireballExplode, 0.92);
    CameraRig.addShake(0.65, 0.14);

    // Shatter nearby crates
    this.callbacks.smashCrates(this.position.x, this.position.z, r, this.instigator);

    // Chain-ignite neighboring barrels
    for (const b of barrels) {
      if (b === this || !b.alive || b.ignited) continue;
      const dx = b.position.x - this.position.x;
      const dz = b.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 3.6) {
        const dir =
          dist > 0.01 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        b.ignite(dir, this.instigator, false, 0.18);
      }
    }

    // Damage & blast fighters
    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= r) {
        const pushDir =
          dist > 0.01 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        f.receiveHit(this.instigator, pushDir, 1, 'Alchemist Barrel');
      }
    }
  }

  private respawn(): void {
    this.alive = true;
    this.ignited = false;
    this.slideVel.set(0, 0, 0);
    this.position.copy(this.homePos);
    this.group.position.copy(this.homePos);
    this.bodyMesh.scale.set(1.08, 0.68, 1.08);
    this.bodyMat.emissive.setRGB(0, 0, 0);
    this.bodyMat.emissiveIntensity = 0;
    this.warningRing.visible = false;
    this.group.visible = true;
    this.callbacks.onReregisterCollider(this);
    VisualFactory.spawnRingPulse(this.homePos, rgb(1.0, 0.72, 0.2, 0.75), 0.25, 1.5, 0.3);
  }
}

/**
 * Reactive Courtyard Flower Bed & Fern Cluster:
 * Springs away when fighters or projectiles brush through it and scatters colorful petals!
 */
export class InteractiveFoliage {
  private readonly position: THREE.Vector3;
  private readonly swayGroup: THREE.Group;
  private readonly petalColor: RgbaColor;
  private tiltX = 0;
  private tiltZ = 0;
  private velX = 0;
  private velZ = 0;
  private burstCooldown = 0;

  private constructor(position: THREE.Vector3, swayGroup: THREE.Group, petalColor: RgbaColor) {
    this.position = position;
    this.swayGroup = swayGroup;
    this.petalColor = petalColor;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    petalColor: RgbaColor,
    name: string
  ): InteractiveFoliage {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0, pos.z);
    parent.add(group);

    const swayGroup = new THREE.Group();
    group.add(swayGroup);

    const leafDark = VisualFactory.createLitMaterial(rgb(0.14, 0.48, 0.2), 0.05, 0.3);
    const leafBright = VisualFactory.createLitMaterial(rgb(0.24, 0.64, 0.28), 0.05, 0.35);
    const blossomMat = VisualFactory.createLitMaterial(petalColor, 0.05, 0.45);

    VisualFactory.createPrimitiveVisual(
      'sphere',
      swayGroup,
      'BushBase',
      [0, 0.28, 0],
      [1.15, 0.56, 1.15],
      leafDark,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'sphere',
      swayGroup,
      'BushCrown',
      [0.14, 0.38, -0.1],
      [0.78, 0.46, 0.78],
      leafBright,
      false
    );

    const flowers: Array<[number, number, number]> = [
      [-0.26, 0.52, 0.16],
      [0.24, 0.56, -0.18],
      [0.04, 0.58, 0.26],
      [-0.12, 0.5, -0.24],
    ];
    for (let i = 0; i < flowers.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'sphere',
        swayGroup,
        `Flower_${i}`,
        flowers[i],
        [0.22, 0.18, 0.22],
        blossomMat,
        false
      );
    }

    return new InteractiveFoliage(pos.clone(), swayGroup, petalColor);
  }

  update(
    dt: number,
    elapsedScaled: number,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    if (this.burstCooldown > 0) this.burstCooldown -= dt;

    let pushed = false;
    let pushX = 0;
    let pushZ = 0;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dx = this.position.x - f.position.x;
      const dz = this.position.z - f.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 1.45) {
        pushed = true;
        if (dist > 0.01) {
          pushX += (dx / dist) * 0.45;
          pushZ += (dz / dist) * 0.45;
        }
      }
    }

    for (const p of projectiles) {
      const dx = this.position.x - p.position.x;
      const dz = this.position.z - p.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 1.45) {
        pushed = true;
        if (dist > 0.01) {
          pushX += (dx / dist) * 0.55;
          pushZ += (dz / dist) * 0.55;
        }
      }
    }

    if (pushed) {
      this.velX += pushZ * 18 * dt;
      this.velZ -= pushX * 18 * dt;
      if (this.burstCooldown <= 0) {
        this.burstCooldown = 0.55;
        VisualFactory.spawnBurst(
          new THREE.Vector3(this.position.x, 0.5, this.position.z),
          this.petalColor,
          6,
          4.2,
          0.42,
          0.11
        );
      }
    }

    const breezeX = Math.sin(elapsedScaled * 2.2 + this.position.x * 0.4) * 0.04;
    const breezeZ = Math.cos(elapsedScaled * 1.9 + this.position.z * 0.4) * 0.04;

    this.velX += (breezeX - this.tiltX) * 48 * dt;
    this.velZ += (breezeZ - this.tiltZ) * 48 * dt;
    const damp = Math.max(0, 1 - 9 * dt);
    this.velX *= damp;
    this.velZ *= damp;
    this.tiltX = Math.max(-0.48, Math.min(0.48, this.tiltX + this.velX * dt));
    this.tiltZ = Math.max(-0.48, Math.min(0.48, this.tiltZ + this.velZ * dt));

    this.swayGroup.rotation.x = this.tiltX;
    this.swayGroup.rotation.z = this.tiltZ;
  }
}

export class RelicShrine {
  private static active: RelicShrine[] = [];

  readonly blessing: RelicBlessingType;
  private root: THREE.Group;
  private orb: THREE.Mesh;
  private color: RgbaColor;
  private destroyed = false;

  private constructor(
    root: THREE.Group,
    orb: THREE.Mesh,
    blessing: RelicBlessingType,
    color: RgbaColor
  ) {
    this.root = root;
    this.orb = orb;
    this.blessing = blessing;
    this.color = color;
  }

  static clearAll(): void {
    for (const s of RelicShrine.active) {
      s.destroy();
    }
    RelicShrine.active = [];
  }

  static spawnRandom(scene: THREE.Scene, pos: THREE.Vector3): RelicShrine {
    const pool = [
      RelicBlessingType.SplitRelic,
      RelicBlessingType.PhantomBlade,
      RelicBlessingType.GiantRelic,
      RelicBlessingType.HasteRune,
    ];
    const pick = pool[Math.floor(Math.random() * pool.length)];
    return RelicShrine.spawn(scene, pos, pick);
  }

  static spawn(scene: THREE.Scene, pos: THREE.Vector3, blessing: RelicBlessingType): RelicShrine {
    let col: RgbaColor;
    switch (blessing) {
      case RelicBlessingType.SplitRelic:
        col = rgb(1.0, 0.78, 0.18);
        break;
      case RelicBlessingType.PhantomBlade:
        col = rgb(0.72, 0.42, 1.0);
        break;
      case RelicBlessingType.GiantRelic:
        col = rgb(1.0, 0.34, 0.24);
        break;
      default:
        col = rgb(0.24, 0.96, 0.76);
        break;
    }

    const root = new THREE.Group();
    root.name = `RelicShrine_${RelicBlessingType[blessing]}`;
    root.position.set(pos.x, 0, pos.z);
    scene.add(root);

    const stoneMat = VisualFactory.createLitMaterial(rgb(0.32, 0.34, 0.4), 0.2, 0.4);
    const orbMat = VisualFactory.createLitMaterial(
      col,
      0.4,
      0.85,
      rgb(col.r * 1.5, col.g * 1.5, col.b * 1.5)
    );

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'Pedestal',
      [0, 0.25, 0],
      [1.1, 0.25, 1.1],
      stoneMat,
      true
    );
    const orb = VisualFactory.createPrimitiveVisual(
      'cube',
      root,
      'RelicCrystal',
      [0, 1.05, 0],
      [0.52, 0.52, 0.52],
      orbMat,
      true
    );
    VisualFactory.spawnRingPulse(pos, col, 0.2, 2.0, 0.4);

    const shrine = new RelicShrine(root, orb, blessing, col);
    RelicShrine.active.push(shrine);
    return shrine;
  }

  static updateAll(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[]
  ): void {
    for (let i = RelicShrine.active.length - 1; i >= 0; i--) {
      const shrine = RelicShrine.active[i];
      if (shrine.destroyed) {
        RelicShrine.active.splice(i, 1);
        continue;
      }

      shrine.orb.rotation.x += ((40 * Math.PI) / 180) * dt;
      shrine.orb.rotation.y += ((110 * Math.PI) / 180) * dt;
      shrine.orb.rotation.z += ((25 * Math.PI) / 180) * dt;
      shrine.orb.position.y = 1.05 + Math.sin(elapsedScaled * 4) * 0.16;

      if (!gameplayActive) continue;

      for (const f of fighters) {
        if (!f.isAlive) continue;
        const dx = f.position.x - shrine.root.position.x;
        const dz = f.position.z - shrine.root.position.z;
        if (Math.hypot(dx, dz) <= 1.25) {
          f.grantRoundBlessing(shrine.blessing);
          VisualFactory.spawnBurst(
            new THREE.Vector3(shrine.root.position.x, 0.9, shrine.root.position.z),
            shrine.color,
            14,
            8,
            0.35,
            0.22
          );
          VisualFactory.spawnRingPulse(shrine.root.position, shrine.color, 0.3, 2.6, 0.32);
          SoundFX.play(SfxType.ShrinePickup, 0.9);
          shrine.destroy();
          RelicShrine.active.splice(i, 1);
          break;
        }
      }
    }
  }

  private destroy(): void {
    if (this.destroyed) return;
    this.destroyed = true;
    this.root.parent?.remove(this.root);
  }
}
