import * as THREE from 'three';
import { updateCharacterAnimation } from '../classes/classAnimator';
import { ClassCatalog, ClassDefinition } from '../classes/classCatalog';
import { CharacterVisualRig, ClassVisualBuilder } from '../classes/classVisualBuilder';
import { ClassId } from '../config/types';
import { rgb, VisualFactory } from '../core/visualFactory';

interface PortraitStage {
  id: ClassId;
  scene: THREE.Scene;
  camera: THREE.PerspectiveCamera;
  turntable: THREE.Group;
  rig: CharacterVisualRig;
  targets: CanvasRenderingContext2D[];
}

class ClassPortraitStudioImpl {
  private renderer: THREE.WebGLRenderer | null = null;
  private stages = new Map<ClassId, PortraitStage>();
  private renderAccum = 0;
  private elapsedUnscaled = 0;
  private initialized = false;

  init(): void {
    if (this.initialized) return;
    this.initialized = true;

    try {
      this.renderer = new THREE.WebGLRenderer({
        antialias: true,
        alpha: false,
        powerPreference: 'high-performance',
      });
      this.renderer.setSize(384, 384, false);
      this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    } catch {
      this.renderer = null;
      return;
    }

    for (const def of ClassCatalog.all) {
      this.stages.set(def.id, this.buildStage(def));
    }
  }

  private buildStage(def: ClassDefinition): PortraitStage {
    const scene = new THREE.Scene();
    const bg = new THREE.Color(0.07, 0.08, 0.13).lerp(
      new THREE.Color(def.primaryColor.r, def.primaryColor.g, def.primaryColor.b),
      0.22
    );
    scene.background = bg;

    const ambient = new THREE.AmbientLight(0xb5bdd0, 1.7);
    scene.add(ambient);

    const pedMat = VisualFactory.createLitMaterial(rgb(0.22, 0.24, 0.3), 0.2, 0.35);
    const rimMat = VisualFactory.createLitMaterial(
      def.accentColor,
      0.4,
      0.8,
      rgb(def.accentColor.r * 0.9, def.accentColor.g * 0.9, def.accentColor.b * 0.9)
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      scene,
      'Pedestal',
      [0, -0.1, 0],
      [1.55, 0.1, 1.55],
      pedMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      scene,
      'PedestalRim',
      [0, -0.02, 0],
      [1.64, 0.03, 1.64],
      rimMat,
      false
    );

    const turntable = new THREE.Group();
    scene.add(turntable);
    const rig = ClassVisualBuilder.buildCharacterMesh(turntable, def, false);

    const keyLight = new THREE.PointLight(0xfff5e6, 2.8, 12, 0);
    keyLight.position.set(-1.8, 2.8, 2.6);
    scene.add(keyLight);

    const rimLight = new THREE.PointLight(
      new THREE.Color(def.accentColor.r, def.accentColor.g, def.accentColor.b),
      2.3,
      10,
      0
    );
    rimLight.position.set(1.6, 2.2, -2.0);
    scene.add(rimLight);

    const camera = new THREE.PerspectiveCamera(32, 1, 0.2, 12);
    const tall = def.id === ClassId.Pyromancer || def.id === ClassId.Necromancer ||
      def.id === ClassId.Oracle || def.id === ClassId.Warlord || def.id === ClassId.Kitsune;
    camera.position.set(0, 1.55, def.id === ClassId.Warlord ? 5.95 : tall ? 5.42 : 4.55);
    camera.lookAt(def.id === ClassId.Necromancer || def.id === ClassId.Warlord ? 0.18 : 0, tall ? 1.24 : 1.04, 0);

    return { id: def.id, scene, camera, turntable, rig, targets: [] };
  }

  bindCanvases(root: HTMLElement): void {
    for (const stage of this.stages.values()) stage.targets.length = 0;
    for (const canvas of root.querySelectorAll<HTMLCanvasElement>('canvas[data-portrait-class]')) {
      const stage = this.stages.get(Number(canvas.dataset.portraitClass));
      const ctx = canvas.getContext('2d');
      if (stage && ctx) stage.targets.push(ctx);
    }
    this.renderAll(this.elapsedUnscaled, 0);
  }

  update(unscaledDt: number, isLobby: boolean): void {
    if (!this.renderer || !isLobby) return;
    this.elapsedUnscaled += unscaledDt;
    this.renderAccum += unscaledDt;
    if (this.renderAccum < 0.033) return;
    const stepDt = this.renderAccum;
    this.renderAccum = 0;
    this.renderAll(this.elapsedUnscaled, stepDt);
  }

  private renderAll(time: number, dt: number): void {
    if (!this.renderer) return;
    let idx = 0;
    for (const [, stage] of this.stages) {
      if (!stage.targets.length) {
        idx++;
        continue;
      }
      // Keep tall weapons on the outside of the portrait as the model turns.
      const sweep = Math.sin(time * 0.95 + idx * 1.1);
      const yawDeg = stage.id === ClassId.Ranger ? -9 + sweep * 10
        : stage.id === ClassId.Necromancer ? 4 + sweep * 6
        : stage.id === ClassId.Pyromancer || stage.id === ClassId.Warlord || stage.id === ClassId.Oracle ? 4 + sweep * 10
        : sweep * 24;
      stage.turntable.rotation.y = (yawDeg * Math.PI) / 180;
      updateCharacterAnimation(stage.rig, {
        classId: stage.id,
        dt,
        clock: time + idx * 0.8,
        fighterScale: 1,
        planarSpeed: 0,
        walkPhase: 0,
        isDashing: false,
        isAirborne: false,
        jumpFlipActive: false,
        jumpFlipProgress: 0,
        isDrawingBow: false,
        bowChargeNorm: 0,
        attackAnimProgress: 0,
        attackSwingParity: 1,
        abilityAnimProgress: 0,
        isStealthed: false,
        isEmpowered: false,
      });
      this.renderer.render(stage.scene, stage.camera);
      for (const ctx of stage.targets) {
        ctx.drawImage(this.renderer.domElement, 0, 0, ctx.canvas.width, ctx.canvas.height);
      }
      idx++;
    }
  }
}

export const ClassPortraitStudio = new ClassPortraitStudioImpl();
