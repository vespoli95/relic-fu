import * as THREE from 'three';
import {
  rgb,
  RgbaColor,
  setUnityEuler,
  TransientEffect,
  VisualFactory,
} from '../core/visualFactory';

export interface OrbitRigHandle {
  root: THREE.Group;
  update(unscaledDt: number, elapsedUnscaled: number): void;
}

class SoulBlinkTetherEffect implements TransientEffect {
  private root = new THREE.Group();
  private beam: THREE.Mesh | null = null;
  private mats: THREE.MeshBasicMaterial[] = [];
  private elapsed = 0;
  private readonly duration = 0.48;

  constructor(scene: THREE.Scene, start: THREE.Vector3, end: THREE.Vector3, scale: number) {
    const pA = new THREE.Vector3(start.x, 0.65 * scale, start.z);
    const pB = new THREE.Vector3(end.x, 0.65 * scale, end.z);
    const diff = new THREE.Vector3().subVectors(pB, pA);
    const dist = diff.length();

    const beamMat = VisualFactory.createTransparentMaterial(rgb(0.68, 0.34, 1.0, 0.82));
    const coreMat = VisualFactory.createTransparentMaterial(rgb(0.88, 0.72, 1.0, 0.9));
    this.mats.push(beamMat, coreMat);

    if (dist > 0.1) {
      const mid = new THREE.Vector3().addVectors(pA, pB).multiplyScalar(0.5);
      const beamObj = VisualFactory.createPrimitiveVisual(
        'cube',
        this.root,
        'SoulBeam',
        [mid.x, mid.y, mid.z],
        [0.32 * scale, 0.14 * scale, dist],
        beamMat,
        false
      );
      const dir = diff.clone().normalize();
      beamObj.rotation.order = 'YXZ';
      beamObj.rotation.y = Math.atan2(dir.x, dir.z);
      this.beam = beamObj;

      VisualFactory.createPrimitiveVisual(
        'cube',
        beamObj,
        'SoulBeamCore',
        [0, 0, 0],
        [0.45, 0.55, 1.0],
        coreMat,
        false
      );

      const wisps = Math.max(3, Math.min(8, Math.round(dist * 1.1)));
      for (let i = 1; i < wisps; i++) {
        const frac = i / wisps;
        const wx = pA.x + (pB.x - pA.x) * frac + (Math.random() * 0.44 - 0.22);
        const wy = pA.y + (pB.y - pA.y) * frac + (Math.random() * 0.35 - 0.1);
        const wz = pA.z + (pB.z - pA.z) * frac + (Math.random() * 0.44 - 0.22);
        VisualFactory.createPrimitiveVisual(
          'sphere',
          this.root,
          `Wisp_${i}`,
          [wx, wy, wz],
          [0.28 * scale, 0.28 * scale, 0.28 * scale],
          coreMat,
          false
        );
      }
    }

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'ArrivalPillar',
      [end.x, 0.9 * scale, end.z],
      [1.1 * scale, 0.95 * scale, 1.1 * scale],
      beamMat,
      false
    );

    scene.add(this.root);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    if (this.beam) {
      const lerpAmt = Math.min(1, dt * 9);
      this.beam.scale.x += (0.02 - this.beam.scale.x) * lerpAmt;
    }
    const alpha = 0.85 * (1 - t);
    for (const m of this.mats) {
      m.opacity = alpha;
    }
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    for (const m of this.mats) m.dispose();
  }
}

class CinderNovaEffect implements TransientEffect {
  private root = new THREE.Group();
  private flames: THREE.Mesh[] = [];
  private dirs: THREE.Vector3[] = [];
  private mats: THREE.MeshBasicMaterial[] = [];
  private core: THREE.Mesh;
  private blastDome: THREE.Mesh;
  private radius: number;
  private elapsed = 0;
  private readonly duration = 0.62;

