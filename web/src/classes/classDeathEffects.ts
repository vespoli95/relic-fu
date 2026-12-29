import * as THREE from 'three';
import { ClassId } from '../config/types';
import {
  rgb,
  RgbaColor,
  setUnityEuler,
  TransientEffect,
  VisualFactory,
} from '../core/visualFactory';
import { ClassDefinition } from './classCatalog';

interface PhysicsProp {
  obj: THREE.Object3D;
  vx: number;
  vy: number;
  vz: number;
  rx: number;
  ry: number;
  rz: number;
  gravity: number;
  bounce: number;
  floorY: number;
  stickOnLand?: boolean;
  landPitchDeg?: number;
  landRollDeg?: number;
  floatFlutter?: boolean;
  flutterPhase?: number;
  landed: boolean;
  onLand?: (pos: THREE.Vector3) => void;
}

class BouncingPropsEffect implements TransientEffect {
  private readonly group = new THREE.Group();
  private readonly props: PhysicsProp[] = [];
  private readonly ownedMats: THREE.Material[] = [];
  private elapsed = 0;
  private readonly lifetime: number;

  constructor(scene: THREE.Scene, origin: THREE.Vector3, lifetime = 3.2) {
    this.lifetime = lifetime;
    this.group.position.set(origin.x, 0, origin.z);
    scene.add(this.group);
  }

  trackMat<T extends THREE.Material>(m: T): T {
    this.ownedMats.push(m);
    return m;
  }

  addProp(prop: Omit<PhysicsProp, 'landed'>): void {
    this.group.add(prop.obj);
    this.props.push({
      ...prop, landed: false,
      vx: prop.vx * 0.6, vy: prop.vy * 0.65, vz: prop.vz * 0.6,
      rx: prop.rx * 0.6, ry: prop.ry * 0.6, rz: prop.rz * 0.6,
    });
  }

  update(dt: number, unscaledDt: number): boolean {
    // Keep dramatic motion readable even during final-kill slow-mo
    const step = Math.max(dt, unscaledDt * 0.28);
    this.elapsed += step;

    const fadeStart = this.lifetime - 0.55;
    const shrink =
      this.elapsed > fadeStart
        ? Math.max(0.01, 1 - (this.elapsed - fadeStart) / 0.55)
        : 1;

    for (const p of this.props) {
      if (!p.landed) {
        if (p.floatFlutter && p.vy < 0) {
          // Parachute/leaf gentle descent!
          p.vy = Math.max(-1.65, p.vy - p.gravity * 0.22 * step);
          const ph = (p.flutterPhase ?? 0) + this.elapsed * 5.2;
          p.obj.position.x += (p.vx + Math.sin(ph) * 1.15) * step;
          p.obj.position.z += (p.vz + Math.cos(ph * 0.8) * 0.85) * step;
          p.obj.position.y += p.vy * step;
          p.obj.rotation.z = Math.sin(ph) * 0.45;
          p.obj.rotation.x = Math.cos(ph * 0.7) * 0.3;
          p.obj.rotation.y += p.ry * 0.35 * step;
        } else {
          p.vy -= p.gravity * step;
          p.obj.position.x += p.vx * step;
          p.obj.position.y += p.vy * step;
          p.obj.position.z += p.vz * step;
          p.obj.rotation.x += p.rx * step;
          p.obj.rotation.y += p.ry * step;
          p.obj.rotation.z += p.rz * step;
        }

        if (p.obj.position.y <= p.floorY) {
          p.obj.position.y = p.floorY;
          if (p.stickOnLand) {
            p.landed = true;
            p.vx = 0;
            p.vy = 0;
            p.vz = 0;
            if (p.landPitchDeg !== undefined || p.landRollDeg !== undefined) {
              setUnityEuler(
                p.obj,
                p.landPitchDeg ?? 0,
                (p.obj.rotation.y * 180) / Math.PI,
                p.landRollDeg ?? 0
              );
            }
            p.onLand?.(
              new THREE.Vector3(
                this.group.position.x + p.obj.position.x,
                p.floorY,
                this.group.position.z + p.obj.position.z
              )
            );
          } else if (Math.abs(p.vy) > 1.4 && p.bounce > 0.05) {
            p.vy = -p.vy * p.bounce;
            p.vx *= 0.62;
            p.vz *= 0.62;
            p.rx *= 0.65;
            p.ry *= 0.65;
            p.rz *= 0.65;
          } else {
            p.landed = true;
            p.vx = 0;
            p.vy = 0;
            p.vz = 0;
            if (p.floatFlutter) {
              p.obj.rotation.x = 0.08;
              p.obj.rotation.z = 0.05;
            }
          }
        }
      }

      if (shrink < 0.999) {
        p.obj.scale.multiplyScalar(Math.pow(shrink, step * 5));
      }
    }

    return this.elapsed < this.lifetime;
  }

