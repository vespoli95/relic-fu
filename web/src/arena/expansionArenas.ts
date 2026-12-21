import { Color } from 'three';
import type { ArenaThemeBlueprint, ElevatedStructureSpec, ElevatedStructureStyle } from './arenaThemeBlueprints';

type Point = [number, number];
type Pillar = Point | [number, number, number];
type Arena = ArenaThemeBlueprint;

// Opposite teams get the same angles, walking distances and access to cover.
function paired<T extends Pillar>(...points: T[]): T[] {
  return points.flatMap(p => [p, [-p[0], -p[1], ...p.slice(2)] as T]);
}

function outline(...half: Point[]): Point[] {
  return [...half, ...half.map(([x, z]): Point => [-x, -z])];
}

function terraces(style: ElevatedStructureStyle, x: number, z: number, vertical = false): ElevatedStructureSpec[] {
  return paired([x, z]).map(([nx, nz], i) => ({
    name: 'Lookout_' + i, style, nx, nz, width: 3, depth: 2.8, topY: 1.32,
    stairsSide: vertical ? nz > 0 ? 'negZ' : 'posZ' : nx > 0 ? 'negX' : 'posX',
    stairsWidth: 1.9, stairsLength: 1.8, stepCount: 5,
  }));
}

function gates(x: number, z: number, color: number) {
  return [{ ax: x, az: z, bx: -x, bz: -z, color: new Color(color), name: 'TwinGates' }];
}

function barrels(...points: Point[]) {
  return paired(...points).map(([nx, nz]) => ({ nx, nz, style: {} }));
}

function canals(x: number, z: number, width: number, depthFrac: number, tint: number) {
  return paired([x, z]).map(([nx, nz], i) => ({
    nx, nz, width, depthFrac, name: 'Channel_' + i,
    style: { waterColor: new Color(tint), rimColor: new Color(0x82758a) },
  }));
}

function district(base: Arena, stone: number, wall: number, trim: number, banner: number, glow: number, sun: number) {
  const light = new Color(glow);
  return {
    ...base, pillarDelta: 0,
    palette: {
      ...base.palette, tileA: new Color(stone),
      wall: new Color(wall),
      terrace: new Color(wall).multiplyScalar(.7), trim: new Color(trim),
      cornice: new Color(banner), accentPrimary: new Color(banner), accentSecondary: new Color(trim),
      flameOuter: light, flameCore: light.clone().lerp(new Color(0xffffff), .55),
      moteA: light, moteB: new Color(trim),
    },
    atmosphere: { ...base.atmosphere, sunColor: sun, fogDensity: .003, hemiGroundColor: wall },
    moteCount: 22, moteScale: .09,
  };
}

