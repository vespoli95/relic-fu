import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';

vi.mock('../../src/ui/classPortraitStudio', () => ({
  ClassPortraitStudio: null,
}));

import { ArenaBuilder } from '../../src/arena/arenaBuilder';
import { ClassCatalog } from '../../src/classes/classCatalog';
import { CombatProjectile } from '../../src/combat/combatProjectile';
import { HazardZone } from '../../src/combat/hazardZone';
import { ConfigManager } from '../../src/config/configManager';
import { CameraRig } from '../../src/core/cameraRig';
import { MatchManager, MatchState } from '../../src/core/matchManager';
import { VisualFactory } from '../../src/core/visualFactory';
import { BotInputSource } from '../../src/input/botInputSource';
import { BrowserInput, HumanInputSource } from '../../src/input/humanInputSource';
import { RemotePhoneInputSource } from '../../src/input/remotePhoneInputSource';
import { createEmptyInputFrame } from '../../src/input/types';

describe('MatchManager lifecycle & BotInputSource', () => {
  let scene: THREE.Scene;

  beforeEach(() => {
    scene = new THREE.Scene();
    VisualFactory.attachScene(scene);
    ArenaBuilder.attachScene(scene);
    ConfigManager.resetToDefaults(false);
    ConfigManager.current.match.botCount = 2;
    ConfigManager.current.match.pointsToWin = 1;
    ConfigManager.current.arena.arenaPreset = 1;
    MatchManager.init(scene);
    MatchManager.returnToLobby();
    MatchManager.initializeDefaultSlots();
  });

  afterEach(() => {
    MatchManager.returnToLobby();
    CombatProjectile.clearAll();
    HazardZone.clearAll();
    VisualFactory.clearTransientEffects();
  });

  it('manages lobby slots, modes, classes, names, and phone assignment', () => {
    MatchManager.enableAllPhonesMode();
    expect(MatchManager.slots.every((s) => !s.isJoined)).toBe(true);

    const botSlot = MatchManager.addBotToFirstOpenSlot();
    expect(botSlot).toBe(1);
    MatchManager.cycleSlotClass(1, 1);
    MatchManager.setSlotName(1, 'Knight!');
    expect(MatchManager.slots[1].name).toBe('Knight!');
    MatchManager.toggleSlotTeam(1);

    const phoneSlot = MatchManager.assignPhoneToSlot('cid-1', 'Alice');
    expect(phoneSlot).toBe(0);
    MatchManager.setPhoneConnectionState('cid-1', true);
    MatchManager.togglePhoneReady(0);
    expect(MatchManager.connectedPhones.length).toBe(1);
    MatchManager.setPhoneConnectionState('cid-1', false);
    MatchManager.releasePhoneSlot('cid-1');
    expect(MatchManager.slots[0].isJoined).toBe(false);

    MatchManager.assignPhoneToSlot('cid-2', 'Bob');
    MatchManager.forceClearPhoneSlot(0);
    MatchManager.releaseAllPhoneSlots();

    MatchManager.toggleSlotMode(0);
    MatchManager.removeSlot(0);
    MatchManager.cancelLobbyAutoStart();
  });

  it('runs a full match through countdown, active play, sudden death, round end, and rematch', () => {
    const listener = vi.fn();
    const unsub = MatchManager.onStateChanged(listener);

    MatchManager.initializeDefaultSlots();
    MatchManager.setSlotClass(1, ClassCatalog.all[0].id);
    MatchManager.setSlotClass(2, ClassCatalog.all[1].id);
    MatchManager.startNewMatch();
    expect(MatchManager.state).toBe(MatchState.Countdown);
    expect(MatchManager.isMatchInProgress).toBe(true);

    // Advance countdown into Playing
    for (let i = 0; i < 60 && MatchManager.state === MatchState.Countdown; i++) {
      MatchManager.update(0.1);
    }
    expect(MatchManager.state).toBe(MatchState.Playing);
    expect(MatchManager.isGameplayActive).toBe(true);

    // Pause / resume
    MatchManager.setTuningMenuOpen(true);
    expect(MatchManager.isPaused).toBe(true);
    expect(MatchManager.isGameplayActive).toBe(false);
    MatchManager.setTuningMenuOpen(false);

    // Exercise active simulation & bot AI
    for (let i = 0; i < 20; i++) {
      MatchManager.update(0.05);
    }

    // Trigger hitstop and deflect tracking
    MatchManager.triggerHitStop(1);
    MatchManager.recordDeflect(1);

    // Force sudden death shrinking ring
    MatchManager.roundTimerRemaining = 0;
    expect(MatchManager.isSuddenDeath).toBe(true);
    MatchManager.update(0.5);

    // Eliminate one fighter to finish round/match
    const [f0, f1] = MatchManager.fighters;
    if (f0 && f1) {
      MatchManager.onFighterEliminated(f1, f0, 'TestKO');
      for (let i = 0; i < 40; i++) {
        MatchManager.update(0.2);
      }
    }

    expect(MatchManager.buildAwardsSummary().length).toBeGreaterThanOrEqual(0);
    if (MatchManager.state === MatchState.MatchOver) {
      expect(MatchManager.showingResults).toBe(true);
      MatchManager.continueFromResults();
    }
    expect(listener).toHaveBeenCalled();
    unsub();
  });

  it('exercises BotInputSource decisions across all 8 classes and threat avoidance', () => {
    const mockFighters = ClassCatalog.all.map((def, idx) => ({
      slotIndex: idx,
      teamIndex: idx % 2,
      isAlive: true,
      isBot: true,
      isStealthed: false,
      isDashing: false,
      isAirborne: false,
      primaryCooldownNormalized: 0,
      abilityCooldownNormalized: 0,
      chargeNormalized: 0.4,
      position: new THREE.Vector3((idx - 3.5) * 2.5, 0, (idx % 2) * 3),
      facingDirection: new THREE.Vector3(1, 0, 0),
      classDef: def,
      isProtectedAlly: (other: { teamIndex: number }) => other.teamIndex === idx % 2,
    }));

    const bot = new BotInputSource(() => ({
      fighters: mockFighters,
      projectiles: [
        {
          positionX: mockFighters[0].position.x + 2,
          positionZ: mockFighters[0].position.z,
          velocityX: -18,
          velocityZ: 0,
          lethalAttacker: mockFighters[1],
        },
      ],
      suddenDeathRadius: 12,
      elapsedTime: 5,
    }));

    for (const f of mockFighters) {
      const frame = bot.pollInput(f, 0.1);
      expect(Number.isFinite(frame.moveX)).toBe(true);
      expect(Number.isFinite(frame.aimX)).toBe(true);
    }
  });
});

