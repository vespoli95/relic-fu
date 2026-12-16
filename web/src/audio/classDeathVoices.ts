import { ClassId } from '../config/types';

export interface ClassDeathVoiceVariant {
  callout: string;
  samples: Float32Array;
}

export const CLASS_DEATH_VOICE_CALLOUTS: Record<ClassId, readonly string[]> = {
  [ClassId.Templar]: ['BWAUUUGH-oof!', 'NOOO-O-O-ugh!', 'MY SHIEEELD-urk!'],
  [ClassId.Ranger]: ['YEE-AAH-HOOEY!', 'YAA-OO-WAHH-ow!', 'EEK—WHOAAA!'],
  [ClassId.Necromancer]: ['NYEEH-HEH-URGH!', 'WOOO-OOO-bleh!', 'MY BOOONES-ack!'],
  [ClassId.Pyromancer]: ['HEE-YEEEOOWCH!', 'WEEEE-EEEEK-pff!', 'HOT-HOT-AAAHH!'],
  [ClassId.Shadowblade]: ['HWAH—KHH—oof...', 'SSSHH—GAAH-eek!', 'WAA-TAAH-blegh!'],
};

const SAMPLE_RATE = 44100;

type VowelId = 'ah' | 'ae' | 'eh' | 'ee' | 'ih' | 'oh' | 'oo' | 'uh' | 'aw';

interface FormantSpec {
  f1: number;
  b1: number;
  f2: number;
  b2: number;
  f3: number;
  b3: number;
  f4: number;
  b4: number;
}

const VOWEL_FORMANTS: Record<VowelId, FormantSpec> = {
  ah: { f1: 730, b1: 90, f2: 1090, b2: 110, f3: 2440, b3: 170, f4: 3400, b4: 240 },
  ae: { f1: 660, b1: 85, f2: 1720, b2: 120, f3: 2410, b3: 170, f4: 3450, b4: 240 },
  eh: { f1: 530, b1: 80, f2: 1840, b2: 115, f3: 2480, b3: 170, f4: 3500, b4: 240 },
  ee: { f1: 270, b1: 65, f2: 2290, b2: 120, f3: 3010, b3: 190, f4: 3750, b4: 250 },
  ih: { f1: 390, b1: 70, f2: 1990, b2: 115, f3: 2550, b3: 175, f4: 3550, b4: 240 },
  oh: { f1: 450, b1: 75, f2: 800, b2: 95, f3: 2450, b3: 170, f4: 3350, b4: 230 },
  oo: { f1: 300, b1: 70, f2: 870, b2: 100, f3: 2240, b3: 165, f4: 3300, b4: 230 },
  uh: { f1: 520, b1: 85, f2: 1190, b2: 110, f3: 2390, b3: 170, f4: 3400, b4: 240 },
  aw: { f1: 570, b1: 85, f2: 840, b2: 100, f3: 2410, b3: 170, f4: 3350, b4: 235 },
};

interface SvfState {
  ic1eq: number;
  ic2eq: number;
  a1: number;
  a2: number;
  a3: number;
  k: number;
}

function createSvf(): SvfState {
  return { ic1eq: 0, ic2eq: 0, a1: 0, a2: 0, a3: 0, k: 1 };
}

function updateSvfCoeffs(st: SvfState, fc: number, bw: number): void {
  const safeFc = clamp(fc, 70, SAMPLE_RATE * 0.42);
  const safeBw = Math.max(35, bw);
  const q = clamp(safeFc / safeBw, 0.7, 28);
  const g = Math.tan((Math.PI * safeFc) / SAMPLE_RATE);
  const k = 1 / q;
  const a1 = 1 / (1 + g * (g + k));
  st.k = k;
  st.a1 = a1;
  st.a2 = g * a1;
  st.a3 = g * st.a2;
}

function stepSvfBandpass(st: SvfState, x: number): number {
  const v3 = x - st.ic2eq;
  const v1 = st.a1 * st.ic1eq + st.a2 * v3;
  const v2 = st.ic2eq + st.a2 * st.ic1eq + st.a3 * v3;
  st.ic1eq = 2 * v1 - st.ic1eq;
  st.ic2eq = 2 * v2 - st.ic2eq;
  return st.k * v1;
}

function createSeededRng(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function clamp(v: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, v));
}

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

interface VocalKeyframe {
  /** Normalized phrase time [0, 1] */
  t: number;
  /** Pitch in Hz */
  f0: number;
  vowel: VowelId;
  /** Overall phrase amplitude [0, 1.5] */
  amp: number;
  /** Glottal aspiration breathiness [0, 1] */
  breath?: number;
  /** Unvoiced fricative consonant burst [0, 1] */
  fricative?: number;
  /** Center frequency for fricative noise */
  fricativeHz?: number;
  /** Subharmonic vocal fry / scream rasp [0, 1] */
  rasp?: number;
  /** Vibrato rate in Hz */
  vibRate?: number;
  /** Vibrato pitch deviation in Hz */
  vibDepth?: number;
}

