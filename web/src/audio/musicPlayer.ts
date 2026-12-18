import { ConfigManager } from '../config/configManager';
import { AudioEngine } from './audioEngine';

const SAMPLE_RATE = 44100;
const MUSIC_MIX_SCALE = 0.36;

class MusicPlayerImpl {
  private lobbyBuffer: AudioBuffer | null = null;
  private battleBuffer: AudioBuffer | null = null;
  private lobbyGain: GainNode | null = null;
  private battleGain: GainNode | null = null;
  private lobbySource: AudioBufferSourceNode | null = null;
  private battleSource: AudioBufferSourceNode | null = null;
  private battleBlend = 0;
  private wasInBattle = false;

  init(): void {
    AudioEngine.onUnlocked(() => {
      const ctx = AudioEngine.context;
      if (!ctx || this.lobbyGain) return;
      this.ensureGains(ctx);
      const worker = new Worker(new URL('./music.worker.ts', import.meta.url), { type: 'module' });
      worker.onmessage = ({ data }: MessageEvent<{ battle: boolean; samples: Float32Array }>) => {
        const buffer = ctx.createBuffer(1, data.samples.length, SAMPLE_RATE);
        buffer.getChannelData(0).set(data.samples);
        if (data.battle) {
          this.battleBuffer = buffer;
          this.startBattleIfNeeded();
          worker.terminate();
        } else {
          this.lobbyBuffer = buffer;
          this.startLobbyIfReady();
        }
      };
    });
  }

  private ensureGains(ctx: AudioContext): void {
    if (!this.lobbyGain) {
      this.lobbyGain = ctx.createGain();
      this.lobbyGain.gain.value = 0;
      this.lobbyGain.connect(ctx.destination);
    }
    if (!this.battleGain) {
      this.battleGain = ctx.createGain();
      this.battleGain.gain.value = 0;
      this.battleGain.connect(ctx.destination);
    }
  }

  private startLobbyIfReady(): void {
    const ctx = AudioEngine.context;
    if (!ctx || !this.lobbyBuffer || this.lobbySource) return;
    this.ensureGains(ctx);
    const src = ctx.createBufferSource();
    src.buffer = this.lobbyBuffer;
    src.loop = true;
    src.connect(this.lobbyGain!);
    src.start(0);
    this.lobbySource = src;
  }

  private startBattleIfNeeded(restart = false): void {
    const ctx = AudioEngine.context;
    if (!ctx || !this.battleBuffer) return;
    this.ensureGains(ctx);
    if (restart && this.battleSource) {
      try {
        this.battleSource.stop();
      } catch {
        // Ignore
      }
      this.battleSource.disconnect();
      this.battleSource = null;
    }
    if (!this.battleSource) {
      const src = ctx.createBufferSource();
      src.buffer = this.battleBuffer;
      src.loop = true;
      src.connect(this.battleGain!);
      src.start(0);
      this.battleSource = src;
    }
  }

  update(unscaledDt: number, inBattle: boolean, isPaused: boolean): void {
    if (!AudioEngine.isUnlocked || !this.lobbyGain || !this.battleGain) return;

    if (inBattle && !this.wasInBattle) {
      this.startBattleIfNeeded(true);
    } else if (!inBattle && this.wasInBattle) {
      this.startLobbyIfReady();
    }
    this.wasInBattle = inBattle;

    const targetBlend = inBattle ? 1 : 0;
    const step = unscaledDt * 1.15;
    if (this.battleBlend < targetBlend) {
      this.battleBlend = Math.min(targetBlend, this.battleBlend + step);
    } else if (this.battleBlend > targetBlend) {
      this.battleBlend = Math.max(targetBlend, this.battleBlend - step);
    }

    if (AudioEngine.isMuted) {
      this.lobbyGain.gain.value = 0;
      this.battleGain.gain.value = 0;
      return;
    }

    const master = ConfigManager.current.audio?.masterVolume ?? 0.65;
    const musicVol = ConfigManager.current.audio?.musicVolume ?? 0.3;
    let baseGain = Math.max(0, Math.min(1, master * musicVol)) * MUSIC_MIX_SCALE;
    if (isPaused) baseGain *= 0.5;

    const lobbyVol = Math.cos(this.battleBlend * Math.PI * 0.5) * baseGain;
    const battleVol = Math.sin(this.battleBlend * Math.PI * 0.5) * baseGain;

    this.lobbyGain.gain.value = lobbyVol;
    this.battleGain.gain.value = battleVol;
  }
}

export const MusicPlayer = new MusicPlayerImpl();
