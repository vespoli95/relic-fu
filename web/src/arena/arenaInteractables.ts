import * as THREE from 'three';
import { SfxType, SoundFX } from '../audio/soundFX';
import { CameraRig } from '../core/cameraRig';
import { rgb, RgbaColor, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable } from '../input/types';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';

export enum RelicBlessingType {
  None = 0,
  SplitRelic = 1,
  PhantomBlade = 2,
  GiantRelic = 3,
  HasteRune = 4,
}

export interface ObstacleCollider {
  id: number;
  name: string;
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  isWall: boolean;
  topY?: number;
  crateRef?: DestructibleCrate;
  barrelRef?: AlchemistBarrel;
}

export interface ArenaFighterRef extends AllyComparable {
  readonly isAlive: boolean;
  readonly isDashing: boolean;
  readonly isInvulnerable: boolean;
  readonly position: THREE.Vector3;
  readonly facingDirection: THREE.Vector3;
  teleportTo(x: number, z: number): void;
  applyKnockback(impulse: THREE.Vector3): void;
  grantAegisWard(duration: number): void;
  receiveHit(
    attacker: AllyComparable | null,
    hitDir: THREE.Vector3,
    damage: number,
    sourceLabel: string
  ): void;
  receiveLethalHit(attacker: ArenaFighterRef | null, hitDir: THREE.Vector3, sourceLabel: string): void;
  grantRoundBlessing(blessing: RelicBlessingType): void;
}

export interface ArenaProjectileRef {
  readonly position: THREE.Vector3;
  readonly flightHeight: number;
  readonly velocityVec: THREE.Vector3;
  readonly lethalAttacker: AllyComparable | null;
  boostSpeed(multiplier: number): void;
}

export function getBlessingDisplayName(type: RelicBlessingType): string {
  switch (type) {
    case RelicBlessingType.SplitRelic:
      return 'MULTISHOT RUNE';
    case RelicBlessingType.PhantomBlade:
      return 'SPECTRAL STRIKE';
    case RelicBlessingType.GiantRelic:
      return 'TITAN FORCE';
    case RelicBlessingType.HasteRune:
      return 'HASTE RUNE';
    default:
      return '';
  }
}

export interface CrateStyle {
  woodColor?: RgbaColor;
  bandColor?: RgbaColor;
  burstColor?: RgbaColor;
}

export class DestructibleCrate {
  readonly mesh: THREE.Object3D;
  readonly position: THREE.Vector3;
  private readonly burstColor: RgbaColor;
  private readonly bandColor: RgbaColor;
  private shattered = false;
  private onShatterCallback: (crate: DestructibleCrate) => void;

  private constructor(
    mesh: THREE.Object3D,
    pos: THREE.Vector3,
    burstColor: RgbaColor,
    bandColor: RgbaColor,
    onShatter: (crate: DestructibleCrate) => void
  ) {
    this.mesh = mesh;
    this.position = pos.clone();
    this.burstColor = burstColor;
    this.bandColor = bandColor;
    this.onShatterCallback = onShatter;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    onShatter: (crate: DestructibleCrate) => void,
    style: CrateStyle = {}
  ): DestructibleCrate {
    const woodCol = style.woodColor ?? rgb(0.58, 0.34, 0.15);
    const bandCol = style.bandColor ?? rgb(0.22, 0.24, 0.28);
    const burstCol = style.burstColor ?? rgb(0.62, 0.38, 0.18);

    const woodDarkCol = rgb(woodCol.r * 0.55, woodCol.g * 0.55, woodCol.b * 0.55);
    const woodLightCol = rgb(
      Math.min(1, woodCol.r * 1.28),
      Math.min(1, woodCol.g * 1.28),
      Math.min(1, woodCol.b * 1.28)
    );

    const woodMat = VisualFactory.createLitMaterial(woodCol, 0.04, 0.26);
    const woodDarkMat = VisualFactory.createLitMaterial(woodDarkCol, 0.04, 0.2);
    const woodLightMat = VisualFactory.createLitMaterial(woodLightCol, 0.04, 0.3);
    const bandMat = VisualFactory.createLitMaterial(bandCol, 0.75, 0.55);

    const root = new THREE.Group();
    root.name = name;
    root.position.set(pos.x, 0, pos.z);
    // Slight deterministic yaw so rows of barrels feel handcrafted
    setUnityEuler(root, 0, ((pos.x * 37 + pos.z * 53) % 70) - 35, 0);
    parent.add(root);

    // Barrel core & bulging middle belly
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'BarrelCore',
      [0, 0.6, 0],
      [0.98, 0.6, 0.98],
      woodMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'BarrelBelly',
      [0, 0.6, 0],
      [1.12, 0.34, 1.12],
      woodMat,
      true
    );

    // 4 Vertical stave seam grooves
    for (let i = 0; i < 4; i++) {
      const groove = VisualFactory.createPrimitiveVisual(
        'cube',
        root,
        `StaveGroove_${i}`,
        [0, 0.6, 0],
        [1.06, 1.14, 0.05],
        woodDarkMat,
        false
      );
      setUnityEuler(groove, 0, i * 45, 0);
    }

    // Twin forged iron hoops
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'IronHoopTop',
      [0, 0.96, 0],
      [1.1, 0.065, 1.1],
      bandMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'IronHoopBot',
      [0, 0.26, 0],
      [1.1, 0.065, 1.1],
      bandMat,
      false
    );

    // Top rim, recessed planked wooden lid & cork bung
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'BarrelTopRim',
      [0, 1.21, 0],
      [1.0, 0.04, 1.0],
      woodDarkMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'BarrelLid',
      [0, 1.225, 0],
      [0.84, 0.03, 0.84],
      woodLightMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      root,
      'LidSeamA',
      [0, 1.255, -0.18],
      [0.8, 0.025, 0.05],
      woodDarkMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      root,
      'LidSeamB',
      [0, 1.255, 0.18],
      [0.8, 0.025, 0.05],
      woodDarkMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'CorkBung',
      [0.22, 1.26, 0],
      [0.14, 0.04, 0.14],
      woodDarkMat,
      false
    );

    return new DestructibleCrate(
      root,
      new THREE.Vector3(pos.x, 0.65, pos.z),
      burstCol,
      bandCol,
      onShatter
    );
  }

  get isShattered(): boolean {
    return this.shattered;
  }

  shatter(): void {
    if (this.shattered) return;
    this.shattered = true;
    VisualFactory.spawnBurst(this.position, this.burstColor, 16, 8.5, 0.38, 0.22);
    VisualFactory.spawnBurst(this.position, this.bandColor, 5, 6.5, 0.3, 0.14);
    SoundFX.play(SfxType.CrateBreak, 0.9);
    this.mesh.parent?.remove(this.mesh);
    this.onShatterCallback(this);
  }
}

export class RunicPortal {
  linkedPortal: RunicPortal | null = null;
  readonly portalColor: RgbaColor;
  readonly position: THREE.Vector3;
  private static readonly rim = new THREE.TorusGeometry(1, 0.085, 10, 64);
  private static readonly veil = new THREE.PlaneGeometry(2.8, 2.8);
  private cooldowns = new WeakMap<object, number>();

  private constructor(
    pos: THREE.Vector3,
    color: RgbaColor,
    private vortex: THREE.ShaderMaterial
  ) {
    this.position = pos;
    this.portalColor = color;
  }

  dispose(): void {
    this.vortex.dispose();
  }

  static createPair(
    parent: THREE.Object3D,
    posA: THREE.Vector3,
    posB: THREE.Vector3,
    color: RgbaColor,
    pairName: string
  ): [RunicPortal, RunicPortal] {
    const pA = RunicPortal.createSingle(parent, posA, color, `${pairName}_A`);
    const pB = RunicPortal.createSingle(parent, posB, color, `${pairName}_B`);
    pA.linkedPortal = pB;
    pB.linkedPortal = pA;
    return [pA, pB];
  }

  private static createSingle(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    color: RgbaColor,
    name: string
  ): RunicPortal {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0.08, pos.z);
    parent.add(group);