  constructor(scene: THREE.Scene, center: THREE.Vector3, radius: number) {
    this.radius = Math.max(1.0, radius);
    this.root.position.set(center.x, 0, center.z);

    const coreMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.94, 0.5, 0.92));
    const flameMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.4, 0.08, 0.88));
    const scorchMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.28, 0.04, 0.62));
    const domeMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.62, 0.14, 0.42));
    this.mats.push(coreMat, flameMat, scorchMat, domeMat);

    this.core = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.root,
      'NovaCore',
      [0, 0.55, 0],
      [0.9, 0.9, 0.9],
      coreMat,
      false
    );
    this.blastDome = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.root,
      'NovaBlastDome',
      [0, 0.25, 0],
      [1.0, 0.65, 1.0],
      domeMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'ScorchZone',
      [0, 0.06, 0],
      [this.radius * 2.04, 0.05, this.radius * 2.04],
      scorchMat,
      false
    );

    const flameCount = 16;
    for (let i = 0; i < flameCount; i++) {
      const a = (i / flameCount) * Math.PI * 2;
      const dir = new THREE.Vector3(Math.cos(a), 0, Math.sin(a));
      const pillar = VisualFactory.createPrimitiveVisual(
        'cube',
        this.root,
        `FlameTongue_${i}`,
        [dir.x * (this.radius * 0.3), 0.55, dir.z * (this.radius * 0.3)],
        [0.44, 1.35, 0.44],
        i % 2 === 0 ? flameMat : coreMat,
        false
      );
      setUnityEuler(pillar, 22, (a * 180) / Math.PI, 0);
      this.flames.push(pillar);
      this.dirs.push(dir);
    }

    scene.add(this.root);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    const easeOut = 1 - (1 - t) * (1 - t);

    const cs = (0.9 + (this.radius * 1.25 - 0.9) * easeOut) * (1 - t * 0.55);
    this.core.scale.set(cs, cs * 0.72, cs);
    const ds = 0.8 + (this.radius * 2.0 - 0.8) * easeOut;
    this.blastDome.scale.set(ds, ds * 0.48, ds);

    const dist = this.radius * 0.22 + (this.radius * 1.0 - this.radius * 0.22) * easeOut;
    const height = Math.sin(t * Math.PI) * 1.85 + 0.2;
    for (let i = 0; i < this.flames.length; i++) {
      const f = this.flames[i];
      const d = this.dirs[i];
      f.position.set(d.x * dist, height * 0.5, d.z * dist);
      f.scale.set(0.42 * (1 - t * 0.42), height, 0.42 * (1 - t * 0.42));
    }

    const startAlphas = [0.92, 0.88, 0.62, 0.42];
    for (let i = 0; i < this.mats.length; i++) {
      this.mats[i].opacity = startAlphas[i] * (1 - t * t);
    }

    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    for (const m of this.mats) m.dispose();
  }
}

class AegisShockwaveEffect implements TransientEffect {
  private root = new THREE.Group();
  private dome: THREE.Mesh;
  private ring: THREE.Mesh;
  private pillar: THREE.Mesh;
  private mats: THREE.MeshBasicMaterial[] = [];
  private radius: number;
  private elapsed = 0;
  private readonly duration = 0.52;

