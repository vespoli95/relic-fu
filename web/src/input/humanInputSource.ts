import * as THREE from 'three';
import { createEmptyInputFrame, FighterInputFrame, FighterInputView, IInputSource } from './types';

class BrowserInputTrackerImpl {
  private keysDown = new Set<string>();
  private keysPressed = new Set<string>();
  private mouseButtonsDown = new Set<number>();
  private mouseButtonsPressed = new Set<number>();
  private prevPadButtons = new Map<number, boolean[]>();
  private mouseClientX = 0;
  private mouseClientY = 0;
  private hasMousePos = false;
  private canvas: HTMLCanvasElement | null = null;
  private camera: THREE.PerspectiveCamera | null = null;
  private raycaster = new THREE.Raycaster();
  private groundPlane = new THREE.Plane(new THREE.Vector3(0, 1, 0), 0);
  private installed = false;

  attach(canvas: HTMLCanvasElement, camera: THREE.PerspectiveCamera): void {
    this.canvas = canvas;
    this.camera = camera;
    if (this.installed) return;
    this.installed = true;

    window.addEventListener('keydown', (e) => {
      const code = e.code;
      if (
        code === 'Space' ||
        code === 'Tab' ||
        code === 'F1' ||
        code === 'ArrowUp' ||
        code === 'ArrowDown' ||
        code === 'ArrowLeft' ||
        code === 'ArrowRight'
      ) {
        e.preventDefault();
      }
      if (!this.keysDown.has(code)) {
        this.keysPressed.add(code);
      }
      this.keysDown.add(code);
    });

    window.addEventListener('keyup', (e) => {
      this.keysDown.delete(e.code);
    });

    window.addEventListener('blur', () => {
      this.keysDown.clear();
      this.mouseButtonsDown.clear();
    });

    window.addEventListener('mousemove', (e) => {
      this.mouseClientX = e.clientX;
      this.mouseClientY = e.clientY;
      this.hasMousePos = true;
    });

    canvas.addEventListener('mousedown', (e) => {
      this.mouseClientX = e.clientX;
      this.mouseClientY = e.clientY;
      this.hasMousePos = true;
      if (!this.mouseButtonsDown.has(e.button)) {
        this.mouseButtonsPressed.add(e.button);
      }
      this.mouseButtonsDown.add(e.button);
    });

    window.addEventListener('mouseup', (e) => {
      this.mouseButtonsDown.delete(e.button);
    });

    canvas.addEventListener('contextmenu', (e) => {
      e.preventDefault();
    });
  }

  endFrame(): void {
    this.keysPressed.clear();
    this.mouseButtonsPressed.clear();
    this.snapshotGamepadButtons();
  }

  private snapshotGamepadButtons(): void {
    const pads = navigator.getGamepads ? navigator.getGamepads() : [];
    for (let i = 0; i < pads.length; i++) {
      const p = pads[i];
      if (!p) continue;
      this.prevPadButtons.set(
        i,
        p.buttons.map((b) => b.pressed)
      );
    }
  }

  isKeyDown(code: string): boolean {
    return this.keysDown.has(code);
  }

  wasKeyPressed(code: string): boolean {
    return this.keysPressed.has(code);
  }

  isMouseDown(button: number): boolean {
    return this.mouseButtonsDown.has(button);
  }

  wasMousePressed(button: number): boolean {
    return this.mouseButtonsPressed.has(button);
  }

  getMouseClientPos(): { x: number; y: number; valid: boolean } {
    return { x: this.mouseClientX, y: this.mouseClientY, valid: this.hasMousePos };
  }

