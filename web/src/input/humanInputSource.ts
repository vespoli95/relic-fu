import { Gamepads, PadBinding } from './gamepads';
import * as THREE from 'three';
import { createEmptyInputFrame, FighterInputFrame, FighterInputView, IInputSource } from './types';

class BrowserInputTrackerImpl {
  private keysDown = new Set<string>();
  private keysPressed = new Set<string>();
  private mouseButtonsDown = new Set<number>();
  private mouseButtonsPressed = new Set<number>();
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
}

export const BrowserInput = new BrowserInputTrackerImpl();

export class HumanInputSource implements IInputSource {
  readonly kind = 'human' as const;
  private wasThrowHeld = false;

  constructor(private readonly playerIndex: number, private readonly binding?: PadBinding) {}

  pollInput(fighter: FighterInputView): FighterInputFrame {
    const frame = createEmptyInputFrame();

    if (this.binding) {
      const pad = Gamepads.find(this.binding);
      if (!pad) {
        this.wasThrowHeld = false;
        return frame;
      }
      frame.moveX = pad.moveX;
      frame.moveZ = pad.moveZ;
      frame.aimX = pad.aimX;
      frame.aimZ = pad.aimZ;
      frame.throwHeld = pad.attackHeld;
      frame.recallPressed = pad.pressed(0);
      frame.jumpPressed = pad.jump;
      frame.dashPressed = pad.dash;
      frame.abilityPressed = pad.ability;
    } else if (this.playerIndex === 0) {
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
        this.applyMouseAim(frame, fighter, mp.x, mp.y);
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
    clientY: number
  ): void {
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
