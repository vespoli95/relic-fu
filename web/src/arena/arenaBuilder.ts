import * as THREE from 'three';
import { ConfigManager } from '../config/configManager';
import { rgb, RgbaColor, setUnityEuler, VisualFactory } from '../core/visualFactory';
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
  SunstoneLaunchPad,
} from './arenaInteractables';

export interface SweepHitResult {
  hit: boolean;
  t: number;
  point: THREE.Vector3;
  collider: ObstacleCollider | null;
}

interface BannerSwayItem {
  pivot: THREE.Object3D;
  phase: number;
  baseRotZ: number;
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

class ArenaBuilderImpl {
  private scene: THREE.Scene | null = null;
  private ambientLight: THREE.AmbientLight | null = null;
  private hemiLight: THREE.HemisphereLight | null = null;
  private sunLight: THREE.DirectionalLight | null = null;

  private arenaRoot: THREE.Group | null = null;
  private suddenDeathRing: THREE.Mesh | null = null;
  private spawnPoints: THREE.Vector3[] = [];
  private obstacles: ObstacleCollider[] = [];
  private crates: DestructibleCrate[] = [];
  private portals: RunicPortal[] = [];
  private moats: MoatWaterHazard[] = [];

  // Map 1 (Sunstone Courtyard) interactive & animated elements
  private fountain: SunstoneFountain | null = null;
  private launchPads: SunstoneLaunchPad[] = [];
  private barrels: AlchemistBarrel[] = [];
  private foliage: InteractiveFoliage[] = [];
  private wavingBanners: BannerSwayItem[] = [];
  private brazierFlames: BrazierFlameItem[] = [];
  private driftingMotes: SunMoteItem[] = [];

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
    switch (themeIndex) {
      case 2:
        return 'Sunken Moat Keep';
      case 3:
        return 'Arcane Portal Sanctum';
      case 4:
        return 'Bramble Ruin';
      default:
        return 'Sunstone Courtyard';
    }
  }

