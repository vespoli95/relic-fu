import assert from 'node:assert/strict';
import { after, beforeEach, test } from 'node:test';
import { createServer } from 'vite';

// Load the same TypeScript modules as the browser, without a renderer or Bluetooth hardware.
let pads;
Object.defineProperty(globalThis, 'navigator', { configurable: true, value: { getGamepads: () => pads } });
const server = await createServer({
  configFile: false,
  // Arena art initializes an Image and canvas at import time. No meshes are built here.
  plugins: [{
    name: 'skip-arena-art-in-input-tests',
    load(id) {
      if (id.endsWith('/ui/classPortraitStudio.ts')) return 'export const ClassPortraitStudio = null;';
      if (id.endsWith('/core/weathering.ts')) {
        return 'export const patina = null, weatherGround = null, projectWear = null, weathered = null;';
      }
    },
  }],
  server: { middlewareMode: true, hmr: false },
  ssr: { noExternal: ['peerjs'] },
  optimizeDeps: { noDiscovery: true },
});
after(() => server.close());
const { Gamepads } = await server.ssrLoadModule('/src/input/gamepads.ts');
const { HumanInputSource } = await server.ssrLoadModule('/src/input/humanInputSource.ts');
const { MatchManager: match, MatchState } = await server.ssrLoadModule('/src/core/matchManager.ts');
const { PartyHudUI } = await server.ssrLoadModule('/src/ui/partyHudUI.ts');

function connect(index, id = 'Wireless Controller') {
  return pads[index] = {
    index, id, connected: true, axes: [0, 0, 0, 0],
    buttons: Array.from({ length: 17 }, () => ({ pressed: false })),
  };
}

function tick() {
  Gamepads.poll();
  PartyHudUI.handleShortcuts();
}

function tap(pad, button) {
  pad.buttons[button].pressed = true;
  tick();
  pad.buttons[button].pressed = false;
  tick();
}

beforeEach(() => {
  pads = [];
  Gamepads.poll();
  match.state = MatchState.Lobby;
  match.initializeDefaultSlots();
});

test('pads opt into free slots and leave keyboard and phone players alone', () => {
  const pad = connect(3);
  tick();
  assert.equal(match.slots.some(s => s.isJoined), false);
  match.toggleSlotMode(0);
  match.assignPhoneToSlot('phone1');
  tap(pad, 0);
  tap(pad, 0);
  assert.deepEqual(match.slots.filter(s => s.isJoined).map(s => s.controlType),
    ['human', 'phone', 'gamepad']);
  const player = match.slots[2];
  const initialClass = player.selectedClass;
  tap(pad, 15);
  assert.notEqual(player.selectedClass, initialClass);
  tap(pad, 1);
  assert.equal(player.isJoined, false);
  assert.equal(player.pad, undefined);
});

test('disconnecting one of two identical pads keeps the other on its fighter', () => {
  tap(connect(0), 0);
  const second = connect(2);
  tap(second, 0);
  const input = new HumanInputSource(1, match.slots[1].pad);
  pads[0] = null;
  second.axes = [0.7, 0, 0, -1];
  tick();
  assert.equal(match.slots[0].isJoined, false);
  assert.equal(input.pollInput().moveX, 0.7);
  assert.equal(input.pollInput().aimZ, -1);
  match.state = MatchState.Playing;
  pads[2] = null;
  tick();
  assert.equal(input.pollInput().moveX, 0);
  const replacement = connect(1);
  tap(replacement, 0);
  replacement.buttons[12].pressed = true;
  tick();
  assert.equal(input.pollInput().moveZ, -1);
});

test('holding a face button generates one press, then one release', () => {
  const pad = connect(1);
  tap(pad, 0);
  match.state = MatchState.Playing;
  const input = new HumanInputSource(0, match.slots[0].pad);
  pad.axes = [0.05, 0, 0, 0];
  for (const i of [0, 1, 2, 3]) pad.buttons[i].pressed = true;
  tick();
  const first = input.pollInput();
  assert.equal(first.moveX, 0);
  assert.ok(first.throwPressed && first.jumpPressed && first.dashPressed && first.abilityPressed);
  tick();
  const held = input.pollInput();
  assert.ok(held.throwHeld && !held.throwPressed && !held.jumpPressed && !held.dashPressed && !held.abilityPressed);
  pad.buttons[0].pressed = false;
  tick();
  assert.ok(input.pollInput().throwReleased);
  tick();
  assert.ok(!input.pollInput().throwReleased);
});
