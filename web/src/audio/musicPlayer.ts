import { ConfigManager } from '../config/configManager';
import { AudioEngine } from './audioEngine';

const SAMPLE_RATE = 44100;
const MUSIC_MIX_SCALE = 0.36;

interface NoteEvent {
  beat: number;
  dur: number;
  midi: number;
  vel: number;
  graceMidi?: number;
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
  const idx = ((rawIdx % len) + len) % len;
  mix[idx] += val;
}

// ============================================================================
// PHYSICAL-MODELING MEDIEVAL ACOUSTIC SYNTHESIZERS
// ============================================================================

/**
 * Fractional-delay Karplus-Strong physical waveguide plucked-string synthesizer.
 * Models finger/plectrum pluck position, wooden soundboard resonance, and natural string damping.
 */
function renderKarplusString(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  decaySec: number,
  brightness: number,
  pluckPos: number,
  rng: () => number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const period = SAMPLE_RATE / freq;
  const bufLen = Math.max(4, Math.floor(period));
  const frac = period - bufLen;

  const raw = new Float32Array(bufLen);
  const delay = new Float32Array(bufLen);

  let prevNoise = 0;
  for (let k = 0; k < bufLen; k++) {
    const white = rng() * 2 - 1;
    const smooth = 0.65 * white + 0.35 * prevNoise;
    prevNoise = white;
    const arch = Math.sin(((k + 0.5) / bufLen) * Math.PI);
    raw[k] = smooth * (0.45 + 0.55 * arch);
  }

  const pluckOffset = Math.max(1, Math.round(bufLen * pluckPos));
  let mean = 0;
  for (let k = 0; k < bufLen; k++) {
    const notch = raw[(k + pluckOffset) % bufLen];
    const v = raw[k] - notch * 0.55;
    delay[k] = v;
    mean += v;
  }
  mean /= bufLen;
  for (let k = 0; k < bufLen; k++) {
    delay[k] -= mean;
  }

  const decayFactor = clamp(Math.pow(0.001, 1 / Math.max(8, decaySec * freq)), 0.985, 0.9992);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteSec = durBeats * secPerBeat + Math.min(0.6, decaySec * 0.25);
  const count = Math.max(16, Math.round(noteSec * SAMPLE_RATE));
  const attackSamples = Math.max(1, Math.round(0.0025 * SAMPLE_RATE));
  const tailSamples = Math.max(1, Math.round(0.04 * SAMPLE_RATE));
  const tailStart = Math.max(0, count - tailSamples);

  let ptr = 0;
  let prevSample = delay[bufLen - 1];
  let bodyLp = 0;

  for (let i = 0; i < count; i++) {
    const nextPtr = ptr + 1 < bufLen ? ptr + 1 : 0;
    const cur = delay[ptr];
    const next = delay[nextPtr];
    const interp = cur * (1 - frac) + next * frac;
    const filtered = (interp * brightness + prevSample * (1 - brightness)) * decayFactor;
    prevSample = filtered;
    delay[ptr] = filtered;
    ptr = nextPtr;

    bodyLp += 0.22 * (interp - bodyLp);
    const out = interp * 0.72 + bodyLp * 0.28;
    const att = i < attackSamples ? i / attackSamples : 1;
    const rel = i > tailStart ? (count - i) / tailSamples : 1;

    addSample(mix, start + i, out * att * rel * amp);
  }
}

/**
 * Velvety finger-plucked Celtic / Medieval Lever Harp.
 */
function renderCelticHarp(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  renderKarplusString(mix, startBeat, durBeats, midi, amp, secPerBeat, 2.7, 0.5, 0.28, rng);
}

/**
 * Lush sweeping rolled harp chord across 3-5 strings.
 */
function renderHarpRoll(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midis: readonly number[],
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const staggerBeats = 0.042 / secPerBeat;
  for (let i = 0; i < midis.length; i++) {
    renderCelticHarp(mix, startBeat + i * staggerBeats, durBeats, midis[i], amp, secPerBeat, rng);
  }
}

/**
 * Crisp woody Renaissance / Medieval Lute.
 */
function renderMedievalLute(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  renderKarplusString(mix, startBeat, durBeats, midi, amp, secPerBeat, 1.05, 0.64, 0.14, rng);
}

/**
 * Breathy wooden Celtic flute / recorder with optional grace-note ornament.
 */
function renderMedievalFlute(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number,
  graceMidi?: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const graceFreq = graceMidi !== undefined ? midiToFreq(graceMidi) : freq;
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.085) * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;
  let hp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.028);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.085) : 1;
    const sustain = lerp(1, 0.84, clamp01(t / Math.max(0.18, noteDur)));
    const env = attack * release * sustain;

    const baseFreq =
      graceMidi !== undefined && t < 0.045 ? lerp(graceFreq, freq, clamp01(t / 0.045)) : freq;
    const vibDepth = clamp01((t - 0.15) / 0.18) * 0.004;
    const instFreq = baseFreq * (1 + Math.sin(2 * Math.PI * 5.1 * t) * vibDepth);
    phase += (2 * Math.PI * instFreq) / SAMPLE_RATE;

    const tone =
      Math.sin(phase) * 0.78 +
      Math.sin(phase * 2) * 0.16 +
      Math.sin(phase * 3) * 0.045 +
      Math.sin(phase * 4) * 0.015;

    const white = rng() * 2 - 1;
    lp += 0.36 * (white - lp);
    hp += 0.11 * (lp - hp);
    const bandAir = lp - hp;
    const breath = bandAir * (0.042 + 0.11 * Math.exp(-t * 38));

    addSample(mix, start + i, (tone + breath) * env * amp);
  }
}

/**
 * Warm acoustic medieval bowed string (cello when brightnessAlpha=0.12, folk fiddle when 0.26).
 */