interface VocalPhraseOptions {
  duration: number;
  seed: number;
  formantScale: number;
  openQuotient?: number;
  jitter?: number;
  nasalHz?: number;
  nasalBw?: number;
  nasalBoost?: number;
  /** Templar bucket greathelm dual metallic comb resonator */
  helmetComb?: {
    mix: number;
    feedback: number;
    bonkAtSec?: number;
    bonkHz?: number;
  };
  /** Skeletal jaw-chatter amplitude modulation */
  jawChatter?: {
    hz: number;
    depth: number;
    startT?: number;
    endT?: number;
  };
  /** Slapback / crypt / outdoor echo taps */
  echoTaps?: Array<{ delayMs: number; gain: number }>;
  /** Pyromancer warm fiery overdrive + singed spark crackle */
  fireDrive?: number;
  fireCrackle?: number;
  keyframes: VocalKeyframe[];
}

interface InterpolatedFrame {
  f0: number;
  amp: number;
  breath: number;
  fricative: number;
  fricativeHz: number;
  rasp: number;
  vibRate: number;
  vibDepth: number;
  f1: number;
  b1: number;
  f2: number;
  b2: number;
  f3: number;
  b3: number;
  f4: number;
  b4: number;
}

function sampleKeyframes(keyframes: VocalKeyframe[], tNorm: number): InterpolatedFrame {
  let idx = 0;
  while (idx < keyframes.length - 2 && tNorm > keyframes[idx + 1].t) {
    idx++;
  }
  const a = keyframes[idx];
  const b = keyframes[Math.min(idx + 1, keyframes.length - 1)];
  const span = Math.max(0.0001, b.t - a.t);
  const u = clamp((tNorm - a.t) / span, 0, 1);
  // Smooth cubic hermite interpolation for natural coarticulation
  const s = u * u * (3 - 2 * u);

  const fa = VOWEL_FORMANTS[a.vowel];
  const fb = VOWEL_FORMANTS[b.vowel];

  return {
    f0: lerp(a.f0, b.f0, s),
    amp: lerp(a.amp, b.amp, s),
    breath: lerp(a.breath ?? 0.14, b.breath ?? 0.14, s),
    fricative: lerp(a.fricative ?? 0, b.fricative ?? 0, s),
    fricativeHz: lerp(a.fricativeHz ?? 2800, b.fricativeHz ?? 2800, s),
    rasp: lerp(a.rasp ?? 0.12, b.rasp ?? 0.12, s),
    vibRate: lerp(a.vibRate ?? 5.5, b.vibRate ?? 5.5, s),
    vibDepth: lerp(a.vibDepth ?? 4, b.vibDepth ?? 4, s),
    f1: lerp(fa.f1, fb.f1, s),
    b1: lerp(fa.b1, fb.b1, s),
    f2: lerp(fa.f2, fb.f2, s),
    b2: lerp(fa.b2, fb.b2, s),
    f3: lerp(fa.f3, fb.f3, s),
    b3: lerp(fa.b3, fb.b3, s),
    f4: lerp(fa.f4, fb.f4, s),
    b4: lerp(fa.b4, fb.b4, s),
  };
}

