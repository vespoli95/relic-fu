import * as THREE from 'three';
import { updateCharacterAnimation } from '../classes/classAnimator';
import { ClassCatalog, ClassDefinition } from '../classes/classCatalog';
import { CharacterVisualRig, ClassVisualBuilder } from '../classes/classVisualBuilder';
import { ClassId } from '../config/types';

interface PortraitStage {
  id: ClassId;
  scene: THREE.Scene;
  camera: THREE.PerspectiveCamera;
  turntable: THREE.Group;
  rig: CharacterVisualRig;
  targets: CanvasRenderingContext2D[];
}

function createContactShadow(): THREE.Mesh {
  const shadow = document.createElement('canvas');
  shadow.width = shadow.height = 64;
  const ctx = shadow.getContext('2d')!;
  const falloff = ctx.createRadialGradient(32, 32, 2, 32, 32, 32);
  falloff.addColorStop(0, '#190d07fa');
  falloff.addColorStop(1, '#190d0700');
  ctx.fillStyle = falloff;
  ctx.fillRect(0, 0, 64, 64);
  const contact = new THREE.Mesh(new THREE.PlaneGeometry(1.95, 1.18),
    new THREE.MeshBasicMaterial({ map: new THREE.CanvasTexture(shadow), transparent: true, depthWrite: false }));
  contact.rotation.x = -Math.PI / 2;
  return contact;
}

class ClassPortraitStudioImpl {
  private readonly contactShadow = createContactShadow();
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
        alpha: true,
        powerPreference: 'high-performance',
      });
      this.renderer.setClearColor(0x000000, 0);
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
    scene.background = null;

    scene.add(new THREE.HemisphereLight(0xffeed8, 0x916650, 1.3));
    scene.add(this.contactShadow.clone());

    const turntable = new THREE.Group();
    scene.add(turntable);
    const rig = ClassVisualBuilder.buildCharacterMesh(turntable, def, false);

    const keyLight = new THREE.DirectionalLight(0xffebcf, 2.65);
    keyLight.position.set(-2, 3, 4);
    scene.add(keyLight);
    const rimLight = new THREE.DirectionalLight(0xffaa50, 4);
    rimLight.position.set(1.6, 1.1, -2);
    scene.add(rimLight);

    const camera = new THREE.PerspectiveCamera(32, 1, 0.2, 12);
    const tall = def.id === ClassId.Pyromancer || def.id === ClassId.Necromancer ||
      def.id === ClassId.Witch || def.id === ClassId.Warlord || def.id === ClassId.Priest;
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
        : stage.id === ClassId.Pyromancer || stage.id === ClassId.Warlord ||
          stage.id === ClassId.Witch || stage.id === ClassId.Priest ? 4 + sweep * 10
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
        ctx.clearRect(0, 0, ctx.canvas.width, ctx.canvas.height);
        ctx.drawImage(this.renderer.domElement, 0, 0, ctx.canvas.width, ctx.canvas.height);
      }
      idx++;
    }
  }
}

export const ClassPortraitStudio = new ClassPortraitStudioImpl();