function renderBowedVielle(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  brightnessAlpha: number,
  rng: () => number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.065) * SAMPLE_RATE);
  const attackSec = brightnessAlpha > 0.2 ? 0.018 : 0.032;

  let phase = 0;
  let bodyLp = 0;
  let rosinLp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / attackSec);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.065) : 1;
    const env = attack * release * lerp(1, 0.85, clamp01(t / Math.max(0.14, noteDur)));

    const vib = 1 + Math.sin(2 * Math.PI * 5.4 * t) * clamp01((t - 0.1) / 0.14) * 0.0045;
    phase += (2 * Math.PI * freq * vib) / SAMPLE_RATE;

    const harmonicSum =
      Math.sin(phase) * 0.48 +
      Math.sin(phase * 2) * 0.24 +
      Math.sin(phase * 3) * 0.14 +
      Math.sin(phase * 4) * 0.08 +
      Math.sin(phase * 5) * 0.045 +
      Math.sin(phase * 6) * 0.025;

    rosinLp += 0.28 * ((rng() * 2 - 1) - rosinLp);
    const raw = harmonicSum + rosinLp * 0.02;
    bodyLp += brightnessAlpha * (raw - bodyLp);

    addSample(mix, start + i, bodyLp * env * amp);
  }
}

/**
 * Noble medieval hunting / war horn with ensemble warmth.
 */
function renderMedievalHorn(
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
  const count = Math.round((noteDur + 0.075) * SAMPLE_RATE);
  let p1 = 0;
  let p2 = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.028);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.075) : 1;
    const env = attack * release * lerp(1, 0.84, clamp01(t / Math.max(0.16, noteDur)));
    const bloom = clamp01(t / 0.04) * (0.55 + 0.45 * Math.exp(-t * 3.0));

    const vib = 1 + Math.sin(2 * Math.PI * 5.0 * t) * clamp01((t - 0.12) / 0.16) * 0.0036;
    p1 += (2 * Math.PI * freq * vib) / SAMPLE_RATE;
    p2 += (2 * Math.PI * freq * 1.0018 * vib) / SAMPLE_RATE;

    const fund = (Math.sin(p1) + Math.sin(p2)) * 0.29;
    const sample =
      fund +
      Math.sin(p1 * 2) * (0.26 + 0.08 * bloom) +
      Math.sin(p1 * 3) * (0.12 + 0.06 * bloom) +
      Math.sin(p1 * 4) * (0.04 * bloom);

    addSample(mix, start + i, Math.tanh(sample * 1.1) * env * amp);
  }
}

/**
 * Warm goatskin bodhran frame drum (thumb thump or wooden rim tap).
 */
function renderBodhran(
  mix: Float32Array,
  startBeat: number,
  isAccent: boolean,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const dur = isAccent ? 0.2 : 0.1;
  const count = Math.round(dur * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const f = isAccent ? lerp(108, 55, clamp01(t / 0.075)) : lerp(210, 132, clamp01(t / 0.04));
    phase += (2 * Math.PI * f) / SAMPLE_RATE;
    const skin = Math.sin(phase) * Math.exp(-t * (isAccent ? 17 : 34));

    const white = rng() * 2 - 1;
    lp += 0.2 * (white - lp);
    const tap = lp * Math.exp(-t * 50) * (isAccent ? 0.24 : 0.52);

    addSample(mix, start + i, (skin * 0.8 + tap) * clamp01(t / 0.003) * amp);
  }
}

/**
 * Deep calfskin medieval naker kettledrum.
 */
function renderNakerDrum(
  mix: Float32Array,
  startBeat: number,
  startHz: number,
  endHz: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.25 * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const env = clamp01(t / 0.003) * Math.exp(-t * 13.5);
    const freq = lerp(startHz, endHz, Math.pow(clamp01(t / 0.09), 0.7));
    phase += (2 * Math.PI * freq) / SAMPLE_RATE;
    const body = Math.tanh(Math.sin(phase) * 1.25);

    const white = rng() * 2 - 1;
    lp += 0.24 * (white - lp);
    const beater = lp * Math.exp(-t * 60) * 0.38;

    addSample(mix, start + i, (body * 0.88 + beater) * env * amp);
  }
}

/**
 * Wood-shell marching medieval field tabor with soft gut snare buzz.
 */
function renderFieldTabor(
  mix: Float32Array,
  startBeat: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.15 * SAMPLE_RATE);
  let lp = 0;
  let hp = 0;
  let phase = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const shellFreq = lerp(198, 134, clamp01(t / 0.045));
    phase += (2 * Math.PI * shellFreq) / SAMPLE_RATE;
    const shell = Math.sin(phase) * Math.exp(-t * 23) * 0.64;

    const white = rng() * 2 - 1;
    lp += 0.44 * (white - lp);
    hp += 0.16 * (lp - hp);
    const gutBuzz = (lp - hp) * Math.exp(-t * 26) * 0.66;

    addSample(mix, start + i, (shell + gutBuzz) * clamp01(t / 0.002) * amp);
  }
}

/**
 * Soft medieval bronze-jingle timbrel shimmer.
 */
function renderTimbrel(
  mix: Float32Array,
  startBeat: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(0.095 * SAMPLE_RATE);
  let lp = 0;
  let hp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const env = clamp01(t / 0.0025) * Math.exp(-t * 40);

    const jingles =
      Math.sin(2 * Math.PI * 3080 * t) * 0.26 +
      Math.sin(2 * Math.PI * 4260 * t) * 0.22 +
      Math.sin(2 * Math.PI * 5590 * t) * 0.16 +
      Math.sin(2 * Math.PI * 6910 * t) * 0.1;

    const white = rng() * 2 - 1;
    lp += 0.7 * (white - lp);
    hp += 0.45 * (lp - hp);
    const shimmer = (lp - hp) * 0.55;

    addSample(mix, start + i, (jingles + shimmer) * env * amp);
  }
}

