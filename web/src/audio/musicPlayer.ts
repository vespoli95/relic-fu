import { ConfigManager } from '../config/configManager';
import { AudioEngine } from './audioEngine';

const SAMPLE_RATE = 44100;
const MUSIC_MIX_SCALE = 0.36;

interface NoteEvent {
  beat: number;
  dur: number;
  midi: number;
  vel: number;
}

function clamp(v: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, v));
}

function clamp01(v: number): number {
  return clamp(v, 0, 1);
}

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function midiToFreq(midi: number): number {
  return 440 * Math.pow(2, (midi - 69) / 12);
}

function createRng(seed: number): () => number {
  let s = seed >>> 0;
  return () => {
    s = (s + 0x6d2b79f5) | 0;
    let t = Math.imul(s ^ (s >>> 15), 1 | s);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function addSample(mix: Float32Array, rawIdx: number, val: number): void {
  const len = mix.length;
  let idx = rawIdx % len;
  if (idx < 0) idx += len;
  mix[idx] += val;
}

// ============================================================================
// ORIGINAL INSTRUMENT SYNTHESIZERS (Dark-Fantasy Medieval Tavern & War Forge)
// ============================================================================

/**
 * Woody medieval lute / bouzouki pluck with sharp pick transient and rapid upper-harmonic damping.
 */
function renderLutePluck(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(durBeats * secPerBeat * SAMPLE_RATE);
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const env = clamp01(t / 0.003) * Math.exp(-t * 5.6);
    const bright = Math.exp(-t * 14);
    const w = 2 * Math.PI * freq * t;

    const raw =
      Math.sin(w) * 0.56 +
      Math.sin(w * 2) * 0.28 * bright +
      Math.sin(w * 3) * 0.14 * Math.exp(-t * 22) +
      Math.sin(w * 4) * 0.07 * Math.exp(-t * 30);

    // Subtle wooden body resonance filter
    lp += 0.36 * (raw - lp);
    addSample(mix, start + i, (raw * 0.65 + lp * 0.35) * env * amp);
  }
}

/**
 * Hammered dulcimer / clavichord-like double-course string lead (crisp, dry, non-ocarina).
 */
function renderDulcimerLead(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round((durBeats * secPerBeat + 0.12) * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.004);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.12) : 1;
    const env = attack * release * Math.exp(-t * 3.1);

    // Double-course slightly detuned strings give authentic hammered-dulcimer shimmer
    const w1 = 2 * Math.PI * freq * t;
    const w2 = 2 * Math.PI * (freq * 1.0032) * t;
    const hDecay = Math.exp(-t * 9.0);
    const sample =
      (Math.sin(w1) + Math.sin(w2)) * 0.36 +
      Math.sin(w1 * 2) * 0.22 * hDecay +
      Math.sin(w1 * 3) * 0.1 * Math.exp(-t * 16) +
      Math.sin(w1 * 4) * 0.05 * Math.exp(-t * 24);

    addSample(mix, start + i, sample * env * amp);
  }
}

/**
 * Warm low-passed bowed cello/hurdy-gurdy drone pad for medieval tavern depth.
 */
function renderBowedCelloDrone(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const totalSec = durBeats * secPerBeat;
  const count = Math.round(totalSec * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.18);
    const release = clamp01((totalSec - t) / 0.22);
    const env = attack * release;

    const vib = 1 + Math.sin(2 * Math.PI * 4.4 * t) * 0.0028;
    phase = (phase + (freq * vib) / SAMPLE_RATE) % 1;
    const saw = phase * 2 - 1;
    const sub = Math.sin(2 * Math.PI * phase);
    const raw = saw * 0.55 + sub * 0.45;
    lp += 0.075 * (raw - lp);

    addSample(mix, start + i, lp * env * amp);
  }
}

/**
 * Soft medieval frame drum (bodhran thumb thump & rim tap).
 */
function renderFrameDrum(
  mix: Float32Array,
  startBeat: number,
  isAccent: boolean,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const dur = isAccent ? 0.19 : 0.1;
  const count = Math.round(dur * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const f = isAccent ? lerp(115, 58, clamp01(t / 0.07)) : lerp(220, 140, clamp01(t / 0.04));
    phase += (2 * Math.PI * f) / SAMPLE_RATE;
    const skin = Math.sin(phase) * Math.exp(-t * (isAccent ? 18 : 34));

    const white = rng() * 2 - 1;
    lp += 0.22 * (white - lp);
    const tap = lp * Math.exp(-t * 48) * (isAccent ? 0.28 : 0.55);

    addSample(mix, start + i, (skin * 0.78 + tap) * clamp01(t / 0.003) * amp);
  }
}

