import { createFire } from './fireVisual';
import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { ArenaProjectileRef, RelicBlessingType } from '../arena/arenaInteractables';
import { SfxType, SoundFX } from '../audio/soundFX';
import { ConfigManager } from '../config/configManager';
import { CameraRig } from '../core/cameraRig';
import { rgb, RgbaColor, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { BotProjectileThreat } from '../input/botInputSource';
import { AllyComparable } from '../input/types';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';

export enum ProjectileKind {
  Arrow = 'Arrow',
  ChargedArrow = 'ChargedArrow',
  Fireball = 'Fireball',
  SoulBolt = 'SoulBolt',
  Ice = 'Ice',
  HolyBolt = 'HolyBolt',
}

export interface ProjectileFighterRef extends AllyComparable {
  readonly slotIndex: number;
  readonly isAlive: boolean;
  readonly isStealthed: boolean;
  readonly fighterScale: number;
  readonly activeBlessing: RelicBlessingType;
  readonly position: THREE.Vector3;
  isProtectedAlly(other: AllyComparable): boolean;
  tryDeflectProjectile(incoming: CombatProjectile): boolean;
  receiveHit(
    attacker: AllyComparable | null,
    hitDir: THREE.Vector3,
    damage: number,
    sourceLabel: string
  ): void;
  recordDeflect(): void;
}

export interface ProjectileMatchHooks {
  triggerHitStop(scale: number): void;
}

export class CombatProjectile implements ArenaProjectileRef, BotProjectileThreat {
  private static allActiveList: CombatProjectile[] = [];

  static get allActive(): readonly CombatProjectile[] {
    return CombatProjectile.allActiveList;
  }

  owner: ProjectileFighterRef | null;
  lethalAttacker: ProjectileFighterRef | null;
  readonly kind: ProjectileKind;
  readonly position = new THREE.Vector3();

  private scene: THREE.Scene;
  private root = new THREE.Group();
  private visualRoot = new THREE.Group();
  private fire?: THREE.ShaderMaterial;
  private spinPart: THREE.Object3D | null = null;
  private trailMeshes: THREE.Mesh[] = [];
  private trailPositions: THREE.Vector3[] = [];
  private ownedMaterials: THREE.Material[] = [];

  private velocity = new THREE.Vector3();
  private initialSpeed: number;
  private damage: number;
  private remainingDistance: number;
  private baseScale: number;
  private hitRadius = 0.6;
  private splashRadius = 0;
  private turnRate = 0;
  private isGiant: boolean;
  private isPhantom: boolean;
  private pierceCrates = false;
  private sourceLabel: string;
  private accentColor: RgbaColor = rgb(1, 1, 1);
  private age = 0;
  private destroyed = false;
  private matchHooks: ProjectileMatchHooks;
  private spawnHeight: number;

  get flightHeight(): number {
    return this.spawnHeight;
  }

  get velocityVec(): THREE.Vector3 {
    return this.velocity;
  }

  get positionX(): number {
    return this.position.x;
  }

  get positionZ(): number {
    return this.position.z;
  }

  get velocityX(): number {
    return this.velocity.x;
  }

  get velocityZ(): number {
    return this.velocity.z;
  }

  private constructor(
    scene: THREE.Scene,
    owner: ProjectileFighterRef | null,
    kind: ProjectileKind,
    origin: THREE.Vector3,
    direction: THREE.Vector3,
    speed: number,
    maxRange: number,
    damage: number,
    sourceLabel: string,
    matchHooks: ProjectileMatchHooks,
    pierceCratesOverride?: boolean
  ) {
    this.scene = scene;
    this.owner = owner;
    this.lethalAttacker = owner;
    this.kind = kind;
    this.damage = Math.max(1, damage);
    this.remainingDistance = Math.max(4, maxRange);
    this.sourceLabel = sourceLabel;
    this.matchHooks = matchHooks;

    this.baseScale = owner
      ? owner.fighterScale
      : Math.max(0.45, Math.min(1.4, ConfigManager.current.arena.fighterScale));
    this.spawnHeight = Math.max(0.85 * this.baseScale, origin.y);
    this.isGiant = owner !== null && owner.activeBlessing === RelicBlessingType.GiantRelic;
    this.isPhantom = owner !== null && owner.activeBlessing === RelicBlessingType.PhantomBlade;

    const dir = new THREE.Vector3(direction.x, 0, direction.z);
    if (dir.lengthSq() < 0.001) dir.set(0, 0, 1);
    dir.normalize();

    this.position.set(origin.x, this.flightHeight, origin.z);
    this.root.position.copy(this.position);
    this.root.rotation.y = Math.atan2(dir.x, dir.z);
    this.initialSpeed = Math.max(0.1, speed);
    this.velocity.copy(dir).multiplyScalar(speed);

    const combatCfg = ConfigManager.current.combat;
    switch (kind) {
      case ProjectileKind.ChargedArrow:
        this.accentColor = rgb(1.0, 0.9, 0.3);
        this.hitRadius = 0.62;
        this.pierceCrates = true;
        break;
      case ProjectileKind.Arrow:
        this.accentColor = rgb(0.52, 0.96, 0.42);
        this.hitRadius = 0.56;
        this.pierceCrates = false;
        break;
      case ProjectileKind.Fireball:
        this.accentColor = rgb(1.0, 0.46, 0.1);
        this.hitRadius = 0.72;
        this.splashRadius = combatCfg.fireballSplashRadius * (this.isGiant ? 1.35 : 1.0);
        break;
      case ProjectileKind.Ice:
      case ProjectileKind.HolyBolt:
        this.accentColor = kind === ProjectileKind.Ice ? rgb(.35,.92,1) : rgb(1,.72,.15);
        this.hitRadius = .59;
        this.pierceCrates = kind === ProjectileKind.Ice;
        break;
      case ProjectileKind.SoulBolt:
        this.accentColor = rgb(0.7, 0.36, 1.0);
        this.hitRadius = 0.68;
        this.turnRate = combatCfg.soulBoltTurnRate;
        break;
    }

    this.buildVisual();
    if (pierceCratesOverride !== undefined) {
      this.pierceCrates = pierceCratesOverride;
    }
    this.scene.add(this.root);
    CombatProjectile.allActiveList.push(this);
  }

  static spawn(
    scene: THREE.Scene,
    owner: ProjectileFighterRef | null,
    kind: ProjectileKind,
    origin: THREE.Vector3,
    direction: THREE.Vector3,
    speed: number,
    maxRange: number,
    damage: number,
    sourceLabel: string,
    matchHooks: ProjectileMatchHooks,
    pierceCratesOverride?: boolean
  ): CombatProjectile {
    return new CombatProjectile(
      scene,
      owner,
      kind,
      origin,
      direction,
      speed,
      maxRange,
      damage,
      sourceLabel,
      matchHooks,
      pierceCratesOverride
    );
  }

  static clearAll(): void {
    for (const p of CombatProjectile.allActiveList) {
      p.destroy();
    }
    CombatProjectile.allActiveList = [];
  }

  static updateAll(dt: number, fighters: readonly ProjectileFighterRef[]): void {
    for (let i = CombatProjectile.allActiveList.length - 1; i >= 0; i--) {
      const p = CombatProjectile.allActiveList[i];
      if (p.destroyed || !p.update(dt, fighters)) {
        p.destroy();
        CombatProjectile.allActiveList.splice(i, 1);
      }
    }
  }

  private buildVisual(): void {
    this.root.add(this.visualRoot);
    const scale = this.baseScale * (this.isGiant ? 1.55 : 1.0);
    this.visualRoot.scale.set(scale, scale, scale);

    switch (this.kind) {
      case ProjectileKind.Arrow:
      case ProjectileKind.ChargedArrow: {
        const charged = this.kind === ProjectileKind.ChargedArrow;
        const woodMat = VisualFactory.createLitMaterial(rgb(0.48, 0.3, 0.15), 0.1, 0.3);
        const emMul = charged ? 1.8 : 1.1;
        const tipMat = VisualFactory.createLitMaterial(
          this.accentColor,
          0.45,
          0.85,
          rgb(this.accentColor.r * emMul, this.accentColor.g * emMul, this.accentColor.b * emMul)
        );
        const fletchMat = VisualFactory.createLitMaterial(
          charged ? rgb(1, 1, 1) : this.accentColor,
          0.1,
          0.5,
          rgb(this.accentColor.r * 0.6, this.accentColor.g * 0.6, this.accentColor.b * 0.6)
        );

        VisualFactory.createPrimitiveVisual(
          'cube',
          this.visualRoot,
          'Shaft',
          [0, 0, 0],
          [0.08, 0.08, 1.15],
          woodMat,
          false
        );
        const head = VisualFactory.createPrimitiveVisual(
          'cube',
          this.visualRoot,
          'Arrowhead',
          [0, 0, 0.62],
          [0.24, 0.09, 0.3],
          tipMat,
          false
        );
        setUnityEuler(head, 0, 45, 0);
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.visualRoot,
          'FletchH',
          [0, 0, -0.48],
          [0.26, 0.05, 0.24],
          fletchMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.visualRoot,
          'FletchV',
          [0, 0, -0.48],
          [0.05, 0.22, 0.24],
          fletchMat,
          false
        );

        this.addTrail(
          charged ? 0.26 : 0.16,
          rgb(this.accentColor.r, this.accentColor.g, this.accentColor.b, charged ? 0.8 : 0.55),
          scale
        );
        break;
      }

      case ProjectileKind.Fireball:
        this.fire = createFire(this.visualRoot, 'fireball');
        this.ownedMaterials.push(this.fire);
        break;

      case ProjectileKind.Ice:
      case ProjectileKind.HolyBolt: {
        const ice = this.kind === ProjectileKind.Ice;
        const color = this.accentColor;
        const mat = VisualFactory.createLitMaterial(color, .28, .7, color);
        if (ice) {
          const shard = VisualFactory.createPrimitiveVisual('cone', this.visualRoot, this.kind,
            [0,0,0], [.43,1.35,.43], mat, false);
          shard.rotation.x = Math.PI / 2;
        } else {
          const core = VisualFactory.createLitMaterial(rgb(1,.96,.76), .2, .8, rgb(1.6,1.35,.74));
          VisualFactory.createPrimitiveVisual('sphere', this.visualRoot, 'Light',
            [0,0,0], [.39,.39,.73], core, false);
          for (const tilt of [-1, 1]) {
            const ray = VisualFactory.createPrimitiveVisual('cube', this.visualRoot, 'Ray',
              [0,0,0], [.11,.83,.12], mat, false);
            ray.rotation.z = tilt * Math.PI / 4;
          }
        }
        this.addTrail(ice ? .27 : .19, color, scale);
        break;
      }
      case ProjectileKind.SoulBolt: {
        const coreMat = VisualFactory.createLitMaterial(
          rgb(0.9, 0.76, 1.0),
          0.2,
          0.9,
          rgb(1.33, 0.68, 1.8)
        );
        const auraMat = VisualFactory.createTransparentMaterial(rgb(0.55, 0.22, 0.95, 0.62));
        this.ownedMaterials.push(auraMat);

        VisualFactory.createPrimitiveVisual(
          'sphere',
          this.visualRoot,
          'SoulCore',
          [0, 0, 0],
          [0.54, 0.54, 0.54],
          coreMat,
          false
        );
        const ring = new THREE.Group();
        ring.name = 'SoulRing';
        this.visualRoot.add(ring);
        VisualFactory.createPrimitiveVisual(
          'cube',
          ring,
          'OrbA',
          [0.44, 0, 0],
          [0.22, 0.22, 0.22],
          auraMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          ring,
          'OrbB',
          [-0.44, 0, 0],
          [0.22, 0.22, 0.22],
          auraMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          this.visualRoot,
          'SoulTail',
          [0, 0, -0.34],
          [0.38, 0.38, 0.62],
          auraMat,
          false
        );
        this.spinPart = ring;

        this.addTrail(0.32, rgb(0.68, 0.34, 1.0, 0.68), scale);
        break;
      }
    }
  }

  private addTrail(width: number, color: RgbaColor, scale: number): void {
    const count = 6;
    const baseAlpha = color.a ?? 0.6;
    for (let i = 0; i < count; i++) {
      const frac = 1 - i / count;
      const mat = VisualFactory.createTransparentMaterial(
        rgb(color.r, color.g, color.b, baseAlpha * frac * 0.7)
      );
      this.ownedMaterials.push(mat);
      const sz = Math.max(0.04, width * scale * frac);
      const m = new THREE.Mesh(VisualFactory.getGeometry('sphere'), mat);
      m.scale.set(sz, sz, sz);
      m.position.copy(this.position);
      this.scene.add(m);
      this.trailMeshes.push(m);
      this.trailPositions.push(this.position.clone());
    }
  }

  private updateTrail(): void {
    if (this.trailMeshes.length === 0) return;
    for (let i = this.trailPositions.length - 1; i > 0; i--) {
      this.trailPositions[i].lerp(this.trailPositions[i - 1], 0.65);
    }
    this.trailPositions[0].copy(this.position);
    for (let i = 0; i < this.trailMeshes.length; i++) {
      this.trailMeshes[i].position.copy(this.trailPositions[i]);
    }
  }

  boostSpeed(multiplier: number): void {
    const curSpeed = this.velocity.length();
    if (curSpeed < 0.01) return;
    const maxSpeed = this.initialSpeed * 1.8;
    const nextSpeed = Math.min(maxSpeed, curSpeed * multiplier);
    this.velocity.multiplyScalar(nextSpeed / curSpeed);
    if (multiplier > 1) this.remainingDistance += 3.5;
  }

  deflect(deflector: ProjectileFighterRef, reflectDir: THREE.Vector3, speedBoost = 1.3): void {
    const dir = new THREE.Vector3(reflectDir.x, 0, reflectDir.z);
    if (dir.lengthSq() < 0.001) {
      dir.set(-this.velocity.x, 0, -this.velocity.z);
    }
    if (dir.lengthSq() < 0.001) dir.set(0, 0, 1);
    dir.normalize();

    const newSpeed = Math.max(this.velocity.length() * speedBoost, 16);
    this.velocity.copy(dir).multiplyScalar(newSpeed);
    this.lethalAttacker = deflector;
    this.owner = deflector;
    this.remainingDistance = Math.max(this.remainingDistance, 14);
    this.root.rotation.y = Math.atan2(dir.x, dir.z);

    deflector.recordDeflect();
    VisualFactory.spawnBurst(this.position, rgb(1, 1, 1), 10, 8, 0.26, 0.16);
    FloatingTextOverlay.spawn(this.position, 'DEFLECTED!', rgb(1, 1, 0), 0.85);
    SoundFX.play(SfxType.Clash, 0.95, 0.05, this.position.x);
    CameraRig.addShake(0.6, 0.1);
    this.matchHooks.triggerHitStop(0.6);
  }

  private update(dt: number, fighters: readonly ProjectileFighterRef[]): boolean {
    this.age += dt;

    if (this.fire) this.fire.uniforms.time.value += dt;
    if (this.spinPart) {
      this.spinPart.rotation.x += ((240 * Math.PI) / 180) * dt;
      this.spinPart.rotation.y += ((420 * Math.PI) / 180) * dt;
      this.spinPart.rotation.z += ((180 * Math.PI) / 180) * dt;
    }

    if (this.kind === ProjectileKind.SoulBolt && this.turnRate > 0.01 && this.age > 0.06) {
      this.applySoftHoming(dt, fighters);
    }

    const stepX = this.velocity.x * dt;
    const stepZ = this.velocity.z * dt;
    const stepDist = Math.hypot(stepX, stepZ);

    if (stepDist > 0.0001) {
      this.root.rotation.y = Math.atan2(this.velocity.x, this.velocity.z);
      const castR = (this.isGiant ? 0.36 : 0.24) * this.baseScale;
      const sweep = ArenaBuilder.sweepCircleObstacles(
        this.position.x,
        this.position.z,
        this.position.x + stepX,
        this.position.z + stepZ,
        castR,
        this.isPhantom,
        this.flightHeight
      );

      if (sweep.hit && sweep.collider) {
        if (sweep.collider.crateRef) {
          sweep.collider.crateRef.shatter();
          if (!this.pierceCrates) {
            if (this.kind === ProjectileKind.Fireball) {
              this.explodeFireball(sweep.point, fighters, null);
            }
            return false;
          }
        } else if (sweep.collider.barrelRef) {
          sweep.collider.barrelRef.ignite(
            this.velocity,
            this.lethalAttacker,
            this.kind === ProjectileKind.Fireball
          );
          if (this.kind === ProjectileKind.Fireball) {
            this.explodeFireball(sweep.point, fighters, null);
          }
          return false;
        } else {
          if (this.kind === ProjectileKind.Fireball) {
            this.explodeFireball(sweep.point, fighters, null);
          } else {
            VisualFactory.spawnBurst(sweep.point, this.accentColor, 6, 5, 0.2, 0.12);
            SoundFX.play(SfxType.Clash, 0.32, 0.12, this.position.x);
          }
          return false;
        }
      }

      // Staircase ramps & any other solid geometry the circle sweep doesn't cover
      if (
        ArenaBuilder.isAttackBlocked(
          this.position.x,
          this.flightHeight,
          this.position.z,
          this.position.x + stepX,
          this.flightHeight,
          this.position.z + stepZ
        )
      ) {
        if (this.kind === ProjectileKind.Fireball) {
          this.explodeFireball(this.position, fighters, null);
        } else {
          VisualFactory.spawnBurst(this.position.clone(), this.accentColor, 6, 5, 0.2, 0.12);
          SoundFX.play(SfxType.Clash, 0.32, 0.12, this.position.x);
        }
        return false;
      }

      this.position.x += stepX;
      this.position.z += stepZ;
      this.position.y = this.flightHeight;
      this.root.position.copy(this.position);
      this.remainingDistance -= stepDist;
    }

    this.updateTrail();

    if (this.checkFighterHits(fighters)) {
      return false;
    }

    if (this.remainingDistance <= 0) {
      if (this.kind === ProjectileKind.Fireball) {
        this.explodeFireball(this.position, fighters, null);
      }
      return false;
    }

    return true;
  }

  private applySoftHoming(dt: number, fighters: readonly ProjectileFighterRef[]): void {
    const speed = this.velocity.length();
    if (speed < 0.01) return;
    const fwdX = this.velocity.x / speed;
    const fwdZ = this.velocity.z / speed;

    let best: ProjectileFighterRef | null = null;
    let bestScore = Infinity;

    for (const f of fighters) {
      if (!f.isAlive || f === this.lethalAttacker) continue;
      if (this.lethalAttacker && this.lethalAttacker.isProtectedAlly(f)) continue;
      if (f.isStealthed) continue;

      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist < 0.3 || dist > 11) continue;

      const dot = fwdX * (dx / dist) + fwdZ * (dz / dist);
      if (dot < 0.25) continue;

      const score = dist * (1.35 - dot);
      if (score < bestScore) {
        bestScore = score;
        best = f;
      }
    }

    if (best) {
      const dx = best.position.x - this.position.x;
      const dz = best.position.z - this.position.z;
      const dist = Math.hypot(dx, dz) || 1;
      const desX = dx / dist;
      const desZ = dz / dist;

      // Rotate towards desired direction in XZ plane
      const curAngle = Math.atan2(fwdX, fwdZ);
      const desAngle = Math.atan2(desX, desZ);
      let diff = desAngle - curAngle;
      while (diff > Math.PI) diff -= Math.PI * 2;
      while (diff < -Math.PI) diff += Math.PI * 2;

      const maxTurn = this.turnRate * dt;
      const applied = Math.max(-maxTurn, Math.min(maxTurn, diff));
      const nextAngle = curAngle + applied;
      this.velocity.set(Math.sin(nextAngle) * speed, 0, Math.cos(nextAngle) * speed);
    }
  }

  private checkFighterHits(fighters: readonly ProjectileFighterRef[]): boolean {
    const radius =
      this.hitRadius *
      (1 + (this.baseScale - 1) * 0.65) *
      (this.isGiant ? 1.45 : 1.0);

    for (const target of fighters) {
      if (!target.isAlive || target === this.lethalAttacker) continue;
      if (this.lethalAttacker && this.lethalAttacker.isProtectedAlly(target)) continue;

      // Vertical overlap: don't hit fighters standing on a rooftop above/below the projectile
      const footY = target.position.y;
      if (this.position.y < footY - 0.35 || this.position.y > footY + 2.4) continue;

      const dx = target.position.x - this.position.x;
      const dz = target.position.z - this.position.z;
      if (Math.hypot(dx, dz) <= radius) {
        if (target.tryDeflectProjectile(this)) {
          return false;
        }

        if (this.kind === ProjectileKind.Fireball) {
          this.explodeFireball(this.position, fighters, target);
        } else {
          const hitDir = this.velocity.clone().normalize();
          target.receiveHit(this.lethalAttacker, hitDir, this.damage, this.sourceLabel);
        }
        return true;
      }
    }
    return false;
  }

  private explodeFireball(
    center: THREE.Vector3,
    fighters: readonly ProjectileFighterRef[],
    directTarget: ProjectileFighterRef | null
  ): void {
    const r = Math.max(1.2, this.splashRadius);
    VisualFactory.spawnBurst(
      new THREE.Vector3(center.x, center.y + 0.4, center.z),
      rgb(1.0, 0.52, 0.12),
      14,
      8.5,
      0.34,
      0.2
    );
    VisualFactory.spawnRingPulse(center, rgb(1.0, 0.42, 0.08, 0.85), 0.25, r, 0.3);
    SoundFX.play(SfxType.FireballExplode, 0.85, 0.05, this.position.x);
    CameraRig.addShake(0.45, 0.1);

    ArenaBuilder.smashCratesInCircle(center.x, center.z, r * 0.85, this.lethalAttacker);

    for (const f of fighters) {
      if (!f.isAlive || f === this.lethalAttacker) continue;
      if (this.lethalAttacker && this.lethalAttacker.isProtectedAlly(f)) continue;

      const dx = f.position.x - center.x;
      const dz = f.position.z - center.z;
      const dist = Math.hypot(dx, dz);
      const splashBlocked =
        f !== directTarget &&
        ArenaBuilder.isAttackBlocked(
          center.x,
          this.flightHeight,
          center.z,
          f.position.x,
          f.position.y + 0.85 * f.fighterScale,
          f.position.z
        );
      if (f === directTarget || (dist <= r && !splashBlocked)) {
        const pushDir =
          dist > 0.01
            ? new THREE.Vector3(dx / dist, 0, dz / dist)
            : this.velocity.clone().normalize();
        f.receiveHit(this.lethalAttacker, pushDir, this.damage, this.sourceLabel);
      }
    }
  }

  private destroy(): void {
    if (this.destroyed) return;
    this.destroyed = true;
    this.root.parent?.remove(this.root);
    for (const m of this.trailMeshes) {
      m.parent?.remove(m);
    }
    for (const mat of this.ownedMaterials) {
      mat.dispose();
    }
  }
}