/**
 * Resonant medieval abbey / castle bronze bell.
 */
function renderChapelBell(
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

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.004);
    const bell =
      Math.sin(2 * Math.PI * freq * 1.0 * t) * Math.exp(-t * 1.8) * 0.46 +
      Math.sin(2 * Math.PI * freq * 2.0 * t) * Math.exp(-t * 3.2) * 0.28 +
      Math.sin(2 * Math.PI * freq * 2.4 * t) * Math.exp(-t * 4.0) * 0.18 +
      Math.sin(2 * Math.PI * freq * 3.0 * t) * Math.exp(-t * 5.5) * 0.11 +
      Math.sin(2 * Math.PI * freq * 4.2 * t) * Math.exp(-t * 7.5) * 0.06;

    addSample(mix, start + i, bell * attack * amp);
  }
}

/**
 * Warm bowed medieval hurdy-gurdy open-fifth drone with subtle wooden wheel rosin
 * and rhythmic trompette buzz pulses on strong beats.
 */
function renderHurdyGurdyDrone(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  rootMidi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  if (amp <= 0.0001) return;
  const f1 = midiToFreq(rootMidi);
  const f5 = midiToFreq(rootMidi + 7);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.08) * SAMPLE_RATE);
  let p1 = 0;
  let p5 = 0;
  let lp = 0;
  let rosinLp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.045);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.08) : 1;
    const beatPos = t / secPerBeat;
    const trompette = 1 + Math.max(0, Math.sin(Math.PI * beatPos * 2)) * 0.14;

    p1 += (2 * Math.PI * f1) / SAMPLE_RATE;
    p5 += (2 * Math.PI * f5) / SAMPLE_RATE;

    const rootHarm =
      Math.sin(p1) * 0.45 +
      Math.sin(p1 * 2) * 0.28 +
      Math.sin(p1 * 3) * 0.16 +
      Math.sin(p1 * 4) * 0.08;
    const fifthHarm = Math.sin(p5) * 0.34 + Math.sin(p5 * 2) * 0.16 + Math.sin(p5 * 3) * 0.07;

    rosinLp += 0.22 * ((rng() * 2 - 1) - rosinLp);
    const raw = (rootHarm + fifthHarm * 0.72) * trompette + rosinLp * 0.03;
    lp += 0.14 * (raw - lp);

    addSample(mix, start + i, lp * attack * release * amp);
  }
}

/**
 * Double-reed medieval shawm / bagpipe chanter with nasal woodwind formant shaping
 * and crisp grace-note cuts.
 */
function renderMedievalShawm(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number,
  graceMidi?: number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const graceFreq = graceMidi !== undefined ? midiToFreq(graceMidi) : freq;
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.06) * SAMPLE_RATE);
  let phase = 0;
  let bodyLp = 0;
  let bodyHp = 0;
  let reedLp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.016);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.06) : 1;
    const env = attack * release * lerp(1, 0.88, clamp01(t / Math.max(0.14, noteDur)));

    const baseFreq =
      graceMidi !== undefined && t < 0.036 ? lerp(graceFreq, freq, clamp01(t / 0.036)) : freq;
    const vib = 1 + Math.sin(2 * Math.PI * 5.6 * t) * clamp01((t - 0.12) / 0.15) * 0.0042;
    phase += (2 * Math.PI * baseFreq * vib) / SAMPLE_RATE;

    // Double-reed harmonic spectrum emphasizing 2nd/3rd/4th formants
    const reed =
      Math.sin(phase) * 0.34 +
      Math.sin(phase * 2) * 0.36 +
      Math.sin(phase * 3) * 0.25 +
      Math.sin(phase * 4) * 0.15 +
      Math.sin(phase * 5) * 0.08;

    reedLp += 0.3 * ((rng() * 2 - 1) - reedLp);
    const raw = reed + reedLp * (0.03 + 0.06 * Math.exp(-t * 36));
    bodyLp += 0.32 * (raw - bodyLp);
    bodyHp += 0.04 * (bodyLp - bodyHp);
    const shaped = Math.tanh((bodyLp - bodyHp * 0.35) * 1.15);

    addSample(mix, start + i, shaped * env * amp);
  }
}

/**
 * Shimmering double-course medieval hammered dulcimer / psaltery.
 */
function renderHammeredDulcimer(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  renderKarplusString(mix, startBeat, durBeats, midi, amp * 0.78, secPerBeat, 1.55, 0.76, 0.18, rng);
  renderKarplusString(mix, startBeat + 0.008, durBeats, midi + 12, amp * 0.32, secPerBeat, 1.15, 0.8, 0.22, rng);
}

/**
 * Schroeder 4-parallel damped comb + 2-series allpass stone-hall reverberation.
 * Pre-warms on the final 1.8s of the loop so reverb tails wrap 100% seamlessly.
 */
