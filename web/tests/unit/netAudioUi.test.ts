import { beforeEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';

vi.mock('../../src/ui/classPortraitStudio', () => ({
  ClassPortraitStudio: null,
}));

import { AudioEngine } from '../../src/audio/audioEngine';
import { synthesizeAllClassDeathVoices } from '../../src/audio/classDeathVoices';
import { SfxType, SoundFX } from '../../src/audio/soundFX';
import { ConfigManager } from '../../src/config/configManager';
import {
  generateRoomCode,
  makeHostPeerId,
  sanitizePlayerName,
  sanitizeRoomCode,
} from '../../src/net/protocol';
import { peerConfig } from '../../src/net/peerConfig';
import { openArenaPicker } from '../../src/ui/arenaPicker';
import { ConfigSliderDrawer } from '../../src/ui/configSliderDrawer';
import { FloatingTextOverlay } from '../../src/ui/floatingTextOverlay';
import { FpsCounter } from '../../src/ui/fpsCounter';
import { leaderboard, scoringKey } from '../../src/ui/leaderboard';

describe('net/protocol & net/peerConfig', () => {
  it('generates and sanitizes room codes, host peer IDs, and player names', () => {
    const code = generateRoomCode(4);
    expect(code).toHaveLength(4);
    expect(/^[A-Z2-9]{4}$/.test(code)).toBe(true);
    expect(sanitizeRoomCode('ab-12!cd_99')).toBe('AB12CD');
    expect(makeHostPeerId('ab12')).toBe('relicfu-room-AB12');
    expect(sanitizePlayerName('  <Sir Bob!>  ', 'Fallback')).toBe('Sir Bob!');
    expect(sanitizePlayerName('***', 'Knight')).toBe('Knight');
  });

  it('builds peerConfig with default ICE servers and optional TCP TURN URLs', async () => {
    const cfg = await peerConfig();
    expect(Array.isArray(cfg.iceServers)).toBe(true);
    expect(cfg.iceServers!.length).toBeGreaterThan(0);
  });
});

describe('audio engine, SFX, and death voices', () => {
  beforeEach(() => {
    ConfigManager.resetToDefaults(false);
    AudioEngine.setMuted(false);
  });

  it('manages mute toggle, unlock callbacks, and effectsOutput gain node', () => {
    const ctx = AudioEngine.ensureContext();
    expect(ctx).not.toBeNull();
    const out = AudioEngine.effectsOutput(ctx!);
    expect(out.gain.value).toBeGreaterThan(0);
    expect(AudioEngine.toggleMuted()).toBe(true);
    expect(out.gain.value).toBe(0);
    expect(AudioEngine.toggleMuted()).toBe(false);

    const onUnlock = vi.fn();
    AudioEngine.onUnlocked(onUnlock);
    window.dispatchEvent(new Event('pointerdown'));
    expect(onUnlock).toHaveBeenCalled();
  });

  it('synthesizes class death voices and triggers SoundFX playback cleanly', () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false }));
    const voices = synthesizeAllClassDeathVoices();
    expect(voices.size).toBeGreaterThan(0);

    SoundFX.init();
    for (const type of Object.values(SfxType)) {
      SoundFX.play(type, 0.5, 1.0);
    }
    vi.unstubAllGlobals();
  });
});

describe('UI components', () => {
  beforeEach(() => {
    document.body.innerHTML = '';
    ConfigManager.resetToDefaults(false);
  });

  it('renders leaderboard table element for standings', () => {
    expect(scoringKey.length).toBeGreaterThan(0);
    const table = leaderboard(
      [
        {
          slotIndex: 0,
          name: 'Sir Tests',
          classId: 0,
          teamIndex: 0,
          wonRound: true,
          wins: 2,
          kills: 4,
          outlasted: 3,
          points: 243,
          gained: 112,
          rank: 1,
        },
      ],
      0,
      () => 'Templar'
    );
    expect(table.textContent).toContain('Sir Tests');
    expect(table.textContent).toContain('243');
  });

  it('opens ArenaPicker, ticks FpsCounter, updates FloatingTextOverlay, and toggles ConfigSliderDrawer', () => {
    const onPick = vi.fn();
    openArenaPicker(1, onPick);
    const dialog = document.querySelector('dialog');
    if (dialog) dialog.remove();

    const fpsEl = document.createElement('div');
    document.body.appendChild(fpsEl);
    FpsCounter.attach(fpsEl);
    FpsCounter.tick(0);
    FpsCounter.tick(500);
    FpsCounter.tick(1000);

    const overlayEl = document.createElement('div');
    document.body.appendChild(overlayEl);
    const camera = new THREE.PerspectiveCamera(42, 16 / 9);
    camera.position.set(0, 20, 20);
    camera.lookAt(0, 0, 0);
    camera.updateMatrixWorld();
    FloatingTextOverlay.attach(overlayEl);
    FloatingTextOverlay.spawn(new THREE.Vector3(0, 1, 0), 'KO!', { r: 1, g: 0.3, b: 0.2 }, 1.2);
    FloatingTextOverlay.update(0.1, camera, 1280, 720);
    FloatingTextOverlay.clear();

    const drawerEl = document.createElement('div');
    document.body.appendChild(drawerEl);
    ConfigSliderDrawer.attach(drawerEl);
    ConfigSliderDrawer.setOpen(true);
    expect(ConfigSliderDrawer.isOpen).toBe(true);
    ConfigSliderDrawer.update(0.1);
    ConfigSliderDrawer.toggle();
    expect(ConfigSliderDrawer.isOpen).toBe(false);
  });
});
