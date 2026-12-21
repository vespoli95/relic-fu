import * as THREE from 'three';
import { ClassId } from '../config/types';
import { setUnityEuler } from '../core/visualFactory';
import { CharacterVisualRig } from './classVisualBuilder';

export const JUMP_ANIM_VARIANT_COUNT = 3;

export interface ClassAnimState {
  classId: ClassId;
  dt: number;
  clock: number;
  fighterScale: number;
  planarSpeed: number;
  walkPhase: number;
  isSwimming?: boolean;
  isDashing: boolean;
  isAirborne: boolean;
  jumpFlipActive: boolean;
  jumpFlipProgress: number; // 0..1
  jumpVariant?: number; // 0..2
  isDrawingBow: boolean;
  bowChargeNorm: number; // 0..1
  attackAnimProgress: number; // 0 = none, 0..1 from start to end of attack
  attackSwingParity: number; // +1 or -1 for alternating strikes
  abilityAnimProgress: number; // 0 = none, 0..1 from start to end of ability cast
  isStealthed: boolean;
  isEmpowered: boolean;
}

const UP = new THREE.Vector3(0, 1, 0);
const tmpObj = new THREE.Object3D();
const tmpQuat = new THREE.Quaternion();
const tmpVec = new THREE.Vector3();

function eulerToQuat(degX: number, degY: number, degZ: number): THREE.Quaternion {
  setUnityEuler(tmpObj, degX, degY, degZ);
  return tmpObj.quaternion.clone();
}

function applyArmOffset(
  arm: THREE.Object3D,
  restQuat: THREE.Quaternion,
  degX: number,
  degY: number,
  degZ: number,
  blend = 1
): void {
  setUnityEuler(tmpObj, degX, degY, degZ);
  tmpQuat.copy(restQuat).multiply(tmpObj.quaternion);
  if (blend >= 0.999) {
    arm.quaternion.copy(tmpQuat);
  } else {
    arm.quaternion.slerp(tmpQuat, blend);
  }
}

/**
 * Drives unique, expressive procedural animations for the medieval classes
 * across Idle (also used in Lobby portraits), Walk/Run, Dash, Jump/Flip, Attack, and Ability Cast.
 */