/**
 * Heavy war taiko / battle kick with sub drop and leather impact.
 */
function renderWarTaiko(
  mix: Float32Array,
  startBeat: number,
  startHz: number,
  endHz: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.24 * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const env = clamp01(t / 0.0025) * Math.exp(-t * 14.5);
    const freq = lerp(startHz, endHz, Math.pow(clamp01(t / 0.085), 0.7));
    phase += (2 * Math.PI * freq) / SAMPLE_RATE;
    const body = Math.tanh(Math.sin(phase) * 1.45);

    const white = rng() * 2 - 1;
    lp += 0.32 * (white - lp);
    const beater = lp * Math.exp(-t * 68) * 0.48;

    addSample(mix, start + i, (body * 0.88 + beater) * env * amp);
  }
}

/**
 * Snapping battle snare drum for high-urgency rhythm.
 */
function renderBattleSnare(
  mix: Float32Array,
  startBeat: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.16 * SAMPLE_RATE);
  let lp = 0;
  let hp = 0;
  let phase = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.62 * (white - lp);
    hp += 0.14 * (lp - hp);
    const wires = (lp - hp) * Math.exp(-t * 24);

    const toneFreq = lerp(230, 145, clamp01(t / 0.04));
    phase += (2 * Math.PI * toneFreq) / SAMPLE_RATE;
    const shell = Math.sin(phase) * Math.exp(-t * 28) * 0.55;

    addSample(mix, start + i, (wires * 0.9 + shell) * clamp01(t / 0.0018) * amp);
  }
}

/**
 * Metallic war-forge anvil / blade clash accent.
 */
function renderAnvilClang(
  mix: Float32Array,
  startBeat: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.28 * SAMPLE_RATE);
  const ratios = [1.0, 1.41, 2.09, 2.86];
  const baseHz = 520;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    let sum = 0;
    for (let k = 0; k < ratios.length; k++) {
      sum +=
        Math.sin(2 * Math.PI * baseHz * ratios[k] * t) *
        Math.exp(-t * (11 + k * 6)) *
        (0.45 / (k + 1));
    }
    const spark = (rng() * 2 - 1) * Math.exp(-t * 95) * 0.35;
    addSample(mix, start + i, (sum + spark) * clamp01(t / 0.0015) * amp);
  }
}

/**
 * Aggressive saturated bass riff (sub + low-passed sawtooth bite).
 */
function renderDrivingBassRiff(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.02) * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.004);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.02) : 1;
    const env = attack * release * Math.exp(-t * 2.8);

    phase = (phase + freq / SAMPLE_RATE) % 1;
    const saw = phase * 2 - 1;
    const sub = Math.sin(2 * Math.PI * phase);
    const raw = saw * 0.65 + sub * 0.6;

    const cutoffAlpha = lerp(0.32, 0.09, clamp01(t / 0.14));
    lp += cutoffAlpha * (raw - lp);
    const grit = Math.tanh(lp * 1.8);

    addSample(mix, start + i, grit * env * amp);
  }
}

/**
 * Staccato dark brass / war-organ power-fifth stab for battle urgency.
 */
function renderWarBrassStab(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  rootMidi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const f1 = midiToFreq(rootMidi);
  const f2 = midiToFreq(rootMidi + 7); // power fifth
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.05) * SAMPLE_RATE);
  let p1 = 0;
  let p2 = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.012);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.05) : 1;
    const env = attack * release * Math.exp(-t * 3.5);

    p1 = (p1 + f1 / SAMPLE_RATE) % 1;
    p2 = (p2 + f2 / SAMPLE_RATE) % 1;
    const raw = (p1 * 2 - 1) * 0.6 + (p2 * 2 - 1) * 0.45;
    const alpha = lerp(0.38, 0.14, clamp01(t / 0.16));
    lp += alpha * (raw - lp);

    addSample(mix, start + i, Math.tanh(lp * 1.4) * env * amp);
  }
}

/**
 * Fierce bowed dark-violin / war-horn lead (dual detuned sawtooth + tight vibrato).
 */
