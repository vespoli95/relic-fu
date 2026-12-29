// Run from web/. Bake the resolved playfields, including safe spawn positions,
// rune placements and floor artwork, using the same builder as the game.
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';

const out = new URL('../../Assets/Resources/Arenas/', import.meta.url);
await mkdir(out, { recursive: true });
const server = await createServer({
  root: fileURLToPath(new URL('../', import.meta.url)),
  server: { host: '127.0.0.1', port: 0, hmr: false },
});
let browser;
try {
  await server.listen();
  browser = await chromium.launch({channel:process.env.CHROME_CHANNEL || undefined});
  const page = await browser.newPage();
  await page.goto(server.resolvedUrls.local[0] + 'game_config.json');
  const arenas = await page.evaluate(async () => {
    const { Color, Scene, ShapeUtils, Vector2 } = await import('/node_modules/three/build/three.module.js');
    const { ArenaBuilder: builder } = await import('/src/arena/arenaBuilder.ts');
    const { ARENA_THEME_BLUEPRINTS } = await import('/src/arena/arenaThemeBlueprints.ts');
    const { runeColors, runeHints, isHazard } = await import('/src/arena/arenaRunes.ts');
    const { ConfigManager } = await import('/src/config/configManager.ts');
    const { weatheringReady } = await import('/src/core/weathering.ts');
    await weatheringReady;
    const cfg = ConfigManager.current.arena;
    Object.assign(cfg, (await (await fetch('/game_config.json')).json()).arena);
    const { arenaWidth: w, arenaDepth: d } = cfg;
    const vec = ([x, y]) => ({ x, y });
    const normalized = ({ x, z }) => vec([x / w, z / d]);
    const round = x => Math.round(x * 1e6) / 1e6;
    const color = c => {
      // Original layouts use plain RGBA objects. Three only accepts Color instances or hex here.
      if (typeof c === 'object' && !c.isColor) return c;
      const { r, g, b } = new Color(c).convertLinearToSRGB();
      return { r: round(r), g: round(g), b: round(b), a: 1 };
    };
    const fields = src => Object.fromEntries(Object.entries(src).map(([k,v]) =>
      [k[0].toUpperCase() + k.slice(1), v?.isColor ? color(v) : v]));
    const styles = ['sunstone_column','sea_bastion_pier','crystal_obelisk','mossy_monolith'];
    builder.attachScene(new Scene());
    return ARENA_THEME_BLUEPRINTS.map(bp => {
      builder.buildArena(bp.id);
      const style = styles.indexOf(bp.pillarStyle);
      const at = bp.atmosphere, inter = bp.interactables;
      const poly = builder.arenaPolygon;
      const triangles = ShapeUtils.triangulateShape(poly.map(p => new Vector2(...p)), []).flatMap(t => t.reverse());
      const pads = builder.runes.map(r => normalized(r.center));
      if (style < 0 || builder.spawnPoints.length !== 8 || !pads.length || !triangles.length) throw Error(bp.name);
      return {
        image: builder.floorMaterial.map.image.toDataURL('image/jpeg', .97),
        Id: bp.id, Name: bp.name, Subtitle: bp.subtitle,
        Rune: bp.rune, Hint: runeHints[bp.rune], RuneColor: color(runeColors[bp.rune]), Hazard: isHazard(bp.rune),
        Pads: pads, SpawnLayout: builder.spawnPoints.map(normalized),
        Polygon: poly.map(([x,z]) => normalized({x,z})), Triangles: triangles,
        UvScale: vec([w/(w+2),d/(d+2)]),
        SurroundStyle: style, WallStyle: style, BannerStyle: style, PillarStyle: style,
        PillarDelta: bp.pillarDelta, PillarLayout: bp.pillarLayout.map(vec),
        PillarScale: bp.pillarLayout.map(p => p[2] ?? 1), CrateLayout: bp.crateLayout.map(vec),
        CrateStyle: fields(bp.crateStyle), MoteCount: bp.moteCount, MoteScale: bp.moteScale,
        Palette: fields(bp.palette),
        Atmosphere: { SkyColor: color(at.skyColor), HasFog: !!at.fogColor, FogColor: color(at.fogColor ?? 0),
          FogDensity: at.fogDensity, SunColor: color(at.sunColor), SunIntensity: at.sunIntensity,
          AmbientColor: color(at.ambientColor) },
        ElevatedStructures: bp.elevatedStructures.map(s => ({ ...fields(s),
          Style: ['royal_pavilion','harbor_watchhouse','astral_observatory','ruined_chapel'].indexOf(s.style),
          StairsSide: ['posX','negX','posZ','negZ'].indexOf(s.stairsSide) })),
        HasCenterWell: !!inter.centerWell,
        CenterWellStyle: fields(inter.centerWell ?? {}),
        Moats: (inter.moats ?? []).map(m => ({ ...fields(m), Style: fields(m.style) })),
        Portals: (inter.portals ?? []).map(fields),
        Barrels: (inter.barrels ?? []).map(b => ({ Nx:b.nx, Nz:b.nz,
          Style: b.style?.bodyColor && { ...fields(b.style), ShapeStyle: b.style.shapeStyle === 'spore_pod' ? 1 : 0 } })),
        Foliage: (inter.foliage ?? []).map(f => ({ Nx:f.nx, Nz:f.nz, PetalColor:color(f.petalColor),
          Style: f.style?.leafDarkColor && { ...fields(f.style),
            ShapeStyle: ['flower_bush','sea_reeds','crystal_fern','autumn_bramble'].indexOf(f.style.shapeStyle) } })),
      };
    });
  });
  const layouts = [];
  for (const { image, ...layout } of arenas) {
    await writeFile(new URL(layout.Id + '.jpg', out), Buffer.from(image.split(',')[1], 'base64'));
    console.log(layout.Name, layout.Pads.length, 'runes');
    layouts.push(layout);
  }
  await writeFile(new URL('Layouts.json', out), JSON.stringify({ layouts }, null, 2) + '\n');
} finally {
  await browser?.close();
  await server.close();
}
