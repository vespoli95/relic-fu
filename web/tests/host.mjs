import { chromium } from 'playwright';
import { createServer } from 'vite';
import { fileURLToPath } from 'node:url';

export async function playtest(run) {
  const server = await createServer({
    root: fileURLToPath(new URL('../', import.meta.url)),
    server: { host: '127.0.0.1', port: 0, hmr: false },
    logLevel: 'error',
  });
  let browser;
  try {
    await server.listen();
    browser = await chromium.launch({ args: ['--enable-unsafe-swiftshader'] });
    const host = await browser.newPage({ viewport: { width: 1024, height: 600 } });
    host.on('pageerror', error => console.error(error));
    const base = server.resolvedUrls.local[0];
    await host.goto(base + 'game_config.json');
    await host.evaluate(async () => {
      const { Scene } = await import('/node_modules/three/build/three.module.js');
      const { ConfigManager } = await import('/src/config/configManager.ts');
      const { MatchManager } = await import('/src/core/matchManager.ts');
      const { ArenaBuilder } = await import('/src/arena/arenaBuilder.ts');
      const { VisualFactory } = await import('/src/core/visualFactory.ts');
      const { PhoneRoomHost } = await import('/src/net/phoneRoomHost.ts');
      const { CombatProjectile } = await import('/src/combat/combatProjectile.ts');
      const cfg = await ConfigManager.init();
      const scene = new Scene();
      ArenaBuilder.attachScene(scene);
      VisualFactory.attachScene(scene);
      MatchManager.init(scene);
      PhoneRoomHost.init();
      // Manual simulation clock so slow CI rendering can't change packet timing.
      function tick(count = 1) {
        for (let i = 0; i < count; i++) {
          MatchManager.update(1 / 60);
          PhoneRoomHost.update(1 / 60);
        }
      }
      Object.assign(window, { match: MatchManager, room: PhoneRoomHost, cfg, tick,
        arena: ArenaBuilder, projectiles: CombatProjectile });
    });
    await run({ host, browser, base });
  } finally {
    await browser?.close();
    await server.close();
  }
}