  dispose(): void {
    this.group.parent?.remove(this.group);
    for (const m of this.ownedMats) m.dispose();
  }
}

class LightPillarEffect implements TransientEffect {
  private readonly group = new THREE.Group();
  private readonly outerMesh: THREE.Mesh;
  private readonly coreMesh: THREE.Mesh;
  private readonly outerMat: THREE.MeshBasicMaterial;
  private readonly coreMat: THREE.MeshBasicMaterial;
  private elapsed = 0;
  private readonly duration: number;

  constructor(scene: THREE.Scene, pos: THREE.Vector3, color: RgbaColor, duration = 1.05) {
    this.duration = duration;
    this.group.position.copy(pos);
    this.group.scale.setScalar(0.45);

    this.outerMat = VisualFactory.createTransparentMaterial(rgb(color.r, color.g, color.b, 0.55));
    this.coreMat = VisualFactory.createTransparentMaterial(rgb(1, 0.98, 0.85, 0.85));

    this.outerMesh = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.group,
      'LightPillarOuter',
      [0, 6.5, 0],
      [1.8, 6.5, 1.8],
      this.outerMat,
      false
    );
    this.coreMesh = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.group,
      'LightPillarCore',
      [0, 6.5, 0],
      [0.72, 6.5, 0.72],
      this.coreMat,
      false
    );

    scene.add(this.group);
  }

  update(dt: number, unscaledDt: number): boolean {
    const step = Math.max(dt, unscaledDt * 0.35);
    this.elapsed += step;
    const t = Math.min(1, this.elapsed / this.duration);
    const widthPulse = t < 0.14 ? t / 0.14 : 1 - ((t - 0.14) / 0.86) * 0.82;
    this.outerMesh.scale.set(2.2 * widthPulse, 7.2, 2.2 * widthPulse);
    this.coreMesh.scale.set(0.95 * widthPulse, 7.2, 0.95 * widthPulse);
    this.outerMat.opacity = 0.58 * (1 - t);
    this.coreMat.opacity = 0.88 * Math.pow(1 - t, 1.2);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.group.parent?.remove(this.group);
    this.outerMat.dispose();
    this.coreMat.dispose();
  }
}

class WraithAscentEffect implements TransientEffect {
  private readonly group = new THREE.Group();
  private readonly core: THREE.Mesh;
  private readonly ribbons: THREE.Mesh[] = [];
  private readonly mats: THREE.MeshBasicMaterial[] = [];
  private elapsed = 0;
  private readonly duration = 1.45;
  private readonly baseY: number;

  constructor(scene: THREE.Scene, pos: THREE.Vector3) {
    this.baseY = pos.y + 0.9;
    this.group.position.set(pos.x, this.baseY, pos.z);

    const coreMat = VisualFactory.createTransparentMaterial(rgb(0.84, 0.58, 1.0, 0.92));
    const ribMat = VisualFactory.createTransparentMaterial(rgb(0.56, 0.22, 0.98, 0.68));
    this.mats.push(coreMat, ribMat);

    this.core = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.group,
      'WraithCore',
      [0, 0, 0],
      [0.72, 1.05, 0.72],
      coreMat,
      false
    );