    // Lean the opening back slightly to keep the ellipse readable from above.
    const arch = new THREE.Group();
    arch.position.y = 1.36;
    arch.rotation.x = -0.28;
    arch.scale.set(1.02, 1.52, 1);
    group.add(arch);
    const stone = VisualFactory.createLitMaterial(rgb(0.16, 0.12, 0.25), 0.55, 0.48);
    const gold = VisualFactory.createLitMaterial(rgb(0.95, 0.65, 0.23), 0.65, 0.78);
    arch.add(new THREE.Mesh(RunicPortal.rim, stone));
    for (let i = 0; i < 10; i++) {
      const a = i * Math.PI / 5;
      const shard = VisualFactory.createPrimitiveVisual(
        'cube', arch, 'ArchRune', [Math.sin(a), Math.cos(a), 0],
        [0.16, i === 0 ? 0.38 : 0.21, 0.22], gold, false
      );
      shard.rotation.z = -a;
    }

    const vortex = new THREE.ShaderMaterial({
      uniforms: {
        time: { value: 0 },
        tint: { value: new THREE.Vector3(color.r, color.g, color.b) },
      },
      transparent: true,
      depthWrite: false,
      vertexShader: /* glsl */ `
        varying vec2 p;
        void main() {
          p = position.xy;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        }
      `,
      fragmentShader: /* glsl */ `
        varying vec2 p;
        uniform float time;
        uniform vec3 tint;
        void main() {
          float r = length(p);
          float a = atan(p.y, p.x);
          float wave = sin(5.0*a - time*3.0 + 11.0*r) + 0.5*sin(9.0*a + time*4.0);
          float spiral = 0.5 + 0.5*sin(3.0*a + 18.0*r - time*4.0 + wave);
          float edge = abs(r - 0.88 + 0.026*wave);
          float glow = exp(-edge * 7.0);
          float arc = exp(-edge * 32.0);
          vec3 energy = tint * (glow + r * spiral * spiral * 0.52) + vec3(arc);
          vec3 color = vec3(0.04,0.02,0.18) + energy;
          float alpha = 0.72 * (1.0 - smoothstep(0.75,0.96,r)) + glow;
          gl_FragColor = vec4(color, min(1.0, alpha) * (1.0 - smoothstep(1.1,1.35,r)));
        }
      `,
    });
    const veil = new THREE.Mesh(RunicPortal.veil, vortex);
    veil.position.z = 0.025;
    arch.add(veil);
    return new RunicPortal(group.position.clone(), color, vortex);
  }

  update(
    _dt: number,
    nowSec: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    this.vortex.uniforms.time.value = nowSec;
    if (!this.linkedPortal || !gameplayActive) return;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const readyAt = this.cooldowns.get(f) ?? 0;
      if (nowSec < readyAt) continue;

      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      if (Math.hypot(dx, dz) <= 0.95) {
        this.linkedPortal.cooldowns.set(f, nowSec + 0.9);
        this.cooldowns.set(f, nowSec + 0.9);
        f.teleportTo(this.linkedPortal.position.x, this.linkedPortal.position.z);
        VisualFactory.spawnRingPulse(this.position, this.portalColor, 0.2, 1.6, 0.25);
        VisualFactory.spawnRingPulse(this.linkedPortal.position, this.portalColor, 0.2, 1.6, 0.25);
        SoundFX.play(SfxType.Portal, 0.85);
      }
    }

    for (const p of projectiles) {
      const readyAt = this.cooldowns.get(p) ?? 0;
      if (nowSec < readyAt) continue;

      const dx = p.position.x - this.position.x;
      const dz = p.position.z - this.position.z;
      if (Math.hypot(dx, dz) <= 1.05) {
        this.linkedPortal.cooldowns.set(p, nowSec + 0.35);
        this.cooldowns.set(p, nowSec + 0.35);
        const exitPos = this.linkedPortal.position;
        p.position.set(exitPos.x, p.flightHeight, exitPos.z);
        VisualFactory.spawnBurst(
          new THREE.Vector3(exitPos.x, 0.8, exitPos.z),
          this.portalColor,
          8,
          6,
          0.22,
          0.16
        );
        SoundFX.play(SfxType.Portal, 0.65, 0.14);
      }
    }
  }
}

export interface MoatStyle {
  waterColor?: RgbaColor;
  waterEmissive?: RgbaColor;
  rimColor?: RgbaColor;
  foamColor?: RgbaColor;
}

export class MoatWaterHazard {
  private center: THREE.Vector3;
  private halfExtentsX: number;
  private halfExtentsZ: number;
  private waterMesh: THREE.Mesh;
  private waterMat: THREE.MeshStandardMaterial;
  private foamStrips: THREE.Mesh[];
  private baseEmissive: RgbaColor;

  private constructor(
    center: THREE.Vector3,
    width: number,
    depth: number,
    waterMesh: THREE.Mesh,
    waterMat: THREE.MeshStandardMaterial,
    foamStrips: THREE.Mesh[],
    baseEmissive: RgbaColor
  ) {
    this.center = center;
    this.halfExtentsX = width * 0.5 - 0.25;
    this.halfExtentsZ = depth * 0.5 - 0.25;
    this.waterMesh = waterMesh;
    this.waterMat = waterMat;
    this.foamStrips = foamStrips;
    this.baseEmissive = baseEmissive;
  }

  getBounds(): { minX: number; maxX: number; minZ: number; maxZ: number } {
    return {
      minX: this.center.x - this.halfExtentsX,
      maxX: this.center.x + this.halfExtentsX,
      minZ: this.center.z - this.halfExtentsZ,
      maxZ: this.center.z + this.halfExtentsZ,
    };
  }

  static create(
    parent: THREE.Object3D,
    center: THREE.Vector3,
    width: number,
    depth: number,
    name: string,
    style: MoatStyle = {}
  ): MoatWaterHazard {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(center.x, 0.02, center.z);
    parent.add(group);

    const waterCol = style.waterColor ?? rgb(0.08, 0.44, 0.66);
    const waterEm = style.waterEmissive ?? rgb(0.06, 0.26, 0.44);
    const rimCol = style.rimColor ?? rgb(0.32, 0.36, 0.42);
    const foamCol = style.foamColor ?? rgb(0.68, 0.92, 1.0);

    const waterMat = VisualFactory.createUniqueLitMaterial(waterCol, 0.22, 0.9, waterEm);
    const rimMat = VisualFactory.createLitMaterial(rimCol, 0.14, 0.35);
    const brassMat = VisualFactory.createLitMaterial(rgb(0.76, 0.54, 0.24), 0.6, 0.7);
    const foamMat = VisualFactory.createLitMaterial(foamCol, 0.05, 0.7, rgb(0.28, 0.52, 0.65));

    // Outer stepped stone canal coping
    VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'MoatOuterCoping',
      [0, 0.005, 0],
      [width + 0.55, 0.04, depth + 0.55],
      rimMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'MoatRim',
      [0, 0.015, 0],
      [width + 0.32, 0.055, depth + 0.32],
      rimMat,
      false
    );
    const waterMesh = VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'MoatWater',
      [0, 0.032, 0],
      [width, 0.06, depth],
      waterMat,
      false
    );

    // 4 Corner nautical copper mooring bollards
    const corners: Array<[number, number]> = [
      [-width * 0.5 - 0.12, -depth * 0.5 - 0.12],
      [width * 0.5 + 0.12, -depth * 0.5 - 0.12],
      [-width * 0.5 - 0.12, depth * 0.5 + 0.12],
      [width * 0.5 + 0.12, depth * 0.5 + 0.12],
    ];
    for (let i = 0; i < corners.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        `MoatBollard_${i}`,
        [corners[i][0], 0.16, corners[i][1]],
        [0.24, 0.16, 0.24],
        brassMat,
        false
      );
    }

    // Floating sea-foam / ripple strips
    const foamStrips: THREE.Mesh[] = [];
    for (let i = 0; i < 3; i++) {
      const fz = ((i - 1) / 3) * (depth * 0.7);
      const strip = VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        `MoatFoam_${i}`,
        [0, 0.065, fz],
        [width * 0.62, 0.015, 0.16],
        foamMat,
        false
      );
      foamStrips.push(strip);
    }

    return new MoatWaterHazard(
      new THREE.Vector3(center.x, 0.02, center.z),
      width,
      depth,
      waterMesh,
      waterMat,
      foamStrips,
      waterEm
    );
  }

  update(elapsedScaled: number, gameplayActive: boolean, fighters: readonly ArenaFighterRef[]): void {
    // Gentle tidal shimmer
    const wave = Math.sin(elapsedScaled * 2.6 + this.center.x);
    this.waterMesh.position.y = 0.032 + wave * 0.006;
    const pulse = 0.85 + 0.25 * Math.sin(elapsedScaled * 3.1 + this.center.z);
    this.waterMat.emissive.setRGB(
      this.baseEmissive.r * pulse,
      this.baseEmissive.g * pulse,
      this.baseEmissive.b * pulse
    );
    for (let i = 0; i < this.foamStrips.length; i++) {
      const s = this.foamStrips[i];
      s.position.x = Math.sin(elapsedScaled * 1.6 + i * 1.9 + this.center.x) * (this.halfExtentsX * 0.24);
    }

    if (!gameplayActive) return;

    for (const f of fighters) {
      if (!f.isAlive || f.isDashing || f.isInvulnerable) continue;
      const lx = Math.abs(f.position.x - this.center.x);
      const lz = Math.abs(f.position.z - this.center.z);
      if (lx < this.halfExtentsX && lz < this.halfExtentsZ) {
        VisualFactory.spawnBurst(
          new THREE.Vector3(f.position.x, f.position.y + 0.3, f.position.z),
          rgb(0.35, 0.78, 1),
          14,
          7,
          0.4,
          0.22
        );
        f.receiveLethalHit(null, new THREE.Vector3(0, 1, 0), 'Sunken Moat');
      }
    }
  }
}

