import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { SfxType, SoundFX } from '../audio/soundFX';
import { ConfigManager } from '../config/configManager';
import { ClassId, ClassTuning } from '../config/types';
import { CameraRig } from '../core/cameraRig';
import { rgb, VisualFactory } from '../core/visualFactory';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';
import { AbilityVisuals } from './abilityVisuals';
import { ClassDefinition } from './classCatalog';
import { CombatProjectile, ProjectileFighterRef, ProjectileKind, ProjectileMatchHooks } from '../combat/combatProjectile';
import { HazardFighterRef, HazardZone } from '../combat/hazardZone';

export interface AbilityFighterContext extends ProjectileFighterRef, HazardFighterRef {
  readonly classDef: ClassDefinition;
  readonly tuning: ClassTuning;
  readonly muzzleWorldPosition: THREE.Vector3;
  readonly facingDirection: THREE.Vector3;
  readonly hasCursorTarget: boolean;
  readonly cursorTargetWorldPos: THREE.Vector3;
  grantAegisWard(duration: number): void;
  applySpeedBuff(multiplier: number, duration: number): void;
  applyKnockback(impulse: THREE.Vector3): void;
  breakStealth(): void;
  teleportTo(x: number, z: number): void;
  activateStealth(duration: number): void;
}

export class ClassAbilityRunner {
  private readonly scene: THREE.Scene;
  private readonly fighter: AbilityFighterContext;
  private readonly getFighters: () => readonly AbilityFighterContext[];
  private readonly matchHooks: ProjectileMatchHooks;

  constructor(
    scene: THREE.Scene,
    fighter: AbilityFighterContext,
    getFighters: () => readonly AbilityFighterContext[],
    matchHooks: ProjectileMatchHooks
  ) {
    this.scene = scene;
    this.fighter = fighter;
    this.getFighters = getFighters;
    this.matchHooks = matchHooks;
  }

  tryActivate(): boolean {
    if (!this.fighter.isAlive) return false;
    const tuning = this.fighter.tuning;

    switch (this.fighter.classDef.id) {
      case ClassId.Templar:
        SoundFX.play(SfxType.AbilityTemplar, 0.9, 0.05, this.fighter.position.x);
        this.activateAegisSlam(tuning);
        return true;
      case ClassId.Ranger:
        SoundFX.play(SfxType.AbilityRanger, 0.92, 0.05, this.fighter.position.x);
        this.activateHuntersVolley(tuning);
        return true;
      case ClassId.Necromancer:
        SoundFX.play(SfxType.AbilityNecromancer, 0.9, 0.05, this.fighter.position.x);
        this.activateSoulBlink(tuning);
        return true;
      case ClassId.Pyromancer:
        SoundFX.play(SfxType.AbilityPyromancer, 0.95, 0.05, this.fighter.position.x);
        this.activateCinderNova(tuning);
        return true;
      case ClassId.Shadowblade:
        SoundFX.play(SfxType.AbilityShadowblade, 0.9, 0.05, this.fighter.position.x);
        this.activateVeilOfMist(tuning);
        return true;
      default:
        return false;
    }
  }

  /** Blasts don't pass through solid walls, buildings or staircases. */
  private isBlastBlocked(cx: number, cy: number, cz: number, other: AbilityFighterContext): boolean {
    return ArenaBuilder.isAttackBlocked(
      cx,
      cy + 0.85 * this.fighter.fighterScale,
      cz,
      other.position.x,
      other.position.y + 0.85 * other.fighterScale,
      other.position.z
    );
  }

  private activateAegisSlam(tuning: ClassTuning): void {
    const center = this.fighter.position.clone();
    this.fighter.grantAegisWard(tuning.abilityDuration);
    this.fighter.applySpeedBuff(1.12, tuning.abilityDuration);

    FloatingTextOverlay.spawn(
      center,
      'AEGIS SLAM! (SHIELD + REFLECT)',
      this.fighter.classDef.accentColor,
      1.1,
      { className: 'ability-cast', yOffset: 2.2 }
    );
    AbilityVisuals.spawnAegisShockwave(this.scene, center, tuning.abilityRadius);
    VisualFactory.spawnRingPulse(
      center,
      rgb(1, 0.85, 0.25, 0.9),
      0.4,
      tuning.abilityRadius,
      0.4
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(center.x, 0.9 * this.fighter.fighterScale, center.z),
      rgb(1, 0.88, 0.3),
      16,
      8.5,
      0.34,
      0.2
    );
    CameraRig.addShake(0.65, 0.14);

    ArenaBuilder.smashCratesInCircle(center.x, center.z, tuning.abilityRadius, this.fighter);

    // Reflect nearby enemy projectiles
    const projs = CombatProjectile.allActive;
    for (let i = projs.length - 1; i >= 0; i--) {
      const p = projs[i];
      if (!p || p.lethalAttacker === this.fighter) continue;
      if (p.lethalAttacker && this.fighter.isProtectedAlly(p.lethalAttacker)) continue;

      const dx = p.position.x - center.x;
      const dz = p.position.z - center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= tuning.abilityRadius) {
        const away =
          dist > 0.001
            ? new THREE.Vector3(dx / dist, 0, dz / dist)
            : new THREE.Vector3(0, 0, 1);
        p.deflect(this.fighter, away, tuning.abilityPower);
      }
    }