    for (let i = 0; i < 3; i++) {
      const rib = VisualFactory.createPrimitiveVisual(
        'cube',
        this.group,
        `WraithRibbon_${i}`,
        [0, -0.35, 0],
        [0.16, 1.1, 0.16],
        ribMat,
        false
      );
      this.ribbons.push(rib);
    }

    scene.add(this.group);
  }

  update(dt: number, unscaledDt: number): boolean {
    const step = Math.max(dt, unscaledDt * 0.35);
    this.elapsed += step;
    const t = Math.min(1, this.elapsed / this.duration);

    const spiralR = 0.45 * (1 - t * 0.55);
    const ang = this.elapsed * 9.5;
    this.group.position.y = this.baseY + Math.pow(t, 0.85) * 3.6;
    this.core.position.set(Math.cos(ang) * spiralR, 0, Math.sin(ang) * spiralR);
    const stretch = 1 + t * 1.4;
    const slim = Math.max(0.08, 1 - t * 0.8);
    this.core.scale.set(0.75 * slim, 1.05 * stretch, 0.75 * slim);

    for (let i = 0; i < this.ribbons.length; i++) {
      const a = ang + (i * Math.PI * 2) / this.ribbons.length;
      this.ribbons[i].position.set(
        Math.cos(a) * (spiralR + 0.25),
        -0.55 - i * 0.2,
        Math.sin(a) * (spiralR + 0.25)
      );
      this.ribbons[i].rotation.y = -a;
      this.ribbons[i].rotation.z = 0.35;
    }

    this.mats[0].opacity = 0.92 * (1 - t);
    this.mats[1].opacity = 0.68 * (1 - t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.group.parent?.remove(this.group);
    for (const m of this.mats) m.dispose();
  }
}

class SupernovaFlashEffect implements TransientEffect {
  private readonly group = new THREE.Group();
  private readonly outer: THREE.Mesh;
  private readonly inner: THREE.Mesh;
  private readonly scorch: THREE.Mesh;
  private readonly outerMat: THREE.MeshBasicMaterial;
  private readonly innerMat: THREE.MeshBasicMaterial;
  private readonly scorchMat: THREE.MeshBasicMaterial;
  private elapsed = 0;
  private readonly duration = 2.6;

  constructor(scene: THREE.Scene, pos: THREE.Vector3) {
    this.group.position.set(pos.x, pos.y, pos.z);
    this.outerMat = VisualFactory.createTransparentMaterial(rgb(1, 0.42, 0.08, 0.82));
    this.innerMat = VisualFactory.createTransparentMaterial(rgb(1, 0.95, 0.62, 0.95));
    this.scorchMat = VisualFactory.createTransparentMaterial(rgb(0.09, 0.06, 0.05, 0.68));

    this.outer = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.group,
      'NovaOuter',
      [0, 0.95, 0],
      [0.6, 0.6, 0.6],
      this.outerMat,
      false
    );
    this.inner = VisualFactory.createPrimitiveVisual(
      'sphere',
      this.group,
      'NovaInner',
      [0, 0.95, 0],
      [0.4, 0.4, 0.4],
      this.innerMat,
      false
    );
    this.scorch = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.group,
      'NovaScorch',
      [0, 0.04, 0],
      [3.4, 0.02, 3.4],
      this.scorchMat,
      false
    );

    scene.add(this.group);
  }

  update(dt: number, unscaledDt: number): boolean {
    const step = Math.max(dt, unscaledDt * 0.35);
    this.elapsed += step;

    const flashT = Math.min(1, this.elapsed / 0.5);
    const ease = 1 - Math.pow(1 - flashT, 3);
    const rOut = 0.6 + ease * 2.1;
    const rIn = 0.4 + ease * 1.3;
    this.outer.scale.set(rOut, rOut, rOut);
    this.inner.scale.set(rIn, rIn, rIn);
    this.outerMat.opacity = Math.max(0, 0.85 * (1 - flashT));
    this.innerMat.opacity = Math.max(0, 0.95 * (1 - flashT * 1.15));
    this.outer.visible = flashT < 1;
    this.inner.visible = flashT < 1;

    const scorchFade = this.elapsed > 1.8 ? Math.max(0, 1 - (this.elapsed - 1.8) / 0.8) : 1;
    this.scorchMat.opacity = 0.65 * scorchFade;
    this.scorch.scale.set(3.4, 0.02, 3.4);

    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.group.parent?.remove(this.group);
    this.outerMat.dispose();
    this.innerMat.dispose();
    this.scorchMat.dispose();
  }
}

