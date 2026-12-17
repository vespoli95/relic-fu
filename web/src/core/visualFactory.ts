import * as THREE from 'three';

export type PrimitiveKind = 'cube' | 'sphere' | 'cylinder' | 'capsule' | 'cone';

export interface RgbaColor {
  r: number;
  g: number;
  b: number;
  a?: number;
}

const DEG_TO_RAD = Math.PI / 180;

/**
 * Applies Unity-style Euler angles (YXZ intrinsic order) in degrees to a Three.js Object3D.
 */
export function setUnityEuler(obj: THREE.Object3D, degX: number, degY: number, degZ: number): void {
  obj.rotation.order = 'YXZ';
  obj.rotation.set(degX * DEG_TO_RAD, degY * DEG_TO_RAD, degZ * DEG_TO_RAD);
}

export function rgb(r: number, g: number, b: number, a = 1): RgbaColor {
  return { r, g, b, a };
}

export function toThreeColor(c: RgbaColor): THREE.Color {
  return new THREE.Color(c.r, c.g, c.b);
}

export function toCssRgba(c: RgbaColor, alphaOverride?: number): string {
  const r = Math.round(Math.max(0, Math.min(1, c.r)) * 255);
  const g = Math.round(Math.max(0, Math.min(1, c.g)) * 255);
  const b = Math.round(Math.max(0, Math.min(1, c.b)) * 255);
  const a = alphaOverride ?? c.a ?? 1;
  return `rgba(${r}, ${g}, ${b}, ${a.toFixed(3)})`;
}

// Shared unit geometries matching Unity's exact primitive bounds:
// Cube: 1x1x1, Sphere: diameter 1, Cylinder: height 2 diameter 1, Capsule: height 2 diameter 1.
const sharedGeometries: Record<PrimitiveKind, THREE.BufferGeometry> = {
  cube: new THREE.BoxGeometry(1, 1, 1),
  sphere: new THREE.SphereGeometry(0.5, 16, 12),
  cylinder: new THREE.CylinderGeometry(0.5, 0.5, 2, 20),
  capsule: new THREE.CapsuleGeometry(0.5, 1, 8, 16),
  cone: new THREE.ConeGeometry(0.5, 1, 12),
};

const litMaterialCache = new Map<string, THREE.MeshStandardMaterial>();

export interface TransientEffect {
  update(dt: number, unscaledDt: number): boolean; // returns false when expired
  dispose(): void;
}

class BurstEffect implements TransientEffect {
  private readonly mesh: THREE.InstancedMesh;
  private readonly velocities: THREE.Vector3[] = [];
  private readonly spin = new THREE.Euler();
  private readonly size = new THREE.Vector3();
  private readonly transform = new THREE.Matrix4();
  private elapsed = 0;
  private lifetime: number;
  private baseScale: number;

  constructor(
    scene: THREE.Scene,
    pos: THREE.Vector3,
    color: RgbaColor,
    count: number,
    speed: number,
    lifetime: number,
    scale: number
  ) {
    this.lifetime = Math.max(0.08, lifetime);
    this.baseScale = scale;

    const emission: RgbaColor = { r: color.r * 1.4, g: color.g * 1.4, b: color.b * 1.4 };
    const mat = VisualFactory.createLitMaterial(color, 0.1, 0.6, emission);

    this.mesh = new THREE.InstancedMesh(sharedGeometries.cube, mat, count);
    this.mesh.name = 'Burst';
    this.mesh.position.copy(pos);
    this.mesh.receiveShadow = true;
    this.mesh.frustumCulled = false; // Shards move beyond the initial bounds.
    this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    this.transform.makeScale(scale, scale, scale);
    for (let i = 0; i < count; i++) {
      this.mesh.setMatrixAt(i, this.transform);
      const angle = (i / count) * Math.PI * 2 + (Math.random() * 0.6 - 0.3);
      const spd = speed * (0.65 + Math.random() * 0.6);
      const vy = (0.3 + Math.random() * 0.8) * spd;
      this.velocities.push(new THREE.Vector3(Math.cos(angle) * spd, vy, Math.sin(angle) * spd));
    }
    scene.add(this.mesh);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    if (this.elapsed >= this.lifetime) return false;
    const t = this.elapsed / this.lifetime;
    const size = this.baseScale + (0.01 - this.baseScale) * t;
    // Every shard shares its spin and scale. Only translation varies per instance.
    this.transform.makeRotationFromEuler(this.spin.set(5.58 * this.elapsed, 8.38 * this.elapsed, 0));
    this.transform.scale(this.size.setScalar(size));
    const matrices = this.mesh.instanceMatrix.array;
    for (let i = 0; i < this.velocities.length; i++) {
      const v = this.velocities[i];
      v.y -= 14 * dt;
      const offset = i * 16 + 12;
      this.transform.setPosition(matrices[offset] + v.x * dt, matrices[offset + 1] + v.y * dt,
        matrices[offset + 2] + v.z * dt);
      this.mesh.setMatrixAt(i, this.transform);
    }
    this.mesh.instanceMatrix.needsUpdate = true;
    return true;
  }

  dispose(): void {
    this.mesh.removeFromParent();
    this.mesh.dispose();
  }
}

class RingPulseEffect implements TransientEffect {
  private mesh: THREE.Mesh;
  private mat: THREE.MeshBasicMaterial;
  private baseAlpha: number;
  private startR: number;
  private endR: number;
  private duration: number;
  private elapsed = 0;