  constructor(scene: THREE.Scene, center: THREE.Vector3, radius: number) {
    this.radius = Math.max(1.5, radius);
    this.root.position.set(center.x, center.y, center.z);

    const goldMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.88, 0.28, 0.52));
    const ringMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.96, 0.65, 0.88));
    const beamMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.94, 0.55, 0.72));
    this.mats.push(goldMat, ringMat, beamMat);

    this.dome = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.root,
      'AegisBlastDome',
      [0, 0.35, 0],
      [1, 0.6, 1],
      goldMat,
      false
    );
    this.ring = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'AegisRuneRing',
      [0, 0.06, 0],
      [1, 0.05, 1],
      ringMat,
      false
    );
    this.pillar = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.root,
      'AegisLightPillar',
      [0, 1.8, 0],
      [1.2, 3.6, 1.2],
      beamMat,
      false
    );
    scene.add(this.root);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    const ease = 1 - (1 - t) * (1 - t);

    const s = 0.6 + (this.radius * 2.0 - 0.6) * ease;
    this.dome.scale.set(s, s * 0.45, s);
    this.ring.scale.set(s, 0.05, s);
    this.pillar.scale.set(1.2 * (1 - t * 0.6), 3.6 * (1 + t * 0.5), 1.2 * (1 - t * 0.6));

    this.mats[0].opacity = 0.52 * (1 - t * t);
    this.mats[1].opacity = 0.88 * (1 - t);
    this.mats[2].opacity = 0.72 * (1 - t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    for (const m of this.mats) m.dispose();
  }
}

class VolleyArcFlashEffect implements TransientEffect {
  private root = new THREE.Group();
  private rays: THREE.Mesh[] = [];
  private mats: THREE.MeshBasicMaterial[] = [];
  private elapsed = 0;
  private readonly duration = 0.34;

  constructor(scene: THREE.Scene, origin: THREE.Vector3, fwd: THREE.Vector3) {
    this.root.position.set(origin.x, origin.y, origin.z);
    const mat = VisualFactory.createTransparentMaterial(rgb(0.56, 1.0, 0.46, 0.85));
    this.mats.push(mat);

    const baseYaw = Math.atan2(fwd.x, fwd.z);
    for (const deg of [-24, -12, 0, 12, 24]) {
      const rad = baseYaw + (deg * Math.PI) / 180;
      const dx = Math.sin(rad);
      const dz = Math.cos(rad);
      const ray = VisualFactory.createPrimitiveVisual(
        'cube',
        this.root,
        `VolleyRay_${deg}`,
        [dx * 1.4, 0, dz * 1.4],
        [0.14, 0.08, 2.8],
        mat,
        false
      );
      ray.rotation.y = rad;
      this.rays.push(ray);
    }
    scene.add(this.root);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    for (const r of this.rays) {
      r.scale.set(0.14 * (1 - t * 0.6), 0.08, 2.8 * (1 + t * 0.5));
    }
    this.mats[0].opacity = 0.85 * (1 - t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    for (const m of this.mats) m.dispose();
  }
}

class PhantomSlashTrailEffect implements TransientEffect {
  private root = new THREE.Group();
  private ribbon: THREE.Mesh;
  private mats: THREE.MeshBasicMaterial[] = [];
  private elapsed = 0;
  private readonly duration = 0.44;

  constructor(scene: THREE.Scene, start: THREE.Vector3, end: THREE.Vector3, scale: number) {
    const pA = new THREE.Vector3(start.x, 0.72 * scale, start.z);
    const pB = new THREE.Vector3(end.x, 0.72 * scale, end.z);
    const diff = new THREE.Vector3().subVectors(pB, pA);
    const dist = Math.max(0.8, diff.length());
    const mid = new THREE.Vector3().addVectors(pA, pB).multiplyScalar(0.5);

    const trailMat = VisualFactory.createTransparentMaterial(rgb(0.32, 0.96, 1.0, 0.86));
    const coreMat = VisualFactory.createTransparentMaterial(rgb(0.88, 1.0, 1.0, 0.94));
    this.mats.push(trailMat, coreMat);

    this.ribbon = VisualFactory.createPrimitiveVisual(
      'cube',
      this.root,
      'PhantomTrail',
      [mid.x, mid.y, mid.z],
      [0.52 * scale, 0.16 * scale, dist],
      trailMat,
      false
    );
    const dir = diff.clone().normalize();
    this.ribbon.rotation.order = 'YXZ';
    this.ribbon.rotation.y = Math.atan2(dir.x, dir.z);

    // X-slash accent at destination
    for (const tilt of [-38, 38]) {
      const slash = VisualFactory.createPrimitiveVisual(
        'cube',
        this.root,
        `PhantomX_${tilt}`,
        [pB.x, pB.y + 0.1, pB.z],
        [1.9 * scale, 0.14 * scale, 0.22 * scale],
        coreMat,
        false
      );
      slash.rotation.order = 'YXZ';
      slash.rotation.y = this.ribbon.rotation.y;
      slash.rotation.z = (tilt * Math.PI) / 180;
    }

    scene.add(this.root);
  }

