import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { ClassId, type GameConfigData } from '../../src/config/types';
import { ARENA_THEME_BLUEPRINTS } from '../../src/arena/arenaThemeBlueprints';
import { runeHints, isHazard } from '../../src/arena/arenaRunes';
import { clips } from '../../src/audio/soundClips';

type Point = { x: number; y: number };
type Layout = {
  Id: number; Name: string;
  Pads: Point[]; SpawnLayout: Point[]; Polygon: Point[]; Triangles: number[];
  PillarLayout: Point[]; CrateLayout: Point[];
  ElevatedStructures: unknown[]; Moats: { Name: string }[]; Portals: { Name: string }[];
  HasCenterWell: boolean;
  Foliage: unknown[]; Barrels: unknown[];
};

const asset = (path: string) => readFileSync(resolve('../Assets/Resources', path));
const json = (path: string) => JSON.parse(asset(path).toString());
const jpeg = (path: string) => expect(asset(path).readUInt16BE(0)).toBe(0xffd8);

type Scene = {
  meshes: number;
  motions: { name: string; count: number; offset: number }[];
  paints: { kind: string; texture: string }[];
  nodes: { name: string; parent: number; mesh: number; paint: number; start: number; frames: number[] }[];
};

function scene(name: string) {
  const bytes = gunzipSync(asset('Scenery/' + name + '.bytes'));
  expect(bytes.toString('ascii', 0, 4)).toBe('RF01');
  let cursor = 8 + bytes.readUInt32LE(4);
  const data: Scene = JSON.parse(bytes.toString('utf8', 8, cursor));
  for (let i = 0; i < data.meshes; i++) {
    const vertices = bytes.readUInt32LE(cursor);
    const indices = bytes.readUInt32LE(cursor + 4);
    expect(vertices).toBeGreaterThan(0);
    expect(indices % 3).toBe(0);
    cursor += 8 + 44 * vertices;
    for (let j = 0; j < indices; j++, cursor += 4) {
      if (bytes.readUInt32LE(cursor) >= vertices) throw Error(name + ' has an invalid triangle');
    }
  }
  expect(cursor).toBe(bytes.length);
  expect(data.nodes.every(n => n.mesh === -1 || (n.mesh >= 0 && n.mesh < data.meshes && !!data.paints[n.paint]))).toBe(true);
  return data;
}

