import * as THREE from 'three';
import { SfxType, SoundFX } from '../audio/soundFX';
import { rgb, RgbaColor, VisualFactory } from '../core/visualFactory';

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
}

export interface ArenaFighterRef {
  readonly isAlive: boolean;
  readonly isDashing: boolean;
  readonly isInvulnerable: boolean;
  readonly position: THREE.Vector3;
  teleportTo(x: number, z: number): void;
  receiveLethalHit(attacker: ArenaFighterRef | null, hitDir: THREE.Vector3, sourceLabel: string): void;
  grantRoundBlessing(blessing: RelicBlessingType): void;
}

export interface ArenaProjectileRef {
  readonly position: THREE.Vector3;
  readonly flightHeight: number;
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
    const woodMat = VisualFactory.createLitMaterial(rgb(0.48, 0.31, 0.16), 0.05, 0.2);
    const bandMat = VisualFactory.createLitMaterial(rgb(0.24, 0.25, 0.29), 0.7, 0.5);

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
    VisualFactory.spawnBurst(this.position, rgb(0.55, 0.36, 0.18), 12, 8, 0.35, 0.22);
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