export interface FountainStyle {
  rimColor?: RgbaColor;
  stoneColor?: RgbaColor;
  waterColor?: RgbaColor;
  waterEmissive?: RgbaColor;
  crystalColor?: RgbaColor;
  crystalEmissive?: RgbaColor;
  cooldownColor?: RgbaColor;
  chargeColor?: RgbaColor;
  calloutText?: string;
  wardColor?: RgbaColor;
}

/**
 * Interactive Central Sanctum Well / Fountain:
 * Standing inside charges the well over 1.6s, erupting in a Pulse that grants Aegis Ward
 * and blasts nearby rivals outward before entering a 9s recharge.
 */
export class SunstoneFountain {
  private readonly center: THREE.Vector3;
  private readonly crystal: THREE.Mesh;
  private readonly crystalMat: THREE.MeshStandardMaterial;
  private readonly chargeRing: THREE.Mesh;
  private readonly chargeMat: THREE.MeshBasicMaterial;
  private readonly waterRing: THREE.Mesh;
  private readonly readyColor: RgbaColor;
  private readonly readyEmissive: RgbaColor;
  private readonly cooldownColor: RgbaColor;
  private readonly calloutText: string;
  private readonly wardColor: RgbaColor;

  private charge = 0;
  private cooldown = 0;
  private chargingFighter: ArenaFighterRef | null = null;

  private constructor(
    center: THREE.Vector3,
    crystal: THREE.Mesh,
    crystalMat: THREE.MeshStandardMaterial,
    chargeRing: THREE.Mesh,
    chargeMat: THREE.MeshBasicMaterial,
    waterRing: THREE.Mesh,
    style: FountainStyle
  ) {
    this.center = center;
    this.crystal = crystal;
    this.crystalMat = crystalMat;
    this.chargeRing = chargeRing;
    this.chargeMat = chargeMat;
    this.waterRing = waterRing;
    this.readyColor = style.crystalColor ?? rgb(1.0, 0.85, 0.25);
    this.readyEmissive = style.crystalEmissive ?? rgb(1.0, 0.78, 0.2);
    this.cooldownColor = style.cooldownColor ?? rgb(0.28, 0.65, 0.85);
    this.calloutText = style.calloutText ?? 'SOLAR WARD!';
    this.wardColor = style.wardColor ?? rgb(1, 0.88, 0.25);
  }

  static create(
    parent: THREE.Object3D,
    center: THREE.Vector3,
    style: FountainStyle = {}
  ): SunstoneFountain {
    const group = new THREE.Group();
    group.name = 'SunstoneFountain';
    group.position.set(center.x, 0, center.z);
    parent.add(group);

    const rimCol = style.rimColor ?? rgb(0.95, 0.76, 0.24);
    const stoneCol = style.stoneColor ?? rgb(0.86, 0.78, 0.62);
    const waterCol = style.waterColor ?? rgb(0.14, 0.78, 0.92);
    const waterEm = style.waterEmissive ?? rgb(0.12, 0.56, 0.78);
    const crystalCol = style.crystalColor ?? rgb(1.0, 0.85, 0.25);
    const crystalEm = style.crystalEmissive ?? rgb(1.3, 0.98, 0.25);
    const chargeCol = style.chargeColor ?? rgb(1.0, 0.86, 0.22, 0.55);

    const goldMat = VisualFactory.createLitMaterial(rimCol, 0.65, 0.78);
    const stoneMat = VisualFactory.createLitMaterial(stoneCol, 0.12, 0.4);
    const waterMat = VisualFactory.createLitMaterial(waterCol, 0.15, 0.92, waterEm);
    const crystalMat = VisualFactory.createUniqueLitMaterial(crystalCol, 0.35, 0.9, crystalEm);
    const chargeMat = VisualFactory.createTransparentMaterial(chargeCol);

    // Walkable recessed basin & rim
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainOuterRim',
      [0, 0.02, 0],
      [4.4, 0.03, 4.4],
      goldMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainInnerStone',
      [0, 0.026, 0],
      [4.0, 0.03, 4.0],
      stoneMat,
      false
    );
    const waterRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'FountainWater',
      [0, 0.034, 0],
      [3.6, 0.03, 3.6],
      waterMat,
      false
    );

    const spouts: Array<[number, number]> = [
      [-1.75, 0],
      [1.75, 0],
      [0, -1.75],
      [0, 1.75],
    ];
    for (let i = 0; i < spouts.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        `Spout_${i}`,
        [spouts[i][0], 0.065, spouts[i][1]],
        [0.42, 0.08, 0.42],
        goldMat,
        false
      );
    }

    const crystal = VisualFactory.createPrimitiveVisual(
      'cube',
      group,
      'SolarCrystal',
      [0, 0.52, 0],
      [0.42, 0.42, 0.42],
      crystalMat,
      false
    );
    setUnityEuler(crystal, 35, 45, 35);

    const chargeRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'SolarChargeRing',
      [0, 0.052, 0],
      [0.4, 0.025, 0.4],
      chargeMat,
      false
    );
    chargeRing.visible = false;

    return new SunstoneFountain(
      center.clone(),
      crystal,
      crystalMat,
      chargeRing,
      chargeMat,
      waterRing,
      style
    );
  }

  update(dt: number, elapsedScaled: number, gameplayActive: boolean, fighters: readonly ArenaFighterRef[]): void {
    this.crystal.rotation.y += ((85 * Math.PI) / 180) * dt;
    this.waterRing.rotation.y -= ((18 * Math.PI) / 180) * dt;

    if (this.cooldown > 0) {
      this.cooldown = Math.max(0, this.cooldown - dt);
      this.crystal.position.y = 0.34 + Math.sin(elapsedScaled * 2.5) * 0.05;
      this.crystalMat.color.setRGB(this.cooldownColor.r, this.cooldownColor.g, this.cooldownColor.b);
      this.crystalMat.emissive.setRGB(
        this.cooldownColor.r * 0.45,
        this.cooldownColor.g * 0.45,
        this.cooldownColor.b * 0.45
      );
      this.crystalMat.emissiveIntensity = 0.45;
      this.chargeRing.visible = false;
      this.charge = 0;
      return;
    }

    this.crystal.position.y = 0.54 + Math.sin(elapsedScaled * 3.8) * 0.09;
    this.crystalMat.color.setRGB(this.readyColor.r, this.readyColor.g, this.readyColor.b);
    this.crystalMat.emissive.setRGB(this.readyEmissive.r, this.readyEmissive.g, this.readyEmissive.b);
    this.crystalMat.emissiveIntensity = 0.85 + Math.sin(elapsedScaled * 4.5) * 0.2;

    if (!gameplayActive) {
      this.chargeRing.visible = false;
      return;
    }

    let occupant: ArenaFighterRef | null = null;
    let occupantCount = 0;
    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dist = Math.hypot(f.position.x - this.center.x, f.position.z - this.center.z);
      if (dist <= 2.15) {
        occupant = f;
        occupantCount++;
      }
    }

    if (occupantCount === 1 && occupant) {
      if (this.chargingFighter !== occupant) {
        this.chargingFighter = occupant;
      }
      this.charge = Math.min(1, this.charge + dt / 1.6);
      this.chargeRing.visible = true;
      const ringSize = 0.8 + this.charge * 3.5;
      this.chargeRing.scale.set(ringSize, 0.025, ringSize);
      this.chargeMat.opacity = 0.35 + this.charge * 0.45;

      if (this.charge >= 1) {
        this.erupt(occupant, fighters);
      }
    } else if (occupantCount > 1) {
      this.chargeRing.visible = this.charge > 0.02;
    } else {
      this.chargingFighter = null;
      this.charge = Math.max(0, this.charge - dt * 0.85);
      this.chargeRing.visible = this.charge > 0.02;
      if (this.chargeRing.visible) {
        const ringSize = 0.8 + this.charge * 3.5;
        this.chargeRing.scale.set(ringSize, 0.025, ringSize);
      }
    }
  }

  private erupt(champion: ArenaFighterRef, fighters: readonly ArenaFighterRef[]): void {
    this.charge = 0;
    this.cooldown = 9.0;
    this.chargingFighter = null;
    this.chargeRing.visible = false;

    champion.grantAegisWard(2.5);
    FloatingTextOverlay.spawn(champion.position, this.calloutText, this.wardColor, 1.15);
    VisualFactory.spawnRingPulse(
      this.center,
      rgb(this.wardColor.r, this.wardColor.g, this.wardColor.b, 0.9),
      0.6,
      5.5,
      0.42
    );
    VisualFactory.spawnBurst(
      new THREE.Vector3(this.center.x, 0.85, this.center.z),
      this.wardColor,
      18,
      10,
      0.42,
      0.22
    );
    SoundFX.play(SfxType.AbilityTemplar, 0.88);
    CameraRig.addShake(0.35, 0.1);

    for (const f of fighters) {
      if (!f.isAlive || f === champion) continue;
      const dx = f.position.x - this.center.x;
      const dz = f.position.z - this.center.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 5.5) {
        const nx = dist > 0.01 ? dx / dist : 0;
        const nz = dist > 0.01 ? dz / dist : 1;
        f.applyKnockback(new THREE.Vector3(nx * 13.0, 0, nz * 13.0));
        VisualFactory.spawnBurst(
          new THREE.Vector3(f.position.x, 0.6, f.position.z),
          this.wardColor,
          8,
          6,
          0.25,
          0.16
        );
      }
    }
  }
}

