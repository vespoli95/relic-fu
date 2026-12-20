import * as THREE from 'three';
import { ConfigManager } from '../config/configManager';

export interface CameraTarget {
  readonly isAlive: boolean;
  readonly position: THREE.Vector3;
}

class CameraRigImpl {
  private camera: THREE.PerspectiveCamera | null = null;
  private shakeRemaining = 0;
  private shakeMagnitude = 0;
  private currentFocus = new THREE.Vector3();
  private currentDistance = 38;
  private hasInitializedPose = false;
  private targets: readonly CameraTarget[] = [];

  attach(camera: THREE.PerspectiveCamera): void {
    this.camera = camera;
    this.camera.fov = 42;
    this.camera.near = 0.3;
    this.camera.far = 220;
    this.camera.updateProjectionMatrix();
  }

  // Convert a thumb vector in screen pixels to the ground plane at the
  // fighter. Offset along the view ray to cancel Y without changing its
  // projected direction. Perspective makes this depend on arena position.
  groundDirection(position: THREE.Vector3, right: number, down: number, out: THREE.Vector3): void {
    const camera = this.camera;
    const length = Math.hypot(right, down);
    if (!camera || !length || camera.position.y <= position.y) {
      out.set(right, 0, down);
      return;
    }
    const basis = camera.matrixWorld.elements;
    const dy = basis[1] * right - basis[5] * down;
    const offset = dy / (camera.position.y - position.y);
    out.set(
      basis[0] * right - basis[4] * down + offset * (position.x - camera.position.x),
      0,
      basis[2] * right - basis[6] * down + offset * (position.z - camera.position.z)
    ).setLength(length);
  }

  setTargets(fighters: readonly CameraTarget[]): void {
    this.targets = fighters;
  }

  addShake(intensityMultiplier = 1, duration = 0.16): void {
    const baseIntensity = ConfigManager.current.match.screenShakeIntensity;
    this.shakeMagnitude = Math.max(this.shakeMagnitude, baseIntensity * intensityMultiplier);
    this.shakeRemaining = Math.max(this.shakeRemaining, duration);
  }

  update(unscaledDt: number): void {
    if (!this.camera) return;

    const arena = ConfigManager.current.arena;
    let focusX = 0;
    let focusZ = 0;
    let aliveCount = 0;
    let minX = Infinity;
    let minZ = Infinity;
    let maxX = -Infinity;
    let maxZ = -Infinity;

    for (const f of this.targets) {
      if (!f.isAlive) continue;
      focusX += f.position.x;
      focusZ += f.position.z;
      if (f.position.x < minX) minX = f.position.x;
      if (f.position.z < minZ) minZ = f.position.z;
      if (f.position.x > maxX) maxX = f.position.x;
      if (f.position.z > maxZ) maxZ = f.position.z;
      aliveCount++;
    }

    const tilt = Math.max(35, Math.min(80, arena.cameraTiltDegrees));
    const halfFovRad = (this.camera.fov * 0.5 * Math.PI) / 180;
    const tiltRad = (tilt * Math.PI) / 180;
    const aspect = Math.max(1.0, this.camera.aspect);

    const halfW = arena.arenaWidth * 0.5 + 1.3;
    const halfD = arena.arenaDepth * 0.5 + 1.3;
    const bottomAngleRad = Math.min(tiltRad + halfFovRad, (86 * Math.PI) / 180);
    const denomDepth = Math.max(0.15, Math.sin(halfFovRad) / Math.sin(bottomAngleRad));
    const distForDepth = halfD / denomDepth;
    const distForWidth =
      halfW / (Math.tan(halfFovRad) * aspect) + halfD * Math.cos(tiltRad);
    const fullArenaDist =
      Math.max(distForDepth, distForWidth) + arena.cameraZoomPadding * 0.7;

    let targetDist = fullArenaDist;
    if (aliveCount > 0) {
      focusX = (focusX / aliveCount) * 0.16;
      focusZ = (focusZ / aliveCount) * 0.16;
      const span = Math.hypot(maxX - minX, maxZ - minZ);
      const diag = Math.max(1, Math.hypot(arena.arenaWidth, arena.arenaDepth));
      const spanNorm = Math.max(0, Math.min(1, span / diag));
      targetDist = fullArenaDist * (0.95 + (1.08 - 0.95) * spanNorm);
    }

    targetDist = Math.max(18, Math.min(80, targetDist));

    if (!this.hasInitializedPose) {
      this.currentFocus.set(focusX, 0, focusZ);
      this.currentDistance = targetDist;
      this.hasInitializedPose = true;
    } else {
      const fLerp = Math.min(1, unscaledDt * 5);
      const dLerp = Math.min(1, unscaledDt * 4);
      this.currentFocus.x += (focusX - this.currentFocus.x) * fLerp;
      this.currentFocus.z += (focusZ - this.currentFocus.z) * fLerp;
      this.currentDistance += (targetDist - this.currentDistance) * dLerp;
    }

    // Camera sits at +Z, elevated by sin(tilt), looking toward currentFocus (-Z = up on screen)
    const offsetY = Math.sin(tiltRad) * this.currentDistance;
    const offsetZ = Math.cos(tiltRad) * this.currentDistance;

    let sx = 0;
    let sy = 0;
    let sz = 0;
    if (this.shakeRemaining > 0) {
      this.shakeRemaining -= unscaledDt;
      sx = (Math.random() * 2 - 1) * this.shakeMagnitude;
      sy = (Math.random() * 2 - 1) * this.shakeMagnitude;
      sz = (Math.random() * 2 - 1) * this.shakeMagnitude * 0.4;
      if (this.shakeRemaining <= 0) this.shakeMagnitude = 0;
    }

    this.camera.position.set(
      this.currentFocus.x + sx,
      this.currentFocus.y + offsetY + sy,
      this.currentFocus.z + offsetZ + sz
    );
    this.camera.lookAt(this.currentFocus);
  }
}

export const CameraRig = new CameraRigImpl();
