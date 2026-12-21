import { expansionArenas } from './expansionArenas';
import { rgb, RgbaColor } from '../core/visualFactory';
import {
  BarrelStyle,
  CrateStyle,
  FoliageStyle,
  FountainStyle,
  MoatStyle,
} from './arenaInteractables';

export type ArenaShapeKind =
  | 'chamfered_citadel'
  | 'harbor_cove'
  | 'cruciform_sanctum'
  | 'stepped_abbey'
  | ReadonlyArray<readonly [number, number]>;

export type SurroundStyle = 'meadow' | 'sea_cliffs' | 'astral_void' | 'overgrown_forest';
export type WallStyle =
  | 'crenellated_castle'
  | 'fortress_bastion'
  | 'astral_colonnade'
  | 'crumbled_ruin';
export type PillarStyle =
  | 'sunstone_column'
  | 'sea_bastion_pier'
  | 'crystal_obelisk'
  | 'mossy_monolith';
export type BannerStyle = 'heraldic' | 'nautical_pennant' | 'arcane_tapestry' | 'hanging_vines';
export type ElevatedStructureStyle =
  | 'royal_pavilion'
  | 'harbor_watchhouse'
  | 'astral_observatory'
  | 'ruined_chapel';
export type StairSide = 'posX' | 'negX' | 'posZ' | 'negZ';
export type RampAxis = '+x' | '-x' | '+z' | '-z';

export interface ElevatedStructureSpec {
  name: string;
  style: ElevatedStructureStyle;
  nx: number;
  nz: number;
  width: number;
  depth: number;
  topY: number;
  stairsSide: StairSide;
  stairsWidth: number;
  stairsLength: number;
  stepCount: number;
}

export interface ArenaAtmosphereSpec {
  skyColor: RgbaColor;
  fogColor: RgbaColor | null;
  fogDensity: number;
  sunColor: number;
  sunIntensity: number;
  hemiSkyColor: number;
  hemiGroundColor: number;
  hemiIntensity: number;
  ambientColor: number;
  ambientIntensity: number;
}

export interface ArenaPaletteSpec {
  tileA: RgbaColor;
  wall: RgbaColor;
  terrace: RgbaColor;
  trim: RgbaColor;
  accentPrimary: RgbaColor;
  accentSecondary: RgbaColor;
  accentTertiary: RgbaColor;
  cornice: RgbaColor;
  flameOuter: RgbaColor;
  flameCore: RgbaColor;
  moteA: RgbaColor;
  moteB: RgbaColor;
}

export type RuneKind = 'sun' | 'tide' | 'arcane' | 'thorn' | 'lava' | 'frost' | 'sand' | 'bloom' | 'time' | 'storm';

export interface ArenaThemeBlueprint {
  rune: RuneKind;
  pads: ReadonlyArray<readonly [number, number]>;
  id: number;
  name: string;
  subtitle: string;
  shape: ArenaShapeKind;
  atmosphere: ArenaAtmosphereSpec;
  palette: ArenaPaletteSpec;
  surroundStyle: SurroundStyle;
  wallStyle: WallStyle;
  pillarStyle: PillarStyle;
  bannerStyle: BannerStyle;
  pillarDelta: number;
  /** [nx, nz, sizeScale?] — sizeScale enlarges a tower; 1 is the base size and the minimum. */
  pillarLayout: ReadonlyArray<readonly [number, number] | readonly [number, number, number]>;
  crateLayout: ReadonlyArray<readonly [number, number]>;
  spawnLayout: ReadonlyArray<readonly [number, number]>;
  elevatedStructures: ReadonlyArray<ElevatedStructureSpec>;
  crateStyle: CrateStyle;
  moteCount: number;
  moteScale: number;
  interactables: {
    centerWell?: FountainStyle;
    moats?: ReadonlyArray<{
      nx: number;
      nz: number;
      width: number;
      depthFrac: number;
      name: string;
      style: MoatStyle;
    }>;
    portals?: ReadonlyArray<{
      ax: number;
      az: number;
      bx: number;
      bz: number;
      color: RgbaColor;
      name: string;
    }>;
    barrels?: ReadonlyArray<{
      nx: number;
      nz: number;
      style: BarrelStyle;
    }>;
    foliage?: ReadonlyArray<{
      nx: number;
      nz: number;
      petalColor: RgbaColor;
      style: FoliageStyle;
    }>;
  };
}