export type LaunchPadShapeStyle = 'wind_rune' | 'arcane_glyph' | 'spore_cap';

export interface LaunchPadStyle {
  rimColor?: RgbaColor;
  baseColor?: RgbaColor;
  runeColor?: RgbaColor;
  runeEmissive?: RgbaColor;
  calloutText?: string;
  launchSpeed?: number;
  projectileBoost?: number;
  shapeStyle?: LaunchPadShapeStyle;
}

/**
 * Quadrant Boost Pad / Bounce Shroom:
 * Launches fighters along their facing direction and supercharges passing projectiles!
 */
export class SunstoneLaunchPad {
  private readonly position: THREE.Vector3;
  private readonly spinRune: THREE.Mesh;
  private readonly runeMat: THREE.MeshStandardMaterial;
  private readonly shapeStyle: LaunchPadShapeStyle;
  private readonly readyColor: RgbaColor;
  private readonly calloutText: string;
  private readonly launchSpeed: number;
  private readonly projectileBoost: number;
  private cooldown = 0;
  private bounceAnim = 0;
  private projectileCooldowns = new WeakMap<object, number>();

  private constructor(
    position: THREE.Vector3,
    spinRune: THREE.Mesh,
    runeMat: THREE.MeshStandardMaterial,
    style: LaunchPadStyle
  ) {
    this.position = position;
    this.spinRune = spinRune;
    this.runeMat = runeMat;
    this.shapeStyle = style.shapeStyle ?? 'wind_rune';
    this.readyColor = style.runeColor ?? rgb(0.26, 0.96, 0.88);
    this.calloutText = style.calloutText ?? 'WIND BOOST!';
    this.launchSpeed = style.launchSpeed ?? 16.5;
    this.projectileBoost = style.projectileBoost ?? 1.38;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    style: LaunchPadStyle = {}
  ): SunstoneLaunchPad {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0.025, pos.z);
    parent.add(group);

    const shapeStyle = style.shapeStyle ?? 'wind_rune';
    const rimCol = style.rimColor ?? rgb(0.92, 0.74, 0.25);
    const baseCol = style.baseColor ?? rgb(0.14, 0.56, 0.72);
    const runeCol = style.runeColor ?? rgb(0.26, 0.96, 0.88);
    const runeEm = style.runeEmissive ?? rgb(0.28, 1.15, 0.98);

    const rimMat = VisualFactory.createLitMaterial(rimCol, 0.6, 0.75);
    const baseMat = VisualFactory.createLitMaterial(baseCol, 0.25, 0.75);
    const runeMat = VisualFactory.createUniqueLitMaterial(runeCol, 0.3, 0.85, runeEm);

    let spinRune: THREE.Mesh;
    if (shapeStyle === 'spore_cap') {
      // Wildwood bioluminescent bounce-shroom
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        'MossRing',
        [0, 0, 0],
        [2.1, 0.03, 2.1],
        rimMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        'ShroomStem',
        [0, 0.08, 0],
        [0.95, 0.14, 0.95],
        baseMat,
        false
      );
      spinRune = VisualFactory.createPrimitiveVisual(
        'sphere',
        group,
        'SporeCap',
        [0, 0.16, 0],
        [1.85, 0.42, 1.85],
        runeMat,
        false
      );
    } else {
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        'PadRim',
        [0, 0, 0],
        [2.1, 0.025, 2.1],
        rimMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        'PadBase',
        [0, 0.015, 0],
        [1.75, 0.025, 1.75],
        baseMat,
        false
      );
      spinRune = VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        'WindRuneCross',
        [0, 0.032, 0],
        shapeStyle === 'arcane_glyph' ? [1.22, 0.022, 1.22] : [1.05, 0.02, 1.05],
        runeMat,
        false
      );
      if (shapeStyle === 'arcane_glyph') {
        setUnityEuler(spinRune, 0, 45, 0);
      }
    }

    return new SunstoneLaunchPad(new THREE.Vector3(pos.x, 0.05, pos.z), spinRune, runeMat, style);
  }

  update(
    dt: number,
    nowSec: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    const ready = this.cooldown <= 0;
    if (this.shapeStyle === 'spore_cap') {
      if (this.bounceAnim > 0) {
        this.bounceAnim = Math.max(0, this.bounceAnim - dt * 3.5);
        const s = 1 + Math.sin(this.bounceAnim * Math.PI) * 0.28;
        this.spinRune.scale.set(1.85 * s, 0.42 * (1.25 - 0.25 * s), 1.85 * s);
      } else {
        const breathe = 1 + Math.sin(nowSec * 3.2 + this.position.x) * 0.04;
        this.spinRune.scale.set(1.85 * breathe, 0.42, 1.85 * breathe);
      }
    } else {
      this.spinRune.rotation.y += (((ready ? 135 : 30) * Math.PI) / 180) * dt;
    }

    if (this.cooldown > 0) {
      this.cooldown = Math.max(0, this.cooldown - dt);
      this.runeMat.color.setRGB(
        this.readyColor.r * 0.42,
        this.readyColor.g * 0.42,
        this.readyColor.b * 0.42
      );
      this.runeMat.emissiveIntensity = 0.2;
    } else {
      this.runeMat.color.setRGB(this.readyColor.r, this.readyColor.g, this.readyColor.b);
      this.runeMat.emissiveIntensity = 0.85;
    }

    if (!gameplayActive) return;

    for (const p of projectiles) {
      const readyAt = this.projectileCooldowns.get(p) ?? 0;
      if (nowSec < readyAt) continue;
      const dist = Math.hypot(p.position.x - this.position.x, p.position.z - this.position.z);
      if (dist <= 1.35) {
        this.projectileCooldowns.set(p, nowSec + 0.6);
        p.boostSpeed(this.projectileBoost);
        VisualFactory.spawnRingPulse(
          this.position,
          rgb(this.readyColor.r, this.readyColor.g, this.readyColor.b, 0.85),
          0.25,
          1.5,
          0.24
        );
        SoundFX.play(SfxType.ShrinePickup, 0.42, 0.14);
      }
    }

    if (this.cooldown > 0) return;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dist = Math.hypot(f.position.x - this.position.x, f.position.z - this.position.z);
      if (dist <= 1.25) {
        const dir = f.facingDirection.clone();
        dir.y = 0;
        if (dir.lengthSq() < 0.01) dir.set(0, 0, 1);
        dir.normalize();

        f.applyKnockback(dir.multiplyScalar(this.launchSpeed));
        this.cooldown = 2.8;
        this.bounceAnim = 1.0;
        VisualFactory.spawnBurst(
          new THREE.Vector3(this.position.x, 0.5, this.position.z),
          this.readyColor,
          12,
          8,
          0.3,
          0.18
        );
        VisualFactory.spawnRingPulse(
          this.position,
          rgb(this.readyColor.r, this.readyColor.g, this.readyColor.b, 0.9),
          0.3,
          2.0,
          0.28
        );
        FloatingTextOverlay.spawn(f.position, this.calloutText, this.readyColor, 0.85);
        SoundFX.play(SfxType.Dash, 0.85, 0.12);
        break;
      }
    }
  }
}

