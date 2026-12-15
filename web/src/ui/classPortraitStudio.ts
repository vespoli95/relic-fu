import * as THREE from 'three';
import { ClassCatalog, ClassDefinition } from '../classes/classCatalog';
import { ClassVisualBuilder } from '../classes/classVisualBuilder';
import { ClassId } from '../config/types';
import { rgb, VisualFactory } from '../core/visualFactory';

interface PortraitStage {
  id: ClassId;
  scene: THREE.Scene;
  camera: THREE.PerspectiveCamera;
  turntable: THREE.Group;
  offscreenCanvas: HTMLCanvasElement;
  offscreenCtx: CanvasRenderingContext2D;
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
      this.renderer.setSize(256, 256, false);
      this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    } catch {
      this.renderer = null;
      return;
    }

    for (const def of ClassCatalog.all) {
      this.stages.set(def.id, this.buildStage(def));
    }
    this.renderAll(0);
  }

  private buildStage(def: ClassDefinition): PortraitStage {
    const scene = new THREE.Scene();
    const bg = new THREE.Color(0.07, 0.08, 0.13).lerp(
      new THREE.Color(def.primaryColor.r, def.primaryColor.g, def.primaryColor.b),
      0.22
    );
    scene.background = bg;

    const ambient = new THREE.AmbientLight(0x8a92a8, 1.35);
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
    ClassVisualBuilder.buildCharacterMesh(turntable, def, false);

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
    camera.position.set(0, 1.48, 4.15);
    camera.lookAt(0, 1.02, 0);

    const offscreenCanvas = document.createElement('canvas');
    offscreenCanvas.width = 256;
    offscreenCanvas.height = 256;
    const offscreenCtx = offscreenCanvas.getContext('2d')!;

    return { id: def.id, scene, camera, turntable, offscreenCanvas, offscreenCtx };
  }

  update(unscaledDt: number, isLobby: boolean): void {
    if (!this.renderer || !isLobby) return;
    this.elapsedUnscaled += unscaledDt;
    this.renderAccum += unscaledDt;
    if (this.renderAccum < 0.033) return;
    this.renderAccum = 0;
    this.renderAll(this.elapsedUnscaled);
  }

  private renderAll(time: number): void {
    if (!this.renderer) return;
    let idx = 0;
    for (const [, stage] of this.stages) {
      const yawDeg = Math.sin(time * 0.95 + idx * 1.1) * 34;
      stage.turntable.rotation.y = (yawDeg * Math.PI) / 180;
      this.renderer.render(stage.scene, stage.camera);
      stage.offscreenCtx.drawImage(this.renderer.domElement, 0, 0, 256, 256);
      idx++;
    }
  }

  blitToCanvases(root: HTMLElement): void {
    const canvases = root.querySelectorAll<HTMLCanvasElement>('canvas[data-portrait-class]');
    canvases.forEach((canvas) => {
      const id = Number(canvas.dataset.portraitClass) as ClassId;
      const stage = this.stages.get(id);
      if (!stage) return;
      const ctx = canvas.getContext('2d');
      if (!ctx) return;
      ctx.drawImage(stage.offscreenCanvas, 0, 0, canvas.width, canvas.height);
    });
  }
}

export const ClassPortraitStudio = new ClassPortraitStudioImpl();
