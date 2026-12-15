import * as THREE from 'three';
import { ConfigManager } from '../config/configManager';
import { rgb, RgbaColor, VisualFactory } from '../core/visualFactory';
import {
  ArenaFighterRef,
  ArenaProjectileRef,
  DestructibleCrate,
  MoatWaterHazard,
  ObstacleCollider,
  RelicShrine,
  RunicPortal,
} from './arenaInteractables';

export interface SweepHitResult {
  hit: boolean;
  t: number;
  point: THREE.Vector3;
  collider: ObstacleCollider | null;
}

class ArenaBuilderImpl {
  private scene: THREE.Scene | null = null;
  private arenaRoot: THREE.Group | null = null;
  private suddenDeathRing: THREE.Mesh | null = null;
  private spawnPoints: THREE.Vector3[] = [];
  private obstacles: ObstacleCollider[] = [];
  private crates: DestructibleCrate[] = [];
  private portals: RunicPortal[] = [];
  private moats: MoatWaterHazard[] = [];
  private nextColliderId = 1;

  currentArenaName = 'Sunstone Courtyard';
  currentArenaThemeIndex = 1;

  attachScene(scene: THREE.Scene): void {
    this.scene = scene;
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
      case 4:
        floorDarkCol = rgb(0.16, 0.23, 0.18);
        floorLightCol = rgb(0.22, 0.31, 0.23);
        wallCol = rgb(0.3, 0.33, 0.28);
        runeCol = rgb(0.38, 0.95, 0.42);
        break;
      default:
        floorDarkCol = rgb(0.22, 0.21, 0.24);
        floorLightCol = rgb(0.3, 0.28, 0.32);
        wallCol = rgb(0.35, 0.33, 0.36);
        runeCol = rgb(1.0, 0.78, 0.25);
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

    // Courtyard Floor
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

    // Checkerboard flagstones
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

    // Center Arcane Rune Circle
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

    // Castle Perimeter Walls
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

    // Corner Medieval Braziers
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

    // Pillars
    const effectivePillars =
      theme === 4
        ? Math.min(12, cfg.pillarCount + 2)
        : theme === 2
          ? Math.max(2, cfg.pillarCount - 2)
          : cfg.pillarCount;
    this.buildPillars(w, d, effectivePillars, wallMat, runeMat, trimMat);

    // Theme Hazards / Portals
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

    // Crates
    this.buildDestructibleCrates(w, d, cfg.destructibleCrateCount, theme);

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

  private addObstacle(
    name: string,
    cx: number,
    cz: number,
    width: number,
    depth: number,
    isWall: boolean,
    crateRef?: DestructibleCrate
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
            // Center is inside AABB — push out via nearest edge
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
      if (ignoreInteriorPillars && !ob.isWall && !ob.crateRef) continue;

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

  smashCratesInCircle(cx: number, cz: number, radius: number): void {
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