  raycastGround(clientX: number, clientY: number): THREE.Vector3 | null {
    if (!this.canvas || !this.camera) return null;
    const rect = this.canvas.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) return null;
    const ndcX = ((clientX - rect.left) / rect.width) * 2 - 1;
    const ndcY = -(((clientY - rect.top) / rect.height) * 2 - 1);
    this.raycaster.setFromCamera(new THREE.Vector2(ndcX, ndcY), this.camera);
    const target = new THREE.Vector3();
    const hit = this.raycaster.ray.intersectPlane(this.groundPlane, target);
    if (!hit) return null;
    target.y = 0;
    return target;
  }

  getConnectedGamepads(): Gamepad[] {
    if (!navigator.getGamepads) return [];
    const list = navigator.getGamepads();
    const result: Gamepad[] = [];
    for (let i = 0; i < list.length; i++) {
      const p = list[i];
      if (p && p.connected) result.push(p);
    }
    return result;
  }

  wasPadButtonPressed(padIndex: number, pad: Gamepad, buttonIdx: number): boolean {
    const cur = pad.buttons[buttonIdx]?.pressed ?? false;
    const prev = this.prevPadButtons.get(padIndex)?.[buttonIdx] ?? false;
    return cur && !prev;
  }

  wasMenuTogglePressed(): boolean {
    if (this.wasKeyPressed('F1') || this.wasKeyPressed('Tab')) return true;
    const pads = this.getConnectedGamepads();
    for (let i = 0; i < pads.length; i++) {
      if (
        this.wasPadButtonPressed(pads[i].index, pads[i], 8) ||
        this.wasPadButtonPressed(pads[i].index, pads[i], 9)
      ) {
        return true;
      }
    }
    return false;
  }

  pulseRumble(slotIndex: number, lowFreq = 0.25, highFreq = 0.5, durationSec = 0.1): void {
    const pads = this.getConnectedGamepads();
    if (slotIndex < 0 || slotIndex >= pads.length) return;
    const pad = pads[slotIndex] as Gamepad & {
      vibrationActuator?: {
        playEffect?: (
          type: string,
          params: {
            startDelay?: number;
            duration: number;
            weakMagnitude: number;
            strongMagnitude: number;
          }
        ) => Promise<void>;
      };
    };
    if (pad.vibrationActuator?.playEffect) {
      void pad.vibrationActuator.playEffect('dual-rumble', {
        startDelay: 0,
        duration: Math.round(durationSec * 1000),
        weakMagnitude: Math.max(0, Math.min(1, highFreq)),
        strongMagnitude: Math.max(0, Math.min(1, lowFreq)),
      });
    }
  }
}

export const BrowserInput = new BrowserInputTrackerImpl();

export class HumanInputSource implements IInputSource {
  readonly kind = 'human' as const;
  private readonly playerIndex: number;
  private wasThrowHeld = false;
  private useMouseAim = true;
  private lastMouseX = 0;
  private lastMouseY = 0;
  private hasLastMouse = false;

  constructor(playerIndex: number) {
    this.playerIndex = playerIndex;
  }

  static get connectedGamepadCount(): number {
    return BrowserInput.getConnectedGamepads().length;
  }

  static wasMenuTogglePressed(): boolean {
    return BrowserInput.wasMenuTogglePressed();
  }