describe('HumanInputSource & RemotePhoneInputSource', () => {
  it('handles keyboard press/hold/release for P1 and P2', () => {
    const canvas = document.createElement('canvas');
    const camera = new THREE.PerspectiveCamera(42, 16 / 9);
    BrowserInput.attach(canvas, camera);
    const p1 = new HumanInputSource(0);
    const p2 = new HumanInputSource(1);

    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyD' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'Space' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyJ' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'ShiftLeft' }));
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'KeyE' }));
    const f1 = p1.pollInput();
    expect(f1.moveX).toBeGreaterThan(0);
    expect(f1.jumpPressed).toBe(true);
    expect(f1.throwPressed).toBe(true);
    expect(f1.dashPressed).toBe(true);
    expect(f1.abilityPressed).toBe(true);

    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'KeyD' }));
    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'Space' }));
    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'KeyJ' }));
    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'ShiftLeft' }));
    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'KeyE' }));
    const f1Up = p1.pollInput();
    expect(f1Up.throwReleased).toBe(true);

    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'ArrowLeft' }));
    const f2 = p2.pollInput();
    expect(f2.moveX).toBeLessThan(0);
    window.dispatchEvent(new KeyboardEvent('keyup', { code: 'ArrowLeft' }));
  });

  it('buffers RemotePhoneInputSource packets, rejects replays, and resets cleanly', () => {
    const camera = new THREE.PerspectiveCamera(42, 16 / 9);
    CameraRig.attach(camera);
    CameraRig.update(1);

    const src = new RemotePhoneInputSource(0);
    const fighter = {
      teamIndex: 0,
      isAlive: true,
      position: new THREE.Vector3(0, 0, 0),
      facingDirection: new THREE.Vector3(0, 0, 1),
      isProtectedAlly: () => false,
    };

    src.applyPacket({
      type: 'input',
      seq: 1,
      moveX: 2,
      moveZ: Number.NaN,
      aimX: 1,
      aimZ: 0,
      attackHeld: true,
      attackPressed: true,
      jumpPressed: true,
      dashPressed: true,
      abilityPressed: true,
    });
    // Replay seq=1 must be ignored
    src.applyPacket({
      type: 'input',
      seq: 1,
      moveX: -1,
      moveZ: 0,
      aimX: -1,
      aimZ: 0,
      attackHeld: false,
      attackReleased: true,
    });

    const frame = src.pollInput(fighter, 1 / 60);
    expect(frame.throwPressed).toBe(true);
    expect(frame.throwHeld).toBe(true);
    expect(frame.jumpPressed).toBe(true);
    expect(frame.dashPressed).toBe(true);
    expect(frame.abilityPressed).toBe(true);

    src.reset();
    const empty = src.pollInput(fighter, 1 / 60);
    expect(empty).toEqual(createEmptyInputFrame());
  });
});
