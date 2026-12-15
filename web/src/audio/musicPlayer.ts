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
  const idx = ((rawIdx % len) + len) % len;
  mix[idx] += val;
}

// ============================================================================
// MEDIEVAL ACOUSTIC INSTRUMENT SYNTHESIZERS
// ============================================================================

/**
 * Gut-string medieval lute / cittern pluck with wooden pick transient and body resonance.
 */
function renderLutePluck(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng?: () => number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const count = Math.round(durBeats * secPerBeat * SAMPLE_RATE);
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const env = clamp01(t / 0.003) * Math.exp(-t * 5.0);
    const w = 2 * Math.PI * freq * t;

    const raw =
      Math.sin(w) * 0.56 +
      Math.sin(w * 2) * 0.28 * Math.exp(-t * 11) +
      Math.sin(w * 3) * 0.14 * Math.exp(-t * 19) +
      Math.sin(w * 4) * 0.07 * Math.exp(-t * 28);

    const pickNoise = t < 0.0025 && rng ? (rng() * 2 - 1) * (1 - t / 0.0025) * 0.14 : 0;
    const combined = raw + pickNoise;
    lp += 0.34 * (combined - lp);

    addSample(mix, start + i, (combined * 0.62 + lp * 0.38) * env * amp);
  }
}

/**
 * Rolled medieval lute chord strum staggering notes across ~18ms.
 */
function renderLuteStrum(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midis: readonly number[],
  amp: number,
  secPerBeat: number,
  rng?: () => number
): void {
  const staggerBeats = 0.018 / secPerBeat;
  for (let i = 0; i < midis.length; i++) {
    renderLutePluck(
      mix,
      startBeat + i * staggerBeats,
      durBeats,
      midis[i],
      amp,
      secPerBeat,
      rng
    );
  }
}

/**
 * Wire-strung medieval harp / psaltery with subtle double-course shimmer.
 */
function renderMedievalHarp(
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
    const env = clamp01(t / 0.004) * Math.exp(-t * 2.8);
    const w1 = 2 * Math.PI * freq * t;
    const w2 = 2 * Math.PI * (freq * 1.0022) * t;

    const sample =
      (Math.sin(w1) + Math.sin(w2)) * 0.38 +
      Math.sin(w1 * 2) * 0.26 * Math.exp(-t * 7.5) +
      Math.sin(w1 * 3) * 0.11 * Math.exp(-t * 14);

    addSample(mix, start + i, sample * env * amp);
  }
}

/**
 * Medieval wooden fipple recorder with breathy chiff onset and expressive vibrato.
 */
function renderWoodenRecorder(
  mix: Float32Array,
  startBeat: number,
  durBeats: number,
  midi: number,
  amp: number,
  secPerBeat: number,
  rng: () => number
): void {
  if (amp <= 0.0001) return;
  const freq = midiToFreq(midi);
  const start = Math.round(startBeat * secPerBeat * SAMPLE_RATE);
  const noteDur = durBeats * secPerBeat;
  const count = Math.round((noteDur + 0.07) * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;
  let hp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.022);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.07) : 1;
    const sustain = lerp(1, 0.8, clamp01(t / Math.max(0.15, noteDur)));
    const env = attack * release * sustain;

    const vibDepth = clamp01((t - 0.12) / 0.16) * 0.0042;
    const instFreq = freq * (1 + Math.sin(2 * Math.PI * 5.4 * t) * vibDepth);
    phase += (2 * Math.PI * instFreq) / SAMPLE_RATE;

    const tone =
      Math.sin(phase) * 0.76 +
      Math.sin(phase * 2) * 0.17 +
      Math.sin(phase * 3) * 0.06 +
      Math.sin(phase * 4) * 0.025;

    const white = rng() * 2 - 1;
    lp += 0.35 * (white - lp);
    hp += 0.12 * (lp - hp);
    const chiff = (lp - hp) * Math.exp(-t * 42) * 0.12;

    addSample(mix, start + i, (tone * env + chiff * release) * amp);
  }
}

/**
 * Continuous medieval bowed hurdy-gurdy wheel drone with subtle crank swell.
 */