    // Blast and knock back nearby enemies (1 dmg)
    for (const other of this.getFighters()) {
      if (!other.isAlive || other === this.fighter || this.fighter.isProtectedAlly(other)) continue;
      const dx = other.position.x - center.x;
      const dz = other.position.z - center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= tuning.abilityRadius && !this.isBlastBlocked(center.x, center.y, center.z, other)) {
        const dir =
          dist > 0.001 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        other.applyKnockback(dir.clone().multiplyScalar(6.5));
        other.receiveHit(this.fighter, dir, 1, 'Aegis Slam');
      }
    }
  }

  private activateHuntersVolley(tuning: ClassTuning): void {
    this.fighter.breakStealth();
    const cCfg = ConfigManager.current.combat;
    const speed = cCfg.arrowMaxSpeed * 0.96;
    const range = Math.max(tuning.abilityRadius, cCfg.arrowRange);
    const origin = this.fighter.muzzleWorldPosition;
    const fwd = this.fighter.facingDirection;

    const spreadAngles = [-24, -12, 0, 12, 24];
    for (const deg of spreadAngles) {
      const rad = (deg * Math.PI) / 180;
      const cos = Math.cos(rad);
      const sin = Math.sin(rad);
      const dir = new THREE.Vector3(
        fwd.x * cos + fwd.z * sin,
        0,
        -fwd.x * sin + fwd.z * cos
      );
      const isCenter = deg === 0;
      CombatProjectile.spawn(
        this.scene,
        this.fighter,
        isCenter ? ProjectileKind.ChargedArrow : ProjectileKind.Arrow,
        origin,
        dir,
        isCenter ? speed * 1.08 : speed,
        range,
        isCenter ? 2 : 1,
        "Hunter's Volley",
        this.matchHooks,
        true
      );
    }

    // Crisp recoil backstep hop away from danger
    this.fighter.applyKnockback(fwd.clone().multiplyScalar(-9.5));

    FloatingTextOverlay.spawn(
      this.fighter.position,
      '5-ARROW VOLLEY!',
      this.fighter.classDef.accentColor,
      1.05,
      { className: 'ability-cast', yOffset: 2.2 }
    );
    AbilityVisuals.spawnVolleyArcFlash(this.scene, origin, fwd);
    VisualFactory.spawnBurst(origin, this.fighter.classDef.accentColor, 12, 7.5, 0.26, 0.16);
    VisualFactory.spawnRingPulse(
      new THREE.Vector3(
        this.fighter.position.x + fwd.x * 0.6,
        0,
        this.fighter.position.z + fwd.z * 0.6
      ),
      rgb(0.56, 1.0, 0.44, 0.8),
      0.3,
      2.4,
      0.28
    );
  }

  private activateSoulBlink(tuning: ClassTuning): void {
    const origin = this.fighter.position.clone();
    HazardZone.spawnWraithDecoy(this.scene, origin, this.fighter, tuning.abilityDuration);
    VisualFactory.spawnBurst(
      new THREE.Vector3(origin.x, 0.8 * this.fighter.fighterScale, origin.z),
      rgb(0.65, 0.35, 1),
      12,
      6.5,
      0.32,
      0.16
    );

    let target: THREE.Vector3;
    if (this.fighter.hasCursorTarget) {
      const toX = this.fighter.cursorTargetWorldPos.x - origin.x;
      const toZ = this.fighter.cursorTargetWorldPos.z - origin.z;
      const len = Math.hypot(toX, toZ);
      const dist = Math.min(len, tuning.abilityRadius);
      const dirX = len > 0.2 ? toX / len : this.fighter.facingDirection.x;
      const dirZ = len > 0.2 ? toZ / len : this.fighter.facingDirection.z;
      const step = Math.max(1.6, dist);
      target = new THREE.Vector3(origin.x + dirX * step, 0, origin.z + dirZ * step);
    } else {
      target = new THREE.Vector3(
        origin.x + this.fighter.facingDirection.x * tuning.abilityRadius,
        0,
        origin.z + this.fighter.facingDirection.z * tuning.abilityRadius
      );
    }

    target = ArenaBuilder.clampToSafeArenaPoint(target);
    this.fighter.teleportTo(target.x, target.z);

    AbilityVisuals.spawnSoulBlinkTether(this.scene, origin, target, this.fighter.fighterScale);
    FloatingTextOverlay.spawn(
      target,
      'SOUL BLINK! (WRAITH BOMB)',
      this.fighter.classDef.accentColor,
      1.1,
      { className: 'ability-cast', yOffset: 2.2 }
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(target.x, 0.8 * this.fighter.fighterScale, target.z),
      rgb(0.75, 0.45, 1),
      16,
      8.0,
      0.36,
      0.2
    );
    VisualFactory.spawnRingPulse(target, rgb(0.68, 0.36, 1, 0.88), 0.25, 2.8, 0.32);

    // Arrival Soul Burst: 1 dmg + 45% slow to nearby enemies
    for (const other of this.getFighters()) {
      if (!other.isAlive || other === this.fighter || this.fighter.isProtectedAlly(other)) continue;
      const dx = other.position.x - target.x;
      const dz = other.position.z - target.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 2.8 && !this.isBlastBlocked(target.x, this.fighter.position.y, target.z, other)) {
        const dir =
          dist > 0.001 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        other.applySlow(0.55, 1.8);
        other.receiveHit(this.fighter, dir, 1, 'Soul Blink');
      }
    }

    // Bonus homing Soul Bolt unleashed on arrival
    const cCfg = ConfigManager.current.combat;
    CombatProjectile.spawn(
      this.scene,
      this.fighter,
      ProjectileKind.SoulBolt,
      this.fighter.muzzleWorldPosition,
      this.fighter.facingDirection,
      cCfg.soulBoltSpeed * 1.08,
      cCfg.soulBoltRange,
      1,
      'Soul Blink Bolt',
      this.matchHooks
    );
  }

  private activateCinderNova(tuning: ClassTuning): void {
    const center = this.fighter.position.clone();
    this.fighter.applySpeedBuff(1.2, 1.2);

    FloatingTextOverlay.spawn(
      center,
      'CINDER NOVA! (2 DMG + BURN)',
      this.fighter.classDef.accentColor,
      1.15,
      { className: 'ability-cast', yOffset: 2.2 }
    );
    AbilityVisuals.spawnCinderNovaBurst(this.scene, center, tuning.abilityRadius);
    VisualFactory.spawnRingPulse(
      center,
      rgb(1, 0.55, 0.12, 0.95),
      0.4,
      tuning.abilityRadius,
      0.44
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(center.x, 0.8, center.z),
      rgb(1, 0.55, 0.12),
      22,
      10.5,
      0.4,
      0.24
    );
    CameraRig.addShake(0.85, 0.18);

    ArenaBuilder.smashCratesInCircle(center.x, center.z, tuning.abilityRadius, this.fighter);

    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * Math.PI * 2;
      const emberPos = ArenaBuilder.clampToSafeArenaPoint(
        new THREE.Vector3(
          center.x + Math.cos(a) * (tuning.abilityRadius * 0.68),
          0,
          center.z + Math.sin(a) * (tuning.abilityRadius * 0.68)
        )
      );
      HazardZone.spawnFireEmber(this.scene, emberPos, this.fighter, 1.45, tuning.abilityDuration);
    }

    const fighters = this.getFighters();
    for (const other of fighters) {
      if (!other.isAlive || other === this.fighter || this.fighter.isProtectedAlly(other)) continue;
      const dx = other.position.x - center.x;
      const dz = other.position.z - center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= tuning.abilityRadius && !this.isBlastBlocked(center.x, center.y, center.z, other)) {
        const dir =
          dist > 0.001 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        other.applyKnockback(dir.clone().multiplyScalar(5.5));
        other.receiveHit(this.fighter, dir, 2, 'Cinder Nova');
      }
    }
  }

  private activateVeilOfMist(tuning: ClassTuning): void {
    const center = this.fighter.position.clone();
    this.fighter.activateStealth(tuning.abilityDuration);

    FloatingTextOverlay.spawn(
      center,
      'SHADOW VEIL! (+MEGA LUNGE)',
      this.fighter.classDef.accentColor,
      1.1,
      { className: 'ability-cast', yOffset: 2.2 }
    );
    VisualFactory.spawnRingPulse(
      center,
      rgb(0.32, 0.94, 1, 0.88),
      0.25,
      tuning.abilityRadius,
      0.38
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(center.x, 0.7 * this.fighter.fighterScale, center.z),
      rgb(0.48, 0.94, 1),
      20,
      7.2,
      0.42,
      0.24
    );

    // Smoke bomb slows nearby rivals so Shadowblade can line up a lethal 1-shot flank
    for (const other of this.getFighters()) {
      if (!other.isAlive || other === this.fighter || this.fighter.isProtectedAlly(other)) continue;
      const dist = Math.hypot(other.position.x - center.x, other.position.z - center.z);
      if (dist <= tuning.abilityRadius && !this.isBlastBlocked(center.x, center.y, center.z, other)) {
        other.applySlow(0.65, 1.0);
      }
    }
  }
}
