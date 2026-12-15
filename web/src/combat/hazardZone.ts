import * as THREE from 'three';
import { rgb, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable } from '../input/types';

export enum HazardType {
  BrambleSnare = 'BrambleSnare',
  FireEmber = 'FireEmber',
  WraithDecoy = 'WraithDecoy',
}

export interface HazardFighterRef extends AllyComparable {
  readonly isAlive: boolean;
  readonly position: THREE.Vector3;
  readonly fighterScale: number;
  readonly rotationY: number;
  isProtectedAlly(other: AllyComparable): boolean;
  applySlow(factor: number, duration: number): void;
  receiveHit(
    attacker: AllyComparable | null,
    hitDir: THREE.Vector3,
    damage: number,
    sourceLabel: string
  ): void;
}

export class HazardZone {
  private static activeZones: HazardZone[] = [];

  private root: THREE.Group;
  private type: HazardType;
  private owner: HazardFighterRef | null;
  private radius: number;
  private duration: number;
  private power: number;
  private elapsed = 0;
  private animRoot: THREE.Object3D | null = null;
  private animatedParts: THREE.Mesh[] = [];
  private ownedMaterials: THREE.Material[] = [];
  private destroyed = false;

  private constructor(
    root: THREE.Group,
    type: HazardType,
    owner: HazardFighterRef | null,
    radius: number,
    duration: number,
    power: number
  ) {
    this.root = root;
    this.type = type;
    this.owner = owner;
    this.radius = radius;
    this.duration = Math.max(0.2, duration);
    this.power = power;
    HazardZone.activeZones.push(this);
  }

  static clearAll(): void {
    for (const z of HazardZone.activeZones) {
      z.destroy();
    }
    HazardZone.activeZones = [];
  }

  static updateAll(dt: number, fighters: readonly HazardFighterRef[]): void {
    for (let i = HazardZone.activeZones.length - 1; i >= 0; i--) {
      const z = HazardZone.activeZones[i];
      if (!z.update(dt, fighters)) {
        z.destroy();
        HazardZone.activeZones.splice(i, 1);
      }
    }
  }

  static spawnBrambleSnare(
    scene: THREE.Scene,
    pos: THREE.Vector3,
    owner: HazardFighterRef | null,
    radius: number,
    duration: number,
    slowFactor: number
  ): HazardZone {
    const go = new THREE.Group();
    go.name = 'Hazard_BrambleSnare';
    go.position.set(pos.x, 0.04, pos.z);
    scene.add(go);

    const outerRingMat = VisualFactory.createTransparentMaterial(rgb(0.35, 0.96, 0.42, 0.65));
    const innerZoneMat = VisualFactory.createTransparentMaterial(rgb(0.14, 0.5, 0.22, 0.36));

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      go,
      'ThornOuterRim',
      [0, 0, 0],
      [radius * 2.04, 0.04, radius * 2.04],
      outerRingMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      go,
      'ThornInnerFloor',
      [0, 0.01, 0],
      [radius * 1.84, 0.04, radius * 1.84],
      innerZoneMat,
      false
    );

    const animRoot = new THREE.Group();
    animRoot.name = 'BriarCrown';
    animRoot.scale.set(1, 0.05, 1);
    go.add(animRoot);

    const barkMat = VisualFactory.createLitMaterial(rgb(0.28, 0.21, 0.14), 0.05, 0.25);
    const vineMat = VisualFactory.createLitMaterial(
      rgb(0.22, 0.68, 0.28),
      0.1,
      0.4,
      rgb(0.1, 0.42, 0.14)
    );
    const budMat = VisualFactory.createLitMaterial(
      rgb(0.55, 1.0, 0.48),
      0.2,
      0.8,
      rgb(0.42, 1.14, 0.42)
    );

