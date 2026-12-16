import * as THREE from 'three';
import { ConfigManager } from '../config/configManager';
import { rgb, setUnityEuler, VisualFactory } from '../core/visualFactory';
import { AllyComparable } from '../input/types';
import {
  AlchemistBarrel,
  ArenaFighterRef,
  ArenaProjectileRef,
  DestructibleCrate,
  GeyserVent,
  InteractiveFoliage,
  MoatWaterHazard,
  ObstacleCollider,
  RelicShrine,
  RunicPortal,
  SunstoneFountain,
  SunstoneLaunchPad,
} from './arenaInteractables';
import {
  ArenaThemeBlueprint,
  ElevatedStructureSpec,
  getArenaThemeBlueprint,
  RampAxis,
  StairSide,
} from './arenaThemeBlueprints';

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
  grout: THREE.Material;
  tileA: THREE.Material;
  tileB: THREE.Material;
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

  private arenaRoot: THREE.Group | null = null;
  private suddenDeathRing: THREE.Mesh | null = null;
  private spawnPoints: THREE.Vector3[] = [];
  private obstacles: ObstacleCollider[] = [];
  private elevatedPlatforms: ElevatedPlatform[] = [];
  private elevatedRamps: ElevatedRamp[] = [];
  private crates: DestructibleCrate[] = [];
  private portals: RunicPortal[] = [];
  private moats: MoatWaterHazard[] = [];
  private geysers: GeyserVent[] = [];

  private fountain: SunstoneFountain | null = null;
  private launchPads: SunstoneLaunchPad[] = [];
  private barrels: AlchemistBarrel[] = [];
  private foliage: InteractiveFoliage[] = [];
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

  private createThemeMaterials(bp: ArenaThemeBlueprint): ThemeMaterials {
    const p = bp.palette;
    return {
      grout: VisualFactory.createLitMaterial(p.grout, 0.02, 0.14),
      tileA: VisualFactory.createLitMaterial(p.tileA, 0.02, 0.18),
      tileB: VisualFactory.createLitMaterial(p.tileB, 0.02, 0.16),
      wall: VisualFactory.createLitMaterial(p.wall, 0.12, 0.32),
      terrace: VisualFactory.createLitMaterial(p.terrace, 0.1, 0.28),
      trim: VisualFactory.createLitMaterial(p.trim, 0.65, 0.78),
      accentPrimary: VisualFactory.createLitMaterial(p.accentPrimary, 0.22, 0.65),
      accentSecondary: VisualFactory.createLitMaterial(p.accentSecondary, 0.2, 0.58),
      accentTertiary: VisualFactory.createLitMaterial(p.accentTertiary, 0.14, 0.48),
      cornice: VisualFactory.createLitMaterial(p.cornice, 0.14, 0.38),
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
      slit: VisualFactory.createLitMaterial(rgb(0.12, 0.13, 0.18), 0.1, 0.2),
    };
  }

  private applyBlueprintAtmosphere(bp: ArenaThemeBlueprint): void {
    if (!this.scene) return;
    const at = bp.atmosphere;
    this.scene.background = new THREE.Color(at.skyColor.r, at.skyColor.g, at.skyColor.b);
    this.scene.fog = at.fogColor
      ? new THREE.FogExp2(
          new THREE.Color(at.fogColor.r, at.fogColor.g, at.fogColor.b).getHex(),
          at.fogDensity
        )
      : null;

    if (this.sunLight) {
      this.sunLight.color.setHex(at.sunColor);
      this.sunLight.intensity = at.sunIntensity;
    }
    if (this.hemiLight) {
      this.hemiLight.color.setHex(at.hemiSkyColor);
      this.hemiLight.groundColor.setHex(at.hemiGroundColor);
      this.hemiLight.intensity = at.hemiIntensity;
    }
    if (this.ambientLight) {
      this.ambientLight.color.setHex(at.ambientColor);
      this.ambientLight.intensity = at.ambientIntensity;
    }
  }

  buildArena(roundNumber = 1): void {
    if (!this.scene) return;

    if (this.arenaRoot) {
      this.scene.remove(this.arenaRoot);
      this.arenaRoot = null;
    }
    RelicShrine.clearAll();

    this.arenaRoot = new THREE.Group();
    this.arenaRoot.name = 'MysticalArena';
    this.scene.add(this.arenaRoot);

    this.spawnPoints = [];
    this.obstacles = [];
    this.elevatedPlatforms = [];
    this.elevatedRamps = [];
    this.crates = [];
    this.portals = [];
    this.moats = [];
    this.geysers = [];
    this.fountain = null;
    this.launchPads = [];
    this.barrels = [];
    this.foliage = [];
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
        ? ((Math.max(1, roundNumber) - 1) % 4) + 1
        : Math.max(1, Math.min(4, Math.round(cfg.arenaPreset)));

    const bp = getArenaThemeBlueprint(theme);
    this.currentArenaThemeIndex = bp.id;
    this.currentArenaName = bp.name;

    this.applyBlueprintAtmosphere(bp);
    const mats = this.createThemeMaterials(bp);

    // Repeatable 6-stage procedural arena assembly pipeline
    this.buildSurroundings(bp, mats, w, d);
    this.buildFloorAndMosaic(bp, mats, w, d);
    this.buildPerimeterAndLandmarks(bp, mats, w, d);
    this.buildThemedPillars(bp, mats, w, d, cfg.pillarCount);
    this.buildElevatedStructures(bp, mats, w, d);
    this.buildBlueprintInteractables(bp, w, d, cfg.destructibleCrateCount);
    this.buildAmbientMotes(bp, w, d);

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

    // 8 Symmetric Spawn Points (4 corners + 4 cardinal midpoints)
    const sx = w * 0.36;
    const sz = d * 0.33;
    const rawSpawns = [
      new THREE.Vector3(-sx, 0, -sz),
      new THREE.Vector3(sx, 0, sz),
      new THREE.Vector3(-sx, 0, sz),
      new THREE.Vector3(sx, 0, -sz),
      new THREE.Vector3(0, 0, -sz * 0.95),
      new THREE.Vector3(0, 0, sz * 0.95),
      new THREE.Vector3(-sx * 1.02, 0, 0),
      new THREE.Vector3(sx * 1.02, 0, 0),
    ];
    for (const sp of rawSpawns) {
      this.spawnPoints.push(this.clampToSafeArenaPoint(sp));
    }
  }

  // =========================================================================
  // STAGE 1: OUTER LANDSCAPE & SURROUNDINGS
  // =========================================================================
  private buildSurroundings(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;

    if (bp.surroundStyle === 'meadow') {
      const meadowMat = VisualFactory.createLitMaterial(rgb(0.24, 0.58, 0.25), 0.04, 0.2);
      const meadowLightMat = VisualFactory.createLitMaterial(rgb(0.32, 0.68, 0.3), 0.04, 0.24);
      const meadow = VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'CastleMeadow',
        [0, -0.85, 0],
        [w + 46, 0.8, d + 46],
        meadowMat,
        false
      );
      meadow.receiveShadow = true;

      const grassPatches: Array<[number, number, number, number]> = [
        [-w * 0.62, -d * 0.55, 8, 6],
        [w * 0.64, d * 0.5, 9, 7],
        [-w * 0.55, d * 0.62, 7, 5],
        [w * 0.56, -d * 0.62, 8, 6],
        [0, d * 0.72, 14, 5],
        [0, -d * 0.72, 14, 5],
      ];
      for (let i = 0; i < grassPatches.length; i++) {
        const [gx, gz, gw, gd] = grassPatches[i];
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `MeadowPatch_${i}`,
          [gx, -0.44, gz],
          [gw, 0.03, gd],
          meadowLightMat,
          false
        );
      }

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'CastleTerraceStep',
        [0, -0.4, 0],
        [w + 6.4, 0.42, d + 6.4],
        mats.terrace,
        false
      );
      this.buildOuterGardenAndTrees(w, d, mats);
    } else if (bp.surroundStyle === 'sea_cliffs') {
      const seaDeepMat = VisualFactory.createLitMaterial(
        rgb(0.06, 0.34, 0.52),
        0.15,
        0.85,
        rgb(0.03, 0.16, 0.28)
      );
      const waveFoamMat = VisualFactory.createLitMaterial(
        rgb(0.18, 0.58, 0.78),
        0.1,
        0.7,
        rgb(0.08, 0.28, 0.42)
      );
      const seaRockMat = VisualFactory.createLitMaterial(rgb(0.24, 0.28, 0.32), 0.1, 0.28);
      const timberMat = VisualFactory.createLitMaterial(rgb(0.42, 0.28, 0.17), 0.05, 0.25);

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'OuterOcean',
        [0, -0.95, 0],
        [w + 56, 0.7, d + 56],
        seaDeepMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'HarborSeaWallBase',
        [0, -0.45, 0],
        [w + 6.8, 0.55, d + 6.8],
        mats.terrace,
        false
      );

      // Wave crest strips & coastal sea-stacks
      const waveSpots: Array<[number, number, number, number]> = [
        [-w * 0.68, -d * 0.28, 7, 1.4],
        [w * 0.7, d * 0.24, 8, 1.5],
        [-w * 0.28, d * 0.74, 9, 1.4],
        [w * 0.32, -d * 0.74, 8, 1.3],
      ];
      for (let i = 0; i < waveSpots.length; i++) {
        const [wx, wz, ww, wd] = waveSpots[i];
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `WaveCrest_${i}`,
          [wx, -0.58, wz],
          [ww, 0.05, wd],
          waveFoamMat,
          false
        );
      }

      const rockStacks: Array<[number, number, number]> = [
        [-w * 0.5 - 5.2, -d * 0.34, 2.8],
        [-w * 0.5 - 5.6, d * 0.26, 3.3],
        [w * 0.5 + 5.2, -d * 0.26, 3.1],
        [w * 0.5 + 5.4, d * 0.34, 2.6],
        [-w * 0.28, -d * 0.5 - 5.2, 2.9],
        [w * 0.3, d * 0.5 + 5.2, 3.2],
      ];
      for (let i = 0; i < rockStacks.length; i++) {
        const [rx, rz, h] = rockStacks[i];
        VisualFactory.createPrimitiveVisual(
          'cone',
          this.arenaRoot,
          `SeaStack_${i}`,
          [rx, -0.6 + h * 0.4, rz],
          [3.2, h, 3.2],
          seaRockMat,
          false
        );
      }

      // Timber dock piers jutting from West & East seawalls + bobbing buoys
      for (const side of [-1, 1]) {
        const px = side * (w * 0.5 + 4.4);
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `TimberPier_${side > 0 ? 'E' : 'W'}`,
          [px, -0.22, 0],
          [3.6, 0.16, 4.2],
          timberMat,
          false
        );
        for (const pz of [-1.7, 1.7]) {
          VisualFactory.createPrimitiveVisual(
            'cylinder',
            this.arenaRoot,
            `PierPiling_${side}_${pz}`,
            [px + side * 1.4, -0.1, pz],
            [0.34, 0.65, 0.34],
            timberMat,
            false
          );
        }
        const buoy = VisualFactory.createPrimitiveVisual(
          'cylinder',
          this.arenaRoot,
          `HarborBuoy_${side > 0 ? 'E' : 'W'}`,
          [side * (w * 0.5 + 7.2), -0.36, side * 3.4],
          [0.75, 0.45, 0.75],
          mats.accentSecondary,
          false
        );
        this.bobbingDecor.push({
          obj: buoy,
          baseY: -0.36,
          amp: 0.12,
          speed: 2.1,
          phase: side * 1.4,
          spinY: 0.3,
        });
      }
    } else if (bp.surroundStyle === 'astral_void') {
      const voidMat = VisualFactory.createLitMaterial(
        rgb(0.05, 0.04, 0.12),
        0.1,
        0.2,
        rgb(0.03, 0.02, 0.08)
      );
      const leyMat = VisualFactory.createLitMaterial(
        bp.palette.accentPrimary,
        0.3,
        0.85,
        rgb(0.2, 0.78, 1.0)
      );
      const shardMat = VisualFactory.createLitMaterial(
        bp.palette.accentSecondary,
        0.35,
        0.88,
        rgb(0.75, 0.32, 1.0)
      );

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'AstralAbyssFloor',
        [0, -4.6, 0],
        [w + 80, 0.6, d + 80],
        voidMat,
        false
      );
      // Floating sanctum plinth & glowing celestial leyline halo
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'SanctumPlinth',
        [0, -0.5, 0],
        [w + 5.6, 0.65, d + 5.6],
        mats.terrace,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        'LeylineHaloOuter',
        [0, -0.78, 0],
        [w + 8.5, 0.06, d + 8.5],
        leyMat,
        false
      );

      // 8 Levitating Crystal Shard Islands hovering around the sanctum
      const islandSpots: Array<[number, number]> = [
        [-w * 0.5 - 4.6, -d * 0.32],
        [-w * 0.5 - 4.8, d * 0.32],
        [w * 0.5 + 4.6, -d * 0.32],
        [w * 0.5 + 4.8, d * 0.32],
        [-w * 0.28, -d * 0.5 - 4.4],
        [w * 0.28, -d * 0.5 - 4.4],
        [-w * 0.28, d * 0.5 + 4.4],
        [w * 0.28, d * 0.5 + 4.4],
      ];
      for (let i = 0; i < islandSpots.length; i++) {
        const [ix, iz] = islandSpots[i];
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

        VisualFactory.createPrimitiveVisual(
          'cone',
          island,
          'IslandCrystal',
          [0, 1.15, 0],
          [0.95, 1.8, 0.95],
          i % 2 === 0 ? leyMat : shardMat,
          false
        );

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
      const loamMat = VisualFactory.createLitMaterial(rgb(0.16, 0.32, 0.16), 0.04, 0.2);
      const mossPatchMat = VisualFactory.createLitMaterial(rgb(0.24, 0.48, 0.2), 0.04, 0.24);
      const oakTrunkMat = VisualFactory.createLitMaterial(rgb(0.32, 0.21, 0.13), 0.05, 0.25);
      const canopyAutumnMat = VisualFactory.createLitMaterial(rgb(0.86, 0.42, 0.16), 0.05, 0.34);
      const canopyGoldMat = VisualFactory.createLitMaterial(rgb(0.92, 0.68, 0.2), 0.05, 0.34);
      const canopyMossMat = VisualFactory.createLitMaterial(rgb(0.18, 0.5, 0.22), 0.05, 0.32);

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'ForestLoam',
        [0, -0.85, 0],
        [w + 48, 0.8, d + 48],
        loamMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'RuinMossTerrace',
        [0, -0.4, 0],
        [w + 6.2, 0.42, d + 6.2],
        mats.terrace,
        false
      );

      const forestSpots: Array<[number, number]> = [
        [-w * 0.5 - 4.4, -d * 0.34],
        [-w * 0.5 - 4.6, 0],
        [-w * 0.5 - 4.4, d * 0.34],
        [w * 0.5 + 4.4, -d * 0.34],
        [w * 0.5 + 4.6, 0],
        [w * 0.5 + 4.4, d * 0.34],
        [-w * 0.35, -d * 0.5 - 4.2],
        [0, -d * 0.5 - 4.6],
        [w * 0.35, -d * 0.5 - 4.2],
        [-w * 0.35, d * 0.5 + 4.2],
        [0, d * 0.5 + 4.6],
        [w * 0.35, d * 0.5 + 4.2],
      ];
      for (let i = 0; i < forestSpots.length; i++) {
        const [fx, fz] = forestSpots[i];
        const tree = new THREE.Group();
        tree.name = `AncientOak_${i}`;
        tree.position.set(fx, -0.45, fz);
        this.arenaRoot.add(tree);

        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tree,
          'OakTrunk',
          [0, 1.35, 0],
          [0.68, 1.35, 0.68],
          oakTrunkMat,
          true
        );
        const cMat =
          i % 3 === 0 ? canopyAutumnMat : i % 3 === 1 ? canopyGoldMat : canopyMossMat;
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tree,
          'OakCrownA',
          [0, 3.1, 0],
          [3.1, 2.2, 3.1],
          cMat,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tree,
          'OakCrownB',
          [0.85, 2.75, 0.6],
          [2.1, 1.6, 2.1],
          mossPatchMat,
          false
        );
      }

      // Giant outer fairy-ring mushrooms outside the ruin walls
      const shroomSpots: Array<[number, number]> = [
        [-w * 0.5 - 2.6, -d * 0.2],
        [w * 0.5 + 2.6, d * 0.2],
        [-w * 0.22, d * 0.5 + 2.5],
        [w * 0.22, -d * 0.5 - 2.5],
      ];
      for (let i = 0; i < shroomSpots.length; i++) {
        const [sx, sz] = shroomSpots[i];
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

  private buildOuterGardenAndTrees(w: number, d: number, mats: ThemeMaterials): void {
    if (!this.arenaRoot) return;
    const trunkMat = VisualFactory.createLitMaterial(rgb(0.42, 0.27, 0.15), 0.05, 0.25);
    const cypressMat = VisualFactory.createLitMaterial(rgb(0.12, 0.44, 0.2), 0.05, 0.3);
    const canopyPinkMat = VisualFactory.createLitMaterial(rgb(0.95, 0.48, 0.62), 0.05, 0.35);
    const canopyGoldMat = VisualFactory.createLitMaterial(rgb(0.96, 0.74, 0.22), 0.05, 0.35);
    const canopyEmeraldMat = VisualFactory.createLitMaterial(rgb(0.22, 0.62, 0.26), 0.05, 0.32);

    const treePositions: Array<[number, number]> = [
      [-w * 0.5 - 4.2, -d * 0.35],
      [-w * 0.5 - 4.4, d * 0.0],
      [-w * 0.5 - 4.2, d * 0.35],
      [w * 0.5 + 4.2, -d * 0.35],
      [w * 0.5 + 4.4, d * 0.0],
      [w * 0.5 + 4.2, d * 0.35],
      [-w * 0.36, -d * 0.5 - 4.2],
      [-w * 0.12, -d * 0.5 - 4.5],
      [w * 0.12, -d * 0.5 - 4.5],
      [w * 0.36, -d * 0.5 - 4.2],
      [-w * 0.38, d * 0.5 + 4.3],
      [-w * 0.18, d * 0.5 + 4.5],
      [w * 0.18, d * 0.5 + 4.5],
      [w * 0.38, d * 0.5 + 4.3],
      [-w * 0.5 - 5.2, -d * 0.5 - 3.6],
      [w * 0.5 + 5.2, -d * 0.5 - 3.6],
    ];

    for (let i = 0; i < treePositions.length; i++) {
      const [tx, tz] = treePositions[i];
      const treeGroup = new THREE.Group();
      treeGroup.name = `OuterTree_${i}`;
      treeGroup.position.set(tx, -0.45, tz);
      this.arenaRoot.add(treeGroup);

      VisualFactory.createPrimitiveVisual(
        'cylinder',
        treeGroup,
        'Trunk',
        [0, 1.1, 0],
        [0.48, 1.1, 0.48],
        trunkMat,
        true
      );

      if (i % 2 === 0) {
        VisualFactory.createPrimitiveVisual(
          'cone',
          treeGroup,
          'CypressLower',
          [0, 2.7, 0],
          [2.1, 3.2, 2.1],
          cypressMat,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cone',
          treeGroup,
          'CypressTop',
          [0, 4.1, 0],
          [1.45, 2.4, 1.45],
          canopyEmeraldMat,
          true
        );
      } else {
        const crownMat =
          i % 6 === 1 ? canopyPinkMat : i % 6 === 3 ? canopyGoldMat : canopyEmeraldMat;
        VisualFactory.createPrimitiveVisual(
          'sphere',
          treeGroup,
          'CrownMain',
          [0, 2.7, 0],
          [2.5, 2.1, 2.5],
          crownMat,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          treeGroup,
          'CrownSubA',
          [0.75, 2.45, 0.55],
          [1.65, 1.45, 1.65],
          crownMat,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          treeGroup,
          'CrownSubB',
          [-0.7, 2.5, -0.45],
          [1.6, 1.4, 1.6],
          crownMat,
          false
        );
      }
    }

    const flowerMats = [mats.accentSecondary, mats.trim, mats.accentPrimary, mats.cornice];
    const outerBeds: Array<[number, number]> = [
      [-w * 0.26, -d * 0.5 - 2.3],
      [w * 0.26, -d * 0.5 - 2.3],
      [-w * 0.28, d * 0.5 + 2.3],
      [w * 0.28, d * 0.5 + 2.3],
      [-w * 0.5 - 2.3, -d * 0.18],
      [-w * 0.5 - 2.3, d * 0.18],
      [w * 0.5 + 2.3, -d * 0.18],
      [w * 0.5 + 2.3, d * 0.18],
    ];
    for (let i = 0; i < outerBeds.length; i++) {
      const [bx, bz] = outerBeds[i];
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `OuterBedBase_${i}`,
        [bx, -0.15, bz],
        [1.9, 0.24, 1.9],
        canopyEmeraldMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `OuterBedBloom_${i}`,
        [bx, 0.05, bz],
        [1.2, 0.35, 1.2],
        flowerMats[i % flowerMats.length],
        false
      );
    }
  }

  // =========================================================================
  // STAGE 2: ARENA FLOOR & INLAID MOSAICS
  // =========================================================================
  private buildFloorAndMosaic(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;

    const floor = VisualFactory.createPrimitiveVisual(
      'cube',
      this.arenaRoot,
      'CourtyardFloor',
      [0, -0.5, 0],
      [w + 1, 1, d + 1],
      mats.grout,
      false
    );
    floor.receiveShadow = true;

    const tilesX = Math.max(4, Math.round(w / 2.2));
    const tilesZ = Math.max(4, Math.round(d / 2.2));
    const tileW = w / tilesX;
    const tileZ = d / tilesZ;

    for (let ix = 0; ix < tilesX; ix++) {
      for (let iz = 0; iz < tilesZ; iz++) {
        const px = -w * 0.5 + (ix + 0.5) * tileW;
        const pz = -d * 0.5 + (iz + 0.5) * tileZ;

        let mat = (ix + iz) % 2 === 0 ? mats.tileA : mats.tileB;
        let tw = tileW * 0.94;
        let tz = tileZ * 0.94;
        if (bp.floorStyle === 'slate_cobble_harbor') {
          // Staggered brick-bond harbor slabs
          mat = (ix + iz * 2) % 3 === 0 ? mats.tileA : mats.tileB;
          tw = tileW * 0.92;
          tz = tileZ * 0.91;
        } else if (bp.floorStyle === 'mossy_ruin_circle') {
          // Organic mossy flagstone variation
          mat = (ix * 3 + iz * 5) % 4 === 0 ? mats.terrace : (ix + iz) % 2 === 0 ? mats.tileA : mats.tileB;
        }

        const tile = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          'StoneTile',
          [px, 0.005, pz],
          [tw, 0.02, tz],
          mat,
          false
        );
        tile.receiveShadow = true;
      }
    }

    // Perimeter Mosaic Runner Border
    const insetX = w * 0.5 - 1.15;
    const insetZ = d * 0.5 - 1.15;
    const stripThick = 0.28;
    const borders: Array<[[number, number, number], [number, number, number], THREE.Material]> = [
      [[0, 0.017, insetZ], [w - 2.0, 0.015, stripThick], mats.accentPrimary],
      [[0, 0.017, -insetZ], [w - 2.0, 0.015, stripThick], mats.accentPrimary],
      [[insetX, 0.017, 0], [stripThick, 0.015, d - 2.0], mats.accentPrimary],
      [[-insetX, 0.017, 0], [stripThick, 0.015, d - 2.0], mats.accentPrimary],
      [[0, 0.019, insetZ - 0.34], [w - 2.6, 0.015, 0.14], mats.trim],
      [[0, 0.019, -insetZ + 0.34], [w - 2.6, 0.015, 0.14], mats.trim],
      [[insetX - 0.34, 0.019, 0], [0.14, 0.015, d - 2.6], mats.trim],
      [[-insetX + 0.34, 0.019, 0], [0.14, 0.015, d - 2.6], mats.trim],
    ];
    for (let i = 0; i < borders.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `MosaicRunner_${i}`,
        borders[i][0],
        borders[i][1],
        borders[i][2],
        false
      );
    }

    // Center floor centerpiece unique to each map
    if (bp.floorStyle === 'checker_sunburst') {
      for (let r = 0; r < 8; r++) {
        const angleDeg = r * 45;
        const rad = (angleDeg * Math.PI) / 180;
        const rayDist = 3.05;
        const ray = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `SunRay_${r}`,
          [Math.sin(rad) * rayDist, 0.016, Math.cos(rad) * rayDist],
          [r % 2 === 0 ? 0.34 : 0.22, 0.015, r % 2 === 0 ? 2.1 : 1.5],
          r % 2 === 0 ? mats.trim : mats.accentSecondary,
          false
        );
        setUnityEuler(ray, 0, angleDeg, 0);
      }
    } else if (bp.floorStyle === 'slate_cobble_harbor') {
      // Nautical compass rose inlay in center
      for (let r = 0; r < 4; r++) {
        const angleDeg = r * 45;
        const spoke = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `CompassSpoke_${r}`,
          [0, 0.016, 0],
          [r % 2 === 0 ? 5.6 : 4.2, 0.015, 0.3],
          r % 2 === 0 ? mats.trim : mats.accentPrimary,
          false
        );
        setUnityEuler(spoke, 0, angleDeg, 0);
      }
    } else if (bp.floorStyle === 'indigo_astrolabe') {
      // Concentric glowing astral rings + leyline crosshairs connecting portals
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        'AstrolabeOuterRing',
        [0, 0.015, 0],
        [7.4, 0.016, 7.4],
        mats.accentPrimary,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        'AstrolabeInnerDisk',
        [0, 0.018, 0],
        [6.8, 0.016, 6.8],
        mats.tileA,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'LeyAxisX',
        [0, 0.019, 0],
        [w * 0.68, 0.014, 0.22],
        mats.accentPrimary,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        'LeyAxisZ',
        [0, 0.019, 0],
        [0.22, 0.014, d * 0.44],
        mats.accentSecondary,
        false
      );
    } else {
      // Mossy Druid stone circle inlay
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        'DruidRingOuter',
        [0, 0.015, 0],
        [6.4, 0.016, 6.4],
        mats.accentPrimary,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        'DruidRingInner',
        [0, 0.018, 0],
        [5.6, 0.016, 5.6],
        mats.tileB,
        false
      );
    }
  }

  // =========================================================================
  // STAGE 3: PERIMETER WALLS, TOWERS, NORTH LANDMARK & BANNERS
  // =========================================================================
  private buildPerimeterAndLandmarks(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;
    const wallH = bp.wallStyle === 'crumbled_ruin' ? 1.5 : 1.9;
    const wallThick = 1.15;

    // Solid collision walls (uniform across all themes)
    this.createWall(
      'Wall_North',
      [0, wallH * 0.5, d * 0.5 + wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      mats.wall
    );
    this.createWall(
      'Wall_South',
      [0, wallH * 0.5, -d * 0.5 - wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      mats.wall
    );
    this.createWall(
      'Wall_East',
      [w * 0.5 + wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      mats.wall
    );
    this.createWall(
      'Wall_West',
      [-w * 0.5 - wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      mats.wall
    );

    // Cornice bands
    const cornices: Array<[[number, number, number], [number, number, number]]> = [
      [[0, wallH + 0.08, d * 0.5 + wallThick * 0.5], [w + wallThick * 2 + 0.2, 0.18, wallThick + 0.22]],
      [[0, wallH + 0.08, -d * 0.5 - wallThick * 0.5], [w + wallThick * 2 + 0.2, 0.18, wallThick + 0.22]],
      [[w * 0.5 + wallThick * 0.5, wallH + 0.08, 0], [wallThick + 0.22, 0.18, d + 0.2]],
      [[-w * 0.5 - wallThick * 0.5, wallH + 0.08, 0], [wallThick + 0.22, 0.18, d + 0.2]],
    ];
    for (let i = 0; i < cornices.length; i++) {
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `WallCornice_${i}`,
        cornices[i][0],
        cornices[i][1],
        mats.cornice,
        false
      );
    }

    // Wall Crest Silhouettes
    const spacing = 2.6;
    const countX = Math.floor((w - 2) / spacing);
    const countZ = Math.floor((d - 2) / spacing);
    for (let i = 0; i <= countX; i++) {
      const mx = -w * 0.5 + 1.4 + i * ((w - 2.8) / Math.max(1, countX));
      const crestMat =
        bp.wallStyle === 'astral_colonnade'
          ? i % 2 === 0
            ? mats.accentPrimary
            : mats.trim
          : bp.wallStyle === 'crumbled_ruin' && i % 3 === 1
            ? mats.accentPrimary
            : mats.wall;
      const crestH =
        bp.wallStyle === 'crumbled_ruin'
          ? 0.35 + (i % 3) * 0.38
          : bp.wallStyle === 'astral_colonnade'
            ? 0.85
            : 0.54;
      const crestW = bp.wallStyle === 'astral_colonnade' ? 0.52 : 1.05;

      if (Math.abs(mx) > 2.6) {
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `CrestN_${i}`,
          [mx, wallH + crestH * 0.5 + 0.14, d * 0.5 + wallThick * 0.5],
          [crestW, crestH, 0.72],
          crestMat,
          true
        );
      }
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `CrestS_${i}`,
        [mx, wallH + crestH * 0.5 + 0.14, -d * 0.5 - wallThick * 0.5],
        [crestW, crestH, 0.72],
        crestMat,
        true
      );
    }

    for (let i = 0; i <= countZ; i++) {
      const mz = -d * 0.5 + 1.4 + i * ((d - 2.8) / Math.max(1, countZ));
      const crestMat =
        bp.wallStyle === 'astral_colonnade'
          ? i % 2 === 0
            ? mats.accentSecondary
            : mats.trim
          : mats.wall;
      const crestH = bp.wallStyle === 'crumbled_ruin' ? 0.35 + (i % 2) * 0.42 : 0.54;
      const crestD = bp.wallStyle === 'astral_colonnade' ? 0.52 : 1.05;

      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `CrestE_${i}`,
        [w * 0.5 + wallThick * 0.5, wallH + crestH * 0.5 + 0.14, mz],
        [0.72, crestH, crestD],
        crestMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `CrestW_${i}`,
        [-w * 0.5 - wallThick * 0.5, wallH + crestH * 0.5 + 0.14, mz],
        [0.72, crestH, crestD],
        crestMat,
        true
      );
    }

    this.buildCornerLandmarksAndBraziers(bp, mats, w, d);
    this.buildNorthLandmark(bp, mats, d);
    this.buildWallBannersOrVines(bp, mats, w, d);
  }

  private buildCornerLandmarksAndBraziers(
    bp: ArenaThemeBlueprint,
    mats: ThemeMaterials,
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;
    const towerOffsets: Array<[number, number, boolean]> = [
      [-w * 0.5 - 0.85, -d * 0.5 - 0.85, true],
      [w * 0.5 + 0.85, -d * 0.5 - 0.85, false],
      [-w * 0.5 - 0.85, d * 0.5 + 0.85, false],
      [w * 0.5 + 0.85, d * 0.5 + 0.85, true],
    ];

    for (let i = 0; i < towerOffsets.length; i++) {
      const [tx, tz, alt] = towerOffsets[i];
      const tower = new THREE.Group();
      tower.name = `CornerTower_${i}`;
      tower.position.set(tx, 0, tz);
      this.arenaRoot.add(tower);

      if (bp.wallStyle === 'fortress_bastion') {
        // Heavy square maritime bastion + glowing lighthouse beacon top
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
        VisualFactory.createPrimitiveVisual(
          'cone',
          tower,
          'BastionRoof',
          [0, 5.75, 0],
          [3.4, 2.1, 3.4],
          alt ? mats.accentPrimary : mats.accentSecondary,
          true
        );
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
        // Tall tapered observatory spire + tilted golden armillary ring + floating crystal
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
        const ring = VisualFactory.createPrimitiveVisual(
          'cube',
          tower,
          'ArmillaryRing',
          [0, 5.65, 0],
          [2.3, 0.14, 2.3],
          mats.trim,
          false
        );
        setUnityEuler(ring, 28, 45 * i, 20);
        this.bobbingDecor.push({
          obj: orb,
          baseY: 5.65,
          amp: 0.22,
          speed: 2.0,
          phase: i * 1.1,
          spinY: 0.9,
        });
      } else if (bp.wallStyle === 'crumbled_ruin') {
        // Ruined Druid Dolmen tower wrapped in moss & giant canopy cap
        VisualFactory.createPrimitiveVisual(
          'cylinder',
          tower,
          'RuinTurret',
          [0, 1.9, 0],
          [2.6, 1.9, 2.6],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          tower,
          'MossCap',
          [0, 3.85, 0],
          [3.1, 1.45, 3.1],
          alt ? mats.accentPrimary : mats.accentSecondary,
          true
        );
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
        // Sunstone Courtyard cylindrical pavilion towers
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
        VisualFactory.createPrimitiveVisual(
          'cone',
          tower,
          'PavilionRoof',
          [0, 5.85, 0],
          [3.35, 2.7, 3.35],
          alt ? mats.accentSecondary : mats.accentPrimary,
          true
        );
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
    }

    // Corner Braziers with animated flickering flames
    const brazierSpots: Array<[number, number]> = [
      [-w * 0.5 + 0.2, -d * 0.5 + 0.2],
      [w * 0.5 - 0.2, -d * 0.5 + 0.2],
      [-w * 0.5 + 0.2, d * 0.5 - 0.2],
      [w * 0.5 - 0.2, d * 0.5 - 0.2],
    ];
    for (let i = 0; i < brazierSpots.length; i++) {
      const [px, pz] = brazierSpots[i];
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        `BrazierBase_${i}`,
        [px, 1.3, pz],
        [1.1, 1.3, 1.1],
        mats.trim,
        true
      );
      const flame = VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `BrazierFlame_${i}`,
        [px, 2.75, pz],
        [0.72, 0.85, 0.72],
        mats.flameOuter,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        flame,
        'FlameInnerCore',
        [0, 0.1, 0],
        [0.58, 0.7, 0.58],
        mats.flameCore,
        false
      );
      this.brazierFlames.push({ mesh: flame, baseY: 2.75, phase: i * 1.4 });
    }
  }

  private buildNorthLandmark(bp: ArenaThemeBlueprint, mats: ThemeMaterials, d: number): void {
    if (!this.arenaRoot) return;
    const gate = new THREE.Group();
    gate.name = 'NorthLandmark';
    gate.position.set(0, 0, d * 0.5 + 1.35);
    this.arenaRoot.add(gate);

    const archVoidMat = VisualFactory.createLitMaterial(rgb(0.14, 0.13, 0.16), 0.1, 0.2);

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
      // Druid mossy lintel & glowing forest rune keystone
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
      VisualFactory.createPrimitiveVisual(
        'cone',
        gate,
        'GateCapL',
        [-2.1, 5.3, 0],
        [1.8, 1.5, 1.8],
        mats.accentPrimary,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cone',
        gate,
        'GateCapR',
        [2.1, 5.3, 0],
        [1.8, 1.5, 1.8],
        bp.wallStyle === 'astral_colonnade' ? mats.accentSecondary : mats.accentPrimary,
        true
      );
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
    w: number,
    d: number
  ): void {
    if (!this.arenaRoot) return;
    const bannerMats = [mats.accentSecondary, mats.accentPrimary, mats.accentTertiary, mats.trim];
    const bannerSpecs: Array<[number, number, number, number]> = [
      [-w * 0.25, d * 0.5 - 0.06, 0, 0],
      [w * 0.25, d * 0.5 - 0.06, 0, 1],
      [-w * 0.25, -d * 0.5 + 0.06, 180, 2],
      [w * 0.25, -d * 0.5 + 0.06, 180, 3],
      [-w * 0.5 + 0.06, -d * 0.22, 90, 0],
      [-w * 0.5 + 0.06, d * 0.22, 90, 1],
      [w * 0.5 - 0.06, -d * 0.22, -90, 2],
      [w * 0.5 - 0.06, d * 0.22, -90, 3],
    ];

    for (let i = 0; i < bannerSpecs.length; i++) {
      const [bx, bz, yawDeg, matIdx] = bannerSpecs[i];
      const holder = new THREE.Group();
      holder.name = `WallDraping_${i}`;
      holder.position.set(bx, bp.wallStyle === 'crumbled_ruin' ? 1.48 : 1.68, bz);
      setUnityEuler(holder, 0, yawDeg, 0);
      this.arenaRoot.add(holder);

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
          bannerMats[matIdx],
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

      this.wavingBanners.push({ pivot, phase: i * 0.85 });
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
      const [nx, nz] = bp.pillarLayout[i];
      const px = nx * w;
      const pz = nz * d;
      const name = `RunePillar_${i}`;

      if (bp.pillarStyle === 'sea_bastion_pier') {
        const pillar = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          name,
          [px, 1.05, pz],
          [1.65, 2.1, 1.65],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'PierCap',
          [0, 0.52, 0],
          [1.14, 0.14, 1.14],
          mats.trim,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          pillar,
          'ShipLantern',
          [0, 0.78, 0],
          [0.34, 0.34, 0.34],
          mats.flameCore,
          false
        );
        this.addObstacle(name, px, pz, 1.65, 1.65, false);
      } else if (bp.pillarStyle === 'crystal_obelisk') {
        const pillar = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          name,
          [px, 1.2, pz],
          [1.45, 2.4, 1.45],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'ObeliskGoldBand',
          [0, 0.34, 0],
          [1.12, 0.12, 1.12],
          mats.trim,
          false
        );
        const crown = VisualFactory.createPrimitiveVisual(
          'cone',
          pillar,
          'ObeliskCrystalCrown',
          [0, 0.85, 0],
          [0.72, 0.65, 0.72],
          i % 2 === 0 ? mats.accentPrimary : mats.accentSecondary,
          false
        );
        this.bobbingDecor.push({
          obj: crown,
          baseY: 0.85,
          amp: 0.08,
          speed: 2.4,
          phase: i * 0.7,
          spinY: 0.8,
        });
        this.addObstacle(name, px, pz, 1.45, 1.45, false);
      } else if (bp.pillarStyle === 'mossy_monolith') {
        const pillar = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          name,
          [px, 1.18, pz],
          [1.55, 2.36, 1.55],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'MossCap',
          [0, 0.5, 0],
          [1.14, 0.16, 1.14],
          mats.accentPrimary,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          pillar,
          'PerchedShroom',
          [0.42, 0.58, -0.32],
          [0.34, 0.2, 0.34],
          mats.accentSecondary,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'DruidRuneBand',
          [0, 0.1, 0],
          [1.06, 0.12, 1.06],
          mats.flameCore,
          false
        );
        this.addObstacle(name, px, pz, 1.55, 1.55, false);
      } else {
        // Sunstone Column
        const pillar = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          name,
          [px, 1.15, pz],
          [1.55, 2.3, 1.55],
          mats.wall,
          true
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'PillarPlinth',
          [0, -0.45, 0],
          [1.14, 0.12, 1.14],
          mats.trim,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'PillarCap',
          [0, 0.5, 0],
          [1.14, 0.13, 1.14],
          mats.trim,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'cube',
          pillar,
          'PillarCobaltBand',
          [0, 0.2, 0],
          [1.06, 0.14, 1.06],
          mats.accentPrimary,
          false
        );
        VisualFactory.createPrimitiveVisual(
          'sphere',
          pillar,
          'PillarIvy',
          [0.44, -0.22, 0.44],
          [0.36, 0.24, 0.36],
          mats.accentTertiary,
          false
        );
        this.addObstacle(name, px, pz, 1.55, 1.55, false);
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

    const woodMat = VisualFactory.createLitMaterial(rgb(0.46, 0.3, 0.16), 0.06, 0.28);
    const woodDarkMat = VisualFactory.createLitMaterial(rgb(0.3, 0.19, 0.1), 0.06, 0.22);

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

      // Register walkable staircase ramp
      const stair = this.getStairGeometry(cx, cz, spec);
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
      const stepMat = isWood ? woodMat : mats.tileB;

      for (let s = 0; s < steps; s++) {
        const frac = (s + 1) / steps;
        const stepTop = topY * frac;
        const offsetAlong = -((steps - 1) * 0.5 - s) * stepSpan;
        const signedOffset =
          stair.rampAxis === '+x' || stair.rampAxis === '+z' ? offsetAlong : -offsetAlong;
        const tx = isAlongX ? stair.stairCx + signedOffset : stair.stairCx;
        const tz = isAlongX ? stair.stairCz : stair.stairCz + signedOffset;

        VisualFactory.createPrimitiveVisual(
          'cube',
          group,
          `StairTread_${s}`,
          [tx, stepTop * 0.5, tz],
          isAlongX
            ? [stepSpan + 0.04, stepTop, stepCross]
            : [stepCross, stepTop, stepSpan + 0.04],
          s === steps - 1 ? mats.trim : stepMat,
          false
        );
      }

      // Solid stair cheek walls (stepped visual parapets + sealed height-gated colliders)
      const railThickness = 0.22;
      const railLen = isAlongX ? stair.stairW : stair.stairD;
      const crossHalf = stepCross * 0.5 + railThickness * 0.5;
      const dirSign = stair.rampAxis === '+x' || stair.rampAxis === '+z' ? 1 : -1;
      const colLen = railLen + 0.12;
      const colW = isAlongX ? colLen : railThickness;
      const colD = isAlongX ? railThickness : colLen;
      const segCount = 3;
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

          VisualFactory.createPrimitiveVisual(
            'cube',
            group,
            `StairCheek_${sign > 0 ? 'R' : 'L'}_${seg}`,
            [vx, segH * 0.5, vz],
            isAlongX ? [segLen + 0.02, segH, railThickness] : [railThickness, segH, segLen + 0.02],
            baseMat,
            false
          );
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

    if (inter.launchPads) {
      for (let i = 0; i < inter.launchPads.length; i++) {
        const lp = inter.launchPads[i];
        this.launchPads.push(
          SunstoneLaunchPad.create(
            this.arenaRoot,
            new THREE.Vector3(lp.nx * w, 0, lp.nz * d),
            `LaunchPad_${i}`,
            lp.style
          )
        );
      }
    }

    if (inter.geysers) {
      for (let i = 0; i < inter.geysers.length; i++) {
        const gv = inter.geysers[i];
        this.geysers.push(
          GeyserVent.create(
            this.arenaRoot,
            new THREE.Vector3(gv.nx * w, 0, gv.nz * d),
            `GeyserVent_${i}`,
            gv.style
          )
        );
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
          },
          bSpec.style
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
            fSpec.style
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
        bp.crateStyle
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
      const mote = VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `AmbientMote_${i}`,
        [bx, by, bz],
        [s, s * 0.75, s],
        i % 3 === 0 ? matB : matA,
        false
      );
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

  private createWall(
    name: string,
    pos: [number, number, number],
    scale: [number, number, number],
    mat: THREE.Material
  ): void {
    if (!this.arenaRoot) return;
    VisualFactory.createPrimitiveVisual('cube', this.arenaRoot, name, pos, scale, mat, true);
    this.addObstacle(name, pos[0], pos[2], scale[0], scale[2], true);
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
    for (const g of this.geysers) {
      g.update(dt, elapsedScaled, gameplayActive, fighters);
    }
    if (this.fountain) {
      this.fountain.update(dt, elapsedScaled, gameplayActive, fighters);
    }
    for (const pad of this.launchPads) {
      pad.update(dt, elapsedScaled, gameplayActive, fighters, projectiles);
    }
    for (const barrel of this.barrels) {
      barrel.update(dt, elapsedScaled, gameplayActive, fighters, this.barrels);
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

    RelicShrine.updateAll(dt, elapsedScaled, gameplayActive, fighters);
  }

  getSpawnPoint(slotIndex: number): THREE.Vector3 {
    if (this.spawnPoints.length === 0) return new THREE.Vector3();
    return this.spawnPoints[slotIndex % this.spawnPoints.length].clone();
  }

  getRandomSafeInteriorPoint(): THREE.Vector3 {
    const cfg = ConfigManager.current.arena;
    for (let attempt = 0; attempt < 12; attempt++) {
      const x = (Math.random() * 2 - 1) * (cfg.arenaWidth * 0.28);
      const z = (Math.random() * 2 - 1) * (cfg.arenaDepth * 0.26);
      if (!this.overlapsAnyObstacle(x, z, 1.0)) {
        const y = this.sampleGroundElevation(x, z, 10);
        return new THREE.Vector3(x, y, z);
      }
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

    for (let pass = 0; pass < 2; pass++) {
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
    }

    const cfg = ConfigManager.current.arena;
    const halfW = cfg.arenaWidth * 0.5 - radius;
    const halfD = cfg.arenaDepth * 0.5 - radius;
    rx = Math.max(-halfW, Math.min(halfW, rx));
    rz = Math.max(-halfD, Math.min(halfD, rz));

    return { x: rx, z: rz };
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
    const cfg = ConfigManager.current.arena;
    const halfW = cfg.arenaWidth * 0.5 - 1.1;
    const halfD = cfg.arenaDepth * 0.5 - 1.1;
    let x = Math.max(-halfW, Math.min(halfW, pos.x));
    let z = Math.max(-halfD, Math.min(halfD, pos.z));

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
      x = Math.max(-halfW, Math.min(halfW, obCx + px * 1.65));
      z = Math.max(-halfD, Math.min(halfD, obCz + pz * 1.65));
    }

    const finalY = this.sampleGroundElevation(x, z, 10);
    return new THREE.Vector3(x, finalY, z);
  }
}

export const ArenaBuilder = new ArenaBuilderImpl();
