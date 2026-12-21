import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { weathered } from '../core/weathering';
import {
  battlement, landmark, wallRelief, ember, floatingCrystal, flowerBed, gardenTree, lowCover, pillarBody, rockyOutcrop,
  roofInlay, sparkle, towerGarden, towerRoof,
} from './arenaModels';
import { instanceDecor } from './arenaInstances';
import { ArenaRune, runeHints, runeRadius } from './arenaRunes';
import { mosaic } from './mosaic';
import { terrain } from './terrain';
import { ARENA_COUNT } from '../config/types';
import { ConfigManager } from '../config/configManager';
import { rgb, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable } from '../input/types';
import {
  AlchemistBarrel,
  ArenaFighterRef,
  ArenaProjectileRef,
  DestructibleCrate,
  InteractiveFoliage,
  MoatWaterHazard,
  ObstacleCollider,
  RelicShrine,
  RunicPortal,
  SunstoneFountain,
} from './arenaInteractables';
import {
  ArenaShapeKind,
  ArenaThemeBlueprint,
  ElevatedStructureSpec,
  getArenaThemeBlueprint,
  RampAxis,
  StairSide,
} from './arenaThemeBlueprints';

const ashlar = new RoundedBoxGeometry(1, 1, 1, 1, .075);
// A creased, split-ended pennant. The rear towers keep the cloth clear of play.
const pennant = new THREE.BufferGeometry();
pennant.setAttribute('position', new THREE.Float32BufferAttribute([
  0,0,0, 0,-1.45,0, 1.12,-.16,.26, 1.12,-1.49,.26,
  2.94,.08,-.08, 2.03,-.85,.04, 2.82,-1.31,-.12,
], 3));
pennant.setAttribute('uv', new THREE.Float32BufferAttribute([
  0,1, 0,0, .4,1, .4,0, 1,1, .72,.46, .96,0,
], 2));
pennant.setIndex([0,1,2, 2,1,3, 2,3,5, 2,5,4, 5,3,6]);
pennant.computeVertexNormals();

const armillaryRing = new THREE.TorusGeometry(1.12, 0.08, 6, 28);

export interface WallSegmentCollider {
  ax: number;
  az: number;
  bx: number;
  bz: number;
  nx: number;
  nz: number;
  tx: number;
  tz: number;
  len: number;
}

export interface SweepHitResult {
  hit: boolean;
  t: number;
  point: THREE.Vector3;
  collider: ObstacleCollider | null;
}

interface BannerSwayItem {
  pivot: THREE.Object3D;
  phase: number;
}

interface BrazierFlameItem {
  mesh: THREE.Mesh;
  baseY: number;
  phase: number;
}

interface SunMoteItem {
  mesh: THREE.Mesh;
  baseX: number;
  baseY: number;
  baseZ: number;
  phase: number;
  speed: number;
}

interface BobbingDecorItem {
  obj: THREE.Object3D;
  baseY: number;
  amp: number;
  speed: number;
  phase: number;
  spinY: number;
}

interface ThemeMaterials {
  tileA: THREE.Material;
  wall: THREE.Material;
  terrace: THREE.Material;
  trim: THREE.Material;
  accentPrimary: THREE.Material;
  accentSecondary: THREE.Material;
  accentTertiary: THREE.Material;
  cornice: THREE.Material;
  flameOuter: THREE.Material;
  flameCore: THREE.Material;
  slit: THREE.Material;
}

interface ElevatedPlatform {
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  topY: number;
}

export interface ElevatedAccessPoint {
  platMinX: number;
  platMaxX: number;
  platMinZ: number;
  platMaxZ: number;
  topY: number;
  stairEntryX: number;
  stairEntryZ: number;
}

interface ElevatedRamp {
  minX: number;
  maxX: number;
  minZ: number;
  maxZ: number;
  lowY: number;
  highY: number;
  rampAxis: RampAxis;
}

class ArenaBuilderImpl {
  private scene: THREE.Scene | null = null;
  private ambientLight: THREE.AmbientLight | null = null;
  private hemiLight: THREE.HemisphereLight | null = null;
  private sunLight: THREE.DirectionalLight | null = null;

  private floorMaterial?: THREE.MeshStandardMaterial;
  private arenaRoot: THREE.Group | null = null;
  private suddenDeathRing: THREE.Mesh | null = null;
  private spawnPoints: THREE.Vector3[] = [];
  private obstacles: ObstacleCollider[] = [];
  private arenaPolygon: Array<[number, number]> = [];
  private wallSegments: WallSegmentCollider[] = [];
  private elevatedPlatforms: ElevatedPlatform[] = [];
  private elevatedAccessPoints: ElevatedAccessPoint[] = [];
  private elevatedRamps: ElevatedRamp[] = [];
  private crates: DestructibleCrate[] = [];
  private portals: RunicPortal[] = [];
  private moats: MoatWaterHazard[] = [];

  private fountain: SunstoneFountain | null = null;
  private barrels: AlchemistBarrel[] = [];
  private runes: ArenaRune[] = [];
  private readonly runeBlocked = (a: ArenaFighterRef, b: ArenaFighterRef) =>
    this.isAttackBlocked(a.position.x, a.position.y + .8, a.position.z, b.position.x, b.position.y + .8, b.position.z);
  private foliage: InteractiveFoliage[] = [];
  private staticDecor = new THREE.Group();
  private animatedDecor = new THREE.Group();
  private syncAnimatedDecor?: () => void;
  private wavingBanners: BannerSwayItem[] = [];
  private brazierFlames: BrazierFlameItem[] = [];
  private driftingMotes: SunMoteItem[] = [];
  private bobbingDecor: BobbingDecorItem[] = [];

  private nextColliderId = 1;

  currentArenaName = 'Sunstone Courtyard';
  currentArenaThemeIndex = 1;

  attachScene(scene: THREE.Scene): void {
    this.scene = scene;
  }

  attachLighting(
    ambient: THREE.AmbientLight,
    hemi: THREE.HemisphereLight,
    sun: THREE.DirectionalLight
  ): void {
    this.ambientLight = ambient;
    this.hemiLight = hemi;
    this.sunLight = sun;
  }

  getThemeName(themeIndex: number): string {
    return getArenaThemeBlueprint(themeIndex).name;
  }

  getThemeSubtitle(themeIndex: number): string {
    return runeHints[getArenaThemeBlueprint(themeIndex).rune];
  }

  private createThemeMaterials(bp: ArenaThemeBlueprint): ThemeMaterials {
    const p = bp.palette;
    return {
      tileA: weathered(VisualFactory.createLitMaterial(p.tileA, 0.02, 0.18)),
      wall: weathered(VisualFactory.createLitMaterial(p.wall, 0.12, 0.32)),
      terrace: weathered(VisualFactory.createLitMaterial(p.terrace, 0.1, 0.28)),
      trim: weathered(VisualFactory.createLitMaterial(p.trim, 0.65, 0.78)),
      accentPrimary: weathered(VisualFactory.createLitMaterial(p.accentPrimary, 0.22, 0.65)),
      accentSecondary: weathered(VisualFactory.createLitMaterial(p.accentSecondary, 0.2, 0.58)),
      accentTertiary: weathered(VisualFactory.createLitMaterial(p.accentTertiary, 0.14, 0.48)),
      cornice: weathered(VisualFactory.createLitMaterial(p.cornice, 0.14, 0.38)),
      flameOuter: VisualFactory.createLitMaterial(
        p.flameOuter,
        0.1,
        0.8,
        rgb(p.flameOuter.r * 1.85, p.flameOuter.g * 1.65, p.flameOuter.b * 1.45)
      ),
      flameCore: VisualFactory.createLitMaterial(
        p.flameCore,
        0.1,
        0.9,
        rgb(p.flameCore.r * 2.0, p.flameCore.g * 1.9, p.flameCore.b * 1.6)
      ),
      slit: weathered(VisualFactory.createLitMaterial(rgb(0.12, 0.13, 0.18), 0.1, 0.2)),
    };
  }

  private applyBlueprintAtmosphere(bp: ArenaThemeBlueprint): void {
    if (!this.scene) return;
    const at = bp.atmosphere;
    this.scene.background = new THREE.Color(at.skyColor.r, at.skyColor.g, at.skyColor.b);
    this.scene.fog = at.fogColor
      ? new THREE.FogExp2(
          new THREE.Color(at.fogColor.r, at.fogColor.g, at.fogColor.b).getHex(),
          at.fogDensity * .72
        )
      : null;

    if (this.sunLight) {
      this.sunLight.color.setHex(at.sunColor).multiply(new THREE.Color(0xffecd4));
      this.sunLight.intensity = at.sunIntensity;
    }
    if (this.hemiLight) {
      this.hemiLight.color.setHex(at.hemiSkyColor);
      this.hemiLight.groundColor.setHex(at.hemiGroundColor);
      this.hemiLight.intensity = at.hemiIntensity;
    }
    if (this.ambientLight) {
      this.ambientLight.color.setHex(at.ambientColor);
      this.ambientLight.intensity = at.ambientIntensity * .77;
    }
  }

