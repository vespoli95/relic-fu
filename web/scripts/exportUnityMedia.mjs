// Convert the existing WebP artwork into Unity-importable JPG, and pair the
// original sound bank with a JsonUtility-compatible cue sheet.
import { copyFile, mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';
const out = new URL('../../Assets/Resources/Media/', import.meta.url);
await mkdir(out, { recursive: true });
const server = await createServer({
  root: fileURLToPath(new URL('../', import.meta.url)),
  server: { host: '127.0.0.1', port: 0, hmr: false },
});
let browser;
try {
  await server.listen();
  browser = await chromium.launch();
  const page = await browser.newPage();
  await page.goto(server.resolvedUrls.local[0] + 'game_config.json');
  const cues = await page.evaluate(async () => {
    const { clips } = await import('/src/audio/soundClips.ts');
    return Object.entries(clips).flatMap(([name, variants]) => variants.map(([ms, length]) => ({name, ms, length})));
  });
  await copyFile(new URL('../src/audio/combat.mp3', import.meta.url), new URL('combat.mp3', out));
  await writeFile(new URL('Clips.json', out), JSON.stringify({cues}, null, 2)+'\n');
  const cfg = JSON.parse(await page.locator('body').innerText());
  const assets = ['citadel', ...Object.keys(cfg.classes).map(n => 'cards/' + n)];
  const arenas = await page.evaluate(async () =>
    (await import('/src/arena/arenaThemeBlueprints.ts')).ARENA_THEME_BLUEPRINTS.map(a => 'arenas/' + a.id));
  for (const name of [...assets, ...arenas]) {
    const base64 = await page.evaluate(async name => {
      const image = new Image();
      image.src = (name.startsWith('arenas/') ? '/' : '/src/art/') + name + '.webp';
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = image.width;
      canvas.height = image.height;
      canvas.getContext('2d').drawImage(image, 0, 0);
      return canvas.toDataURL('image/jpeg', .94).split(',')[1];
    }, name);
    await writeFile(new URL(name.split('/').pop()+'.jpg', out), Buffer.from(base64,'base64'));
  }
} finally {
  await browser?.close();
  await server.close();
}