  pollInput(fighter: FighterInputView): FighterInputFrame {
    const frame = createEmptyInputFrame();

    // 1. Gamepad
    const pads = BrowserInput.getConnectedGamepads();
    if (this.playerIndex < pads.length) {
      const pad = pads[this.playerIndex];
      const lx = pad.axes[0] ?? 0;
      const ly = pad.axes[1] ?? 0;
      let moveX = Math.hypot(lx, ly) >= 0.16 ? lx : 0;
      let moveZ = Math.hypot(lx, ly) >= 0.16 ? ly : 0;

      if (moveX === 0 && moveZ === 0) {
        const up = pad.buttons[12]?.pressed ? 1 : 0;
        const down = pad.buttons[13]?.pressed ? 1 : 0;
        const left = pad.buttons[14]?.pressed ? 1 : 0;
        const right = pad.buttons[15]?.pressed ? 1 : 0;
        moveX = right - left;
        moveZ = down - up;
      }

      const rx = pad.axes[2] ?? 0;
      const ry = pad.axes[3] ?? 0;
      const rightMag = Math.hypot(rx, ry);
      if (Math.hypot(moveX, moveZ) > 0.2 || rightMag > 0.2) {
        this.useMouseAim = false;
      }

      frame.moveX += moveX;
      frame.moveZ += moveZ;
      if (rightMag > 0.2) {
        frame.aimX = rx;
        frame.aimZ = ry;
      }

      const southDown = pad.buttons[0]?.pressed ?? false;
      const southPressed = BrowserInput.wasPadButtonPressed(pad.index, pad, 0);
      frame.throwHeld = frame.throwHeld || southDown;
      frame.recallPressed = frame.recallPressed || southPressed;

      frame.dashPressed =
        frame.dashPressed ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 1) ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 4) ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 6);

      frame.jumpPressed =
        frame.jumpPressed || BrowserInput.wasPadButtonPressed(pad.index, pad, 2);

      frame.abilityPressed =
        frame.abilityPressed ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 3) ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 5) ||
        BrowserInput.wasPadButtonPressed(pad.index, pad, 7);
    }

    // 2. Keyboard (P1 = WASD, P2 = Arrow Keys)
    if (this.playerIndex === 0) {
      let mx = 0;
      let mz = 0;
      if (BrowserInput.isKeyDown('KeyW')) mz -= 1;
      if (BrowserInput.isKeyDown('KeyS')) mz += 1;
      if (BrowserInput.isKeyDown('KeyA')) mx -= 1;
      if (BrowserInput.isKeyDown('KeyD')) mx += 1;
      const len = Math.hypot(mx, mz);
      if (len > 0.01) {
        frame.moveX = mx / len;
        frame.moveZ = mz / len;
      }

      frame.throwHeld = frame.throwHeld || BrowserInput.isKeyDown('KeyJ');
      frame.recallPressed = frame.recallPressed || BrowserInput.wasKeyPressed('KeyJ');
      frame.jumpPressed = frame.jumpPressed || BrowserInput.wasKeyPressed('Space');
      frame.dashPressed =
        frame.dashPressed ||
        BrowserInput.wasKeyPressed('ShiftLeft') ||
        BrowserInput.wasKeyPressed('KeyL');
      frame.abilityPressed =
        frame.abilityPressed ||
        BrowserInput.wasKeyPressed('KeyE') ||
        BrowserInput.wasKeyPressed('KeyQ') ||
        BrowserInput.wasKeyPressed('KeyU') ||
        BrowserInput.wasKeyPressed('KeyK');

      // Mouse for P1
      const lmb = BrowserInput.isMouseDown(0);
      const rmbDown = BrowserInput.wasMousePressed(2);
      const mmbDown = BrowserInput.wasMousePressed(1);
      frame.throwHeld = frame.throwHeld || lmb;
      frame.recallPressed = frame.recallPressed || BrowserInput.wasMousePressed(0);
      frame.abilityPressed = frame.abilityPressed || rmbDown || mmbDown;

      const mp = BrowserInput.getMouseClientPos();
      if (mp.valid) {
        this.applyMouseAim(frame, fighter, mp.x, mp.y, lmb || rmbDown || mmbDown);
      }
    } else if (this.playerIndex === 1) {
      let mx = 0;
      let mz = 0;
      if (BrowserInput.isKeyDown('ArrowUp')) mz -= 1;
      if (BrowserInput.isKeyDown('ArrowDown')) mz += 1;
      if (BrowserInput.isKeyDown('ArrowLeft')) mx -= 1;
      if (BrowserInput.isKeyDown('ArrowRight')) mx += 1;
      const len = Math.hypot(mx, mz);
      if (len > 0.01) {
        frame.moveX = mx / len;
        frame.moveZ = mz / len;
      }

      frame.throwHeld =
        frame.throwHeld ||
        BrowserInput.isKeyDown('ShiftRight') ||
        BrowserInput.isKeyDown('Numpad1') ||
        BrowserInput.isKeyDown('Slash');
      frame.recallPressed =
        frame.recallPressed ||
        BrowserInput.wasKeyPressed('ShiftRight') ||
        BrowserInput.wasKeyPressed('Numpad1') ||
        BrowserInput.wasKeyPressed('Slash');
      frame.jumpPressed =
        frame.jumpPressed ||
        BrowserInput.wasKeyPressed('Numpad2') ||
        BrowserInput.wasKeyPressed('Period');
      frame.dashPressed =
        frame.dashPressed ||
        BrowserInput.wasKeyPressed('ControlRight') ||
        BrowserInput.wasKeyPressed('Numpad3');
      frame.abilityPressed =
        frame.abilityPressed ||
        BrowserInput.wasKeyPressed('Enter') ||
        BrowserInput.wasKeyPressed('Numpad0');
    }

    frame.throwPressed = frame.throwHeld && !this.wasThrowHeld;
    frame.throwReleased = !frame.throwHeld && this.wasThrowHeld;
    this.wasThrowHeld = frame.throwHeld;

    return frame;
  }

  private applyMouseAim(
    frame: FighterInputFrame,
    fighter: FighterInputView,
    clientX: number,
    clientY: number,
    mouseButtonActive: boolean
  ): void {
    if (!this.hasLastMouse) {
      this.lastMouseX = clientX;
      this.lastMouseY = clientY;
      this.hasLastMouse = true;
    } else {
      const dx = clientX - this.lastMouseX;
      const dy = clientY - this.lastMouseY;
      if (dx * dx + dy * dy > 2.25) {
        this.lastMouseX = clientX;
        this.lastMouseY = clientY;
        this.useMouseAim = true;
      }
    }

    if (mouseButtonActive) {
      this.useMouseAim = true;
    }

    if (!this.useMouseAim) return;

    const hit = BrowserInput.raycastGround(clientX, clientY);
    if (!hit) return;

    frame.hasCursorWorldPos = true;
    frame.cursorWorldX = hit.x;
    frame.cursorWorldZ = hit.z;

    const tx = hit.x - fighter.position.x;
    const tz = hit.z - fighter.position.z;
    const len = Math.hypot(tx, tz);
    if (len > 0.2) {
      frame.aimX = tx / len;
      frame.aimZ = tz / len;
    }
  }
}
