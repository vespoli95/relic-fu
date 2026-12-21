import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { ArenaFighterRef, RelicBlessingType } from '../arena/arenaInteractables';
import { SfxType, SoundFX } from '../audio/soundFX';
import { AbilityVisuals, OrbitRigHandle } from '../classes/abilityVisuals';
import { JUMP_ANIM_VARIANT_COUNT, updateCharacterAnimation } from '../classes/classAnimator';
import { AbilityFighterContext, ClassAbilityRunner } from '../classes/classAbilityRunner';
import { ClassDefinition } from '../classes/classCatalog';
import { spawnClassDeathSpectacle } from '../classes/classDeathEffects';
import { CharacterVisualRig, ClassVisualBuilder } from '../classes/classVisualBuilder';
import { ConfigManager } from '../config/configManager';
import { AttackArchetype, ClassId, ClassTuning, CombatConfig, getClassTuning, KNOCKBACK_DECELERATION } from '../config/types';
import { CameraRig, CameraTarget } from '../core/cameraRig';
import { rgb, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable, FighterInputFrame, FighterInputView, IInputSource } from '../input/types';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';
import { CombatProjectile, ProjectileKind } from './combatProjectile';

export interface FighterMatchHooks {
  getFighters(): readonly FighterController[];
  triggerHitStop(scale: number): void;
  recordDeflect(slotIndex: number): void;
  onFighterHit?(victim: FighterController, attacker: FighterController | null, damage: number): void;
  onFighterDash?(fighter: FighterController): void;
  onFighterAbility?(fighter: FighterController): void;
  onFighterEliminated(
    victim: FighterController,
    attacker: FighterController | null,
    sourceLabel: string
  ): void;
}

function moveTowardsScalar(cur: number, target: number, maxDelta: number): number {
  if (Math.abs(target - cur) <= maxDelta) return target;
  return cur + Math.sign(target - cur) * maxDelta;
}

function moveTowardsVecXZ(v: THREE.Vector3, tx: number, tz: number, maxDelta: number): void {
  const dx = tx - v.x;
  const dz = tz - v.z;
  const dist = Math.hypot(dx, dz);
  if (dist <= maxDelta || dist < 1e-8) {
    v.x = tx;
    v.z = tz;
    return;
  }
  const s = maxDelta / dist;
  v.x += dx * s;
  v.z += dz * s;
}

function lerpAngleY(cur: number, target: number, t: number): number {
  let diff = target - cur;
  while (diff > Math.PI) diff -= Math.PI * 2;
  while (diff < -Math.PI) diff += Math.PI * 2;
  return cur + diff * Math.min(1, Math.max(0, t));
}

const JUMP_VELOCITY = 12.8;
const GRAVITY = 42.0;
const FLIP_DURATION = 0.48;
const FIGHTER_COLLISION_RADIUS = 0.68;
const sharedHumanHaloGeo = new THREE.RingGeometry(0.45, 0.56, 32);

