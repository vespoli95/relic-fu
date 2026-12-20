import { Vector3 } from 'three';
import { CameraRig } from '../core/cameraRig';
import { PhoneInputPayload } from '../net/protocol';
import { createEmptyInputFrame, FighterInputFrame, FighterInputView, IInputSource } from './types';

/**
 * Platform-agnostic IInputSource fed by a connected mobile phone controller.
 * Edge-triggered presses are buffered until consumed on the next simulation tick
 * so rapid taps are never lost across network jitter.
 */
export class RemotePhoneInputSource implements IInputSource {
  readonly kind = 'remote_phone' as const;
  readonly slotIndex: number;

  private readonly direction = new Vector3();
  private moveX = 0;
  private moveZ = 0;
  private aimX = 0;
  private aimZ = 0;
  private attackHeld = false;
  private wasAttackHeld = false;

  private pendingAttackPressed = false;
  private pendingAttackReleased = false;
  private pendingJumpPressed = false;
  private pendingDashPressed = false;
  private pendingAbilityPressed = false;

  private actionAim: { x: number; z: number } | null = null;
  private lastSeq = -1;
  private lastPacketMs = 0;

  constructor(slotIndex: number) {
    this.slotIndex = slotIndex;
  }

  applyPacket(pkt: PhoneInputPayload): void {
    // Both transports are ordered. A replay must not retrigger an attack.
    const delta = (pkt.seq - this.lastSeq + 100_000) % 100_000;
    if (this.lastSeq !== -1 && (delta === 0 || delta >= 50_000)) return;
    this.lastSeq = pkt.seq;
    this.moveX = clampAxis(pkt.moveX);
    this.moveZ = clampAxis(pkt.moveZ);
    this.aimX = clampAxis(pkt.aimX);
    this.aimZ = clampAxis(pkt.aimZ);
    this.attackHeld = Boolean(pkt.attackHeld);
    this.lastPacketMs = performance.now();

    // Preserve the action's direction even if another stick packet arrives
    // before the next simulation step (especially a bow release while strafing).
    if (pkt.attackPressed || pkt.attackReleased || pkt.abilityPressed) {
      this.actionAim = { x: this.aimX, z: this.aimZ };
    }
    if (pkt.attackPressed) this.pendingAttackPressed = true;
    if (pkt.attackReleased) this.pendingAttackReleased = true;
    if (pkt.jumpPressed) this.pendingJumpPressed = true;
    if (pkt.dashPressed) this.pendingDashPressed = true;
    if (pkt.abilityPressed) this.pendingAbilityPressed = true;
  }

  reset(): void {
    this.lastSeq = -1;
    this.lastPacketMs = 0;
    this.actionAim = null;
    this.moveX = 0;
    this.moveZ = 0;
    this.aimX = 0;
    this.aimZ = 0;
    this.attackHeld = false;
    this.wasAttackHeld = false;
    this.pendingAttackPressed = false;
    this.pendingAttackReleased = false;
    this.pendingJumpPressed = false;
    this.pendingDashPressed = false;
    this.pendingAbilityPressed = false;
  }

  pollInput(fighter: FighterInputView, _dt: number): FighterInputFrame {
    const frame = createEmptyInputFrame();

    // Watchdog: neutralize stuck stick/hold if phone silently drops off Wi-Fi
    const stale = this.lastPacketMs > 0 && performance.now() - this.lastPacketMs > 1600;
    if (stale) this.reset();

    CameraRig.groundDirection(fighter.position, this.moveX, this.moveZ, this.direction);
    frame.moveX = this.direction.x;
    frame.moveZ = this.direction.z;
    CameraRig.groundDirection(fighter.position, this.actionAim?.x ?? this.aimX,
      this.actionAim?.z ?? this.aimZ, this.direction);
    frame.aimX = this.direction.x;
    frame.aimZ = this.direction.z;
    this.actionAim = null;

    frame.throwHeld = this.attackHeld;
    frame.throwPressed = this.pendingAttackPressed || (this.attackHeld && !this.wasAttackHeld);
    frame.throwReleased = this.pendingAttackReleased || (!this.attackHeld && this.wasAttackHeld);
    frame.recallPressed = frame.throwPressed;
    frame.jumpPressed = this.pendingJumpPressed;
    frame.dashPressed = this.pendingDashPressed;
    frame.abilityPressed = this.pendingAbilityPressed;

    this.wasAttackHeld = this.attackHeld;
    this.pendingAttackPressed = false;
    this.pendingAttackReleased = false;
    this.pendingJumpPressed = false;
    this.pendingDashPressed = false;
    this.pendingAbilityPressed = false;

    return frame;
  }
}

function clampAxis(v: number): number {
  if (!Number.isFinite(v)) return 0;
  return Math.max(-1, Math.min(1, v));
}