export function expansionArenas(keep: Arena, port: Arena, voidTemple: Arena, forest: Arena): Arena[] {
  return [
    {
      ...district(voidTemple, 0x675461, 0x53313b, 0xffba49, 0xb52f22, 0xff600c, 0xffceb1),
      id: 5, name: 'Cinder Forge', subtitle: 'Volcanic Foundry', rune: 'lava',
      shape: outline([-.42,-.5],[-.13,-.5],[-.13,-.34],[.13,-.34],[.13,-.5],[.42,-.5],[.5,-.26],[.5,.26]),
      pads: paired([.185,0],[0,.19]),
      spawnLayout: paired([.33,-.38],[.33,.38],[.42,-.13],[.42,.13]),
      pillarLayout: paired<Pillar>([.105,.11,1.25],[.105,-.11],[.31,.19,1.3],[.31,-.19,1.3]),
      crateLayout: paired([.39,0],[.065,.265],[.225,.365],[.225,-.365]),
      elevatedStructures: terraces('astral_observatory',.32,0),
      interactables: { barrels: barrels([.19,.187],[.19,-.187]) },
    },
    {
      ...district(port, 0x99cce2, 0x6395b8, 0xc0f8ff, 0x234277, 0x74ffff, 0xd0faff),
      id: 6, name: 'Frostglass Fjord', subtitle: 'Glacier Crossing', rune: 'frost',
      shape: outline([-.34,-.5],[.205,-.5],[.205,-.32],[.42,-.32],[.5,-.16],[.5,.28]),
      pads: paired([.24,.005],[0,.31]),
      spawnLayout: paired([.39,.28],[.41,-.16],[.125,.405],[.125,-.405]),
      pillarLayout: paired<Pillar>([.105,.15,1.25],[.305,-.185],[.36,.115,1.2],[.205,.275]),
      crateLayout: paired([.105,-.045],[.26,.15],[.42,0],[.026,.15]),
      elevatedStructures: terraces('harbor_watchhouse',.28,.365),
      interactables: { moats: canals(.175,-.095,2.35,.31,0x258fcd), portals: gates(.308,-.015,0xa4ffff) },
    },
    {
      ...district(keep, 0xe8b867, 0xb46835, 0xffd75b, 0x087e88, 0xffb024, 0xffebc6),
      id: 7, name: 'Jackal Vault', subtitle: 'Tomb of the Two Suns', rune: 'sand',
      shape: outline([-.28,-.5],[.28,-.5],[.5,-.16],[.5,.16]),
      pads: paired([.295,0]).concat([[0,0]]),
      spawnLayout: paired([.41,0],[.248,.347],[.248,-.347],[0,.415]),
      pillarLayout: paired<Pillar>([.16,0,1.45],[.075,.235,1.16],[.075,-.235,1.16],[.31,.19]),
      crateLayout: paired([.08,0],[.14,.38],[.14,-.38],[.325,-.125]),
      elevatedStructures: terraces('royal_pavilion',.195,.212),
      interactables: { barrels: barrels([.175,-.205],[.01,.175]), portals: gates(.016,.292,0xff9737) },
    },
    {
      ...district(forest, 0xb48077, 0x693e55, 0xffc87a, 0xc91f46, 0xff83b6, 0xffdcd0),
      id: 8, name: 'Lantern Grove', subtitle: 'The Blossom Festival', rune: 'bloom',
      shape: outline([-.5,-.28],[-.29,-.28],[-.29,-.5],[.32,-.5],[.32,-.175],[.5,-.175]),
      pads: paired([.175,-.08]),
      spawnLayout: paired([.41,.165],[.41,-.08],[.19,.398],[.19,-.398]),
      pillarLayout: paired<Pillar>([.09,.14,1.15],[.305,0,1.25],[.234,-.27],[.074,-.355]),
      crateLayout: paired([.27,.156],[.07,-.229],[.361,.05],[.16,.07]),
      elevatedStructures: terraces('ruined_chapel',.19,.266,true),
      interactables: {
        moats: canals(0,.252,2.15,.32,0x41b5a9), portals: gates(.077,0,0xff79b2),
        foliage: paired([.245,-.385],[.432,.031],[.09,.305],[.135,-.252]).map(([nx,nz]) =>
          ({ nx,nz,petalColor: new Color(0xff88cc), style: {} })),
      },
    },
    {
      ...district(port, 0x856350, 0x37435a, 0xffc355, 0xa45c25, 0xffdf7a, 0xffdfbb),
      id: 9, name: 'Brass Meridian', subtitle: 'Clockwork Viaduct', rune: 'time',
      shape: outline([-.5,-.5],[-.23,-.5],[-.23,-.225],[.23,-.225],[.23,-.5],[.5,-.5]),
      pads: paired([.265,0]).concat([[0,0]]),
      spawnLayout: paired([.418,-.39],[.418,.39],[.295,-.39],[.295,.39]),
      pillarLayout: paired<Pillar>([.12,.11],[.12,-.11],[.31,.18,1.3],[.31,-.18,1.3]),
      crateLayout: paired([.222,.114],[.222,-.114],[.43,.195],[.43,-.195]),
      elevatedStructures: terraces('harbor_watchhouse',.405,0),
      interactables: { barrels: barrels([.06,0],[.36,.33]), portals: gates(.365,-.295,0xffbc38) },
    },
    {
      ...district(voidTemple, 0x454c85, 0x384778, 0x73fbff, 0x714be2, 0x75eaff, 0xe6deff),
      id: 10, name: 'Tempest Crown', subtitle: 'Skyborne Citadel', rune: 'storm',
      shape: outline([-.24,-.5],[.24,-.5],[.24,-.345],[.5,-.345],[.5,-.1],[.36,-.1],[.36,.1],[.5,.1],[.5,.345]),
      pads: paired([.205,0],[0,.335]).concat([[0,0]]),
      spawnLayout: paired([.426,.242],[.426,-.242],[.166,.404],[.166,-.404]),
      pillarLayout: paired<Pillar>([.09,-.17,1.2],[.09,.17,1.2],[.348,.23],[.348,-.23]),
      crateLayout: paired([.274,0],[.095,.342],[.095,-.342],[.08,0]),
      elevatedStructures: terraces('astral_observatory',.245,.223),
      interactables: { portals: [...gates(.235,-.204,0x59e7ff),...gates(.025,-.16,0xeb82ff)] },
    },
  ];
}