export function updateCharacterAnimation(rig: CharacterVisualRig, s: ClassAnimState): void {
  const { dt, clock, fighterScale, planarSpeed, walkPhase } = s;
  // Heavy weapons, casting implements and paired blades share locomotion.
  const classId = s.classId === ClassId.Warlord ? ClassId.Templar
    : s.classId === ClassId.Oracle ? ClassId.Pyromancer
    : s.classId === ClassId.Kitsune ? ClassId.Shadowblade : s.classId;
  const speedNorm = Math.min(1, planarSpeed / 7.5);
  const lerpFast = Math.min(1, dt * 16);
  const lerpMed = Math.min(1, dt * 11);

  // Target transforms accumulated per class
  let rootX = 0;
  let rootY = 0;
  let rootZ = 0;
  let rootPitch = 0;
  let rootYaw = 0;
  let rootRoll = 0;

  let bodyYOff = 0;
  let bodyPitch = 0;
  let bodyYaw = 0;
  let bodyRoll = 0;

  let headPitch = 0;
  let headYaw = 0;
  let headRoll = 0;

  let leftFootX = -0.21;
  let leftFootY = 0.16;
  let leftFootZ = 0.04;
  let rightFootX = 0.21;
  let rightFootY = 0.16;
  let rightFootZ = 0.04;

  let rArmX = 0;
  let rArmY = 0;
  let rArmZ = 0;
  let lArmX = 0;
  let lArmY = 0;
  let lArmZ = 0;
  let rArmPosOffX = 0;
  let rArmPosOffY = 0;
  let rArmPosOffZ = 0;
  let lArmPosOffX = 0;
  let lArmPosOffY = 0;
  let lArmPosOffZ = 0;

  // =========================================================================
  // 1. UNIQUE LOCOMOTION & IDLE STANCES
  // =========================================================================
  const isMoving = planarSpeed > 0.45 && !s.isDashing && !s.isAirborne;

  if (s.jumpFlipActive || (s.isAirborne && s.jumpFlipProgress > 0 && s.jumpFlipProgress < 1)) {
    const p = Math.min(1, Math.max(0, s.jumpFlipProgress));
    const eased = p < 0.5 ? 2 * p * p : 1 - Math.pow(-2 * p + 2, 2) / 2;
    const pivotY = 0.85 * fighterScale;
    const variant =
      (((s.jumpVariant ?? 0) % JUMP_ANIM_VARIANT_COUNT) + JUMP_ANIM_VARIANT_COUNT) %
      JUMP_ANIM_VARIANT_COUNT;
    const arc = Math.sin(p * Math.PI);

    switch (classId) {
      case ClassId.Templar: {
        if (variant === 1) {
          // Armored Barrel Roll: full 360-degree sideways barrel roll with shield tucked!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.65 * (1 - Math.cos(theta));
          rootX = pivotY * 0.65 * Math.sin(theta);
          rootRoll = eased * 360;
          lArmY = 55 * arc;
          lArmX = -20 * arc;
          rArmX = 30 * arc;
          leftFootY = 0.24;
          rightFootY = 0.24;
          leftFootZ = 0.1;
          rightFootZ = 0.1;
        } else if (variant === 2) {
          // Whirlwind Greatsword Spin-Leap: 360-degree horizontal spin with weapon flung wide!
          rootY = arc * 0.28 * fighterScale;
          rootYaw = eased * 360;
          rootPitch = 14 * arc;
          rArmZ = -78 * arc;
          rArmX = -25 * arc;
          lArmZ = 58 * arc;
          leftFootY = 0.28;
          rightFootY = 0.14;
          leftFootZ = 0.18;
          rightFootZ = -0.18;
        } else {
          // Heavy heroic overhead slam vault — leans back then surges forward with sword high!
          rootY = arc * 0.22 * fighterScale;
          rootPitch = -22 * Math.sin(p * Math.PI * 2);
          rArmX = -115 * arc;
          rArmY = 18 * arc;
          lArmX = -25 * arc;
          lArmY = -30 * arc;
          leftFootY = 0.24;
          rightFootY = 0.12;
          leftFootZ = 0.14;
          rightFootZ = -0.14;
        }
        break;
      }
      case ClassId.Ranger: {
        if (variant === 1) {
          // Aerial Cartwheel: full 360-degree sideways cartwheel with arms wide & scissored legs!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.82 * (1 - Math.cos(theta));
          rootX = pivotY * 0.82 * Math.sin(theta);
          rootRoll = eased * 360;
          lArmZ = 95 * arc;
          rArmZ = -95 * arc;
          leftFootX = -0.32;
          rightFootX = 0.32;
          leftFootY = 0.28;
          rightFootY = 0.14;
        } else if (variant === 2) {
          // 360-degree Trick-Shot Back-Tuck: reverse spin while drawing bow midair!
          rootY = arc * 0.26 * fighterScale;
          rootYaw = -eased * 360;
          rootPitch = -22 * arc;
          lArmX = -48 * arc;
          rArmPosOffZ = -0.22 * arc;
          rArmX = -28 * arc;
          leftFootY = 0.34;
          rightFootY = 0.1;
          leftFootZ = 0.16;
          rightFootZ = -0.16;
        } else {
          // Crisp acrobatic side-tucked aerial somersault
          const theta = eased * Math.PI * 2;
          rootY = pivotY * (1 - Math.cos(theta));
          rootZ = -pivotY * Math.sin(theta);
          rootPitch = eased * 360;
          rootRoll = Math.sin(p * Math.PI) * 28;
          leftFootY = 0.28;
          rightFootY = 0.24;
          leftFootZ = -0.1;
          rightFootZ = -0.02;
        }
        break;
      }
      case ClassId.Necromancer: {
        if (variant === 1) {
          // Possessed Backflip: eerie 360-degree backflip with arms and robes trailing!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.85 * (1 - Math.cos(theta));
          rootZ = pivotY * 0.85 * Math.sin(theta);
          rootPitch = -eased * 360;
          lArmX = 35 * arc;
          rArmX = 40 * arc;
          leftFootZ = 0.14;
          rightFootZ = 0.1;
          leftFootY = 0.24;
          rightFootY = 0.2;
        } else if (variant === 2) {
          // Reaper Corkscrew: diagonal 360-degree yaw + roll spectral corkscrew!
          const theta = eased * Math.PI * 2;
          rootY = 0.2 * fighterScale + pivotY * 0.45 * (1 - Math.cos(theta));
          rootYaw = eased * 360;
          rootRoll = eased * 360;
          lArmX = -85 * arc;
          rArmX = -85 * arc;
          lArmZ = 30 * arc;
          rArmZ = -30 * arc;
          leftFootY = 0.18;
          rightFootY = 0.18;
        } else {
          // Eerie 360-degree hovering spectral wraith twirl with arms flung wide!
          rootY = (0.28 + arc * 0.25) * fighterScale;
          rootYaw = eased * 360;
          rootPitch = 14 * arc;
          lArmZ = 52 * arc;
          rArmZ = -48 * arc;
          lArmX = -20 * arc;
          rArmX = -20 * arc;
          leftFootY = 0.08;
          rightFootY = 0.14;
          leftFootZ = -0.12;
          rightFootZ = -0.06;
        }
        break;
      }
      case ClassId.Pyromancer: {
        if (variant === 1) {
          // Starfish Firework Backflip: joyous 360-degree backflip with limbs splayed wide!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.82 * (1 - Math.cos(theta));
          rootZ = pivotY * 0.82 * Math.sin(theta);
          rootPitch = -eased * 360;
          lArmZ = 82 * arc;
          rArmZ = -82 * arc;
          lArmX = -35 * arc;
          rArmX = -35 * arc;
          leftFootX = -0.34;
          rightFootX = 0.34;
          leftFootY = 0.26;
          rightFootY = 0.26;
        } else if (variant === 2) {
          // Dizzy Witch Double-Spin: blazing 720-degree double twirl!
          rootY = arc * 0.28 * fighterScale;
          rootYaw = eased * 720;
          rootPitch = Math.sin(p * Math.PI * 3) * 20;
          rootRoll = Math.sin(p * Math.PI * 2) * 16;
          lArmX = -110 * arc;
          rArmX = -65 * arc;
          rArmZ = -42 * arc;
          leftFootY = 0.28;
          rightFootY = 0.28;
          leftFootZ = -0.1;
          rightFootZ = -0.1;
        } else {
          // Playful whirling witch spiral with blazing hand raised!
          rootY = arc * 0.24 * fighterScale;
          rootYaw = eased * 360;
          rootRoll = Math.sin(p * Math.PI * 2) * 18;
          lArmX = -95 * arc;
          rArmX = -50 * arc;
          leftFootY = 0.26;
          rightFootY = 0.18;
        }
        break;
      }
      case ClassId.Shadowblade: {
        if (variant === 1) {
          // Butterfly Twister Corkscrew: 360-degree yaw + 360-degree roll with daggers swept back!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.55 * (1 - Math.cos(theta));
          rootYaw = eased * 360;
          rootRoll = eased * 360;
          lArmZ = 75 * arc;
          rArmZ = -75 * arc;
          lArmX = 35 * arc;
          rArmX = 35 * arc;
          leftFootY = 0.3;
          rightFootY = 0.14;
          leftFootZ = 0.22;
          rightFootZ = -0.22;
        } else if (variant === 2) {
          // Acrobatic Ninja Backflip: crisp 360-degree backflip with crossed daggers!
          const theta = eased * Math.PI * 2;
          rootY = pivotY * 0.85 * (1 - Math.cos(theta));
          rootZ = pivotY * 0.85 * Math.sin(theta);
          rootPitch = -eased * 360;
          lArmY = -55 * arc;
          rArmY = 55 * arc;
          lArmX = -40 * arc;
          rArmX = -40 * arc;
          leftFootY = 0.3;
          rightFootY = 0.3;
          leftFootZ = 0.14;
          rightFootZ = 0.14;
        } else {
          // Blazing hyper-fast 720-degree double ninja somersault!
          const theta = eased * Math.PI * 4;
          rootY = pivotY * 0.72 * (1 - Math.cos(theta * 0.5));
          rootPitch = eased * 720;
          lArmX = 55;
          rArmX = 55;
          leftFootY = 0.3;
          rightFootY = 0.3;
          leftFootZ = -0.14;
          rightFootZ = -0.14;
        }
        break;
      }
    }
  } else if (s.isDashing) {
    // UNIQUE DASH POSES
    switch (classId) {
      case ClassId.Templar:
        // Heavy shield-ram charge!
        bodyPitch = 20;
        bodyYaw = -22;
        lArmX = -18;
        lArmY = 48;
        lArmPosOffX = 0.14;
        lArmPosOffZ = 0.14;
        rArmX = 28;
        rArmY = -28;
        leftFootZ = -0.18;
        rightFootZ = 0.18;
        break;
      case ClassId.Ranger:
        // Sleek horizontal woodland evade vault
        bodyPitch = 24;
        bodyRoll = -16;
        lArmY = -22;
        rArmX = 22;
        leftFootY = 0.24;
        rightFootY = 0.18;
        leftFootZ = -0.22;
        rightFootZ = -0.06;
        break;
      case ClassId.Necromancer:
        // Banshee phase-glide streak
        rootY = 0.3 * fighterScale;
        bodyPitch = 30;
        lArmX = 40;
        lArmZ = 34;
        rArmX = 36;
        rArmZ = -30;
        leftFootZ = -0.24;
        rightFootZ = -0.18;
        break;
      case ClassId.Pyromancer:
        // Blazing comet surge — staff swept back, flame hand thrust forward!
        rootY = 0.14 * fighterScale;
        bodyPitch = 24;
        lArmX = -58;
        rArmX = 48;
        leftFootZ = -0.2;
        rightFootZ = -0.1;
        break;
      case ClassId.Shadowblade:
        // Razor-low shadow blur sprint
        bodyYOff = -0.12;
        bodyPitch = 36;
        lArmX = 68;
        lArmZ = 22;
        rArmX = 68;
        rArmZ = -22;
        leftFootZ = -0.25;
        rightFootZ = 0.14;
        break;
    }
  } else if (s.isSwimming) {
    const stroke = Math.sin(walkPhase);
    const reach = Math.cos(walkPhase) * (isMoving ? 48 : 16);
    rootY = (-0.52 + 0.055 * Math.cos(2 * walkPhase)) * fighterScale;
    bodyPitch = isMoving ? 24 : 5;
    headPitch = -bodyPitch * 0.8;
    bodyRoll = stroke * (isMoving ? 9 : 4);
    lArmX = -42 + reach;
    rArmX = -42 - reach;
    lArmZ = -42 - 20 * stroke;
    rArmZ = 42 - 20 * stroke;
  } else if (isMoving) {
    // UNIQUE WALK / RUN CYCLES
    switch (classId) {
      case ClassId.Templar: {
        // Heavy armored paladin march — deliberate stomps, firm shoulder sway, shield braced forward
        const ph = walkPhase * 0.82;
        const stomp = Math.abs(Math.sin(ph));
        rootY = stomp * 0.08 * fighterScale;
        bodyPitch = 7;
        bodyRoll = Math.sin(ph) * 6.5;
        bodyYaw = Math.sin(ph) * 5;
        const stride = Math.sin(ph) * 0.17;
        leftFootY = 0.16 + Math.max(0, stride * 0.42);
        rightFootY = 0.16 + Math.max(0, -stride * 0.42);
        leftFootZ = 0.04 + stride;
        rightFootZ = 0.04 - stride;
        lArmX = -10 + Math.sin(ph) * 8;
        lArmY = 14;
        rArmX = Math.sin(ph) * -14;
        headRoll = -Math.sin(ph) * 3;
        break;
      }
      case ClassId.Ranger: {
        // Springy agile scout stride — crisp bounce, bow held steady forward!
        const ph = walkPhase * 1.12;
        rootY = Math.abs(Math.sin(ph)) * 0.13 * fighterScale;
        bodyPitch = s.isDrawingBow ? -3 : 10;
        bodyRoll = Math.sin(ph) * 4.2;
        bodyYaw = s.isDrawingBow ? -26 : Math.sin(ph) * 6;
        const stride = Math.sin(ph) * 0.22;
        leftFootY = 0.16 + Math.max(0, stride * 0.55);
        rightFootY = 0.16 + Math.max(0, -stride * 0.55);
        leftFootZ = 0.04 + stride;
        rightFootZ = 0.04 - stride;
        lArmX = -Math.abs(Math.sin(ph)) * 5;
        rArmX = Math.sin(ph) * 12;
        headYaw = s.isDrawingBow ? 24 : -Math.sin(ph) * 4;
        break;
      }
      case ClassId.Necromancer: {
        // Spectral hover-glide — floats smoothly off the stone, boots trail eerily behind!
        const hover = Math.sin(clock * 4.2) * 0.08;
        rootY = (0.24 + hover) * fighterScale;
        bodyPitch = 16 + Math.sin(clock * 3.1) * 3;
        bodyRoll = Math.sin(clock * 2.4) * 5.5;
        // Feet dangle trailing behind instead of stomping
        leftFootY = 0.12 + Math.sin(clock * 3.8) * 0.03;
        rightFootY = 0.12 + Math.cos(clock * 3.8) * 0.03;
        leftFootZ = -0.14 + Math.sin(clock * 3.2) * 0.04;
        rightFootZ = -0.12 - Math.sin(clock * 3.2) * 0.04;
        lArmX = 16 + Math.sin(clock * 3.4) * 10;
        lArmZ = 14;
        rArmX = 10 - Math.sin(clock * 3.4) * 8;
        headPitch = -10;
        headRoll = Math.sin(clock * 2.1) * 7;
        break;
      }
      case ClassId.Pyromancer: {
        // Energetic bouncy witch trot — jauntily swinging staff & bobbing hand-flame!
        const ph = walkPhase * 1.06;
        rootY = Math.abs(Math.sin(ph)) * 0.14 * fighterScale;
        bodyPitch = 9;
        bodyRoll = Math.sin(ph) * 7.5;
        bodyYaw = Math.sin(ph) * 8;
        const stride = Math.sin(ph) * 0.19;
        leftFootY = 0.16 + Math.max(0, stride * 0.45);
        rightFootY = 0.16 + Math.max(0, -stride * 0.45);
        leftFootZ = 0.04 + stride;
        rightFootZ = 0.04 - stride;
        lArmX = -22 + Math.sin(ph) * 16;
        rArmX = -Math.sin(ph) * 18;
        headRoll = Math.sin(ph) * 6;
        break;
      }
      case ClassId.Shadowblade: {
        // Deep low assassin sprint — crouched forward, twin daggers swept sharply back!
        const ph = walkPhase * 1.32;
        rootY = Math.abs(Math.sin(ph)) * 0.09 * fighterScale;
        bodyYOff = -0.09;
        bodyPitch = 25;
        bodyRoll = Math.sin(ph) * 5;
        const stride = Math.sin(ph) * 0.25;
        leftFootY = 0.16 + Math.max(0, stride * 0.6);
        rightFootY = 0.16 + Math.max(0, -stride * 0.6);
        leftFootZ = 0.04 + stride;
        rightFootZ = 0.04 - stride;
        // Classic aerodynamic ninja arm-sweep back
        lArmX = 52 + Math.sin(ph) * 10;
        lArmZ = 16;
        rArmX = 52 - Math.sin(ph) * 10;
        rArmZ = -16;
        headPitch = -18; // keeps eyes locked straight ahead!
        break;
      }
    }
  } else {
    // UNIQUE IDLE STANCES (also showcased live in the Lobby 3D Spotlight!)
    switch (classId) {
      case ClassId.Templar: {
        // Stoic heavy paladin breathing + regal sword/shield readiness
        const breath = Math.sin(clock * 2.1);
        bodyYOff = breath * 0.024;
        bodyPitch = breath * 1.5;
        lArmX = -6 + breath * 4;
        rArmX = -4 - breath * 3.5;
        headYaw = Math.sin(clock * 0.9) * 6;
        break;
      }
      case ClassId.Ranger: {
        // Alert athletic bounce + scanning the treeline
        const bounce = Math.sin(clock * 3.6);
        bodyYOff = bounce * 0.032;
        bodyYaw = s.isDrawingBow ? -28 : -8 + Math.sin(clock * 1.3) * 6;
        headYaw = s.isDrawingBow ? 26 : Math.sin(clock * 1.7) * 15;
        headPitch = Math.sin(clock * 2.6) * 3;
        lArmX = bounce * 3;
        rArmX = -bounce * 3;
        break;
      }
      case ClassId.Necromancer: {
        // Sinister hovering levitation + eerie tilted skull gaze
        const floatY = Math.sin(clock * 2.5) * 0.09;
        rootY = (0.18 + floatY) * fighterScale;
        bodyRoll = Math.sin(clock * 1.4) * 4;
        bodyPitch = 4 + Math.cos(clock * 2.0) * 3;
        leftFootY = 0.12 + Math.sin(clock * 2.5 - 0.6) * 0.03;
        rightFootY = 0.12 + Math.sin(clock * 2.5 + 0.6) * 0.03;
        leftFootZ = -0.04;
        rightFootZ = -0.02;
        headRoll = Math.sin(clock * 1.2) * 11;
        headYaw = Math.sin(clock * 0.85) * 9;
        lArmX = Math.sin(clock * 2.2) * 8;
        rArmX = -Math.sin(clock * 2.2) * 6;
        break;
      }
      case ClassId.Pyromancer: {
        // Crackling ember excitement — tossing flame in left hand, bouncy posture
        const pulse = Math.sin(clock * 4.0);
        bodyYOff = pulse * 0.034;
        bodyRoll = Math.sin(clock * 2.0) * 3.5;
        lArmX = -18 + Math.sin(clock * 4.4) * 14;
        rArmX = Math.cos(clock * 2.2) * 7;
        headPitch = Math.sin(clock * 3.2) * 4.5;
        headRoll = Math.sin(clock * 1.9) * 5;
        break;
      }
      case ClassId.Shadowblade: {
        // Coiled crouched assassin stance — twitchy twin daggers ready to strike!
        const coil = Math.sin(clock * 3.2);
        bodyYOff = -0.065 + coil * 0.025;
        bodyPitch = 14 + coil * 2;
        bodyYaw = Math.sin(clock * 1.6) * 8;
        lArmX = 12 + Math.sin(clock * 4.8) * 10;
        rArmX = 12 - Math.sin(clock * 4.8) * 10;
        headPitch = -11;
        headYaw = -bodyYaw * 0.8;
        leftFootZ = 0.12;
        rightFootZ = -0.08;
        break;
      }
    }
  }

  // =========================================================================
  // 2. UNIQUE ATTACK & BOW DRAW ANIMATIONS
  // =========================================================================
  if (s.attackAnimProgress > 0) {
    const p = s.attackAnimProgress; // 0 -> 1 over attack duration
    const dir = s.attackSwingParity >= 0 ? 1 : -1;

    switch (classId) {
      case ClassId.Templar: {
        // Two-phase mighty greatsword cleave: brief heavy wind-up (0..0.28) -> explosive 150-deg sweep (0.28..1)
        let swingArc: number;
        let torsoTwist: number;
        if (p < 0.28) {
          const w = p / 0.28;
          swingArc = -w * 0.45;
          torsoTwist = 30 * w;
        } else {
          const f = (p - 0.28) / 0.72;
          const easeOut = 1 - Math.pow(1 - f, 3);
          swingArc = -0.45 + easeOut * 1.55;
          torsoTwist = 30 - easeOut * 78;
        }
        const decay = p > 0.75 ? 1 - (p - 0.75) / 0.25 : 1;
        bodyYaw += torsoTwist * decay;
        bodyPitch += 14 * Math.sin(p * Math.PI);
        rArmX += (-28 + swingArc * 52) * decay;
        rArmY += (34 - swingArc * 130) * decay;
        rArmZ += -26 * Math.sin(p * Math.PI);
        // Shield counter-balances wide
        lArmY += -24 * Math.sin(p * Math.PI);
        lArmX += 14 * Math.sin(p * Math.PI);
        break;
      }
      case ClassId.Ranger: {
        // Crisp bow release recoil & follow-through
        const snap = Math.sin(p * Math.PI);
        bodyYaw += -18 * snap;
        bodyPitch += -8 * snap;
        lArmX += -18 * snap;
        rArmX += 24 * snap;
        rArmPosOffZ -= 0.12 * snap;
        break;
      }
      case ClassId.Necromancer: {
        // Sinister overhead bone-scythe lash + dark hex gesture
        const wave = Math.sin(p * Math.PI);
        const lash = p < 0.35 ? -(p / 0.35) * 48 : -48 + ((p - 0.35) / 0.65) * 112;
        const fade = p > 0.8 ? (1 - p) / 0.2 : 1;
        bodyPitch += 16 * wave;
        bodyYaw += -22 * wave;
        rArmX += lash * fade;
        rArmY += -35 * wave;
        lArmX += -46 * wave;
        lArmZ += 26 * wave;
        break;
      }
      case ClassId.Pyromancer: {
        // Energetic two-handed flame hurl (hand flame + staff thrust forward!)
        const thrust = Math.sin(p * Math.PI);
        bodyPitch += 15 * thrust;
        bodyYaw += 18 * dir * thrust;
        rArmX += -52 * thrust;
        lArmX += -68 * thrust;
        lArmPosOffZ += 0.18 * thrust;
        rArmPosOffZ += 0.14 * thrust;
        break;
      }
      case ClassId.Shadowblade: {
        // Vicious twin-dagger scissor X-slash lunge!
        const slash = Math.sin(p * Math.PI);
        const cross = p < 0.22 ? -(p / 0.22) * 0.45 : -0.45 + Math.min(1, (p - 0.22) / 0.48) * 1.55;
        const fade = p > 0.72 ? (1 - p) / 0.28 : 1;
        bodyPitch += 22 * slash;
        bodyYaw += (s.isEmpowered ? 55 : 28) * dir * slash;
        rArmX += (30 - cross * 65) * fade;
        rArmY += (25 - cross * 95) * fade;
        lArmX += (30 - cross * 65) * fade;
        lArmY += (-25 + cross * 95) * fade;
        break;
      }
    }
  } else if (s.isDrawingBow && classId === ClassId.Ranger) {
    // Smooth Ranger draw-back archery stance
    const pull = s.bowChargeNorm;
    bodyYaw = -30 * (0.5 + 0.5 * pull);
    bodyPitch = -4 * pull;
    headYaw = 28 * (0.5 + 0.5 * pull);
    rArmPosOffZ = -0.28 * pull;
    rArmPosOffX = -0.05 * pull;
    lArmY = 18 * pull;
  }

  // =========================================================================
  // 3. UNIQUE SIGNATURE ABILITY CAST FLOURISHES
  // =========================================================================
  if (s.abilityAnimProgress > 0) {
    const a = Math.sin(s.abilityAnimProgress * Math.PI);
    switch (s.classId) {
      case ClassId.Warlord:
        rArmX += 74*a;
        bodyPitch += 27*a;
        bodyYOff -= .15*a;
        lArmZ -= 48*a;
        break;
      case ClassId.Kitsune:
        bodyYaw += 340*s.abilityAnimProgress;
        lArmZ -= 64*a;
        rArmZ += 64*a;
        rootY += .29*a;
        break;
      case ClassId.Oracle:
        rootY += .22*a;
        rArmZ -= 56*a;
        lArmX -= 80*a;
        headPitch -= 18*a;
        break;
      case ClassId.Templar:
        // Paladin Vow: raises greatsword skyward, thrusts golden shield forward!
        rArmX -= 110 * a;
        rArmZ -= 18 * a;
        lArmX -= 22 * a;
        lArmY += 35 * a;
        bodyPitch -= 10 * a;
        break;
      case ClassId.Ranger:
        // Wide horizontal fan-shot stance
        bodyPitch -= 12 * a;
        lArmZ += 45 * a;
        rArmPosOffZ -= 0.22 * a;
        break;
      case ClassId.Necromancer:
        // Spectral arms-wide channel with head tilted back!
        rootY += 0.24 * a * fighterScale;
        lArmZ += 65 * a;
        rArmZ -= 65 * a;
        headPitch -= 24 * a;
        break;
      case ClassId.Pyromancer:
        // Cinder Nova eruption: slams staff downward & flings flame arm skyward!
        bodyYOff -= 0.1 * a;
        bodyPitch += 16 * a;
        rArmX += 65 * a;
        lArmX -= 95 * a;
        lArmZ += 35 * a;
        break;
      case ClassId.Shadowblade:
        // Veil of Mist: deep vanishing crouch crossing twin daggers over chest
        bodyYOff -= 0.16 * a;
        bodyPitch += 24 * a;
        lArmY -= 55 * a;
        rArmY += 55 * a;
        lArmX -= 35 * a;
        rArmX -= 35 * a;
        break;
    }
  }

  // =========================================================================
  // 4. APPLY CORE TRANSFORMS SMOOTHLY
  // =========================================================================
  if (s.jumpFlipActive) {
    rig.root.position.set(rootX, rootY, rootZ);
    setUnityEuler(rig.root, rootPitch, rootYaw, rootRoll);
  } else {
    tmpVec.set(rootX, rootY, rootZ);
    rig.root.position.lerp(tmpVec, lerpFast);
    rig.root.quaternion.slerp(eulerToQuat(rootPitch, rootYaw, rootRoll), lerpFast);
  }

  tmpVec.set(rig.bodyRestPos.x, rig.bodyRestPos.y + bodyYOff, rig.bodyRestPos.z);
  rig.bodyPivot.position.lerp(tmpVec, lerpFast);
  rig.bodyPivot.quaternion.slerp(eulerToQuat(bodyPitch, bodyYaw, bodyRoll), lerpFast);

  rig.headPivot.quaternion.slerp(eulerToQuat(headPitch, headYaw, headRoll), lerpFast);

  tmpVec.set(leftFootX, leftFootY, leftFootZ);
  rig.leftFoot.position.lerp(tmpVec, lerpFast);
  tmpVec.set(rightFootX, rightFootY, rightFootZ);
  rig.rightFoot.position.lerp(tmpVec, lerpFast);

  tmpVec.set(
    rig.rightArmRestPos.x + rArmPosOffX,
    rig.rightArmRestPos.y + rArmPosOffY,
    rig.rightArmRestPos.z + rArmPosOffZ
  );
  rig.rightArm.position.lerp(tmpVec, lerpFast);
  applyArmOffset(rig.rightArm, rig.rightArmRestQuat, rArmX, rArmY, rArmZ, s.attackAnimProgress > 0 ? 0.85 : lerpFast);

  tmpVec.set(
    rig.leftArmRestPos.x + lArmPosOffX,
    rig.leftArmRestPos.y + lArmPosOffY,
    rig.leftArmRestPos.z + lArmPosOffZ
  );
  rig.leftArm.position.lerp(tmpVec, lerpFast);
  applyArmOffset(rig.leftArm, rig.leftArmRestQuat, lArmX, lArmY, lArmZ, s.attackAnimProgress > 0 ? 0.85 : lerpFast);

  // =========================================================================
  // 5. CLASS-SPECIFIC SECONDARY MOTION (CAPES, BOW FLEX, LANTERN, FLAME, SCARVES)
  // =========================================================================
  const ex = rig.extras;
  const wind = speedNorm + (s.isDashing ? 1.15 : 0) + (s.isAirborne ? 0.65 : 0);

  if (ex.foxTails) {
    ex.foxTails.rotation.y = Math.sin(clock*4)*.26;
    ex.foxTails.rotation.x = .09*Math.sin(clock*6)-wind*.28;
  }
  if (ex.capePivot) {
    const billow = 14 + wind * 32 + Math.sin(clock * (4.5 + wind * 6)) * (4 + wind * 8);
    ex.capePivot.quaternion.slerp(eulerToQuat(billow, 0, Math.sin(clock * 3.5) * 4), lerpMed);
  }
  if (ex.plumePivot) {
    const sway = -16 - wind * 18 + Math.sin(clock * 6) * (4 + wind * 5);
    ex.plumePivot.quaternion.slerp(eulerToQuat(sway, 0, Math.cos(clock * 4) * 5), lerpMed);
  }

  if (ex.cloakPivot) {
    const flutter = 14 + wind * 38 + Math.sin(clock * (5.5 + wind * 7)) * (5 + wind * 10);
    ex.cloakPivot.quaternion.slerp(eulerToQuat(flutter, 0, Math.sin(clock * 5) * 5), lerpMed);
  }
  if (ex.bowLimbTop && ex.bowLimbBot && ex.bowString && ex.lowerString) {
    // Bow limbs visibly bend back as the Ranger draws!
    const flex = s.isDrawingBow ? s.bowChargeNorm * 16 : 0;
    setUnityEuler(ex.bowLimbTop, -22 - flex, 0, 0);
    setUnityEuler(ex.bowLimbBot, 22 + flex, 0, 0);
    // Connect both flexing tips to the arrow nock in bow-local coordinates.
    const pull = s.isDrawingBow ? s.bowChargeNorm * 0.32 : 0;
    for (const sign of [-1, 1]) {
      const limb = sign > 0 ? ex.bowLimbTop : ex.bowLimbBot;
      const string = sign > 0 ? ex.bowString : ex.lowerString;
      string.position.set(0.06, 0.02, -0.38 - pull);
      tmpVec.set(0, sign * 0.55, 0).applyQuaternion(limb.quaternion).add(limb.position);
      tmpVec.sub(string.position);
      string.scale.y = tmpVec.length();
      string.quaternion.setFromUnitVectors(UP, tmpVec.normalize());
    }
  }

  if (ex.soulLantern) {
    // Ghostly soul lantern orbits & bobs eerily beside Necromancer's left shoulder
    const orbitAngle = clock * 2.2;
    ex.soulLantern.position.set(
      -0.62 + Math.cos(orbitAngle) * 0.14,
      1.48 - 0.45 + Math.sin(clock * 3.6) * 0.12,
      0.18 + Math.sin(orbitAngle) * 0.14 - wind * 0.16
    );
    const pulse = 0.24 + Math.sin(clock * 6.5) * 0.04;
    ex.soulLantern.scale.set(pulse, pulse, pulse);
  }

  if (ex.handFlame) {
    // Crackling dancing fire in Pyromancer's left hand!
    const flicker = 0.19 + Math.sin(clock * 14) * 0.035 + Math.cos(clock * 21) * 0.02;
    const castBoost = s.attackAnimProgress > 0 || s.abilityAnimProgress > 0 ? 1.45 : 1;
    ex.handFlame.scale.set(flicker * castBoost, flicker * 1.25 * castBoost, flicker * castBoost);
    ex.handFlame.position.y = -0.1 + Math.sin(clock * 9) * 0.035;
  }
  if (ex.phoenixOrb) {
    const orbScale = 0.34 + Math.sin(clock * 8.5) * 0.045;
    ex.phoenixOrb.scale.set(orbScale, orbScale, orbScale);
    ex.phoenixOrb.rotation.y += dt * 3.5;
  }
  if (ex.hatPivot) {
    const hatBounce = Math.sin(clock * (3.8 + wind * 5)) * (4 + wind * 8) - wind * 10;
    const hatTilt = Math.cos(clock * (2.6 + wind * 4)) * (3 + wind * 5);
    ex.hatPivot.quaternion.slerp(eulerToQuat(hatBounce, 0, hatTilt), lerpMed);
  }

  if (ex.scarfLPivot && ex.scarfRPivot) {
    // Twin assassin scarves whip dramatically behind Shadowblade!
    const whipL = -16 - wind * 26 + Math.sin(clock * (7 + wind * 10)) * (7 + wind * 14);
    const whipR = -22 - wind * 28 + Math.cos(clock * (7.5 + wind * 10)) * (7 + wind * 14);
    const yawL = -12 + Math.cos(clock * (5 + wind * 6)) * (6 + wind * 8);
    const yawR = 14 - Math.sin(clock * (5 + wind * 6)) * (6 + wind * 8);
    ex.scarfLPivot.quaternion.slerp(eulerToQuat(whipL, yawL, 0), lerpFast);
    ex.scarfRPivot.quaternion.slerp(eulerToQuat(whipR, yawR, 0), lerpFast);
  }
  if (ex.leftDagger && ex.rightDagger) {
    // Subtle menacing twin-dagger readiness spin when empowered by stealth
    const empSpin = s.isEmpowered ? Math.sin(clock * 16) * 14 : 0;
    setUnityEuler(ex.leftDagger, 68 + empSpin, -12, 0);
    setUnityEuler(ex.rightDagger, 68 - empSpin, 12, 0);
  }
}
