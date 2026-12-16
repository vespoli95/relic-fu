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

  private lastSeq = -1;
  private lastPacketMs = 0;

  constructor(slotIndex: number) {
    this.slotIndex = slotIndex;
  }

  applyPacket(pkt: PhoneInputPayload): void {
    // Discard out-of-order stale continuous packets, but always preserve edge flags
    if (pkt.attackPressed) this.pendingAttackPressed = true;
    if (pkt.attackReleased) this.pendingAttackReleased = true;
    if (pkt.jumpPressed) this.pendingJumpPressed = true;
    if (pkt.dashPressed) this.pendingDashPressed = true;
    if (pkt.abilityPressed) this.pendingAbilityPressed = true;

    const isNewer = pkt.seq >= this.lastSeq || this.lastSeq - pkt.seq > 500;
    if (isNewer) {
      this.lastSeq = pkt.seq;
      this.moveX = clampAxis(pkt.moveX);
      this.moveZ = clampAxis(pkt.moveZ);
      this.aimX = clampAxis(pkt.aimX);
      this.aimZ = clampAxis(pkt.aimZ);
      this.attackHeld = Boolean(pkt.attackHeld);
      this.lastPacketMs = performance.now();
    }
  }

  reset(): void {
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

  pollInput(_fighter: FighterInputView, _dt: number): FighterInputFrame {
    const frame = createEmptyInputFrame();

    // Watchdog: neutralize stuck stick/hold if phone silently drops off Wi-Fi
    const stale = this.lastPacketMs > 0 && performance.now() - this.lastPacketMs > 1600;
    if (stale) {
      this.moveX = 0;
      this.moveZ = 0;
      this.aimX = 0;
      this.aimZ = 0;
      this.attackHeld = false;
    }

    frame.moveX = this.moveX;
    frame.moveZ = this.moveZ;
    frame.aimX = this.aimX;
    frame.aimZ = this.aimZ;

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
