import { Color } from 'three';
import type { ArenaThemeBlueprint, ElevatedStructureSpec, ElevatedStructureStyle } from './arenaThemeBlueprints';

type Point = [number, number];
type Arena = ArenaThemeBlueprint;

function terrace(name: string, style: ElevatedStructureStyle, nx: number, nz: number,
    stairsSide: ElevatedStructureSpec['stairsSide'], width = 3, depth = 2.8): ElevatedStructureSpec {
  return { name, style, nx, nz, width, depth, topY: 1.32, stairsSide,
    stairsWidth: 1.9, stairsLength: 1.8, stepCount: 5 };
}

function gate(name: string, [ax, az]: Point, [bx, bz]: Point, color: number) {
  return { ax, az, bx, bz, color: new Color(color), name };
}

function barrels(...points: Point[]) {
  return points.map(([nx, nz]) => ({ nx, nz, style: {} }));
}

function canal(name: string, nx: number, nz: number, width: number, depthFrac: number, tint: number) {
  return { nx, nz, width, depthFrac, name,
    style: { waterColor: new Color(tint), rimColor: new Color(0x82758a) } };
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
      // A single furnace gallery overlooks the dogleg between the two cutouts.
      shape: [[-.431,-.5],[-.19,-.5],[-.19,-.325],[.05,-.325],[.05,-.5],[.5,-.5],
        [.5,.116],[.408,.116],[.408,.5],[.19,.5],[.07,.368],[-.244,.5],[-.5,.26],[-.5,-.23]],
      pads: [[-.247,.067],[.196,-.121],[.043,.155],[-.039,-.135]],
      spawnLayout: [[.41,-.375],[-.285,.387],[-.345,-.397],[.292,.384],
        [.429,-.055],[-.428,.16],[.126,-.41],[-.11,.314]],
      pillarLayout: [[-.304,-.14,1.3],[.18,.103],[.25,-.323,1.22],[-.157,.24],[-.135,-.033,1.24],[.29,.01]],
      crateLayout: [[-.399,.012],[.105,-.292],[-.072,.184],[.212,.317],[.37,-.154]],
      elevatedStructures: [terrace('CastingGallery','astral_observatory',-.22,-.17,'posX',3.5)],
      interactables: { barrels: barrels([.32,-.21],[-.257,.23],[.11,.011]) },
    },
    {
      ...district(port, 0x99cce2, 0x6395b8, 0xc0f8ff, 0x234277, 0x74ffff, 0xd0faff),
      id: 6, name: 'Frostglass Fjord', subtitle: 'Glacier Crossing', rune: 'frost',
      // A long ice channel in the west and a short lateral crossing to the east.
      shape: [[-.344,-.5],[.223,-.5],[.223,-.34],[.434,-.34],[.5,-.161],[.5,.31],
        [.331,.5],[-.129,.5],[-.129,.32],[-.421,.32],[-.5,.151],[-.5,-.224]],
      pads: [[-.033,-.27],[.295,-.059],[-.306,.074],[.046,.282]],
      spawnLayout: [[-.305,-.398],[.348,.335],[.416,-.168],[-.42,.164],
        [.135,-.41],[-.413,-.142],[.43,.16],[.161,.402]],
      pillarLayout: [[.082,-.13,1.18],[-.32,-.058],[.287,.319,1.16],[-.07,.105],[.392,.015,1.2],[-.145,-.365]],
      crateLayout: [[.151,-.252],[-.247,.198],[.284,-.218],[-.068,-.069],[.414,.272]],
      elevatedStructures: [terrace('GlacierWatch','harbor_watchhouse',-.27,-.247,'posZ')],
      interactables: {
        moats: [canal('IceRun',-.176,-.051,2.55,.385,0x258fcd),canal('Inlet',.211,.145,6.3,.104,0x1685ba)],
        portals: [gate('IceGates',[-.07,-.402],[.183,.309],0xa4ffff)],
      },
    },
    {
      ...district(keep, 0xe8b867, 0xb46835, 0xffd75b, 0x087e88, 0xffb024, 0xffebc6),
      id: 7, name: 'Jackal Vault', subtitle: 'Tomb of the Two Suns', rune: 'sand',
      shape: [[-.325,-.5],[.111,-.5],[.111,-.388],[.366,-.388],[.5,-.067],
        [.401,.289],[.244,.5],[-.227,.5],[-.5,.071],[-.5,-.23]],
      pads: [[-.301,-.107],[.26,.088],[-.033,.045]],
      spawnLayout: [[.411,.014],[-.414,-.23],[.299,-.264],[-.141,.393],
        [.152,.412],[-.267,-.405],[.009,-.411],[-.341,.139]],
      pillarLayout: [[.132,.004,1.45],[-.199,.188,1.1],[.026,-.243],[-.244,-.291,1.32],
        [.284,.239],[.038,.292,1.17],[-.16,-.068]],
      crateLayout: [[.327,-.081],[-.162,-.337],[.137,.171],[-.052,.373],[-.405,-.004],[.111,-.225]],
      elevatedStructures: [
        terrace('SunAltar','royal_pavilion',.205,-.222,'posZ',3.6),
        terrace('BurialVault','royal_pavilion',-.104,-.212,'negX'),
      ],
      interactables: {
        barrels: barrels([.018,-.109],[-.243,.003]),
        portals: [gate('TombPassage',[.195,.286],[-.11,-.395],0xff9737)],
      },
    },
    {
      ...district(forest, 0xb48077, 0x693e55, 0xffc87a, 0xc91f46, 0xff83b6, 0xffdcd0),
      id: 8, name: 'Lantern Grove', subtitle: 'The Blossom Festival', rune: 'bloom',
      shape: [[-.5,-.322],[-.272,-.322],[-.272,-.5],[.356,-.5],[.356,-.096],
        [.5,-.096],[.5,.328],[.17,.328],[.17,.5],[-.335,.5],[-.335,.13],[-.5,.13]],
      pads: [[.237,-.045],[-.226,.181]],
      spawnLayout: [[.416,.211],[-.412,-.209],[-.173,.409],[.27,-.401],
        [.179,.23],[-.407,.035],[.026,.39],[-.145,-.42]],
      pillarLayout: [[-.305,-.128,1.26],[.09,.147],[.26,-.244,1.13],[-.098,.254],[.026,-.357,1.16]],
      crateLayout: [[-.17,-.252],[.147,-.039],[-.27,.03],[.264,.221],[-.071,.405]],
      elevatedStructures: [terrace('LanternStage','ruined_chapel',-.22,-.092,'posX',3.4,3.5)],
      interactables: {
        moats: [canal('LilyPond',-.037,-.208,5.65,.14,0x41b5a9),canal('KoiRun',.348,.115,2.4,.229,0x379993)],
        portals: [gate('GardenPath',[.143,-.336],[-.218,.346],0xff79b2)],
        foliage: [[.295,-.124],[-.434,-.085],[-.256,.425],[.068,.255],[.432,.041]].map(([nx,nz],i) =>
          ({ nx,nz,petalColor: new Color(i%2 ? 0xffbb77 : 0xff88cc), style: {} })),
      },
    },
    {
      ...district(port, 0x856350, 0x37435a, 0xffc355, 0xa45c25, 0xffdf7a, 0xffdfbb),
      id: 9, name: 'Brass Meridian', subtitle: 'Clockwork Viaduct', rune: 'time',
      // A narrow span joins the loading yard to an offset clock tower.
      shape: [[-.5,-.5],[-.179,-.5],[-.179,-.19],[.206,-.19],[.206,-.407],[.5,-.407],
        [.5,.344],[.38,.5],[.126,.5],[.126,.184],[-.234,.184],[-.234,.403],[-.5,.403]],
      pads: [[-.347,.072],[.016,-.036],[.269,.267]],
      spawnLayout: [[.417,-.285],[-.416,.276],[-.415,-.401],[.322,.409],
        [.42,.194],[-.253,-.392],[.17,.397],[-.441,-.081]],
      pillarLayout: [[-.226,.034,1.1],[.167,.081],[.29,-.183,1.25],[-.342,-.301],[-.069,.072],[.393,.312,1.15]],
      crateLayout: [[-.116,-.092],[.247,.135],[-.277,-.209],[.324,-.302],[-.31,.273]],
      elevatedStructures: [
        terrace('WestDepot','harbor_watchhouse',-.359,-.104,'posX'),
        terrace('ClockTower','harbor_watchhouse',.393,.017,'negZ',3.3,3.4),
      ],
      interactables: {
        barrels: barrels([.114,-.072],[-.416,-.226]),
        portals: [gate('Express',[-.232,-.282],[.174,.264],0xffbc38)],
      },
    },
    {
      ...district(voidTemple, 0x454c85, 0x384778, 0x73fbff, 0x714be2, 0x75eaff, 0xe6deff),
      id: 10, name: 'Tempest Crown', subtitle: 'Skyborne Citadel', rune: 'storm',
      shape: [[-.211,-.5],[.29,-.5],[.29,-.245],[.5,-.245],[.5,.217],[.331,.217],
        [.331,.438],[.088,.438],[.088,.5],[-.316,.5],[-.316,.154],[-.5,.154],[-.5,-.231],[-.333,-.366],[-.175,-.366]],
      pads: [[-.31,-.085],[.123,-.303],[.325,.059],[-.12,.316],[0,0]],
      spawnLayout: [[.416,-.147],[-.24,.399],[-.412,.015],[.247,.312],
        [-.1,-.412],[.208,-.393],[.424,.095],[-.014,.402]],
      pillarLayout: [[-.144,-.145,1.27],[.177,.174],[-.235,.077],[.24,-.117,1.18],
        [.012,-.279],[-.004,.278,1.22]],
      crateLayout: [[-.254,.258],[.138,-.133],[-.336,-.256],[.136,.336],[-.076,.126]],
      elevatedStructures: [terrace('StormSpire','astral_observatory',-.206,-.27,'posX')],
      interactables: {
        portals: [gate('SkyGates',[-.396,-.123],[.223,.038],0x59e7ff),
          gate('CloudGates',[.015,-.418],[-.202,.195],0xeb82ff)],
      },
    },
  ];
}