  private applyThemeAtmosphere(theme: number): void {
    if (!this.scene) return;

    if (theme === 1) {
      this.scene.background = new THREE.Color(0.36, 0.64, 0.9);
      this.scene.fog = new THREE.FogExp2(0x88c0eb, 0.0068);
      if (this.sunLight) {
        this.sunLight.color.setHex(0xfff3d4);
        this.sunLight.intensity = 2.15;
      }
      if (this.hemiLight) {
        this.hemiLight.color.setHex(0xa8d8ff);
        this.hemiLight.groundColor.setHex(0x8c6d46);
        this.hemiLight.intensity = 1.15;
      }
      if (this.ambientLight) {
        this.ambientLight.color.setHex(0x9eb2cc);
        this.ambientLight.intensity = 1.15;
      }
    } else {
      this.scene.background = new THREE.Color(0.08, 0.09, 0.13);
      this.scene.fog = null;
      if (this.sunLight) {
        this.sunLight.color.setHex(0xfff0d6);
        this.sunLight.intensity = 1.85;
      }
      if (this.hemiLight) {
        this.hemiLight.color.setHex(0xdce6ff);
        this.hemiLight.groundColor.setHex(0x2b2d3c);
        this.hemiLight.intensity = 0.85;
      }
      if (this.ambientLight) {
        this.ambientLight.color.setHex(0x6e7590);
        this.ambientLight.intensity = 1.35;
      }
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
    this.crates = [];
    this.portals = [];
    this.moats = [];
    this.fountain = null;
    this.launchPads = [];
    this.barrels = [];
    this.foliage = [];
    this.wavingBanners = [];
    this.brazierFlames = [];
    this.driftingMotes = [];
    this.nextColliderId = 1;

    const cfg = ConfigManager.current.arena;
    const w = cfg.arenaWidth;
    const d = cfg.arenaDepth;

    const theme =
      cfg.arenaPreset === 0
        ? ((Math.max(1, roundNumber) - 1) % 4) + 1
        : Math.max(1, Math.min(4, Math.round(cfg.arenaPreset)));

    this.currentArenaThemeIndex = theme;
    this.currentArenaName = this.getThemeName(theme);
    this.applyThemeAtmosphere(theme);

    if (theme === 1) {
      this.buildSunstoneCourtyardTheme(w, d, cfg.pillarCount, cfg.destructibleCrateCount);
    } else {
      this.buildClassicTheme(theme, w, d, cfg.pillarCount, cfg.destructibleCrateCount);
    }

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

    // 6 Symmetric Spawn Points
    const sx = w * 0.36;
    const sz = d * 0.33;
    this.spawnPoints.push(
      new THREE.Vector3(-sx, 0, -sz),
      new THREE.Vector3(sx, 0, sz),
      new THREE.Vector3(-sx, 0, sz),
      new THREE.Vector3(sx, 0, -sz),
      new THREE.Vector3(0, 0, -sz * 0.95),
      new THREE.Vector3(0, 0, sz * 0.95)
    );
  }

  // =========================================================================
  // MAP 1: SUNSTONE COURTYARD — SUNLIT COLORFUL MEDIEVAL TOURNAMENT ARENA
  // =========================================================================
  private buildSunstoneCourtyardTheme(
    w: number,
    d: number,
    pillarCount: number,
    crateCount: number
  ): void {
    if (!this.arenaRoot) return;

    const groutMat = VisualFactory.createLitMaterial(rgb(0.58, 0.5, 0.38), 0.06, 0.22);
    const tileWarmMat = VisualFactory.createLitMaterial(rgb(0.84, 0.74, 0.56), 0.08, 0.32);
    const tileIvoryMat = VisualFactory.createLitMaterial(rgb(0.75, 0.64, 0.46), 0.08, 0.3);
    const wallStoneMat = VisualFactory.createLitMaterial(rgb(0.8, 0.73, 0.6), 0.1, 0.3);
    const terraceMat = VisualFactory.createLitMaterial(rgb(0.7, 0.62, 0.48), 0.1, 0.28);
    const goldMat = VisualFactory.createLitMaterial(rgb(0.95, 0.76, 0.24), 0.65, 0.78);
    const cobaltMat = VisualFactory.createLitMaterial(rgb(0.16, 0.38, 0.78), 0.2, 0.65);
    const crimsonMat = VisualFactory.createLitMaterial(rgb(0.82, 0.2, 0.22), 0.18, 0.55);
    const emeraldMat = VisualFactory.createLitMaterial(rgb(0.16, 0.58, 0.28), 0.12, 0.45);
    const terracottaMat = VisualFactory.createLitMaterial(rgb(0.78, 0.36, 0.22), 0.12, 0.35);

    // 1. Lush Emerald Meadow Apron & Stepped Castle Terrace outside walls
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
      terraceMat,
      false
    );

    // 2. Stylized Perimeter Trees & Outer Flower Gardens
    this.buildOuterGardenAndTrees(w, d, crimsonMat, cobaltMat, goldMat, terracottaMat);

    // 3. Sunlit Golden-Limestone Courtyard Floor & Checkerboard Flagstones
    const floor = VisualFactory.createPrimitiveVisual(
      'cube',
      this.arenaRoot,
      'CourtyardFloor',
      [0, -0.5, 0],
      [w + 1, 1, d + 1],
      groutMat,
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
        const mat = (ix + iz) % 2 === 0 ? tileWarmMat : tileIvoryMat;
        const tile = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          'StoneTile',
          [px, 0.005, pz],
          [tileW * 0.94, 0.02, tileZ * 0.94],
          mat,
          false
        );
        tile.receiveShadow = true;
      }
    }

    // 4. Royal Cobalt-Blue & Crimson-Gold Perimeter Mosaic Runner Border
    const insetX = w * 0.5 - 1.15;
    const insetZ = d * 0.5 - 1.15;
    const stripThick = 0.28;
    const borders: Array<[[number, number, number], [number, number, number], THREE.Material]> = [
      [[0, 0.017, insetZ], [w - 2.0, 0.015, stripThick], cobaltMat],
      [[0, 0.017, -insetZ], [w - 2.0, 0.015, stripThick], cobaltMat],
      [[insetX, 0.017, 0], [stripThick, 0.015, d - 2.0], cobaltMat],
      [[-insetX, 0.017, 0], [stripThick, 0.015, d - 2.0], cobaltMat],
      [[0, 0.019, insetZ - 0.34], [w - 2.6, 0.015, 0.14], goldMat],
      [[0, 0.019, -insetZ + 0.34], [w - 2.6, 0.015, 0.14], goldMat],
      [[insetX - 0.34, 0.019, 0], [0.14, 0.015, d - 2.6], goldMat],
      [[-insetX + 0.34, 0.019, 0], [0.14, 0.015, d - 2.6], goldMat],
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

    // 5. Ornate Central Sunburst Compass Mosaic (radiating sun-rays beneath Fountain)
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
        r % 2 === 0 ? goldMat : crimsonMat,
        false
      );
      setUnityEuler(ray, 0, angleDeg, 0);
    }

    // 6. Crenellated Perimeter Battlements + Cornice Trim + Waving Banners
    this.buildSunstoneBattlements(
      w,
      d,
      wallStoneMat,
      terracottaMat,
      goldMat,
      crimsonMat,
      cobaltMat,
      emeraldMat
    );

    // 7. 4 Corner Watchtowers with Colored Pavilion Roofs & Animated Fire Braziers
    this.buildCornerWatchtowers(w, d, wallStoneMat, goldMat, crimsonMat, cobaltMat);

    // 8. Scenic North Gatehouse Arch
    this.buildNorthGatehouse(d, wallStoneMat, terracottaMat, goldMat, crimsonMat, cobaltMat);

    // 9. Ornate Sculpted Courtyard Pillars
    this.buildSunstonePillars(w, d, pillarCount, wallStoneMat, cobaltMat, goldMat, emeraldMat);

    // 10. Interactive Environmental Mechanics (Map 1)
    this.fountain = SunstoneFountain.create(this.arenaRoot, new THREE.Vector3(0, 0, 0));

    const padSpots: Array<[number, number]> = [
      [-w * 0.17, -d * 0.34],
      [w * 0.17, -d * 0.34],
      [-w * 0.17, d * 0.34],
      [w * 0.17, d * 0.34],
    ];
    for (let i = 0; i < padSpots.length; i++) {
      this.launchPads.push(
        SunstoneLaunchPad.create(
          this.arenaRoot,
          new THREE.Vector3(padSpots[i][0], 0, padSpots[i][1]),
          `WindPad_${i}`
        )
      );
    }

    const barrelSpots: Array<[number, number]> = [
      [-w * 0.18, -d * 0.16],
      [w * 0.18, -d * 0.16],
      [-w * 0.18, d * 0.16],
      [w * 0.18, d * 0.16],
    ];
    for (let i = 0; i < barrelSpots.length; i++) {
      const [bx, bz] = barrelSpots[i];
      const name = `AlchemistBarrel_${i}`;
      const barrel = AlchemistBarrel.create(this.arenaRoot, new THREE.Vector3(bx, 0, bz), name, {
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
      });
      this.barrels.push(barrel);
      this.addObstacle(name, bx, bz, 1.25, 1.25, false, undefined, barrel);
    }

    // 12 Reactive Courtyard Flower Beds along non-blocking corners & wall edges
    const foliageSpecs: Array<[number, number, RgbaColor]> = [
      [-w * 0.44, -d * 0.41, rgb(0.95, 0.24, 0.32)],
      [w * 0.44, -d * 0.41, rgb(1.0, 0.78, 0.16)],
      [-w * 0.44, d * 0.41, rgb(0.72, 0.42, 0.96)],
      [w * 0.44, d * 0.41, rgb(0.32, 0.76, 1.0)],
      [-w * 0.31, -d * 0.44, rgb(1.0, 0.65, 0.18)],
      [w * 0.31, -d * 0.44, rgb(0.96, 0.32, 0.56)],
      [-w * 0.31, d * 0.44, rgb(0.96, 0.32, 0.56)],
      [w * 0.31, d * 0.44, rgb(1.0, 0.78, 0.16)],
      [-w * 0.45, -d * 0.14, rgb(0.95, 0.24, 0.32)],
      [-w * 0.45, d * 0.14, rgb(0.72, 0.42, 0.96)],
      [w * 0.45, -d * 0.14, rgb(0.32, 0.76, 1.0)],
      [w * 0.45, d * 0.14, rgb(1.0, 0.78, 0.16)],
    ];
    for (let i = 0; i < foliageSpecs.length; i++) {
      const [fx, fz, col] = foliageSpecs[i];
      this.foliage.push(
        InteractiveFoliage.create(
          this.arenaRoot,
          new THREE.Vector3(fx, 0, fz),
          col,
          `CourtyardFoliage_${i}`
        )
      );
    }

    // 11. Destructible Crates
    this.buildDestructibleCrates(w, d, crateCount, 1);

    // 12. 22 Drifting Golden Sun-Motes / Blossom Petals
    const moteSunMat = VisualFactory.createLitMaterial(
      rgb(1.0, 0.9, 0.4),
      0.1,
      0.8,
      rgb(1.4, 1.15, 0.4)
    );
    const motePetalMat = VisualFactory.createLitMaterial(
      rgb(1.0, 0.68, 0.8),
      0.05,
      0.6,
      rgb(0.9, 0.5, 0.65)
    );
    for (let i = 0; i < 22; i++) {
      const rx = ((i * 73) % 100) / 100 - 0.5;
      const rz = ((i * 41 + 17) % 100) / 100 - 0.5;
      const bx = rx * (w * 0.88);
      const bz = rz * (d * 0.88);
      const by = 1.1 + (i % 5) * 0.45;
      const mote = VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `SunMote_${i}`,
        [bx, by, bz],
        [0.11, 0.08, 0.11],
        i % 3 === 0 ? motePetalMat : moteSunMat,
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

  private buildOuterGardenAndTrees(
    w: number,
    d: number,
    crimsonMat: THREE.Material,
    cobaltMat: THREE.Material,
    goldMat: THREE.Material,
    terracottaMat: THREE.Material
  ): void {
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
        // Tall Mediterranean Cypress Cone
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
        // Blooming Courtyard Tree (pink / golden / emerald)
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

    // Colorful outer terrace flower planter beds
    const flowerMats = [crimsonMat, goldMat, cobaltMat, terracottaMat];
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

  private buildSunstoneBattlements(
    w: number,
    d: number,
    wallMat: THREE.Material,
    terracottaMat: THREE.Material,
    goldMat: THREE.Material,
    crimsonMat: THREE.Material,
    cobaltMat: THREE.Material,
    emeraldMat: THREE.Material
  ): void {
    if (!this.arenaRoot) return;
    const wallH = 1.9;
    const wallThick = 1.15;

    this.createWall(
      'Wall_North',
      [0, wallH * 0.5, d * 0.5 + wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      wallMat
    );
    this.createWall(
      'Wall_South',
      [0, wallH * 0.5, -d * 0.5 - wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      wallMat
    );
    this.createWall(
      'Wall_East',
      [w * 0.5 + wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      wallMat
    );
    this.createWall(
      'Wall_West',
      [-w * 0.5 - wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      wallMat
    );

    // Warm terracotta cornice bands atop walls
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
        terracottaMat,
        false
      );
    }

    // Crenellated merlons along North/South & East/West walls
    const merlonSpacing = 2.6;
    const countX = Math.floor((w - 2) / merlonSpacing);
    for (let i = 0; i <= countX; i++) {
      const mx = -w * 0.5 + 1.4 + i * ((w - 2.8) / Math.max(1, countX));
      if (Math.abs(mx) > 2.6) {
        VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          `MerlonN_${i}`,
          [mx, wallH + 0.42, d * 0.5 + wallThick * 0.5],
          [1.05, 0.54, 0.72],
          wallMat,
          true
        );
      }
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `MerlonS_${i}`,
        [mx, wallH + 0.42, -d * 0.5 - wallThick * 0.5],
        [1.05, 0.54, 0.72],
        wallMat,
        true
      );
    }

    const countZ = Math.floor((d - 2) / merlonSpacing);
    for (let i = 0; i <= countZ; i++) {
      const mz = -d * 0.5 + 1.4 + i * ((d - 2.8) / Math.max(1, countZ));
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `MerlonE_${i}`,
        [w * 0.5 + wallThick * 0.5, wallH + 0.42, mz],
        [0.72, 0.54, 1.05],
        wallMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        `MerlonW_${i}`,
        [-w * 0.5 - wallThick * 0.5, wallH + 0.42, mz],
        [0.72, 0.54, 1.05],
        wallMat,
        true
      );
    }

    // 8 Waving Colorful Heraldic Banners mounted on interior walls
    const bannerMats = [crimsonMat, cobaltMat, emeraldMat, goldMat];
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
      holder.name = `HeraldicBanner_${i}`;
      holder.position.set(bx, 1.68, bz);
      setUnityEuler(holder, 0, yawDeg, 0);
      this.arenaRoot.add(holder);

      VisualFactory.createPrimitiveVisual(
        'cube',
        holder,
        'BannerBar',
        [0, 0, 0],
        [0.95, 0.08, 0.08],
        goldMat,
        false
      );

      const pivot = new THREE.Group();
      pivot.position.set(0, 0, 0.06);
      holder.add(pivot);

      VisualFactory.createPrimitiveVisual(
        'cube',
        pivot,
        'BannerCloth',
        [0, -0.58, 0],
        [0.72, 1.08, 0.04],
        bannerMats[matIdx],
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        pivot,
        'BannerStripe',
        [0, -0.58, 0.015],
        [0.18, 0.88, 0.03],
        goldMat,
        false
      );

      this.wavingBanners.push({ pivot, phase: i * 0.85, baseRotZ: 0 });
    }
  }

  private buildCornerWatchtowers(
    w: number,
    d: number,
    wallMat: THREE.Material,
    goldMat: THREE.Material,
    crimsonMat: THREE.Material,
    cobaltMat: THREE.Material
  ): void {
    if (!this.arenaRoot) return;
    const slitMat = VisualFactory.createLitMaterial(rgb(0.14, 0.14, 0.18), 0.1, 0.2);
    const flameOuterMat = VisualFactory.createLitMaterial(
      rgb(1.0, 0.55, 0.12),
      0.1,
      0.8,
      rgb(2.0, 0.96, 0.2)
    );
    const flameCoreMat = VisualFactory.createLitMaterial(
      rgb(1.0, 0.92, 0.35),
      0.1,
      0.9,
      rgb(2.2, 1.8, 0.6)
    );

    const towerOffsets: Array<[number, number, boolean]> = [
      [-w * 0.5 - 0.85, -d * 0.5 - 0.85, true],
      [w * 0.5 + 0.85, -d * 0.5 - 0.85, false],
      [-w * 0.5 - 0.85, d * 0.5 + 0.85, false],
      [w * 0.5 + 0.85, d * 0.5 + 0.85, true],
    ];

    for (let i = 0; i < towerOffsets.length; i++) {
      const [tx, tz, isCrimson] = towerOffsets[i];
      const tower = new THREE.Group();
      tower.name = `CornerWatchtower_${i}`;
      tower.position.set(tx, 0, tz);
      this.arenaRoot.add(tower);

      // Cylindrical stone turret body + golden band + pointed conical pavilion roof
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        tower,
        'TowerBody',
        [0, 2.2, 0],
        [2.7, 2.2, 2.7],
        wallMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        tower,
        'TowerCollar',
        [0, 4.35, 0],
        [2.95, 0.22, 2.95],
        goldMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        tower,
        'ArrowSlit',
        [0, 2.8, 0],
        [0.35, 0.9, 2.78],
        slitMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cone',
        tower,
        'PavilionRoof',
        [0, 5.85, 0],
        [3.35, 2.7, 3.35],
        isCrimson ? crimsonMat : cobaltMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        tower,
        'RoofFinial',
        [0, 7.35, 0],
        [0.42, 0.42, 0.42],
        goldMat,
        false
      );
    }

    // Corner Courtyard Braziers with animated flickering flame cores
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
        goldMat,
        true
      );
      const flame = VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `BrazierFlame_${i}`,
        [px, 2.75, pz],
        [0.72, 0.85, 0.72],
        flameOuterMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        flame,
        'FlameInnerCore',
        [0, 0.1, 0],
        [0.58, 0.7, 0.58],
        flameCoreMat,
        false
      );
      this.brazierFlames.push({ mesh: flame, baseY: 2.75, phase: i * 1.4 });
    }
  }

  private buildNorthGatehouse(
    d: number,
    wallMat: THREE.Material,
    terracottaMat: THREE.Material,
    goldMat: THREE.Material,
    crimsonMat: THREE.Material,
    cobaltMat: THREE.Material
  ): void {
    if (!this.arenaRoot) return;
    const gate = new THREE.Group();
    gate.name = 'NorthGatehouse';
    gate.position.set(0, 0, d * 0.5 + 1.35);
    this.arenaRoot.add(gate);

    const archVoidMat = VisualFactory.createLitMaterial(rgb(0.16, 0.14, 0.16), 0.1, 0.2);

    // Twin flanking stone gate towers
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GatePillarL',
      [-2.1, 2.3, 0],
      [1.35, 4.6, 1.6],
      wallMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GatePillarR',
      [2.1, 2.3, 0],
      [1.35, 4.6, 1.6],
      wallMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cone',
      gate,
      'GateCapL',
      [-2.1, 5.3, 0],
      [1.8, 1.5, 1.8],
      cobaltMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cone',
      gate,
      'GateCapR',
      [2.1, 5.3, 0],
      [1.8, 1.5, 1.8],
      cobaltMat,
      true
    );

    // Top lintel & dark recessed gate arch
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GateLintel',
      [0, 3.8, 0],
      [4.2, 1.25, 1.45],
      wallMat,
      true
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'GateTrim',
      [0, 4.5, 0],
      [4.4, 0.22, 1.6],
      terracottaMat,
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

    // Royal heraldic shield crest above gate
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'RoyalCrestOuter',
      [0, 3.85, -0.78],
      [1.05, 1.15, 0.15],
      goldMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cube',
      gate,
      'RoyalCrestInner',
      [0, 3.85, -0.84],
      [0.78, 0.88, 0.14],
      crimsonMat,
      false
    );
  }

  private buildSunstonePillars(
    w: number,
    d: number,
    count: number,
    wallMat: THREE.Material,
    cobaltMat: THREE.Material,
    goldMat: THREE.Material,
    emeraldMat: THREE.Material
  ): void {
    if (!this.arenaRoot || count <= 0) return;

    const candidates: Array<[number, number]> = [
      [-w * 0.22, 0],
      [w * 0.22, 0],
      [0, d * 0.22],
      [0, -d * 0.22],
      [-w * 0.3, d * 0.2],
      [w * 0.3, -d * 0.2],
      [-w * 0.3, -d * 0.2],
      [w * 0.3, d * 0.2],
      [-w * 0.13, d * 0.3],
      [w * 0.13, -d * 0.3],
      [-w * 0.13, -d * 0.3],
      [w * 0.13, d * 0.3],
    ];

    const toPlace = Math.min(count, candidates.length);
    for (let i = 0; i < toPlace; i++) {
      const [px, pz] = candidates[i];
      const name = `RunePillar_${i}`;
      const pillar = VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        name,
        [px, 1.15, pz],
        [1.55, 2.3, 1.55],
        wallMat,
        true
      );
      // Stepped sandstone base plinth & ornate capital
      VisualFactory.createPrimitiveVisual(
        'cube',
        pillar,
        'PillarPlinth',
        [0, -0.45, 0],
        [1.14, 0.12, 1.14],
        goldMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        pillar,
        'PillarCap',
        [0, 0.5, 0],
        [1.14, 0.13, 1.14],
        goldMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        pillar,
        'PillarCobaltBand',
        [0, 0.2, 0],
        [1.06, 0.14, 1.06],
        cobaltMat,
        false
      );
      // Ivy vine cluster accent
      VisualFactory.createPrimitiveVisual(
        'sphere',
        pillar,
        'PillarIvy',
        [0.44, -0.22, 0.44],
        [0.36, 0.24, 0.36],
        emeraldMat,
        false
      );

      this.addObstacle(name, px, pz, 1.55, 1.55, false);
    }
  }

  // =========================================================================
  // CLASSIC THEMES 2–4 (UNCHANGED)
  // =========================================================================
  private buildClassicTheme(
    theme: number,
    w: number,
    d: number,
    pillarCount: number,
    crateCount: number
  ): void {
    if (!this.arenaRoot) return;

    let floorDarkCol: RgbaColor;
    let floorLightCol: RgbaColor;
    let wallCol: RgbaColor;
    let runeCol: RgbaColor;

    switch (theme) {
      case 2:
        floorDarkCol = rgb(0.18, 0.22, 0.26);
        floorLightCol = rgb(0.25, 0.3, 0.35);
        wallCol = rgb(0.3, 0.34, 0.38);
        runeCol = rgb(0.22, 0.8, 0.95);
        break;
      case 3:
        floorDarkCol = rgb(0.16, 0.14, 0.24);
        floorLightCol = rgb(0.23, 0.2, 0.33);
        wallCol = rgb(0.28, 0.24, 0.38);
        runeCol = rgb(0.75, 0.38, 1.0);
        break;
      default:
        floorDarkCol = rgb(0.16, 0.23, 0.18);
        floorLightCol = rgb(0.22, 0.31, 0.23);
        wallCol = rgb(0.3, 0.33, 0.28);
        runeCol = rgb(0.38, 0.95, 0.42);
        break;
    }

    const stoneDark = VisualFactory.createLitMaterial(floorDarkCol, 0.1, 0.25);
    const stoneLight = VisualFactory.createLitMaterial(floorLightCol, 0.1, 0.3);
    const wallMat = VisualFactory.createLitMaterial(wallCol, 0.15, 0.3);
    const trimMat = VisualFactory.createLitMaterial(rgb(0.56, 0.46, 0.28), 0.5, 0.6);
    const runeMat = VisualFactory.createLitMaterial(
      runeCol,
      0.2,
      0.8,
      rgb(runeCol.r * 1.05, runeCol.g * 1.05, runeCol.b * 1.05)
    );
    const flameMat = VisualFactory.createLitMaterial(
      rgb(1, 0.55, 0.12),
      0.1,
      0.8,
      rgb(2.0, 0.96, 0.2)
    );

    const floor = VisualFactory.createPrimitiveVisual(
      'cube',
      this.arenaRoot,
      'CourtyardFloor',
      [0, -0.5, 0],
      [w + 1, 1, d + 1],
      stoneDark,
      false
    );
    floor.receiveShadow = true;

    const tilesX = Math.max(4, Math.round(w / 2.2));
    const tilesZ = Math.max(4, Math.round(d / 2.2));
    const tileW = w / tilesX;
    const tileZ = d / tilesZ;
    for (let ix = 0; ix < tilesX; ix++) {
      for (let iz = 0; iz < tilesZ; iz++) {
        if ((ix + iz) % 2 !== 0) continue;
        const px = -w * 0.5 + (ix + 0.5) * tileW;
        const pz = -d * 0.5 + (iz + 0.5) * tileZ;
        const tile = VisualFactory.createPrimitiveVisual(
          'cube',
          this.arenaRoot,
          'StoneTile',
          [px, 0.005, pz],
          [tileW * 0.94, 0.02, tileZ * 0.94],
          stoneLight,
          false
        );
        tile.receiveShadow = true;
      }
    }

    VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.arenaRoot,
      'CenterRuneOuter',
      [0, 0.015, 0],
      [4.2, 0.02, 4.2],
      runeMat,
      false
    );
    VisualFactory.createPrimitiveVisual(
      'cylinder',
      this.arenaRoot,
      'CenterRuneInner',
      [0, 0.022, 0],
      [3.6, 0.02, 3.6],
      stoneDark,
      false
    );

    const wallH = 1.85;
    const wallThick = 1.1;
    this.createWall(
      'Wall_North',
      [0, wallH * 0.5, d * 0.5 + wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      wallMat
    );
    this.createWall(
      'Wall_South',
      [0, wallH * 0.5, -d * 0.5 - wallThick * 0.5],
      [w + wallThick * 2, wallH, wallThick],
      wallMat
    );
    this.createWall(
      'Wall_East',
      [w * 0.5 + wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      wallMat
    );
    this.createWall(
      'Wall_West',
      [-w * 0.5 - wallThick * 0.5, wallH * 0.5, 0],
      [wallThick, wallH, d],
      wallMat
    );

    const corners: Array<[number, number]> = [
      [-w * 0.5, -d * 0.5],
      [w * 0.5, -d * 0.5],
      [-w * 0.5, d * 0.5],
      [w * 0.5, d * 0.5],
    ];
    for (let i = 0; i < corners.length; i++) {
      const [px, pz] = corners[i];
      VisualFactory.createPrimitiveVisual(
        'cylinder',
        this.arenaRoot,
        `BrazierBase_${i}`,
        [px, 1.3, pz],
        [1.1, 1.3, 1.1],
        trimMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'sphere',
        this.arenaRoot,
        `BrazierFlame_${i}`,
        [px, 2.75, pz],
        [0.72, 0.72, 0.72],
        flameMat,
        false
      );
    }

    const effectivePillars =
      theme === 4 ? Math.min(12, pillarCount + 2) : theme === 2 ? Math.max(2, pillarCount - 2) : pillarCount;
    this.buildPillars(w, d, effectivePillars, wallMat, runeMat, trimMat);

    if (theme === 2) {
      this.moats.push(
        MoatWaterHazard.create(
          this.arenaRoot,
          new THREE.Vector3(-w * 0.16, 0, d * 0.27),
          2.3,
          d * 0.34,
          'Moat_NW'
        ),
        MoatWaterHazard.create(
          this.arenaRoot,
          new THREE.Vector3(w * 0.16, 0, -d * 0.27),
          2.3,
          d * 0.34,
          'Moat_SE'
        )
      );
    } else if (theme === 3) {
      const cyan = RunicPortal.createPair(
        this.arenaRoot,
        new THREE.Vector3(-w * 0.34, 0, 0),
        new THREE.Vector3(w * 0.34, 0, 0),
        rgb(0.25, 0.82, 1),
        'CyanPortals'
      );
      const violet = RunicPortal.createPair(
        this.arenaRoot,
        new THREE.Vector3(0, 0, -d * 0.34),
        new THREE.Vector3(0, 0, d * 0.34),
        rgb(0.85, 0.35, 1),
        'VioletPortals'
      );
      this.portals.push(...cyan, ...violet);
    }

    this.buildDestructibleCrates(w, d, crateCount, theme);
  }

  private addObstacle(
    name: string,
    cx: number,
    cz: number,
    width: number,
    depth: number,
    isWall: boolean,
    crateRef?: DestructibleCrate,
    barrelRef?: AlchemistBarrel
  ): void {
    this.obstacles.push({
      id: this.nextColliderId++,
      name,
      minX: cx - width * 0.5,
      maxX: cx + width * 0.5,
      minZ: cz - depth * 0.5,
      maxZ: cz + depth * 0.5,
      isWall,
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

  private buildPillars(
    w: number,
    d: number,
    count: number,
    wallMat: THREE.Material,
    runeMat: THREE.Material,
    trimMat: THREE.Material
  ): void {
    if (!this.arenaRoot || count <= 0) return;

    const candidates: Array<[number, number]> = [
      [-w * 0.22, 0],
      [w * 0.22, 0],
      [0, d * 0.22],
      [0, -d * 0.22],
      [-w * 0.3, d * 0.2],
      [w * 0.3, -d * 0.2],
      [-w * 0.3, -d * 0.2],
      [w * 0.3, d * 0.2],
      [-w * 0.13, d * 0.3],
      [w * 0.13, -d * 0.3],
      [-w * 0.13, -d * 0.3],
      [w * 0.13, d * 0.3],
    ];

    const toPlace = Math.min(count, candidates.length);
    for (let i = 0; i < toPlace; i++) {
      const [px, pz] = candidates[i];
      const name = `RunePillar_${i}`;
      const pillar = VisualFactory.createPrimitiveVisual(
        'cube',
        this.arenaRoot,
        name,
        [px, 1.15, pz],
        [1.55, 2.3, 1.55],
        wallMat,
        true
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        pillar,
        'PillarCap',
        [0, 0.52, 0],
        [1.12, 0.12, 1.12],
        trimMat,
        false
      );
      VisualFactory.createPrimitiveVisual(
        'cube',
        pillar,
        'PillarRuneBand',
        [0, 0.18, 0],
        [1.04, 0.1, 1.04],
        runeMat,
        false
      );
      this.addObstacle(name, px, pz, 1.55, 1.55, false);
    }
  }

  private buildDestructibleCrates(w: number, d: number, count: number, theme: number): void {
    if (!this.arenaRoot || count <= 0) return;

    const crateSpots: Array<[number, number]> = [
      [-w * 0.1, d * 0.1],
      [w * 0.1, -d * 0.1],
      [-w * 0.1, -d * 0.1],
      [w * 0.1, d * 0.1],
      [-w * 0.36, d * 0.12],
      [w * 0.36, -d * 0.12],
      [-w * 0.36, -d * 0.12],
      [w * 0.36, d * 0.12],
      [-w * 0.24, d * 0.34],
      [w * 0.24, -d * 0.34],
      [-w * 0.24, -d * 0.34],
      [w * 0.24, d * 0.34],
    ];

    const toPlace = Math.min(count, crateSpots.length);
    for (let i = 0; i < toPlace; i++) {
      const [px, pz] = crateSpots[i];
      if (theme === 3 && (Math.abs(px) < 2 || Math.abs(pz) < 2)) continue;
      const name = `Crate_${i}`;
      const crate = DestructibleCrate.create(
        this.arenaRoot,
        new THREE.Vector3(px, 0, pz),
        name,
        (c) => this.removeCrateCollider(c)
      );
      this.crates.push(crate);
      this.addObstacle(name, px, pz, 1.25, 1.25, false, crate);
    }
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
      m.update(gameplayActive, fighters);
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

    // Animate Sunstone Courtyard banners, braziers, and sun-motes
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
        return new THREE.Vector3(x, 0, z);
      }
    }
    return new THREE.Vector3(0, 0, 0);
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

  private findFirstOverlap(x: number, z: number, radius: number): ObstacleCollider | null {
    const r2 = radius * radius;
    for (const ob of this.obstacles) {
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

  resolveCircleObstacles(x: number, z: number, radius: number): { x: number; z: number } {
    let rx = x;
    let rz = z;
    const r2 = radius * radius;

    for (let pass = 0; pass < 2; pass++) {
      for (const ob of this.obstacles) {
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
    ignoreInteriorPillars: boolean
  ): SweepHitResult {
    let bestT = Infinity;
    let bestCol: ObstacleCollider | null = null;
    const dx = x1 - x0;
    const dz = z1 - z0;

    for (const ob of this.obstacles) {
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
        point: new THREE.Vector3(x0 + dx * bestT, 0.85, z0 + dz * bestT),
        collider: bestCol,
      };
    }

    return {
      hit: false,
      t: 1,
      point: new THREE.Vector3(x1, 0.85, z1),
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

    const hit = this.findFirstOverlap(x, z, 0.65);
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

    return new THREE.Vector3(x, 0, z);
  }
}

export const ArenaBuilder = new ArenaBuilderImpl();