  update(dt: number): boolean {
    this.elapsed += dt;
    const t = Math.min(1, Math.max(0, this.elapsed / this.duration));
    this.ribbon.scale.x *= 1 - Math.min(0.8, dt * 3.5);
    this.mats[0].opacity = 0.86 * (1 - t);
    this.mats[1].opacity = 0.94 * (1 - t * t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.root.parent?.remove(this.root);
    for (const m of this.mats) m.dispose();
  }
}

export const AbilityVisuals = {
  createAegisWardRig(parent: THREE.Object3D): OrbitRigHandle {
    const root = new THREE.Group();
    root.name = 'AegisWardRig';
    parent.add(root);

    const gold = rgb(1.0, 0.84, 0.25);
    const warmWhite = rgb(1.0, 0.96, 0.72);
    const shieldMat = VisualFactory.createLitMaterial(
      gold,
      0.55,
      0.8,
      rgb(gold.r * 0.85, gold.g * 0.85, gold.b * 0.85)
    );
    const trimMat = VisualFactory.createLitMaterial(
      warmWhite,
      0.3,
      0.9,
      rgb(warmWhite.r * 1.1, warmWhite.g * 1.1, warmWhite.b * 1.1)
    );
    const domeMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.85, 0.28, 0.16));
    const ringMat = VisualFactory.createTransparentMaterial(rgb(1.0, 0.88, 0.35, 0.55));

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'WardSigilOuter',
      [0, 0.05, 0],
      [2.35, 0.03, 2.35],
      ringMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'sphere',
      root,
      'WardDome',
      [0, 0.9, 0],
      [2.0, 2.0, 2.0],
      domeMat,
      false
    );

    const orbit = new THREE.Group();
    orbit.name = 'ShieldOrbit';
    orbit.position.set(0, 0.95, 0);
    root.add(orbit);
    const baseY = 0.95;

    for (let i = 0; i < 4; i++) {
      const holder = new THREE.Group();
      setUnityEuler(holder, 0, i * 90, 0);
      orbit.add(holder);

      const plate = VisualFactory.createPrimitiveVisual(
        'cube',
        holder,
        'ShieldPlate',
        [0, 0, 1.12],
        [0.58, 0.82, 0.08],
        shieldMat,
        false
      );
      setUnityEuler(plate, -10, 0, 0);
      VisualFactory.createPrimitiveVisual(
        'cube',
        plate,
        'CrestV',
        [0, 0, 0.55],
        [0.18, 0.72, 0.45],
        trimMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        plate,
        'CrestH',
        [0, 0.14, 0.55],
        [0.62, 0.18, 0.45],
        trimMat,
        false
      );
    }