export interface BarrelCallbacks {
  resolveObstacleBounce(x: number, z: number, radius: number): { x: number; z: number };
  onUnblockCollider(barrel: AlchemistBarrel): void;
  onReregisterCollider(barrel: AlchemistBarrel): void;
  smashCrates(cx: number, cz: number, radius: number, instigator: AllyComparable | null): void;
}

export type BarrelShapeStyle = 'barrel' | 'spore_pod';

export interface BarrelStyle {
  bodyColor?: RgbaColor;
  hoopColor?: RgbaColor;
  sparkColor?: RgbaColor;
  warningColor?: RgbaColor;
  sourceLabel?: string;
  shapeStyle?: BarrelShapeStyle;
}

/**
 * Volatile Alchemist Barrel / Naval Powder Keg / Thorn-Pod:
 * Striking or shooting it ignites the fuse and launches it sliding & ricocheting across the arena
 * before detonating for 1 damage + knockback, shattering nearby crates, and chain-igniting neighbors!
 */
export class AlchemistBarrel {
  readonly homePos: THREE.Vector3;
  readonly position: THREE.Vector3;
  readonly name: string;

  private readonly group: THREE.Group;
  private readonly bodyMesh: THREE.Mesh;
  private readonly bodyMat: THREE.MeshStandardMaterial;
  private readonly fuseSpark: THREE.Mesh;
  private readonly warningRing: THREE.Mesh;
  private readonly warningMat: THREE.MeshBasicMaterial;
  private readonly callbacks: BarrelCallbacks;
  private readonly baseScale: [number, number, number];
  private readonly sourceLabel: string;

  private alive = true;
  private ignited = false;
  private fuseTimer = 0;
  private respawnTimer = 0;
  private slideVel = new THREE.Vector3();
  private instigator: AllyComparable | null = null;

  private constructor(
    homePos: THREE.Vector3,
    name: string,
    group: THREE.Group,
    bodyMesh: THREE.Mesh,
    bodyMat: THREE.MeshStandardMaterial,
    fuseSpark: THREE.Mesh,
    warningRing: THREE.Mesh,
    warningMat: THREE.MeshBasicMaterial,
    callbacks: BarrelCallbacks,
    baseScale: [number, number, number],
    sourceLabel: string
  ) {
    this.homePos = homePos.clone();
    this.position = homePos.clone();
    this.name = name;
    this.group = group;
    this.bodyMesh = bodyMesh;
    this.bodyMat = bodyMat;
    this.fuseSpark = fuseSpark;
    this.warningRing = warningRing;
    this.warningMat = warningMat;
    this.callbacks = callbacks;
    this.baseScale = baseScale;
    this.sourceLabel = sourceLabel;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    callbacks: BarrelCallbacks,
    style: BarrelStyle = {}
  ): AlchemistBarrel {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0, pos.z);
    parent.add(group);

    const shapeStyle = style.shapeStyle ?? 'barrel';
    const bodyCol = style.bodyColor ?? rgb(0.76, 0.16, 0.14);
    const hoopCol = style.hoopColor ?? rgb(0.92, 0.72, 0.22);
    const sparkCol = style.sparkColor ?? rgb(1.0, 0.56, 0.12);
    const warningCol = style.warningColor ?? rgb(1.0, 0.42, 0.1, 0.45);
    const sourceLabel = style.sourceLabel ?? 'Alchemist Barrel';

    const bodyMat = VisualFactory.createUniqueLitMaterial(bodyCol, 0.12, 0.35);
    const hoopMat = VisualFactory.createLitMaterial(hoopCol, 0.72, 0.68);
    const sealMat = VisualFactory.createLitMaterial(
      sparkCol,
      0.2,
      0.8,
      rgb(sparkCol.r * 1.35, sparkCol.g * 1.35, sparkCol.b * 1.35)
    );
    const warningMat = VisualFactory.createTransparentMaterial(warningCol);

    let bodyMesh: THREE.Mesh;
    let baseScale: [number, number, number];
    let fuseSpark: THREE.Mesh;

    if (shapeStyle === 'spore_pod') {
      baseScale = [1.18, 1.18, 1.18];
      bodyMesh = VisualFactory.createPrimitiveVisual(
        'sphere',
        group,
        'SporePodBody',
        [0, 0.62, 0],
        baseScale,
        bodyMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        bodyMesh,
        'PodVineCollar',
        [0, -0.35, 0],
        [1.04, 0.12, 1.04],
        hoopMat,
        false
      );
      fuseSpark = VisualFactory.createPrimitiveVisual(
        'sphere',
        bodyMesh,
        'FuseSpark',
        [0, 0.55, 0],
        [0.28, 0.28, 0.28],
        sealMat,
        false
      );
    } else {
      baseScale = [1.08, 0.68, 1.08];
      bodyMesh = VisualFactory.createPrimitiveVisual(
        'cylinder',
        group,
        'BarrelBody',
        [0, 0.68, 0],
        baseScale,
        bodyMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        bodyMesh,
        'BrassHoopTop',
        [0, 0.55, 0],
        [1.06, 0.12, 1.06],
        hoopMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        bodyMesh,
        'BrassHoopBot',
        [0, -0.55, 0],
        [1.06, 0.12, 1.06],
        hoopMat,
        false
      );
      fuseSpark = VisualFactory.createPrimitiveVisual(
        'sphere',
        bodyMesh,
        'FuseSpark',
        [0, 1.15, 0],
        [0.26, 0.26, 0.26],
        sealMat,
        false
      );
    }

