import * as THREE from 'three';
import { ClassDefinition } from '../classes/classCatalog';
import { ClassTuning } from '../config/types';

export type InputSourceKind = 'human' | 'bot' | 'remote_phone';

/**
 * World-XZ input frame shared by Keyboard/Mouse, Gamepad, AI Bots,
 * and future Phase 2 QR-code Phone Controllers (RemotePhoneInputSource).
 * Coordinate convention: +X = screen right, -Z = screen up, +Z = screen down.
 */
export interface FighterInputFrame {
  moveX: number;
  moveZ: number;
  aimX: number;
  aimZ: number;
  hasCursorWorldPos: boolean;
  cursorWorldX: number;
  cursorWorldZ: number;
  throwHeld: boolean;
  throwPressed: boolean;
  throwReleased: boolean;
  recallPressed: boolean;
  meleePressed: boolean;
  dashPressed: boolean;
  jumpPressed: boolean;
  abilityPressed: boolean;
}

export interface AllyComparable {
  readonly teamIndex: number;
}

export interface FighterInputView extends AllyComparable {
  readonly slotIndex: number;
  readonly position: THREE.Vector3;
  readonly classDef: ClassDefinition;
  readonly tuning: ClassTuning;
  readonly dashCooldownNormalized: number;
  readonly abilityCooldownNormalized: number;
  readonly isAlive: boolean;
  readonly isStealthed: boolean;
  readonly isShadowStrikeEmpowered: boolean;
  isProtectedAlly(other: AllyComparable): boolean;
}

export interface IInputSource {
  readonly kind: InputSourceKind;
  pollInput(fighter: FighterInputView, dt: number): FighterInputFrame;
}

export function createEmptyInputFrame(): FighterInputFrame {
  return {
    moveX: 0,
    moveZ: 0,
    aimX: 0,
    aimZ: 0,
    hasCursorWorldPos: false,
    cursorWorldX: 0,
    cursorWorldZ: 0,
    throwHeld: false,
    throwPressed: false,
    throwReleased: false,
    recallPressed: false,
    meleePressed: false,
    dashPressed: false,
    jumpPressed: false,
    abilityPressed: false,
  };
}