const sunstonePool: MoatStyle = {
  waterColor: rgb(0.03, 0.55, 0.63),
  waterEmissive: rgb(0.02, 0.3, 0.32),
  rimColor: rgb(0.85, 0.57, 0.21),
  foamColor: rgb(0.7, 1, 0.95),
};

const SUNSTONE_BLUEPRINT: ArenaThemeBlueprint = {
  rune: 'sun', pads: [[-.32, -.205], [.32, .205]],
  id: 1,
  name: 'Sunstone Courtyard',
  subtitle: 'Octagonal Royal Tournament Keep',
  shape: 'chamfered_citadel',
  atmosphere: {
    skyColor: rgb(0.36, 0.64, 0.9),
    fogColor: rgb(0.53, 0.75, 0.92),
    fogDensity: 0.0068,
    sunColor: 0xfff3d4,
    sunIntensity: 2.15,
    hemiSkyColor: 0xa8d8ff,
    hemiGroundColor: 0x8c6d46,
    hemiIntensity: 1.15,
    ambientColor: 0x9eb2cc,
    ambientIntensity: 1.15,
  },
  palette: {
    tileA: rgb(0.84, 0.74, 0.56),
    wall: rgb(0.8, 0.73, 0.6),
    terrace: rgb(0.7, 0.62, 0.48),
    trim: rgb(0.95, 0.76, 0.24),
    accentPrimary: rgb(0.16, 0.38, 0.78),
    accentSecondary: rgb(0.82, 0.2, 0.22),
    accentTertiary: rgb(0.16, 0.58, 0.28),
    cornice: rgb(0.78, 0.36, 0.22),
    flameOuter: rgb(1.0, 0.55, 0.12),
    flameCore: rgb(1.0, 0.92, 0.35),
    moteA: rgb(1.0, 0.9, 0.4),
    moteB: rgb(1.0, 0.68, 0.8),
  },
  surroundStyle: 'meadow',
  wallStyle: 'crenellated_castle',
  pillarStyle: 'sunstone_column',
  bannerStyle: 'heraldic',
  pillarDelta: 0,
  pillarLayout: [
    [-0.15, 0.24, 1.25],
    [0.15, -0.24, 1.25],
    [-0.26, 0.17, 1.1],
    [0.26, -0.17, 1.1],
    [-0.165, -0.31, 1.3],
    [0.165, 0.31, 1.3],
    [-0.39, -0.14, 1.15],
    [0.39, 0.14, 1.15],
    [-0.39, 0.18],
    [0.39, -0.18],
  ],
  crateLayout: [
    [-0.125, 0.1],
    [0.125, -0.1],
    [-0.12, -0.14],
    [0.12, 0.14],
    [-0.37, 0.105],
    [0.37, -0.105],
    [-0.24, -0.31],
    [0.24, 0.31],
    [0.075, -0.39],
    [-0.075, 0.39],
  ],
  spawnLayout: [
    [-0.31, -0.28],
    [0.31, 0.28],
    [-0.33, 0.3],
    [0.31, -0.3],
    [0.0, -0.39],
    [0.0, 0.39],
    [-0.41, 0.02],
    [0.41, -0.04],
  ],
  elevatedStructures: [
    {
      name: 'WestRoyalPavilion',
      style: 'royal_pavilion',
      nx: -0.27,
      nz: -0.06,
      width: 3.4,
      depth: 3.4,
      topY: 1.3,
      stairsSide: 'posX',
      stairsWidth: 2.0,
      stairsLength: 2.0,
      stepCount: 6,
    },
    {
      name: 'EastGuardPlatform',
      style: 'royal_pavilion',
      nx: 0.27,
      nz: 0.06,
      width: 3.4,
      depth: 3.4,
      topY: 1.3,
      stairsSide: 'negX',
      stairsWidth: 2.0,
      stairsLength: 2.0,
      stepCount: 6,
    },
  ],
  crateStyle: {
    woodColor: rgb(0.6, 0.36, 0.16),
    bandColor: rgb(0.24, 0.25, 0.29),
    burstColor: rgb(0.64, 0.4, 0.18),
  },
  moteCount: 22,
  moteScale: 0.11,
  interactables: {
    centerWell: {},
    moats: [
      { nx: 0, nz: -0.27, width: 8, depthFrac: 0.105, name: 'NorthSunPool', style: sunstonePool },
      { nx: 0, nz: 0.27, width: 8, depthFrac: 0.105, name: 'SouthSunPool', style: sunstonePool },
    ],
    portals: [
      { ax: -0.205, az: 0.36, bx: 0.205, bz: -0.36, color: rgb(1.0, 0.62, 0.24), name: 'SunfirePortals' },
    ],
    barrels: [
      { nx: -0.19, nz: 0.083, style: {} },
      { nx: 0.19, nz: -0.083, style: {} },
      { nx: -0.33, nz: 0.205, style: {} },
      { nx: 0.33, nz: -0.205, style: {} },
    ],
    foliage: [
      { nx: -0.31, nz: -0.4, petalColor: rgb(0.95, 0.24, 0.32), style: {} },
      { nx: 0.31, nz: -0.4, petalColor: rgb(1.0, 0.78, 0.16), style: {} },
      { nx: -0.31, nz: 0.4, petalColor: rgb(0.72, 0.42, 0.96), style: {} },
      { nx: 0.36, nz: 0.385, petalColor: rgb(0.32, 0.76, 1.0), style: {} },
      { nx: -0.435, nz: -0.22, petalColor: rgb(0.95, 0.24, 0.32), style: {} },
      { nx: -0.45, nz: 0.075, petalColor: rgb(0.72, 0.42, 0.96), style: {} },
      { nx: 0.452, nz: -0.268, petalColor: rgb(0.32, 0.76, 1.0), style: {} },
      { nx: 0.445, nz: 0.23, petalColor: rgb(1.0, 0.78, 0.16), style: {} },
    ],
  },
};