    const warningRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'ExplosionWarning',
      [0, 0.04, 0],
      [6.8, 0.02, 6.8],
      warningMat,
      false
    );
    warningRing.visible = false;

    return new AlchemistBarrel(
      pos,
      name,
      group,
      bodyMesh,
      bodyMat,
      fuseSpark,
      warningRing,
      warningMat,
      callbacks,
      baseScale,
      sourceLabel
    );
  }

  get isAlive(): boolean {
    return this.alive;
  }

  get isIgnited(): boolean {
    return this.ignited;
  }

  ignite(
    hitDir: THREE.Vector3,
    instigator: AllyComparable | null,
    immediate = false,
    customFuseSec = 0.55
  ): void {
    if (!this.alive) return;

    if (immediate) {
      this.ignited = true;
      this.fuseTimer = 0.01;
      this.instigator = instigator;
      this.callbacks.onUnblockCollider(this);
      return;
    }

    if (this.ignited) {
      // Extra knock accelerates slide
      const dir = new THREE.Vector3(hitDir.x, 0, hitDir.z);
      if (dir.lengthSq() > 0.001) {
        dir.normalize();
        this.slideVel.addScaledVector(dir, 4.5);
      }
      return;
    }

    this.ignited = true;
    this.fuseTimer = customFuseSec;
    this.instigator = instigator;

    const dir = new THREE.Vector3(hitDir.x, 0, hitDir.z);
    if (dir.lengthSq() < 0.001) dir.set(0, 0, 1);
    dir.normalize();
    this.slideVel.copy(dir).multiplyScalar(8.5);

    this.warningRing.visible = true;
    this.callbacks.onUnblockCollider(this);
    SoundFX.play(SfxType.FireballCast, 0.52, 0.12);
    VisualFactory.spawnBurst(
      new THREE.Vector3(this.position.x, 1.15, this.position.z),
      rgb(1, 0.62, 0.14),
      6,
      5,
      0.22,
      0.14
    );
  }

  update(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    barrels: readonly AlchemistBarrel[]
  ): void {
    if (!this.alive) {
      if (!gameplayActive) return;
      this.respawnTimer -= dt;
      if (this.respawnTimer <= 0) {
        let blocked = false;
        for (const f of fighters) {
          if (!f.isAlive) continue;
          if (Math.hypot(f.position.x - this.homePos.x, f.position.z - this.homePos.z) < 1.5) {
            blocked = true;
            break;
          }
        }
        if (!blocked) {
          this.respawn();
        } else {
          this.respawnTimer = 0.5;
        }
      }
      return;
    }

    if (!this.ignited) {
      const sparkScale = 0.24 + Math.sin(elapsedScaled * 9) * 0.04;
      this.fuseSpark.scale.set(sparkScale, sparkScale, sparkScale);
      return;
    }

    if (!gameplayActive) return;

    this.fuseTimer -= dt;

    // Slide & ricochet off courtyard walls and pillars
    const nextX = this.position.x + this.slideVel.x * dt;
    const nextZ = this.position.z + this.slideVel.z * dt;
    const resolved = this.callbacks.resolveObstacleBounce(nextX, nextZ, 0.62);

    if (Math.abs(resolved.x - nextX) > 0.001) this.slideVel.x = -this.slideVel.x * 0.8;
    if (Math.abs(resolved.z - nextZ) > 0.001) this.slideVel.z = -this.slideVel.z * 0.8;

    this.position.set(resolved.x, 0, resolved.z);
    this.group.position.set(resolved.x, 0, resolved.z);
    this.slideVel.multiplyScalar(Math.max(0, 1 - 1.8 * dt));

    // Visual swell & flash before detonation
    const pulse = 0.5 + 0.5 * Math.sin(elapsedScaled * 34);
    const swell = 1.0 + (1 - Math.max(0, this.fuseTimer) / 0.55) * 0.22;
    this.bodyMesh.scale.set(
      this.baseScale[0] * swell,
      this.baseScale[1] * swell,
      this.baseScale[2] * swell
    );
    this.bodyMat.emissive.setRGB(1.0, 0.36, 0.05);
    this.bodyMat.emissiveIntensity = 0.35 + pulse * 0.9;
    this.warningMat.opacity = 0.28 + pulse * 0.34;
    const ringScale = 4.6 + (1 - Math.max(0, this.fuseTimer) / 0.55) * 2.2;
    this.warningRing.scale.set(ringScale, 0.02, ringScale);

    // Impact detonation if sliding into a rival
    if (this.fuseTimer < 0.46) {
      for (const f of fighters) {
        if (!f.isAlive) continue;
        if (Math.hypot(f.position.x - this.position.x, f.position.z - this.position.z) <= 0.95) {
          this.fuseTimer = 0;
          break;
        }
      }
    }

    if (this.fuseTimer <= 0) {
      this.detonate(fighters, barrels);
    }
  }

  private detonate(fighters: readonly ArenaFighterRef[], barrels: readonly AlchemistBarrel[]): void {
    this.alive = false;
    this.ignited = false;
    this.respawnTimer = 14.0;
    this.group.visible = false;
    this.warningRing.visible = false;

    const r = 3.4;
    const center = new THREE.Vector3(this.position.x, 0.55, this.position.z);
    VisualFactory.spawnBurst(center, rgb(1.0, 0.48, 0.1), 18, 10.5, 0.38, 0.24);
    VisualFactory.spawnRingPulse(this.position, rgb(1.0, 0.38, 0.08, 0.9), 0.4, r, 0.32);
    SoundFX.play(SfxType.FireballExplode, 0.92);
    CameraRig.addShake(0.65, 0.14);

    // Shatter nearby crates
    this.callbacks.smashCrates(this.position.x, this.position.z, r, this.instigator);

    // Chain-ignite neighboring barrels
    for (const b of barrels) {
      if (b === this || !b.alive || b.ignited) continue;
      const dx = b.position.x - this.position.x;
      const dz = b.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 3.6) {
        const dir =
          dist > 0.01 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        b.ignite(dir, this.instigator, false, 0.18);
      }
    }

    // Damage & blast fighters
    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= r) {
        const pushDir =
          dist > 0.01 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        f.receiveHit(this.instigator, pushDir, 1, this.sourceLabel);
      }
    }
  }

  private respawn(): void {
    this.alive = true;
    this.ignited = false;
    this.slideVel.set(0, 0, 0);
    this.position.copy(this.homePos);
    this.group.position.copy(this.homePos);
    this.bodyMesh.scale.set(this.baseScale[0], this.baseScale[1], this.baseScale[2]);
    this.bodyMat.emissive.setRGB(0, 0, 0);
    this.bodyMat.emissiveIntensity = 0;
    this.warningRing.visible = false;
    this.group.visible = true;
    this.callbacks.onReregisterCollider(this);
    VisualFactory.spawnRingPulse(this.homePos, rgb(1.0, 0.72, 0.2, 0.75), 0.25, 1.5, 0.3);
  }
}

export type FoliageShapeStyle = 'flower_bush' | 'sea_reeds' | 'crystal_fern' | 'autumn_bramble';

export interface FoliageStyle {
  leafDarkColor?: RgbaColor;
  leafBrightColor?: RgbaColor;
  shapeStyle?: FoliageShapeStyle;
}

/**
 * Reactive Courtyard Flower Bed / Coastal Reeds / Crystal Fern / Autumn Bramble:
 * Springs away when fighters or projectiles brush through it and scatters colorful petals/sparks!
 */
export class InteractiveFoliage {
  private readonly position: THREE.Vector3;
  private readonly swayGroup: THREE.Group;
  private readonly petalColor: RgbaColor;
  private tiltX = 0;
  private tiltZ = 0;
  private velX = 0;
  private velZ = 0;
  private burstCooldown = 0;

  private constructor(position: THREE.Vector3, swayGroup: THREE.Group, petalColor: RgbaColor) {
    this.position = position;
    this.swayGroup = swayGroup;
    this.petalColor = petalColor;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    petalColor: RgbaColor,
    name: string,
    style: FoliageStyle = {}
  ): InteractiveFoliage {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0, pos.z);
    parent.add(group);

    const swayGroup = new THREE.Group();
    group.add(swayGroup);

    const shapeStyle = style.shapeStyle ?? 'flower_bush';
    const leafDarkCol = style.leafDarkColor ?? rgb(0.14, 0.48, 0.2);
    const leafBrightCol = style.leafBrightColor ?? rgb(0.24, 0.64, 0.28);

    const leafDark = VisualFactory.createLitMaterial(leafDarkCol, 0.05, 0.3);
    const leafBright = VisualFactory.createLitMaterial(leafBrightCol, 0.05, 0.35);
    const blossomMat = VisualFactory.createLitMaterial(
      petalColor,
      0.15,
      0.55,
      shapeStyle === 'crystal_fern'
        ? rgb(petalColor.r * 0.9, petalColor.g * 0.9, petalColor.b * 0.9)
        : undefined
    );