function renderFierceBowedLead(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.05) * SAMPLE_RATE);
  let pA = 0;
  let pB = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.014);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.05) : 1;
    const env = attack * release * lerp(1.0, 0.82, clamp01(t / Math.max(0.1, noteDur)));

    const vib = 1 + Math.sin(2 * Math.PI * 6.4 * t) * clamp01((t - 0.07) / 0.1) * 0.0065;
    pA = (pA + (freq * vib) / SAMPLE_RATE) % 1;
    pB = (pB + (freq * 1.0045 * vib) / SAMPLE_RATE) % 1;

    const saw = (pA * 2 - 1) * 0.55 + (pB * 2 - 1) * 0.45;
    const bite = Math.exp(-t * 4.5);
    const alpha = 0.18 + 0.24 * bite;
    lp += alpha * (saw - lp);

    addSample(mix, start + i, Math.tanh(lp * 1.35) * env * amp);
  }
}

function applyDarkChamberReverb(
  mix: Float32Array,
  delaySecA: number,
  delaySecB: number,
  wet: number
): void {
  const n = mix.length;
  const dA = Math.round(delaySecA * SAMPLE_RATE);
  const dB = Math.round(delaySecB * SAMPLE_RATE);
  const dry = new Float32Array(mix);

  let lp = 0;
  for (let i = 0; i < n; i++) {
    const iA = (i - dA + n) % n;
    const iB = (i - dB + n) % n;
    const tap = dry[iA] * 0.6 + dry[iB] * 0.4;
    lp += 0.24 * (tap - lp);
    mix[i] = dry[i] * (1 - wet * 0.38) + lp * wet;
  }
}

function normalizeAndSoftLimit(mix: Float32Array, targetPeak: number): void {
  let peak = 0.001;
  for (let i = 0; i < mix.length; i++) {
    const a = Math.abs(mix[i]);
    if (a > peak) peak = a;
  }
  const gain = targetPeak / peak;
  for (let i = 0; i < mix.length; i++) {
    mix[i] = Math.tanh(mix[i] * gain);
  }
}