describe('Unity resource pack', () => {
  it('ships matching rules and complete articulated meshes in ClassId order', () => {
    const cfg: GameConfigData = json('../StreamingAssets/game_config.json');
    expect(cfg).toEqual(JSON.parse(readFileSync('public/game_config.json', 'utf8')));
    Object.values(cfg.classes).forEach(({displayName: name}, index) => {
      expect(ClassId[index]).toBe(name);
      jpeg('Media/' + name.toLowerCase() + '.jpg');
      const mesh = asset('Fighters/' + name + '.bytes');
      let cursor = 6; // muzzle
      const joints = name === 'Ranger' ? 6 : 5;
      for (let i = 0; i < joints; i++) {
        const triangles = mesh.readUInt16LE(cursor + 6);
        expect(triangles).toBeGreaterThan(0);
        cursor += 8 + 21 * triangles;
      }
      expect(cursor).toBe(mesh.length);
      for (const suffix of ['', 'Small'])
        expect(asset('Scenery/Hud/' + name + suffix + '.png').toString('ascii',1,4)).toBe('PNG');
    });
  });

  it('ships the lobby menus at full size with their import settings', () => {
    for (const name of ['Lobby', 'Arenas', 'ArenasSelected', 'Phones', 'Settings']) {
      jpeg('Scenery/Menus/' + name + '.jpg');
      expect(asset('Scenery/Menus/' + name + '.jpg.meta').toString()).toContain('maxTextureSize: 4096');
    }
    // Every piece named by the Unity menus needs matching art.
    const code = ['PartyMenus', 'ConfigSliderDrawer'].map(n => asset('../Scripts/UI/' + n + '.cs').toString()).join();
    const pieces = [...code.matchAll(/(?:Piece\(|Pill\(|"Wood", |MenuButton\(new Rect\([^"]*\),)"(\w+)"/g)].map(m => m[1]);
    expect(pieces.length).toBeGreaterThan(20);
    for (const name of new Set(pieces.filter(n => n !== 'Row')))
      expect(asset('Scenery/Menus/' + name + '.png').toString('ascii', 1, 4), name).toBe('PNG');
    for (let id = 0; id < 8; id++)
      expect(asset('Scenery/Menus/Row' + ClassId[id] + '.png').toString('ascii', 1, 4)).toBe('PNG');
  });

  it('pairs match rigs with complete animation tracks, weapon tips and ink outlines', () => {
    for (let id = 0; id < 8; id++) {
      const { motions, nodes } = scene('Rigs/' + id);
      const names = motions.map(m => m.name);
      const count = motions.reduce((length, m) => {
        expect(m.offset).toBe(length);
        return length + m.count;
      }, 0);
      for (const key of ['Idle','Dash','Run','Swim','Float','Jump0','Jump1','Jump2','Cast','Attack1','Attack-1'])
        expect(names).toContain(key);
      if (id === ClassId.Ranger) expect(names).toContain('Draw');
      if (id === ClassId.Bandit) expect(names).toContain('Ambush');
      expect(nodes.filter(n => n.mesh === -1)).toHaveLength(1);
      expect(nodes.some(n => n.name.endsWith('_Outline'))).toBe(true);
      nodes.forEach((n, i) => {
        if (n.start === i) {
          expect(n.frames).toHaveLength(10 * count);
          expect(n.frames.every(Number.isFinite)).toBe(true);
        } else {
          expect(n.name).toBe(nodes[n.start].name + '_Outline');
          expect(n.start).toBeLessThan(i);
        }
      });
    }
  });

  it('binds every interactive object to the corresponding exported mesh hierarchy', () => {
    const { layouts }: { layouts: Layout[] } = json('Arenas/Layouts.json');
    for (const a of layouts) {
      const {nodes, paints} = scene(String(a.Id));
      expect(nodes.every((n,i) => n.parent >= -1 && n.parent < i)).toBe(true);
      const find = (name: string, parent = -1) => {
        const i = nodes.findIndex(n => n.parent === parent && n.name === name);
        expect(i, a.Name + ' / ' + name).toBeGreaterThanOrEqual(0);
        return i;
      };
      a.PillarLayout.forEach((_,i) => find('RunePillar_' + i));
      a.CrateLayout.forEach((_,i) => find('Crate_' + i));
      a.Foliage.forEach((_,i) => find('Sway', find('ArenaFoliage_' + i)));
      a.Barrels.forEach((_,i) => {
        const root = find('AlchemistBarrel_' + i);
        find('Warning',root);
        find('Spark',find('Body',root));
      });
      for (const m of a.Moats) find('MoatWater',find(m.Name));
      for (const p of a.Portals) { find(p.Name + '_A'); find(p.Name + '_B'); }
      if (a.HasCenterWell)
        for (const child of ['Crystal','Water','Charge']) find(child,find('SunstoneFountain'));
      for (const mat of paints) {
        expect(['Surface','Water','Portal']).toContain(mat.kind);
        if (mat.texture && !mat.texture.startsWith('Floor')) jpeg('Scenery/' + mat.texture + '.jpg');
      }
    }
  });

  it('includes finite position, rotation, scale and opacity tracks for each combat clip', () => {
    for (const id of [0,1,2,3,4,5,6,7,'Slam','Volley','Slash']) {
      const { nodes } = scene('Effects/' + id);
      expect(nodes.length).toBeGreaterThan(0);
      expect(nodes.every(n => n.frames.length >= 11 && n.frames.length % 11 === 0 && n.frames.every(Number.isFinite))).toBe(true);
    }
  });

  it('has ten triangulated floors, working rune placements and eight distinct starts per map', () => {
    const { layouts }: { layouts: Layout[] } = json('Arenas/Layouts.json');
    expect(layouts).toHaveLength(ARENA_THEME_BLUEPRINTS.length);
    for (const bp of ARENA_THEME_BLUEPRINTS) {
      const a = layouts[bp.id - 1];
      expect(a).toMatchObject({Id: bp.id, Name: bp.name, Rune: bp.rune, Hazard: isHazard(bp.rune), Hint: runeHints[bp.rune]});
      expect(a).toMatchObject({Atmosphere: { SkyColor: bp.atmosphere.skyColor, FogColor: bp.atmosphere.fogColor }});
      bp.interactables.foliage?.forEach(({ petalColor, style }, i) => {
        if (!('isColor' in petalColor)) expect(a.Foliage[i]).toMatchObject({ PetalColor: petalColor });
        if (style.leafDarkColor) expect(a.Foliage[i]).toMatchObject({
          Style: { LeafDarkColor: style.leafDarkColor, LeafBrightColor: style.leafBrightColor,
            ShapeStyle: ['flower_bush', 'sea_reeds', 'crystal_fern', 'autumn_bramble'].indexOf(style.shapeStyle!) },
        });
      });
      bp.interactables.barrels?.forEach(({ style }, i) => {
        if (style.bodyColor) expect(a.Barrels[i]).toMatchObject({
          Style: { BodyColor: style.bodyColor, SourceLabel: style.sourceLabel, ShapeStyle: style.shapeStyle === 'spore_pod' ? 1 : 0 },
        });
      });
      jpeg('Arenas/' + a.Id + '.jpg');
      jpeg('Media/' + a.Id + '.jpg');
      expect(a.Pads).toHaveLength(bp.pads.length);
      expect(a.SpawnLayout).toHaveLength(8);
      expect(new Set(a.SpawnLayout.map(p => JSON.stringify(p))).size).toBe(8);
      expect(a.PillarLayout).toEqual(bp.pillarLayout.map(([x,y]) => ({x,y})));
      expect(a.CrateLayout).toEqual(bp.crateLayout.map(([x,y]) => ({x,y})));
      expect(a.ElevatedStructures).toHaveLength(bp.elevatedStructures.length);
      expect(a.Moats).toHaveLength(bp.interactables.moats?.length ?? 0);
      expect(a.Portals).toHaveLength(bp.interactables.portals?.length ?? 0);
      const cross = (a: Point, b: Point, p: Point) => (b.y - a.y) * (p.x - a.x) - (b.x - a.x) * (p.y - a.y);
      const triangles = [];
      for (let i = 0; i < a.Triangles.length; i += 3) {
        const [p, q, r] = a.Triangles.slice(i, i + 3).map(j => a.Polygon[j]);
        expect(cross(p, q, r)).toBeGreaterThan(0);
        triangles.push([p,q,r]);
      }
      for (const point of [...a.Pads, ...a.SpawnLayout]) {
        expect(triangles.some(([p,q,r]) => cross(p,q,point) >= -1e-6 &&
          cross(q,r,point) >= -1e-6 && cross(r,p,point) >= -1e-6), a.Name).toBe(true);
      }
    }
  });

  it('pairs the combat audio with its matching cue table and embeds the offline controller', () => {
    expect(asset('Media/combat.mp3').equals(readFileSync('src/audio/combat.mp3'))).toBe(true);
    expect(json('Media/Clips.json').cues).toEqual(Object.entries(clips).flatMap(([name, regions]) =>
      regions.map(([ms, length]) => ({ name, ms, length }))));
    for (const page of ['Controller', 'Bridge']) {
      const html = gunzipSync(asset(page + '.bytes')).toString();
      expect(html).toContain('/ws-relay?room=');
      expect(html).not.toMatch(/<script[^>]+ src=/);
      expect(html.includes('/assets/')).toBe(false);
    }
  });
});