    const thornCount = 14;
    for (let i = 0; i < thornCount; i++) {
      const a = (i / thornCount) * Math.PI * 2;
      const r = radius * (i % 2 === 0 ? 0.92 : 0.72);
      const px = Math.cos(a) * r;
      const pz = Math.sin(a) * r;
      const thorn = VisualFactory.createPrimitiveVisual(
        'cube',
        animRoot,
        `BriarThorn_${i}`,
        [px, 0.34, pz],
        [0.18, 0.74, 0.18],
        i % 2 === 0 ? barkMat : vineMat,
        false
      );
      const yawDeg = (Math.atan2(-Math.cos(a), -Math.sin(a)) * 180) / Math.PI;
      setUnityEuler(thorn, 26, yawDeg, Math.random() * 24 - 12);
      VisualFactory.createPrimitiveVisual(
        'sphere',
        thorn,
        'ThornBud',
        [0, 0.48, 0],
        [0.75, 0.75, 0.75],
        budMat,
        false
      );
    }

    const zone = new HazardZone(go, HazardType.BrambleSnare, owner, radius, duration, slowFactor);
    zone.animRoot = animRoot;
    zone.ownedMaterials.push(outerRingMat, innerZoneMat);
    return zone;
  }

  static spawnFireEmber(
    scene: THREE.Scene,
    pos: THREE.Vector3,
    owner: HazardFighterRef | null,
    radius: number,
    duration: number
  ): HazardZone {
    const go = new THREE.Group();
    go.name = 'Hazard_FireEmber';
    go.position.set(pos.x, 0.05, pos.z);
    scene.add(go);

    const poolMat = VisualFactory.createTransparentMaterial(rgb(0.95, 0.28, 0.05, 0.58));
    const coreMat = VisualFactory.createLitMaterial(
      rgb(1, 0.78, 0.18),
      0.1,
      0.85,
      rgb(1.6, 0.88, 0.16)
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      go,
      'FirePool',
      [0, 0, 0],
      [radius * 2, 0.05, radius * 2],
      poolMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      go,
      'LavaCore',
      [0, 0.02, 0],
      [radius * 1.15, 0.06, radius * 1.15],
      coreMat,
      false
    );

    const zone = new HazardZone(go, HazardType.FireEmber, owner, radius, duration, 1);
    zone.ownedMaterials.push(poolMat);
    for (let i = 0; i < 3; i++) {
      const a = i * 2.094 + Math.random() * 0.5;
      const fpX = Math.cos(a) * radius * 0.35;
      const fpZ = Math.sin(a) * radius * 0.35;
      const flame = VisualFactory.createPrimitiveVisual(
        'cube',
        go,
        `EmberFlame_${i}`,
        [fpX, 0.26, fpZ],
        [0.24, 0.52, 0.24],
        coreMat,
        false
      );
      setUnityEuler(flame, 0, (a * 180) / Math.PI, 0);
      zone.animatedParts.push(flame);
    }

    return zone;
  }

  static spawnWraithDecoy(
    scene: THREE.Scene,
    pos: THREE.Vector3,
    owner: HazardFighterRef | null,
    duration: number
  ): HazardZone {
    const go = new THREE.Group();
    go.name = 'Hazard_WraithDecoy';
    go.position.set(pos.x, 0, pos.z);
    if (owner) {
      go.rotation.y = owner.rotationY;
    }
    scene.add(go);

    const scale = owner ? owner.fighterScale : 1;
    const cloakMat = VisualFactory.createTransparentMaterial(rgb(0.46, 0.22, 0.88, 0.58));
    const glowMat = VisualFactory.createLitMaterial(
      rgb(0.84, 0.58, 1.0),
      0.2,
      0.9,
      rgb(1.37, 0.76, 1.8)
    );
    const ringMat = VisualFactory.createTransparentMaterial(rgb(0.64, 0.34, 1.0, 0.45));

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      go,
      'WraithFloorRing',
      [0, 0.04, 0],
      [1.5 * scale, 0.03, 1.5 * scale],
      ringMat,
      false
    );

    const spirit = new THREE.Group();
    spirit.name = 'WraithSpirit';
    go.add(spirit);

    VisualFactory.createPrimitiveVisual(
      'capsule',
      spirit,
      'WraithBody',
      [0, 0.82 * scale, 0],
      [0.82 * scale, 0.72 * scale, 0.82 * scale],
      cloakMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'sphere',
      spirit,
      'WraithHood',
      [0, 1.48 * scale, 0],
      [0.62 * scale, 0.62 * scale, 0.62 * scale],
      cloakMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'sphere',
      spirit,
      'WraithEyeL',
      [-0.12 * scale, 1.5 * scale, 0.27 * scale],
      [0.12 * scale, 0.12 * scale, 0.12 * scale],
      glowMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'sphere',
      spirit,
      'WraithEyeR',
      [0.12 * scale, 1.5 * scale, 0.27 * scale],
      [0.12 * scale, 0.12 * scale, 0.12 * scale],
      glowMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      spirit,
      'PhantomScythe',
      [0.55 * scale, 1.05 * scale, 0.15 * scale],
      [0.1 * scale, 1.15 * scale, 0.1 * scale],
      glowMat,
      false
    );

    const zone = new HazardZone(go, HazardType.WraithDecoy, owner, 1.1, duration, 1);
    zone.animRoot = spirit;
    zone.ownedMaterials.push(cloakMat, ringMat);
    return zone;
  }

  private update(dt: number, fighters: readonly HazardFighterRef[]): boolean {
    this.elapsed += dt;
    if (this.elapsed >= this.duration) {
      return false;
    }

    if (this.type === HazardType.WraithDecoy) {
      if (this.animRoot) {
        this.animRoot.position.y = Math.sin(this.elapsed * 6) * 0.16;
        this.animRoot.rotation.y += ((35 * Math.PI) / 180) * dt;
      }
      return true;
    }

    if (this.type === HazardType.BrambleSnare && this.animRoot) {
      const sprout = Math.min(1, Math.max(0, this.elapsed / 0.22));
      const ease = 1 - (1 - sprout) * (1 - sprout);
      const shrinkOut =
        this.elapsed > this.duration - 0.35
          ? Math.min(1, Math.max(0, (this.duration - this.elapsed) / 0.35))
          : 1;
      this.animRoot.scale.set(1, Math.max(0.05, ease * shrinkOut), 1);
      this.animRoot.rotation.y += ((12 * Math.PI) / 180) * dt;
    } else if (this.type === HazardType.FireEmber) {
      const fade =
        this.elapsed > this.duration - 0.3
          ? Math.min(1, Math.max(0, (this.duration - this.elapsed) / 0.3))
          : 1;
      for (let i = 0; i < this.animatedParts.length; i++) {
        const part = this.animatedParts[i];
        const flicker = 0.7 + 0.45 * Math.abs(Math.sin(this.elapsed * (11 + i * 3.5) + i));
        part.scale.set(0.24 * fade, 0.55 * flicker * fade, 0.24 * fade);
        part.rotation.y += ((140 * Math.PI) / 180) * dt;
      }
    }

    for (const f of fighters) {
      if (!f.isAlive || f === this.owner) continue;
      if (this.owner && this.owner.isProtectedAlly(f)) continue;

      const dx = f.position.x - this.root.position.x;
      const dz = f.position.z - this.root.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= this.radius) {
        if (this.type === HazardType.BrambleSnare) {
          f.applySlow(this.power, 0.25);
        } else if (this.type === HazardType.FireEmber) {
          const hitDir =
            dist > 0.001
              ? new THREE.Vector3(dx / dist, 0, dz / dist)
              : new THREE.Vector3(0, 0, 1);
          f.receiveHit(this.owner, hitDir, 1, 'Cinder Ember');
        }
      }
    }

    return true;
  }

  private destroy(): void {
    if (this.destroyed) return;
    this.destroyed = true;
    this.root.parent?.remove(this.root);
    for (const m of this.ownedMaterials) {
      m.dispose();
    }
  }
}