// ============================================================================
// TRACK 1: MYSTICAL TAVERN LOBBY THEME ("Hearth & Relic")
// Key: E Dorian | Tempo: 108 BPM | 16 Bars (64 Beats) seamless loop
// ============================================================================
export function composeTavernForgeLobbyTheme(): Float32Array {
  const bpm = 108;
  const totalBeats = 64;
  const secPerBeat = 60 / bpm;
  const totalSamples = Math.round(totalBeats * secPerBeat * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const drumRng = createRng(404);

  // E Dorian progression (root, fifth, minor/major 3rd, octave):
  // Em, D, C, Bm | Em, G, A, B7 | C, D, Em, A | C, Bm, A, Em
  const chords = [
    [40, 47, 52, 55], // Em
    [38, 45, 50, 54], // D
    [36, 43, 48, 52], // C
    [35, 42, 47, 50], // Bm
    [40, 47, 52, 55], // Em
    [43, 50, 55, 59], // G
    [45, 52, 57, 61], // A (Dorian major IV)
    [47, 54, 57, 63], // B7

    [36, 43, 48, 52], // C
    [38, 45, 50, 54], // D
    [40, 47, 52, 55], // Em
    [45, 52, 57, 61], // A
    [36, 43, 48, 52], // C
    [35, 42, 47, 50], // Bm
    [45, 52, 57, 61], // A
    [40, 47, 52, 55], // Em
  ];

  // Syncopated 3-3-2 medieval lute pattern + warm cello drone + frame drum
  const luteSteps = [0, 1.5, 3.0, 3.5];
  const luteIdx = [1, 2, 3, 2];

  for (let bar = 0; bar < 16; bar++) {
    const barBeat = bar * 4;
    const ch = chords[bar];

    renderBowedCelloDrone(mix, barBeat, 3.9, ch[0], 0.14, secPerBeat);
    renderLutePluck(mix, barBeat, 1.4, ch[0], 0.2, secPerBeat);
    renderLutePluck(mix, barBeat + 2.0, 1.1, ch[1], 0.16, secPerBeat);

    for (let s = 0; s < luteSteps.length; s++) {
      renderLutePluck(
        mix,
        barBeat + luteSteps[s],
        0.95,
        ch[luteIdx[s]] + 12,
        s === 0 ? 0.14 : 0.105,
        secPerBeat
      );
    }

    // Subtle 3-3-2 frame drum groove
    renderFrameDrum(mix, barBeat + 0.0, true, 0.22, secPerBeat, drumRng);
    renderFrameDrum(mix, barBeat + 1.5, false, 0.12, secPerBeat, drumRng);
    renderFrameDrum(mix, barBeat + 2.5, true, 0.16, secPerBeat, drumRng);
    renderFrameDrum(mix, barBeat + 3.5, false, 0.11, secPerBeat, drumRng);
  }

  // Grounded E Dorian hammered-dulcimer motif (E4=64, F#4=66, G4=67, A4=69, B4=71, C#5=73, D5=74, E5=76)
  const melody: NoteEvent[] = [
    // Phrase A
    { beat: 0.0, dur: 0.75, midi: 64, vel: 0.9 },
    { beat: 0.75, dur: 0.75, midi: 67, vel: 0.85 },
    { beat: 1.5, dur: 1.0, midi: 71, vel: 0.95 },
    { beat: 2.5, dur: 0.75, midi: 73, vel: 0.9 }, // Dorian raised 6th
    { beat: 3.25, dur: 0.75, midi: 71, vel: 0.82 },

    { beat: 4.0, dur: 1.0, midi: 69, vel: 0.9 },
    { beat: 5.0, dur: 0.5, midi: 67, vel: 0.82 },
    { beat: 5.5, dur: 0.5, midi: 66, vel: 0.84 },
    { beat: 6.0, dur: 1.5, midi: 69, vel: 0.88 },

    { beat: 8.0, dur: 0.75, midi: 67, vel: 0.9 },
    { beat: 8.75, dur: 0.75, midi: 71, vel: 0.92 },
    { beat: 9.5, dur: 1.0, midi: 72, vel: 0.94 },
    { beat: 10.5, dur: 1.0, midi: 71, vel: 0.86 },

    { beat: 12.0, dur: 1.5, midi: 66, vel: 0.88 },
    { beat: 13.5, dur: 0.5, midi: 67, vel: 0.82 },
    { beat: 14.0, dur: 1.5, midi: 64, vel: 0.84 },

    { beat: 16.0, dur: 0.75, midi: 64, vel: 0.92 },
    { beat: 16.75, dur: 0.75, midi: 71, vel: 0.95 },
    { beat: 17.5, dur: 1.0, midi: 76, vel: 0.98 },
    { beat: 18.5, dur: 0.75, midi: 74, vel: 0.9 },
    { beat: 19.25, dur: 0.75, midi: 71, vel: 0.85 },

    { beat: 20.0, dur: 1.0, midi: 74, vel: 0.92 },
    { beat: 21.0, dur: 0.5, midi: 71, vel: 0.85 },
    { beat: 21.5, dur: 0.5, midi: 67, vel: 0.82 },
    { beat: 22.0, dur: 1.5, midi: 71, vel: 0.88 },

    { beat: 24.0, dur: 1.0, midi: 73, vel: 0.94 },
    { beat: 25.0, dur: 0.5, midi: 71, vel: 0.86 },
    { beat: 25.5, dur: 0.5, midi: 69, vel: 0.85 },
    { beat: 26.0, dur: 1.5, midi: 73, vel: 0.92 },

    { beat: 28.0, dur: 2.0, midi: 71, vel: 0.94 },
    { beat: 30.5, dur: 0.75, midi: 69, vel: 0.82 },
    { beat: 31.25, dur: 0.75, midi: 66, vel: 0.8 },

    // Phrase B
    { beat: 32.0, dur: 0.75, midi: 67, vel: 0.92 },
    { beat: 32.75, dur: 0.75, midi: 72, vel: 0.95 },
    { beat: 33.5, dur: 1.0, midi: 76, vel: 0.98 },
    { beat: 34.5, dur: 1.0, midi: 74, vel: 0.9 },

    { beat: 36.0, dur: 1.0, midi: 74, vel: 0.94 },
    { beat: 37.0, dur: 0.5, midi: 73, vel: 0.88 },
    { beat: 37.5, dur: 0.5, midi: 71, vel: 0.86 },
    { beat: 38.0, dur: 1.5, midi: 69, vel: 0.88 },

    { beat: 40.0, dur: 0.75, midi: 71, vel: 0.92 },
    { beat: 40.75, dur: 0.75, midi: 74, vel: 0.95 },
    { beat: 41.5, dur: 1.0, midi: 76, vel: 0.98 },
    { beat: 42.5, dur: 1.0, midi: 71, vel: 0.88 },

    { beat: 44.0, dur: 1.5, midi: 73, vel: 0.94 },
    { beat: 45.5, dur: 0.5, midi: 71, vel: 0.86 },
    { beat: 46.0, dur: 1.5, midi: 69, vel: 0.86 },

    { beat: 48.0, dur: 1.0, midi: 67, vel: 0.9 },
    { beat: 49.0, dur: 0.5, midi: 69, vel: 0.86 },
    { beat: 49.5, dur: 0.5, midi: 71, vel: 0.9 },
    { beat: 50.0, dur: 1.5, midi: 72, vel: 0.92 },

    { beat: 52.0, dur: 1.0, midi: 71, vel: 0.92 },
    { beat: 53.0, dur: 0.5, midi: 69, vel: 0.85 },
    { beat: 53.5, dur: 0.5, midi: 67, vel: 0.82 },
    { beat: 54.0, dur: 1.5, midi: 66, vel: 0.86 },

    { beat: 56.0, dur: 1.0, midi: 69, vel: 0.92 },
    { beat: 57.0, dur: 0.5, midi: 71, vel: 0.88 },
    { beat: 57.5, dur: 0.5, midi: 73, vel: 0.92 },
    { beat: 58.0, dur: 1.5, midi: 69, vel: 0.88 },

    { beat: 60.0, dur: 3.0, midi: 64, vel: 0.92 },
  ];

  for (const n of melody) {
    renderDulcimerLead(mix, n.beat, n.dur, n.midi, n.vel * 0.22, secPerBeat);
  }

  applyDarkChamberReverb(mix, 0.14, 0.23, 0.16);
  normalizeAndSoftLimit(mix, 0.62);
  return mix;
}

// ============================================================================
// TRACK 2: INTENSE IN-GAME BATTLE THEME ("Relic Clash")
// Key: F# Phrygian Dominant / Minor | Tempo: 168 BPM | 16 Bars (64 Beats)
// ============================================================================
export function composeRelicClashBattleTheme(): Float32Array {
  const bpm = 168;
  const totalBeats = 64;
  const secPerBeat = 60 / bpm;
  const totalSamples = Math.round(totalBeats * secPerBeat * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const drumRng = createRng(909);

  // Dark aggressive F# Phrygian/Minor progression (b2 G tension + C#7 dominant):
  // F#m, G, F#m, Em | F#m, G, A, C#7 | D, E, F#m, G | Bm, C#7, D->C#7, F#m
  const barRoots = [
    42, 43, 42, 40, // F#2, G2, F#2, E2
    42, 43, 45, 49, // F#2, G2, A2, C#3
    38, 40, 42, 43, // D2, E2, F#2, G2
    35, 37, 38, 42, // B1, C#2, D2, F#2
  ];

  // 1. Relentless War Drums, Anvil Clangs, Driving Bass & Brass Stabs
  for (let bar = 0; bar < 16; bar++) {
    const barBeat = bar * 4;
    const root = barRoots[bar];
    const isTurnaroundBar = bar === 14;
    const secondHalfRoot = isTurnaroundBar ? 37 : root; // D -> C#7 split bar 15

    // Driving 8th-note bass chug with octave pops (16th pickup on 3.75)
    const bassSteps: Array<[number, number, number]> = [
      [0.0, 0.45, root],
      [0.5, 0.4, root],
      [1.0, 0.45, root + 12],
      [1.5, 0.4, root],
      [2.0, 0.45, secondHalfRoot],
      [2.5, 0.4, secondHalfRoot + 7],
      [3.0, 0.4, secondHalfRoot + 12],
      [3.5, 0.22, secondHalfRoot + 7],
      [3.75, 0.22, secondHalfRoot],
    ];
    for (const [off, dur, midi] of bassSteps) {
      renderDrivingBassRiff(mix, barBeat + off, dur, midi, 0.24, secPerBeat);
    }

    // Punchy brass power-fifth stabs on syncopated battle accents
    renderWarBrassStab(mix, barBeat + 0.0, 0.55, root + 12, 0.16, secPerBeat);
    renderWarBrassStab(mix, barBeat + 1.5, 0.45, root + 12, 0.14, secPerBeat);
    renderWarBrassStab(mix, barBeat + 3.0, 0.45, secondHalfRoot + 12, 0.15, secPerBeat);

    // Relentless double-kick Taiko pattern + Snare backbeats (beats 2 & 4)
    renderWarTaiko(mix, barBeat + 0.0, 128, 46, 0.36, secPerBeat, drumRng);
    renderWarTaiko(mix, barBeat + 0.75, 118, 48, 0.24, secPerBeat, drumRng);
    renderWarTaiko(mix, barBeat + 1.5, 124, 46, 0.3, secPerBeat, drumRng);
    renderWarTaiko(mix, barBeat + 2.0, 130, 46, 0.35, secPerBeat, drumRng);
    renderWarTaiko(mix, barBeat + 2.5, 115, 48, 0.24, secPerBeat, drumRng);

    renderBattleSnare(mix, barBeat + 1.0, 0.28, secPerBeat, drumRng);
    renderBattleSnare(mix, barBeat + 3.0, 0.31, secPerBeat, drumRng);

    // Rapid snare + taiko roll every 4 bars, extra dense in Phrase B
    if (bar % 4 === 3) {
      renderBattleSnare(mix, barBeat + 3.25, 0.22, secPerBeat, drumRng);
      renderBattleSnare(mix, barBeat + 3.5, 0.26, secPerBeat, drumRng);
      renderWarTaiko(mix, barBeat + 3.75, 140, 52, 0.34, secPerBeat, drumRng);
    } else if (bar >= 8) {
      renderBattleSnare(mix, barBeat + 3.5, 0.18, secPerBeat, drumRng);
    }

    // Anvil/blade clang accents on phrase starts & Phrase B
    if (bar % 4 === 0 || bar >= 8) {
      renderAnvilClang(mix, barBeat + 0.0, bar >= 8 ? 0.14 : 0.11, secPerBeat, drumRng);
    }
  }

  // 2. Urgent Phrygian Bowed Lead Riff (F#4=66, G4=67, A4=69, B4=71, C#5=73, D5=74, E5=76, F5=77, F#5=78, G5=79, A5=81)
  const melody: NoteEvent[] = [
    // Phrase A: Jagged Phrygian combat riff
    { beat: 0.0, dur: 0.5, midi: 66, vel: 1.0 },
    { beat: 0.5, dur: 0.5, midi: 73, vel: 0.94 },
    { beat: 1.0, dur: 0.5, midi: 74, vel: 0.98 },
    { beat: 1.5, dur: 0.5, midi: 73, vel: 0.92 },
    { beat: 2.0, dur: 0.75, midi: 78, vel: 1.0 },
    { beat: 2.75, dur: 0.25, midi: 76, vel: 0.9 },
    { beat: 3.0, dur: 1.0, midi: 73, vel: 0.96 },

    // Bar 2 (G - Phrygian b2 crunch!)
    { beat: 4.0, dur: 0.5, midi: 67, vel: 0.98 },
    { beat: 4.5, dur: 0.5, midi: 74, vel: 0.94 },
    { beat: 5.0, dur: 0.5, midi: 79, vel: 1.0 },
    { beat: 5.5, dur: 0.5, midi: 78, vel: 0.94 },
    { beat: 6.0, dur: 1.0, midi: 74, vel: 0.96 },
    { beat: 7.0, dur: 1.0, midi: 71, vel: 0.9 },

    // Bar 3 (F#m)
    { beat: 8.0, dur: 0.5, midi: 66, vel: 1.0 },
    { beat: 8.5, dur: 0.5, midi: 67, vel: 0.92 },
    { beat: 9.0, dur: 0.5, midi: 69, vel: 0.96 },
    { beat: 9.5, dur: 0.5, midi: 73, vel: 0.98 },
    { beat: 10.0, dur: 1.0, midi: 78, vel: 1.0 },
    { beat: 11.0, dur: 0.5, midi: 74, vel: 0.92 },
    { beat: 11.5, dur: 0.5, midi: 73, vel: 0.9 },

    // Bar 4 (Em)
    { beat: 12.0, dur: 1.5, midi: 76, vel: 1.0 },
    { beat: 13.5, dur: 0.5, midi: 74, vel: 0.92 },
    { beat: 14.0, dur: 1.0, midi: 71, vel: 0.94 },
    { beat: 15.0, dur: 1.0, midi: 73, vel: 0.96 },

    // Bar 5 (F#m)
    { beat: 16.0, dur: 0.5, midi: 78, vel: 1.0 },
    { beat: 16.5, dur: 0.5, midi: 79, vel: 0.96 },
    { beat: 17.0, dur: 0.5, midi: 78, vel: 0.94 },
    { beat: 17.5, dur: 0.5, midi: 74, vel: 0.92 },
    { beat: 18.0, dur: 1.0, midi: 73, vel: 0.98 },
    { beat: 19.0, dur: 1.0, midi: 69, vel: 0.92 },

    // Bar 6 (G)
    { beat: 20.0, dur: 0.75, midi: 67, vel: 0.98 },
    { beat: 20.75, dur: 0.25, midi: 69, vel: 0.9 },
    { beat: 21.0, dur: 0.5, midi: 71, vel: 0.95 },
    { beat: 21.5, dur: 0.5, midi: 74, vel: 0.98 },
    { beat: 22.0, dur: 2.0, midi: 79, vel: 1.0 },

    // Bar 7 (A)
    { beat: 24.0, dur: 0.5, midi: 81, vel: 1.0 },
    { beat: 24.5, dur: 0.5, midi: 78, vel: 0.94 },
    { beat: 25.0, dur: 1.0, midi: 76, vel: 0.96 },
    { beat: 26.0, dur: 1.0, midi: 73, vel: 0.94 },
    { beat: 27.0, dur: 1.0, midi: 76, vel: 0.95 },

    // Bar 8 (C#7 - harmonic minor leading tone F5=77!)
    { beat: 28.0, dur: 1.5, midi: 77, vel: 1.0 },
    { beat: 29.5, dur: 0.5, midi: 74, vel: 0.94 },
    { beat: 30.0, dur: 1.0, midi: 73, vel: 0.96 },
    { beat: 31.0, dur: 0.5, midi: 77, vel: 0.98 },
    { beat: 31.5, dur: 0.5, midi: 79, vel: 1.0 },

    // Phrase B: Escalating Adrenaline Climax (octave-doubled!)
    // Bar 9 (D)
    { beat: 32.0, dur: 0.5, midi: 81, vel: 1.0 },
    { beat: 32.5, dur: 0.5, midi: 78, vel: 0.95 },
    { beat: 33.0, dur: 0.5, midi: 74, vel: 0.92 },
    { beat: 33.5, dur: 0.5, midi: 78, vel: 0.96 },
    { beat: 34.0, dur: 1.0, midi: 81, vel: 1.0 },
    { beat: 35.0, dur: 1.0, midi: 86, vel: 1.0 },

    // Bar 10 (E)
    { beat: 36.0, dur: 0.5, midi: 83, vel: 1.0 },
    { beat: 36.5, dur: 0.5, midi: 81, vel: 0.95 },
    { beat: 37.0, dur: 1.0, midi: 79, vel: 0.96 },
    { beat: 38.0, dur: 1.0, midi: 76, vel: 0.94 },
    { beat: 39.0, dur: 1.0, midi: 79, vel: 0.96 },

    // Bar 11 (F#m)
    { beat: 40.0, dur: 0.5, midi: 78, vel: 1.0 },
    { beat: 40.5, dur: 0.5, midi: 81, vel: 0.98 },
    { beat: 41.0, dur: 0.5, midi: 85, vel: 1.0 },
    { beat: 41.5, dur: 0.5, midi: 81, vel: 0.95 },
    { beat: 42.0, dur: 1.0, midi: 78, vel: 0.98 },
    { beat: 43.0, dur: 1.0, midi: 73, vel: 0.94 },

    // Bar 12 (G)
    { beat: 44.0, dur: 0.75, midi: 79, vel: 1.0 },
    { beat: 44.75, dur: 0.25, midi: 78, vel: 0.94 },
    { beat: 45.0, dur: 1.0, midi: 74, vel: 0.95 },
    { beat: 46.0, dur: 1.0, midi: 79, vel: 0.98 },
    { beat: 47.0, dur: 1.0, midi: 83, vel: 1.0 },

    // Bar 13 (Bm)
    { beat: 48.0, dur: 1.0, midi: 83, vel: 1.0 },
    { beat: 49.0, dur: 0.5, midi: 81, vel: 0.96 },
    { beat: 49.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 50.0, dur: 1.0, midi: 78, vel: 0.98 },
    { beat: 51.0, dur: 1.0, midi: 74, vel: 0.94 },

    // Bar 14 (C#7)
    { beat: 52.0, dur: 0.5, midi: 77, vel: 1.0 },
    { beat: 52.5, dur: 0.5, midi: 79, vel: 0.96 },
    { beat: 53.0, dur: 1.0, midi: 81, vel: 1.0 },
    { beat: 54.0, dur: 1.0, midi: 77, vel: 0.98 },
    { beat: 55.0, dur: 1.0, midi: 73, vel: 0.94 },

    // Bar 15 (D -> C#7)
    { beat: 56.0, dur: 0.5, midi: 74, vel: 0.98 },
    { beat: 56.5, dur: 0.5, midi: 78, vel: 0.98 },
    { beat: 57.0, dur: 1.0, midi: 81, vel: 1.0 },
    { beat: 58.0, dur: 0.5, midi: 77, vel: 1.0 },
    { beat: 58.5, dur: 0.5, midi: 81, vel: 1.0 },
    { beat: 59.0, dur: 1.0, midi: 85, vel: 1.0 },

    // Bar 16 (F#m triumphant loop sting)
    { beat: 60.0, dur: 2.5, midi: 78, vel: 1.0 },
    { beat: 62.5, dur: 0.5, midi: 74, vel: 0.92 },
    { beat: 63.0, dur: 0.5, midi: 73, vel: 0.94 },
    { beat: 63.5, dur: 0.5, midi: 71, vel: 0.92 },
  ];

  for (const n of melody) {
    renderFierceBowedLead(mix, n.beat, n.dur, n.midi, n.vel * 0.21, secPerBeat);
    if (n.beat >= 32) {
      renderFierceBowedLead(mix, n.beat, n.dur, n.midi - 12, n.vel * 0.1, secPerBeat);
    }
  }

  applyDarkChamberReverb(mix, 0.11, 0.19, 0.14);
  normalizeAndSoftLimit(mix, 0.72);
  return mix;
}

class MusicPlayerImpl {
  private lobbyBuffer: AudioBuffer | null = null;
  private battleBuffer: AudioBuffer | null = null;
  private lobbyGain: GainNode | null = null;
  private battleGain: GainNode | null = null;
  private lobbySource: AudioBufferSourceNode | null = null;
  private battleSource: AudioBufferSourceNode | null = null;
  private battleBlend = 0;
  private wasInBattle = false;
  private started = false;
  private schedulingSynth = false;

  init(): void {
    AudioEngine.onUnlocked(() => {
      this.scheduleAsyncComposition();
    });
  }

  private scheduleAsyncComposition(): void {
    if (this.schedulingSynth || this.started) return;
    this.schedulingSynth = true;

    const ctx = AudioEngine.ensureContext();
    if (!ctx) return;

    setTimeout(() => {
      const lobbySamples = composeTavernForgeLobbyTheme();
      const lBuf = ctx.createBuffer(1, lobbySamples.length, SAMPLE_RATE);
      lBuf.getChannelData(0).set(lobbySamples);
      this.lobbyBuffer = lBuf;
      this.startLobbyIfReady();

      setTimeout(() => {
        const battleSamples = composeRelicClashBattleTheme();
        const bBuf = ctx.createBuffer(1, battleSamples.length, SAMPLE_RATE);
        bBuf.getChannelData(0).set(battleSamples);
        this.battleBuffer = bBuf;
        this.startBattleIfNeeded();
      }, 40);
    }, 30);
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
    this.started = true;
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
    let baseGain = clamp01(master * musicVol) * MUSIC_MIX_SCALE;
    if (isPaused) baseGain *= 0.5;

    const lobbyVol = Math.cos(this.battleBlend * Math.PI * 0.5) * baseGain;
    const battleVol = Math.sin(this.battleBlend * Math.PI * 0.5) * baseGain;

    this.lobbyGain.gain.value = lobbyVol;
    this.battleGain.gain.value = battleVol;
  }
}

export const MusicPlayer = new MusicPlayerImpl();
