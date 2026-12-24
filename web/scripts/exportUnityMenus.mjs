// Render the web lobby, arena picker, phone room and settings without their text
// and controls. Unity draws those live over the art in PartyMenus.cs.
import { mkdir, readFile, readdir, rm, writeFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';

const root = fileURLToPath(new URL('../', import.meta.url));
const out = new URL('../../Assets/Resources/Scenery/Menus/', import.meta.url);
await mkdir(out, { recursive: true });
for (const file of await readdir(out))
  if (/\.(png|jpg)$/.test(file)) await rm(new URL(file, out));

// Reuse the HUD import settings. The screens are wider than Unity's 2048px default,
// so they need a larger limit. Stable ids keep references intact across exports.
const template = await readFile(new URL('../Hud/Button.png.meta', out), 'utf8');
async function save(file, bytes) {
  await writeFile(new URL(file, out), bytes);
  const guid = createHash('md5').update('relic-fu/Menus/' + file).digest('hex');
  let meta = template.replace(/^guid: .*$/m, 'guid: ' + guid)
    .replace(/wrap([UVW]): 0/g, 'wrap$1: 1');
  if (file.endsWith('.jpg')) {
    meta = meta.replace(/maxTextureSize: 2048/g, 'maxTextureSize: 4096')
      .replace(/textureCompression: 0/g, 'textureCompression: 2');
  }
  await writeFile(new URL(file + '.meta', out), meta);
}

const server = await createServer({ root, server: { host: '127.0.0.1', port: 0, hmr: false } });
let browser;
try {
  await server.listen();
  const url = server.resolvedUrls.local[0];
  browser = await chromium.launch({ channel: process.env.CHROME_CHANNEL || undefined,
    args: ['--enable-unsafe-swiftshader'] });

  // Full screens come from the running game at Unity's 1280x720 reference size.
  const game = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 2 });
  await game.goto(url);
  await game.waitForSelector('.lobby-screen');
  await game.evaluate(async () => {
    const { MatchManager } = await import('/src/core/matchManager.ts');
    window.match = MatchManager;
    await document.fonts.ready;
  });
  await game.addStyleTag({ content: `
    *, *::first-letter { color: transparent !important; text-shadow: none !important;
      transition: none !important; animation: none !important }
    #game-canvas, #floating-text-root, #fps-counter, .portrait-canvas, .phone-ip-row, .phone-qr-warn,
    .roster-list { display: none !important }
    .lobby-top-actions, .lobby-rules-strip > *, .champ-picker-bar, .spotlight-body, .roster-head-actions,
    .lobby-controls-strip, .lobby-footer-actions, .phone-qr-modal .rf-btn, .phone-qr-img, .phone-qr-right,
    .arena-picker .rf-btn, .sliders-presets, .sliders-tabs, .sliders-scroll > *, .sliders-footer > *
      { visibility: hidden !important }
    .phone-qr-body { min-height: 409px }
  ` });
  const screen = async name => {
    await game.waitForTimeout(700);
    await save(name + '.jpg', await game.screenshot({ type: 'jpeg', quality: 93, timeout: 90000 }));
  };
  await screen('Lobby');

  await game.evaluate(() => document.querySelectorAll('.lobby-rule-pill')[1].click());
  await game.waitForSelector('.arena-picker img');
  await game.evaluate(() => Promise.all([...document.querySelectorAll('.arena-picker img')].map(i => i.decode())));
  await game.evaluate(() => {
    document.activeElement?.blur();
    document.querySelectorAll('.arena-picker [aria-pressed]').forEach(b => b.removeAttribute('aria-pressed'));
  });
  await screen('Arenas');
  await game.evaluate(() => document.querySelectorAll('.arena-options button')
    .forEach(b => b.setAttribute('aria-pressed', 'true')));
  await screen('ArenasSelected');
  await game.evaluate(() => document.querySelector('.arena-picker').close());

  await game.evaluate(() => document.querySelector('.phone-qr-trigger-btn').click());
  await game.waitForSelector('.phone-qr-img', { state: 'attached' });
  await screen('Phones');
  await game.evaluate(() => [...document.querySelectorAll('.phone-qr-footer-btns .rf-btn')][1].click());

  await game.evaluate(() => match.setTuningMenuOpen(true));
  await game.waitForSelector('.sliders-panel');
  await screen('Settings');
  await game.close();

  // Movable pieces use the stylesheet on an empty page, with the same 16px
  // transparent margin as the match HUD frames.
  const page = await browser.newPage({ deviceScaleFactor: 2 });
  await page.goto(url + 'game_config.json');
  await page.evaluate(async () => {
    await import('/src/ui/manuscript.css');
    await import('/src/styles.css');
    document.body.replaceChildren(document.createElement('div'));
  });
  await page.addStyleTag({ content: `
    html, body { background: transparent !important }
    body > div { box-sizing: border-box; display: block !important; position: absolute !important;
      left: 32px !important; top: 32px !important; transform: none !important; margin: 0 !important;
      min-height: 0 !important; padding: 0 !important; transition: none !important }
  ` });
  async function piece(name, cls, width, height, { card = '', css = '' } = {}) {
    await page.evaluate(async ({ cls, width, height, card, css }) => {
      const el = document.querySelector('body > div');
      el.className = cls;
      el.dataset.cardClass = card;
      el.style.cssText = `width:${width}px;height:${height}px;${css}`;
      const sources = [...getComputedStyle(el).backgroundImage.matchAll(/url\("([^"]+)"\)/g)];
      await Promise.all(sources.map(([, src]) => {
        const img = new Image();
        img.src = src;
        return img.decode();
      }));
    }, { cls, width, height, card, css });
    await save(name + '.png', await page.screenshot({ omitBackground: true,
      clip: { x: 16, y: 16, width: width + 32, height: height + 32 } }));
  }
  await piece('Wood', 'rf-btn', 144, 28);
  await piece('Phone', 'rf-btn phone-qr-trigger-btn', 144, 28);
  await piece('PhoneLive', 'rf-btn phone-qr-trigger-btn live', 144, 28);
  await piece('Wax', 'rf-btn rf-btn-accent', 550, 28);
  await piece('Rule', 'rf-btn lobby-rule-pill', 160, 28);
  await piece('Crest', 'champ-crest-btn', 168, 30);
  await piece('CrestActive', 'champ-crest-btn active', 168, 30);
  await piece('Shield', 'champ-crest-dot', 10, 13, { css: 'background:#fff' });
  await piece('Portrait', 'spotlight-portrait-pane', 264, 385,
    { css: '--card-landscape:linear-gradient(#0000,#0000);background-color:transparent!important' });
  await piece('Badge', 'spotlight-editing-pill', 256, 27);
  await piece('Melee', 'spotlight-arch-pill melee', 256, 30);
  await piece('Ranged', 'spotlight-arch-pill ranged', 256, 30);
  await piece('Flourish', '', 180, 12, { css: 'background:var(--flourish) center/contain no-repeat' });
  await piece('Stats', 'codex-stats-strip', 409, 48);
  await piece('Skill', 'codex-skill-card', 409, 79);
  await piece('Signature', 'codex-skill-card signature', 409, 79);
  await piece('Key', '', 45, 21,
    { css: 'border-radius:2px;background:linear-gradient(#ead5a8,#c9a66b);border:1px solid #785224' });
  await piece('Bot', 'rf-btn roster-pill-btn bot', 52, 17);
  await piece('Human', 'rf-btn roster-pill-btn human', 52, 17);
  await piece('Sun', 'rf-btn roster-pill-btn sun', 52, 17);
  await piece('Moon', 'rf-btn roster-pill-btn moon', 52, 17);
  await piece('Kick', 'rf-btn roster-pill-btn kick', 21, 17);
  await piece('Arrow', 'rf-btn roster-arrow-btn', 26, 19);
  await piece('Tab', 'rf-btn sliders-tab', 155, 28);
  await piece('TabActive', 'rf-btn sliders-tab active', 155, 28);
  await piece('Category', 'sliders-cat-header', 962, 27);
  await piece('On', 'rf-btn sliders-toggle on', 87, 28);
  await piece('Stud', '', 14, 14, { css: 'box-sizing:border-box;border:1px solid #4a2614;' +
    'background:radial-gradient(circle,#762210 28%,#edbc68 35%,#af7630 65%,#523012);' +
    'box-shadow:1px 1px 2px #4c240bad;rotate:45deg' });
  await piece('RowOpen', 'roster-row open', 448, 42);
  await piece('Seat', 'phone-slot-cell occupied', 271, 33);
  await piece('SeatOpen', 'phone-slot-cell open', 271, 33);
  for (const name of ['Templar', 'Ranger', 'Necromancer', 'Pyromancer', 'Bandit', 'Warlord', 'Witch', 'Priest'])
    await piece('Row' + name, 'roster-row joined', 448, 45, { card: name });
} finally {
  await browser?.close();
  await server.close();
}