    if (shapeStyle === 'sea_reeds') {
      // Tall swaying coastal reeds & cattails
      VisualFactory.createPrimitiveVisual(
        'sphere',
        swayGroup,
        'ReedMound',
        [0, 0.16, 0],
        [1.05, 0.32, 1.05],
        leafDark,
        false
      );
      const stalks: Array<[number, number, number, number]> = [
        [-0.22, 0.52, 0.12, 0.1],
        [0.18, 0.6, -0.14, -0.08],
        [-0.04, 0.56, -0.2, 0.06],
        [0.12, 0.48, 0.22, -0.1],
      ];
      for (let i = 0; i < stalks.length; i++) {
        const [sx, sy, sz, tilt] = stalks[i];
        const stalk = VisualFactory.createPrimitiveVisual(
          'cylinder',
          swayGroup,
          `ReedStalk_${i}`,
          [sx, sy * 0.55, sz],
          [0.1, sy, 0.1],
          leafBright,
          false
        );
        setUnityEuler(stalk, tilt * 60, i * 40, tilt * 40);
        VisualFactory.createPrimitiveVisual(
          'capsule',
          swayGroup,
          `Cattail_${i}`,
          [sx, sy + 0.06, sz],
          [0.14, 0.14, 0.14],
          blossomMat,
          false
        );
      }
    } else if (shapeStyle === 'crystal_fern') {
      // Faceted arcane crystal fern fronds
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        swayGroup,
        'CrystalBase',
        [0, 0.12, 0],
        [0.95, 0.12, 0.95],
        leafDark,
        false
      );
      const shards: Array<[number, number, number, number, number]> = [
        [0, 0.46, 0, 0, 0],
        [-0.26, 0.36, 0.16, 20, -18],
        [0.24, 0.38, -0.18, -18, 22],
        [0.12, 0.34, 0.24, 24, 15],
      ];
      for (let i = 0; i < shards.length; i++) {
        const [cx, cy, cz, rx, rz] = shards[i];
        const shard = VisualFactory.createPrimitiveVisual(
          'cone',
          swayGroup,
          `CrystalFrond_${i}`,
          [cx, cy, cz],
          [0.32, 0.72, 0.32],
          i === 0 ? blossomMat : leafBright,
          false
        );
        setUnityEuler(shard, rx, i * 45, rz);
      }
    } else {
      // Flower bush (Map 1) or Autumn Bramble & Glow-Caps (Map 4)
      VisualFactory.createPrimitiveVisual(
        'sphere',
        swayGroup,
        'BushBase',
        [0, 0.28, 0],
        [1.15, 0.56, 1.15],
        leafDark,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        swayGroup,
        'BushCrown',
        [0.14, 0.38, -0.1],
        [0.78, 0.46, 0.78],
        leafBright,
        false
      );

      const flowers: Array<[number, number, number]> = [
        [-0.26, 0.52, 0.16],
        [0.24, 0.56, -0.18],
        [0.04, 0.58, 0.26],
        [-0.12, 0.5, -0.24],
      ];
      for (let i = 0; i < flowers.length; i++) {
        VisualFactory.createPrimitiveVisual(
          'sphere',
          swayGroup,
          `Flower_${i}`,
          flowers[i],
          shapeStyle === 'autumn_bramble' ? [0.26, 0.2, 0.26] : [0.22, 0.18, 0.22],
          blossomMat,
          false
        );
      }
    }

    return new InteractiveFoliage(pos.clone(), swayGroup, petalColor);
  }

  update(
    dt: number,
    elapsedScaled: number,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    if (this.burstCooldown > 0) this.burstCooldown -= dt;

    let pushed = false;
    let pushX = 0;
    let pushZ = 0;

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dx = this.position.x - f.position.x;
      const dz = this.position.z - f.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 1.45) {
        pushed = true;
        if (dist > 0.01) {
          pushX += (dx / dist) * 0.45;
          pushZ += (dz / dist) * 0.45;
        }
      }
    }

    for (const p of projectiles) {
      const dx = this.position.x - p.position.x;
      const dz = this.position.z - p.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= 1.45) {
        pushed = true;
        if (dist > 0.01) {
          pushX += (dx / dist) * 0.55;
          pushZ += (dz / dist) * 0.55;
        }
      }
    }

    if (pushed) {
      this.velX += pushZ * 18 * dt;
      this.velZ -= pushX * 18 * dt;
      if (this.burstCooldown <= 0) {
        this.burstCooldown = 0.55;
        VisualFactory.spawnBurst(
          new THREE.Vector3(this.position.x, 0.5, this.position.z),
          this.petalColor,
          6,
          4.2,
          0.42,
          0.11
        );
      }
    }

    const breezeX = Math.sin(elapsedScaled * 2.2 + this.position.x * 0.4) * 0.04;
    const breezeZ = Math.cos(elapsedScaled * 1.9 + this.position.z * 0.4) * 0.04;

    this.velX += (breezeX - this.tiltX) * 48 * dt;
    this.velZ += (breezeZ - this.tiltZ) * 48 * dt;
    const damp = Math.max(0, 1 - 9 * dt);
    this.velX *= damp;
    this.velZ *= damp;
    this.tiltX = Math.max(-0.48, Math.min(0.48, this.tiltX + this.velX * dt));
    this.tiltZ = Math.max(-0.48, Math.min(0.48, this.tiltZ + this.velZ * dt));

    this.swayGroup.rotation.x = this.tiltX;
    this.swayGroup.rotation.z = this.tiltZ;
  }
}

export interface GeyserStyle {
  rimColor?: RgbaColor;
  grateColor?: RgbaColor;
  waterColor?: RgbaColor;
  burstColor?: RgbaColor;
  cycleDuration?: number;
  phaseOffset?: number;
  knockbackForce?: number;
  radius?: number;
}

/**
 * Interactive Tidal Geyser Vent (Sunken Moat Keep):
 * Bubbles softly, rumbles with an expanding froth warning ring for 0.9s (either on cycle or when stepped on),
 * then erupts in a tall sea-spray column that blasts nearby fighters outward!
 */
export class GeyserVent {
  private readonly position: THREE.Vector3;
  private readonly grateMesh: THREE.Mesh;
  private readonly waterCore: THREE.Mesh;
  private readonly waterMat: THREE.MeshStandardMaterial;
  private readonly warningRing: THREE.Mesh;
  private readonly warningMat: THREE.MeshBasicMaterial;
  private readonly plumeMesh: THREE.Mesh;
  private readonly plumeMat: THREE.MeshBasicMaterial;

  private readonly cycleDuration: number;
  private readonly knockbackForce: number;
  private readonly radius: number;
  private readonly burstColor: RgbaColor;

  private state: 'idle' | 'warning' | 'erupting' = 'idle';
  private timer: number;
  private plumeTimer = 0;

  private constructor(
    position: THREE.Vector3,
    grateMesh: THREE.Mesh,
    waterCore: THREE.Mesh,
    waterMat: THREE.MeshStandardMaterial,
    warningRing: THREE.Mesh,
    warningMat: THREE.MeshBasicMaterial,
    plumeMesh: THREE.Mesh,
    plumeMat: THREE.MeshBasicMaterial,
    style: GeyserStyle
  ) {
    this.position = position;
    this.grateMesh = grateMesh;
    this.waterCore = waterCore;
    this.waterMat = waterMat;
    this.warningRing = warningRing;
    this.warningMat = warningMat;
    this.plumeMesh = plumeMesh;
    this.plumeMat = plumeMat;
    this.cycleDuration = style.cycleDuration ?? 6.5;
    this.knockbackForce = style.knockbackForce ?? 15.5;
    this.radius = style.radius ?? 2.65;
    this.burstColor = style.burstColor ?? rgb(0.55, 0.92, 1.0);
    this.timer = (style.phaseOffset ?? 0) % this.cycleDuration;
    if (this.timer < 0) this.timer += this.cycleDuration;
  }