class ShadowVortexEffect implements TransientEffect {
  private readonly group = new THREE.Group();
  private readonly orbs: { mesh: THREE.Mesh; angle: number; speed: number; lift: number }[] = [];
  private readonly mat: THREE.MeshBasicMaterial;
  private elapsed = 0;
  private readonly duration = 1.1;

  constructor(scene: THREE.Scene, pos: THREE.Vector3) {
    this.group.position.set(pos.x, pos.y + 0.5, pos.z);
    this.group.scale.setScalar(0.68);
    this.mat = VisualFactory.createTransparentMaterial(rgb(0.24, 0.88, 1.0, 0.72));

    for (let i = 0; i < 10; i++) {
      const ang = (i / 10) * Math.PI * 2;
      const mesh = VisualFactory.createPrimitiveVisual(
        'sphere',
        this.group,
        `MistOrb_${i}`,
        [0, 0, 0],
        [0.48, 0.48, 0.48],
        this.mat,
        false
      );
      this.orbs.push({
        mesh,
        angle: ang,
        speed: 4.5 + (i % 3) * 1.6,
        lift: 1.6 + (i % 4) * 0.9,
      });
    }

    scene.add(this.group);
  }

  update(dt: number, unscaledDt: number): boolean {
    const step = Math.max(dt, unscaledDt * 0.35);
    this.elapsed += step;
    const t = Math.min(1, this.elapsed / this.duration);

    for (const o of this.orbs) {
      const a = o.angle + this.elapsed * o.speed;
      const r = 0.35 + Math.pow(t, 0.7) * 2.55;
      const s = 0.52 * (1 - t * 0.75);
      o.mesh.position.set(Math.cos(a) * r, t * o.lift, Math.sin(a) * r);
      o.mesh.scale.set(s, s, s);
    }

    this.mat.opacity = 0.72 * (1 - t);
    return this.elapsed < this.duration;
  }

  dispose(): void {
    this.group.parent?.remove(this.group);
    this.mat.dispose();
  }
}

/**
 * Spawns a signature, dramatic 3D death sequence tailored specifically to each class.
 */