function renderHurdyGurdyDrone(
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
    const attack = clamp01(t / 0.16);
    const release = clamp01((totalSec - t) / 0.2);
    const swell = 1 + 0.08 * Math.sin((2 * Math.PI * t) / (2 * secPerBeat));
    const env = attack * release * swell;

    const vib = 1 + Math.sin(2 * Math.PI * 3.8 * t) * 0.002;
    phase = (phase + (freq * vib) / SAMPLE_RATE) % 1;
    const w = 2 * Math.PI * phase;
    const saw = phase * 2 - 1;
    const raw = saw * 0.48 + Math.sin(w) * 0.38 + Math.sin(w * 2) * 0.14;
    lp += 0.09 * (raw - lp);

    addSample(mix, start + i, lp * env * amp);
  }
}

/**
 * Medieval double-reed shawm / bagpipe chanter with nasal reedy harmonic bite.
 */
function renderShawmLead(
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
  const count = Math.round((noteDur + 0.055) * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.012);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.055) : 1;
    const env = attack * release * lerp(1, 0.86, clamp01(t / Math.max(0.12, noteDur)));

    const vibDepth = clamp01((t - 0.08) / 0.12) * 0.0055;
    const instFreq = freq * (1 + Math.sin(2 * Math.PI * 5.8 * t) * vibDepth);
    phase += (2 * Math.PI * instFreq) / SAMPLE_RATE;

    const raw =
      Math.sin(phase) * 0.48 +
      Math.sin(phase * 2) * 0.3 +
      Math.sin(phase * 3) * 0.22 +
      Math.sin(phase * 4) * 0.12 +
      Math.sin(phase * 5) * 0.07 +
      Math.sin(phase * 6) * 0.04;

    const alpha = 0.28 + 0.16 * Math.exp(-t * 5);
    lp += alpha * (raw - lp);

    addSample(mix, start + i, Math.tanh(lp * 1.2) * env * amp);
  }
}

/**
 * Medieval heraldic natural trumpet / oliphant war horn with brass bloom.
 */
function renderWarHorn(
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
    const attack = clamp01(t / 0.022);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.075) : 1;
    const env = attack * release * lerp(1, 0.84, clamp01(t / Math.max(0.14, noteDur)));
    const bloom = clamp01(t / 0.03) * (0.55 + 0.45 * Math.exp(-t * 3.2));

    const vib = 1 + Math.sin(2 * Math.PI * 5.2 * t) * clamp01((t - 0.1) / 0.15) * 0.0038;
    p1 += (2 * Math.PI * freq * vib) / SAMPLE_RATE;
    p2 += (2 * Math.PI * freq * 1.0025 * vib) / SAMPLE_RATE;

    const fund = (Math.sin(p1) + Math.sin(p2)) * 0.28;
    const sample =
      fund +
      Math.sin(p1 * 2) * (0.26 + 0.1 * bloom) +
      Math.sin(p1 * 3) * (0.14 + 0.08 * bloom) +
      Math.sin(p1 * 4) * (0.06 * bloom) +
      Math.sin(p1 * 5) * (0.03 * bloom);

    addSample(mix, start + i, Math.tanh(sample * 1.15) * env * amp);
  }
}

/**
 * Bowed medieval viola da gamba / bass viol for warm rhythmic low end.
 */
function renderBassViol(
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
  const count = Math.round((noteDur + 0.04) * SAMPLE_RATE);
  let phase = 0;
  let lp = 0;

  for (let i = 0; i < count; i++) {
    const t = i / SAMPLE_RATE;
    const attack = clamp01(t / 0.01);
    const release = t > noteDur ? clamp01(1 - (t - noteDur) / 0.04) : 1;
    const env = attack * release * Math.exp(-t * 2.6);

    phase = (phase + freq / SAMPLE_RATE) % 1;
    const w = 2 * Math.PI * phase;
    const saw = phase * 2 - 1;
    const raw = saw * 0.45 + Math.sin(w) * 0.45 + Math.sin(w * 2) * 0.1;

    const alpha = lerp(0.18, 0.07, clamp01(t / 0.12));
    lp += alpha * (raw - lp);

    addSample(mix, start + i, lp * env * amp);
  }
}

