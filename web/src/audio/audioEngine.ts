const EFFECTS_MIX_GAIN = 0.4; // -8 dB relative to the music mix

/**
 * Shared Web Audio API context manager with safe browser gesture unlocking and mute control.
 */
class AudioEngineImpl {
  private ctx: AudioContext | null = null;
  private unlocked = false;
  private muted = false;
  private effectsGain?: GainNode;
  private unlockListenersAttached = false;
  private unlockCallbacks: Array<() => void> = [];

  get context(): AudioContext | null {
    return this.ctx;
  }

  get isUnlocked(): boolean {
    return this.unlocked;
  }

  get isMuted(): boolean {
    return this.muted;
  }

  setMuted(muted: boolean): void {
    this.muted = muted;
    if (this.effectsGain) this.effectsGain.gain.value = muted ? 0 : EFFECTS_MIX_GAIN;
  }

  toggleMuted(): boolean {
    this.setMuted(!this.muted);
    return this.muted;
  }

  effectsOutput(ctx: AudioContext): GainNode {
    if (!this.effectsGain) {
      this.effectsGain = ctx.createGain();
      this.effectsGain.gain.value = this.muted ? 0 : EFFECTS_MIX_GAIN;
      this.effectsGain.connect(ctx.destination);
    }
    return this.effectsGain;
  }

  ensureContext(): AudioContext | null {
    if (this.ctx) return this.ctx;
    const AudioCtx =
      window.AudioContext ||
      (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!AudioCtx) return null;
    try {
      this.ctx = new AudioCtx({ sampleRate: 44100 });
    } catch {
      this.ctx = new AudioCtx();
    }
    this.attachUnlockListeners();
    return this.ctx;
  }

  onUnlocked(cb: () => void): void {
    if (this.unlocked && this.ctx) {
      cb();
      return;
    }
    this.unlockCallbacks.push(cb);
  }

  attachUnlockListeners(): void {
    if (this.unlockListenersAttached) return;
    this.unlockListenersAttached = true;

    const unlock = (): void => {
      const ctx = this.ensureContext();
      if (!ctx) return;
      if (ctx.state === 'suspended') {
        void ctx.resume().then(() => this.markUnlocked());
      } else {
        this.markUnlocked();
      }
    };

    window.addEventListener('pointerdown', unlock, { passive: true });
    window.addEventListener('keydown', unlock, { passive: true });
  }

  private markUnlocked(): void {
    if (this.unlocked) return;
    this.unlocked = true;
    const cbs = this.unlockCallbacks.splice(0, this.unlockCallbacks.length);
    for (const cb of cbs) {
      cb();
    }
  }
}

export const AudioEngine = new AudioEngineImpl();