export class FighterController
  implements FighterInputView, ArenaFighterRef, AbilityFighterContext, CameraTarget
{
  readonly slotIndex: number;
  readonly teamIndex: number;
  readonly displayName: string;
  readonly isBot: boolean;
  readonly classDef: ClassDefinition;

  private readonly scene: THREE.Scene;
  private readonly input: IInputSource;
  private readonly matchHooks: FighterMatchHooks;
  private readonly root = new THREE.Group();
  private readonly rig: CharacterVisualRig;
  private readonly abilityRunner: ClassAbilityRunner;

  private aimLine: THREE.Mesh;
  private chargeRing: THREE.Mesh;
  private aegisRig: OrbitRigHandle;
  private shadowMistRig: OrbitRigHandle;
  private empoweredAura: THREE.Mesh;
  private groundShadow: THREE.Mesh;
  private mouseReticle: OrbitRigHandle | null = null;
  private ownedTransparentMats: THREE.Material[] = [];

  maxHealth = 3;
  currentHealth = 3;
  isAlive = true;
  fighterScale = 1;
  activeBlessing: RelicBlessingType = RelicBlessingType.None;
  hasCursorTarget = false;
  readonly cursorTargetWorldPos = new THREE.Vector3();

  private posY = 0;
  private velY = 0;
  private groundY = 0;
  private jumpFlipActive = false;
  private jumpFlipProgress = 0;
  private jumpAnimVariant = 0;
  private lastJumpAnimVariant = -1;
  private airborneState = false;
  private coyoteTimer = 0;
  private jumpBufferTimer = 0;
  private jumpCooldownTimer = 0;

  private velocity = new THREE.Vector3();
  private knockbackVel = new THREE.Vector3();
  private facing = new THREE.Vector3(0, 0, 1);

  private isDrawingBow = false;
  private bowChargeTime = 0;
  private primaryCooldownTimer = 0;
  private lastPrimaryCooldownMax = 0.5;
  private dashTimer = 0;
  private dashCooldownTimer = 0;
  private invulnTimer = 0;
  private dashDir = new THREE.Vector3(0, 0, 1);

  private abilityCooldownTimer = 0;
  private walkAnimPhase = 0;
  private wasSwimming = false;
  private strokeCooldown = 0;
  private attackAnimTimer = 0;
  private attackAnimDuration = 0.22;
  private attackSwingParity = 1;
  private abilityAnimTimer = 0;
  private abilityAnimDuration = 0.36;
  private hitFlashTimer = 0;

  private deathAnimActive = false;
  private deathAnimElapsed = 0;
  private deathOrigin = new THREE.Vector3();
  private deathHitDir = new THREE.Vector3(0, 0, 1);

  private aegisTimer = 0;
  private shieldCharges = 0;
  private stealthTimer = 0;
  private speedBuffTimer = 0;
  private speedBuffMult = 1;
  private slowTimer = 0;
  private slowFactor = 1;
  private snarePopupCooldown = 0;
  private unscaledClock = 0;
  private muzzleTmp = new THREE.Vector3();

  constructor(
    scene: THREE.Scene,
    slotIndex: number,
    displayName: string,
    classDef: ClassDefinition,
    inputSource: IInputSource,
    isBot: boolean,
    spawnPos: THREE.Vector3,
    teamIndex: number,
    matchHooks: FighterMatchHooks
  ) {
    this.scene = scene;
    this.slotIndex = slotIndex;
    this.displayName = displayName;
    this.classDef = classDef;
    this.input = inputSource;
    this.isBot = isBot;
    this.teamIndex = teamIndex;
    this.matchHooks = matchHooks;

    this.maxHealth = Math.max(1, Math.min(6, Math.round(ConfigManager.current.combat.fighterMaxHealth)));
    this.currentHealth = this.maxHealth;

    this.root.name = `Fighter_Slot${slotIndex}_${ClassId[classDef.id]}`;
    this.root.position.set(spawnPos.x, 0, spawnPos.z);
    this.scene.add(this.root);

    this.rig = ClassVisualBuilder.buildCharacterMesh(this.root, classDef, true);

    const ringParent = this.rig.groundRingGroup ?? this.rig.root;

    if (teamIndex >= 0) {
      const teamCol = teamIndex === 0 ? rgb(1, 0.78, 0.2) : rgb(0.25, 0.72, 1);
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        ringParent,
        'TeamBannerRing',
        [0, 0.058, 0],
        [1.46, 0.025, 1.46],
        VisualFactory.createLitMaterial(
          teamCol,
          0.2,
          0.7,
          rgb(teamCol.r * 0.7, teamCol.g * 0.7, teamCol.b * 0.7)
        ),
        false
      );
    }

    if (!isBot) {
      const haloMat = new THREE.MeshBasicMaterial({
        color: 0xfff4c2,
        side: THREE.DoubleSide,
      });
      const halo = new THREE.Mesh(sharedHumanHaloGeo, haloMat);
      halo.name = 'HumanHaloRing';
      halo.position.set(0, 0.054, 0);
      halo.rotation.x = -Math.PI / 2;
      halo.castShadow = false;
      halo.receiveShadow = false;
      ringParent.add(halo);
      this.ownedTransparentMats.push(haloMat);
    }

    const arrowMat = new THREE.MeshBasicMaterial({
      color: new THREE.Color(
        classDef.accentColor.r,
        classDef.accentColor.g,
        classDef.accentColor.b
      ),
    });
    const chevL = VisualFactory.createPrimitiveVisual(
      'cube',
      ringParent,
      'FacingChevronL',
      [-0.15, 0.072, 0.92],
      [0.14, 0.05, 0.42],
      arrowMat,
      false
    );
    setUnityEuler(chevL, 0, 35, 0);
    const chevR = VisualFactory.createPrimitiveVisual(
      'cube',
      ringParent,
      'FacingChevronR',
      [0.15, 0.072, 0.92],
      [0.14, 0.05, 0.42],
      arrowMat,
      false
    );
    setUnityEuler(chevR, 0, -35, 0);
    this.ownedTransparentMats.push(arrowMat);

    const aimMat = VisualFactory.createTransparentMaterial(
      rgb(classDef.accentColor.r, classDef.accentColor.g, classDef.accentColor.b, 0.65)
    );
    this.aimLine = VisualFactory.createPrimitiveVisual(
      'cube',
      this.root,
      'BowAimLine',
      [0, 0.12, 1.5],
      [0.12, 0.04, 2.5],
      aimMat,
      false
    );
    this.aimLine.visible = false;

    const chargeMat = VisualFactory.createTransparentMaterial(rgb(1, 0.92, 0.45, 0.45));
    this.chargeRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'BowChargeRing',
      [0, 0.07, 0],
      [1.5, 0.03, 1.5],
      chargeMat,
      false
    );
    this.chargeRing.visible = false;

    this.aegisRig = AbilityVisuals.createAegisWardRig(this.root);
    this.aegisRig.root.visible = false;

    this.shadowMistRig = AbilityVisuals.createShadowMistRig(this.root);
    this.shadowMistRig.root.visible = false;

    const empMat = VisualFactory.createTransparentMaterial(rgb(0.32, 0.95, 1, 0.45));
    this.empoweredAura = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'EmpoweredAura',
      [0, 0.09, 0],
      [1.85, 0.04, 1.85],
      empMat,
      false
    );
    this.empoweredAura.visible = false;

    const shadowMat = VisualFactory.createTransparentMaterial(rgb(0.04, 0.05, 0.09, 0.62));
    this.groundShadow = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'GroundShadow',
      [0, 0.022, 0],
      [1.48, 0.012, 1.48],
      shadowMat,
      false
    );
    this.ownedTransparentMats.push(aimMat, chargeMat, empMat, shadowMat);

    if (!isBot && slotIndex === 0) {
      this.mouseReticle = AbilityVisuals.createMouseReticle(this.scene, classDef.accentColor);
    }

    this.applyFighterScale(ConfigManager.current.arena.fighterScale);

    this.abilityRunner = new ClassAbilityRunner(
      this.scene,
      this,
      () => this.matchHooks.getFighters(),
      { triggerHitStop: (s) => this.matchHooks.triggerHitStop(s) }
    );

    this.shieldCharges = Math.max(0, this.tuning.startingShieldCharges);
  }

  get tuning(): ClassTuning {
    return getClassTuning(ConfigManager.current, this.classDef.id);
  }

  get position(): THREE.Vector3 {
    return this.root.position;
  }

  get rotationY(): number {
    return this.root.rotation.y;
  }

  get isDashing(): boolean {
    return this.dashTimer > 0;
  }

  get isAirborne(): boolean {
    return this.airborneState;
  }

  get isInvulnerable(): boolean {
    return this.invulnTimer > 0;
  }

  get isStealthed(): boolean {
    return this.stealthTimer > 0;
  }

  get isShadowStrikeEmpowered(): boolean {
    return this.isStealthed;
  }

  get hasAegisWard(): boolean {
    return this.aegisTimer > 0 || this.shieldCharges > 0;
  }

  get dashCooldownNormalized(): number {
    if (this.dashTimer > 0) return 1;
    return Math.max(0, Math.min(1, this.dashCooldownTimer / Math.max(0.01, this.effectiveDashRecoveryDelay())));
  }

  get primaryCooldownNormalized(): number {
    return Math.max(
      0,
      Math.min(1, this.primaryCooldownTimer / Math.max(0.01, this.lastPrimaryCooldownMax))
    );
  }

  get abilityCooldownNormalized(): number {
    return Math.max(
      0,
      Math.min(1, this.abilityCooldownTimer / Math.max(0.01, this.tuning.abilityCooldown))
    );
  }

  get abilityCooldownSecondsRemaining(): number {
    return Math.max(0, this.abilityCooldownTimer);
  }

  get abilityActiveSecondsRemaining(): number {
    if (this.aegisTimer > 0) return this.aegisTimer;
    if (this.stealthTimer > 0) return this.stealthTimer;
    return 0;
  }

  get chargeNormalized(): number {
    return this.isDrawingBow
      ? Math.max(
          0,
          Math.min(1, this.bowChargeTime / Math.max(0.05, ConfigManager.current.combat.arrowMaxChargeTime))
        )
      : 0;
  }

  get facingDirection(): THREE.Vector3 {
    return this.facing.clone();
  }

  get muzzleWorldPosition(): THREE.Vector3 {
    this.root.updateMatrixWorld(true);
    this.rig.weaponMuzzle.getWorldPosition(this.muzzleTmp);
    return this.muzzleTmp.clone();
  }

  isProtectedAlly(other: AllyComparable): boolean {
    if (!other || other === this) return false;
    if (!ConfigManager.current.match.teamMode) return false;
    if (ConfigManager.current.match.friendlyFire) return false;
    return this.teamIndex >= 0 && this.teamIndex === other.teamIndex;
  }

  /** Short coyote-style grace delay after a dash ends before the next dash is allowed (no long cooldown). */
  private effectiveDashRecoveryDelay(): number {
    let cd = ConfigManager.current.movement.dashRecoveryDelay;
    if (this.activeBlessing === RelicBlessingType.HasteRune) cd *= 0.5;
    return cd;
  }

  private effectiveAttackCooldown(baseCd: number): number {
    let mult = Math.max(0.4, this.tuning.attackSpeedMultiplier);
    if (this.activeBlessing === RelicBlessingType.HasteRune) mult *= 1.35;
    return baseCd / mult;
  }

  private applyFighterScale(scale: number): void {
    this.fighterScale = Math.max(0.45, Math.min(1.4, scale));
    this.rig.root.scale.set(this.fighterScale, this.fighterScale, this.fighterScale);
    this.rig.groundRingGroup?.scale.set(this.fighterScale, 1, this.fighterScale);
    this.aegisRig.root.scale.set(this.fighterScale, this.fighterScale, this.fighterScale);
    this.shadowMistRig.root.scale.set(this.fighterScale, this.fighterScale, this.fighterScale);
    this.empoweredAura.scale.set(1.85 * this.fighterScale, 0.04, 1.85 * this.fighterScale);
    if (this.groundShadow) {
      this.groundShadow.scale.set(1.48 * this.fighterScale, 0.012, 1.48 * this.fighterScale);
    }
  }

  update(dt: number, unscaledDt: number, gameplayActive: boolean): void {
    this.unscaledClock += unscaledDt;

    if (this.deathAnimActive) {
      this.updateDeathSequence(dt, unscaledDt);
      return;
    }

    if (!this.isAlive) {
      this.aimLine.visible = false;
      this.chargeRing.visible = false;
      if (this.mouseReticle) this.mouseReticle.root.visible = false;
      return;
    }

    if (!gameplayActive) {
      this.aimLine.visible = false;
      this.chargeRing.visible = false;
      if (this.mouseReticle) this.mouseReticle.root.visible = false;
      if (this.aegisRig.root.visible) this.aegisRig.update(unscaledDt, this.unscaledClock);
      if (this.shadowMistRig.root.visible) this.shadowMistRig.update(unscaledDt, this.unscaledClock);
      // Keep unique class idle stances alive during Countdown & RoundOver!
      updateCharacterAnimation(this.rig, {
        classId: this.classDef.id,
        dt: unscaledDt,
        clock: this.unscaledClock,
        fighterScale: this.fighterScale,
        planarSpeed: 0,
        walkPhase: this.walkAnimPhase,
        isDashing: false,
        isAirborne: false,
        jumpFlipActive: false,
        jumpFlipProgress: 0,
        isDrawingBow: false,
        bowChargeNorm: 0,
        attackAnimProgress: 0,
        attackSwingParity: this.attackSwingParity,
        abilityAnimProgress: 0,
        isStealthed: this.isStealthed,
        isEmpowered: this.isShadowStrikeEmpowered,
      });
      return;
    }

    this.updateTimers(dt, unscaledDt);

    const frame = this.input.pollInput(this, dt);
    this.hasCursorTarget = frame.hasCursorWorldPos;
    this.cursorTargetWorldPos.set(frame.cursorWorldX, 0, frame.cursorWorldZ);

    if (this.mouseReticle) {
      this.mouseReticle.root.visible = frame.hasCursorWorldPos;
      if (frame.hasCursorWorldPos) {
        this.mouseReticle.root.position.set(frame.cursorWorldX, 0.02, frame.cursorWorldZ);
        this.mouseReticle.update(unscaledDt, this.unscaledClock);
      }
    }

    const aimMagSq = frame.aimX * frame.aimX + frame.aimZ * frame.aimZ;
    const useAimX = aimMagSq > 0.04 ? frame.aimX : frame.moveX;
    const useAimZ = aimMagSq > 0.04 ? frame.aimZ : frame.moveZ;
    const useLen = Math.hypot(useAimX, useAimZ);
    if (useLen > 0.2) {
      this.facing.set(useAimX / useLen, 0, useAimZ / useLen);
      const targetYaw = Math.atan2(this.facing.x, this.facing.z);
      // Shots use facing immediately. Turn the phone fighter's muzzle and bow
      // guide with the shot, even on a one-frame reversal.
      const aiming = this.input.kind === 'remote_phone' &&
        (frame.throwHeld || frame.throwPressed || frame.throwReleased || frame.abilityPressed);
      const turnStep = aiming ? 1 : !this.isBot ? Math.min(1, unscaledDt * 24) : Math.min(1, dt * 18);
      this.root.rotation.y = lerpAngleY(this.root.rotation.y, targetYaw, turnStep);
    }

    this.handleDashInput(frame);
    this.handleJumpInput(frame);
    this.handleAbilityInput(frame);
    this.handlePrimaryAttackInput(frame, dt);
    const wasAirborne = this.airborneState;
    this.updateMovement(frame, dt);
    const swimming = this.isSwimming;
    this.strokeCooldown -= dt;
    if (swimming && !this.wasSwimming) {
      SoundFX.play(SfxType.Splash, 0.75, 0.1, this.position.x);
      this.strokeCooldown = 0.5;
    } else if (swimming && this.strokeCooldown <= 0 && this.velocity.lengthSq() > 0.2) {
      SoundFX.play(SfxType.Splash, 0.26, 0.16, this.position.x);
      this.strokeCooldown = Math.PI / 6;
    } else if (wasAirborne && !this.airborneState && !swimming) {
      SoundFX.play(SfxType.Land, 0.65, 0.08, this.position.x);
    }
    this.wasSwimming = swimming;
    this.updateVisualStates(dt, unscaledDt);
  }

  private updateTimers(dt: number, unscaledDt: number): void {
    if (this.dashTimer > 0) {
      this.dashTimer -= dt;
      // Dash just finished: start the short recovery delay before another dash is allowed.
      if (this.dashTimer <= 0) this.dashCooldownTimer = this.effectiveDashRecoveryDelay();
    } else if (this.dashCooldownTimer > 0) {
      this.dashCooldownTimer -= dt;
    }
    if (this.invulnTimer > 0) this.invulnTimer -= dt;
    if (this.primaryCooldownTimer > 0) this.primaryCooldownTimer -= dt;
    if (this.abilityCooldownTimer > 0) this.abilityCooldownTimer -= dt;
    if (this.aegisTimer > 0) this.aegisTimer -= dt;
    if (this.attackAnimTimer > 0) this.attackAnimTimer -= dt;
    if (this.abilityAnimTimer > 0) this.abilityAnimTimer -= dt;
    if (this.snarePopupCooldown > 0) this.snarePopupCooldown -= dt;
    if (this.coyoteTimer > 0) this.coyoteTimer -= dt;
    if (this.jumpBufferTimer > 0) this.jumpBufferTimer -= dt;
    if (this.jumpCooldownTimer > 0) this.jumpCooldownTimer -= dt;

    if (this.hitFlashTimer > 0) {
      this.hitFlashTimer -= unscaledDt;
      if (this.hitFlashTimer <= 0) this.restoreMaterialColors();
    }

    if (this.stealthTimer > 0) {
      this.stealthTimer -= dt;
      if (this.stealthTimer <= 0) this.setStealthVisual(false);
    }

    if (this.slowTimer > 0) {
      this.slowTimer -= dt;
      if (this.slowTimer <= 0) this.slowFactor = 1;
    }

    if (this.speedBuffTimer > 0) {
      this.speedBuffTimer -= dt;
      if (this.speedBuffTimer <= 0) this.speedBuffMult = 1;
    }
  }

  private handleDashInput(frame: FighterInputFrame): void {
    if (!frame.dashPressed || this.dashCooldownTimer > 0 || this.dashTimer > 0) return;

    const moveCfg = ConfigManager.current.movement;
    const moveLen = Math.hypot(frame.moveX, frame.moveZ);
    if (moveLen > 0.2) {
      this.dashDir.set(frame.moveX / moveLen, 0, frame.moveZ / moveLen);
    } else {
      this.dashDir.copy(this.facing);
    }

    this.dashTimer = moveCfg.dashDuration;
    this.invulnTimer = Math.max(this.invulnTimer, moveCfg.dashInvulnDuration);
    this.isDrawingBow = false;

    VisualFactory.spawnBurst(
      new THREE.Vector3(
        this.position.x,
        this.posY + 0.6 * this.fighterScale,
        this.position.z
      ),
      this.classDef.accentColor,
      7,
      5,
      0.24,
      0.14
    );
    SoundFX.play(SfxType.Dash, 0.75, 0.05, this.position.x);
    this.matchHooks.onFighterDash?.(this);
  }

  private handleJumpInput(frame: FighterInputFrame): void {
    if (frame.jumpPressed) {
      this.jumpBufferTimer = 0.12;
    }

    if (
      this.jumpBufferTimer > 0 &&
      this.jumpCooldownTimer <= 0 &&
      (!this.airborneState || this.coyoteTimer > 0)
    ) {
      this.velY = JUMP_VELOCITY;
      this.airborneState = true;
      this.coyoteTimer = 0;
      this.jumpBufferTimer = 0;
      this.jumpCooldownTimer = 0.14;
      this.jumpFlipActive = true;
      this.jumpFlipProgress = 0;
      if (JUMP_ANIM_VARIANT_COUNT > 1) {
        if (this.lastJumpAnimVariant >= 0 && this.lastJumpAnimVariant < JUMP_ANIM_VARIANT_COUNT) {
          const offset = 1 + Math.floor(Math.random() * (JUMP_ANIM_VARIANT_COUNT - 1));
          this.jumpAnimVariant = (this.lastJumpAnimVariant + offset) % JUMP_ANIM_VARIANT_COUNT;
        } else {
          this.jumpAnimVariant = Math.floor(Math.random() * JUMP_ANIM_VARIANT_COUNT);
        }
        this.lastJumpAnimVariant = this.jumpAnimVariant;
      }

      VisualFactory.spawnBurst(
        new THREE.Vector3(this.position.x, this.posY + 0.12, this.position.z),
        rgb(0.92, 0.9, 0.85),
        6,
        3.8,
        0.22,
        0.11
      );
      SoundFX.play(SfxType.Jump, 0.55, 0.05, this.position.x);
    }
  }

  private handleAbilityInput(frame: FighterInputFrame): void {
    if (!frame.abilityPressed || this.abilityCooldownTimer > 0) return;
    if (this.abilityRunner.tryActivate()) {
      SoundFX.voice(this.classDef.id, 'Ability', this.position.x);
      this.abilityCooldownTimer = this.tuning.abilityCooldown;
      this.abilityAnimDuration = 0.36;
      this.abilityAnimTimer = this.abilityAnimDuration;
      this.matchHooks.onFighterAbility?.(this);
    }
  }

  private handlePrimaryAttackInput(frame: FighterInputFrame, dt: number): void {
    const cCfg = ConfigManager.current.combat;

    switch (this.classDef.archetype) {
      case AttackArchetype.Melee:
        if ((frame.throwPressed || frame.throwHeld) && this.primaryCooldownTimer <= 0) {
          this.executeMeleeStrike(cCfg);
        }
        break;
      case AttackArchetype.RangedBow:
        this.handleRangerBowInput(frame, dt, cCfg);
        break;
      case AttackArchetype.RangedFireball:
        if ((frame.throwPressed || frame.throwHeld) && this.primaryCooldownTimer <= 0) {
          this.firePyromancerFireball(cCfg);
        }
        break;
      case AttackArchetype.RangedIce:
        if ((frame.throwPressed || frame.throwHeld) && this.primaryCooldownTimer <= 0) {
          this.fireRangedVolley(ProjectileKind.Ice, cCfg.arrowMinSpeed * 1.22, cCfg.arrowRange, 1, 'Ice Lance');
          this.lastPrimaryCooldownMax = this.effectiveAttackCooldown(cCfg.soulBoltCooldown);
          this.primaryCooldownTimer = this.lastPrimaryCooldownMax;
          this.attackAnimDuration = this.attackAnimTimer = .27;
          SoundFX.play(SfxType.SoulBoltCast, .72, .16, this.position.x);
          SoundFX.voice(this.classDef.id, 'Attack', this.position.x);
        }
        break;
      case AttackArchetype.RangedSoulBolt:
        if ((frame.throwPressed || frame.throwHeld) && this.primaryCooldownTimer <= 0) {
          this.fireNecromancerSoulBolt(cCfg);
        }
        break;
    }
  }

  private executeMeleeStrike(cCfg: CombatConfig): void {
    const isTemplar = this.classDef.id === ClassId.Templar;
    const maul = this.classDef.id === ClassId.Warlord;
    const fans = this.classDef.id === ClassId.Kitsune;
    const empoweredLunge = this.isShadowStrikeEmpowered;
    this.breakStealth();

    const cd = this.effectiveAttackCooldown(cCfg.meleeCooldown * (isTemplar || maul ? 1.28 : 1.14));
    this.lastPrimaryCooldownMax = cd;
    this.primaryCooldownTimer = cd;
    this.attackAnimDuration = isTemplar || maul ? 0.32 : 0.22;
    this.attackAnimTimer = this.attackAnimDuration;
    this.attackSwingParity *= -1;

    let lungeDist = cCfg.meleeLungeDistance * (isTemplar || maul ? 0.78 : 1);
    if (empoweredLunge) lungeDist *= this.tuning.abilityPower;
    this.knockbackVel.addScaledVector(this.facing, lungeDist * 7.2);

    let reach = cCfg.meleeRange * (maul ? 1.18 : isTemplar ? 1 : fans ? .82 : .88);
    if (empoweredLunge) reach *= 1.3;
    if (this.activeBlessing === RelicBlessingType.GiantRelic) reach *= 1.38;
    const split = this.activeBlessing === RelicBlessingType.SplitRelic;
    // Split the dagger swing outward on both sides, keeping Shadowblade melee-only.
    const halfArcDeg = cCfg.meleeArcDegrees * (fans ? 1.18 : isTemplar ? 0.95 : 0.78) * 0.5
      + (split && !isTemplar ? 10 : 0);

    SoundFX.play(isTemplar || maul ? SfxType.HeavySlash : SfxType.QuickSlash, 0.92, 0.05, this.position.x);
    SoundFX.voice(this.classDef.id, 'Attack', this.position.x);

    if (empoweredLunge) {
      const trailEnd = this.position.clone().addScaledVector(this.facing, reach * 1.1);
      AbilityVisuals.spawnPhantomSlashTrail(this.scene, this.position, trailEnd, this.fighterScale);
      FloatingTextOverlay.spawn(this.position, 'PHANTOM STRIKE!', rgb(0.35, 0.96, 1.0), 0.9);
    }

    const slashCenter = new THREE.Vector3(
      this.position.x + this.facing.x * (reach * 0.55),
      this.posY,
      this.position.z + this.facing.z * (reach * 0.55)
    );
    const slashCol = this.classDef.accentColor;
    VisualFactory.spawnBurst(
      new THREE.Vector3(slashCenter.x, this.posY + 0.85 * this.fighterScale, slashCenter.z),
      slashCol,
      isTemplar ? 12 : 10,
      7.5,
      0.24,
      0.16
    );
    VisualFactory.spawnRingPulse(
      new THREE.Vector3(
        this.position.x + this.facing.x * (0.75 * this.fighterScale),
        this.groundY,
        this.position.z + this.facing.z * (0.75 * this.fighterScale)
      ),
      rgb(slashCol.r, slashCol.g, slashCol.b, 0.78),
      0.35,
      reach * 0.95,
      0.22
    );

    if (split && isTemplar) {
      CombatProjectile.spawn(
        this.scene,
        this,
        ProjectileKind.Arrow,
        this.muzzleWorldPosition,
        this.facing,
        20,
        8,
        1,
        'Relic Wave',
        { triggerHitStop: (s) => this.matchHooks.triggerHitStop(s) }
      );
    }

    ArenaBuilder.smashCratesInCircle(slashCenter.x, slashCenter.z, reach * 0.65, this);

    const fighters = this.matchHooks.getFighters();
    const attackLabel = this.classDef.basicAttackName;
    for (const other of fighters) {
      if (!other.isAlive || other === this || this.isProtectedAlly(other)) continue;
      const dx = other.position.x - this.position.x;
      const dz = other.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= reach) {
        if (
          ArenaBuilder.isAttackBlocked(
            this.position.x,
            this.posY + 0.85 * this.fighterScale,
            this.position.z,
            other.position.x,
            other.position.y + 0.85 * other.fighterScale,
            other.position.z
          )
        ) {
          continue;
        }
        let angleDeg = 0;
        if (dist > 0.01) {
          const dot = Math.max(
            -1,
            Math.min(1, (this.facing.x * dx + this.facing.z * dz) / dist)
          );
          angleDeg = (Math.acos(dot) * 180) / Math.PI;
        }
        if (angleDeg <= halfArcDeg) {
          other.receiveHit(this, this.facing, 2, attackLabel, empoweredLunge);
        }
      }
    }
  }

  private handleRangerBowInput(frame: FighterInputFrame, dt: number, cCfg: CombatConfig): void {
    if (this.primaryCooldownTimer > 0) {
      this.isDrawingBow = false;
      this.bowChargeTime = 0;
      return;
    }

    if (frame.throwHeld) {
      this.isDrawingBow = true;
      this.bowChargeTime = Math.min(this.bowChargeTime + dt, cCfg.arrowMaxChargeTime);
    } else if (this.isDrawingBow || frame.throwReleased) {
      const ratio = Math.max(
        0,
        Math.min(1, this.bowChargeTime / Math.max(0.05, cCfg.arrowMaxChargeTime))
      );
      const isFullDraw = ratio >= 0.75;
      const speed = cCfg.arrowMinSpeed + (cCfg.arrowMaxSpeed - cCfg.arrowMinSpeed) * ratio;
      const range = cCfg.arrowRange * (0.72 + (1.18 - 0.72) * ratio);
      const dmg = isFullDraw ? 2 : 1;
      const kind = isFullDraw ? ProjectileKind.ChargedArrow : ProjectileKind.Arrow;
      const label = isFullDraw ? 'Power Arrow' : 'Longbow Arrow';

      this.fireRangedVolley(kind, speed, range, dmg, label);
      SoundFX.play(SfxType.BowRelease, isFullDraw ? 0.95 : 0.78, 0.05, this.position.x);
      SoundFX.voice(this.classDef.id, 'Attack', this.position.x);

      const cd = this.effectiveAttackCooldown(cCfg.arrowCooldown);
      this.lastPrimaryCooldownMax = cd;
      this.primaryCooldownTimer = cd;
      this.attackAnimDuration = 0.18;
      this.attackAnimTimer = this.attackAnimDuration;
      this.isDrawingBow = false;
      this.bowChargeTime = 0;
    }
  }

  private firePyromancerFireball(cCfg: CombatConfig): void {
    this.fireRangedVolley(
      ProjectileKind.Fireball,
      cCfg.fireballSpeed,
      cCfg.fireballRange,
      1,
      'Fireball'
    );
    SoundFX.play(SfxType.FireballCast, 0.88, 0.05, this.position.x);
    SoundFX.voice(this.classDef.id, 'Attack', this.position.x);
    VisualFactory.spawnBurst(this.muzzleWorldPosition, rgb(1, 0.55, 0.12), 5, 4, 0.18, 0.12);

    const cd = this.effectiveAttackCooldown(cCfg.fireballCooldown);
    this.lastPrimaryCooldownMax = cd;
    this.primaryCooldownTimer = cd;
    this.attackAnimDuration = 0.24;
    this.attackAnimTimer = this.attackAnimDuration;
    this.attackSwingParity *= -1;
  }

  private fireNecromancerSoulBolt(cCfg: CombatConfig): void {
    this.fireRangedVolley(
      ProjectileKind.SoulBolt,
      cCfg.soulBoltSpeed,
      cCfg.soulBoltRange,
      1,
      'Soul Bolt'
    );
    SoundFX.play(SfxType.SoulBoltCast, 0.85, 0.05, this.position.x);
    SoundFX.voice(this.classDef.id, 'Attack', this.position.x);
    VisualFactory.spawnBurst(this.muzzleWorldPosition, rgb(0.72, 0.36, 1), 5, 4, 0.2, 0.12);

    const cd = this.effectiveAttackCooldown(cCfg.soulBoltCooldown);
    this.lastPrimaryCooldownMax = cd;
    this.primaryCooldownTimer = cd;
    this.attackAnimDuration = 0.26;
    this.attackAnimTimer = this.attackAnimDuration;
    this.attackSwingParity *= -1;
  }

  private fireRangedVolley(
    kind: ProjectileKind,
    speed: number,
    range: number,
    damage: number,
    label: string
  ): void {
    this.breakStealth();
    const origin = this.muzzleWorldPosition;
    const hooks = { triggerHitStop: (s: number) => this.matchHooks.triggerHitStop(s) };

    if (this.activeBlessing === RelicBlessingType.SplitRelic) {
      for (const deg of [-10, 10]) {
        const rad = (deg * Math.PI) / 180;
        const cos = Math.cos(rad);
        const sin = Math.sin(rad);
        const dir = new THREE.Vector3(
          this.facing.x * cos + this.facing.z * sin,
          0,
          -this.facing.x * sin + this.facing.z * cos
        );
        CombatProjectile.spawn(this.scene, this, kind, origin, dir, speed, range, damage, label, hooks);
      }
    } else {
      CombatProjectile.spawn(
        this.scene,
        this,
        kind,
        origin,
        this.facing,
        speed,
        range,
        damage,
        label,
        hooks
      );
    }
  }

  get isSwimming(): boolean {
    return !this.isDashing && !this.airborneState && this.groundY <= 0.06 &&
      ArenaBuilder.isInMoat(this.root.position);
  }

  private updateMovement(frame: FighterInputFrame, dt: number): void {
    const moveCfg = ConfigManager.current.movement;

    if (this.dashTimer > 0) {
      this.velocity.copy(this.dashDir).multiplyScalar(moveCfg.dashSpeed);
    } else {
      let ix = frame.moveX;
      let iz = frame.moveZ;
      const mag = Math.hypot(ix, iz);
      if (mag > 1) {
        ix /= mag;
        iz /= mag;
      }

      let speed = moveCfg.baseMoveSpeed * this.tuning.moveSpeedMultiplier * this.slowFactor * this.speedBuffMult;
      if (this.activeBlessing === RelicBlessingType.HasteRune) speed *= 1.3;
      if (this.isSwimming) speed *= 0.5;
      if (this.isDrawingBow) speed *= 0.65;
      if (this.isStealthed) speed *= 1.48;

      moveTowardsVecXZ(this.velocity, ix * speed, iz * speed, moveCfg.acceleration * dt);
    }

    moveTowardsVecXZ(this.knockbackVel, 0, 0, KNOCKBACK_DECELERATION * dt);

    const prevX = this.root.position.x;
    const prevZ = this.root.position.z;
    const nextX = prevX + (this.velocity.x + this.knockbackVel.x) * dt;
    const nextZ = prevZ + (this.velocity.z + this.knockbackVel.z) * dt;
    const resolved = ArenaBuilder.resolveCircleMovement(
      prevX,
      prevZ,
      nextX,
      nextZ,
      FIGHTER_COLLISION_RADIUS * this.fighterScale,
      this.posY
    );

    if (resolved.blocked) {
      const bx = resolved.x - nextX;
      const bz = resolved.z - nextZ;
      const bLen = Math.hypot(bx, bz);
      if (bLen > 1e-4) {
        const nx = bx / bLen;
        const nz = bz / bLen;
        const vDot = this.velocity.x * nx + this.velocity.z * nz;
        if (vDot < 0) {
          this.velocity.x -= nx * vDot;
          this.velocity.z -= nz * vDot;
        }
        const kDot = this.knockbackVel.x * nx + this.knockbackVel.z * nz;
        if (kDot < 0) {
          this.knockbackVel.x -= nx * kDot;
          this.knockbackVel.z -= nz * kDot;
        }
      }
      if (Math.hypot(resolved.x - prevX, resolved.z - prevZ) < 0.0015) {
        this.velocity.set(0, 0, 0);
      }
    }

    let supportY = ArenaBuilder.sampleGroundElevation(resolved.x, resolved.z, this.posY);

    if (this.airborneState || this.posY > supportY + 0.02 || this.velY > 0) {
      this.velY -= GRAVITY * dt;
      this.posY += this.velY * dt;
      supportY = ArenaBuilder.sampleGroundElevation(
        resolved.x,
        resolved.z,
        Math.max(this.posY, supportY)
      );
      if (this.posY <= supportY) {
        if (this.velY < -7.5) {
          VisualFactory.spawnBurst(
            new THREE.Vector3(resolved.x, supportY + 0.08, resolved.z),
            rgb(0.9, 0.86, 0.78),
            5,
            3.2,
            0.2,
            0.1
          );
        }
        this.posY = supportY;
        this.velY = 0;
        this.airborneState = false;
        this.jumpFlipActive = false;
        this.jumpFlipProgress = 0;
      } else {
        this.airborneState = true;
      }
    } else {
      this.posY = supportY;
      this.velY = 0;
      this.airborneState = false;
      this.coyoteTimer = 0.1;
    }

    this.groundY = supportY;
    this.root.position.set(resolved.x, this.posY, resolved.z);
  }

  applySeparationOffset(dx: number, dz: number): void {
    if (!this.isAlive) return;
    const prevX = this.root.position.x;
    const prevZ = this.root.position.z;
    const resolved = ArenaBuilder.resolveCircleMovement(
      prevX,
      prevZ,
      prevX + dx,
      prevZ + dz,
      FIGHTER_COLLISION_RADIUS * this.fighterScale,
      this.posY
    );
    this.root.position.set(resolved.x, this.posY, resolved.z);
  }

  private updateVisualStates(dt: number, unscaledDt: number): void {
    const cfgScale = Math.max(0.45, Math.min(1.4, ConfigManager.current.arena.fighterScale));
    if (Math.abs(this.fighterScale - cfgScale) > 0.001) {
      this.applyFighterScale(cfgScale);
    }

    const airHeight = Math.max(0, this.posY - this.groundY);
    if (this.groundShadow) {
      const shScale = Math.max(0.58, 1 - airHeight * 0.22) * this.fighterScale * 1.48;
      this.groundShadow.position.set(0, this.groundY - this.posY + 0.022, 0);
      this.groundShadow.scale.set(shScale, 0.012, shScale);
      this.groundShadow.visible = this.isAlive;
    }
    if (this.rig.groundRingGroup) {
      this.rig.groundRingGroup.position.set(0, this.groundY - this.posY, 0);
      this.rig.groundRingGroup.visible = this.isAlive && (!this.isStealthed || !this.isBot);
    }

    const planarSpeed = Math.hypot(this.velocity.x, this.velocity.z);
    if (this.jumpFlipActive || (this.airborneState && this.jumpFlipProgress < 1)) {
      this.jumpFlipProgress = Math.min(1, this.jumpFlipProgress + dt / FLIP_DURATION);
      if (this.jumpFlipProgress >= 1) {
        this.jumpFlipActive = false;
      }
    } else if (this.isSwimming) {
      this.walkAnimPhase += dt * (planarSpeed > 0.45 ? 6 : 3);
    } else if (planarSpeed > 0.45 && !this.isDashing && !this.airborneState) {
      this.walkAnimPhase += dt * (9.5 + planarSpeed * 0.5);
    }

    const attackAnimProgress =
      this.attackAnimTimer > 0
        ? Math.min(1, Math.max(0.001, 1 - this.attackAnimTimer / Math.max(0.05, this.attackAnimDuration)))
        : 0;
    const abilityAnimProgress =
      this.abilityAnimTimer > 0
        ? Math.min(1, Math.max(0.001, 1 - this.abilityAnimTimer / Math.max(0.05, this.abilityAnimDuration)))
        : 0;

    updateCharacterAnimation(this.rig, {
      classId: this.classDef.id,
      dt,
      clock: this.unscaledClock,
      fighterScale: this.fighterScale,
      planarSpeed,
      walkPhase: this.walkAnimPhase,
      isSwimming: this.isSwimming,
      isDashing: this.isDashing,
      isAirborne: this.airborneState,
      jumpFlipActive: this.jumpFlipActive,
      jumpFlipProgress: this.jumpFlipProgress,
      jumpVariant: this.jumpAnimVariant,
      isDrawingBow: this.isDrawingBow,
      bowChargeNorm: this.chargeNormalized,
      attackAnimProgress,
      attackSwingParity: this.attackSwingParity,
      abilityAnimProgress,
      isStealthed: this.isStealthed,
      isEmpowered: this.isShadowStrikeEmpowered,
    });

    if (this.rig.nockedArrow) {
      this.rig.nockedArrow.visible = this.primaryCooldownTimer <= 0.1;
      const pull = this.isDrawingBow ? -0.32 * this.chargeNormalized : 0;
      this.rig.nockedArrow.position.set(0.06, 0.02, 0.05 + pull);
    }

    const showBowGuides = this.isDrawingBow && this.classDef.archetype === AttackArchetype.RangedBow;
    this.aimLine.visible = showBowGuides;
    this.chargeRing.visible = showBowGuides;
    if (showBowGuides) {
      const cNorm = this.chargeNormalized;
      const len = 2.2 + (7.0 - 2.2) * cNorm;
      const floorOffsetY = this.groundY - this.posY;
      this.aimLine.scale.set(0.11 * this.fighterScale, 0.04, len);
      this.aimLine.position.set(
        0,
        floorOffsetY + 0.12 * this.fighterScale,
        len * 0.5 + 0.55 * this.fighterScale
      );

      const r = (1.25 + (2.05 - 1.25) * cNorm) * this.fighterScale;
      this.chargeRing.position.set(0, floorOffsetY + 0.07, 0);
      this.chargeRing.scale.set(r, 0.03, r);
    }

    this.aegisRig.root.visible = this.hasAegisWard;
    if (this.hasAegisWard) this.aegisRig.update(unscaledDt, this.unscaledClock);

    this.shadowMistRig.root.visible = this.isStealthed;
    if (this.isStealthed) this.shadowMistRig.update(unscaledDt, this.unscaledClock);

    this.empoweredAura.visible = this.isShadowStrikeEmpowered;
    if (this.isShadowStrikeEmpowered) {
      const pulse = 1 + Math.sin(this.unscaledClock * 9) * 0.14;
      this.empoweredAura.scale.set(
        1.95 * this.fighterScale * pulse,
        0.04,
        1.95 * this.fighterScale * pulse
      );
      this.empoweredAura.position.set(0, this.groundY - this.posY + 0.09, 0);
    }
  }

  grantRoundBlessing(blessing: RelicBlessingType): void {
    this.activeBlessing = blessing;
    const names: Record<RelicBlessingType, string> = {
      [RelicBlessingType.None]: '',
      [RelicBlessingType.SplitRelic]: 'MULTISHOT RUNE!',
      [RelicBlessingType.PhantomBlade]: 'SPECTRAL STRIKE!',
      [RelicBlessingType.GiantRelic]: 'TITAN FORCE!',
      [RelicBlessingType.HasteRune]: 'HASTE RUNE!',
    };
    FloatingTextOverlay.spawn(this.position, names[blessing], rgb(1, 1, 0), 1.25);
  }

  recordDeflect(): void {
    this.matchHooks.recordDeflect(this.slotIndex);
  }

  tryDeflectProjectile(incoming: CombatProjectile): boolean {
    if (this.hasAegisWard) {
      const backDir = incoming.owner
        ? new THREE.Vector3(
            incoming.owner.position.x - this.position.x,
            0,
            incoming.owner.position.z - this.position.z
          ).normalize()
        : incoming.velocityVec.clone().multiplyScalar(-1).normalize();

      incoming.deflect(this, backDir, this.tuning.abilityPower);
      this.consumeWardOrShield();
      FloatingTextOverlay.spawn(this.position, 'AEGIS REFLECT!', rgb(1, 0.85, 0.25));
      return true;
    }
    return false;
  }

  applyKnockback(impulse: THREE.Vector3): void {
    this.knockbackVel.x += impulse.x;
    this.knockbackVel.z += impulse.z;
  }

  receiveLethalHit(
    attacker: ArenaFighterRef | null,
    hitDir: THREE.Vector3,
    sourceLabel: string
  ): void {
    this.receiveHit(
      attacker as FighterController | null,
      hitDir,
      this.maxHealth,
      sourceLabel,
      true
    );
  }

  receiveHit(
    attacker: AllyComparable | null,
    hitDir: THREE.Vector3,
    damage: number,
    sourceLabel: string,
    isLethalOneShot = false
  ): void {
    if (!this.isAlive || this.isInvulnerable) return;
    const attackerFighter = attacker instanceof FighterController ? attacker : null;
    if (attackerFighter && attackerFighter.isProtectedAlly(this)) return;

    if (this.hasAegisWard) {
      this.consumeWardOrShield();
      VisualFactory.spawnRingPulse(
        this.position,
        rgb(1, 0.85, 0.2, 0.85),
        0.5,
        this.tuning.abilityRadius,
        0.3
      );
      FloatingTextOverlay.spawn(this.position, 'AEGIS BLOCK!', rgb(1, 0.85, 0.25));
      SoundFX.play(SfxType.Clash, 0.9, 0.05, this.position.x);
      CameraRig.addShake(0.55, 0.12);
      return;
    }

    const appliedDmg = isLethalOneShot ? this.currentHealth : Math.max(1, damage);
    this.currentHealth = Math.max(0, this.currentHealth - appliedDmg);

    if (this.currentHealth > 0) {
      this.invulnTimer = Math.max(this.invulnTimer, ConfigManager.current.combat.hitInvulnDuration);
      const dir = hitDir.clone();
      dir.y = 0;
      if (dir.lengthSq() > 0.001) dir.normalize();
      this.applyKnockback(
        dir.multiplyScalar(ConfigManager.current.movement.knockbackForce * 0.75)
      );
      this.triggerHitFlash();

      const dmgText = appliedDmg >= 2 ? `CRIT -${appliedDmg}!` : `-${appliedDmg}`;
      const dmgCol = appliedDmg >= 2 ? rgb(1, 0.88, 0.25) : rgb(1, 0.42, 0.35);
      FloatingTextOverlay.spawn(this.position, dmgText, dmgCol, 0.85);
      VisualFactory.spawnBurst(
        new THREE.Vector3(this.position.x, 0.85 * this.fighterScale, this.position.z),
        this.classDef.accentColor,
        10,
        7,
        0.28,
        0.16
      );
      SoundFX.play(SfxType.HitDamage, 0.88, 0.05, this.position.x);
      SoundFX.voice(this.classDef.id, 'Hurt', this.position.x);
      CameraRig.addShake(0.45, 0.1);
      this.matchHooks.triggerHitStop(0.55);
      this.matchHooks.onFighterHit?.(this, attackerFighter, appliedDmg);
      return;
    }

    // Lethal hit
    this.isAlive = false;
    this.isDrawingBow = false;
    this.aimLine.visible = false;
    this.chargeRing.visible = false;
    this.aegisRig.root.visible = false;
    this.shadowMistRig.root.visible = false;
    this.empoweredAura.visible = false;
    this.groundShadow.visible = false;
    if (this.rig.groundRingGroup) this.rig.groundRingGroup.visible = false;
    if (this.mouseReticle) this.mouseReticle.root.visible = false;

    // Make stealthed fighters fully visible for their dramatic death!
    if (this.isStealthed) {
      this.stealthTimer = 0;
      this.setStealthVisual(false);
    }

    const showOneShotCallout =
      isLethalOneShot && Boolean(attackerFighter && attackerFighter.classDef.isMelee);
    if (showOneShotCallout) {
      FloatingTextOverlay.spawn(this.position, '1-SHOT KO!', rgb(1, 0.85, 0.25), 1.15);
    }

    const koDir = hitDir.clone();
    koDir.y = 0;
    if (koDir.lengthSq() > 0.001) koDir.normalize();
    else koDir.set(-this.facing.x, 0, -this.facing.z).normalize();

    this.deathOrigin.copy(this.root.position);
    this.deathHitDir.copy(koDir);
    this.deathAnimActive = true;
    this.deathAnimElapsed = 0;

    // Tint the fighter briefly on lethal impact
    for (const mat of this.rig.instanceMaterials) {
      mat.color.setRGB(1, 0.96, 0.9);
      mat.emissive.setRGB(
        this.classDef.accentColor.r,
        this.classDef.accentColor.g,
        this.classDef.accentColor.b
      );
      mat.emissiveIntensity = 0.45;
    }

    // Play grounded class death grunt layered naturally with class death spectacle & impact punch
    const deathYellText = SoundFX.playClassDeathYell(this.classDef.id, 0.68, 0.04, this.position.x);
    if (deathYellText) {
      FloatingTextOverlay.spawn(
        this.position,
        deathYellText,
        this.classDef.accentColor,
        1.25,
        { className: 'death-yell', yOffset: showOneShotCallout ? 2.65 : 2.1 }
      );
    }
    SoundFX.play(this.getClassDeathSfx(), 0.36, 0.04, this.position.x);
    SoundFX.play(SfxType.Kill, 0.42, 0.04, this.position.x);
    CameraRig.addShake(0.32, 0.09);
    this.matchHooks.triggerHitStop(0.5);

    this.matchHooks.onFighterEliminated(this, attackerFighter, sourceLabel);
  }

  private getClassDeathSfx(): SfxType {
    switch (this.classDef.id) {
      case ClassId.Warlord:
      case ClassId.Templar:
        return SfxType.DeathTemplar;
      case ClassId.Oracle:
      case ClassId.Ranger:
        return SfxType.DeathRanger;
      case ClassId.Necromancer:
        return SfxType.DeathNecromancer;
      case ClassId.Pyromancer:
        return SfxType.DeathPyromancer;
      default:
        return SfxType.DeathShadowblade;
    }
  }

  private updateDeathSequence(dt: number, unscaledDt: number): void {
    const DURATION = 0.22;
    const step = Math.max(dt, unscaledDt * 0.45);
    this.deathAnimElapsed += step;
    const t = Math.min(1, this.deathAnimElapsed / DURATION);
    const easeOut = 1 - Math.pow(1 - t, 2);

    // Keep the knockout close to the hit so nearby combat stays readable.
    const distance = 0.38 * this.fighterScale * easeOut;
    this.root.position.set(
      this.deathOrigin.x + this.deathHitDir.x * distance,
      this.deathOrigin.y + Math.sin(t * Math.PI) * 0.14 * this.fighterScale,
      this.deathOrigin.z + this.deathHitDir.z * distance
    );
    setUnityEuler(this.rig.root, -24 * easeOut, 0, 6 * easeOut);

    if (this.deathAnimElapsed >= DURATION) {
      this.deathAnimActive = false;
      this.rig.root.visible = false;
      spawnClassDeathSpectacle(
        this.scene,
        this.classDef,
        new THREE.Vector3(this.root.position.x, this.deathOrigin.y, this.root.position.z),
        this.deathHitDir,
        this.fighterScale
      );
    }
  }

  private triggerHitFlash(): void {
    this.hitFlashTimer = 0.14;
    for (const mat of this.rig.instanceMaterials) {
      // Vertex pigments multiply the base color, so flash with additive light.
      mat.emissive.setRGB(0.85, 0.85, 0.85);
    }
  }

  private restoreMaterialColors(): void {
    for (let i = 0; i < this.rig.instanceMaterials.length; i++) {
      const mat = this.rig.instanceMaterials[i];
      const orig = this.rig.originalColors[i];
      mat.emissive.setRGB(0, 0, 0);
      mat.color.copy(orig);
      mat.transparent = this.isStealthed;
      mat.opacity = this.isStealthed ? 0.28 : 1;
    }
  }

  private consumeWardOrShield(): void {
    if (this.aegisTimer > 0) this.aegisTimer = 0;
    else if (this.shieldCharges > 0) this.shieldCharges--;
  }

  launchFromRune(): void {
    this.velY = JUMP_VELOCITY * 1.18;
    this.airborneState = true;
    this.coyoteTimer = 0;
    this.jumpFlipActive = true;
    this.jumpFlipProgress = 0;
    this.applyKnockback(this.facing.clone().multiplyScalar(17));
  }

  reduceAbilityCooldown(fraction: number): boolean {
    if (this.abilityCooldownTimer <= 0) return false;
    this.abilityCooldownTimer *= 1 - fraction;
    return true;
  }

  restoreHeart(): boolean {
    if (this.currentHealth >= this.maxHealth) return false;
    this.currentHealth++;
    return true;
  }

  grantAegisWard(duration: number): void {
    this.aegisTimer = Math.max(this.aegisTimer, duration);
  }

  applySpeedBuff(multiplier: number, duration: number): void {
    this.speedBuffMult = Math.max(this.speedBuffMult, multiplier);
    this.speedBuffTimer = Math.max(this.speedBuffTimer, duration);
  }

  activateStealth(duration: number): void {
    this.stealthTimer = duration;
    this.setStealthVisual(true);
  }

  breakStealth(): void {
    if (this.stealthTimer > 0) {
      this.stealthTimer = 0;
      this.setStealthVisual(false);
    }
  }

  private setStealthVisual(stealthed: boolean): void {
    for (const mesh of this.rig.bodyMeshes) {
      mesh.visible = !stealthed || !this.isBot;
    }
    if (this.rig.groundRingGroup) {
      this.rig.groundRingGroup.visible = this.isAlive && (!stealthed || !this.isBot);
    }
    for (const outline of this.rig.outlineMeshes) {
      outline.visible = !stealthed;
    }
    for (let i = 0; i < this.rig.instanceMaterials.length; i++) {
      const mat = this.rig.instanceMaterials[i];
      mat.color.copy(this.rig.originalColors[i]);
      mat.transparent = stealthed;
      mat.opacity = stealthed ? 0.28 : 1;
      mat.needsUpdate = true;
    }
  }

  applySlow(factor: number, duration: number): void {
    const wasSlowed = this.slowTimer > 0;
    this.slowFactor = Math.max(0.15, Math.min(1, factor));
    this.slowTimer = Math.max(this.slowTimer, duration);

    if (!wasSlowed && this.snarePopupCooldown <= 0) {
      this.snarePopupCooldown = 1.4;
      FloatingTextOverlay.spawn(this.position, 'SNARED!', rgb(0.42, 0.95, 0.45), 0.75);
      VisualFactory.spawnRingPulse(
        this.position,
        rgb(0.32, 0.92, 0.38, 0.7),
        0.25 * this.fighterScale,
        1.15 * this.fighterScale,
        0.28
      );
    }
  }

  teleportTo(x: number, z: number): void {
    const destY = ArenaBuilder.sampleGroundElevation(x, z, 10);
    this.posY = destY;
    this.groundY = destY;
    this.velY = 0;
    this.airborneState = false;
    this.jumpFlipActive = false;
    this.jumpFlipProgress = 0;
    this.root.position.set(x, destY, z);
    this.invulnTimer = Math.max(this.invulnTimer, 0.35);
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    if (this.mouseReticle) {
      this.mouseReticle.root.parent?.remove(this.mouseReticle.root);
    }
    for (const m of this.rig.instanceMaterials) m.dispose();
    for (const m of this.rig.ringMaterials) m.dispose();
    this.rig.outlineMaterial?.dispose();
    for (const m of this.ownedTransparentMats) m.dispose();
  }
}

export function resolveFighterSeparation(fighters: readonly FighterController[]): void {
  const count = fighters.length;
  for (let i = 0; i < count; i++) {
    const a = fighters[i];
    if (!a.isAlive) continue;
    for (let j = i + 1; j < count; j++) {
      const b = fighters[j];
      if (!b.isAlive) continue;

      const minDist = (a.fighterScale + b.fighterScale) * FIGHTER_COLLISION_RADIUS;
      const dx = b.position.x - a.position.x;
      const dz = b.position.z - a.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist < minDist) {
        const push = (minDist - dist) * 0.5;
        const nx = dist > 0.001 ? dx / dist : 1;
        const nz = dist > 0.001 ? dz / dist : 0;
        a.applySeparationOffset(-nx * push, -nz * push);
        b.applySeparationOffset(nx * push, nz * push);
      }
    }
  }
}

export function clampSmoothMoveTowards(cur: number, target: number, maxDelta: number): number {
  return moveTowardsScalar(cur, target, maxDelta);
}