    return {
      root,
      update(unscaledDt: number, elapsedUnscaled: number): void {
        orbit.rotation.y += ((135 * Math.PI) / 180) * unscaledDt;
        orbit.position.y = baseY + Math.sin(elapsedUnscaled * 5) * 0.07;
      },
    };
  },

  createShadowMistRig(parent: THREE.Object3D): OrbitRigHandle {
    const root = new THREE.Group();
    root.name = 'ShadowMistRig';
    parent.add(root);

    const mistMat = VisualFactory.createTransparentMaterial(rgb(0.32, 0.88, 1.0, 0.34));
    const darkMistMat = VisualFactory.createTransparentMaterial(rgb(0.14, 0.36, 0.62, 0.3));

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'MistFloor',
      [0, 0.05, 0],
      [2.2, 0.04, 2.2],
      darkMistMat,
      false
    );

    const orbit = new THREE.Group();
    orbit.name = 'MistOrbit';
    orbit.position.set(0, 0.75, 0);
    root.add(orbit);
    const baseY = 0.75;

    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * Math.PI * 2;
      const r = 0.78 + (i % 2) * 0.22;
      const y = ((i % 3) - 1) * 0.28;
      const puff = VisualFactory.createPrimitiveVisual(
        'sphere',
        orbit,
        `MistWisp_${i}`,
        [Math.cos(a) * r, y, Math.sin(a) * r],
        [0.46, 0.3, 0.46],
        i % 2 === 0 ? mistMat : darkMistMat,
        false
      );
      setUnityEuler(puff, 0, (a * 180) / Math.PI, 0);
    }

    return {
      root,
      update(unscaledDt: number, elapsedUnscaled: number): void {
        orbit.rotation.y += ((210 * Math.PI) / 180) * unscaledDt;
        orbit.position.y = baseY + Math.sin(elapsedUnscaled * 7) * 0.1;
      },
    };
  },

  createMouseReticle(scene: THREE.Scene, accentColor: RgbaColor): OrbitRigHandle {
    const root = new THREE.Group();
    root.name = 'PC_AimReticle';

    const ringMat = VisualFactory.createTransparentMaterial(
      rgb(accentColor.r, accentColor.g, accentColor.b, 0.75)
    );
    const dotMat = VisualFactory.createLitMaterial(
      rgb(1, 1, 1),
      0.1,
      0.9,
      rgb(accentColor.r * 1.4, accentColor.g * 1.4, accentColor.b * 1.4)
    );

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'CenterDot',
      [0, 0.06, 0],
      [0.22, 0.025, 0.22],
      dotMat,
      false
    );

    const ticks = new THREE.Group();
    ticks.name = 'ReticleTicks';
    ticks.position.set(0, 0.055, 0);
    root.add(ticks);

    for (let i = 0; i < 4; i++) {
      const arm = new THREE.Group();
      setUnityEuler(arm, 0, i * 90, 0);
      ticks.add(arm);
      VisualFactory.createPrimitiveVisual(
        'cube',
        arm,
        'Bar',
        [0, 0, 0.44],
        [0.08, 0.025, 0.26],
        ringMat,
        false
      );
    }

    root.visible = false;
    scene.add(root);

    return {
      root,
      update(unscaledDt: number): void {
        ticks.rotation.y += ((65 * Math.PI) / 180) * unscaledDt;
      },
    };
  },

  spawnSoulBlinkTether(
    scene: THREE.Scene,
    start: THREE.Vector3,
    end: THREE.Vector3,
    scale = 1
  ): void {
    VisualFactory.registerEffect(new SoulBlinkTetherEffect(scene, start, end, scale));
  },

  spawnCinderNovaBurst(scene: THREE.Scene, center: THREE.Vector3, radius: number): void {
    VisualFactory.registerEffect(new CinderNovaEffect(scene, center, radius));
  },

  spawnAegisShockwave(scene: THREE.Scene, center: THREE.Vector3, radius: number): void {
    VisualFactory.registerEffect(new AegisShockwaveEffect(scene, center, radius));
  },

  spawnVolleyArcFlash(scene: THREE.Scene, origin: THREE.Vector3, fwd: THREE.Vector3): void {
    VisualFactory.registerEffect(new VolleyArcFlashEffect(scene, origin, fwd));
  },

  spawnPhantomSlashTrail(
    scene: THREE.Scene,
    start: THREE.Vector3,
    end: THREE.Vector3,
    scale = 1
  ): void {
    VisualFactory.registerEffect(new PhantomSlashTrailEffect(scene, start, end, scale));
  },
};