function applyCathedralReverb(mix: Float32Array, wet: number): void {
  const n = mix.length;
  const dry = new Float32Array(mix);

  const combLens = [1310, 1636, 1813, 1927];
  const feedback = 0.74;
  const damp = 0.36;
  const dampInv = 1 - damp;

  const c0 = new Float32Array(combLens[0]);
  const c1 = new Float32Array(combLens[1]);
  const c2 = new Float32Array(combLens[2]);
  const c3 = new Float32Array(combLens[3]);
  let p0 = 0;
  let p1 = 0;
  let p2 = 0;
  let p3 = 0;
  let lp0 = 0;
  let lp1 = 0;
  let lp2 = 0;
  let lp3 = 0;

  const apLen0 = 221;
  const apLen1 = 75;
  const apGain = 0.5;
  const ap0 = new Float32Array(apLen0);
  const ap1 = new Float32Array(apLen1);
  let apPtr0 = 0;
  let apPtr1 = 0;

  const warmSamples = Math.min(n, Math.round(1.8 * SAMPLE_RATE));
  const totalPass = warmSamples + n;

  for (let step = 0; step < totalPass; step++) {
    const idx = step < warmSamples ? n - warmSamples + step : step - warmSamples;
    const x = dry[idx];

    const y0 = c0[p0];
    lp0 = y0 * dampInv + lp0 * damp;
    c0[p0] = x + lp0 * feedback;
    p0 = p0 + 1 < combLens[0] ? p0 + 1 : 0;

    const y1 = c1[p1];
    lp1 = y1 * dampInv + lp1 * damp;
    c1[p1] = x + lp1 * feedback;
    p1 = p1 + 1 < combLens[1] ? p1 + 1 : 0;

    const y2 = c2[p2];
    lp2 = y2 * dampInv + lp2 * damp;
    c2[p2] = x + lp2 * feedback;
    p2 = p2 + 1 < combLens[2] ? p2 + 1 : 0;

    const y3 = c3[p3];
    lp3 = y3 * dampInv + lp3 * damp;
    c3[p3] = x + lp3 * feedback;
    p3 = p3 + 1 < combLens[3] ? p3 + 1 : 0;

    const combSum = (y0 + y1 + y2 + y3) * 0.25;

    const bufA = ap0[apPtr0];
    const outA = -combSum + bufA;
    ap0[apPtr0] = combSum + bufA * apGain;
    apPtr0 = apPtr0 + 1 < apLen0 ? apPtr0 + 1 : 0;

    const bufB = ap1[apPtr1];
    const outB = -outA + bufB;
    ap1[apPtr1] = outA + bufB * apGain;
    apPtr1 = apPtr1 + 1 < apLen1 ? apPtr1 + 1 : 0;

    if (step >= warmSamples) {
      mix[idx] = x * (1 - wet * 0.35) + outB * wet;
    }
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
// TRACK 1: MENU / LOBBY THEME ("Harp of the Golden Keep")
// Key: D Dorian | Meter: 6/8 Flowing Medieval Ballad (186 8ths/min) | 16 Bars (96 steps)
// ============================================================================
export function composeMedievalTavernLobbyTheme(): Float32Array {
  const stepsPerMin = 186;
  const totalSteps = 96;
  const secPerStep = 60 / stepsPerMin;
  const totalSamples = Math.round(totalSteps * secPerStep * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const rng = createRng(1404);

  // [lowRoot, lowFifth, midRoot, midThird, highFifth, highOct]
  const chords = [
    [50, 57, 62, 65, 69, 74], // 0: Dm
    [48, 55, 60, 64, 67, 72], // 1: C
    [50, 57, 62, 65, 69, 74], // 2: Dm
    [45, 52, 57, 60, 64, 69], // 3: Am
    [41, 48, 53, 57, 60, 65], // 4: F
    [43, 50, 55, 59, 62, 67], // 5: G (Dorian IV)
    [48, 55, 60, 64, 67, 72], // 6: C
    [45, 52, 57, 60, 64, 69], // 7: Am

    [41, 48, 53, 57, 60, 65], // 8: F
    [48, 55, 60, 64, 67, 72], // 9: C
    [43, 50, 55, 59, 62, 67], // 10: G (Dorian IV)
    [50, 57, 62, 65, 69, 74], // 11: Dm
    [41, 48, 53, 57, 60, 65], // 12: F
    [43, 50, 55, 59, 62, 67], // 13: G
    [48, 55, 60, 64, 67, 72], // 14: C (modal bVII)
    [50, 57, 62, 65, 69, 74], // 15: Dm
  ];

  // Sweeping 6/8 two-octave harp arpeggio contour: [root, 5th, oct, 3rd, high5th, oct]
  const harpVels = [0.22, 0.16, 0.19, 0.21, 0.17, 0.15];

  for (let bar = 0; bar < 16; bar++) {
    const barStep = bar * 6;
    const ch = chords[bar];

    // 1. Celtic / Medieval Harp (Star Voice): rolled chord anchor + sweeping 6/8 arpeggio
    renderHarpRoll(mix, barStep + 0.0, 5.5, [ch[0], ch[1], ch[2]], 0.14, secPerStep, rng);
    for (let s = 0; s < 6; s++) {
      renderCelticHarp(mix, barStep + s, 4.5, ch[s], harpVels[s], secPerStep, rng);
    }

    // Glistening upper-register harp chimes on Phrase A phrase rests
    if (bar === 1 || bar === 3 || bar === 6 || bar === 7) {
      renderCelticHarp(mix, barStep + 4.0, 3.8, ch[4] + 12, 0.13, secPerStep, rng);
      renderCelticHarp(mix, barStep + 5.0, 3.5, ch[5] + 12, 0.11, secPerStep, rng);
    }

    // 2. Warm bowed cello / vielle bass accompaniment
    renderBowedVielle(mix, barStep + 0.0, 3.0, ch[0] - 12, 0.14, secPerStep, 0.12, rng);
    renderBowedVielle(mix, barStep + 3.0, 2.8, ch[1] - 12, 0.11, secPerStep, 0.12, rng);

    // 3. Delicate Renaissance lute counterpoint in Phrase B
    if (bar >= 8) {
      renderMedievalLute(mix, barStep + 1.5, 1.5, ch[3], 0.11, secPerStep, rng);
      renderMedievalLute(mix, barStep + 3.0, 1.8, ch[2], 0.12, secPerStep, rng);
      renderMedievalLute(mix, barStep + 4.5, 1.4, ch[4], 0.1, secPerStep, rng);
    }

    // 4. Understated warm bodhran & soft timbrel
    renderBodhran(mix, barStep + 0.0, true, 0.13, secPerStep, rng);
    renderBodhran(mix, barStep + 3.0, false, 0.065, secPerStep, rng);
    renderBodhran(mix, barStep + 5.0, false, 0.055, secPerStep, rng);
    if (bar >= 8) {
      renderTimbrel(mix, barStep + 3.0, 0.045, secPerStep, rng);
    }
  }

  // 5. Lyrical D Dorian Wooden Celtic Flute Melody with medieval grace ornaments
  const melody: NoteEvent[] = [
    // Bar 0 (Dm)
    { beat: 0.0, dur: 1.5, midi: 74, vel: 0.94 },
    { beat: 1.5, dur: 0.5, midi: 76, vel: 0.88 },
    { beat: 2.0, dur: 1.0, midi: 77, vel: 0.92 },
    { beat: 3.0, dur: 2.0, midi: 81, vel: 0.98, graceMidi: 79 },
    { beat: 5.0, dur: 1.0, midi: 79, vel: 0.9 },

    // Bar 1 (C)
    { beat: 6.0, dur: 2.0, midi: 79, vel: 0.94 },
    { beat: 8.0, dur: 1.0, midi: 76, vel: 0.88 },
    { beat: 9.0, dur: 2.0, midi: 72, vel: 0.9 },
    { beat: 11.0, dur: 1.0, midi: 76, vel: 0.86 },

    // Bar 2 (Dm)
    { beat: 12.0, dur: 1.5, midi: 77, vel: 0.95 },
    { beat: 13.5, dur: 0.5, midi: 79, vel: 0.88 },
    { beat: 14.0, dur: 1.0, midi: 81, vel: 0.96 },
    { beat: 15.0, dur: 2.0, midi: 77, vel: 0.92 },
    { beat: 17.0, dur: 1.0, midi: 74, vel: 0.86 },

    // Bar 3 (Am)
    { beat: 18.0, dur: 3.0, midi: 76, vel: 0.94, graceMidi: 77 },
    { beat: 21.0, dur: 2.0, midi: 72, vel: 0.86 },
    { beat: 23.0, dur: 1.0, midi: 74, vel: 0.88 },

    // Bar 4 (F)
    { beat: 24.0, dur: 2.0, midi: 81, vel: 0.96 },
    { beat: 26.0, dur: 1.0, midi: 79, vel: 0.9 },
    { beat: 27.0, dur: 2.0, midi: 77, vel: 0.92 },
    { beat: 29.0, dur: 1.0, midi: 81, vel: 0.94 },

    // Bar 5 (G - Dorian natural B5=83)
    { beat: 30.0, dur: 2.0, midi: 83, vel: 0.98, graceMidi: 81 },
    { beat: 32.0, dur: 1.0, midi: 81, vel: 0.92 },
    { beat: 33.0, dur: 2.0, midi: 79, vel: 0.94 },
    { beat: 35.0, dur: 1.0, midi: 81, vel: 0.92 },

    // Bar 6 (C)
    { beat: 36.0, dur: 1.5, midi: 79, vel: 0.94 },
    { beat: 37.5, dur: 0.5, midi: 81, vel: 0.9 },
    { beat: 38.0, dur: 1.0, midi: 79, vel: 0.92 },
    { beat: 39.0, dur: 2.0, midi: 76, vel: 0.88 },
    { beat: 41.0, dur: 1.0, midi: 79, vel: 0.9 },

    // Bar 7 (Am)
    { beat: 42.0, dur: 3.0, midi: 81, vel: 0.96 },
    { beat: 45.0, dur: 2.0, midi: 76, vel: 0.88 },
    { beat: 47.0, dur: 1.0, midi: 79, vel: 0.9 },

    // Phrase B: Soaring Court Ballad
    // Bar 8 (F)
    { beat: 48.0, dur: 2.0, midi: 84, vel: 1.0, graceMidi: 81 },
    { beat: 50.0, dur: 1.0, midi: 81, vel: 0.94 },
    { beat: 51.0, dur: 1.5, midi: 77, vel: 0.92 },
    { beat: 52.5, dur: 0.5, midi: 79, vel: 0.88 },
    { beat: 53.0, dur: 1.0, midi: 81, vel: 0.94 },

    // Bar 9 (C)
    { beat: 54.0, dur: 2.0, midi: 79, vel: 0.94 },
    { beat: 56.0, dur: 1.0, midi: 76, vel: 0.88 },
    { beat: 57.0, dur: 2.0, midi: 84, vel: 0.98 },
    { beat: 59.0, dur: 1.0, midi: 83, vel: 0.94 },

    // Bar 10 (G)
    { beat: 60.0, dur: 1.5, midi: 83, vel: 0.98 },
    { beat: 61.5, dur: 0.5, midi: 84, vel: 0.94 },
    { beat: 62.0, dur: 1.0, midi: 86, vel: 1.0, graceMidi: 84 },
    { beat: 63.0, dur: 2.0, midi: 83, vel: 0.94 },
    { beat: 65.0, dur: 1.0, midi: 79, vel: 0.9 },

    // Bar 11 (Dm)
    { beat: 66.0, dur: 3.0, midi: 81, vel: 0.98 },
    { beat: 69.0, dur: 2.0, midi: 77, vel: 0.9 },
    { beat: 71.0, dur: 1.0, midi: 79, vel: 0.92 },

    // Bar 12 (F)
    { beat: 72.0, dur: 2.0, midi: 81, vel: 0.96 },
    { beat: 74.0, dur: 1.0, midi: 84, vel: 0.98 },
    { beat: 75.0, dur: 2.0, midi: 81, vel: 0.94 },
    { beat: 77.0, dur: 1.0, midi: 77, vel: 0.88 },

    // Bar 13 (G)
    { beat: 78.0, dur: 2.0, midi: 79, vel: 0.94 },
    { beat: 80.0, dur: 1.0, midi: 83, vel: 0.96 },
    { beat: 81.0, dur: 2.0, midi: 86, vel: 1.0, graceMidi: 83 },
    { beat: 83.0, dur: 1.0, midi: 83, vel: 0.94 },

    // Bar 14 (C)
    { beat: 84.0, dur: 1.5, midi: 84, vel: 0.98 },
    { beat: 85.5, dur: 0.5, midi: 83, vel: 0.92 },
    { beat: 86.0, dur: 1.0, midi: 81, vel: 0.94 },
    { beat: 87.0, dur: 2.0, midi: 79, vel: 0.92 },
    { beat: 89.0, dur: 1.0, midi: 76, vel: 0.88 },

    // Bar 15 (Dm - gentle modal resolve)
    { beat: 90.0, dur: 4.8, midi: 74, vel: 0.96 },
  ];

  for (const n of melody) {
    renderMedievalFlute(mix, n.beat, n.dur, n.midi, n.vel * 0.21, secPerStep, rng, n.graceMidi);
    if (n.beat >= 48 && n.beat % 3 === 0) {
      renderCelticHarp(mix, n.beat, Math.max(2.5, n.dur), n.midi, n.vel * 0.14, secPerStep, rng);
    }
  }

  applyCathedralReverb(mix, 0.24);
  normalizeAndSoftLimit(mix, 0.68);
  return mix;
}

// ============================================================================
// TRACK 2: IN-GAME BATTLE THEME ("Tourney of the Iron Crown")
// Key: D Dorian | Meter: 4/4 Energetic Medieval Battle Dance | 138 BPM | 16 Bars (64 Beats)
// ============================================================================
export function composeMedievalSiegeBattleTheme(): Float32Array {
  const bpm = 138;
  const totalBeats = 64;
  const secPerBeat = 60 / bpm;
  const totalSamples = Math.round(totalBeats * secPerBeat * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const rng = createRng(1909);

  // True D Dorian modal chord progression (D, E, F, G, A, B-natural, C)
  // [lowRoot, lowFifth, midRoot, midThird]
  const chords: number[][] = [
    [38, 45, 50, 53], // 0: Dm
    [38, 45, 50, 53], // 1: Dm
    [36, 43, 48, 52], // 2: C (bVII)
    [38, 45, 50, 53], // 3: Dm
    [43, 50, 55, 59], // 4: G (Dorian IV with natural B!)
    [41, 48, 53, 57], // 5: F
    [36, 43, 48, 52], // 6: C
    [38, 45, 50, 53], // 7: Dm

    [41, 48, 53, 57], // 8: F
    [36, 43, 48, 52], // 9: C
    [43, 50, 55, 59], // 10: G (Dorian IV)
    [38, 45, 50, 53], // 11: Dm
    [41, 48, 53, 57], // 12: F
    [43, 50, 55, 59], // 13: G
    [36, 43, 48, 52], // 14: C -> modal turnaround
    [38, 45, 50, 53], // 15: Dm
  ];

  // 1. Continuous Hurdy-Gurdy D2+A2 open-fifth modal drone anchoring the entire track
  renderHurdyGurdyDrone(mix, 0.0, 32.0, 38, 0.11, secPerBeat, rng);
  renderHurdyGurdyDrone(mix, 32.0, 32.0, 38, 0.145, secPerBeat, rng);

  for (let bar = 0; bar < 16; bar++) {
    const barBeat = bar * 4;
    const ch = chords[bar];

    // 2. Energetic Medieval Lute "Tourdion / Saltarello" open-fifth strum & arpeggio
    const lutePattern = [0, 0.5, 1.0, 1.5, 2.0, 2.5, 3.0, 3.5];
    for (let s = 0; s < lutePattern.length; s++) {
      const b = barBeat + lutePattern[s];
      let note = ch[2];
      if (s === 1 || s === 5) note = ch[2] + 7;
      else if (s === 2 || s === 6) note = ch[2] + 12;
      else if (s === 3 || s === 7) note = ch[3] + 12;
      const amp = s === 0 || s === 3 || s === 6 ? 0.165 : 0.11;
      renderMedievalLute(mix, b, 0.85, note, amp, secPerBeat, rng);
      if (s === 0 || s === 4) {
        renderMedievalLute(mix, b + 0.02, 1.0, ch[2] + 7, 0.1, secPerBeat, rng);
      }
    }

    // 3. Hammered Dulcimer sparkling medieval ostinato on off-beats & 8ths
    for (let s = 0; s < 8; s++) {
      if (s === 1 || s === 3 || s === 4 || s === 6 || s === 7) {
        const dNote = s === 4 ? ch[2] + 19 : s === 7 ? ch[3] + 12 : ch[2] + 12;
        renderHammeredDulcimer(mix, barBeat + s * 0.5, 1.1, dNote, 0.095, secPerBeat, rng);
      }
    }

    // 4. Celtic Harp rolled modal chords on phrase entrances
    if (bar === 0 || bar === 4 || bar === 8 || bar === 12 || bar === 14) {
      renderHarpRoll(
        mix,
        barBeat,
        2.5,
        [ch[2], ch[2] + 7, ch[2] + 12],
        0.135,
        secPerBeat,
        rng
      );
    }

    // 5. Bowed Cello / Vielle open-fifth medieval bass ostinato
    renderBowedVielle(mix, barBeat + 0.0, 0.9, ch[0], 0.19, secPerBeat, 0.12, rng);
    renderBowedVielle(mix, barBeat + 1.0, 0.45, ch[1], 0.16, secPerBeat, 0.12, rng);
    renderBowedVielle(mix, barBeat + 1.5, 0.45, ch[0], 0.17, secPerBeat, 0.12, rng);
    renderBowedVielle(mix, barBeat + 2.0, 0.9, ch[0], 0.19, secPerBeat, 0.12, rng);
    renderBowedVielle(mix, barBeat + 3.0, 0.45, ch[1], 0.17, secPerBeat, 0.12, rng);
    renderBowedVielle(mix, barBeat + 3.5, 0.45, ch[2], 0.16, secPerBeat, 0.12, rng);

    // 6. Noble Hunting Horn open-fifth fanfare swells on phrase entrances
    if (bar === 0 || bar === 4 || bar === 8 || bar === 10 || bar === 12 || bar === 14) {
      const hornAmp = bar >= 8 ? 0.135 : 0.11;
      renderMedievalHorn(mix, barBeat, 1.4, ch[2], hornAmp, secPerBeat);
      renderMedievalHorn(mix, barBeat, 1.4, ch[2] + 7, hornAmp * 0.8, secPerBeat);
    }

    // 7. Authentic Medieval Dance/March Percussion (Bodhran + Naker + Pipe-and-Tabor + Timbrel)
    renderNakerDrum(mix, barBeat + 0.0, 118, 48, 0.25, secPerBeat, rng);
    renderBodhran(mix, barBeat + 0.0, true, 0.21, secPerBeat, rng);
    renderBodhran(mix, barBeat + 0.75, false, 0.11, secPerBeat, rng);
    renderNakerDrum(mix, barBeat + 1.5, 114, 50, 0.2, secPerBeat, rng);
    renderNakerDrum(mix, barBeat + 2.0, 122, 48, 0.23, secPerBeat, rng);
    renderBodhran(mix, barBeat + 2.5, false, 0.12, secPerBeat, rng);
    renderNakerDrum(mix, barBeat + 3.25, 128, 52, 0.18, secPerBeat, rng);

    // Pipe-and-tabor crisp dance march accents
    renderFieldTabor(mix, barBeat + 1.0, 0.15, secPerBeat, rng);
    renderFieldTabor(mix, barBeat + 1.5, 0.11, secPerBeat, rng);
    renderFieldTabor(mix, barBeat + 2.75, 0.13, secPerBeat, rng);
    renderFieldTabor(mix, barBeat + 3.0, 0.16, secPerBeat, rng);

    if (bar % 4 === 3) {
      renderFieldTabor(mix, barBeat + 3.25, 0.15, secPerBeat, rng);
      renderFieldTabor(mix, barBeat + 3.5, 0.19, secPerBeat, rng);
      renderNakerDrum(mix, barBeat + 3.75, 134, 54, 0.24, secPerBeat, rng);
    }

    const timbrelAmp = bar >= 8 ? 0.088 : 0.055;
    renderTimbrel(mix, barBeat + 0.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 1.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 2.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 3.5, timbrelAmp, secPerBeat, rng);
    if (bar >= 8) {
      renderTimbrel(mix, barBeat + 3.75, timbrelAmp * 0.85, secPerBeat, rng);
    }
  }

  // 8. Solemn Bronze Chapel Bell tolls on D4 / A4 at structural turns
  renderChapelBell(mix, 32.0, 5.5, 62, 0.13, secPerBeat); // D4 (bar 8)
  renderChapelBell(mix, 48.0, 5.0, 69, 0.12, secPerBeat); // A4 (bar 12)
  renderChapelBell(mix, 60.0, 4.0, 62, 0.14, secPerBeat); // D4 (bar 15)

  // 9. Ornamented D Dorian Medieval Battle Dance Melody (Flute + Shawm + Folk Fiddle)
  const melody: NoteEvent[] = [
    // Phrase A (Bars 0-7): Nimble Wooden War-Flute & Hammered Dulcimer call
    { beat: 0.0, dur: 1.0, midi: 74, vel: 0.98, graceMidi: 72 },
    { beat: 1.0, dur: 0.5, midi: 77, vel: 0.92 },
    { beat: 1.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 2.0, dur: 1.0, midi: 81, vel: 1.0, graceMidi: 79 },
    { beat: 3.0, dur: 0.5, midi: 79, vel: 0.9 },
    { beat: 3.5, dur: 0.5, midi: 77, vel: 0.9 },

    { beat: 4.0, dur: 0.5, midi: 76, vel: 0.92 },
    { beat: 4.5, dur: 0.5, midi: 77, vel: 0.94 },
    { beat: 5.0, dur: 1.0, midi: 74, vel: 0.98 },
    { beat: 6.0, dur: 1.0, midi: 81, vel: 1.0, graceMidi: 79 },
    { beat: 7.0, dur: 1.0, midi: 74, vel: 0.92 },

    { beat: 8.0, dur: 1.0, midi: 79, vel: 0.98, graceMidi: 77 },
    { beat: 9.0, dur: 0.5, midi: 76, vel: 0.9 },
    { beat: 9.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 10.0, dur: 1.0, midi: 84, vel: 1.0, graceMidi: 83 },
    { beat: 11.0, dur: 0.5, midi: 83, vel: 0.94 },
    { beat: 11.5, dur: 0.5, midi: 81, vel: 0.92 },

    { beat: 12.0, dur: 1.5, midi: 79, vel: 0.96, graceMidi: 81 },
    { beat: 13.5, dur: 0.5, midi: 77, vel: 0.92 },
    { beat: 14.0, dur: 1.0, midi: 76, vel: 0.94 },
    { beat: 15.0, dur: 1.0, midi: 74, vel: 0.98 },

    // Bar 4 (G - bright Dorian natural B5=83!)
    { beat: 16.0, dur: 1.0, midi: 83, vel: 1.0, graceMidi: 81 },
    { beat: 17.0, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 17.5, dur: 0.5, midi: 79, vel: 0.92 },
    { beat: 18.0, dur: 1.0, midi: 83, vel: 1.0 },
    { beat: 19.0, dur: 1.0, midi: 86, vel: 1.0, graceMidi: 84 },

    { beat: 20.0, dur: 1.0, midi: 84, vel: 0.98 },
    { beat: 21.0, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 21.5, dur: 0.5, midi: 79, vel: 0.92 },
    { beat: 22.0, dur: 1.5, midi: 77, vel: 0.96, graceMidi: 79 },
    { beat: 23.5, dur: 0.5, midi: 79, vel: 0.92 },

    { beat: 24.0, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 24.5, dur: 0.5, midi: 81, vel: 0.96 },
    { beat: 25.0, dur: 1.0, midi: 83, vel: 0.98 },
    { beat: 26.0, dur: 1.0, midi: 84, vel: 1.0, graceMidi: 83 },
    { beat: 27.0, dur: 1.0, midi: 79, vel: 0.94 },

    { beat: 28.0, dur: 1.5, midi: 81, vel: 1.0, graceMidi: 79 },
    { beat: 29.5, dur: 0.5, midi: 77, vel: 0.92 },
    { beat: 30.0, dur: 1.0, midi: 76, vel: 0.94 },
    { beat: 31.0, dur: 1.0, midi: 74, vel: 0.98 },

    // Phrase B (Bars 8-15): Shawm + War-Flute + Folk Fiddle Heroic Tourney Climax
    { beat: 32.0, dur: 1.0, midi: 86, vel: 1.0, graceMidi: 84 },
    { beat: 33.0, dur: 0.5, midi: 84, vel: 0.94 },
    { beat: 33.5, dur: 0.5, midi: 81, vel: 0.92 },
    { beat: 34.0, dur: 1.0, midi: 84, vel: 0.98 },
    { beat: 35.0, dur: 1.0, midi: 81, vel: 0.96 },

    { beat: 36.0, dur: 1.0, midi: 79, vel: 0.98, graceMidi: 81 },
    { beat: 37.0, dur: 0.5, midi: 76, vel: 0.92 },
    { beat: 37.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 38.0, dur: 1.5, midi: 84, vel: 1.0, graceMidi: 83 },
    { beat: 39.5, dur: 0.5, midi: 83, vel: 0.94 },

    { beat: 40.0, dur: 1.0, midi: 83, vel: 1.0 },
    { beat: 41.0, dur: 0.5, midi: 84, vel: 0.96 },
    { beat: 41.5, dur: 0.5, midi: 86, vel: 1.0 },
    { beat: 42.0, dur: 1.0, midi: 83, vel: 0.98, graceMidi: 84 },
    { beat: 43.0, dur: 1.0, midi: 79, vel: 0.94 },

    { beat: 44.0, dur: 1.5, midi: 81, vel: 1.0, graceMidi: 79 },
    { beat: 45.5, dur: 0.5, midi: 77, vel: 0.92 },
    { beat: 46.0, dur: 1.0, midi: 79, vel: 0.94 },
    { beat: 47.0, dur: 1.0, midi: 81, vel: 0.98 },

    { beat: 48.0, dur: 0.5, midi: 81, vel: 0.96 },
    { beat: 48.5, dur: 0.5, midi: 84, vel: 0.98 },
    { beat: 49.0, dur: 1.0, midi: 86, vel: 1.0, graceMidi: 84 },
    { beat: 50.0, dur: 1.0, midi: 84, vel: 0.96 },
    { beat: 51.0, dur: 1.0, midi: 81, vel: 0.94 },

    { beat: 52.0, dur: 1.0, midi: 83, vel: 1.0, graceMidi: 81 },
    { beat: 53.0, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 53.5, dur: 0.5, midi: 79, vel: 0.92 },
    { beat: 54.0, dur: 1.0, midi: 83, vel: 0.98 },
    { beat: 55.0, dur: 1.0, midi: 86, vel: 1.0 },

    { beat: 56.0, dur: 1.0, midi: 84, vel: 1.0, graceMidi: 86 },
    { beat: 57.0, dur: 0.5, midi: 83, vel: 0.96 },
    { beat: 57.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 58.0, dur: 1.0, midi: 79, vel: 0.98 },
    { beat: 59.0, dur: 1.0, midi: 84, vel: 1.0 },

    { beat: 60.0, dur: 2.5, midi: 86, vel: 1.0, graceMidi: 84 },
    { beat: 62.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 63.0, dur: 1.0, midi: 79, vel: 0.92 },
  ];

  for (const n of melody) {
    if (n.beat < 32) {
      renderMedievalFlute(mix, n.beat, n.dur, n.midi, n.vel * 0.21, secPerBeat, rng, n.graceMidi);
      renderHammeredDulcimer(mix, n.beat, Math.max(0.8, n.dur), n.midi, n.vel * 0.12, secPerBeat, rng);
      renderBowedVielle(mix, n.beat, n.dur, n.midi - 12, n.vel * 0.11, secPerBeat, 0.24, rng);
    } else {
      renderMedievalShawm(
        mix,
        n.beat,
        n.dur,
        n.midi - 12,
        n.vel * 0.14,
        secPerBeat,
        rng,
        n.graceMidi !== undefined ? n.graceMidi - 12 : undefined
      );
      renderMedievalFlute(mix, n.beat, n.dur, n.midi, n.vel * 0.19, secPerBeat, rng, n.graceMidi);
      renderBowedVielle(mix, n.beat, n.dur, n.midi, n.vel * 0.16, secPerBeat, 0.26, rng);
    }
  }

  applyCathedralReverb(mix, 0.22);
  normalizeAndSoftLimit(mix, 0.74);
  return mix;
}

export const composeTavernForgeLobbyTheme = composeMedievalTavernLobbyTheme;
export const composeRelicClashBattleTheme = composeMedievalSiegeBattleTheme;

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
      const lobbySamples = composeMedievalTavernLobbyTheme();
      const lBuf = ctx.createBuffer(1, lobbySamples.length, SAMPLE_RATE);
      lBuf.getChannelData(0).set(lobbySamples);
      this.lobbyBuffer = lBuf;
      this.startLobbyIfReady();

      setTimeout(() => {
        const battleSamples = composeMedievalSiegeBattleTheme();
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
