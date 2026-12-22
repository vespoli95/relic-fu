// Both browser entry points use the standard Gamepad API after OS-level pairing.
// Gamepad objects may be updated in place, so copy button states once per frame.
export interface PadBinding {
  index: number;
  id: string;
}

export class PadFrame {
  private readonly down: boolean[];
  private readonly previous?: boolean[];
  readonly moveX: number;
  readonly moveZ: number;
  readonly aimX: number;
  readonly aimZ: number;

  constructor(readonly device: Gamepad, last?: PadFrame) {
    this.down = device.buttons.map(button => button.pressed);
    if (last?.device.id === device.id) this.previous = last.down;
    const [x = 0, z = 0, rx = 0, rz = 0] = device.axes;
    const moving = Math.hypot(x, z) >= 0.16;
    const aiming = Math.hypot(rx, rz) > 0.2;
    this.moveX = moving ? x : Number(!!this.down[15]) - Number(!!this.down[14]);
    this.moveZ = moving ? z : Number(!!this.down[13]) - Number(!!this.down[12]);
    this.aimX = aiming ? rx : 0;
    this.aimZ = aiming ? rz : 0;
  }

  pressed(button: number): boolean {
    return !!this.down[button] && !this.previous?.[button];
  }

  get attackHeld() { return !!this.down[0]; }
  get jump() { return this.pressed(2); }
  get dash() { return this.pressed(1) || this.pressed(4) || this.pressed(6); }
  get ability() { return this.pressed(3) || this.pressed(5) || this.pressed(7); }
  get classDelta() {
    return Number(this.pressed(15) || this.pressed(5)) - Number(this.pressed(14) || this.pressed(4));
  }
}

class GamepadTracker {
  private frames = new Map<number, PadFrame>();
  available = typeof navigator.getGamepads === 'function';

  poll(): void {
    if (!this.available) return;
    let devices: (Gamepad | null)[];
    try {
      devices = navigator.getGamepads();
    } catch {
      // Permissions Policy can block gamepads in embedded browsers.
      this.available = false;
      this.frames.clear();
      return;
    }
    const next = new Map<number, PadFrame>();
    for (const pad of devices) {
      if (pad?.connected) next.set(pad.index, new PadFrame(pad, this.frames.get(pad.index)));
    }
    this.frames = next;
  }

  get connected() { return this.frames.values(); }

  find(binding?: PadBinding): PadFrame | undefined {
    if (!binding) return;
    const frame = this.frames.get(binding.index);
    return frame?.device.id === binding.id ? frame : undefined;
  }

  rumble(binding: PadBinding | undefined, strongMagnitude: number, weakMagnitude: number, duration: number): void {
    const actuator = this.find(binding)?.device.vibrationActuator;
    if (actuator?.playEffect) {
      void actuator.playEffect('dual-rumble', { duration, strongMagnitude, weakMagnitude }).catch(() => {});
    }
  }
}

export const Gamepads = new GamepadTracker();