  buildArena(roundNumber = 1): void {
    if (!this.scene) return;

    if (this.arenaRoot) {
      this.floorMaterial?.map?.dispose();
      this.floorMaterial?.dispose();
      if (this.suddenDeathRing) (this.suddenDeathRing.material as THREE.Material).dispose();
      this.arenaRoot.traverse(obj => {
        if (obj instanceof THREE.Mesh && obj.geometry instanceof THREE.ExtrudeGeometry) obj.geometry.dispose();
        if (obj instanceof THREE.InstancedMesh) obj.dispose();
      });
      this.scene.remove(this.arenaRoot);
      this.arenaRoot = null;
    }
    RelicShrine.clearAll();

    this.arenaRoot = new THREE.Group();
    this.arenaRoot.name = 'MysticalArena';
    this.scene.add(this.arenaRoot);

    this.spawnPoints = [];
    this.obstacles = [];
    this.arenaPolygon = [];
    this.wallSegments = [];
    this.elevatedPlatforms = [];
    this.elevatedAccessPoints = [];
    this.elevatedRamps = [];
    this.crates = [];
    for (const portal of this.portals) portal.dispose();
    this.portals = [];
    for (const moat of this.moats) moat.dispose();
    this.moats = [];
    this.fountain = null;
    this.barrels = [];
    this.foliage = [];
    this.staticDecor = new THREE.Group();
    this.animatedDecor = new THREE.Group();
    this.wavingBanners = [];
    this.brazierFlames = [];
    this.driftingMotes = [];
    this.bobbingDecor = [];
    this.nextColliderId = 1;

    const cfg = ConfigManager.current.arena;
    const w = cfg.arenaWidth;
    const d = cfg.arenaDepth;

    const theme =
      cfg.arenaPreset === 0
        ? ((Math.max(1, roundNumber) - 1) % ARENA_COUNT) + 1
        : Math.max(1, Math.min(ARENA_COUNT, Math.round(cfg.arenaPreset)));

    // Limit prop density on compact custom floors.
    const themeSpec = getArenaThemeBlueprint(theme);
    const capacity = Math.floor(w * d / 90);
    const bp = {
      ...themeSpec,
      interactables: {
        ...themeSpec.interactables,
        moats: themeSpec.interactables.moats?.map(m => ({ ...m, width: m.width * Math.min(1, w / 36) })),
      },
      pillarLayout: themeSpec.pillarLayout.slice(0, capacity),
      crateLayout: themeSpec.crateLayout.slice(0, capacity),
    };
    this.currentArenaThemeIndex = bp.id;
    this.currentArenaName = bp.name;

    this.arenaPolygon = this.buildArenaPolygon(bp.shape, w, d);
    this.wallSegments = this.computeWallSegments(this.arenaPolygon);

    this.applyBlueprintAtmosphere(bp);
    const mats = this.createThemeMaterials(bp);

    this.buildSurroundings(bp, mats, w, d);
    this.buildHorizon(bp, w, d);
    this.buildPerimeterAndLandmarks(bp, mats, w, d);
    this.buildThemedPillars(bp, mats, w, d, cfg.pillarCount);
    this.buildElevatedStructures(bp, mats, w, d);
    this.buildBlueprintInteractables(bp, w, d, cfg.destructibleCrateCount);
    for (const [nx, nz] of bp.spawnLayout) {
      this.spawnPoints.push(this.clampToSafeArenaPoint(new THREE.Vector3(nx * w, 0, nz * d)));
    }

    // Bake the same resolved positions that trigger the powers in play.
    const radius = runeRadius(bp.rune, w, d);
    const pads = this.placeRunePads(bp, w, d, radius);
    this.buildFloorAndMosaic({ ...bp, pads }, w, d);
    const root = this.arenaRoot;
    this.runes = pads.map(([x, z], i) => new ArenaRune(root, bp.rune, x * w, z * d, i, radius));
    this.buildAmbientMotes(bp, w, d);
    instanceDecor(this.staticDecor, this.arenaRoot);
    this.staticDecor.clear();
    this.syncAnimatedDecor = instanceDecor(this.animatedDecor, this.arenaRoot, true);

    // Sudden Death Ring
    this.suddenDeathRing = VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.arenaRoot,
      'SuddenDeathRing',
      [0, 0.04, 0],
      [w * 2, 0.03, w * 2],
      VisualFactory.createTransparentMaterial(rgb(0.95, 0.18, 0.22, 0.24)),
      false
    );
    this.suddenDeathRing.visible = false;
  }

  private placeRunePads(bp: ArenaThemeBlueprint, w: number, d: number, radius: number): [number, number][] {
    const pads: [number, number][] = [];
    // Include the painted outline. Swimming bounds are inset from the water,
    // so measure from the blueprint and allow for the stone coping as well.
    const edge = radius * 1.065 + .08;
    const blocked = [
      ...this.elevatedRamps,
      ...(bp.interactables.moats ?? []).map(m => ({
        minX: m.nx * w - m.width / 2 - .4, maxX: m.nx * w + m.width / 2 + .4,
        minZ: (m.nz - m.depthFrac / 2) * d - .4, maxZ: (m.nz + m.depthFrac / 2) * d + .4,
      })),
    ];
    const fits = (x: number, z: number) =>
      this.isPointInsidePlayableFloor(x, z, edge + .2) &&
      !this.overlapsAnyObstacle(x, z, edge) &&
      !blocked.some(b => Math.hypot(
        Math.max(b.minX - x, 0, x - b.maxX),
        Math.max(b.minZ - z, 0, z - b.maxZ)
      ) < edge) &&
      !(this.fountain && Math.hypot(x, z) < edge + 2.2) &&
      !this.portals.some(p => Math.hypot(p.position.x - x, p.position.z - z) < edge + 1.3) &&
      !this.spawnPoints.some(p => Math.hypot(p.x - x, p.z - z) < edge + .8) &&
      !pads.some(([px, pz]) => Math.hypot(px * w - x, pz * d - z) < edge * 2);

    // Custom arena sizes compress distances between fixed-size objects. Search
    // outward from each authored center, omitting a seal only if none fits.
    const step = Math.min(.5, radius / 3);
    const diagonal = Math.hypot(w, d);
    for (const [nx, nz] of bp.pads) {
      search: for (let r = 0; r < diagonal; r += step) {
        const steps = Math.max(1, Math.ceil(2 * Math.PI * r / step));
        for (let i = 0; i < steps; i++) {
          const angle = i * 2 * Math.PI / steps;
          const x = nx * w + Math.cos(angle) * r;
          const z = nz * d + Math.sin(angle) * r;
          if (fits(x, z)) {
            pads.push([x / w, z / d]);
            break search;
          }
        }
      }
    }
    return pads;
  }

  private buildArenaPolygon(shape: ArenaShapeKind, w: number, d: number): Array<[number, number]> {
    const hw = w * 0.5;
    const hd = d * 0.5;
    let pts: Array<[number, number]>;

    if (typeof shape !== 'string') return shape.map(([x, z]) => [x * w, z * d]);
    switch (shape) {
      case 'chamfered_citadel': {
        const cx = hw * 0.76;
        const cz = hd * 0.72;
        pts = [
          [-cx, -hd],
          [hw * .65, -hd],
          [hw, -hd * .55],
          [hw, cz],
          [cx, hd],
          [-hw * .63, hd],
          [-hw, hd * .58],
          [-hw, -cz],
        ];
        break;
      }
      case 'harbor_cove': {
        // L/U cutaway fortress: large open ocean bay at (+X, -Z) and rocky inlet at (-X, +Z)
        const bayX = hw * 0.39;
        const bayZ = -hd * 0.25;
        const coveX = -hw * 0.58;
        const coveZ = hd * 0.42;
        pts = [
          [-hw, -hd],
          [bayX, -hd],
          [bayX, bayZ],
          [hw, bayZ],
          [hw, hd],
          [coveX, hd],
          [coveX, coveZ],
          [-hw, coveZ],
        ];
        break;
      }
      case 'cruciform_sanctum': {
        // 4-arm floating cross island with slightly wider NW observatory alcove
        const armX = hw * 0.55;
        const nwArmX = hw * 0.62;
        const armZ = hd * 0.51;
        pts = [
          [-armX, -hd],
          [armX, -hd],
          [armX, -armZ],
          [hw, -armZ],
          [hw, armZ],
          [armX, armZ],
          [armX, hd * .78],
          [hw * .4, hd],
          [-armX, hd],
          [-armX, armZ],
          [-hw, armZ],
          [-hw, -armZ],
          [-nwArmX, -armZ],
          [-nwArmX, -hd * 0.72],
          [-armX, -hd * 0.72],
        ];
        break;
      }
      case 'stepped_abbey': {
        // S-stepped woodland abbey: NW oak cliff cutout and SE bramble cliff cutout
        const nwX = -hw * 0.36;
        const nwZ = -hd * 0.27;
        const seX = hw * 0.41;
        const seZ = hd * 0.26;
        pts = [
          [nwX, -hd],
          [hw, -hd],
          [hw, seZ],
          [hw * .65, seZ],
          [seX, hd * .51],
          [seX, hd],
          [-hw, hd],
          [-hw, nwZ],
          [nwX, nwZ],
        ];
        break;
      }
    }

    // Ensure consistent CCW winding in (x, z) space
    let signedArea2 = 0;
    for (let i = 0; i < pts.length; i++) {
      const [x1, z1] = pts[i];
      const [x2, z2] = pts[(i + 1) % pts.length];
      signedArea2 += x1 * z2 - x2 * z1;
    }
    if (signedArea2 < 0) pts.reverse();
    return pts;
  }

  private computeWallSegments(poly: ReadonlyArray<[number, number]>): WallSegmentCollider[] {
    const segs: WallSegmentCollider[] = [];
    const n = poly.length;
    for (let i = 0; i < n; i++) {
      const [ax, az] = poly[i];
      const [bx, bz] = poly[(i + 1) % n];
      const dx = bx - ax;
      const dz = bz - az;
      const len = Math.hypot(dx, dz);
      if (len < 1e-4) continue;
      const tx = dx / len;
      const tz = dz / len;
      let nx = -tz;
      let nz = tx;
      const midX = (ax + bx) * 0.5;
      const midZ = (az + bz) * 0.5;
      if (!this.isPointInsidePolygon(midX + nx * 0.2, midZ + nz * 0.2, poly)) {
        nx = -nx;
        nz = -nz;
      }
      segs.push({ ax, az, bx, bz, nx, nz, tx, tz, len });
    }
    return segs;
  }

  private offsetPolygon(
    poly: ReadonlyArray<[number, number]>,
    segs: ReadonlyArray<WallSegmentCollider>,
    inwardDist: number
  ): Array<[number, number]> {
    const n = segs.length;
    if (n < 3) return poly.map(([x, z]) => [x, z]);
    const out: Array<[number, number]> = [];
    for (let i = 0; i < n; i++) {
      const prev = segs[(i - 1 + n) % n];
      const curr = segs[i];
      const p1x = prev.ax + prev.nx * inwardDist;
      const p1z = prev.az + prev.nz * inwardDist;
      const p2x = curr.ax + curr.nx * inwardDist;
      const p2z = curr.az + curr.nz * inwardDist;
      const det = prev.tx * curr.tz - prev.tz * curr.tx;
      if (Math.abs(det) > 1e-4) {
        const s = ((p2x - p1x) * curr.tz - (p2z - p1z) * curr.tx) / det;
        const ix = p1x + prev.tx * s;
        const iz = p1z + prev.tz * s;
        // Guard against extreme miters
        if (Math.hypot(ix - curr.ax, iz - curr.az) <= Math.abs(inwardDist) * 3.0 + 0.5) {
          out.push([ix, iz]);
          continue;
        }
      }
      out.push([curr.ax + curr.nx * inwardDist, curr.az + curr.nz * inwardDist]);
    }
    return out;
  }

  private createExtrudedPolygonMesh(
    poly: ReadonlyArray<[number, number]>,
    name: string,
    height: number,
    topY: number,
    mat: THREE.Material,
    receiveShadow: boolean
  ): THREE.Mesh | null {
    if (!this.arenaRoot || poly.length < 3) return null;
    const shape = new THREE.Shape();
    shape.moveTo(poly[0][0], -poly[0][1]);
    for (let i = 1; i < poly.length; i++) {
      shape.lineTo(poly[i][0], -poly[i][1]);
    }
    shape.closePath();

    const geo = new THREE.ExtrudeGeometry(shape, {
      depth: height,
      bevelEnabled: false,
      curveSegments: 1,
    });
    const mesh = new THREE.Mesh(geo, mat);
    mesh.name = name;
    mesh.rotation.x = -Math.PI / 2;
    mesh.position.y = topY - height;
    mesh.receiveShadow = receiveShadow;
    mesh.castShadow = false;
    this.arenaRoot.add(mesh);
    return mesh;
  }

  isPointInsidePolygon(
    x: number,
    z: number,
    poly: ReadonlyArray<[number, number]> = this.arenaPolygon
  ): boolean {
    const n = poly.length;
    if (n < 3) return true;
    let inside = false;
    for (let i = 0, j = n - 1; i < n; j = i++) {
      const xi = poly[i][0];
      const zi = poly[i][1];
      const xj = poly[j][0];
      const zj = poly[j][1];
      const intersect =
        zi > z !== zj > z && x < ((xj - xi) * (z - zi)) / (zj - zi + 1e-12) + xi;
      if (intersect) inside = !inside;
    }
    return inside;
  }

  isPointInsidePlayableFloor(x: number, z: number, margin = 0): boolean {
    if (!this.isPointInsidePolygon(x, z)) return false;
    if (margin <= 0) return true;
    const m2 = margin * margin;
    for (const seg of this.wallSegments) {
      const abx = seg.bx - seg.ax;
      const abz = seg.bz - seg.az;
      const lenSq = abx * abx + abz * abz;
      const u =
        lenSq > 1e-8
          ? Math.max(0, Math.min(1, ((x - seg.ax) * abx + (z - seg.az) * abz) / lenSq))
          : 0;
      const cx = seg.ax + abx * u;
      const cz = seg.az + abz * u;
      const dx = x - cx;
      const dz = z - cz;
      if (dx * dx + dz * dz < m2) return false;
    }
    return true;
  }

  private isVertexConvex(idx: number): boolean {
    const n = this.wallSegments.length;
    if (n < 3) return true;
    const prev = this.wallSegments[(idx - 1 + n) % n];
    const curr = this.wallSegments[idx];
    // Arena polygon is CCW in (x, z); cross(prev.t, curr.t) > 0 means an exterior (convex) corner
    return prev.tx * curr.tz - prev.tz * curr.tx > 0.05;
  }

  private getVertexOutwardNormal(idx: number): { ox: number; oz: number } {
    const n = this.wallSegments.length;
    const prev = this.wallSegments[(idx - 1 + n) % n];
    const curr = this.wallSegments[idx];
    let ox = -(prev.nx + curr.nx);
    let oz = -(prev.nz + curr.nz);
    const oLen = Math.hypot(ox, oz);
    if (oLen > 1e-4) {
      return { ox: ox / oLen, oz: oz / oLen };
    }
    return { ox: -curr.nx, oz: -curr.nz };
  }

  private findNorthGateSegmentIndex(): number {
    // Camera sits at +Z looking toward -Z, so the top ("North") edge has midZ < 0
    let gateSegIdx = -1;
    let bestGateScore = -Infinity;
    for (let i = 0; i < this.wallSegments.length; i++) {
      const seg = this.wallSegments[i];
      const midZ = (seg.az + seg.bz) * 0.5;
      if (Math.abs(seg.tz) < 0.2 && seg.len >= 5.5 && midZ < 0) {
        const score = -midZ * 2 + seg.len;
        if (score > bestGateScore) {
          bestGateScore = score;
          gateSegIdx = i;
        }
      }
    }
    return gateSegIdx;
  }

  private getTowerPlacements(
    bp: ArenaThemeBlueprint
  ): Array<{ vertexIdx: number; tx: number; tz: number }> {
    const n = this.wallSegments.length;
    if (n < 3) return [];
    const towerDist = bp.wallStyle === 'fortress_bastion' ? 2.05 : 1.85;
    const placements: Array<{ vertexIdx: number; tx: number; tz: number }> = [];

    for (let i = 0; i < n; i++) {
      if (!this.isVertexConvex(i)) continue;
      if (bp.shape === 'chamfered_citadel' && i % 2 !== 0) continue;

      const curr = this.wallSegments[i];
      const { ox, oz } = this.getVertexOutwardNormal(i);
      const tx = curr.ax + ox * towerDist;
      const tz = curr.az + oz * towerDist;

      if (placements.some((p) => Math.hypot(tx - p.tx, tz - p.tz) < 5.5)) continue;
      placements.push({ vertexIdx: i, tx, tz });
      if (placements.length >= 6) break;
    }

    return placements;
  }

  private isExteriorPropClear(
    x: number,
    z: number,
    wallMinClearance: number,
    gateSegIdx: number,
    towerPositions: ReadonlyArray<[number, number]>,
    towerMinClearance = 3.2
  ): boolean {
    if (this.isPointInsidePolygon(x, z)) return false;

    const minWallSq = wallMinClearance * wallMinClearance;
    for (const seg of this.wallSegments) {
      const abx = seg.bx - seg.ax;
      const abz = seg.bz - seg.az;
      const lenSq = abx * abx + abz * abz;
      const u =
        lenSq > 1e-8
          ? Math.max(0, Math.min(1, ((x - seg.ax) * abx + (z - seg.az) * abz) / lenSq))
          : 0;
      const cx = seg.ax + abx * u;
      const cz = seg.az + abz * u;
      const dx = x - cx;
      const dz = z - cz;
      if (dx * dx + dz * dz < minWallSq) return false;
    }

    if (gateSegIdx >= 0 && gateSegIdx < this.wallSegments.length) {
      const gSeg = this.wallSegments[gateSegIdx];
      const gx = (gSeg.ax + gSeg.bx) * 0.5 - gSeg.nx * 1.35;
      const gz = (gSeg.az + gSeg.bz) * 0.5 - gSeg.nz * 1.35;
      if (Math.hypot(x - gx, z - gz) < 4.8) return false;
    }

    const minTowerSq = towerMinClearance * towerMinClearance;
    for (const [tx, tz] of towerPositions) {
      const dx = x - tx;
      const dz = z - tz;
      if (dx * dx + dz * dz < minTowerSq) return false;
    }

    return true;
  }

  // =========================================================================
  // STAGE 1: OUTER LANDSCAPE & SURROUNDINGS
  // =========================================================================
  private buildHorizon(bp: ArenaThemeBlueprint, w: number, d: number): void {
    const kind = bp.rune;
    const gate = this.findNorthGateSegmentIndex();
    const towers = this.getTowerPlacements(bp).map(t => [t.tx,t.tz] as [number,number]);
    const spots = [[-.4,-.4],[.4,.4],[.4,-.4],[-.4,.4],[0,-.462],[0,.46],
      [-.62,-.18],[.62,.18],[.62,-.24],[-.62,.28],[-.25,-.72],[.25,-.72],[0,-.77]];
    for (const [i,[nx,nz]] of spots.entries()) {
      const x = nx*w, z = nz*d;
      if (!this.isExteriorPropClear(x,z,3.8,gate,towers,3.6)) continue;
      if (kind === 'arcane' && (i > 3 || i === 1)) continue;
      if ((kind === 'tide' || kind === 'thorn') && i >= 6) continue;
      if ((kind === 'sun' || kind === 'time') && i > 9) continue;
      const prop = landmark(kind);
      const y = kind === 'storm' ? -2.6 : kind === 'arcane' ? .1 : -.54;
      prop.position.set(x,y,z);
      prop.scale.setScalar((i%2 ? 1.08 : .87) * (kind === 'time' ? 1.25 : 1));
      prop.rotation.y = kind === 'sun' ? 0 : i*.55;
      if (kind === 'time' || kind === 'tide' || kind === 'arcane' || kind === 'storm') {
        this.animatedDecor.add(prop);
        this.bobbingDecor.push({obj:prop, baseY:y, amp:kind==='tide' ? .07 : .25, speed:1.5,
          phase:i, spinY:kind === 'time' ? (i%2 ? .36 : -.36) : kind==='arcane' ? -.25 : 0});
      } else this.staticDecor.add(prop);
    }
  }

  private buildSurroundings(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;
    const gateSegIdx = this.findNorthGateSegmentIndex();
    const towerPositions = this.getTowerPlacements(bp).map(
      (t) => [t.tx, t.tz] as [number, number]
    );

    if (bp.surroundStyle === 'meadow') {
      const meadow = VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'CastleMeadow',
        [0, -0.85, 0],
        [w + 46, 0.8, d + 46],
        terrain(bp.surroundStyle, bp.rune),
        false
      );
      meadow.receiveShadow = true;

      const outerTerracePoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -2.1);
      this.createExtrudedPolygonMesh(
        outerTerracePoly,
        'CastleTerraceStep',
        0.42,
        -0.19,
        mats.terrace,
        false
      );
      if (bp.rune !== 'sand') this.buildOuterGardenAndTrees(w, d, gateSegIdx, towerPositions);
    } else if (bp.surroundStyle === 'sea_cliffs') {
      const waveFoamMat = VisualFactory.createLitMaterial(
        rgb(0.22, 0.62, 0.8),
        0.08,
        0.65,
        rgb(0.08, 0.3, 0.44)
      );
      const seaRockMat = weathered(VisualFactory.createLitMaterial(rgb(0.22, 0.26, 0.3), 0.1, 0.24));
      const timberMat = weathered(VisualFactory.createLitMaterial(rgb(0.42, 0.28, 0.17), 0.05, 0.25));

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'OuterOcean',
        [0, -0.95, 0],
        [w + 56, 0.7, d + 56],
        terrain(bp.surroundStyle, bp.rune),
        false
      );
      const harborTerracePoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -2.0);
      this.createExtrudedPolygonMesh(
        harborTerracePoly,
        'HarborSeaWallBase',
        0.55,
        -0.175,
        mats.terrace,
        false
      );

      if (bp.rune !== 'tide') return;
      const rockReefs: Array<[number, number, number]> = [
        [-w * 0.5 - 5.4, -d * 0.34, 1.35],
        [-w * 0.45, d * 0.42, 1.15],
        [w * 0.36, -d * 0.42, 1.45],
        [w * 0.5 + 5.4, d * 0.34, 1.3],
        [-w * 0.28, -d * 0.5 - 5.2, 1.25],
        [w * 0.28, d * 0.5 + 5.2, 1.4],
      ];
      for (let i = 0; i < rockReefs.length; i++) {
        const [rx, rz, h] = rockReefs[i];
        if (!this.isExteriorPropClear(rx, rz, 4.8, gateSegIdx, towerPositions, 3.8)) continue;
        const reef = new THREE.Group();
        reef.name = `CoastalReef_${i}`;
        reef.position.set(rx, -0.58, rz);
        this.arenaRoot.add(reef);

        VisualFactory.createPrimitiveVisual(
          'cylinder',
          reef,
          'ReefFoam',
          [0, 0.01, 0],
          [4.0, 0.025, 4.0],
          waveFoamMat,
          false
        );
        const crag = rockyOutcrop();
        crag.scale.y = h;
        crag.rotation.y = i * 1.2;
        reef.add(crag);
      }

      // Timber dock piers anchored cleanly to West & East seawalls
      for (const side of [-1, 1]) {
        const px = side * (w * 0.5 + 2.75);
        const pierZ = side > 0 ? d * 0.16 : -d * 0.14;
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `TimberPier_${side > 0 ? 'E' : 'W'}`,
          [px, -0.18, pierZ],
          [3.4, 0.16, 3.8],
          timberMat,
          false
        );
        for (const dxOff of [-1.35, 1.35]) {
          for (const dzOff of [-1.55, 1.55]) {
            VisualFactory.createPrimitiveVisual(
              'cylinder',
              this.arenaRoot,
              `PierPiling_${side}_${dxOff}_${dzOff}`,
              [px + dxOff, -0.25, pierZ + dzOff],
              [0.3, 0.75, 0.3],
              timberMat,
              false
            );
          }
        }
      }

      // Nautical channel buoys bobbing in open bay & cove waters
      const buoySpots: Array<[number, number]> = [
        [w * 0.33, -d * 0.31],
        [-w * 0.41, d * 0.37],
      ];
      for (let i = 0; i < buoySpots.length; i++) {
        const [bx, bz] = buoySpots[i];
        if (!this.isExteriorPropClear(bx, bz, 3.5, gateSegIdx, towerPositions, 3.2)) continue;
        const buoy = new THREE.Group();
        buoy.name = `HarborBuoy_${i}`;
        buoy.position.set(bx, -0.42, bz);
        this.arenaRoot.add(buoy);

        VisualFactory.createPrimitiveVisual(
          'cylinder',
          buoy,
          'BuoyCollar',
          [0, 0, 0],
          [1.1, 0.14, 1.1],
          seaRockMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          buoy,
          'BuoyBody',
          [0, 0.24, 0],
          [0.65, 0.22, 0.65],
          mats.accentSecondary,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          buoy,
          'BuoyStripe',
          [0, 0.44, 0],
          [0.48, 0.12, 0.48],
          mats.trim,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          buoy,
          'BuoyLantern',
          [0, 0.62, 0],
          [0.28, 0.28, 0.28],
          mats.flameCore,
          false
        );
        this.bobbingDecor.push({
          obj: buoy,
          baseY: -0.42,
          amp: 0.1,
          speed: 2.0,
          phase: i * 1.6,
          spinY: 0.25,
        });
      }
    } else if (bp.surroundStyle === 'astral_void') {
      const leyMat = VisualFactory.createLitMaterial(
        bp.palette.accentPrimary,
        0.3,
        0.85,
        bp.rune === 'lava' ? rgb(1,.13,.015) : rgb(0.2, 0.78, 1.0)
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'AstralAbyssFloor',
        [0, -4.6, 0],
        [w + 80, 0.6, d + 80],
        terrain(bp.surroundStyle, bp.rune),
        false
      );
      // Floating sanctum plinth & glowing celestial leyline halo matching cruciform polygon
      const plinthPoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -1.85);
      this.createExtrudedPolygonMesh(
        plinthPoly,
        'SanctumPlinth',
        0.65,
        -0.175,
        mats.terrace,
        false
      );
      const haloPoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -2.55);
      this.createExtrudedPolygonMesh(
        haloPoly,
        'LeylineHaloOuter',
        0.06,
        -0.75,
        leyMat,
        false
      );

      // Levitating Crystal Shard Islands hovering cleanly in the 4 open quadrants & outer flanks
      if (bp.rune !== 'arcane') return;
      const islandSpots: Array<[number, number]> = [
        [-w * 0.42, -d * 0.38],
        [w * 0.4, -d * 0.38],
        [-w * 0.4, d * 0.38],
        [w * 0.4, d * 0.38],
        [-w * 0.5 - 5.2, 0],
        [w * 0.5 + 5.2, 0],
        [-w * 0.26, d * 0.5 + 4.8],
        [w * 0.26, d * 0.5 + 4.8],
      ];
      for (let i = 0; i < islandSpots.length; i++) {
        const [ix, iz] = islandSpots[i];
        if (!this.isExteriorPropClear(ix, iz, 4.4, gateSegIdx, towerPositions, 3.6)) continue;
        const island = new THREE.Group();
        island.name = `FloatingIsland_${i}`;
        island.position.set(ix, 0.1 + (i % 3) * 0.35, iz);
        this.arenaRoot.add(island);

        VisualFactory.createPrimitiveVisual(
          'cylinder',
          island,
          'IslandDeck',
          [0, 0, 0],
          [2.8, 0.35, 2.8],
          mats.wall,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cone',
          island,
          'IslandRootSpike',
          [0, -1.1, 0],
          [2.4, 1.8, 2.4],
          mats.terrace,
          false
        );
        const rootSpike = island.children[1];
        setUnityEuler(rootSpike, 180, 0, 0);

        for (let j = -1; j <= 1; j++) {
          const shard = floatingCrystal((i + j) % 2 === 0);
          shard.position.set(j * 0.66, j ? 0.66 : 1.04, j * 0.22);
          shard.rotation.z = -j * 0.37;
          shard.scale.setScalar(j ? 0.69 : 1.26);
          island.add(shard);
        }

        this.bobbingDecor.push({
          obj: island,
          baseY: island.position.y,
          amp: 0.28,
          speed: 1.35 + (i % 3) * 0.25,
          phase: i * 0.95,
          spinY: 0.25,
        });
      }
    } else {
      // overgrown_forest
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'ForestLoam',
        [0, -0.85, 0],
        [w + 48, 0.8, d + 48],
        terrain(bp.surroundStyle, bp.rune),
        false
      );
      const ruinTerracePoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -2.0);
      this.createExtrudedPolygonMesh(
        ruinTerracePoly,
        'RuinMossTerrace',
        0.42,
        -0.19,
        mats.terrace,
        false
      );

      const forestSpots: Array<[number, number]> = [
        [-w * 0.5 - 4.4, -d * 0.34],
        [-w * 0.5 - 5.2, -d * 0.055],
        [-w * 0.5 - 4.4, d * 0.34],
        [w * 0.5 + 4.4, -d * 0.34],
        [w * 0.5 + 4.8, d * 0.055],
        [w * 0.5 + 4.4, d * 0.34],
        [-w * 0.35, -d * 0.5 - 4.4],
        [0, -d * 0.5 - 4.8],
        [w * 0.35, -d * 0.5 - 4.4],
        [-w * 0.35, d * 0.5 + 4.4],
        [0, d * 0.5 + 4.8],
        [w * 0.35, d * 0.5 + 4.4],
        // Giant ancient trees nestled inside the NW & SE abbey cliff cutouts
        [-w * 0.38, -d * 0.31],
        [w * 0.39, d * 0.39],
      ];
      for (let i = 0; i < forestSpots.length; i++) {
        const [fx, fz] = forestSpots[i];
        if (!this.isExteriorPropClear(fx, fz, 4.4, gateSegIdx, towerPositions, 3.6)) continue;
        const tree = gardenTree(i, true, bp.rune === 'bloom');
        tree.name = `AncientOak_${i}`;
        tree.position.set(fx, -0.45, fz);
        this.arenaRoot.add(tree);
      }

      // Giant outer fairy-ring mushrooms cleanly clear of walls & towers
      const shroomSpots: Array<[number, number]> = [
        [-w * 0.5 - 3.6, d * 0.18],
        [w * 0.5 + 3.6, -d * 0.18],
        [-w * 0.28, -d * 0.34],
        [w * 0.3, d * 0.35],
        [-w * 0.22, d * 0.5 + 3.4],
        [w * 0.22, -d * 0.5 - 3.4],
      ];
      for (let i = 0; i < shroomSpots.length; i++) {
        const [sx, sz] = shroomSpots[i];
        if (!this.isExteriorPropClear(sx, sz, 3.2, gateSegIdx, towerPositions, 3.0)) continue;
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          this.arenaRoot,
          `OuterShroomStem_${i}`,
          [sx, -0.05, sz],
          [0.45, 0.55, 0.45],
          mats.tileA,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          this.arenaRoot,
          `OuterShroomCap_${i}`,
          [sx, 0.52, sz],
          [1.45, 0.55, 1.45],
          i % 2 === 0 ? mats.accentSecondary : mats.accentTertiary,
          false
        );
      }
    }
  }

  private buildOuterGardenAndTrees(
    w: number,
    d: number,
    gateSegIdx: number,
    towerPositions: ReadonlyArray<[number, number]>
  ): void {
    if (!this.arenaRoot) return;
    const treePositions: Array<[number, number]> = [
      [-w * 0.5 - 4.4, -d * 0.35],
      [-w * 0.5 - 4.9, -d * 0.065],
      [-w * 0.5 - 4.4, d * 0.35],
      [w * 0.5 + 4.4, -d * 0.35],
      [w * 0.5 + 5.1, d * 0.055],
      [w * 0.5 + 4.4, d * 0.35],
      [-w * 0.36, -d * 0.5 - 4.4],
      [-w * 0.16, -d * 0.5 - 4.7],
      [w * 0.19, -d * 0.5 - 5.35],
      [w * 0.36, -d * 0.5 - 4.4],
      [-w * 0.38, d * 0.5 + 4.5],
      [-w * 0.18, d * 0.5 + 4.7],
      [w * 0.18, d * 0.5 + 4.7],
      [w * 0.38, d * 0.5 + 4.5],
      [-w * 0.5 - 5.4, -d * 0.5 - 3.8],
      [w * 0.5 + 5.4, -d * 0.5 - 3.8],
    ];

    for (let i = 0; i < treePositions.length; i++) {
      const [tx, tz] = treePositions[i];
      if (!this.isExteriorPropClear(tx, tz, 4.4, gateSegIdx, towerPositions, 3.6)) continue;
      const tree = gardenTree(i, false);
      tree.name = `OuterTree_${i}`;
      tree.position.set(tx, -0.45, tz);
      this.arenaRoot.add(tree);
    }

    const outerBeds: Array<[number, number]> = [
      [-w * 0.26, -d * 0.5 - 3.3],
      [w * 0.26, -d * 0.5 - 3.3],
      [-w * 0.28, d * 0.5 + 3.3],
      [w * 0.28, d * 0.5 + 3.3],
      [-w * 0.5 - 3.3, -d * 0.18],
      [-w * 0.5 - 3.3, d * 0.18],
      [w * 0.5 + 3.3, -d * 0.18],
      [w * 0.5 + 3.3, d * 0.18],
    ];
    for (let i = 0; i < outerBeds.length; i++) {
      const bx = outerBeds[i][0] + 0.3 * Math.sin(i * 2);
      const bz = outerBeds[i][1] + 0.4 * Math.cos(i);
      if (!this.isExteriorPropClear(bx, bz, 2.8, gateSegIdx, towerPositions, 2.8)) continue;
      const bed = flowerBed(i);
      bed.position.set(bx, -0.45, bz);
      bed.scale.setScalar(0.78 + 0.14 * (i % 3));
      bed.rotation.y = i * 1.4;
      this.arenaRoot.add(bed);
    }
  }

  // =========================================================================
  // STAGE 2: ARENA FLOOR & INLAID MOSAICS
  // =========================================================================
  private buildFloorAndMosaic(bp: ArenaThemeBlueprint, w: number, d: number): void {
    const floorPoly = this.offsetPolygon(this.arenaPolygon, this.wallSegments, -0.55);
    this.floorMaterial = mosaic(bp, this.arenaPolygon, w, d, ConfigManager.current.arena.pillarCount);
    this.createExtrudedPolygonMesh(floorPoly, 'CourtyardFloor', 1, 0, this.floorMaterial, true);
  }

  // =========================================================================
  // STAGE 3: PERIMETER WALLS, TOWERS, NORTH LANDMARK & BANNERS
  // =========================================================================
  private buildPerimeterAndLandmarks(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    _w: number,
    _d: number
  ): void {
    if (!this.arenaRoot) return;
    const wallH = bp.wallStyle === 'crumbled_ruin' ? 1.5 : 1.9;
    const wallThick = 1.15;
    const n = this.wallSegments.length;
    const gateSegIdx = this.findNorthGateSegmentIndex();

    const crest = battlement(bp.pillarStyle);
    const placements: THREE.Matrix4[] = [];
    // Polygon perimeter walls, cornices & battlements (extend only past convex corners, never into concave floors)
    for (let i = 0; i < n; i++) {
      const seg = this.wallSegments[i];
      const startConvex = this.isVertexConvex(i);
      const endConvex = this.isVertexConvex((i + 1) % n);
      const startExt = startConvex ? wallThick * 0.48 : 0;
      const endExt = endConvex ? wallThick * 0.48 : 0;
      const visualLen = seg.len + startExt + endExt;
      const shiftAlong = (endExt - startExt) * 0.5;

      const midX = (seg.ax + seg.bx) * 0.5;
      const midZ = (seg.az + seg.bz) * 0.5;
      const wx = midX + seg.tx * shiftAlong - seg.nx * (wallThick * 0.5);
      const wz = midZ + seg.tz * shiftAlong - seg.nz * (wallThick * 0.5);
      const yaw = Math.atan2(-seg.tz, seg.tx);

      const wall = VisualFactory.createPrimitiveVisual(
        'cube',
        this.staticDecor,
        `Wall_Edge_${i}`,
        [wx, wallH * 0.5, wz],
        [visualLen, wallH, wallThick],
        mats.wall,
        true
      );
      wall.rotation.y = yaw;
      // Stagger the stone courses over the continuous wall. These are static
      // instances, so the number of courses does not affect draw calls.
      const count = Math.max(1, Math.round(visualLen / 1.42));
      const span = visualLen / count;
      for (let row = 0; row < 3; row++) {
        const offset = row % 2 * .5;
        for (let col = 0; col < count + offset; col++) {
          const left = Math.max(0, col - offset);
          const right = Math.min(count, col + 1 - offset);
          const along = (left + right - count) * span / 2;
          const block = new THREE.Mesh(ashlar, mats.wall);
          block.position.set(wx + seg.tx * along, (row + .5) * wallH / 3, wz + seg.tz * along);
          block.rotation.y = yaw;
          block.scale.set((right - left) * span - .028, wallH / 3 - .024,
            wallThick + .06 + .034 * ((col + row + i) % 3));
          block.receiveShadow = true;
          this.staticDecor.add(block);
        }
      }

      const corniceLen = visualLen + (startConvex ? 0.08 : 0) + (endConvex ? 0.08 : 0);
      // Individual coping stones keep the grain at the same scale on long walls.
      for (let j = 0; j < count; j++) {
        const along = ((j + .5) / count - .5) * corniceLen;
        const slab = new THREE.Mesh(ashlar, mats.cornice);
        slab.position.set(wx + along * seg.tx, wallH + .135, wz + along * seg.tz);
        slab.scale.set(corniceLen / count - .025, .14, wallThick + .27);
        slab.rotation.y = yaw;
        slab.receiveShadow = true;
        this.staticDecor.add(slab);
      }
      const cornice = VisualFactory.createPrimitiveVisual(
        'cube',
        this.staticDecor,
        `WallCornice_${i}`,
        [wx, wallH + 0.08, wz],
        [corniceLen, 0.18, wallThick + 0.22],
        mats.cornice,
        false
      );
      cornice.rotation.y = yaw;

      const startInset = startConvex ? 0.85 : 1.05;
      const endInset = endConvex ? 0.85 : 1.05;
      const minAlong = -seg.len * 0.5 + startInset;
      const maxAlong = seg.len * 0.5 - endInset;
      const usableSpan = maxAlong - minAlong;
      if (usableSpan >= 0.3) {
        const spacing = 2.6;
        const crestCount = Math.max(0, Math.floor(usableSpan / spacing));
        for (let c = 0; c <= crestCount; c++) {
          const frac = crestCount === 0 ? 0.5 : c / crestCount;
          const along = minAlong + frac * usableSpan;
          if (i === gateSegIdx && Math.abs(along) < 2.6) continue;

          const cx = midX + seg.tx * along - seg.nx * (wallThick * 0.5);
          const cz = midZ + seg.tz * along - seg.nz * (wallThick * 0.5);
          if (c < crestCount && (c % 3 === 1 || crestCount === 1)) {
            const spacing = usableSpan / crestCount;
            const panel = wallRelief(bp.rune, bp.pillarStyle);
            panel.position.set(cx + seg.tx*spacing/2,wallH+.2,cz + seg.tz*spacing/2);
            panel.rotation.y = yaw;
            panel.scale.x = Math.max(.45,spacing-1.1);
            this.staticDecor.add(panel);
          }
          const crestH =
            bp.wallStyle === 'crumbled_ruin'
              ? 0.35 + ((c + i) % 3) * 0.34
              : bp.wallStyle === 'astral_colonnade'
                ? 0.85
                : 0.54;
          const crestW = bp.wallStyle === 'astral_colonnade' ? 0.52 : 1.05;

          crest.position.set(cx, wallH + crestH * 0.5 + 0.14, cz);
          const endPost = c === 0 || c === crestCount;
          crest.scale.set(crestW * (endPost ? 1.08 : 0.89), crestH, 0.72);
          if (endPost) {
            crest.scale.y += 0.24;
            crest.position.y += 0.12;
          }
          crest.rotation.y = yaw + .04 * Math.sin(7 * c + i);
          crest.rotation.z = .045 * Math.sin(c + i);
          crest.updateMatrix();
          placements.push(crest.matrix.clone());
        }
      }
    }

    if (placements.length) {
      const crests = new THREE.InstancedMesh(crest.geometry, crest.material, placements.length);
      crests.name = 'Battlements';
      crests.castShadow = crests.receiveShadow = true;
      placements.forEach((matrix, index) => crests.setMatrixAt(index, matrix));
      this.arenaRoot.add(crests);
    }
    this.buildCornerLandmarksAndBraziers(bp, mats, wallH, gateSegIdx);
    this.buildNorthLandmark(bp, mats, gateSegIdx);
    this.buildWallBannersOrVines(bp, mats, gateSegIdx);
  }

  private buildCornerLandmarksAndBraziers(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    wallH: number,
    gateSegIdx: number
  ): void {
    if (!this.arenaRoot) return;
    const n = this.wallSegments.length;
    if (n < 3) return;

    const placements = this.getTowerPlacements(bp);
    const towerVertexSet = new Set<number>();
    let towerIdx = 0;

    for (const p of placements) {
      towerVertexSet.add(p.vertexIdx);
      const alt = towerIdx % 2 === 0;
      const tower = new THREE.Group();
      tower.name = `CornerTower_${towerIdx}`;
      tower.position.set(p.tx, 0, p.tz);
      this.arenaRoot.add(tower);

      if (bp.wallStyle === 'fortress_bastion') {
        VisualFactory.createPrimitiveVisual(
          'cube',
          tower,
          'BastionBody',
          [0, 2.3, 0],
          [2.9, 4.6, 2.9],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          tower,
          'BastionCopperBand',
          [0, 4.45, 0],
          [3.15, 0.25, 3.15],
          mats.trim,
          false
        );
        const cap = towerRoof(bp.pillarStyle, !alt, bp.rune);
        cap.position.y = 4.54;
        cap.scale.y = 0.83;
        tower.add(cap);
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tower,
          'LighthouseBeacon',
          [0, 6.95, 0],
          [0.62, 0.62, 0.62],
          mats.flameCore,
          false
        );
      } else if (bp.wallStyle === 'astral_colonnade') {
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'SpireBase',
          [0, 2.2, 0],
          [2.4, 2.2, 2.4],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'SpireCollar',
          [0, 4.35, 0],
          [2.75, 0.22, 2.75],
          mats.trim,
          false
        );
        const orb = VisualFactory.createPrimitiveVisual(
          'sphere',
          tower,
          'AstralOrb',
          [0, 5.65, 0],
          [1.25, 1.25, 1.25],
          alt ? mats.accentPrimary : mats.accentSecondary,
          false
        );
        const ring = new THREE.Mesh(armillaryRing, mats.trim);
        ring.name = 'ArmillaryRing';
        ring.position.set(0, 5.65, 0);
        setUnityEuler(ring, 28, 45 * towerIdx, 20);
        tower.add(ring);
        this.bobbingDecor.push({
          obj: orb,
          baseY: 5.65,
          amp: 0.22,
          speed: 2.0,
          phase: towerIdx * 1.1,
          spinY: 0.9,
        });
      } else if (bp.wallStyle === 'crumbled_ruin') {
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'RuinTurret',
          [0, 1.9, 0],
          [2.6, 1.9, 2.6],
          mats.wall,
          true
        );
        const cap = towerGarden(alt);
        cap.position.y = 3.57;
        cap.scale.y = 1;
        tower.add(cap);
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tower,
          'LanternSpore',
          [0, 4.75, 0],
          [0.55, 0.55, 0.55],
          mats.flameCore,
          false
        );
      } else {
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'TowerBody',
          [0, 2.2, 0],
          [2.7, 2.2, 2.7],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'TowerCollar',
          [0, 4.35, 0],
          [2.95, 0.22, 2.95],
          mats.trim,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          tower,
          'ArrowSlit',
          [0, 2.8, 0],
          [0.35, 0.9, 2.78],
          mats.slit,
          false
        );
        const cap = towerRoof(bp.pillarStyle, alt, bp.rune);
        cap.position.y = 4.5;
        cap.scale.y = 1;
        tower.add(cap);
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tower,
          'RoofFinial',
          [0, 7.35, 0],
          [0.42, 0.42, 0.42],
          mats.trim,
          false
        );
      }
      if (p.tz < 0) {
        const top = bp.wallStyle === 'crumbled_ruin' ? 4.2
          : bp.wallStyle === 'astral_colonnade' ? 5.15 : 7.1;
        VisualFactory.createPrimitiveVisual('cylinder', this.staticDecor, 'StandardPole',
          [p.tx, top + 1, p.tz], [.12, 1.58, .12], mats.slit);
        VisualFactory.createPrimitiveVisual('sphere', this.staticDecor, 'StandardFinial',
          [p.tx, top + 2.6, p.tz], [.28, .33, .28], mats.trim);
        const flag = new THREE.Mesh(pennant, mats.accentSecondary);
        flag.position.set(p.tx, top + 2.39, p.tz);
        this.animatedDecor.add(flag);
        this.wavingBanners.push({ pivot: flag, phase: towerIdx * 1.3 });
      }
      towerIdx++;
    }

    // Place braziers atop wall corners without towers, then atop straight wall segments if needed
    let brazierIdx = 0;
    const placeWallTopBrazier = (bx: number, bz: number): void => {
      if (!this.arenaRoot) return;
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.staticDecor,
        `BrazierBase_${brazierIdx}`,
        [bx, wallH + 0.18, bz],
        [0.68, 0.26, 0.68],
        mats.trim,
        true
      );
      const flame = new THREE.Mesh(ember, mats.flameOuter);
      flame.name = `BrazierFlame_${brazierIdx}`;
      flame.position.set(bx, wallH + 0.72, bz);
      flame.scale.set(0.55, 0.68, 0.55);
      this.animatedDecor.add(flame);
      const tip = new THREE.Mesh(sparkle, mats.flameCore);
      tip.position.set(0.08, 0.33, 0);
      tip.scale.set(0.58, 1, 0.58);
      flame.add(tip);
      this.brazierFlames.push({ mesh: flame, baseY: wallH + 0.72, phase: brazierIdx * 1.3 });
      brazierIdx++;
    };

    for (let i = 0; i < n && brazierIdx < 8; i++) {
      if (towerVertexSet.has(i) || !this.isVertexConvex(i)) continue;
      const curr = this.wallSegments[i];
      const { ox, oz } = this.getVertexOutwardNormal(i);
      placeWallTopBrazier(curr.ax + ox * 0.58, curr.az + oz * 0.58);
    }

    if (brazierIdx < 4) {
      for (let i = 0; i < n && brazierIdx < 4; i++) {
        if (i === gateSegIdx) continue;
        const seg = this.wallSegments[i];
        if (seg.len < 5.5) continue;
        const bx = (seg.ax + seg.bx) * 0.5 - seg.nx * 0.58;
        const bz = (seg.az + seg.bz) * 0.5 - seg.nz * 0.58;
        placeWallTopBrazier(bx, bz);
      }
    }
  }

  private buildNorthLandmark(bp: ArenaThemeBlueprint, mats: ThemeMaterials, gateSegIdx: number): void {
    if (!this.arenaRoot || gateSegIdx < 0 || gateSegIdx >= this.wallSegments.length) return;
    const seg = this.wallSegments[gateSegIdx];
    const midX = (seg.ax + seg.bx) * 0.5;
    const midZ = (seg.az + seg.bz) * 0.5;

    const gate = new THREE.Group();
    gate.name = 'NorthLandmark';
    gate.position.set(midX - seg.nx * 1.35, 0, midZ - seg.nz * 1.35);
    gate.rotation.y = Math.atan2(-seg.nx, -seg.nz);
    this.staticDecor.add(gate);

    const archVoidMat = weathered(VisualFactory.createLitMaterial(rgb(0.14, 0.13, 0.16), 0.1, 0.2));

    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GatePillarL',
      [-2.1, 2.3, 0],
      [1.35, 4.6, 1.6],
      mats.wall,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GatePillarR',
      [2.1, 2.3, 0],
      [1.35, 4.6, 1.6],
      mats.wall,
      true
    );

    if (bp.wallStyle === 'crumbled_ruin') {
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'DruidLintel',
        [0, 4.2, 0],
        [5.8, 1.15, 1.8],
        mats.wall,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'DruidMossCap',
        [0, 4.88, 0],
        [5.9, 0.35, 1.9],
        mats.accentPrimary,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        gate,
        'DruidKeystone',
        [0, 4.15, -0.92],
        [0.85, 0.85, 0.25],
        mats.flameCore,
        false
      );
    } else {
      for (const side of [-1, 1]) {
        const cap = towerRoof(bp.pillarStyle, side > 0 && bp.wallStyle === 'astral_colonnade', bp.rune);
        cap.position.set(side * 2.1, 4.55, 0);
        cap.scale.set(0.55, 0.58, 0.55);
        gate.add(cap);
      }
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'GateLintel',
        [0, 3.8, 0],
        [4.2, 1.25, 1.45],
        mats.wall,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'GateTrim',
        [0, 4.5, 0],
        [4.4, 0.22, 1.6],
        mats.cornice,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'GateRecess',
        [0, 1.6, -0.15],
        [2.85, 3.2, 0.7],
        archVoidMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'CrestOuter',
        [0, 3.85, -0.78],
        [1.05, 1.15, 0.15],
        mats.trim,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        gate,
        'CrestInner',
        [0, 3.85, -0.84],
        [0.78, 0.88, 0.14],
        mats.accentSecondary,
        false
      );
    }
  }

  private buildWallBannersOrVines(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    gateSegIdx: number
  ): void {
    if (!this.arenaRoot) return;
    const bannerMats = [mats.accentSecondary, mats.accentPrimary, mats.accentTertiary, mats.trim];
    let bannerIdx = 0;

    for (let i = 0; i < this.wallSegments.length; i++) {
      const seg = this.wallSegments[i];
      if (seg.len < 4.5) continue;
      const midX = (seg.ax + seg.bx) * 0.5;
      const midZ = (seg.az + seg.bz) * 0.5;
      const yaw = Math.atan2(seg.nx, seg.nz);
      const offsets = i === gateSegIdx ? [-seg.len * 0.3, seg.len * 0.3] : seg.len >= 12 ? [-seg.len * 0.25, seg.len * 0.25] : [0];

      for (const along of offsets) {
        const bx = midX + seg.tx * along + seg.nx * 0.06;
        const bz = midZ + seg.tz * along + seg.nz * 0.06;
        const holder = new THREE.Group();
        holder.name = `WallDraping_${bannerIdx}`;
        holder.position.set(bx, bp.wallStyle === 'crumbled_ruin' ? 1.48 : 1.68, bz);
        holder.rotation.y = yaw;
        this.animatedDecor.add(holder);

        VisualFactory.createPrimitiveVisual(
          'cube',
          holder,
          'BannerBar',
          [0, 0, 0],
          [0.95, 0.08, 0.08],
          bp.bannerStyle === 'hanging_vines' ? mats.cornice : mats.trim,
          false
        );

        const pivot = new THREE.Group();
        pivot.position.set(0, 0, 0.06);
        holder.add(pivot);

        if (bp.bannerStyle === 'hanging_vines') {
          for (const vx of [-0.24, 0, 0.24]) {
            VisualFactory.createPrimitiveVisual(
              'cube',
              pivot,
              `VineStrand_${vx}`,
              [vx, -0.52, 0],
              [0.16, 0.96 - Math.abs(vx) * 0.6, 0.08],
              mats.accentPrimary,
              false
            );
          }
          VisualFactory.createPrimitiveVisual(
            'sphere',
            pivot,
            'VineBlossom',
            [0, -0.78, 0.04],
            [0.22, 0.22, 0.22],
            mats.accentSecondary,
            false
          );
        } else {
          const clothW = bp.bannerStyle === 'nautical_pennant' ? 0.56 : 0.72;
          VisualFactory.createPrimitiveVisual(
            'cube',
            pivot,
            'BannerCloth',
            [0, -0.58, 0],
            [clothW, 1.08, 0.04],
            bannerMats[bannerIdx % bannerMats.length],
            true
          );
          VisualFactory.createPrimitiveVisual(
            'cube',
            pivot,
            'BannerStripe',
            [0, -0.58, 0.015],
            [0.18, 0.88, 0.03],
            mats.trim,
            false
          );
        }

        this.wavingBanners.push({ pivot, phase: bannerIdx * 0.85 });
        bannerIdx++;
      }
    }
  }

  // =========================================================================
  // STAGE 4: THEMED PILLARS
  // =========================================================================
  private buildThemedPillars(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number,
    baseCount: number
  ): void {
    if (!this.arenaRoot) return;
    const desired = Math.max(0, Math.min(bp.pillarLayout.length, baseCount + bp.pillarDelta));
    if (desired <= 0) return;

    for (let i = 0; i < desired; i++) {
      const [nx, nz, sizeScale = 1] = bp.pillarLayout[i];
      const px = nx * w;
      const pz = nz * d;
      const name = `RunePillar_${i}`;

      const style = bp.pillarStyle;
      // Layouts may enlarge a tower, but never shrink it below the base footprint.
      const size = Math.max(1, sizeScale);
      const baseWidth = style === 'sea_bastion_pier' ? 1.65 : style === 'crystal_obelisk' ? 1.45 : 1.55;
      const width = baseWidth * size;
      const variant = (i + Math.floor(i / 4)) % 3;
      const low = i === 1 || i === 4;
      const pillar = low ? lowCover(style, bp.rune) : pillarBody(style, variant, bp.rune);
      pillar.name = name;
      pillar.position.set(px, 0, pz);
      // The octagonal base measures two units across its parallel faces.
      pillar.scale.set(width / 2, [1, 0.86, 1.1][variant] * size, width / 2);
      this.arenaRoot.add(pillar);
      this.addObstacle(name, px, pz, width, width, false);
      if (low) continue;

      if (style === 'sea_bastion_pier') {
        VisualFactory.createPrimitiveVisual(
          'sphere', pillar, 'ShipLantern', [0, 2.71, 0], [0.56, 0.63, 0.56], mats.flameCore, false
        );
      } else if (style === 'crystal_obelisk') {
        const crown = bp.rune === 'lava' ? new THREE.Mesh(ember, mats.flameOuter) : floatingCrystal(i % 2 === 0);
        crown.scale.set(1, [1, 0.77, 1.16][variant], 1);
        crown.position.y = 3.3;
        pillar.add(crown);
        this.bobbingDecor.push({
          obj: crown, baseY: crown.position.y, amp: 0.16, speed: 2.4, phase: i * 0.7, spinY: 0.8,
        });
      }
    }
  }

  // =========================================================================
  // STAGE 4B: WALKABLE 3D SMALL BUILDINGS & STAIRCASES
  // =========================================================================
  private getStairGeometry(
    cx: number,
    cz: number,
    spec: ElevatedStructureSpec
  ): { stairCx: number; stairCz: number; stairW: number; stairD: number; rampAxis: RampAxis } {
    const hw = spec.width * 0.5;
    const hd = spec.depth * 0.5;
    switch (spec.stairsSide) {
      case 'posX':
        return {
          stairCx: cx + hw + spec.stairsLength * 0.5,
          stairCz: cz,
          stairW: spec.stairsLength,
          stairD: spec.stairsWidth,
          rampAxis: '-x',
        };
      case 'negX':
        return {
          stairCx: cx - hw - spec.stairsLength * 0.5,
          stairCz: cz,
          stairW: spec.stairsLength,
          stairD: spec.stairsWidth,
          rampAxis: '+x',
        };
      case 'posZ':
        return {
          stairCx: cx,
          stairCz: cz + hd + spec.stairsLength * 0.5,
          stairW: spec.stairsWidth,
          stairD: spec.stairsLength,
          rampAxis: '-z',
        };
      case 'negZ':
        return {
          stairCx: cx,
          stairCz: cz - hd - spec.stairsLength * 0.5,
          stairW: spec.stairsWidth,
          stairD: spec.stairsLength,
          rampAxis: '+z',
        };
    }
  }

  private buildElevatedStructures(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot || !bp.elevatedStructures || bp.elevatedStructures.length === 0) return;

    const woodMat = weathered(VisualFactory.createLitMaterial(rgb(0.46, 0.3, 0.16), 0.06, 0.28));
    const woodDarkMat = weathered(VisualFactory.createLitMaterial(rgb(0.3, 0.19, 0.1), 0.06, 0.22));

    for (let idx = 0; idx < bp.elevatedStructures.length; idx++) {
      const spec = bp.elevatedStructures[idx];
      const cx = spec.nx * w;
      const cz = spec.nz * d;
      const bw = spec.width;
      const bd = spec.depth;
      const topY = spec.topY;

      // Register walkable roof platform + height-gated solid building body collider
      this.elevatedPlatforms.push({
        minX: cx - bw * 0.5,
        maxX: cx + bw * 0.5,
        minZ: cz - bd * 0.5,
        maxZ: cz + bd * 0.5,
        topY,
      });
      this.addObstacle(
        `${spec.name}_Body`,
        cx,
        cz,
        bw,
        bd,
        true,
        undefined,
        undefined,
        topY
      );

      // Register walkable staircase ramp + AI stair entry coordinate
      const stair = this.getStairGeometry(cx, cz, spec);
      let stairEntryX = stair.stairCx;
      let stairEntryZ = stair.stairCz;
      if (spec.stairsSide === 'posX') stairEntryX = stair.stairCx + stair.stairW * 0.5 + 0.65;
      else if (spec.stairsSide === 'negX') stairEntryX = stair.stairCx - stair.stairW * 0.5 - 0.65;
      else if (spec.stairsSide === 'posZ') stairEntryZ = stair.stairCz + stair.stairD * 0.5 + 0.65;
      else stairEntryZ = stair.stairCz - stair.stairD * 0.5 - 0.65;

      this.elevatedAccessPoints.push({
        platMinX: cx - bw * 0.5,
        platMaxX: cx + bw * 0.5,
        platMinZ: cz - bd * 0.5,
        platMaxZ: cz + bd * 0.5,
        topY,
        stairEntryX,
        stairEntryZ,
      });

      this.elevatedRamps.push({
        minX: stair.stairCx - stair.stairW * 0.5,
        maxX: stair.stairCx + stair.stairW * 0.5,
        minZ: stair.stairCz - stair.stairD * 0.5,
        maxZ: stair.stairCz + stair.stairD * 0.5,
        lowY: 0,
        highY: topY,
        rampAxis: stair.rampAxis,
      });

      const group = new THREE.Group();
      group.name = spec.name;
      this.arenaRoot.add(group);

      // Visual small building architecture by theme
      const wallH = Math.max(0.5, topY - 0.16);
      const isWood = spec.style === 'harbor_watchhouse';
      const bodyMat = isWood ? woodMat : mats.wall;
      const baseMat = isWood ? woodDarkMat : mats.terrace;
      const deckMat = isWood ? woodMat : mats.tileA;
      const edgeMat =
        spec.style === 'astral_observatory'
          ? mats.accentPrimary
          : spec.style === 'ruined_chapel'
            ? mats.accentPrimary
            : mats.cornice;

      // Lower plinth + main building body + roof deck slab
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        'BasePlinth',
        [cx, 0.14, cz],
        [bw + 0.18, 0.28, bd + 0.18],
        baseMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        'BuildingCore',
        [cx, wallH * 0.5, cz],
        [bw - 0.08, wallH, bd - 0.08],
        bodyMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        'RoofDeck',
        [cx, topY - 0.09, cz],
        [bw + 0.16, 0.18, bd + 0.16],
        deckMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        group,
        'RoofTrimBand',
        [cx, topY - 0.2, cz],
        [bw + 0.2, 0.08, bd + 0.2],
        edgeMat,
        false
      );

      const inlay = roofInlay(bp.pillarStyle);
      inlay.position.set(cx, topY, cz);
      inlay.scale.set(bw, 1, bd);
      inlay.castShadow = false;
      group.add(inlay);

      // Architectural side windows / arch recesses on non-stair sides
      const archSides: StairSide[] = ['posX', 'negX', 'posZ', 'negZ'];
      for (const side of archSides) {
        if (side === spec.stairsSide) continue;
        const isXSide = side === 'posX' || side === 'negX';
        const sx =
          side === 'posX'
            ? cx + bw * 0.5 - 0.02
            : side === 'negX'
              ? cx - bw * 0.5 + 0.02
              : cx;
        const sz =
          side === 'posZ'
            ? cz + bd * 0.5 - 0.02
            : side === 'negZ'
              ? cz - bd * 0.5 + 0.02
              : cz;
        const holeMat =
          spec.style === 'astral_observatory'
            ? idx % 2 === 0
              ? mats.accentPrimary
              : mats.accentSecondary
            : mats.slit;
        VisualFactory.createPrimitiveVisual(
          'cube',
          group,
          `FacadeOpening_${side}`,
          [sx, topY * 0.46, sz],
          isXSide ? [0.1, topY * 0.54, 0.72] : [0.72, topY * 0.54, 0.1],
          holeMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          group,
          `FacadeFrame_${side}`,
          [sx, topY * 0.74, sz],
          isXSide ? [0.16, 0.1, 0.92] : [0.92, 0.1, 0.16],
          mats.trim,
          false
        );
      }

      // 4 Small corner bollards / beacons / ruined stones on rooftop corners
      const cornerOffX = bw * 0.5 - 0.16;
      const cornerOffZ = bd * 0.5 - 0.16;
      const corners: Array<[number, number]> = [
        [-cornerOffX, -cornerOffZ],
        [cornerOffX, -cornerOffZ],
        [-cornerOffX, cornerOffZ],
        [cornerOffX, cornerOffZ],
      ];
      for (let c = 0; c < corners.length; c++) {
        const [ox, oz] = corners[c];
        const postH = spec.style === 'ruined_chapel' && c % 2 === 0 ? 0.22 : 0.34;
        VisualFactory.createPrimitiveVisual(
          'cube',
          group,
          `RoofPost_${c}`,
          [cx + ox, topY + postH * 0.5, cz + oz],
          [0.24, postH, 0.24],
          baseMat,
          false
        );
        if (spec.style === 'astral_observatory' || spec.style === 'harbor_watchhouse') {
          VisualFactory.createPrimitiveVisual(
            'sphere',
            group,
            `RoofBeacon_${c}`,
            [cx + ox, topY + postH + 0.12, cz + oz],
            [0.2, 0.2, 0.2],
            spec.style === 'astral_observatory' ? mats.accentSecondary : mats.flameCore,
            false
          );
        } else {
          VisualFactory.createPrimitiveVisual(
            'cube',
            group,
            `RoofCap_${c}`,
            [cx + ox, topY + postH + 0.04, cz + oz],
            [0.28, 0.08, 0.28],
            spec.style === 'ruined_chapel' ? mats.accentPrimary : mats.trim,
            false
          );
        }
      }

      // Stepped 3D Staircase + Side Cheek Walls
      const steps = Math.max(3, spec.stepCount);
      const isAlongX = stair.rampAxis === '+x' || stair.rampAxis === '-x';
      const stepSpan = (isAlongX ? stair.stairW : stair.stairD) / steps;
      const stepCross = isAlongX ? stair.stairD : stair.stairW;
      const segCount = 3;
      const stairStone = weathered(VisualFactory.createLitMaterial(rgb(0.64, 0.63, 0.59), 0, 0.22));
      const blocks = new THREE.InstancedMesh(VisualFactory.getGeometry('cube'), stairStone, steps + 2 * segCount);
      blocks.name = 'Staircase';
      blocks.receiveShadow = true;
      group.add(blocks);
      const matrix = new THREE.Matrix4();
      let index = 0;
      const addBlock = (x: number, z: number, height: number, length: number, width: number) => {
        matrix.makeScale(isAlongX ? length : width, height, isAlongX ? width : length);
        matrix.setPosition(x, height * 0.5, z);
        blocks.setMatrixAt(index++, matrix);
      };

      for (let s = 0; s < steps; s++) {
        const frac = (s + 1) / steps;
        const stepTop = topY * frac;
        const offsetAlong = -((steps - 1) * 0.5 - s) * stepSpan;
        const signedOffset =
          stair.rampAxis === '+x' || stair.rampAxis === '+z' ? offsetAlong : -offsetAlong;
        const tx = isAlongX ? stair.stairCx + signedOffset : stair.stairCx;
        const tz = isAlongX ? stair.stairCz : stair.stairCz + signedOffset;

        addBlock(tx, tz, stepTop, stepSpan + 0.04, stepCross);
      }

      // Solid stair cheek walls (stepped visual parapets + sealed height-gated colliders)
      const railThickness = 0.22;
      const railLen = isAlongX ? stair.stairW : stair.stairD;
      const crossHalf = stepCross * 0.5 + railThickness * 0.5;
      const dirSign = stair.rampAxis === '+x' || stair.rampAxis === '+z' ? 1 : -1;
      const colLen = railLen + 0.12;
      const colW = isAlongX ? colLen : railThickness;
      const colD = isAlongX ? railThickness : colLen;
      const segLen = railLen / segCount;

      for (const sign of [-1, 1]) {
        const railColX = isAlongX
          ? stair.stairCx + dirSign * 0.06
          : stair.stairCx + sign * crossHalf;
        const railColZ = isAlongX
          ? stair.stairCz + sign * crossHalf
          : stair.stairCz + dirSign * 0.06;

        this.addObstacle(
          `${spec.name}_StairCheek_${sign > 0 ? 'R' : 'L'}`,
          railColX,
          railColZ,
          colW,
          colD,
          true,
          undefined,
          undefined,
          topY
        );

        for (let seg = 0; seg < segCount; seg++) {
          const segFrac = seg / (segCount - 1);
          const segH = topY * 0.38 + (topY + 0.08 - topY * 0.38) * segFrac;
          const alongOff = (-0.5 + (seg + 0.5) / segCount) * railLen * dirSign;
          const vx = isAlongX ? stair.stairCx + alongOff : stair.stairCx + sign * crossHalf;
          const vz = isAlongX ? stair.stairCz + sign * crossHalf : stair.stairCz + alongOff;

          addBlock(vx, vz, segH, segLen + 0.02, railThickness);
        }
      }
    }
  }

  // =========================================================================
  // STAGE 5: BLUEPRINT INTERACTABLES & CRATES
  // =========================================================================
  private buildBlueprintInteractables(
    bp: ArenaThemeBlueprint,
    w: number,
    d: number,
    crateCount: number
  ): void {
    if (!this.arenaRoot) return;
    const inter = bp.interactables;

    if (inter.centerWell) {
      this.fountain = SunstoneFountain.create(
        this.arenaRoot,
        new THREE.Vector3(0, 0, 0),
        inter.centerWell
      );
    }

    if (inter.moats) {
      for (const m of inter.moats) {
        this.moats.push(
          MoatWaterHazard.create(
            this.arenaRoot,
            new THREE.Vector3(m.nx * w, 0, m.nz * d),
            m.width,
            m.depthFrac * d,
            m.name,
            m.style
          )
        );
      }
    }

    if (inter.portals) {
      for (const p of inter.portals) {
        const pair = RunicPortal.createPair(
          this.arenaRoot,
          new THREE.Vector3(p.ax * w, 0, p.az * d),
          new THREE.Vector3(p.bx * w, 0, p.bz * d),
          p.color,
          p.name
        );
        this.portals.push(...pair);
      }
    }

    if (inter.barrels) {
      for (let i = 0; i < inter.barrels.length; i++) {
        const bSpec = inter.barrels[i];
        const bx = bSpec.nx * w;
        const bz = bSpec.nz * d;
        const name = `AlchemistBarrel_${i}`;
        const barrel = AlchemistBarrel.create(
          this.arenaRoot,
          new THREE.Vector3(bx, 0, bz),
          name,
          {
            resolveObstacleBounce: (x, z, r) => this.resolveCircleObstacles(x, z, r),
            onUnblockCollider: (b) => {
              this.obstacles = this.obstacles.filter((o) => o.barrelRef !== b);
            },
            onReregisterCollider: (b) => {
              if (!this.obstacles.some((o) => o.barrelRef === b)) {
                this.addObstacle(b.name, b.homePos.x, b.homePos.z, 1.25, 1.25, false, undefined, b);
              }
            },
            smashCrates: (cx, cz, r, instigator) => this.smashCratesInCircle(cx, cz, r, instigator),
            isAttackBlocked: (x0, y0, z0, x1, y1, z1) => this.isAttackBlocked(x0, y0, z0, x1, y1, z1),
          },
          bSpec.style,
          i % 3
        );
        this.barrels.push(barrel);
        this.addObstacle(name, bx, bz, 1.25, 1.25, false, undefined, barrel);
      }
    }

    if (inter.foliage) {
      for (let i = 0; i < inter.foliage.length; i++) {
        const fSpec = inter.foliage[i];
        this.foliage.push(
          InteractiveFoliage.create(
            this.arenaRoot,
            new THREE.Vector3(fSpec.nx * w, 0, fSpec.nz * d),
            fSpec.petalColor,
            `ArenaFoliage_${i}`,
            fSpec.style,
            (i + bp.id) % 3
          )
        );
      }
    }

    // Destructible Crates
    const toPlace = Math.min(Math.max(0, crateCount), bp.crateLayout.length);
    for (let i = 0; i < toPlace; i++) {
      const [nx, nz] = bp.crateLayout[i];
      const px = nx * w;
      const pz = nz * d;
      const name = `Crate_${i}`;
      const crate = DestructibleCrate.create(
        this.arenaRoot,
        new THREE.Vector3(px, 0, pz),
        name,
        (c) => this.removeCrateCollider(c),
        bp.crateStyle,
        (i + bp.id) % 3
      );
      this.crates.push(crate);
      this.addObstacle(name, px, pz, 1.25, 1.25, false, crate);
    }
  }

  // =========================================================================
  // STAGE 6: AMBIENT DRIFTING PARTICLES / MOTES
  // =========================================================================
  private buildAmbientMotes(bp: ArenaThemeBlueprint, w: number, d: number): void {
    if (!this.arenaRoot || bp.moteCount <= 0) return;
    const cA = bp.palette.moteA;
    const cB = bp.palette.moteB;
    const matA = VisualFactory.createLitMaterial(cA, 0.1, 0.8, rgb(cA.r * 1.35, cA.g * 1.35, cA.b * 1.35));
    const matB = VisualFactory.createLitMaterial(cB, 0.08, 0.7, rgb(cB.r * 1.25, cB.g * 1.25, cB.b * 1.25));

    for (let i = 0; i < bp.moteCount; i++) {
      const rx = ((i * 73 + bp.id * 19) % 100) / 100 - 0.5;
      const rz = ((i * 41 + 17 + bp.id * 29) % 100) / 100 - 0.5;
      const bx = rx * (w * 0.88);
      const bz = rz * (d * 0.88);
      const by = 1.1 + (i % 5) * 0.45;
      const s = bp.moteScale;
      const mote = new THREE.Mesh(sparkle, i % 3 === 0 ? matB : matA);
      mote.name = `AmbientMote_${i}`;
      mote.position.set(bx, by, bz);
      mote.scale.set(s, s * 0.75, s);
      this.animatedDecor.add(mote);
      this.driftingMotes.push({
        mesh: mote,
        baseX: bx,
        baseY: by,
        baseZ: bz,
        phase: i * 0.75,
        speed: 0.75 + (i % 4) * 0.22,
      });
    }
  }

  private addObstacle(
    name: string,
    cx: number,
    cz: number,
    width: number,
    depth: number,
    isWall: boolean,
    crateRef?: DestructibleCrate,
    barrelRef?: AlchemistBarrel,
    topY?: number
  ): void {
    this.obstacles.push({
      id: this.nextColliderId++,
      name,
      minX: cx - width * 0.5,
      maxX: cx + width * 0.5,
      minZ: cz - depth * 0.5,
      maxZ: cz + depth * 0.5,
      isWall,
      topY,
      crateRef,
      barrelRef,
    });
  }

  private removeCrateCollider(crate: DestructibleCrate): void {
    this.obstacles = this.obstacles.filter((o) => o.crateRef !== crate);
    this.crates = this.crates.filter((c) => c !== crate);
  }

  updateInteractables(
    dt: number,
    elapsedScaled: number,
    gameplayActive: boolean,
    fighters: readonly ArenaFighterRef[],
    projectiles: readonly ArenaProjectileRef[]
  ): void {
    for (const p of this.portals) {
      p.update(dt, elapsedScaled, gameplayActive, fighters, projectiles);
    }
    for (const m of this.moats) {
      m.update(elapsedScaled, gameplayActive, fighters);
    }
    if (this.fountain) {
      this.fountain.update(dt, elapsedScaled, gameplayActive, fighters);
    }
    for (const barrel of this.barrels) {
      barrel.update(dt, elapsedScaled, gameplayActive, fighters, this.barrels);
    }
    for (const rune of this.runes) {
      rune.update(dt, elapsedScaled, gameplayActive, fighters, projectiles, this.runeBlocked);
    }
    for (const bush of this.foliage) {
      bush.update(dt, elapsedScaled, fighters, projectiles);
    }

    for (const b of this.wavingBanners) {
      b.pivot.rotation.x = 0.08 + Math.sin(elapsedScaled * 3.1 + b.phase) * 0.12;
      b.pivot.rotation.z = Math.cos(elapsedScaled * 2.3 + b.phase) * 0.06;
    }
    for (const f of this.brazierFlames) {
      const flicker = 1 + Math.sin(elapsedScaled * 11 + f.phase) * 0.12;
      f.mesh.scale.set(0.72 * flicker, 0.85 * (2 - flicker * 0.85), 0.72 * flicker);
      f.mesh.position.y = f.baseY + Math.sin(elapsedScaled * 8 + f.phase) * 0.05;
    }
    for (const m of this.driftingMotes) {
      const t = elapsedScaled * m.speed + m.phase;
      m.mesh.position.set(
        m.baseX + Math.sin(t * 0.9) * 1.1,
        m.baseY + Math.sin(t * 1.5) * 0.25,
        m.baseZ + Math.cos(t * 0.8) * 1.1
      );
    }
    for (const item of this.bobbingDecor) {
      item.obj.position.y = item.baseY + Math.sin(elapsedScaled * item.speed + item.phase) * item.amp;
      if (item.spinY !== 0) {
        item.obj.rotation.y += item.spinY * dt;
      }
    }

    this.syncAnimatedDecor?.();
    RelicShrine.updateAll(dt, elapsedScaled, gameplayActive, fighters);
  }

  getSpawnPoint(slotIndex: number): THREE.Vector3 {
    if (this.spawnPoints.length === 0) return new THREE.Vector3();
    return this.spawnPoints[slotIndex % this.spawnPoints.length].clone();
  }

  getNavigationObstacles(): readonly ObstacleCollider[] {
    return this.obstacles;
  }

  isInMoat(position: THREE.Vector3): boolean {
    for (const moat of this.moats) {
      if (moat.contains(position)) return true;
    }
    return false;
  }

  getMoatBounds(): Array<{ minX: number; maxX: number; minZ: number; maxZ: number }> {
    return this.moats.map((m) => m.getBounds());
  }

  getElevatedAccessPoints(): readonly ElevatedAccessPoint[] {
    return this.elevatedAccessPoints;
  }

  hasLineOfSight(x0: number, z0: number, x1: number, z1: number, ignoreCrates = true): boolean {
    const res = this.sweepCircleObstacles(x0, z0, x1, z1, 0.22, false, 0.85);
    if (!res.hit) return true;
    if (ignoreCrates && res.collider?.crateRef) return true;
    return false;
  }

  getRandomSafeInteriorPoint(): THREE.Vector3 {
    const cfg = ConfigManager.current.arena;
    const moatBounds = this.getMoatBounds();
    for (let attempt = 0; attempt < 28; attempt++) {
      const x = (Math.random() * 2 - 1) * (cfg.arenaWidth * 0.36);
      const z = (Math.random() * 2 - 1) * (cfg.arenaDepth * 0.34);
      if (!this.isPointInsidePlayableFloor(x, z, 1.35)) continue;
      if (this.overlapsAnyObstacle(x, z, 1.0)) continue;
      const inMoat = moatBounds.some(
        (m) => x >= m.minX - 0.6 && x <= m.maxX + 0.6 && z >= m.minZ - 0.6 && z <= m.maxZ + 0.6
      );
      if (inMoat) continue;
      const y = this.sampleGroundElevation(x, z, 10);
      return new THREE.Vector3(x, y, z);
    }
    return new THREE.Vector3(0, 0, 0);
  }

  sampleGroundElevation(x: number, z: number, currentY: number): number {
    let groundY = 0;

    for (const r of this.elevatedRamps) {
      const isAlongX = r.rampAxis === '+x' || r.rampAxis === '-x';
      const inBounds = isAlongX
        ? x >= r.minX - 0.16 &&
          x <= r.maxX + 0.16 &&
          z >= r.minZ - 0.02 &&
          z <= r.maxZ + 0.02
        : z >= r.minZ - 0.16 &&
          z <= r.maxZ + 0.16 &&
          x >= r.minX - 0.02 &&
          x <= r.maxX + 0.02;

      if (inBounds) {
        const span = isAlongX ? r.maxX - r.minX : r.maxZ - r.minZ;
        const effectiveSpan = Math.max(0.25, span - 0.28);
        let t = 0;
        if (r.rampAxis === '+x') {
          t = (x - r.minX) / effectiveSpan;
        } else if (r.rampAxis === '-x') {
          t = (r.maxX - x) / effectiveSpan;
        } else if (r.rampAxis === '+z') {
          t = (z - r.minZ) / effectiveSpan;
        } else {
          t = (r.maxZ - z) / effectiveSpan;
        }
        t = Math.max(0, Math.min(1, t));
        const rampY = r.lowY + (r.highY - r.lowY) * t;
        if (currentY >= rampY - 0.55) {
          groundY = Math.max(groundY, rampY);
        }
      }
    }

    for (const p of this.elevatedPlatforms) {
      if (
        x >= p.minX - 0.12 &&
        x <= p.maxX + 0.12 &&
        z >= p.minZ - 0.12 &&
        z <= p.maxZ + 0.12 &&
        currentY >= p.topY - 0.35
      ) {
        groundY = Math.max(groundY, p.topY);
      }
    }

    return groundY;
  }

  /**
   * True when solid, unbreakable geometry (perimeter walls, building bodies, pillars,
   * stair cheeks, staircase ramps) blocks a straight attack line between two 3D points.
   * Breakable crates and barrels never block here (they are handled by their own logic).
   * Height-aware: a line passing above an obstacle's top (e.g. from a rooftop) is clear.
   */
  isAttackBlocked(x0: number, y0: number, z0: number, x1: number, y1: number, z1: number): boolean {
    const dx = x1 - x0;
    const dz = z1 - z0;
    const dy = y1 - y0;
    if (Math.abs(dx) < 1e-6 && Math.abs(dz) < 1e-6) return false;

    // Perimeter wall segments are infinitely tall
    for (const seg of this.wallSegments) {
      if (this.intersectRaySeg(x0, z0, dx, dz, seg.ax, seg.az, seg.bx, seg.bz) !== null) return true;
    }

    const clipSegToBox = (
      minX: number,
      maxX: number,
      minZ: number,
      maxZ: number
    ): [number, number] | null => {
      let tmin = 0;
      let tmax = 1;
      if (Math.abs(dx) < 1e-8) {
        if (x0 < minX || x0 > maxX) return null;
      } else {
        let t1 = (minX - x0) / dx;
        let t2 = (maxX - x0) / dx;
        if (t1 > t2) [t1, t2] = [t2, t1];
        tmin = Math.max(tmin, t1);
        tmax = Math.min(tmax, t2);
        if (tmin > tmax) return null;
      }
      if (Math.abs(dz) < 1e-8) {
        if (z0 < minZ || z0 > maxZ) return null;
      } else {
        let t1 = (minZ - z0) / dz;
        let t2 = (maxZ - z0) / dz;
        if (t1 > t2) [t1, t2] = [t2, t1];
        tmin = Math.max(tmin, t1);
        tmax = Math.min(tmax, t2);
        if (tmin > tmax) return null;
      }
      return [tmin, tmax];
    };

    // Interior solid obstacles (buildings, pillars, stair cheeks)
    for (const ob of this.obstacles) {
      if (ob.crateRef || ob.barrelRef) continue;
      const span = clipSegToBox(ob.minX, ob.maxX, ob.minZ, ob.maxZ);
      if (!span) continue;
      if (ob.topY === undefined) return true;
      const lowestY = Math.min(y0 + dy * span[0], y0 + dy * span[1]);
      if (lowestY < ob.topY - 0.05) return true;
    }

    // Staircase ramps: solid wedge underneath the walkable slope
    for (const r of this.elevatedRamps) {
      const span = clipSegToBox(r.minX, r.maxX, r.minZ, r.maxZ);
      if (!span) continue;
      const samples = 6;
      for (let i = 0; i <= samples; i++) {
        const t = span[0] + (span[1] - span[0]) * (i / samples);
        const rampY = this.rampHeightAt(r, x0 + dx * t, z0 + dz * t);
        if (y0 + dy * t < rampY - 0.08) return true;
      }
    }

    return false;
  }

  private rampHeightAt(r: ElevatedRamp, x: number, z: number): number {
    const isAlongX = r.rampAxis === '+x' || r.rampAxis === '-x';
    const span = isAlongX ? r.maxX - r.minX : r.maxZ - r.minZ;
    const effectiveSpan = Math.max(0.25, span - 0.28);
    let t = 0;
    if (r.rampAxis === '+x') t = (x - r.minX) / effectiveSpan;
    else if (r.rampAxis === '-x') t = (r.maxX - x) / effectiveSpan;
    else if (r.rampAxis === '+z') t = (z - r.minZ) / effectiveSpan;
    else t = (r.maxZ - z) / effectiveSpan;
    t = Math.max(0, Math.min(1, t));
    return r.lowY + (r.highY - r.lowY) * t;
  }

  updateSuddenDeathVisual(active: boolean, radius: number): void {
    if (!this.suddenDeathRing) return;
    this.suddenDeathRing.visible = active;
    if (active) {
      this.suddenDeathRing.scale.set(radius * 2, 0.03, radius * 2);
    }
  }

  overlapsAnyObstacle(x: number, z: number, radius: number): boolean {
    return this.findFirstOverlap(x, z, radius) !== null;
  }

  private findFirstOverlap(x: number, z: number, radius: number, footY = 0): ObstacleCollider | null {
    const r2 = radius * radius;
    for (const ob of this.obstacles) {
      if (ob.topY !== undefined && footY >= ob.topY - 0.35) continue;
      const cx = Math.max(ob.minX, Math.min(ob.maxX, x));
      const cz = Math.max(ob.minZ, Math.min(ob.maxZ, z));
      const dx = x - cx;
      const dz = z - cz;
      if (dx * dx + dz * dz < r2) {
        return ob;
      }
    }
    return null;
  }

  resolveCircleObstacles(
    x: number,
    z: number,
    radius: number,
    footY = 0
  ): { x: number; z: number } {
    let rx = x;
    let rz = z;
    const r2 = radius * radius;
    const cfg = ConfigManager.current.arena;
    const halfW = cfg.arenaWidth * 0.5 - radius;
    const halfD = cfg.arenaDepth * 0.5 - radius;

    for (let pass = 0; pass < 5; pass++) {
      // 1. Interior obstacle AABB push-out
      for (const ob of this.obstacles) {
        if (ob.topY !== undefined && footY >= ob.topY - 0.35) continue;
        const cx = Math.max(ob.minX, Math.min(ob.maxX, rx));
        const cz = Math.max(ob.minZ, Math.min(ob.maxZ, rz));
        const dx = rx - cx;
        const dz = rz - cz;
        const distSq = dx * dx + dz * dz;

        if (distSq < r2) {
          if (distSq > 1e-8) {
            const dist = Math.sqrt(distSq);
            const push = radius - dist;
            rx += (dx / dist) * push;
            rz += (dz / dist) * push;
          } else {
            const left = Math.abs(rx - ob.minX);
            const right = Math.abs(ob.maxX - rx);
            const top = Math.abs(rz - ob.minZ);
            const bot = Math.abs(ob.maxZ - rz);
            const minEdge = Math.min(left, right, top, bot);
            if (minEdge === left) rx = ob.minX - radius;
            else if (minEdge === right) rx = ob.maxX + radius;
            else if (minEdge === top) rz = ob.minZ - radius;
            else rz = ob.maxZ + radius;
          }
        }
      }

      // 2. Polygon containment: if outside polygon, project onto closest wall's inward side
      if (this.arenaPolygon.length >= 3 && !this.isPointInsidePolygon(rx, rz)) {
        let bestDistSq = Infinity;
        let bestX = rx;
        let bestZ = rz;
        for (const seg of this.wallSegments) {
          const abx = seg.bx - seg.ax;
          const abz = seg.bz - seg.az;
          const abLenSq = abx * abx + abz * abz;
          const u =
            abLenSq > 1e-8
              ? Math.max(0, Math.min(1, ((rx - seg.ax) * abx + (rz - seg.az) * abz) / abLenSq))
              : 0;
          const cx = seg.ax + abx * u;
          const cz = seg.az + abz * u;
          const dSq = (rx - cx) * (rx - cx) + (rz - cz) * (rz - cz);
          if (dSq < bestDistSq) {
            bestDistSq = dSq;
            bestX = cx + seg.nx * (radius + 0.02);
            bestZ = cz + seg.nz * (radius + 0.02);
          }
        }
        rx = bestX;
        rz = bestZ;
      }

      // 3. Wall segment clearance (concave-safe: only triggers within radius of segment)
      for (const seg of this.wallSegments) {
        const abx = seg.bx - seg.ax;
        const abz = seg.bz - seg.az;
        const abLenSq = abx * abx + abz * abz;
        const u =
          abLenSq > 1e-8
            ? Math.max(0, Math.min(1, ((rx - seg.ax) * abx + (rz - seg.az) * abz) / abLenSq))
            : 0;
        const cx = seg.ax + abx * u;
        const cz = seg.az + abz * u;
        const dx = rx - cx;
        const dz = rz - cz;
        const distSq = dx * dx + dz * dz;

        if (distSq < r2) {
          if (u > 1e-4 && u < 1 - 1e-4) {
            const signedDist = dx * seg.nx + dz * seg.nz;
            if (signedDist < radius) {
              const push = radius - signedDist;
              rx += seg.nx * push;
              rz += seg.nz * push;
            }
          } else if (distSq > 1e-8) {
            const dist = Math.sqrt(distSq);
            const push = radius - dist;
            rx += (dx / dist) * push;
            rz += (dz / dist) * push;
          } else {
            rx += seg.nx * radius;
            rz += seg.nz * radius;
          }
        }
      }

      // 4. Outer bounds clamp
      rx = Math.max(-halfW, Math.min(halfW, rx));
      rz = Math.max(-halfD, Math.min(halfD, rz));
    }

    return { x: rx, z: rz };
  }

  resolveCircleMovement(
    prevX: number,
    prevZ: number,
    nextX: number,
    nextZ: number,
    radius: number,
    footY = 0
  ): { x: number; z: number; blocked: boolean } {
    const moveDist = Math.hypot(nextX - prevX, nextZ - prevZ);
    if (moveDist < 1e-6) {
      const res = this.resolveCircleObstacles(prevX, prevZ, radius, footY);
      return { x: res.x, z: res.z, blocked: false };
    }

    const maxStep = Math.max(0.16, radius * 0.35);
    const steps = Math.min(24, Math.max(1, Math.ceil(moveDist / maxStep)));
    const stepDx = (nextX - prevX) / steps;
    const stepDz = (nextZ - prevZ) / steps;

    let curX = prevX;
    let curZ = prevZ;
    for (let s = 0; s < steps; s++) {
      const res = this.resolveCircleObstacles(curX + stepDx, curZ + stepDz, radius, footY);
      if (this.arenaPolygon.length >= 3 && !this.isPointInsidePolygon(res.x, res.z)) {
        break;
      }
      curX = res.x;
      curZ = res.z;
    }

    const blocked = Math.hypot(curX - nextX, curZ - nextZ) > 0.002;
    return { x: curX, z: curZ, blocked };
  }

  private intersectRaySeg(
    x0: number,
    z0: number,
    dx: number,
    dz: number,
    ax: number,
    az: number,
    bx: number,
    bz: number
  ): number | null {
    const sx = bx - ax;
    const sz = bz - az;
    const denom = dx * sz - dz * sx;
    if (Math.abs(denom) < 1e-8) return null;
    const rx = ax - x0;
    const rz = az - z0;
    const t = (rx * sz - rz * sx) / denom;
    const u = (rx * dz - rz * dx) / denom;
    if (t >= 0 && t <= 1 && u >= 0 && u <= 1) return t;
    return null;
  }

  private intersectRayCircle(
    x0: number,
    z0: number,
    dx: number,
    dz: number,
    cx: number,
    cz: number,
    r: number
  ): number | null {
    const a = dx * dx + dz * dz;
    if (a < 1e-8 || r <= 0) return null;
    const fx = x0 - cx;
    const fz = z0 - cz;
    const b = 2 * (fx * dx + fz * dz);
    const c = fx * fx + fz * fz - r * r;
    const disc = b * b - 4 * a * c;
    if (disc < 0) return null;
    const sqrtD = Math.sqrt(disc);
    const t1 = (-b - sqrtD) / (2 * a);
    if (t1 >= 0 && t1 <= 1) return t1;
    return null;
  }

  sweepCircleObstacles(
    x0: number,
    z0: number,
    x1: number,
    z1: number,
    radius: number,
    ignoreInteriorPillars: boolean,
    flightY = 0.85
  ): SweepHitResult {
    let bestT = Infinity;
    let bestCol: ObstacleCollider | null = null;
    const dx = x1 - x0;
    const dz = z1 - z0;

    for (const ob of this.obstacles) {
      if (ob.topY !== undefined && flightY > ob.topY + 0.05) continue;
      if (ignoreInteriorPillars && !ob.isWall && !ob.crateRef && !ob.barrelRef) continue;

      const minX = ob.minX - radius;
      const maxX = ob.maxX + radius;
      const minZ = ob.minZ - radius;
      const maxZ = ob.maxZ + radius;

      let tmin = 0;
      let tmax = 1;

      if (Math.abs(dx) < 1e-8) {
        if (x0 < minX || x0 > maxX) continue;
      } else {
        const inv = 1 / dx;
        let t1 = (minX - x0) * inv;
        let t2 = (maxX - x0) * inv;
        if (t1 > t2) [t1, t2] = [t2, t1];
        tmin = Math.max(tmin, t1);
        tmax = Math.min(tmax, t2);
        if (tmin > tmax) continue;
      }

      if (Math.abs(dz) < 1e-8) {
        if (z0 < minZ || z0 > maxZ) continue;
      } else {
        const inv = 1 / dz;
        let t1 = (minZ - z0) * inv;
        let t2 = (maxZ - z0) * inv;
        if (t1 > t2) [t1, t2] = [t2, t1];
        tmin = Math.max(tmin, t1);
        tmax = Math.min(tmax, t2);
        if (tmin > tmax) continue;
      }

      if (tmin >= 0 && tmin <= 1 && tmin < bestT) {
        bestT = tmin;
        bestCol = ob;
      }
    }

    // Sweep against polygon perimeter wall segments
    for (let i = 0; i < this.wallSegments.length; i++) {
      const seg = this.wallSegments[i];
      let segT = Infinity;
      const tIn = this.intersectRaySeg(
        x0,
        z0,
        dx,
        dz,
        seg.ax + seg.nx * radius,
        seg.az + seg.nz * radius,
        seg.bx + seg.nx * radius,
        seg.bz + seg.nz * radius
      );
      if (tIn !== null && tIn < segT) segT = tIn;

      const tMid = this.intersectRaySeg(x0, z0, dx, dz, seg.ax, seg.az, seg.bx, seg.bz);
      if (tMid !== null && tMid < segT) segT = tMid;

      const tA = this.intersectRayCircle(x0, z0, dx, dz, seg.ax, seg.az, radius);
      if (tA !== null && tA < segT) segT = tA;

      const tB = this.intersectRayCircle(x0, z0, dx, dz, seg.bx, seg.bz, radius);
      if (tB !== null && tB < segT) segT = tB;

      if (segT < bestT && segT <= 1) {
        bestT = segT;
        bestCol = {
          id: -100 - i,
          name: `Wall_Edge_${i}`,
          minX: Math.min(seg.ax, seg.bx),
          maxX: Math.max(seg.ax, seg.bx),
          minZ: Math.min(seg.az, seg.bz),
          maxZ: Math.max(seg.az, seg.bz),
          isWall: true,
        };
      }
    }

    if (bestCol !== null) {
      return {
        hit: true,
        t: bestT,
        point: new THREE.Vector3(x0 + dx * bestT, flightY, z0 + dz * bestT),
        collider: bestCol,
      };
    }

    return {
      hit: false,
      t: 1,
      point: new THREE.Vector3(x1, flightY, z1),
      collider: null,
    };
  }

  smashCratesInCircle(
    cx: number,
    cz: number,
    radius: number,
    instigator: AllyComparable | null = null
  ): void {
    const r2 = radius * radius;
    const toSmash = this.crates.filter((c) => {
      if (c.isShattered) return false;
      const dx = c.position.x - cx;
      const dz = c.position.z - cz;
      return dx * dx + dz * dz <= r2 + 0.45;
    });
    for (const c of toSmash) {
      c.shatter();
    }

    for (const b of this.barrels) {
      if (!b.isAlive) continue;
      const dx = b.position.x - cx;
      const dz = b.position.z - cz;
      const dist = Math.hypot(dx, dz);
      if (dist <= radius + 0.65) {
        const dir =
          dist > 0.01 ? new THREE.Vector3(dx / dist, 0, dz / dist) : new THREE.Vector3(0, 0, 1);
        b.ignite(dir, instigator, false);
      }
    }
  }

  clampToSafeArenaPoint(pos: THREE.Vector3): THREE.Vector3 {
    const resolved = this.resolveCircleObstacles(pos.x, pos.z, 0.95, 10);
    let x = resolved.x;
    let z = resolved.z;

    const surfY = this.sampleGroundElevation(x, z, 10);
    const hit = this.findFirstOverlap(x, z, 0.65, surfY);
    if (hit) {
      const obCx = (hit.minX + hit.maxX) * 0.5;
      const obCz = (hit.minZ + hit.maxZ) * 0.5;
      let px = x - obCx;
      let pz = z - obCz;
      const len = Math.hypot(px, pz);
      if (len < 0.01) {
        px = 0;
        pz = 1;
      } else {
        px /= len;
        pz /= len;
      }
      const pushed = this.resolveCircleObstacles(obCx + px * 1.65, obCz + pz * 1.65, 0.85, 10);
      x = pushed.x;
      z = pushed.z;
    }

    const finalY = this.sampleGroundElevation(x, z, 10);
    return new THREE.Vector3(x, finalY, z);
  }
}

export const ArenaBuilder = new ArenaBuilderImpl();