/**
 * Medieval bodhran frame drum (warm thumb thump on accents, light wooden rim tap on off-beats).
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
    const f = isAccent ? lerp(112, 56, clamp01(t / 0.07)) : lerp(215, 135, clamp01(t / 0.04));
    phase += (2 * Math.PI * f) / SAMPLE_RATE;
    const skin = Math.sin(phase) * Math.exp(-t * (isAccent ? 18 : 34));

    const white = rng() * 2 - 1;
    lp += 0.22 * (white - lp);
    const tap = lp * Math.exp(-t * 48) * (isAccent ? 0.28 : 0.55);

    addSample(mix, start + i, (skin * 0.78 + tap) * clamp01(t / 0.003) * amp);
  }
}

/**
 * Medieval bronze-jingle timbrel (tambourine) shimmer.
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
    const env = clamp01(t / 0.002) * Math.exp(-t * 42);

    const jingles =
      Math.sin(2 * Math.PI * 3100 * t) * 0.28 +
      Math.sin(2 * Math.PI * 4280 * t) * 0.24 +
      Math.sin(2 * Math.PI * 5620 * t) * 0.18 +
      Math.sin(2 * Math.PI * 6950 * t) * 0.12;

    const white = rng() * 2 - 1;
    lp += 0.72 * (white - lp);
    hp += 0.45 * (lp - hp);
    const shimmer = (lp - hp) * 0.6;

    addSample(mix, start + i, (jingles + shimmer) * env * amp);
  }
}

/**
 * Deep calfskin medieval nakers / siege war drum with leather mallet impact.
 */
function renderWarDrum(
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
    const env = clamp01(t / 0.003) * Math.exp(-t * 14);
    const freq = lerp(startHz, endHz, Math.pow(clamp01(t / 0.085), 0.7));
    phase += (2 * Math.PI * freq) / SAMPLE_RATE;
    const body = Math.tanh(Math.sin(phase) * 1.35);

    const white = rng() * 2 - 1;
    lp += 0.26 * (white - lp);
    const beater = lp * Math.exp(-t * 62) * 0.42;

    addSample(mix, start + i, (body * 0.88 + beater) * env * amp);
  }
}

/**
 * Marching wooden field tabor with single gut snare wire.
 */
function renderTaborDrum(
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
    const shellFreq = lerp(205, 138, clamp01(t / 0.045));
    phase += (2 * Math.PI * shellFreq) / SAMPLE_RATE;
    const shell = Math.sin(phase) * Math.exp(-t * 24) * 0.62;

    const white = rng() * 2 - 1;
    lp += 0.48 * (white - lp);
    hp += 0.16 * (lp - hp);
    const gutBuzz = (lp - hp) * Math.exp(-t * 26) * 0.72;

    addSample(mix, start + i, (shell + gutBuzz) * clamp01(t / 0.002) * amp);
  }
}

/**
 * Solemn medieval bronze fortress bell with minor-third hum partial.
 */
