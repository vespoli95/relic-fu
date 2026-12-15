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
        SoundFX.play(SfxType.AbilityTemplar, 0.85);
        this.activateAegisWard(tuning);
        return true;
      case ClassId.Ranger:
        SoundFX.play(SfxType.AbilityRanger, 0.9);
        this.activateHuntersVolley(tuning);
        return true;
      case ClassId.Necromancer:
        SoundFX.play(SfxType.AbilityNecromancer, 0.85);
        this.activateSoulBlink(tuning);
        return true;
      case ClassId.Pyromancer:
        SoundFX.play(SfxType.AbilityPyromancer, 0.9);
        this.activateCinderNova(tuning);
        return true;
      case ClassId.Shadowblade:
        SoundFX.play(SfxType.AbilityShadowblade, 0.85);
        this.activateVeilOfMist(tuning);
        return true;
      default:
        return false;
    }
  }

  private activateAegisWard(tuning: ClassTuning): void {
    this.fighter.grantAegisWard(tuning.abilityDuration);
    FloatingTextOverlay.spawn(
      this.fighter.position,
      'AEGIS WARD!',
      this.fighter.classDef.accentColor,
      0.85
    );
    VisualFactory.spawnRingPulse(
      this.fighter.position,
      rgb(1, 0.85, 0.25, 0.85),
      0.4,
      tuning.abilityRadius,
      0.35
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(
        this.fighter.position.x,
        0.9 * this.fighter.fighterScale,
        this.fighter.position.z
      ),
      rgb(1, 0.85, 0.25),
      10,
      6,
      0.28,
      0.16
    );

    const projs = CombatProjectile.allActive;
    for (let i = projs.length - 1; i >= 0; i--) {
      const p = projs[i];
      if (!p || p.lethalAttacker === this.fighter) continue;
      if (p.lethalAttacker && this.fighter.isProtectedAlly(p.lethalAttacker)) continue;

      const dx = p.position.x - this.fighter.position.x;
      const dz = p.position.z - this.fighter.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= tuning.abilityRadius) {
        const away =
          dist > 0.001
            ? new THREE.Vector3(dx / dist, 0, dz / dist)
            : new THREE.Vector3(0, 0, 1);
        p.deflect(this.fighter, away, tuning.abilityPower);
      }
    }
  }

  private activateHuntersVolley(tuning: ClassTuning): void {
    this.fighter.breakStealth();
    const cCfg = ConfigManager.current.combat;
    const speed = cCfg.arrowMinSpeed + (cCfg.arrowMaxSpeed - cCfg.arrowMinSpeed) * 0.72;
    const range = Math.max(tuning.abilityRadius, cCfg.arrowRange * 0.9);
    const origin = this.fighter.muzzleWorldPosition;
    const fwd = this.fighter.facingDirection;

    const spreadAngles = [-15, 0, 15];
    for (const deg of spreadAngles) {
      const rad = (deg * Math.PI) / 180;
      const cos = Math.cos(rad);
      const sin = Math.sin(rad);
      const dir = new THREE.Vector3(
        fwd.x * cos + fwd.z * sin,
        0,
        -fwd.x * sin + fwd.z * cos
      );
      CombatProjectile.spawn(
        this.scene,
        this.fighter,
        ProjectileKind.Arrow,
        origin,
        dir,
        speed,
        range,
        1,
        "Hunter's Volley",
        this.matchHooks
      );
    }

    FloatingTextOverlay.spawn(
      this.fighter.position,
      "HUNTER'S VOLLEY!",
      this.fighter.classDef.accentColor,
      0.85
    );
    VisualFactory.spawnBurst(origin, this.fighter.classDef.accentColor, 10, 6.5, 0.24, 0.14);
    VisualFactory.spawnRingPulse(
      new THREE.Vector3(
        this.fighter.position.x + fwd.x * 0.6,
        0,
        this.fighter.position.z + fwd.z * 0.6
      ),
      rgb(0.52, 0.96, 0.42, 0.7),
      0.3,
      2.1,
      0.25
    );
  }

  private activateSoulBlink(tuning: ClassTuning): void {
    const origin = this.fighter.position.clone();
    HazardZone.spawnWraithDecoy(this.scene, origin, this.fighter, tuning.abilityDuration);
    VisualFactory.spawnBurst(
      new THREE.Vector3(origin.x, 0.8 * this.fighter.fighterScale, origin.z),
      rgb(0.65, 0.35, 1),
      10,
      6,
      0.3,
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
      const step = Math.max(1.4, dist);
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
    FloatingTextOverlay.spawn(target, 'SOUL BLINK!', this.fighter.classDef.accentColor, 0.85);
    VisualFactory.spawnBurst(
      new THREE.Vector3(target.x, 0.8 * this.fighter.fighterScale, target.z),
      rgb(0.75, 0.45, 1),
      12,
      7,
      0.32,
      0.18
    );
    VisualFactory.spawnRingPulse(target, rgb(0.65, 0.35, 1, 0.8), 0.2, 2.0, 0.28);
  }

  private activateCinderNova(tuning: ClassTuning): void {
    const center = this.fighter.position.clone();

    FloatingTextOverlay.spawn(center, 'CINDER NOVA!', this.fighter.classDef.accentColor, 0.9);
    AbilityVisuals.spawnCinderNovaBurst(this.scene, center, tuning.abilityRadius);
    VisualFactory.spawnRingPulse(
      center,
      rgb(1, 0.55, 0.12, 0.9),
      0.4,
      tuning.abilityRadius,
      0.38
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(center.x, 0.7, center.z),
      rgb(1, 0.55, 0.12),
      16,
      9,
      0.36,
      0.2
    );
    CameraRig.addShake(0.65, 0.14);

    for (let i = 0; i < 5; i++) {
      const a = (i / 5) * Math.PI * 2;
      const emberPos = ArenaBuilder.clampToSafeArenaPoint(
        new THREE.Vector3(
          center.x + Math.cos(a) * (tuning.abilityRadius * 0.72),
          0,
          center.z + Math.sin(a) * (tuning.abilityRadius * 0.72)
        )
      );
      HazardZone.spawnFireEmber(this.scene, emberPos, this.fighter, 1.15, tuning.abilityDuration);
    }

    const fighters = this.getFighters();
    for (const other of fighters) {
      if (!other.isAlive || other === this.fighter || this.fighter.isProtectedAlly(other)) continue;
      const dx = other.position.x - center.x;
      const dz = other.position.z - center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= tuning.abilityRadius) {
        const dir =
          dist > 0.001 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        other.receiveHit(this.fighter, dir, 2, 'Cinder Nova');
      }
    }
  }

  private activateVeilOfMist(tuning: ClassTuning): void {
    this.fighter.activateStealth(tuning.abilityDuration);
    FloatingTextOverlay.spawn(
      this.fighter.position,
      'VEIL OF MIST! (+LUNGE)',
      this.fighter.classDef.accentColor,
      0.9
    );
    VisualFactory.spawnRingPulse(
      this.fighter.position,
      rgb(0.35, 0.88, 1, 0.8),
      0.2,
      tuning.abilityRadius * 1.6,
      0.34
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(
        this.fighter.position.x,
        0.7 * this.fighter.fighterScale,
        this.fighter.position.z
      ),
      rgb(0.48, 0.92, 1),
      14,
      5.5,
      0.36,
      0.2
    );
  }
}