  static create(
    parent: THREE.Object3D,
    pos: THREE.Vector3,
    name: string,
    style: GeyserStyle = {}
  ): GeyserVent {
    const group = new THREE.Group();
    group.name = name;
    group.position.set(pos.x, 0.02, pos.z);
    parent.add(group);

    const rimCol = style.rimColor ?? rgb(0.72, 0.52, 0.24);
    const grateCol = style.grateColor ?? rgb(0.24, 0.28, 0.34);
    const waterCol = style.waterColor ?? rgb(0.2, 0.82, 0.96);

    const rimMat = VisualFactory.createLitMaterial(rimCol, 0.65, 0.72);
    const grateMat = VisualFactory.createLitMaterial(grateCol, 0.35, 0.45);
    const waterMat = VisualFactory.createUniqueLitMaterial(
      waterCol,
      0.2,
      0.9,
      rgb(waterCol.r * 0.8, waterCol.g * 0.8, waterCol.b * 0.8)
    );
    const warningMat = VisualFactory.createTransparentMaterial(rgb(0.45, 0.94, 1.0, 0.48));
    const plumeMat = VisualFactory.createTransparentMaterial(rgb(0.72, 0.96, 1.0, 0.68));

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'GeyserRim',
      [0, 0, 0],
      [2.15, 0.03, 2.15],
      rimMat,
      false
    );
    const grateMesh = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'GeyserGrate',
      [0, 0.015, 0],
      [1.72, 0.028, 1.72],
      grateMat,
      false
    );
    const waterCore = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'GeyserWaterCore',
      [0, 0.026, 0],
      [1.22, 0.03, 1.22],
      waterMat,
      false
    );
    const warningRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'GeyserWarningRing',
      [0, 0.04, 0],
      [0.6, 0.02, 0.6],
      warningMat,
      false
    );
    warningRing.visible = false;

    const plumeMesh = VisualFactory.createPrimitiveVisual(
      'cylinder',
      group,
      'GeyserPlume',
      [0, 1.35, 0],
      [1.25, 1.35, 1.25],
      plumeMat,
      false
    );
    plumeMesh.visible = false;

    return new GeyserVent(
      new THREE.Vector3(pos.x, 0.02, pos.z),
      grateMesh,
      waterCore,
      waterMat,
      warningRing,
      warningMat,
      plumeMesh,
      plumeMat,
      style
    );
  }

  update(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[]
  ): void {
    if (this.state === 'erupting') {
      this.plumeTimer -= dt;
      const frac = Math.max(0, this.plumeTimer / 0.45);
      this.plumeMesh.visible = frac > 0;
      this.plumeMesh.scale.set(1.25 * (1 + (1 - frac) * 0.4), 1.45 * frac, 1.25 * (1 + (1 - frac) * 0.4));
      this.plumeMesh.position.y = 1.4 * frac;
      this.plumeMat.opacity = 0.68 * frac;
      if (this.plumeTimer <= 0) {
        this.state = 'idle';
        this.timer = 0;
        this.plumeMesh.visible = false;
      }
      return;
    }

    if (!gameplayActive) {
      this.warningRing.visible = false;
      this.plumeMesh.visible = false;
      const shimmer = 1 + Math.sin(elapsedScaled * 3 + this.position.x) * 0.05;
      this.waterCore.scale.set(1.22 * shimmer, 0.03, 1.22 * shimmer);
      return;
    }

    if (this.state === 'idle') {
      this.timer += dt;
      const shimmer = 1 + Math.sin(elapsedScaled * 4.5 + this.position.x) * 0.08;
      this.waterCore.scale.set(1.22 * shimmer, 0.03, 1.22 * shimmer);
      this.waterMat.emissiveIntensity = 0.55;

      // Trigger early if a fighter steps directly onto the ready vent
      let steppedOn = false;
      if (this.timer >= 1.8) {
        for (const f of fighters) {
          if (!f.isAlive) continue;
          const d = Math.hypot(f.position.x - this.position.x, f.position.z - this.position.z);
          if (d <= 1.15) {
            steppedOn = true;
            break;
          }
        }
      }

      if (steppedOn || this.timer >= this.cycleDuration - 0.9) {
        this.state = 'warning';
        this.timer = 0.9;
        this.warningRing.visible = true;
      }
      return;
    }

    // Warning state (0.9s telegraph)
    this.timer -= dt;
    const progress = 1 - Math.max(0, this.timer) / 0.9;
    const ringScale = 0.9 + progress * (this.radius * 2 - 0.9);
    this.warningRing.visible = true;
    this.warningRing.scale.set(ringScale, 0.02, ringScale);
    this.warningMat.opacity = 0.28 + progress * 0.45;
    this.waterMat.emissiveIntensity = 0.8 + progress * 0.9;
    this.grateMesh.position.y = 0.015 + Math.sin(elapsedScaled * 42) * 0.015;

    if (this.timer <= 0) {
      this.erupt(fighters);
    }
  }

  private erupt(fighters: readonly ArenaFighterRef[]): void {
    this.state = 'erupting';
    this.plumeTimer = 0.45;
    this.warningRing.visible = false;
    this.grateMesh.position.y = 0.015;
    this.plumeMesh.visible = true;

    VisualFactory.spawnBurst(
      new THREE.Vector3(this.position.x, 0.8, this.position.z),
      this.burstColor,
      18,
      10.5,
      0.42,
      0.22
    );
    VisualFactory.spawnRingPulse(
      this.position,
      rgb(this.burstColor.r, this.burstColor.g, this.burstColor.b, 0.9),
      0.4,
      this.radius * 1.15,
      0.34
    );
    SoundFX.play(SfxType.Dash, 0.9, -0.18);
    CameraRig.addShake(0.32, 0.09);

    for (const f of fighters) {
      if (!f.isAlive) continue;
      const dx = f.position.x - this.position.x;
      const dz = f.position.z - this.position.z;
      const dist = Math.hypot(dx, dz);
      if (dist <= this.radius) {
        let nx = 0;
        let nz = 1;
        if (dist > 0.08) {
          nx = dx / dist;
          nz = dz / dist;
        } else {
          const dir = f.facingDirection;
          const len = Math.hypot(dir.x, dir.z);
          if (len > 0.01) {
            nx = dir.x / len;
            nz = dir.z / len;
          }
        }
        f.applyKnockback(new THREE.Vector3(nx * this.knockbackForce, 0, nz * this.knockbackForce));
        FloatingTextOverlay.spawn(f.position, 'GEYSER BLAST!', this.burstColor, 0.9);
      }
    }
  }
}

export class RelicShrine {
  private static active: RelicShrine[] = [];

  readonly blessing: RelicBlessingType;
  private root: THREE.Group;
  private orb: THREE.Mesh;
  private color: RgbaColor;
  private destroyed = false;

  private constructor(
    root: THREE.Group,
    orb: THREE.Mesh,
    blessing: RelicBlessingType,
    color: RgbaColor
  ) {
    this.root = root;
    this.orb = orb;
    this.blessing = blessing;
    this.color = color;
  }

  static clearAll(): void {
    for (const s of RelicShrine.active) {
      s.destroy();
    }
    RelicShrine.active = [];
  }

  static spawnRandom(scene: THREE.Scene, pos: THREE.Vector3): RelicShrine {
    const pool = [
      RelicBlessingType.SplitRelic,
      RelicBlessingType.PhantomBlade,
      RelicBlessingType.GiantRelic,
      RelicBlessingType.HasteRune,
    ];
    const pick = pool[Math.floor(Math.random() * pool.length)];
    return RelicShrine.spawn(scene, pos, pick);
  }

  static spawn(scene: THREE.Scene, pos: THREE.Vector3, blessing: RelicBlessingType): RelicShrine {
    let col: RgbaColor;
    switch (blessing) {
      case RelicBlessingType.SplitRelic:
        col = rgb(1.0, 0.78, 0.18);
        break;
      case RelicBlessingType.PhantomBlade:
        col = rgb(0.72, 0.42, 1.0);
        break;
      case RelicBlessingType.GiantRelic:
        col = rgb(1.0, 0.34, 0.24);
        break;
      default:
        col = rgb(0.24, 0.96, 0.76);
        break;
    }

    const root = new THREE.Group();
    root.name = `RelicShrine_${RelicBlessingType[blessing]}`;
    root.position.set(pos.x, 0, pos.z);
    scene.add(root);

    const stoneMat = VisualFactory.createLitMaterial(rgb(0.32, 0.34, 0.4), 0.2, 0.4);
    const orbMat = VisualFactory.createLitMaterial(
      col,
      0.4,
      0.85,
      rgb(col.r * 1.5, col.g * 1.5, col.b * 1.5)
    );

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      root,
      'Pedestal',
      [0, 0.25, 0],
      [1.1, 0.25, 1.1],
      stoneMat,
      true
    );
    const orb = VisualFactory.createPrimitiveVisual(
      'cube',
      root,
      'RelicCrystal',
      [0, 1.05, 0],
      [0.52, 0.52, 0.52],
      orbMat,
      true
    );
    VisualFactory.spawnRingPulse(pos, col, 0.2, 2.0, 0.4);

    const shrine = new RelicShrine(root, orb, blessing, col);
    RelicShrine.active.push(shrine);
    return shrine;
  }

  static updateAll(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[]
  ): void {
    for (let i = RelicShrine.active.length - 1; i >= 0; i--) {
      const shrine = RelicShrine.active[i];
      if (shrine.destroyed) {
        RelicShrine.active.splice(i, 1);
        continue;
      }

      shrine.orb.rotation.x += ((40 * Math.PI) / 180) * dt;
      shrine.orb.rotation.y += ((110 * Math.PI) / 180) * dt;
      shrine.orb.rotation.z += ((25 * Math.PI) / 180) * dt;
      shrine.orb.position.y = 1.05 + Math.sin(elapsedScaled * 4) * 0.16;

      if (!gameplayActive) continue;

      for (const f of fighters) {
        if (!f.isAlive) continue;
        const dx = f.position.x - shrine.root.position.x;
        const dz = f.position.z - shrine.root.position.z;
        if (Math.hypot(dx, dz) <= 1.25) {
          f.grantRoundBlessing(shrine.blessing);
          VisualFactory.spawnBurst(
            new THREE.Vector3(shrine.root.position.x, 0.9, shrine.root.position.z),
            shrine.color,
            14,
            8,
            0.35,
            0.22
          );
          VisualFactory.spawnRingPulse(shrine.root.position, shrine.color, 0.3, 2.6, 0.32);
          SoundFX.play(SfxType.ShrinePickup, 0.9);
          shrine.destroy();
          RelicShrine.active.splice(i, 1);
          break;
        }
      }
    }
  }

  private destroy(): void {
    if (this.destroyed) return;
    this.destroyed = true;
    this.root.parent?.remove(this.root);
  }
}