function synthVocalPhrase(opts: VocalPhraseOptions): Float32Array {
  const len = Math.max(256, Math.round(SAMPLE_RATE * opts.duration));
  const dry = new Float32Array(len);
  const rng = createSeededRng(opts.seed);

  const svf1 = createSvf();
  const svf2 = createSvf();
  const svf3 = createSvf();
  const svf4 = createSvf();
  const svfNasal = createSvf();
  const svfFric = createSvf();

  const openQuotient = clamp(opts.openQuotient ?? 0.68, 0.35, 0.88);
  const tp = openQuotient * 0.72;
  const tn = openQuotient * 0.28;
  const jitter = opts.jitter ?? 0.015;
  const nasalBoost = opts.nasalBoost ?? 0;
  if (nasalBoost > 0) {
    updateSvfCoeffs(svfNasal, opts.nasalHz ?? 1920, opts.nasalBw ?? 180);
  }

  let phase = 0;
  let vibPhase = 0;
  let cycleParity = 1;
  let cycleJitter = 1;
  let dcX = 0;
  let dcY = 0;
  let noiseLp = 0;

  // Dual short circular comb buffers for Templar bucket helmet resonance
  const combLenA = Math.round(SAMPLE_RATE * 0.0044);
  const combLenB = Math.round(SAMPLE_RATE * 0.0068);
  const combBufA = opts.helmetComb ? new Float32Array(combLenA) : null;
  const combBufB = opts.helmetComb ? new Float32Array(combLenB) : null;
  let combIdxA = 0;
  let combIdxB = 0;
  let combLpA = 0;
  let combLpB = 0;

  let curFrame = sampleKeyframes(opts.keyframes, 0);

  for (let i = 0; i < len; i++) {
    const tNorm = i / len;
    const time = i / SAMPLE_RATE;

    if ((i & 3) === 0) {
      curFrame = sampleKeyframes(opts.keyframes, tNorm);
      const fs = opts.formantScale;
      updateSvfCoeffs(svf1, curFrame.f1 * fs, curFrame.b1);
      updateSvfCoeffs(svf2, curFrame.f2 * fs, curFrame.b2);
      updateSvfCoeffs(svf3, curFrame.f3 * fs, curFrame.b3);
      updateSvfCoeffs(svf4, curFrame.f4 * fs, curFrame.b4);
      if (curFrame.fricative > 0.005) {
        updateSvfCoeffs(svfFric, curFrame.fricativeHz, curFrame.fricativeHz * 0.45);
      }
    }

    vibPhase += (2 * Math.PI * curFrame.vibRate) / SAMPLE_RATE;
    const f = Math.max(45, curFrame.f0 * cycleJitter + Math.sin(vibPhase) * curFrame.vibDepth);
    phase += f / SAMPLE_RATE;
    if (phase >= 1) {
      phase -= Math.floor(phase);
      cycleParity = -cycleParity;
      cycleJitter = 1 + (rng() * 2 - 1) * jitter;
    }

    // Rosenberg differentiated glottal pulse
    let glottal = 0;
    if (phase < tp) {
      glottal = 0.55 * Math.sin((Math.PI * phase) / tp);
    } else if (phase < tp + tn) {
      glottal = -1.15 * Math.sin((Math.PI * (phase - tp)) / tn);
    }

    // Subharmonic vocal-fry / scream rasp + harmonic drive
    const rasp = curFrame.rasp;
    glottal *= 1 + cycleParity * rasp * 0.34;
    if (rasp > 0.02) {
      glottal = Math.tanh(glottal * (1 + rasp * 1.1));
    }

    const white = rng() * 2 - 1;
    noiseLp += 0.38 * (white - noiseLp);

    // Glottis-modulated breath aspiration
    const openWindow = phase < tp + tn ? 1.15 : 0.45;
    const breath = noiseLp * curFrame.breath * openWindow * 0.65;

    // DC blocker before formant filter bank
    const rawSource = glottal + breath;
    dcY = rawSource - dcX + 0.992 * dcY;
    dcX = rawSource;

    const f1Out = stepSvfBandpass(svf1, dcY);
    const f2Out = stepSvfBandpass(svf2, dcY);
    const f3Out = stepSvfBandpass(svf3, dcY);
    const f4Out = stepSvfBandpass(svf4, dcY);
    const nasalOut = nasalBoost > 0 ? stepSvfBandpass(svfNasal, dcY) : 0;

    // Klatt parallel alternating-sign summation prevents inter-formant cancellation
    let vocal =
      f1Out * 1.0 -
      f2Out * 0.78 +
      f3Out * 0.44 -
      f4Out * 0.22 +
      nasalOut * nasalBoost;

    if (curFrame.fricative > 0.005) {
      const fricNoise = stepSvfBandpass(svfFric, white);
      vocal += fricNoise * curFrame.fricative * 1.35;
    }

    let sample = vocal * curFrame.amp;

    // Optional Necromancer skeletal jaw-chatter AM tremolo
    if (opts.jawChatter) {
      const jc = opts.jawChatter;
      const inRange =
        tNorm >= (jc.startT ?? 0) && tNorm <= (jc.endT ?? 1);
      if (inRange) {
        const mod = 1 - jc.depth * 0.5 * (1 - Math.cos(2 * Math.PI * jc.hz * time));
        sample *= mod;
      }
    }

    // Optional Pyromancer fiery saturation + singed spark crackle
    if (opts.fireDrive && opts.fireDrive > 1) {
      sample = Math.tanh(sample * opts.fireDrive) * 0.92;
    }
    if (opts.fireCrackle && opts.fireCrackle > 0 && rng() > 1 - opts.fireCrackle) {
      sample += (rng() * 2 - 1) * 0.28 * curFrame.amp;
    }

    // Optional Templar bucket-helmet metallic resonance + hollow tin bonk
    if (opts.helmetComb && combBufA && combBufB) {
      const hc = opts.helmetComb;
      const tapA = combBufA[combIdxA];
      const tapB = combBufB[combIdxB];
      combLpA += 0.42 * (tapA - combLpA);
      combLpB += 0.42 * (tapB - combLpB);
      combBufA[combIdxA] = sample + combLpA * hc.feedback;
      combBufB[combIdxB] = sample + combLpB * hc.feedback;
      combIdxA = (combIdxA + 1) % combLenA;
      combIdxB = (combIdxB + 1) % combLenB;

      sample = sample * (1 - hc.mix * 0.32) + (tapA + tapB) * 0.5 * hc.mix;

      if (hc.bonkAtSec !== undefined && time >= hc.bonkAtSec) {
        const bt = time - hc.bonkAtSec;
        const bFreq = hc.bonkHz ?? 410;
        const bonk =
          (Math.sin(2 * Math.PI * bFreq * bt) * 0.65 +
            Math.sin(2 * Math.PI * (bFreq * 1.54) * bt) * 0.35) *
          Math.exp(-bt * 18) *
          0.34;
        sample += bonk;
      }
    }

    dry[i] = sample;
  }

  // Optional slapback / crypt / outdoor echo
  const mixed = new Float32Array(len);
  for (let i = 0; i < len; i++) {
    let val = dry[i];
    if (opts.echoTaps) {
      for (const tap of opts.echoTaps) {
        const dSamples = Math.round((tap.delayMs / 1000) * SAMPLE_RATE);
        if (i >= dSamples) {
          val += dry[i - dSamples] * tap.gain;
        }
      }
    }
    mixed[i] = val;
  }

  // Final warmth lowpass (~6200 Hz) + click-free fade-in/fade-out
  const alphaWarm = clamp(6200 / (6200 + SAMPLE_RATE / (2 * Math.PI)), 0.1, 0.9);
  let warmLp = 0;
  const fadeInSamples = Math.round(SAMPLE_RATE * 0.008);
  const fadeOutSamples = Math.round(SAMPLE_RATE * 0.025);

  let peak = 0;
  for (let i = 0; i < len; i++) {
    warmLp += alphaWarm * (mixed[i] - warmLp);
    let env = 1;
    if (i < fadeInSamples) env *= i / fadeInSamples;
    if (i > len - fadeOutSamples) env *= (len - i) / fadeOutSamples;
    const v = warmLp * env;
    mixed[i] = v;
    const av = Math.abs(v);
    if (av > peak) peak = av;
  }

  // Normalize to punchy 0.86 peak before warm tanh soft-limiting
  const norm = peak > 0.0001 ? 0.86 / peak : 1;
  for (let i = 0; i < len; i++) {
    mixed[i] = Math.tanh(mixed[i] * norm * 1.12);
  }

  return mixed;
}

function buildTemplarVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Templar];
  return [
    {
      callout: callouts[0], // "BWAUUUGH-oof!"
      samples: synthVocalPhrase({
        duration: 0.95,
        seed: 4101,
        formantScale: 0.80,
        openQuotient: 0.72,
        jitter: 0.018,
        helmetComb: { mix: 0.44, feedback: 0.38, bonkAtSec: 0.63, bonkHz: 390 },
        keyframes: [
          { t: 0.0, f0: 150, vowel: 'aw', amp: 0.85, breath: 0.14, rasp: 0.22, vibRate: 5.0, vibDepth: 3.5 },
          { t: 0.16, f0: 205, vowel: 'ah', amp: 1.18, breath: 0.18, rasp: 0.34, vibRate: 5.8, vibDepth: 6.0 },
          { t: 0.42, f0: 162, vowel: 'aw', amp: 1.05, breath: 0.2, rasp: 0.36, vibRate: 5.5, vibDepth: 6.5 },
          { t: 0.58, f0: 95, vowel: 'oo', amp: 0.55, breath: 0.24, rasp: 0.42, vibRate: 4.5, vibDepth: 3.0 },
          { t: 0.64, f0: 112, vowel: 'uh', amp: 0.95, breath: 0.32, rasp: 0.24, vibRate: 4.0, vibDepth: 2.0 },
          { t: 0.78, f0: 84, vowel: 'uh', amp: 0.52, breath: 0.36, rasp: 0.28, vibRate: 3.5, vibDepth: 1.5 },
          { t: 1.0, f0: 72, vowel: 'oo', amp: 0.08, breath: 0.2, rasp: 0.2, vibRate: 3.0, vibDepth: 1.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "NOOO-O-O-ugh!"
      samples: synthVocalPhrase({
        duration: 1.02,
        seed: 4102,
        formantScale: 0.80,
        openQuotient: 0.74,
        jitter: 0.016,
        helmetComb: { mix: 0.42, feedback: 0.38 },
        keyframes: [
          { t: 0.0, f0: 132, vowel: 'oh', amp: 0.88, breath: 0.12, rasp: 0.16, vibRate: 6.2, vibDepth: 6.0 },
          { t: 0.22, f0: 225, vowel: 'ah', amp: 1.15, breath: 0.16, rasp: 0.26, vibRate: 6.5, vibDepth: 11.0 },
          { t: 0.52, f0: 178, vowel: 'oh', amp: 0.98, breath: 0.18, rasp: 0.32, vibRate: 6.5, vibDepth: 10.5 },
          { t: 0.76, f0: 118, vowel: 'oo', amp: 0.68, breath: 0.24, rasp: 0.38, vibRate: 5.2, vibDepth: 5.5 },
          { t: 1.0, f0: 80, vowel: 'uh', amp: 0.14, breath: 0.3, rasp: 0.45, vibRate: 4.0, vibDepth: 2.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "MY SHIEEELD-urk!"
      samples: synthVocalPhrase({
        duration: 0.90,
        seed: 4103,
        formantScale: 0.80,
        openQuotient: 0.70,
        jitter: 0.017,
        helmetComb: { mix: 0.44, feedback: 0.38, bonkAtSec: 0.58, bonkHz: 455 },
        keyframes: [
          { t: 0.0, f0: 165, vowel: 'ah', amp: 0.95, breath: 0.14, rasp: 0.22, vibRate: 5.5, vibDepth: 4.0 },
          { t: 0.18, f0: 215, vowel: 'ih', amp: 1.08, breath: 0.18, fricative: 0.32, fricativeHz: 2400, rasp: 0.26, vibRate: 6.0, vibDepth: 5.5 },
          { t: 0.42, f0: 240, vowel: 'ee', amp: 1.15, breath: 0.16, fricative: 0.0, rasp: 0.32, vibRate: 6.4, vibDepth: 7.0 },
          { t: 0.58, f0: 140, vowel: 'uh', amp: 0.82, breath: 0.28, fricative: 0.22, fricativeHz: 1500, rasp: 0.44, vibRate: 4.2, vibDepth: 2.5 },
          { t: 0.78, f0: 86, vowel: 'uh', amp: 0.46, breath: 0.32, rasp: 0.48, vibRate: 3.5, vibDepth: 1.5 },
          { t: 1.0, f0: 68, vowel: 'oo', amp: 0.08, breath: 0.2, rasp: 0.3, vibRate: 3.0, vibDepth: 1.0 },
        ],
      }),
    },
  ];
}

function buildRangerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Ranger];
  return [
    {
      callout: callouts[0], // "YEE-AAH-HOOEY!"
      samples: synthVocalPhrase({
        duration: 0.88,
        seed: 4201,
        formantScale: 1.08,
        openQuotient: 0.65,
        jitter: 0.014,
        echoTaps: [{ delayMs: 92, gain: 0.14 }],
        keyframes: [
          { t: 0.0, f0: 300, vowel: 'ee', amp: 0.85, breath: 0.14, rasp: 0.10, vibRate: 6.5, vibDepth: 6.0 },
          { t: 0.18, f0: 560, vowel: 'ae', amp: 1.15, breath: 0.16, rasp: 0.16, vibRate: 7.0, vibDepth: 9.0 },
          { t: 0.36, f0: 410, vowel: 'ah', amp: 0.96, breath: 0.14, rasp: 0.14, vibRate: 7.2, vibDepth: 8.0 },
          { t: 0.48, f0: 595, vowel: 'ee', amp: 1.18, breath: 0.18, rasp: 0.22, vibRate: 7.5, vibDepth: 10.0 },
          { t: 0.72, f0: 340, vowel: 'oo', amp: 0.82, breath: 0.2, rasp: 0.12, vibRate: 6.2, vibDepth: 6.0 },
          { t: 1.0, f0: 225, vowel: 'ee', amp: 0.12, breath: 0.24, rasp: 0.1, vibRate: 5.0, vibDepth: 4.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "YAA-OO-WAHH-ow!"
      samples: synthVocalPhrase({
        duration: 0.92,
        seed: 4202,
        formantScale: 1.08,
        openQuotient: 0.66,
        jitter: 0.015,
        echoTaps: [{ delayMs: 92, gain: 0.14 }],
        keyframes: [
          { t: 0.0, f0: 265, vowel: 'ah', amp: 0.9, breath: 0.14, rasp: 0.14, vibRate: 6.0, vibDepth: 5.0 },
          { t: 0.19, f0: 510, vowel: 'oo', amp: 1.12, breath: 0.15, rasp: 0.12, vibRate: 6.8, vibDepth: 8.0 },
          { t: 0.38, f0: 290, vowel: 'ah', amp: 0.98, breath: 0.16, rasp: 0.18, vibRate: 6.4, vibDepth: 6.0 },
          { t: 0.58, f0: 540, vowel: 'ee', amp: 1.16, breath: 0.18, rasp: 0.2, vibRate: 7.4, vibDepth: 9.0 },
          { t: 0.80, f0: 270, vowel: 'oh', amp: 0.76, breath: 0.22, rasp: 0.16, vibRate: 5.8, vibDepth: 5.0 },
          { t: 1.0, f0: 195, vowel: 'oh', amp: 0.10, breath: 0.25, rasp: 0.12, vibRate: 5.0, vibDepth: 3.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "EEK—WHOAAA!"
      samples: synthVocalPhrase({
        duration: 0.84,
        seed: 4203,
        formantScale: 1.08,
        openQuotient: 0.64,
        jitter: 0.015,
        echoTaps: [{ delayMs: 92, gain: 0.14 }],
        keyframes: [
          { t: 0.0, f0: 460, vowel: 'ee', amp: 1.0, breath: 0.16, rasp: 0.18, vibRate: 8.0, vibDepth: 8.0 },
          { t: 0.16, f0: 640, vowel: 'ee', amp: 1.16, breath: 0.18, fricative: 0.24, fricativeHz: 3200, rasp: 0.2, vibRate: 8.5, vibDepth: 10.0 },
          { t: 0.34, f0: 410, vowel: 'oh', amp: 0.95, breath: 0.16, fricative: 0.0, rasp: 0.14, vibRate: 6.8, vibDepth: 8.0 },
          { t: 0.64, f0: 295, vowel: 'ah', amp: 0.86, breath: 0.2, rasp: 0.16, vibRate: 6.2, vibDepth: 7.0 },
          { t: 1.0, f0: 185, vowel: 'oo', amp: 0.10, breath: 0.24, rasp: 0.14, vibRate: 5.0, vibDepth: 4.0 },
        ],
      }),
    },
  ];
}

function buildNecromancerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Necromancer];
  return [
    {
      callout: callouts[0], // "NYEEH-HEH-URGH!"
      samples: synthVocalPhrase({
        duration: 0.96,
        seed: 4301,
        formantScale: 0.96,
        openQuotient: 0.56,
        jitter: 0.024,
        nasalHz: 1920,
        nasalBw: 180,
        nasalBoost: 0.48,
        jawChatter: { hz: 22, depth: 0.48, startT: 0.1, endT: 0.72 },
        echoTaps: [
          { delayMs: 78, gain: 0.28 },
          { delayMs: 152, gain: 0.15 },
        ],
        keyframes: [
          { t: 0.0, f0: 310, vowel: 'ee', amp: 0.92, breath: 0.22, rasp: 0.52, vibRate: 8.5, vibDepth: 9.0 },
          { t: 0.24, f0: 445, vowel: 'eh', amp: 1.12, breath: 0.26, rasp: 0.62, vibRate: 9.5, vibDepth: 12.0 },
          { t: 0.52, f0: 360, vowel: 'ae', amp: 0.96, breath: 0.28, rasp: 0.66, vibRate: 9.0, vibDepth: 11.0 },
          { t: 0.78, f0: 205, vowel: 'uh', amp: 0.72, breath: 0.34, rasp: 0.74, vibRate: 7.0, vibDepth: 7.0 },
          { t: 1.0, f0: 128, vowel: 'uh', amp: 0.10, breath: 0.38, rasp: 0.78, vibRate: 5.5, vibDepth: 4.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "WOOO-OOO-bleh!"
      samples: synthVocalPhrase({
        duration: 0.94,
        seed: 4302,
        formantScale: 0.96,
        openQuotient: 0.58,
        jitter: 0.022,
        nasalHz: 1920,
        nasalBw: 180,
        nasalBoost: 0.46,
        jawChatter: { hz: 19.5, depth: 0.36, startT: 0.18, endT: 0.68 },
        echoTaps: [
          { delayMs: 78, gain: 0.28 },
          { delayMs: 152, gain: 0.15 },
        ],
        keyframes: [
          { t: 0.0, f0: 430, vowel: 'oo', amp: 0.95, breath: 0.26, rasp: 0.36, vibRate: 9.5, vibDepth: 16.0 },
          { t: 0.35, f0: 340, vowel: 'oh', amp: 1.08, breath: 0.24, rasp: 0.44, vibRate: 9.5, vibDepth: 18.0 },
          { t: 0.62, f0: 150, vowel: 'oo', amp: 0.65, breath: 0.30, rasp: 0.58, vibRate: 8.0, vibDepth: 10.0 },
          { t: 0.74, f0: 210, vowel: 'ae', amp: 0.88, breath: 0.32, fricative: 0.22, fricativeHz: 1900, rasp: 0.76, vibRate: 6.5, vibDepth: 5.0 },
          { t: 1.0, f0: 95, vowel: 'ae', amp: 0.08, breath: 0.36, fricative: 0.12, fricativeHz: 1600, rasp: 0.82, vibRate: 5.0, vibDepth: 3.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "MY BOOONES-ack!"
      samples: synthVocalPhrase({
        duration: 0.90,
        seed: 4303,
        formantScale: 0.96,
        openQuotient: 0.55,
        jitter: 0.025,
        nasalHz: 1920,
        nasalBw: 180,
        nasalBoost: 0.48,
        jawChatter: { hz: 24.5, depth: 0.54, startT: 0.22, endT: 0.78 },
        echoTaps: [
          { delayMs: 78, gain: 0.28 },
          { delayMs: 152, gain: 0.15 },
        ],
        keyframes: [
          { t: 0.0, f0: 270, vowel: 'aw', amp: 0.92, breath: 0.22, rasp: 0.54, vibRate: 8.0, vibDepth: 8.0 },
          { t: 0.25, f0: 395, vowel: 'oo', amp: 1.12, breath: 0.24, rasp: 0.60, vibRate: 9.2, vibDepth: 12.0 },
          { t: 0.48, f0: 250, vowel: 'oo', amp: 0.92, breath: 0.26, rasp: 0.65, vibRate: 8.8, vibDepth: 10.0 },
          { t: 0.70, f0: 420, vowel: 'ae', amp: 1.05, breath: 0.30, fricative: 0.26, fricativeHz: 2600, rasp: 0.75, vibRate: 9.8, vibDepth: 11.0 },
          { t: 1.0, f0: 115, vowel: 'uh', amp: 0.10, breath: 0.35, fricative: 0.10, fricativeHz: 2200, rasp: 0.8, vibRate: 6.0, vibDepth: 4.0 },
        ],
      }),
    },
  ];
}

function buildPyromancerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Pyromancer];
  return [
    {
      callout: callouts[0], // "HEE-YEEEOOWCH!"
      samples: synthVocalPhrase({
        duration: 0.92,
        seed: 4401,
        formantScale: 1.24,
        openQuotient: 0.62,
        jitter: 0.02,
        fireDrive: 1.38,
        fireCrackle: 0.008,
        keyframes: [
          { t: 0.0, f0: 540, vowel: 'ee', amp: 0.88, breath: 0.18, rasp: 0.22, vibRate: 11.5, vibDepth: 14.0 },
          { t: 0.14, f0: 610, vowel: 'ee', amp: 0.95, breath: 0.18, rasp: 0.26, vibRate: 12.0, vibDepth: 16.0 },
          { t: 0.26, f0: 480, vowel: 'ee', amp: 0.82, breath: 0.2, rasp: 0.30, vibRate: 12.5, vibDepth: 14.0 },
          { t: 0.46, f0: 920, vowel: 'ae', amp: 1.22, breath: 0.22, rasp: 0.42, vibRate: 13.5, vibDepth: 22.0 },
          { t: 0.70, f0: 680, vowel: 'ah', amp: 1.05, breath: 0.22, rasp: 0.38, vibRate: 12.5, vibDepth: 18.0 },
          { t: 1.0, f0: 310, vowel: 'oo', amp: 0.12, breath: 0.26, rasp: 0.28, vibRate: 10.0, vibDepth: 9.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "WEEEE-EEEEK-pff!"
      samples: synthVocalPhrase({
        duration: 0.88,
        seed: 4402,
        formantScale: 1.24,
        openQuotient: 0.60,
        jitter: 0.018,
        fireDrive: 1.32,
        fireCrackle: 0.006,
        keyframes: [
          { t: 0.0, f0: 390, vowel: 'ee', amp: 0.88, breath: 0.16, rasp: 0.18, vibRate: 11.0, vibDepth: 12.0 },
          { t: 0.32, f0: 710, vowel: 'ee', amp: 1.1, breath: 0.18, rasp: 0.28, vibRate: 12.8, vibDepth: 18.0 },
          { t: 0.60, f0: 960, vowel: 'ae', amp: 1.2, breath: 0.2, rasp: 0.38, vibRate: 14.0, vibDepth: 22.0 },
          { t: 0.74, f0: 510, vowel: 'ih', amp: 0.58, breath: 0.28, fricative: 0.45, fricativeHz: 1800, rasp: 0.22, vibRate: 11.0, vibDepth: 10.0 },
          { t: 1.0, f0: 280, vowel: 'oo', amp: 0.08, breath: 0.42, fricative: 0.72, fricativeHz: 1800, rasp: 0.18, vibRate: 8.0, vibDepth: 4.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "HOT-HOT-AAAHH!"
      samples: synthVocalPhrase({
        duration: 0.86,
        seed: 4403,
        formantScale: 1.24,
        openQuotient: 0.62,
        jitter: 0.02,
        fireDrive: 1.36,
        fireCrackle: 0.009,
        keyframes: [
          { t: 0.0, f0: 470, vowel: 'ah', amp: 0.96, breath: 0.2, fricative: 0.16, fricativeHz: 2200, rasp: 0.24, vibRate: 11.5, vibDepth: 12.0 },
          { t: 0.18, f0: 580, vowel: 'ah', amp: 1.04, breath: 0.22, fricative: 0.16, fricativeHz: 2200, rasp: 0.28, vibRate: 12.0, vibDepth: 14.0 },
          { t: 0.42, f0: 820, vowel: 'ae', amp: 1.22, breath: 0.22, fricative: 0.0, rasp: 0.42, vibRate: 13.8, vibDepth: 22.0 },
          { t: 0.72, f0: 560, vowel: 'ah', amp: 0.96, breath: 0.24, rasp: 0.36, vibRate: 12.2, vibDepth: 16.0 },
          { t: 1.0, f0: 340, vowel: 'oh', amp: 0.12, breath: 0.28, rasp: 0.28, vibRate: 10.0, vibDepth: 8.0 },
        ],
      }),
    },
  ];
}

function buildShadowbladeVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Shadowblade];
  return [
    {
      callout: callouts[0], // "HWAH—KHH—oof..."
      samples: synthVocalPhrase({
        duration: 0.90,
        seed: 4501,
        formantScale: 0.99,
        openQuotient: 0.72,
        jitter: 0.016,
        echoTaps: [
          { delayMs: 54, gain: 0.24 },
          { delayMs: 108, gain: 0.11 },
        ],
        keyframes: [
          { t: 0.0, f0: 260, vowel: 'ah', amp: 1.05, breath: 0.32, fricative: 0.15, fricativeHz: 2800, rasp: 0.26, vibRate: 5.5, vibDepth: 4.0 },
          { t: 0.18, f0: 370, vowel: 'ah', amp: 1.15, breath: 0.36, fricative: 0.08, fricativeHz: 2800, rasp: 0.30, vibRate: 6.0, vibDepth: 5.0 },
          { t: 0.34, f0: 210, vowel: 'uh', amp: 0.72, breath: 0.56, fricative: 0.68, fricativeHz: 2500, rasp: 0.42, vibRate: 4.8, vibDepth: 3.0 },
          { t: 0.52, f0: 140, vowel: 'uh', amp: 0.26, breath: 0.48, fricative: 0.32, fricativeHz: 2500, rasp: 0.3, vibRate: 4.0, vibDepth: 2.0 },
          { t: 0.68, f0: 135, vowel: 'oo', amp: 0.68, breath: 0.62, fricative: 0.0, rasp: 0.12, vibRate: 3.8, vibDepth: 1.5 },
          { t: 1.0, f0: 98, vowel: 'oo', amp: 0.08, breath: 0.65, rasp: 0.1, vibRate: 3.2, vibDepth: 1.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "SSSHH—GAAH-eek!"
      samples: synthVocalPhrase({
        duration: 0.82,
        seed: 4502,
        formantScale: 0.99,
        openQuotient: 0.68,
        jitter: 0.018,
        echoTaps: [
          { delayMs: 54, gain: 0.24 },
          { delayMs: 108, gain: 0.11 },
        ],
        keyframes: [
          { t: 0.0, f0: 190, vowel: 'ih', amp: 0.68, breath: 0.45, fricative: 0.85, fricativeHz: 4600, rasp: 0.16, vibRate: 5.0, vibDepth: 3.0 },
          { t: 0.24, f0: 220, vowel: 'ah', amp: 1.08, breath: 0.35, fricative: 0.12, fricativeHz: 3400, rasp: 0.44, vibRate: 6.2, vibDepth: 6.0 },
          { t: 0.48, f0: 255, vowel: 'ah', amp: 1.02, breath: 0.32, fricative: 0.0, rasp: 0.38, vibRate: 6.5, vibDepth: 7.0 },
          { t: 0.64, f0: 590, vowel: 'ee', amp: 1.12, breath: 0.26, rasp: 0.16, vibRate: 9.0, vibDepth: 11.0 },
          { t: 1.0, f0: 240, vowel: 'ae', amp: 0.10, breath: 0.42, rasp: 0.14, vibRate: 6.0, vibDepth: 4.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "WAA-TAAH-blegh!"
      samples: synthVocalPhrase({
        duration: 0.88,
        seed: 4503,
        formantScale: 0.99,
        openQuotient: 0.70,
        jitter: 0.017,
        echoTaps: [
          { delayMs: 54, gain: 0.24 },
          { delayMs: 108, gain: 0.11 },
        ],
        keyframes: [
          { t: 0.0, f0: 240, vowel: 'ah', amp: 1.0, breath: 0.30, rasp: 0.22, vibRate: 5.5, vibDepth: 4.0 },
          { t: 0.16, f0: 390, vowel: 'ah', amp: 1.1, breath: 0.34, rasp: 0.26, vibRate: 6.0, vibDepth: 5.0 },
          { t: 0.30, f0: 280, vowel: 'ah', amp: 0.92, breath: 0.32, rasp: 0.24, vibRate: 6.0, vibDepth: 4.5 },
          { t: 0.44, f0: 430, vowel: 'ah', amp: 1.15, breath: 0.35, rasp: 0.32, vibRate: 6.8, vibDepth: 6.5 },
          { t: 0.66, f0: 170, vowel: 'eh', amp: 0.74, breath: 0.58, fricative: 0.22, fricativeHz: 2100, rasp: 0.56, vibRate: 4.8, vibDepth: 3.0 },
          { t: 1.0, f0: 105, vowel: 'uh', amp: 0.08, breath: 0.64, fricative: 0.10, fricativeHz: 1800, rasp: 0.52, vibRate: 4.0, vibDepth: 2.0 },
        ],
      }),
    },
  ];
}

export function synthesizeAllClassDeathVoices(): Map<ClassId, ClassDeathVoiceVariant[]> {
  const map = new Map<ClassId, ClassDeathVoiceVariant[]>();
  map.set(ClassId.Templar, buildTemplarVariants());
  map.set(ClassId.Ranger, buildRangerVariants());
  map.set(ClassId.Necromancer, buildNecromancerVariants());
  map.set(ClassId.Pyromancer, buildPyromancerVariants());
  map.set(ClassId.Shadowblade, buildShadowbladeVariants());
  return map;
}