export function spawnClassDeathSpectacle(
  scene: THREE.Scene,
  classDef: ClassDefinition,
  pos: THREE.Vector3,
  hitDir: THREE.Vector3,
  scale = 1
): void {
  const dir = hitDir.clone();
  dir.y = 0;
  if (dir.lengthSq() < 0.01) dir.set(0, 0, 1);
  else dir.normalize();
  const side = new THREE.Vector3(-dir.z, 0, dir.x);

  const groundY = pos.y;
  const burstOrigin = new THREE.Vector3(pos.x, groundY + 0.95 * scale, pos.z);

  VisualFactory.spawnRingPulse(
    pos,
    rgb(classDef.accentColor.r, classDef.accentColor.g, classDef.accentColor.b, 0.62),
    0.3,
    1.85 * scale,
    0.32
  );

  switch (classDef.id) {
    case ClassId.Witch:
    case ClassId.Priest:
    case ClassId.Warlord:
      VisualFactory.registerEffect(new LightPillarEffect(scene, pos, classDef.accentColor, .85));
      VisualFactory.spawnBurst(burstOrigin, classDef.primaryColor, 18, 8, .48, .23);
      VisualFactory.spawnBurst(burstOrigin, classDef.accentColor, 9, 6, .62, .14);
      break;
    case ClassId.Templar: {
      // SHATTERED CRUSADE: Holy Pillar of Light + clattering Great Helm, Kite Shield & Greatsword!
      VisualFactory.registerEffect(new LightPillarEffect(scene, pos, rgb(1, 0.84, 0.3), 1.15));
      VisualFactory.spawnBurst(burstOrigin, rgb(1, 0.85, 0.3), 12, 6, 0.45, 0.18);
      VisualFactory.spawnBurst(burstOrigin, rgb(0.86, 0.9, 0.96), 7, 5, 0.4, 0.15);

      const props = new BouncingPropsEffect(scene, pos, 3.2);
      const steel = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.84, 0.88, 0.94), 0.8, 0.82));
      const gold = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.96, 0.76, 0.22), 0.75, 0.82, rgb(0.65, 0.48, 0.1)));
      const tabard = props.trackMat(VisualFactory.createUniqueLitMaterial(classDef.secondaryColor, 0.2, 0.35));

      // Great Helm popping off
      const helm = new THREE.Group();
      helm.position.set(0, groundY + 1.45 * scale, 0);
      helm.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('cube', helm, 'DHelm', [0, 0, 0], [0.54, 0.54, 0.54], steel, true);
      VisualFactory.createPrimitiveVisual('cube', helm, 'DCrown', [0, 0.25, 0], [0.58, 0.1, 0.58], gold, true);
      props.addProp({
        obj: helm,
        vx: dir.x * 4.2 + side.x * 1.4,
        vy: 8.8,
        vz: dir.z * 4.2 + side.z * 1.4,
        rx: 7.5,
        ry: 6.2,
        rz: -5.4,
        gravity: 24,
        bounce: 0.48,
        floorY: groundY + 0.26 * scale,
      });

      // Kite Shield spinning flat across the floor
      const shield = new THREE.Group();
      shield.position.set(-0.35 * scale, groundY + 0.95 * scale, 0);
      shield.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('cube', shield, 'DShield', [0, 0, 0], [0.56, 0.74, 0.11], tabard, true);
      VisualFactory.createPrimitiveVisual('cube', shield, 'DShieldRim', [0, 0, 0], [0.62, 0.8, 0.07], gold, true);
      props.addProp({
        obj: shield,
        vx: -side.x * 4.5 + dir.x * 2.1,
        vy: 6.5,
        vz: -side.z * 4.5 + dir.z * 2.1,
        rx: 9.2,
        ry: 8.5,
        rz: 4.0,
        gravity: 23,
        bounce: 0.42,
        floorY: groundY + 0.08 * scale,
      });

      // Radiant Greatsword flipping end-over-end
      const sword = new THREE.Group();
      sword.position.set(0.35 * scale, groundY + 1.05 * scale, 0);
      sword.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('cube', sword, 'DBlade', [0, 0.55, 0], [0.18, 1.2, 0.06], steel, true);
      VisualFactory.createPrimitiveVisual('cube', sword, 'DGuard', [0, 0, 0], [0.46, 0.1, 0.12], gold, true);
      props.addProp({
        obj: sword,
        vx: side.x * 3.8 + dir.x * 2.5,
        vy: 10.2,
        vz: side.z * 3.8 + dir.z * 2.5,
        rx: 12.0,
        ry: 3.4,
        rz: 5.5,
        gravity: 25,
        bounce: 0.35,
        floorY: groundY + 0.1 * scale,
      });

      VisualFactory.registerEffect(props);
      break;
    }

    case ClassId.Ranger: {
      // SCATTERED QUIVER & LEAF TEMPEST: Tumbled Longbow + 6 Flying Arrows + 16 Fluttering Emerald Leaves!
      VisualFactory.spawnBurst(burstOrigin, rgb(0.54, 0.96, 0.42), 10, 6, 0.4, 0.16);

      const props = new BouncingPropsEffect(scene, pos, 3.2);
      const wood = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.45, 0.27, 0.14), 0.1, 0.3));
      const leafMat = props.trackMat(
        VisualFactory.createUniqueLitMaterial(rgb(0.42, 0.95, 0.38), 0.15, 0.65, rgb(0.2, 0.55, 0.15))
      );
      const featherMat = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.95, 0.92, 0.8), 0.1, 0.3));

      // Tumbled Longbow
      const bow = new THREE.Group();
      bow.position.set(0, groundY + 1.0 * scale, 0);
      bow.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('cube', bow, 'DBowTop', [0, 0.34, -0.06], [0.08, 0.58, 0.09], wood, true);
      VisualFactory.createPrimitiveVisual('cube', bow, 'DBowBot', [0, -0.34, -0.06], [0.08, 0.58, 0.09], wood, true);
      props.addProp({
        obj: bow,
        vx: dir.x * 4.5 + side.x * 1.8,
        vy: 8.2,
        vz: dir.z * 4.5 + side.z * 1.8,
        rx: 8.5,
        ry: 10.5,
        rz: 4.5,
        gravity: 22,
        bounce: 0.44,
        floorY: groundY + 0.08 * scale,
      });

      const arrowCount = 4;
      for (let i = 0; i < arrowCount; i++) {
        const ang = (i / arrowCount) * Math.PI * 2 + Math.random() * 0.4;
        const arr = new THREE.Group();
        arr.position.set(0, groundY + 1.15 * scale, 0);
        arr.scale.setScalar(scale);
        VisualFactory.createPrimitiveVisual('cube', arr, `DArrowShaft_${i}`, [0, 0, 0], [0.05, 0.05, 0.88], wood, true);
        VisualFactory.createPrimitiveVisual('cube', arr, `DArrowTip_${i}`, [0, 0, 0.44], [0.12, 0.05, 0.18], leafMat, true);
        VisualFactory.createPrimitiveVisual('cube', arr, `DArrowFletch_${i}`, [0, 0, -0.38], [0.14, 0.04, 0.16], featherMat, true);
        const spd = 3.2 + Math.random() * 3.0;
        props.addProp({
          obj: arr,
          vx: Math.cos(ang) * spd + dir.x * 1.8,
          vy: 7.5 + Math.random() * 3.5,
          vz: Math.sin(ang) * spd + dir.z * 1.8,
          rx: 9 + Math.random() * 5,
          ry: 5 + Math.random() * 4,
          rz: 3,
          gravity: 24,
          bounce: 0.28,
          floorY: groundY + 0.06 * scale,
        });
      }

      const leafCount = 7;
      for (let i = 0; i < leafCount; i++) {
        const ang = (i / leafCount) * Math.PI * 2 + Math.random() * 0.5;
        const leaf = VisualFactory.createPrimitiveVisual(
          'cube',
          null,
          `DLeaf_${i}`,
          [0, groundY + (1.0 + Math.random() * 0.7) * scale, 0],
          [0.22 * scale, 0.04 * scale, 0.14 * scale],
          leafMat,
          false
        );
        const spd = 1.4 + Math.random() * 2.8;
        props.addProp({
          obj: leaf,
          vx: Math.cos(ang) * spd,
          vy: 5.5 + Math.random() * 4.5,
          vz: Math.sin(ang) * spd,
          rx: 5,
          ry: 6 + Math.random() * 5,
          rz: 4,
          gravity: 16,
          bounce: 0,
          floorY: groundY + 0.04,
          floatFlutter: true,
          flutterPhase: i * 0.9,
        });
      }

      VisualFactory.registerEffect(props);
      break;
    }

    case ClassId.Necromancer: {
      // BONE SHATTER & WRAITH SOUL ASCENT: Screaming violet spirit spirals skyward + Skull & 8 rattling bones scatter!
      VisualFactory.registerEffect(new WraithAscentEffect(scene, pos));
      VisualFactory.spawnBurst(burstOrigin, rgb(0.68, 0.38, 1.0), 12, 6, 0.45, 0.17);

      const props = new BouncingPropsEffect(scene, pos, 3.2);
      const bone = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.92, 0.89, 0.8), 0.12, 0.42));
      const violet = props.trackMat(
        VisualFactory.createUniqueLitMaterial(rgb(0.72, 0.4, 1.0), 0.3, 0.75, rgb(0.55, 0.25, 0.9))
      );

      // Bouncing Skull with glowing violet eyes
      const skull = new THREE.Group();
      skull.position.set(0, groundY + 1.5 * scale, 0);
      skull.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('sphere', skull, 'DSkull', [0, 0, 0], [0.46, 0.48, 0.44], bone, true);
      VisualFactory.createPrimitiveVisual('sphere', skull, 'DEyeL', [-0.1, 0.04, 0.2], [0.1, 0.1, 0.1], violet, false);
      VisualFactory.createPrimitiveVisual('sphere', skull, 'DEyeR', [0.1, 0.04, 0.2], [0.1, 0.1, 0.1], violet, false);
      props.addProp({
        obj: skull,
        vx: dir.x * 4.8 + side.x * 1.2,
        vy: 9.2,
        vz: dir.z * 4.8 + side.z * 1.2,
        rx: 10.5,
        ry: 8.0,
        rz: -6.5,
        gravity: 24,
        bounce: 0.56,
        floorY: groundY + 0.22 * scale,
      });

      const boneCount = 5;
      for (let i = 0; i < boneCount; i++) {
        const ang = (i / boneCount) * Math.PI * 2 + Math.random() * 0.4;
        const b = VisualFactory.createPrimitiveVisual(
          'cube',
          null,
          `DBone_${i}`,
          [0, groundY + (0.7 + Math.random() * 0.6) * scale, 0],
          [0.44 * scale, 0.09 * scale, 0.09 * scale],
          bone,
          true
        );
        const spd = 2.8 + Math.random() * 3.8;
        props.addProp({
          obj: b,
          vx: Math.cos(ang) * spd + dir.x * 1.5,
          vy: 6.5 + Math.random() * 4.2,
          vz: Math.sin(ang) * spd + dir.z * 1.5,
          rx: 11 + Math.random() * 6,
          ry: 8 + Math.random() * 6,
          rz: 7,
          gravity: 25,
          bounce: 0.52,
          floorY: groundY + 0.06 * scale,
        });
      }

      VisualFactory.registerEffect(props);
      break;
    }

    case ClassId.Pyromancer: {
      // PHOENIX SUPERNOVA & FLOATING WITCH HAT: Blazing combustion flash + scorch mark + Iconic Witch Hat pops skyward and floats softly down!
      VisualFactory.registerEffect(new SupernovaFlashEffect(scene, pos));
      VisualFactory.spawnBurst(burstOrigin, rgb(1.0, 0.52, 0.12), 14, 7, 0.5, 0.18);
      VisualFactory.spawnBurst(burstOrigin, rgb(1.0, 0.92, 0.4), 8, 5, 0.4, 0.14);

      const props = new BouncingPropsEffect(scene, pos, 3.4);
      const darkMat = props.trackMat(VisualFactory.createUniqueLitMaterial(classDef.secondaryColor, 0.2, 0.35));
      const robeMat = props.trackMat(VisualFactory.createUniqueLitMaterial(classDef.primaryColor, 0.18, 0.4));
      const goldMat = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.96, 0.76, 0.22), 0.7, 0.8));
      const accentMat = props.trackMat(
        VisualFactory.createUniqueLitMaterial(classDef.accentColor, 0.3, 0.7, rgb(0.9, 0.4, 0.08))
      );

      // Iconic Pointed Witch Hat popping straight up and parachuting gently down!
      const hat = new THREE.Group();
      hat.position.set(0, groundY + 1.66 * scale, 0);
      hat.scale.setScalar(scale);
      VisualFactory.createPrimitiveVisual('cylinder', hat, 'DHatBrim', [0, 0, 0], [1.18, 0.05, 1.18], darkMat, true);
      VisualFactory.createPrimitiveVisual('cylinder', hat, 'DHatBand', [0, 0.07, 0], [0.64, 0.08, 0.64], goldMat, true);
      const mid = VisualFactory.createPrimitiveVisual('cylinder', hat, 'DHatMid', [0, 0.32, -0.05], [0.46, 0.28, 0.46], robeMat, true);
      setUnityEuler(mid, -14, 0, 6);
      const tip = VisualFactory.createPrimitiveVisual('cube', hat, 'DHatTip', [0.04, 0.64, -0.16], [0.22, 0.34, 0.22], accentMat, true);
      setUnityEuler(tip, -26, 45, 12);

      props.addProp({
        obj: hat,
        vx: dir.x * 1.2,
        vy: 10.6,
        vz: dir.z * 1.2,
        rx: 2.2,
        ry: 9.5,
        rz: 1.8,
        gravity: 21,
        bounce: 0,
        floorY: groundY + 0.05 * scale,
        floatFlutter: true,
        flutterPhase: 0.4,
      });

      VisualFactory.registerEffect(props);
      break;
    }

    default: {
      // BANDIT — SHATTERED SMOKE DECOY & CROSSED TWIN DAGGERS stabbing blade-down into the floor!
      VisualFactory.registerEffect(new ShadowVortexEffect(scene, pos));
      VisualFactory.spawnBurst(burstOrigin, rgb(0.32, 0.92, 1.0), 11, 6, 0.4, 0.16);
      VisualFactory.spawnBurst(burstOrigin, rgb(0.14, 0.2, 0.36), 7, 5, 0.4, 0.16);

      const props = new BouncingPropsEffect(scene, pos, 3.2);
      const darkMetal = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.2, 0.24, 0.32), 0.72, 0.65));
      const steel = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(0.84, 0.88, 0.95), 0.82, 0.85));
      const glow = props.trackMat(
        VisualFactory.createUniqueLitMaterial(rgb(0.32, 0.92, 1.0), 0.4, 0.85, rgb(0.25, 0.85, 1.0))
      );

      for (const sgn of [-1, 1]) {
        const dagger = new THREE.Group();
        dagger.position.set(sgn * 0.25 * scale, groundY + 1.0 * scale, 0);
        dagger.scale.setScalar(scale * 1.15);
        VisualFactory.createPrimitiveVisual('cylinder', dagger, 'DDHilt', [0, -0.12, 0], [0.07, 0.16, 0.07], darkMetal, true);
        VisualFactory.createPrimitiveVisual('cube', dagger, 'DDGuard', [0, 0, 0], [0.24, 0.07, 0.09], darkMetal, true);
        VisualFactory.createPrimitiveVisual('cube', dagger, 'DDBlade', [0, 0.34, 0], [0.12, 0.65, 0.05], steel, true);
        VisualFactory.createPrimitiveVisual('cube', dagger, 'DDGlow', [0, 0.36, 0.025], [0.06, 0.58, 0.035], glow, true);

        props.addProp({
          obj: dagger,
          vx: side.x * sgn * 2.2 + dir.x * 1.4,
          vy: 9.6,
          vz: side.z * sgn * 2.2 + dir.z * 1.4,
          rx: 15 * sgn,
          ry: 5,
          rz: 4 * sgn,
          gravity: 26,
          bounce: 0,
          floorY: groundY + 0.52 * scale,
          stickOnLand: true,
          landPitchDeg: 180 + sgn * 14, // Blade points STRAIGHT DOWN into the arena stone!
          landRollDeg: sgn * 16,
          onLand: (landPos) => {
            VisualFactory.spawnRingPulse(landPos, rgb(0.32, 0.92, 1.0, 0.85), 0.08, 0.85, 0.25);
          },
        });
      }

      // Twin scarf ribbons fluttering down
      const scarfMat = props.trackMat(VisualFactory.createUniqueLitMaterial(rgb(.72, .025, .035), .1, .35));
      for (const sgn of [-1, 1]) {
        const scarf = VisualFactory.createPrimitiveVisual(
          'cube',
          null,
          `DScarf_${sgn}`,
          [0, groundY + 1.2 * scale, 0],
          [0.22 * scale, 0.06 * scale, 0.72 * scale],
          scarfMat,
          false
        );
        props.addProp({
          obj: scarf,
          vx: -dir.x * 1.6 + side.x * sgn * 1.8,
          vy: 6.2,
          vz: -dir.z * 1.6 + side.z * sgn * 1.8,
          rx: 3,
          ry: 5,
          rz: 4,
          gravity: 16,
          bounce: 0,
          floorY: groundY + 0.04,
          floatFlutter: true,
          flutterPhase: sgn > 0 ? 1.8 : 0.2,
        });
      }

      VisualFactory.registerEffect(props);
      break;
    }
  }
}
