// Render the web HUD's empty frames. Text, bars and controls stay live in Unity.
import { mkdir, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright';
import { createServer } from 'vite';

const root = fileURLToPath(new URL('../', import.meta.url));
const out = new URL('../../Assets/Resources/Scenery/Hud/', import.meta.url);
await mkdir(out, { recursive: true });
const server = await createServer({root, server: {host: '127.0.0.1', port: 0, hmr: false}});
let browser;
try {
  await server.listen();
  browser = await chromium.launch({channel: process.env.CHROME_CHANNEL || undefined});
  const page = await browser.newPage({deviceScaleFactor: 2});
  await page.goto(server.resolvedUrls.local[0] + 'game_config.json');
  await page.evaluate(async () => {
    await import('/src/ui/manuscript.css');
    await import('/src/styles.css');
    document.body.replaceChildren(document.createElement('div'));
  });
  await page.addStyleTag({content: `
    html, body {background: transparent !important}
    body > div {display:block !important;position:absolute !important;left:32px !important;
      top:32px !important;bottom:auto !important;transform:none !important;margin:0 !important;}
  `});
  async function frame(name, cls, width, height, card = '') {
    await page.evaluate(async ({cls,width,height,card}) => {
      const el = document.querySelector('body > div');
      el.className = cls;
      el.dataset.cardClass = card;
      el.style.width = width+'px';
      el.style.height = height+'px';
      const sources = [...getComputedStyle(el).backgroundImage.matchAll(/url\("([^"]+)"\)/g)];
      await Promise.all(sources.map(([,url]) => {
        const img = new Image();
        img.src = url;
        return img.decode();
      }));
    }, {cls,width,height,card});
    const png = await page.screenshot({omitBackground:true, clip:{x:16,y:16,width:width+32,height:height+32}});
    await writeFile(new URL(name+'.png',out), png);
  }
  await frame('Scroll','hud-status-banner',540,78);
  await frame('Clock','hud-timer-box',222,48);
  await frame('Button','rf-btn',108,28);
  await frame('Accent','rf-btn rf-btn-accent',210,44);
  await frame('Dock','hud-action-dock',860,95);
  await frame('Paper','matchover-card',904,594);
  for (const name of ['Templar','Ranger','Necromancer','Pyromancer','Bandit','Warlord','Witch','Priest']) {
    await frame(name,'hud-fighter-card',185,68,name);
    await frame(name+'Small','hud-fighter-card',120,72,name);
  }
} finally {
  await browser?.close();
  await server.close();
}