function renderCastleBell(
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
 * Circular 3-tap medieval stone hall reverb preserving seamless loop boundaries.
 */
function applyStoneHallReverb(
  mix: Float32Array,
  delaySecA: number,
  delaySecB: number,
  delaySecC: number,
  wet: number
): void {
  const n = mix.length;
  const dA = Math.round(delaySecA * SAMPLE_RATE);
  const dB = Math.round(delaySecB * SAMPLE_RATE);
  const dC = Math.round(delaySecC * SAMPLE_RATE);
  const dry = new Float32Array(mix);

  let lp = 0;
  for (let i = 0; i < n; i++) {
    const iA = (i - dA + n) % n;
    const iB = (i - dB + n) % n;
    const iC = (i - dC + n) % n;
    const tap = dry[iA] * 0.5 + dry[iB] * 0.32 + dry[iC] * 0.18;
    lp += 0.24 * (tap - lp);
    mix[i] = dry[i] * (1 - wet * 0.36) + lp * wet;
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
// TRACK 1: MEDIEVAL TAVERN / MINSTREL LOBBY THEME ("The Bard's Hearth")
// Key: D Dorian | Meter: 6/8 Saltarello (216 eighth-notes/min) | 16 Bars (96 steps)
// ============================================================================
export function composeMedievalTavernLobbyTheme(): Float32Array {
  const stepsPerMin = 216;
  const totalSteps = 96;
  const secPerStep = 60 / stepsPerMin;
  const totalSamples = Math.round(totalSteps * secPerStep * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const rng = createRng(404);

  // D Dorian 16-bar progression [root, fifth, octave, third]:
  // Dm, C, Dm, Am | F, G, C, Am | F, C, G, Dm | F, G, C, Dm
  const chords = [
    [50, 57, 62, 65], // Dm
    [48, 55, 60, 64], // C
    [50, 57, 62, 65], // Dm
    [45, 52, 57, 60], // Am
    [41, 48, 53, 57], // F
    [43, 50, 55, 59], // G (Dorian major IV)
    [48, 55, 60, 64], // C
    [45, 52, 57, 60], // Am

    [41, 48, 53, 57], // F
    [48, 55, 60, 64], // C
    [43, 50, 55, 59], // G (Dorian IV)
    [50, 57, 62, 65], // Dm
    [41, 48, 53, 57], // F
    [43, 50, 55, 59], // G
    [48, 55, 60, 64], // C (modal bVII)
    [50, 57, 62, 65], // Dm
  ];

  const harpDanceCycle = [1, 2, 3, 2, 1, 2];

  for (let bar = 0; bar < 16; bar++) {
    const barStep = bar * 6;
    const ch = chords[bar];

    // 1. Hurdy-gurdy open-fifth wheel drone
    const droneRoot = ch[0] >= 48 ? ch[0] - 12 : ch[0];
    renderHurdyGurdyDrone(mix, barStep, 6.0, droneRoot, 0.065, secPerStep);
    renderHurdyGurdyDrone(mix, barStep, 6.0, droneRoot + 7, 0.042, secPerStep);

    // 2. Lilting 6/8 Medieval Lute accompaniment & rolled downbeat chords
    renderLutePluck(mix, barStep + 0, 2.2, ch[0], 0.2, secPerStep, rng);
    renderLuteStrum(mix, barStep + 0, 1.8, [ch[1], ch[2], ch[3]], 0.1, secPerStep, rng);
    renderLutePluck(mix, barStep + 2, 1.4, ch[2], 0.12, secPerStep, rng);
    renderLutePluck(mix, barStep + 3, 1.8, ch[1], 0.15, secPerStep, rng);
    renderLutePluck(mix, barStep + 3, 1.5, ch[3], 0.11, secPerStep, rng);
    renderLutePluck(mix, barStep + 4, 1.3, ch[2], 0.095, secPerStep, rng);
    renderLutePluck(mix, barStep + 5, 1.3, ch[3], 0.105, secPerStep, rng);

    // 3. Medieval Harp / Psaltery sparkle
    if (bar < 8) {
      if (bar % 2 === 0) {
        renderMedievalHarp(mix, barStep + 0.0, 2.4, ch[1] + 12, 0.08, secPerStep);
        renderMedievalHarp(mix, barStep + 0.5, 2.2, ch[2] + 12, 0.08, secPerStep);
        renderMedievalHarp(mix, barStep + 1.0, 2.0, ch[3] + 12, 0.08, secPerStep);
      }
    } else {
      for (let s = 0; s < 6; s++) {
        renderMedievalHarp(
          mix,
          barStep + s,
          1.9,
          ch[harpDanceCycle[s]] + 12,
          s % 3 === 0 ? 0.095 : 0.075,
          secPerStep
        );
      }
    }

    // 4. Bodhran frame drum & bronze timbrel
    renderFrameDrum(mix, barStep + 0.0, true, 0.19, secPerStep, rng);
    renderFrameDrum(mix, barStep + 2.0, false, 0.09, secPerStep, rng);
    renderFrameDrum(mix, barStep + 3.0, true, 0.13, secPerStep, rng);
    renderFrameDrum(mix, barStep + 5.0, false, 0.095, secPerStep, rng);
    if (bar === 7 || bar === 15) {
      renderFrameDrum(mix, barStep + 5.5, false, 0.11, secPerStep, rng);
    }

    if (bar >= 8) {
      renderTimbrel(mix, barStep + 0.0, 0.05, secPerStep, rng);
      renderTimbrel(mix, barStep + 3.0, 0.08, secPerStep, rng);
    }
  }

  // 5. Wooden Recorder Minstrel Lead Melody (D Dorian)
  const melody: NoteEvent[] = [
    // Bar 0 (Dm)
    { beat: 0.0, dur: 1.5, midi: 74, vel: 0.94 },
    { beat: 1.5, dur: 0.5, midi: 76, vel: 0.88 },
    { beat: 2.0, dur: 1.0, midi: 77, vel: 0.92 },
    { beat: 3.0, dur: 2.0, midi: 81, vel: 0.98 },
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
    { beat: 18.0, dur: 3.0, midi: 76, vel: 0.94 },
    { beat: 21.0, dur: 2.0, midi: 72, vel: 0.86 },
    { beat: 23.0, dur: 1.0, midi: 74, vel: 0.88 },

    // Bar 4 (F)
    { beat: 24.0, dur: 2.0, midi: 81, vel: 0.96 },
    { beat: 26.0, dur: 1.0, midi: 79, vel: 0.9 },
    { beat: 27.0, dur: 2.0, midi: 77, vel: 0.92 },
    { beat: 29.0, dur: 1.0, midi: 81, vel: 0.94 },

    // Bar 5 (G - Dorian natural B5=83!)
    { beat: 30.0, dur: 2.0, midi: 83, vel: 0.98 },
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

    // Phrase B: Merry Saltarello Dance
    // Bar 8 (F)
    { beat: 48.0, dur: 2.0, midi: 84, vel: 1.0 },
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
    { beat: 62.0, dur: 1.0, midi: 86, vel: 1.0 },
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
    { beat: 81.0, dur: 2.0, midi: 86, vel: 1.0 },
    { beat: 83.0, dur: 1.0, midi: 83, vel: 0.94 },

    // Bar 14 (C)
    { beat: 84.0, dur: 1.5, midi: 84, vel: 0.98 },
    { beat: 85.5, dur: 0.5, midi: 83, vel: 0.92 },
    { beat: 86.0, dur: 1.0, midi: 81, vel: 0.94 },
    { beat: 87.0, dur: 2.0, midi: 79, vel: 0.92 },
    { beat: 89.0, dur: 1.0, midi: 76, vel: 0.88 },

    // Bar 15 (Dm - cozy minstrel cadence)
    { beat: 90.0, dur: 4.8, midi: 74, vel: 0.96 },
  ];

  for (const n of melody) {
    renderWoodenRecorder(mix, n.beat, n.dur, n.midi, n.vel * 0.24, secPerStep, rng);
    if (n.beat >= 48 && n.beat % 3 === 0) {
      renderMedievalHarp(mix, n.beat, Math.max(1.5, n.dur), n.midi - 12, n.vel * 0.08, secPerStep);
    }
  }

  applyStoneHallReverb(mix, 0.083, 0.149, 0.237, 0.18);
  normalizeAndSoftLimit(mix, 0.66);
  return mix;
}

// ============================================================================
// TRACK 2: MEDIEVAL SIEGE BATTLE THEME ("Siege of the Iron Keep")
// Key: D Minor / Dorian | Meter: 4/4 War March & Gallop | 142 BPM | 16 Bars (64 Beats)
// ============================================================================
export function composeMedievalSiegeBattleTheme(): Float32Array {
  const bpm = 142;
  const totalBeats = 64;
  const secPerBeat = 60 / bpm;
  const totalSamples = Math.round(totalBeats * secPerBeat * SAMPLE_RATE);
  const mix = new Float32Array(totalSamples);
  const rng = createRng(909);

  // [lowRoot, lowFifth, midRoot, midThird]
  const chords: number[][] = [
    [38, 45, 50, 53], // 0: Dm
    [38, 45, 50, 53], // 1: Dm
    [36, 43, 48, 52], // 2: C
    [38, 45, 50, 53], // 3: Dm
    [34, 41, 46, 50], // 4: Bb
    [36, 43, 48, 52], // 5: C
    [43, 50, 55, 58], // 6: Gm
    [45, 52, 57, 61], // 7: A

    [34, 41, 46, 50], // 8: Bb
    [36, 43, 48, 52], // 9: C
    [38, 45, 50, 53], // 10: Dm
    [41, 48, 53, 57], // 11: F
    [43, 50, 55, 58], // 12: Gm
    [38, 45, 50, 53], // 13: Dm
    [36, 43, 48, 52], // 14: C -> splits to A on beat 2
    [38, 45, 50, 53], // 15: Dm
  ];
  const bar14SecondHalf = [45, 52, 57, 61]; // A

  for (let bar = 0; bar < 16; bar++) {
    const barBeat = bar * 4;
    const ch = chords[bar];
    const isSplitBar = bar === 14;
    const ch2 = isSplitBar ? bar14SecondHalf : ch;

    // 1. Hurdy-gurdy drone
    if (isSplitBar) {
      renderHurdyGurdyDrone(mix, barBeat + 0.0, 2.0, ch[0], 0.075, secPerBeat);
      renderHurdyGurdyDrone(mix, barBeat + 0.0, 2.0, ch[1], 0.05, secPerBeat);
      renderHurdyGurdyDrone(mix, barBeat + 2.0, 2.0, ch2[0], 0.075, secPerBeat);
      renderHurdyGurdyDrone(mix, barBeat + 2.0, 2.0, ch2[1], 0.05, secPerBeat);
    } else {
      renderHurdyGurdyDrone(mix, barBeat, 4.0, ch[0], 0.075, secPerBeat);
      renderHurdyGurdyDrone(mix, barBeat, 4.0, ch[1], 0.05, secPerBeat);
    }

    // 2. Bowed Bass Viol gallop
    renderBassViol(mix, barBeat + 0.0, 0.85, ch[0], 0.22, secPerBeat);
    renderBassViol(mix, barBeat + 1.0, 0.45, ch[0], 0.22, secPerBeat);
    renderBassViol(mix, barBeat + 1.5, 0.45, ch[1], 0.22, secPerBeat);
    renderBassViol(mix, barBeat + 2.0, 0.85, ch2[0], 0.22, secPerBeat);
    renderBassViol(mix, barBeat + 3.0, 0.45, ch2[2], 0.22, secPerBeat);
    renderBassViol(mix, barBeat + 3.5, 0.45, ch2[1], 0.22, secPerBeat);

    // 3. Galloping medieval lute / cittern ostinato (3-3-2 accent)
    for (let step = 0; step < 8; step++) {
      const c = isSplitBar && step >= 4 ? ch2 : ch;
      let note = c[2];
      if (step === 1 || step === 4 || step === 7) note = c[3];
      else if (step === 2 || step === 5) note = c[2] + 7;
      else if (step === 3) note = c[2] + 12;

      const accent = step === 0 || step === 3 || step === 6 ? 0.14 : 0.09;
      renderLutePluck(mix, barBeat + step * 0.5, 0.68, note, accent, secPerBeat, rng);
    }

    // 4. Heraldic War Horn open-fifth swells
    if (bar >= 8 || bar % 2 === 0) {
      const hornAmp = bar >= 8 ? 0.12 : 0.11;
      renderWarHorn(mix, barBeat + 0.0, 1.4, ch[2], hornAmp, secPerBeat);
      renderWarHorn(mix, barBeat + 0.0, 1.4, ch[2] + 7, hornAmp * 0.85, secPerBeat);
      if (isSplitBar) {
        renderWarHorn(mix, barBeat + 2.0, 1.4, ch2[2], hornAmp, secPerBeat);
        renderWarHorn(mix, barBeat + 2.0, 1.4, ch2[2] + 7, hornAmp * 0.85, secPerBeat);
      }
    }

    // 5. Deep calfskin nakers / siege war drums
    renderWarDrum(mix, barBeat + 0.0, 122, 48, 0.34, secPerBeat, rng);
    renderWarDrum(mix, barBeat + 0.75, 108, 50, 0.2, secPerBeat, rng);
    renderWarDrum(mix, barBeat + 1.5, 116, 48, 0.26, secPerBeat, rng);
    renderWarDrum(mix, barBeat + 2.0, 126, 48, 0.32, secPerBeat, rng);
    renderWarDrum(mix, barBeat + 3.0, 134, 52, 0.26, secPerBeat, rng);

    // 6. Marching wooden field tabor
    renderTaborDrum(mix, barBeat + 1.0, 0.19, secPerBeat, rng);
    renderTaborDrum(mix, barBeat + 2.5, 0.13, secPerBeat, rng);
    renderTaborDrum(mix, barBeat + 3.0, 0.21, secPerBeat, rng);
    renderTaborDrum(mix, barBeat + 3.5, 0.15, secPerBeat, rng);

    if (bar % 4 === 3) {
      renderTaborDrum(mix, barBeat + 3.25, 0.18, secPerBeat, rng);
      renderTaborDrum(mix, barBeat + 3.5, 0.22, secPerBeat, rng);
      renderWarDrum(mix, barBeat + 3.75, 138, 54, 0.3, secPerBeat, rng);
    }

    // 7. Off-beat bronze timbrel
    const timbrelAmp = bar >= 8 ? 0.095 : 0.055;
    renderTimbrel(mix, barBeat + 0.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 1.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 2.5, timbrelAmp, secPerBeat, rng);
    renderTimbrel(mix, barBeat + 3.5, timbrelAmp, secPerBeat, rng);
  }

  // 8. Solemn Castle Bronze Bell tolls
  renderCastleBell(mix, 32.0, 5.5, 62, 0.15, secPerBeat); // D4
  renderCastleBell(mix, 48.0, 5.0, 67, 0.13, secPerBeat); // G4
  renderCastleBell(mix, 60.0, 4.0, 62, 0.15, secPerBeat); // D4

  // 9. Heroic Medieval Battle Melody (War Horn + Shawm)
  const melody: NoteEvent[] = [
    // Phrase A
    // Bar 0 (Dm)
    { beat: 0.0, dur: 1.5, midi: 74, vel: 1.0 },
    { beat: 1.5, dur: 0.5, midi: 77, vel: 0.94 },
    { beat: 2.0, dur: 1.0, midi: 81, vel: 1.0 },
    { beat: 3.0, dur: 0.5, midi: 79, vel: 0.92 },
    { beat: 3.5, dur: 0.5, midi: 77, vel: 0.9 },

    // Bar 1 (Dm)
    { beat: 4.0, dur: 1.5, midi: 81, vel: 1.0 },
    { beat: 5.5, dur: 0.5, midi: 79, vel: 0.92 },
    { beat: 6.0, dur: 1.0, midi: 77, vel: 0.96 },
    { beat: 7.0, dur: 1.0, midi: 74, vel: 0.94 },

    // Bar 2 (C)
    { beat: 8.0, dur: 1.5, midi: 79, vel: 0.98 },
    { beat: 9.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 10.0, dur: 1.0, midi: 79, vel: 0.96 },
    { beat: 11.0, dur: 0.5, midi: 76, vel: 0.9 },
    { beat: 11.5, dur: 0.5, midi: 72, vel: 0.88 },

    // Bar 3 (Dm)
    { beat: 12.0, dur: 2.0, midi: 74, vel: 0.98 },
    { beat: 14.0, dur: 1.0, midi: 77, vel: 0.94 },
    { beat: 15.0, dur: 1.0, midi: 81, vel: 0.98 },

    // Bar 4 (Bb)
    { beat: 16.0, dur: 1.5, midi: 82, vel: 1.0 },
    { beat: 17.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 18.0, dur: 1.0, midi: 82, vel: 0.98 },
    { beat: 19.0, dur: 1.0, midi: 86, vel: 1.0 },

    // Bar 5 (C)
    { beat: 20.0, dur: 1.5, midi: 84, vel: 1.0 },
    { beat: 21.5, dur: 0.5, midi: 82, vel: 0.94 },
    { beat: 22.0, dur: 1.0, midi: 81, vel: 0.96 },
    { beat: 23.0, dur: 1.0, midi: 79, vel: 0.92 },

    // Bar 6 (Gm)
    { beat: 24.0, dur: 1.0, midi: 79, vel: 0.96 },
    { beat: 25.0, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 25.5, dur: 0.5, midi: 82, vel: 0.98 },
    { beat: 26.0, dur: 1.0, midi: 86, vel: 1.0 },
    { beat: 27.0, dur: 1.0, midi: 82, vel: 0.94 },

    // Bar 7 (A)
    { beat: 28.0, dur: 2.0, midi: 81, vel: 1.0 },
    { beat: 30.0, dur: 0.5, midi: 76, vel: 0.9 },
    { beat: 30.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 31.0, dur: 1.0, midi: 81, vel: 0.98 },

    // Phrase B: Climax
    // Bar 8 (Bb)
    { beat: 32.0, dur: 1.5, midi: 82, vel: 1.0 },
    { beat: 33.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 34.0, dur: 1.0, midi: 82, vel: 0.98 },
    { beat: 35.0, dur: 1.0, midi: 86, vel: 1.0 },

    // Bar 9 (C)
    { beat: 36.0, dur: 1.5, midi: 84, vel: 1.0 },
    { beat: 37.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 38.0, dur: 1.0, midi: 79, vel: 0.96 },
    { beat: 39.0, dur: 1.0, midi: 84, vel: 0.98 },

    // Bar 10 (Dm)
    { beat: 40.0, dur: 1.0, midi: 86, vel: 1.0 },
    { beat: 41.0, dur: 0.5, midi: 84, vel: 0.96 },
    { beat: 41.5, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 42.0, dur: 1.0, midi: 86, vel: 1.0 },
    { beat: 43.0, dur: 1.0, midi: 89, vel: 1.0 },

    // Bar 11 (F)
    { beat: 44.0, dur: 2.0, midi: 84, vel: 1.0 },
    { beat: 46.0, dur: 1.0, midi: 81, vel: 0.96 },
    { beat: 47.0, dur: 1.0, midi: 77, vel: 0.92 },

    // Bar 12 (Gm)
    { beat: 48.0, dur: 1.0, midi: 79, vel: 0.98 },
    { beat: 49.0, dur: 0.5, midi: 81, vel: 0.94 },
    { beat: 49.5, dur: 0.5, midi: 82, vel: 0.98 },
    { beat: 50.0, dur: 1.0, midi: 86, vel: 1.0 },
    { beat: 51.0, dur: 1.0, midi: 82, vel: 0.94 },

    // Bar 13 (Dm)
    { beat: 52.0, dur: 1.5, midi: 81, vel: 0.98 },
    { beat: 53.5, dur: 0.5, midi: 79, vel: 0.94 },
    { beat: 54.0, dur: 1.0, midi: 77, vel: 0.96 },
    { beat: 55.0, dur: 1.0, midi: 74, vel: 0.94 },

    // Bar 14 (C -> A)
    { beat: 56.0, dur: 0.5, midi: 76, vel: 0.94 },
    { beat: 56.5, dur: 0.5, midi: 79, vel: 0.96 },
    { beat: 57.0, dur: 1.0, midi: 84, vel: 1.0 },
    { beat: 58.0, dur: 0.5, midi: 81, vel: 0.98 },
    { beat: 58.5, dur: 0.5, midi: 83, vel: 0.98 },
    { beat: 59.0, dur: 1.0, midi: 85, vel: 1.0 },

    // Bar 15 (Dm)
    { beat: 60.0, dur: 3.0, midi: 86, vel: 1.0 },
    { beat: 63.0, dur: 1.0, midi: 81, vel: 0.96 },
  ];

  for (const n of melody) {
    if (n.beat < 32) {
      renderWarHorn(mix, n.beat, n.dur, n.midi, n.vel * 0.21, secPerBeat);
      renderShawmLead(mix, n.beat, n.dur, n.midi, n.vel * 0.095, secPerBeat);
    } else {
      renderWarHorn(mix, n.beat, n.dur, n.midi, n.vel * 0.18, secPerBeat);
      renderShawmLead(mix, n.beat, n.dur, n.midi, n.vel * 0.16, secPerBeat);
      renderWarHorn(mix, n.beat, n.dur, n.midi - 12, n.vel * 0.11, secPerBeat);
    }
  }

  applyStoneHallReverb(mix, 0.071, 0.131, 0.211, 0.16);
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