  constructor(
    scene: THREE.Scene,
    pos: THREE.Vector3,
    color: RgbaColor,
    startRadius: number,
    endRadius: number,
    duration: number
  ) {
    this.baseAlpha = color.a ?? 0.8;
    this.startR = startRadius;
    this.endR = endRadius;
    this.duration = Math.max(0.08, duration);
    this.mat = VisualFactory.createTransparentMaterial(color);

    this.mesh = new THREE.Mesh(sharedGeometries.cylinder, this.mat);
    this.mesh.position.set(pos.x, 0.08, pos.z);
    this.mesh.scale.set(startRadius * 2, 0.04, startRadius * 2);
    scene.add(this.mesh);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    const ease = 1 - (1 - t) * (1 - t);
    const r = this.startR + (this.endR - this.startR) * ease;
    this.mesh.scale.set(r * 2, 0.04, r * 2);
    this.mat.opacity = this.baseAlpha * (1 - t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.mesh.parent?.remove(this.mesh);
    this.mat.dispose();
  }
}

class VisualFactoryImpl {
  private scene: THREE.Scene | null = null;
  private transientEffects: TransientEffect[] = [];

  attachScene(scene: THREE.Scene): void {
    this.scene = scene;
  }

  getGeometry(kind: PrimitiveKind): THREE.BufferGeometry {
    return sharedGeometries[kind];
  }

  createLitMaterial(
    color: RgbaColor,
    metallic = 0.15,
    smoothness = 0.45,
    emission?: RgbaColor
  ): THREE.MeshStandardMaterial {
    const emKey = emission
      ? `${emission.r.toFixed(2)}_${emission.g.toFixed(2)}_${emission.b.toFixed(2)}`
      : 'none';
    const key = `lit_${color.r.toFixed(2)}_${color.g.toFixed(2)}_${color.b.toFixed(2)}_${(color.a ?? 1).toFixed(2)}_${metallic.toFixed(2)}_${smoothness.toFixed(2)}_${emKey}`;

    const cached = litMaterialCache.get(key);
    if (cached) return cached;

    const mat = this.createUniqueLitMaterial(color, metallic, smoothness, emission);
    litMaterialCache.set(key, mat);
    return mat;
  }

  createUniqueLitMaterial(
    color: RgbaColor,
    metallic = 0.15,
    smoothness = 0.45,
    emission?: RgbaColor
  ): THREE.MeshStandardMaterial {
    const mat = new THREE.MeshStandardMaterial({
      color: new THREE.Color(color.r, color.g, color.b),
      metalness: Math.max(0, Math.min(1, metallic)),
      roughness: Math.max(0.06, Math.min(1, 1 - smoothness)),
    });
    if (emission) {
      const peak = Math.max(emission.r, emission.g, emission.b, 0.001);
      if (peak > 1) {
        mat.emissive = new THREE.Color(emission.r / peak, emission.g / peak, emission.b / peak);
        mat.emissiveIntensity = Math.min(1.6, peak * 0.65);
      } else {
        mat.emissive = new THREE.Color(emission.r, emission.g, emission.b);
        mat.emissiveIntensity = 0.65;
      }
    }
    return mat;
  }

  createTransparentMaterial(color: RgbaColor): THREE.MeshBasicMaterial {
    return new THREE.MeshBasicMaterial({
      color: new THREE.Color(color.r, color.g, color.b),
      transparent: true,
      opacity: color.a ?? 0.6,
      depthWrite: false,
      side: THREE.DoubleSide,
    });
  }

  createPrimitiveVisual(
    kind: PrimitiveKind,
    parent: THREE.Object3D | null,
    name: string,
    localPos: [number, number, number],
    localScale: [number, number, number],
    mat: THREE.Material,
    castShadows = true
  ): THREE.Mesh {
    const mesh = new THREE.Mesh(sharedGeometries[kind], mat);
    mesh.name = name;
    mesh.position.set(localPos[0], localPos[1], localPos[2]);
    mesh.scale.set(localScale[0], localScale[1], localScale[2]);
    const isTransparent = (mat as THREE.Material).transparent;
    mesh.castShadow = castShadows && !isTransparent;
    mesh.receiveShadow = !isTransparent;
    if (parent) parent.add(mesh);
    return mesh;
  }

  registerEffect(effect: TransientEffect): void {
    this.transientEffects.push(effect);
  }

  spawnBurst(
    pos: THREE.Vector3,
    color: RgbaColor,
    count = 10,
    speed = 7,
    lifetime = 0.35,
    scale = 0.22
  ): void {
    if (!this.scene) return;
    this.transientEffects.push(
      new BurstEffect(this.scene, pos, color, count, speed, lifetime, scale)
    );
  }

  spawnRingPulse(
    pos: THREE.Vector3,
    color: RgbaColor,
    startRadius: number,
    endRadius: number,
    duration: number
  ): void {
    if (!this.scene) return;
    this.transientEffects.push(
      new RingPulseEffect(this.scene, pos, color, startRadius, endRadius, duration)
    );
  }

  updateEffects(dt: number, unscaledDt: number): void {
    for (let i = this.transientEffects.length - 1; i >= 0; i--) {
      const alive = this.transientEffects[i].update(dt, unscaledDt);
      if (!alive) {
        this.transientEffects[i].dispose();
        this.transientEffects.splice(i, 1);
      }
    }
  }

  clearTransientEffects(): void {
    for (const fx of this.transientEffects) {
      fx.dispose();
    }
    this.transientEffects = [];
  }
}

export const VisualFactory = new VisualFactoryImpl();
