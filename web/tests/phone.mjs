import assert from 'node:assert/strict';
import { devices, firefox, webkit } from 'playwright';
import { playtest } from './host.mjs';

const profiles = ['Pixel 7', 'Galaxy S24', 'Galaxy A55', 'Moto G4', 'iPhone SE',
  'iPhone 13 Mini', 'iPhone 15 Pro Max', 'Pixel 5'];
const classes = [1, 0, 2, 3, 4, 0, 1, 4];
const errors = [];
const snapshots = process.env.SCREENSHOTS;
async function capture(page, name) {
  if (snapshots) await page.screenshot({ path: snapshots + '/' + name + '.png', scale: 'css' });
}

async function multiTouch(page) {
  const cdp = await page.context().newCDPSession(page);
  const point = async (selector, id) => {
    const rect = await page.locator(selector).boundingBox();
    return { id, x: rect.x + rect.width / 2, y: rect.y + rect.height / 2 };
  };
  const stick = await point('.ctrl-stick-zone', 1);
  const attack = await point('.ctrl-btn-attack', 2);
  // Touch down off-center. A vertical flick should stay vertical.
  attack.x += 24;
  const touch = (type, ...touchPoints) => cdp.send('Input.dispatchTouchEvent', { type, touchPoints });
  await touch('touchStart', stick);
  stick.x -= 58;
  await touch('touchMove', stick);
  await touch('touchStart', stick, attack);
  attack.y -= 48;
  await touch('touchMove', stick, attack);
  return {
    liftAttack: () => touch('touchEnd', { ...attack }),
    release: () => touch('touchEnd'),
  };
}

