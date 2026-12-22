import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';

vi.mock('../../src/ui/classPortraitStudio', () => ({
  ClassPortraitStudio: null,
}));

import { Gamepads } from '../../src/input/gamepads';
import { HumanInputSource } from '../../src/input/humanInputSource';
import { MatchManager as match, MatchState } from '../../src/core/matchManager';
import { PartyHudUI } from '../../src/ui/partyHudUI';

interface MockPad {
  index: number;
  id: string;
  connected: boolean;
  axes: number[];
  buttons: Array<{ pressed: boolean }>;
}

let pads: Array<MockPad | null> = [];

function connect(index: number, id = 'Wireless Controller'): MockPad {
  const pad: MockPad = {
    index,
    id,
    connected: true,
    axes: [0, 0, 0, 0],
    buttons: Array.from({ length: 17 }, () => ({ pressed: false })),
  };
  pads[index] = pad;
  return pad;
}

function tick() {
  Gamepads.poll();
  PartyHudUI.handleShortcuts();
}

function tap(pad: MockPad, button: number) {
  pad.buttons[button].pressed = true;
  tick();
  pad.buttons[button].pressed = false;
  tick();
}

beforeEach(() => {
  pads = [];
  Object.defineProperty(globalThis.navigator, 'getGamepads', {
    configurable: true,
    value: () => pads,
  });
  Gamepads.poll();
  match.state = MatchState.Lobby;
  match.initializeDefaultSlots();
});

describe('gamepads', () => {
  it('pads opt into free slots and leave keyboard and phone players alone', () => {
    const pad = connect(3);
    tick();
    expect(match.slots.some((s) => s.isJoined)).toBe(false);
    match.toggleSlotMode(0);
    match.assignPhoneToSlot('phone1');
    tap(pad, 0);
    tap(pad, 0);
    expect(match.slots.filter((s) => s.isJoined).map((s) => s.controlType)).toEqual([
      'human',
      'phone',
      'gamepad',
    ]);
    const player = match.slots[2];
    const initialClass = player.selectedClass;
    tap(pad, 15);
    expect(player.selectedClass).not.toBe(initialClass);
    tap(pad, 14);
    expect(player.selectedClass).toBe(initialClass);
    tap(pad, 1);
    expect(player.isJoined).toBe(false);
    expect(player.pad).toBeUndefined();
  });

  it('disconnecting one of two identical pads keeps the other on its fighter', () => {
    tap(connect(0), 0);
    const second = connect(2);
    tap(second, 0);
    const input = new HumanInputSource(1, match.slots[1].pad);
    pads[0] = null;
    second.axes = [0.7, 0, 0, -1];
    tick();
    expect(match.slots[0].isJoined).toBe(false);
    expect(input.pollInput().moveX).toBe(0.7);
    expect(input.pollInput().aimZ).toBe(-1);
    match.state = MatchState.Playing;
    pads[2] = null;
    tick();
    expect(input.pollInput().moveX).toBe(0);
    const replacement = connect(1);
    tap(replacement, 0);
    replacement.buttons[12].pressed = true;
    tick();
    expect(input.pollInput().moveZ).toBe(-1);
  });

  it('holding a face button generates one press, then one release', () => {
    const pad = connect(1);
    tap(pad, 0);
    match.state = MatchState.Playing;
    const input = new HumanInputSource(0, match.slots[0].pad);
    pad.axes = [0.05, 0, 0, 0];
    for (const i of [0, 1, 2, 3]) pad.buttons[i].pressed = true;
    tick();
    const first = input.pollInput();
    expect(first.moveX).toBe(0);
    expect(first.throwPressed && first.jumpPressed && first.dashPressed && first.abilityPressed).toBe(
      true
    );
    tick();
    const held = input.pollInput();
    expect(
      held.throwHeld && !held.throwPressed && !held.jumpPressed && !held.dashPressed && !held.abilityPressed
    ).toBe(true);
    pad.buttons[0].pressed = false;
    tick();
    expect(input.pollInput().throwReleased).toBe(true);
    tick();
    expect(input.pollInput().throwReleased).toBe(false);
  });

  it('handles team toggles and pause shortcuts via lobby gamepad buttons', async () => {
    match.init(new THREE.Scene());
    match.initializeDefaultSlots();
    const p1 = connect(0);
    const p2 = connect(1);
    tap(p1, 0);
    tap(p2, 0);
    const { ConfigManager } = await import('../../src/config/configManager');
    ConfigManager.current.match.teamMode = true;
    const teamBefore = match.slots[0].teamIndex;
    tap(p1, 3); // top face button changes team in team mode
    expect(match.slots[0].teamIndex).not.toBe(teamBefore);

    tap(p1, 9); // Start begins match with 2 fighters
    expect(match.state).toBe(MatchState.Countdown);
  });
});