const harborWater: MoatStyle = {
  waterColor: rgb(0.08, 0.44, 0.66),
  waterEmissive: rgb(0.06, 0.28, 0.46),
  rimColor: rgb(0.32, 0.36, 0.42),
  foamColor: rgb(0.68, 0.92, 1.0),
};

const SUNKEN_MOAT_BLUEPRINT: ArenaThemeBlueprint = {
  rune: 'tide', pads: [[-.3, .062], [.195, .025]],
  id: 2,
  name: 'Sunken Moat Keep',
  subtitle: 'L-Shaped Tidal Harbor',
  shape: 'harbor_cove',
  atmosphere: {
    skyColor: rgb(0.38, 0.58, 0.74),
    fogColor: rgb(0.48, 0.68, 0.8),
    fogDensity: 0.0075,
    sunColor: 0xffe8cc,
    sunIntensity: 1.95,
    hemiSkyColor: 0x9cd2f0,
    hemiGroundColor: 0x244858,
    hemiIntensity: 1.05,
    ambientColor: 0x7a96ab,
    ambientIntensity: 1.15,
  },
  palette: {
    tileA: rgb(0.38, 0.46, 0.54),
    wall: rgb(0.36, 0.42, 0.48),
    terrace: rgb(0.28, 0.34, 0.4),
    trim: rgb(0.84, 0.58, 0.26),
    accentPrimary: rgb(0.12, 0.62, 0.76),
    accentSecondary: rgb(0.86, 0.42, 0.18),
    accentTertiary: rgb(0.22, 0.68, 0.56),
    cornice: rgb(0.46, 0.32, 0.2),
    flameOuter: rgb(1.0, 0.48, 0.12),
    flameCore: rgb(1.0, 0.88, 0.42),
    moteA: rgb(0.75, 0.94, 1.0),
    moteB: rgb(0.45, 0.85, 0.96),
  },
  surroundStyle: 'sea_cliffs',
  wallStyle: 'fortress_bastion',
  pillarStyle: 'sea_bastion_pier',
  bannerStyle: 'nautical_pennant',
  pillarDelta: -2,
  pillarLayout: [
    [-0.135, -0.255, 1.3],
    [0.055, -0.33, 1.15],
    [-0.355, -0.285, 1.4],
    [0.145, 0.115, 1.2],
    [-0.115, -0.045, 1.0],
    [0.335, 0.035, 1.1],
    [0.015, 0.31],
    [0.355, 0.285],
  ],
  crateLayout: [
    [-0.095, -0.125],
    [0.19, 0.285],
    [-0.235, -0.38],
    [0.25, 0.02],
    [-0.375, 0.115],
    [0.34, 0.41],
    [-0.05, 0.39],
    [-0.2, 0.03],
  ],
  spawnLayout: [
    [-0.41, -0.37],
    [-0.03, -0.39],
    [-0.42, 0.03],
    [0.04, 0.4],
    [0.42, 0.38],
    [0.42, 0.03],
    [0.18, 0.39],
    [-0.22, -0.27],
  ],
  elevatedStructures: [
    {
      name: 'WestWatchhouse',
      style: 'harbor_watchhouse',
      nx: -0.3,
      nz: -0.11,
      width: 3.3,
      depth: 3.1,
      topY: 1.25,
      stairsSide: 'posX',
      stairsWidth: 2.0,
      stairsLength: 1.9,
      stepCount: 5,
    },
  ],
  crateStyle: {
    woodColor: rgb(0.52, 0.31, 0.15),
    bandColor: rgb(0.24, 0.34, 0.36),
    burstColor: rgb(0.56, 0.35, 0.18),
  },
  moteCount: 22,
  moteScale: 0.12,
  interactables: {
    moats: [
      { nx: -0.12, nz: 0.23, width: 3.2, depthFrac: 0.32, name: 'Moat_SW', style: harborWater },
      { nx: 0.28, nz: 0.23, width: 2.8, depthFrac: 0.28, name: 'Moat_E', style: harborWater },
      { nx: -0.027, nz: -0.225, width: 2.8, depthFrac: 0.21, name: 'Moat_N', style: harborWater },
    ],
    portals: [
      { ax: -0.423, az: -0.14, bx: 0.4, bz: 0.22, color: rgb(0.3, 1.0, 0.8), name: 'TidePortals' },
    ],
    barrels: [
      {
        nx: -0.24,
        nz: 0.115,
        style: {
          bodyColor: rgb(0.68, 0.15, 0.13),
          hoopColor: rgb(0.92, 0.72, 0.24),
          sparkColor: rgb(1.0, 0.64, 0.22),
          warningColor: rgb(1.0, 0.44, 0.14, 0.45),
          sourceLabel: 'Naval Powder Keg',
          shapeStyle: 'barrel',
        },
      },
      {
        nx: 0.075,
        nz: 0.22,
        style: {
          bodyColor: rgb(0.68, 0.15, 0.13),
          hoopColor: rgb(0.92, 0.72, 0.24),
          sparkColor: rgb(1.0, 0.64, 0.22),
          warningColor: rgb(1.0, 0.44, 0.14, 0.45),
          sourceLabel: 'Naval Powder Keg',
          shapeStyle: 'barrel',
        },
      },
    ],
    foliage: [
      {
        nx: -0.44,
        nz: -0.41,
        petalColor: rgb(0.76, 0.52, 0.24),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: 0.04,
        nz: -0.42,
        petalColor: rgb(0.76, 0.52, 0.24),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: -0.2,
        nz: 0.42,
        petalColor: rgb(0.76, 0.52, 0.24),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: 0.44,
        nz: 0.41,
        petalColor: rgb(0.76, 0.52, 0.24),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: -0.44,
        nz: 0.08,
        petalColor: rgb(0.45, 0.88, 0.94),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: 0.44,
        nz: 0.04,
        petalColor: rgb(0.45, 0.88, 0.94),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
    ],
  },
};

const ARCANE_PORTAL_BLUEPRINT: ArenaThemeBlueprint = {
  rune: 'arcane', pads: [[0, -.288], [0, .288]],
  id: 3,
  name: 'Arcane Portal Sanctum',
  subtitle: 'Cruciform Floating Astral Island & Warp Gates',
  shape: 'cruciform_sanctum',
  atmosphere: {
    skyColor: rgb(0.14, 0.1, 0.28),
    fogColor: rgb(0.2, 0.14, 0.38),
    fogDensity: 0.0082,
    sunColor: 0xe6d8ff,
    sunIntensity: 1.9,
    hemiSkyColor: 0xb68eff,
    hemiGroundColor: 0x1b1533,
    hemiIntensity: 1.05,
    ambientColor: 0x7c72a8,
    ambientIntensity: 1.28,
  },
  palette: {
    tileA: rgb(0.24, 0.2, 0.38),
    wall: rgb(0.28, 0.24, 0.44),
    terrace: rgb(0.2, 0.17, 0.34),
    trim: rgb(0.95, 0.78, 0.3),
    accentPrimary: rgb(0.26, 0.88, 1.0),
    accentSecondary: rgb(0.84, 0.36, 1.0),
    accentTertiary: rgb(0.96, 0.74, 0.28),
    cornice: rgb(0.62, 0.34, 0.86),
    flameOuter: rgb(0.66, 0.36, 1.0),
    flameCore: rgb(0.42, 0.96, 1.0),
    moteA: rgb(0.42, 0.94, 1.0),
    moteB: rgb(0.88, 0.44, 1.0),
  },
  surroundStyle: 'astral_void',
  wallStyle: 'astral_colonnade',
  pillarStyle: 'crystal_obelisk',
  bannerStyle: 'arcane_tapestry',
  pillarDelta: 0,
  pillarLayout: [
    [-0.105, -0.085, 1.0],
    [0.16, 0.155, 1.3],
    [-0.155, 0.18, 1.15],
    [0.115, -0.14, 1.4],
    [-0.26, 0.095, 1.2],
    [0.245, -0.16, 1.0],
    [0.155, -0.295, 1.35],
    [-0.105, 0.315, 1.25],
    [-0.335, -0.08],
    [0.18, 0.29],
  ],
  crateLayout: [
    [-0.06, 0.14],
    [0.055, -0.145],
    [-0.26, -0.12],
    [0.33, -0.105],
    [-0.075, -0.365],
    [0.08, 0.365],
    [-0.205, 0.035],
    [0.165, -0.035],
  ],
  spawnLayout: [
    [-0.43, 0.0],
    [0.43, 0.04],
    [0.07, -0.41],
    [-0.07, 0.41],
    [-0.16, -0.38],
    [0.16, 0.37],
    [-0.38, -0.14],
    [0.38, 0.14],
  ],
  elevatedStructures: [
    {
      name: 'NWAstralDais',
      style: 'astral_observatory',
      nx: -0.18,
      nz: -0.25,
      width: 3.1,
      depth: 2.7,
      topY: 1.35,
      stairsSide: 'posZ',
      stairsWidth: 2.0,
      stairsLength: 1.8,
      stepCount: 6,
    },
    {
      name: 'EastSpireTerrace',
      style: 'astral_observatory',
      nx: 0.3,
      nz: 0.04,
      width: 2.6,
      depth: 2.8,
      topY: 1.2,
      stairsSide: 'negX',
      stairsWidth: 1.8,
      stairsLength: 1.8,
      stepCount: 5,
    },
  ],
  crateStyle: {
    woodColor: rgb(0.54, 0.3, 0.15),
    bandColor: rgb(0.76, 0.58, 0.22),
    burstColor: rgb(0.6, 0.36, 0.18),
  },
  moteCount: 26,
  moteScale: 0.1,
  interactables: {
    centerWell: {
      rimColor: rgb(0.95, 0.78, 0.3),
      stoneColor: rgb(0.28, 0.24, 0.44),
      waterColor: rgb(0.24, 0.68, 0.98),
      waterEmissive: rgb(0.22, 0.5, 0.96),
      crystalColor: rgb(0.82, 0.44, 1.0),
      crystalEmissive: rgb(1.0, 0.46, 1.35),
      cooldownColor: rgb(0.28, 0.34, 0.56),
      chargeColor: rgb(0.78, 0.42, 1.0, 0.55),
      calloutText: 'ASTRAL WARD!',
      wardColor: rgb(0.72, 0.56, 1.0),
    },
    portals: [
      { ax: -0.36, az: 0.06, bx: 0.4, bz: -0.09, color: rgb(0.25, 0.88, 1), name: 'CyanPortals' },
    ],
    foliage: [
      {
        nx: -0.44,
        nz: -0.14,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.44,
        nz: 0.14,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.44,
        nz: -0.2,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.44,
        nz: 0.14,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.17,
        nz: -0.42,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.17,
        nz: -0.42,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.17,
        nz: 0.42,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.17,
        nz: 0.42,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
    ],
  },
};

const BRAMBLE_RUIN_BLUEPRINT: ArenaThemeBlueprint = {
  rune: 'thorn', pads: [[-.262, .082], [.21, -.365]],
  id: 4,
  name: 'Bramble Ruin',
  subtitle: 'S-Stepped Autumn Druid Abbey',
  shape: 'stepped_abbey',
  atmosphere: {
    skyColor: rgb(0.36, 0.52, 0.38),
    fogColor: rgb(0.44, 0.58, 0.42),
    fogDensity: 0.0072,
    sunColor: 0xffe4aa,
    sunIntensity: 2.05,
    hemiSkyColor: 0xc2e69e,
    hemiGroundColor: 0x423222,
    hemiIntensity: 1.1,
    ambientColor: 0x8ea07a,
    ambientIntensity: 1.15,
  },
  palette: {
    tileA: rgb(0.48, 0.52, 0.38),
    wall: rgb(0.46, 0.48, 0.38),
    terrace: rgb(0.32, 0.4, 0.26),
    trim: rgb(0.88, 0.62, 0.22),
    accentPrimary: rgb(0.22, 0.72, 0.32),
    accentSecondary: rgb(0.92, 0.44, 0.16),
    accentTertiary: rgb(0.76, 0.34, 0.86),
    cornice: rgb(0.2, 0.56, 0.24),
    flameOuter: rgb(0.96, 0.62, 0.16),
    flameCore: rgb(0.72, 1.0, 0.42),
    moteA: rgb(0.86, 1.0, 0.38),
    moteB: rgb(0.96, 0.58, 0.24),
  },
  surroundStyle: 'overgrown_forest',
  wallStyle: 'crumbled_ruin',
  pillarStyle: 'mossy_monolith',
  bannerStyle: 'hanging_vines',
  pillarDelta: 2,
  pillarLayout: [
    [-0.075, 0.235, 1.2],
    [0.055, -0.18, 1.0],
    [-0.27, 0.19, 1.35],
    [0.34, -0.11, 1.15],
    [-0.29, 0.355, 1.4],
    [0.325, -0.35, 1.25],
    [-0.075, -0.32, 1.1],
    [0.095, 0.31, 1.3],
    [-0.375, 0.065, 1.0],
    [0.14, 0.015, 1.2],
  ],
  crateLayout: [
    [-0.105, 0.075],
    [0.088, -0.06],
    [-0.385, 0.235],
    [0.405, -0.235],
    [0.045, -0.345],
    [-0.09, 0.375],
    [-0.235, -0.03],
    [0.04, 0.185],
  ],
  spawnLayout: [
    [-0.41, 0.38],
    [0.42, -0.38],
    [-0.42, 0.02],
    [0.42, -0.02],
    [0.01, -0.43],
    [0.02, 0.41],
    [-0.18, 0.39],
    [0.2, -0.39],
  ],
  elevatedStructures: [
    {
      name: 'NERuinedChapel',
      style: 'ruined_chapel',
      nx: 0.23,
      nz: -0.2,
      width: 3.3,
      depth: 3.0,
      topY: 1.3,
      stairsSide: 'negX',
      stairsWidth: 2.0,
      stairsLength: 1.9,
      stepCount: 6,
    },
  ],
  crateStyle: {
    woodColor: rgb(0.56, 0.35, 0.16),
    bandColor: rgb(0.24, 0.36, 0.22),
    burstColor: rgb(0.6, 0.38, 0.18),
  },
  moteCount: 28,
  moteScale: 0.11,
  interactables: {
    centerWell: {
      rimColor: rgb(0.48, 0.52, 0.4),
      stoneColor: rgb(0.32, 0.46, 0.28),
      waterColor: rgb(0.18, 0.84, 0.58),
      waterEmissive: rgb(0.12, 0.58, 0.38),
      crystalColor: rgb(0.46, 0.98, 0.52),
      crystalEmissive: rgb(0.42, 1.2, 0.48),
      cooldownColor: rgb(0.24, 0.44, 0.32),
      chargeColor: rgb(0.42, 0.96, 0.48, 0.55),
      calloutText: 'SYLVAN WARD!',
      wardColor: rgb(0.46, 0.98, 0.54),
    },
    portals: [
      { ax: -0.18, az: 0.13, bx: 0.244, bz: -0.02, color: rgb(0.78, 1.0, 0.3), name: 'GrovePortals' },
    ],
    barrels: [
      {
        nx: -0.17,
        nz: 0.285,
        style: {
          bodyColor: rgb(0.46, 0.64, 0.2),
          hoopColor: rgb(0.24, 0.42, 0.16),
          sparkColor: rgb(1.0, 0.74, 0.18),
          warningColor: rgb(0.92, 0.62, 0.14, 0.45),
          sourceLabel: 'Thorn Pod',
          shapeStyle: 'spore_pod',
        },
      },
      {
        nx: 0.125,
        nz: -0.375,
        style: {
          bodyColor: rgb(0.46, 0.64, 0.2),
          hoopColor: rgb(0.24, 0.42, 0.16),
          sparkColor: rgb(1.0, 0.74, 0.18),
          warningColor: rgb(0.92, 0.62, 0.14, 0.45),
          sourceLabel: 'Thorn Pod',
          shapeStyle: 'spore_pod',
        },
      },
      {
        nx: -0.295,
        nz: -0.01,
        style: {
          bodyColor: rgb(0.46, 0.64, 0.2),
          hoopColor: rgb(0.24, 0.42, 0.16),
          sparkColor: rgb(1.0, 0.74, 0.18),
          warningColor: rgb(0.92, 0.62, 0.14, 0.45),
          sourceLabel: 'Thorn Pod',
          shapeStyle: 'spore_pod',
        },
      },
    ],
    foliage: [
      {
        nx: -0.44,
        nz: 0.41,
        petalColor: rgb(0.76, 0.38, 0.94),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.44,
        nz: -0.41,
        petalColor: rgb(0.98, 0.76, 0.2),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.04,
        nz: -0.43,
        petalColor: rgb(0.95, 0.48, 0.18),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.06,
        nz: 0.43,
        petalColor: rgb(0.36, 0.92, 0.64),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.44,
        nz: 0.14,
        petalColor: rgb(0.95, 0.48, 0.18),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.44,
        nz: -0.14,
        petalColor: rgb(0.98, 0.76, 0.2),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
    ],
  },
};

export const ARENA_THEME_BLUEPRINTS: readonly ArenaThemeBlueprint[] = [
  SUNSTONE_BLUEPRINT,
  SUNKEN_MOAT_BLUEPRINT,
  ARCANE_PORTAL_BLUEPRINT,
  BRAMBLE_RUIN_BLUEPRINT,
  ...expansionArenas(SUNSTONE_BLUEPRINT, SUNKEN_MOAT_BLUEPRINT, ARCANE_PORTAL_BLUEPRINT, BRAMBLE_RUIN_BLUEPRINT),
];

export function getArenaThemeBlueprint(themeIndex: number): ArenaThemeBlueprint {
  return ARENA_THEME_BLUEPRINTS.find((b) => b.id === themeIndex) ?? SUNSTONE_BLUEPRINT;
}