await playtest(async ({ browser, base, host }) => {
  const engines = [browser];
  const transport = process.env.P2P ? 'webrtc' : 'ws';
  try {
    if (!process.env.CHROMIUM_ONLY) {
      engines.push(await webkit.launch());
      engines.push(await firefox.launch());
    }
    const maxAngleError = await host.evaluate(async () => {
      const { Vector3, PerspectiveCamera } = await import('/node_modules/three/build/three.module.js');
      const { CameraRig } = await import('/src/core/cameraRig.ts');
      const rig = new CameraRig.constructor();
      const camera = new PerspectiveCamera(42, 16 / 9);
      rig.attach(camera);
      let worst = 0;
      for (const tilt of [35, 58, 80]) {
        cfg.arena.cameraTiltDegrees = tilt;
        rig.update(1);
        camera.updateMatrixWorld();
        for (const x of [-15, 0, 15]) for (const z of [-8, 0, 8]) {
          const start = new Vector3(x, 0, z);
          for (let i = 0; i < 16; i++) {
            const angle = i * Math.PI / 8;
            const dir = new Vector3();
            rig.groundDirection(start, Math.cos(angle), Math.sin(angle), dir);
            const projected = dir.add(start).project(camera).sub(start.clone().project(camera));
            const error = Math.atan2(-projected.y, projected.x * camera.aspect) - angle;
            worst = Math.max(worst, Math.abs(Math.atan2(Math.sin(error), Math.cos(error))));
          }
        }
      }
      cfg.arena.cameraTiltDegrees = 58;
      return worst;
    });
    assert.ok(maxAngleError < 1e-6, 'Projected thumb angle is off by ' + maxAngleError);
    const url = await host.evaluate(async transport => {
      await room.openRoom(transport);
      if (room.status !== 'open' || !room.qrDataUrl) throw Error(room.statusMessage);
      cfg.match.pointsToWin = 1;
      return room.localTestUrl;
    }, transport);
    if (transport === 'webrtc') assert.ok(url.includes('fallback=ws'));
    console.log(transport, engines.map(b => b.browserType().name() + ' ' + b.version()));
    const phones = [];
    for (const [i, name] of profiles.entries()) {
      const engine = engines[i === 7 ? 2 : name.startsWith('iPhone') ? 1 : 0] ?? browser;
      const phone = await engine.newPage({ ...devices[name + ' landscape'], isMobile: engine !== engines[2], deviceScaleFactor: 1 });
      phone.setDefaultTimeout(25000);
      phone.on('pageerror', err => errors.push(name + ': ' + err));
      if (i === 7 && transport === 'webrtc') {
        // One restricted browser joins the same room over the local fallback.
        await phone.addInitScript(() => { Object.defineProperty(window, 'RTCPeerConnection', { value: undefined }); });
      }
      if (i === 3 && transport === 'ws') {
        await phone.goto(base + 'controller.html');
        await phone.fill('.ctrl-code-input', new URL(url).searchParams.get('room'));
        await phone.tap('.ctrl-join-submit');
      } else {
        await phone.goto(url, { waitUntil: 'domcontentloaded' });
      }
      await phone.waitForSelector('.ctrl-slot-num, .ctrl-join-status.error', { timeout: 23000 });
      assert.equal(await phone.locator('.ctrl-slot-num').textContent({ timeout: 500 }).catch(() => ''),
        'P' + (i + 1), name + ' ' + await phone.locator('body').innerText());
      if (name.startsWith('iPhone')) {
        const field = phone.locator('.ctrl-name-input');
        const initialScale = await phone.evaluate(() => visualViewport.scale);
        await field.tap();
        await field.blur();
        assert.equal(await phone.evaluate(() => visualViewport.scale), initialScale);
      }
      await phone.locator('.ctrl-champ-pill').nth(classes[i]).tap();
      await host.waitForFunction(([i,id]) => match.slots[i].classPicked && match.slots[i].selectedClass === id, [i, classes[i]]);
      if (name.startsWith('iPhone')) {
        await phone.waitForSelector('.ctrl-champ-pill:nth-child(' + (classes[i] + 1) + ').active');
        await capture(phone, name + ' lobby');
      }
      const path = await host.evaluate(i => room.clients.get(match.slots[i].phoneClientId).transport, i);
      if (i === 0) assert.equal(path, transport);
      if (i === 7) assert.equal(path, 'ws');
      console.log(name, path, phone.viewportSize(), 'P' + (i + 1));
      phones.push(phone);
    }
    const extra = await browser.newPage();
    await extra.goto(url);
    await extra.waitForSelector('.ctrl-join-status.error');
    assert.match(await extra.locator('body').innerText(), /occupied/);
    await extra.close();
    for (const p of phones) {
      await p.tap('.ctrl-ready-btn');
      // Desktop Firefox fullscreen switches to the virtual desktop size.
      if (p === phones[7]) await p.evaluate(() => document.fullscreenElement && document.exitFullscreen());
    }
    await host.waitForFunction(() => match.connectedPhones.filter(p => p.phoneReady).length === 8);
    await host.evaluate(() => tick(310));
    await Promise.all(phones.map(p => p.waitForSelector('.ctrl-stick-zone')));
    assert.equal(await host.evaluate(() => match.state), 'Playing');
    for (const [i, p] of phones.entries()) {
      await capture(p, profiles[i]);
      for (const selector of ['attack', 'ability', 'jump', 'dash']) {
        const hit = await p.locator('.ctrl-btn-' + selector).evaluate(el => {
          const r = el.getBoundingClientRect();
          return el.contains(document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2));
        });
        assert.ok(hit, profiles[i] + ' ' + selector + ' unreachable');
      }
    }
    for (const phone of phones.slice(4, 7)) {
      const attack = phone.locator('.ctrl-btn-attack');
      const before = await attack.boundingBox();
      const scale = await phone.evaluate(() => visualViewport.scale);
      for (let i = 0; i < 6; i++) await attack.tap();
      await phone.waitForTimeout(350);
      assert.equal(await phone.evaluate(() => visualViewport.scale), scale);
      assert.deepEqual(await attack.boundingBox(), before);
    }
    const ranger = phones[0];
    const touch = await multiTouch(ranger);
    await host.waitForFunction(() => room.getInputSourceForSlot(0).attackHeld);
    await host.evaluate(() => tick(45));
    await touch.liftAttack();
    await host.waitForFunction(() => room.getInputSourceForSlot(0).pendingAttackReleased);
    // Let movement-only packets arrive between release and the next host tick.
    await ranger.waitForTimeout(90);
    const shot = await host.evaluate(() => {
      const f = match.fighters[0];
      tick();
      const arrow = projectiles.allActive.find(p => p.owner === f);
      return { x: arrow?.velocityX, z: arrow?.velocityZ, movement: room.getInputSourceForSlot(0).moveX };
    });
    console.log('Ranger shot', shot);
    assert.ok(shot.movement < -0.95 && Math.abs(shot.x) < 0.1 && shot.z < -15);
    await touch.release();

    for (const i of [1, 2, 3]) {
      if (i === 1) await host.evaluate(() => {
        // Put one target above the Templar and another to the left.
        const [above, left] = match.fighters.slice(5, 7);
        const origin = match.fighters[1].position;
        above.position.copy(origin);
        above.position.z -= 1.6;
        left.position.copy(origin);
        left.position.x -= 1.6;
      });
      const hands = await multiTouch(phones[i]);
      await hands.liftAttack();
      await host.waitForFunction(i => room.getInputSourceForSlot(i).pendingAttackReleased, i);
      const facing = await host.evaluate(i => {
        tick();
        return match.fighters[i].facingDirection.toArray();
      }, i);
      if (i === 1) {
        assert.deepEqual(await host.evaluate(() => match.fighters.slice(5, 7).map(f => f.currentHealth)), [3, 5]);
      }
      assert.ok(facing[2] < -0.99, profiles[i] + ' aimed ' + facing);
      await hands.release();
    }
    // Start the remaining checks without the arranged melee targets.
    await host.evaluate(() => { match.startNewMatch(); tick(125); });
    await phones[4].tap('.ctrl-pause-btn');
    await phones[5].tap('.ctrl-rematch-btn');
    await host.waitForFunction(() => !match.isPaused);
    for (const selector of ['jump', 'dash', 'ability']) {
      await Promise.all(phones.map(p => p.tap('.ctrl-btn-' + selector)));
      await host.waitForFunction(key => match.fighters.every(f =>
        room.getInputSourceForSlot(f.slotIndex)[key]), 'pending' + selector[0].toUpperCase() + selector.slice(1) + 'Pressed');
      const worked = await host.evaluate(action => {
        tick();
        return match.fighters.map(f => action === 'jump' ? f.isAirborne :
          action === 'dash' ? f.isDashing : f.abilityCooldownNormalized > 0);
      }, selector);
      assert.ok(worked.every(Boolean), selector + ': ' + worked);
    }
    await ranger.reload();
    await ranger.waitForSelector('.ctrl-stick-zone');
    const afterReload = await multiTouch(ranger);
    await host.waitForFunction(() => room.getInputSourceForSlot(0).moveX < -0.9, null, { timeout: 900 });
    await afterReload.release();
    const end = await host.evaluate(() => {
      tick(450);
      for (const f of match.fighters.slice(1)) f.receiveLethalHit(null, f.facingDirection, 'test');
      tick(180);
      return [match.state, match.connectedPhones.length, match.fighters.filter(f => f.isAlive).map(f => f.slotIndex)];
    });
    console.log('Results', end);
    assert.deepEqual(end, ['MatchOver', 8, [0]]);
    for (const [i,p] of phones.entries()) {
      try { await p.tap('.ctrl-results-ready'); }
      catch (err) { console.log(profiles[i], await p.locator('body').innerText()); throw err; }
    }
    await host.waitForFunction(() => match.connectedPhones.filter(p => p.phoneReady).length === 8);
    assert.equal(await host.evaluate(() => { tick(); return match.state; }), 'Countdown');
    assert.deepEqual(errors, []);
    console.log('PASS full room, combat, pause, reload and rematch');
  } finally {
    if (errors.length) console.error(errors);
    for (const b of engines.slice(1)) await b.close();
  }
});
