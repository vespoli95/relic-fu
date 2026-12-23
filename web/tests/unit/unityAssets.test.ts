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
  ElevatedStructures: unknown[]; Moats: unknown[]; Portals: unknown[];
};

const asset = (path: string) => readFileSync(resolve('../Assets/Resources', path));
const json = (path: string) => JSON.parse(asset(path).toString());
const jpeg = (path: string) => expect(asset(path).readUInt16BE(0)).toBe(0xffd8);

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
    });
  });

  it('has ten triangulated floors, working rune placements and eight distinct starts per map', () => {
    const { layouts }: { layouts: Layout[] } = json('Arenas/Layouts.json');
    expect(layouts).toHaveLength(ARENA_THEME_BLUEPRINTS.length);
    for (const bp of ARENA_THEME_BLUEPRINTS) {
      const a = layouts[bp.id - 1];
      expect(a).toMatchObject({Id: bp.id, Name: bp.name, Rune: bp.rune, Hazard: isHazard(bp.rune), Hint: runeHints[bp.rune]});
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
