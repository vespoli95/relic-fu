import { rgb, RgbaColor } from '../core/visualFactory';
import {
  BarrelStyle,
  CrateStyle,
  FoliageStyle,
  FountainStyle,
  GeyserStyle,
  LaunchPadStyle,
  MoatStyle,
} from './arenaInteractables';

export type SurroundStyle = 'meadow' | 'sea_cliffs' | 'astral_void' | 'overgrown_forest';
export type FloorStyle =
  | 'checker_sunburst'
  | 'slate_cobble_harbor'
  | 'indigo_astrolabe'
  | 'mossy_ruin_circle';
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
  grout: RgbaColor;
  tileA: RgbaColor;
  tileB: RgbaColor;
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

export interface ArenaThemeBlueprint {
  id: number;
  name: string;
  subtitle: string;
  atmosphere: ArenaAtmosphereSpec;
  palette: ArenaPaletteSpec;
  surroundStyle: SurroundStyle;
  floorStyle: FloorStyle;
  wallStyle: WallStyle;
  pillarStyle: PillarStyle;
  bannerStyle: BannerStyle;
  pillarDelta: number;
  pillarLayout: ReadonlyArray<readonly [number, number]>;
  crateLayout: ReadonlyArray<readonly [number, number]>;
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
    launchPads?: ReadonlyArray<{
      nx: number;
      nz: number;
      style: LaunchPadStyle;
    }>;
    geysers?: ReadonlyArray<{
      nx: number;
      nz: number;
      style: GeyserStyle;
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

const SUNSTONE_BLUEPRINT: ArenaThemeBlueprint = {
  id: 1,
  name: 'Sunstone Courtyard',
  subtitle: 'Sunlit Royal Tournament Keep',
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
    grout: rgb(0.58, 0.5, 0.38),
    tileA: rgb(0.84, 0.74, 0.56),
    tileB: rgb(0.75, 0.64, 0.46),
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
  floorStyle: 'checker_sunburst',
  wallStyle: 'crenellated_castle',
  pillarStyle: 'sunstone_column',
  bannerStyle: 'heraldic',
  pillarDelta: 0,
  pillarLayout: [
    [0, 0.22],
    [0, -0.22],
    [-0.3, 0.2],
    [0.3, -0.2],
    [-0.3, -0.2],
    [0.3, 0.2],
    [-0.13, 0.3],
    [0.13, -0.3],
    [-0.13, -0.3],
    [0.13, 0.3],
  ],
  crateLayout: [
    [-0.1, 0.1],
    [0.1, -0.1],
    [-0.1, -0.1],
    [0.1, 0.1],
    [-0.36, 0.12],
    [0.36, -0.12],
    [-0.36, -0.12],
    [0.36, 0.12],
    [-0.24, 0.34],
    [0.24, -0.34],
    [-0.24, -0.34],
    [0.24, 0.34],
  ],
  elevatedStructures: [
    {
      name: 'WestPavilion',
      style: 'royal_pavilion',
      nx: -0.27,
      nz: 0,
      width: 3.4,
      depth: 3.6,
      topY: 1.3,
      stairsSide: 'posX',
      stairsWidth: 2.0,
      stairsLength: 2.0,
      stepCount: 6,
    },
    {
      name: 'EastPavilion',
      style: 'royal_pavilion',
      nx: 0.27,
      nz: 0,
      width: 3.4,
      depth: 3.6,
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
    launchPads: [
      { nx: -0.17, nz: -0.34, style: {} },
      { nx: 0.17, nz: -0.34, style: {} },
      { nx: -0.17, nz: 0.34, style: {} },
      { nx: 0.17, nz: 0.34, style: {} },
    ],
    barrels: [
      { nx: -0.18, nz: -0.16, style: {} },
      { nx: 0.18, nz: -0.16, style: {} },
      { nx: -0.18, nz: 0.16, style: {} },
      { nx: 0.18, nz: 0.16, style: {} },
    ],
    foliage: [
      { nx: -0.44, nz: -0.41, petalColor: rgb(0.95, 0.24, 0.32), style: {} },
      { nx: 0.44, nz: -0.41, petalColor: rgb(1.0, 0.78, 0.16), style: {} },
      { nx: -0.44, nz: 0.41, petalColor: rgb(0.72, 0.42, 0.96), style: {} },
      { nx: 0.44, nz: 0.41, petalColor: rgb(0.32, 0.76, 1.0), style: {} },
      { nx: -0.31, nz: -0.44, petalColor: rgb(1.0, 0.65, 0.18), style: {} },
      { nx: 0.31, nz: -0.44, petalColor: rgb(0.96, 0.32, 0.56), style: {} },
      { nx: -0.31, nz: 0.44, petalColor: rgb(0.96, 0.32, 0.56), style: {} },
      { nx: 0.31, nz: 0.44, petalColor: rgb(1.0, 0.78, 0.16), style: {} },
      { nx: -0.45, nz: -0.14, petalColor: rgb(0.95, 0.24, 0.32), style: {} },
      { nx: -0.45, nz: 0.14, petalColor: rgb(0.72, 0.42, 0.96), style: {} },
      { nx: 0.45, nz: -0.14, petalColor: rgb(0.32, 0.76, 1.0), style: {} },
      { nx: 0.45, nz: 0.14, petalColor: rgb(1.0, 0.78, 0.16), style: {} },
    ],
  },
};

const SUNKEN_MOAT_BLUEPRINT: ArenaThemeBlueprint = {
  id: 2,
  name: 'Sunken Moat Keep',
  subtitle: 'Tidal Sea-Fortress & Geyser Canals',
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
    grout: rgb(0.24, 0.3, 0.36),
    tileA: rgb(0.38, 0.46, 0.54),
    tileB: rgb(0.3, 0.38, 0.46),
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
  floorStyle: 'slate_cobble_harbor',
  wallStyle: 'fortress_bastion',
  pillarStyle: 'sea_bastion_pier',
  bannerStyle: 'nautical_pennant',
  pillarDelta: -2,
  pillarLayout: [
    [-0.12, -0.26],
    [0.12, 0.26],
    [-0.32, -0.16],
    [0.32, 0.16],
    [-0.08, 0.14],
    [0.08, -0.14],
    [-0.26, 0.36],
    [0.26, -0.36],
  ],
  crateLayout: [
    [-0.09, -0.09],
    [0.09, 0.09],
    [-0.28, 0.25],
    [0.28, -0.25],
    [-0.25, -0.35],
    [0.25, 0.35],
    [-0.41, -0.14],
    [0.41, 0.14],
    [-0.08, 0.36],
    [0.08, -0.36],
  ],
  elevatedStructures: [
    {
      name: 'WestWatchhouse',
      style: 'harbor_watchhouse',
      nx: -0.34,
      nz: 0.05,
      width: 3.2,
      depth: 3.2,
      topY: 1.25,
      stairsSide: 'negZ',
      stairsWidth: 1.8,
      stairsLength: 1.9,
      stepCount: 5,
    },
    {
      name: 'EastWatchhouse',
      style: 'harbor_watchhouse',
      nx: 0.34,
      nz: -0.05,
      width: 3.2,
      depth: 3.2,
      topY: 1.25,
      stairsSide: 'posZ',
      stairsWidth: 1.8,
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
      {
        nx: -0.17,
        nz: 0.24,
        width: 2.35,
        depthFrac: 0.32,
        name: 'Moat_NW',
        style: {
          waterColor: rgb(0.08, 0.44, 0.66),
          waterEmissive: rgb(0.06, 0.28, 0.46),
          rimColor: rgb(0.32, 0.36, 0.42),
          foamColor: rgb(0.68, 0.92, 1.0),
        },
      },
      {
        nx: 0.17,
        nz: -0.24,
        width: 2.35,
        depthFrac: 0.32,
        name: 'Moat_SE',
        style: {
          waterColor: rgb(0.08, 0.44, 0.66),
          waterEmissive: rgb(0.06, 0.28, 0.46),
          rimColor: rgb(0.32, 0.36, 0.42),
          foamColor: rgb(0.68, 0.92, 1.0),
        },
      },
    ],
    geysers: [
      { nx: 0, nz: 0, style: { cycleDuration: 6.0, phaseOffset: 1.5 } },
      { nx: -0.22, nz: -0.24, style: { cycleDuration: 6.8, phaseOffset: 3.8 } },
      { nx: 0.22, nz: 0.24, style: { cycleDuration: 6.8, phaseOffset: 0.4 } },
    ],
    barrels: [
      {
        nx: -0.22,
        nz: 0,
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
        nx: 0.22,
        nz: 0,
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
        nx: 0.44,
        nz: -0.41,
        petalColor: rgb(0.76, 0.52, 0.24),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: -0.44,
        nz: 0.41,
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
        nx: -0.45,
        nz: -0.14,
        petalColor: rgb(0.45, 0.88, 0.94),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: -0.45,
        nz: 0.14,
        petalColor: rgb(0.45, 0.88, 0.94),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: 0.45,
        nz: -0.14,
        petalColor: rgb(0.45, 0.88, 0.94),
        style: {
          leafDarkColor: rgb(0.14, 0.4, 0.32),
          leafBrightColor: rgb(0.22, 0.56, 0.42),
          shapeStyle: 'sea_reeds',
        },
      },
      {
        nx: 0.45,
        nz: 0.14,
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
  id: 3,
  name: 'Arcane Portal Sanctum',
  subtitle: 'Floating Astral Observatory & Warp Gates',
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
    grout: rgb(0.14, 0.12, 0.24),
    tileA: rgb(0.24, 0.2, 0.38),
    tileB: rgb(0.32, 0.28, 0.48),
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
  floorStyle: 'indigo_astrolabe',
  wallStyle: 'astral_colonnade',
  pillarStyle: 'crystal_obelisk',
  bannerStyle: 'arcane_tapestry',
  pillarDelta: 0,
  pillarLayout: [
    [-0.16, -0.14],
    [0.16, 0.14],
    [-0.16, 0.14],
    [0.16, -0.14],
    [-0.31, 0.16],
    [0.31, -0.16],
    [-0.11, 0.34],
    [0.11, -0.34],
    [-0.11, -0.34],
    [0.11, 0.34],
  ],
  crateLayout: [
    [-0.1, 0.08],
    [0.1, -0.08],
    [-0.1, -0.08],
    [0.1, 0.08],
    [-0.38, 0.14],
    [0.38, -0.14],
    [-0.38, -0.14],
    [0.38, 0.14],
    [-0.23, 0.17],
    [0.23, -0.17],
  ],
  elevatedStructures: [
    {
      name: 'NWAstralDais',
      style: 'astral_observatory',
      nx: -0.26,
      nz: -0.19,
      width: 3.2,
      depth: 2.8,
      topY: 1.35,
      stairsSide: 'posZ',
      stairsWidth: 1.8,
      stairsLength: 1.9,
      stepCount: 6,
    },
    {
      name: 'SEAstralDais',
      style: 'astral_observatory',
      nx: 0.26,
      nz: 0.19,
      width: 3.2,
      depth: 2.8,
      topY: 1.35,
      stairsSide: 'negZ',
      stairsWidth: 1.8,
      stairsLength: 1.9,
      stepCount: 6,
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
      { ax: -0.34, az: 0, bx: 0.34, bz: 0, color: rgb(0.25, 0.88, 1), name: 'CyanPortals' },
      { ax: 0, az: -0.2, bx: 0, bz: 0.2, color: rgb(0.88, 0.38, 1), name: 'VioletPortals' },
    ],
    launchPads: [
      {
        nx: -0.23,
        nz: -0.35,
        style: {
          rimColor: rgb(0.95, 0.78, 0.3),
          baseColor: rgb(0.26, 0.2, 0.48),
          runeColor: rgb(0.32, 0.94, 1.0),
          runeEmissive: rgb(0.36, 1.1, 1.35),
          calloutText: 'WARP BOOST!',
          launchSpeed: 16.5,
          projectileBoost: 1.45,
          shapeStyle: 'arcane_glyph',
        },
      },
      {
        nx: 0.23,
        nz: -0.35,
        style: {
          rimColor: rgb(0.95, 0.78, 0.3),
          baseColor: rgb(0.26, 0.2, 0.48),
          runeColor: rgb(0.86, 0.4, 1.0),
          runeEmissive: rgb(1.0, 0.42, 1.35),
          calloutText: 'WARP BOOST!',
          launchSpeed: 16.5,
          projectileBoost: 1.45,
          shapeStyle: 'arcane_glyph',
        },
      },
      {
        nx: -0.23,
        nz: 0.35,
        style: {
          rimColor: rgb(0.95, 0.78, 0.3),
          baseColor: rgb(0.26, 0.2, 0.48),
          runeColor: rgb(0.86, 0.4, 1.0),
          runeEmissive: rgb(1.0, 0.42, 1.35),
          calloutText: 'WARP BOOST!',
          launchSpeed: 16.5,
          projectileBoost: 1.45,
          shapeStyle: 'arcane_glyph',
        },
      },
      {
        nx: 0.23,
        nz: 0.35,
        style: {
          rimColor: rgb(0.95, 0.78, 0.3),
          baseColor: rgb(0.26, 0.2, 0.48),
          runeColor: rgb(0.32, 0.94, 1.0),
          runeEmissive: rgb(0.36, 1.1, 1.35),
          calloutText: 'WARP BOOST!',
          launchSpeed: 16.5,
          projectileBoost: 1.45,
          shapeStyle: 'arcane_glyph',
        },
      },
    ],
    foliage: [
      {
        nx: -0.44,
        nz: -0.41,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.44,
        nz: -0.41,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.44,
        nz: 0.41,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.44,
        nz: 0.41,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.45,
        nz: -0.15,
        petalColor: rgb(0.32, 0.92, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: -0.45,
        nz: 0.15,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.45,
        nz: -0.15,
        petalColor: rgb(0.88, 0.42, 1.0),
        style: {
          leafDarkColor: rgb(0.18, 0.16, 0.34),
          leafBrightColor: rgb(0.46, 0.34, 0.78),
          shapeStyle: 'crystal_fern',
        },
      },
      {
        nx: 0.45,
        nz: 0.15,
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
  id: 4,
  name: 'Bramble Ruin',
  subtitle: 'Overgrown Autumn Druid Glade',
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
    grout: rgb(0.24, 0.32, 0.2),
    tileA: rgb(0.48, 0.52, 0.38),
    tileB: rgb(0.36, 0.44, 0.28),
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
  floorStyle: 'mossy_ruin_circle',
  wallStyle: 'crumbled_ruin',
  pillarStyle: 'mossy_monolith',
  bannerStyle: 'hanging_vines',
  pillarDelta: 2,
  pillarLayout: [
    [-0.05, 0.21],
    [0.05, -0.21],
    [-0.32, 0.15],
    [0.32, -0.15],
    [-0.28, -0.17],
    [0.28, 0.17],
    [-0.14, 0.34],
    [0.14, -0.34],
    [-0.14, -0.34],
    [0.14, 0.34],
  ],
  crateLayout: [
    [-0.11, 0.08],
    [0.11, -0.08],
    [-0.37, 0.12],
    [0.37, -0.12],
    [-0.24, -0.36],
    [0.24, 0.36],
    [-0.08, 0.36],
    [0.08, -0.36],
    [-0.37, -0.12],
    [0.37, 0.12],
  ],
  elevatedStructures: [
    {
      name: 'WestChapel',
      style: 'ruined_chapel',
      nx: -0.27,
      nz: -0.02,
      width: 3.4,
      depth: 3.2,
      topY: 1.3,
      stairsSide: 'posX',
      stairsWidth: 2.0,
      stairsLength: 2.0,
      stepCount: 6,
    },
    {
      name: 'EastChapel',
      style: 'ruined_chapel',
      nx: 0.27,
      nz: 0.02,
      width: 3.4,
      depth: 3.2,
      topY: 1.3,
      stairsSide: 'negX',
      stairsWidth: 2.0,
      stairsLength: 2.0,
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
    launchPads: [
      {
        nx: -0.22,
        nz: -0.28,
        style: {
          rimColor: rgb(0.24, 0.52, 0.26),
          baseColor: rgb(0.84, 0.76, 0.62),
          runeColor: rgb(0.92, 0.36, 0.58),
          runeEmissive: rgb(0.95, 0.32, 0.62),
          calloutText: 'SPORE BOUNCE!',
          launchSpeed: 17.0,
          projectileBoost: 1.4,
          shapeStyle: 'spore_cap',
        },
      },
      {
        nx: 0.22,
        nz: -0.28,
        style: {
          rimColor: rgb(0.24, 0.52, 0.26),
          baseColor: rgb(0.84, 0.76, 0.62),
          runeColor: rgb(0.32, 0.92, 0.68),
          runeEmissive: rgb(0.28, 1.05, 0.68),
          calloutText: 'SPORE BOUNCE!',
          launchSpeed: 17.0,
          projectileBoost: 1.4,
          shapeStyle: 'spore_cap',
        },
      },
      {
        nx: -0.22,
        nz: 0.28,
        style: {
          rimColor: rgb(0.24, 0.52, 0.26),
          baseColor: rgb(0.84, 0.76, 0.62),
          runeColor: rgb(0.32, 0.92, 0.68),
          runeEmissive: rgb(0.28, 1.05, 0.68),
          calloutText: 'SPORE BOUNCE!',
          launchSpeed: 17.0,
          projectileBoost: 1.4,
          shapeStyle: 'spore_cap',
        },
      },
      {
        nx: 0.22,
        nz: 0.28,
        style: {
          rimColor: rgb(0.24, 0.52, 0.26),
          baseColor: rgb(0.84, 0.76, 0.62),
          runeColor: rgb(0.92, 0.36, 0.58),
          runeEmissive: rgb(0.95, 0.32, 0.62),
          calloutText: 'SPORE BOUNCE!',
          launchSpeed: 17.0,
          projectileBoost: 1.4,
          shapeStyle: 'spore_cap',
        },
      },
    ],
    barrels: [
      {
        nx: -0.14,
        nz: -0.14,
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
        nx: 0.14,
        nz: -0.14,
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
        nx: -0.14,
        nz: 0.14,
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
        nx: 0.14,
        nz: 0.14,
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
        nz: -0.41,
        petalColor: rgb(0.95, 0.48, 0.18),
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
        nz: 0.41,
        petalColor: rgb(0.95, 0.48, 0.18),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.32,
        nz: -0.44,
        petalColor: rgb(0.98, 0.76, 0.2),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.32,
        nz: -0.44,
        petalColor: rgb(0.92, 0.32, 0.28),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.32,
        nz: 0.44,
        petalColor: rgb(0.92, 0.32, 0.28),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.32,
        nz: 0.44,
        petalColor: rgb(0.98, 0.76, 0.2),
        style: {
          leafDarkColor: rgb(0.24, 0.42, 0.16),
          leafBrightColor: rgb(0.46, 0.54, 0.2),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.45,
        nz: -0.14,
        petalColor: rgb(0.76, 0.38, 0.94),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.45,
        nz: 0.14,
        petalColor: rgb(0.95, 0.48, 0.18),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.45,
        nz: -0.14,
        petalColor: rgb(0.98, 0.76, 0.2),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.45,
        nz: 0.14,
        petalColor: rgb(0.76, 0.38, 0.94),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: -0.12,
        nz: -0.44,
        petalColor: rgb(0.36, 0.92, 0.64),
        style: {
          leafDarkColor: rgb(0.18, 0.44, 0.18),
          leafBrightColor: rgb(0.32, 0.58, 0.22),
          shapeStyle: 'autumn_bramble',
        },
      },
      {
        nx: 0.12,
        nz: 0.44,
        petalColor: rgb(0.36, 0.92, 0.64),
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
];

export function getArenaThemeBlueprint(themeIndex: number): ArenaThemeBlueprint {
  return ARENA_THEME_BLUEPRINTS.find((b) => b.id === themeIndex) ?? SUNSTONE_BLUEPRINT;
}
