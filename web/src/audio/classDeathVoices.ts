import { ClassId } from '../config/types';

export interface ClassDeathVoiceVariant {
  callout: string;
  samples: Float32Array;
}

export const CLASS_DEATH_VOICE_CALLOUTS: Record<ClassId, readonly string[]> = {
  [ClassId.Templar]: ['GAH!', 'URGH!', 'NOOO!'],
  [ClassId.Ranger]: ['AGH!', 'WHOA!', 'ACK!'],
  [ClassId.Necromancer]: ['GRAAH...', 'CURSES!', 'HSSSS...'],
  [ClassId.Pyromancer]: ['AAAH!', 'YOWCH!', 'HOT!'],
  [ClassId.Shadowblade]: ['KHH...!', 'GAH!', 'TCHK!'],
  [ClassId.Warlord]: ['GHRR!', 'OAF!', 'ARGH!'],
  [ClassId.Oracle]: ['AH!', 'NO!', 'OH!'],
  [ClassId.Kitsune]: ['YIP!', 'EEP!', 'ACK!'],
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
  ah: { f1: 730, b1: 95, f2: 1090, b2: 115, f3: 2440, b3: 175, f4: 3400, b4: 240 },
  ae: { f1: 660, b1: 90, f2: 1720, b2: 125, f3: 2410, b3: 175, f4: 3450, b4: 240 },
  eh: { f1: 530, b1: 85, f2: 1840, b2: 120, f3: 2480, b3: 175, f4: 3500, b4: 240 },
  ee: { f1: 280, b1: 75, f2: 2260, b2: 125, f3: 2980, b3: 195, f4: 3720, b4: 250 },
  ih: { f1: 400, b1: 78, f2: 1980, b2: 120, f3: 2540, b3: 180, f4: 3520, b4: 240 },
  oh: { f1: 455, b1: 80, f2: 810, b2: 100, f3: 2440, b3: 175, f4: 3350, b4: 230 },
  oo: { f1: 310, b1: 75, f2: 870, b2: 105, f3: 2240, b3: 170, f4: 3300, b4: 230 },
  uh: { f1: 520, b1: 90, f2: 1190, b2: 115, f3: 2390, b3: 175, f4: 3400, b4: 240 },
  aw: { f1: 570, b1: 90, f2: 840, b2: 105, f3: 2410, b3: 175, f4: 3350, b4: 235 },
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
  // Widen formant bandwidths (* 1.28) so formants sound smooth & human rather than metallic
  const safeBw = Math.max(48, bw * 1.28);
  const q = clamp(safeFc / safeBw, 0.7, 24);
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
  t: number;
  f0: number;
  vowel: VowelId;
  amp: number;
  breath?: number;
  fricative?: number;
  fricativeHz?: number;
  rasp?: number;
  vibRate?: number;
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
  helmetComb?: {
    mix: number;
    feedback: number;
  };
  jawChatter?: {
    hz: number;
    depth: number;
    startT?: number;
    endT?: number;
  };
  echoTaps?: Array<{ delayMs: number; gain: number }>;
  fireDrive?: number;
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
  const s = u * u * (3 - 2 * u);

  const fa = VOWEL_FORMANTS[a.vowel];
  const fb = VOWEL_FORMANTS[b.vowel];

  return {
    f0: lerp(a.f0, b.f0, s),
    amp: lerp(a.amp, b.amp, s),
    breath: lerp(a.breath ?? 0.16, b.breath ?? 0.16, s),
    fricative: lerp(a.fricative ?? 0, b.fricative ?? 0, s),
    fricativeHz: lerp(a.fricativeHz ?? 2600, b.fricativeHz ?? 2600, s),
    rasp: lerp(a.rasp ?? 0.12, b.rasp ?? 0.12, s),
    vibRate: lerp(a.vibRate ?? 5.5, b.vibRate ?? 5.5, s),
    vibDepth: lerp(a.vibDepth ?? 3.5, b.vibDepth ?? 3.5, s),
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
  const jitter = opts.jitter ?? 0.014;
  const nasalBoost = opts.nasalBoost ?? 0;
  if (nasalBoost > 0) {
    updateSvfCoeffs(svfNasal, opts.nasalHz ?? 1850, opts.nasalBw ?? 220);
  }

  // Warm glottal spectral tilt low-pass (~1400 Hz)
  const alphaTilt = clamp(1400 / (1400 + SAMPLE_RATE / (2 * Math.PI)), 0.05, 0.8);
  let glottalTiltLp = 0;

  let phase = 0;
  let vibPhase = 0;
  let cycleParity = 1;
  let cycleJitter = 1;
  let dcX = 0;
  let dcY = 0;
  let noiseLp = 0;

  // Subtle short circular comb buffers for gentle knight-visor room reflection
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

    // Softened rasp so vocal fry stays natural instead of robotic
    const rasp = clamp(curFrame.rasp, 0, 0.55);
    glottal *= 1 + cycleParity * rasp * 0.15;
    if (rasp > 0.02) {
      glottal = Math.tanh(glottal * (1 + rasp * 0.45));
    }

    // Spectral tilt keeps the voice chesty and human
    glottalTiltLp += alphaTilt * (glottal - glottalTiltLp);
    glottal = glottalTiltLp;

    const white = rng() * 2 - 1;
    noiseLp += 0.34 * (white - noiseLp);

    const openWindow = phase < tp + tn ? 1.12 : 0.48;
    const breath = noiseLp * curFrame.breath * openWindow * 0.62;

    const rawSource = glottal + breath;
    dcY = rawSource - dcX + 0.992 * dcY;
    dcX = rawSource;

    const f1Out = stepSvfBandpass(svf1, dcY);
    const f2Out = stepSvfBandpass(svf2, dcY);
    const f3Out = stepSvfBandpass(svf3, dcY);
    const f4Out = stepSvfBandpass(svf4, dcY);
    const nasalOut = nasalBoost > 0 ? stepSvfBandpass(svfNasal, dcY) : 0;

    let vocal =
      f1Out * 1.0 -
      f2Out * 0.72 +
      f3Out * 0.38 -
      f4Out * 0.18 +
      nasalOut * nasalBoost;

    if (curFrame.fricative > 0.005) {
      const fricNoise = stepSvfBandpass(svfFric, white);
      vocal += fricNoise * curFrame.fricative * 0.95;
    }

    let sample = vocal * curFrame.amp;

    if (opts.jawChatter) {
      const jc = opts.jawChatter;
      const inRange = tNorm >= (jc.startT ?? 0) && tNorm <= (jc.endT ?? 1);
      if (inRange) {
        const depth = Math.min(0.14, jc.depth);
        const mod = 1 - depth * 0.5 * (1 - Math.cos(2 * Math.PI * jc.hz * time));
        sample *= mod;
      }
    }

    if (opts.fireDrive && opts.fireDrive > 1) {
      sample = Math.tanh(sample * opts.fireDrive) * 0.94;
    }

    if (opts.helmetComb && combBufA && combBufB) {
      const mix = Math.min(0.16, opts.helmetComb.mix);
      const fb = Math.min(0.14, opts.helmetComb.feedback);
      const tapA = combBufA[combIdxA];
      const tapB = combBufB[combIdxB];
      combLpA += 0.38 * (tapA - combLpA);
      combLpB += 0.38 * (tapB - combLpB);
      combBufA[combIdxA] = sample + combLpA * fb;
      combBufB[combIdxB] = sample + combLpB * fb;
      combIdxA = (combIdxA + 1) % combLenA;
      combIdxB = (combIdxB + 1) % combLenB;

      sample = sample * (1 - mix * 0.3) + (tapA + tapB) * 0.5 * mix;
    }

    dry[i] = sample;
  }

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

  // Warmth lowpass (~3800 Hz) + click-free fade-in/fade-out
  const alphaWarm = clamp(3800 / (3800 + SAMPLE_RATE / (2 * Math.PI)), 0.1, 0.9);
  let warmLp = 0;
  const fadeInSamples = Math.round(SAMPLE_RATE * 0.01);
  const fadeOutSamples = Math.round(SAMPLE_RATE * 0.035);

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

  const norm = peak > 0.0001 ? 0.74 / peak : 1;
  for (let i = 0; i < len; i++) {
    mixed[i] = Math.tanh(mixed[i] * norm * 1.05);
  }

  return mixed;
}

function buildTemplarVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Templar];
  return [
    {
      callout: callouts[0], // "GAH!"
      samples: synthVocalPhrase({
        duration: 0.39,
        seed: 4101,
        formantScale: 0.86,
        openQuotient: 0.72,
        jitter: 0.014,
        helmetComb: { mix: 0.14, feedback: 0.12 },
        keyframes: [
          { t: 0.0, f0: 142, vowel: 'ah', amp: 0.95, breath: 0.18, rasp: 0.16, vibRate: 5.0, vibDepth: 2.5 },
          { t: 0.25, f0: 132, vowel: 'aw', amp: 1.05, breath: 0.2, rasp: 0.2, vibRate: 4.8, vibDepth: 2.5 },
          { t: 0.65, f0: 102, vowel: 'uh', amp: 0.62, breath: 0.26, rasp: 0.22, vibRate: 4.0, vibDepth: 1.5 },
          { t: 1.0, f0: 84, vowel: 'uh', amp: 0.08, breath: 0.22, rasp: 0.16, vibRate: 3.5, vibDepth: 1.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "URGH!"
      samples: synthVocalPhrase({
        duration: 0.42,
        seed: 4102,
        formantScale: 0.86,
        openQuotient: 0.74,
        jitter: 0.015,
        helmetComb: { mix: 0.15, feedback: 0.13 },
        keyframes: [
          { t: 0.0, f0: 128, vowel: 'uh', amp: 0.92, breath: 0.2, rasp: 0.2, vibRate: 4.5, vibDepth: 2.0 },
          { t: 0.3, f0: 118, vowel: 'aw', amp: 1.0, breath: 0.24, rasp: 0.24, vibRate: 4.5, vibDepth: 2.5 },
          { t: 0.7, f0: 94, vowel: 'uh', amp: 0.56, breath: 0.28, rasp: 0.24, vibRate: 4.0, vibDepth: 1.5 },
          { t: 1.0, f0: 82, vowel: 'oo', amp: 0.08, breath: 0.22, rasp: 0.18, vibRate: 3.5, vibDepth: 1.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "NOOO!"
      samples: synthVocalPhrase({
        duration: 0.46,
        seed: 4103,
        formantScale: 0.86,
        openQuotient: 0.71,
        jitter: 0.014,
        helmetComb: { mix: 0.16, feedback: 0.14 },
        keyframes: [
          { t: 0.0, f0: 145, vowel: 'oh', amp: 0.95, breath: 0.14, rasp: 0.14, vibRate: 5.5, vibDepth: 3.5 },
          { t: 0.35, f0: 136, vowel: 'oh', amp: 1.04, breath: 0.16, rasp: 0.18, vibRate: 5.5, vibDepth: 4.0 },
          { t: 0.72, f0: 108, vowel: 'aw', amp: 0.65, breath: 0.22, rasp: 0.2, vibRate: 4.8, vibDepth: 2.5 },
          { t: 1.0, f0: 86, vowel: 'uh', amp: 0.08, breath: 0.24, rasp: 0.16, vibRate: 4.0, vibDepth: 1.5 },
        ],
      }),
    },
  ];
}

function buildRangerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Ranger];
  return [
    {
      callout: callouts[0], // "AGH!"
      samples: synthVocalPhrase({
        duration: 0.33,
        seed: 4201,
        formantScale: 1.05,
        openQuotient: 0.65,
        jitter: 0.012,
        echoTaps: [{ delayMs: 75, gain: 0.08 }],
        keyframes: [
          { t: 0.0, f0: 255, vowel: 'ah', amp: 0.96, breath: 0.16, rasp: 0.1, vibRate: 5.5, vibDepth: 3.0 },
          { t: 0.3, f0: 235, vowel: 'ae', amp: 1.0, breath: 0.18, rasp: 0.12, vibRate: 5.5, vibDepth: 3.0 },
          { t: 0.7, f0: 192, vowel: 'uh', amp: 0.52, breath: 0.24, rasp: 0.12, vibRate: 5.0, vibDepth: 2.0 },
          { t: 1.0, f0: 175, vowel: 'uh', amp: 0.08, breath: 0.22, rasp: 0.1, vibRate: 4.5, vibDepth: 1.5 },
        ],
      }),
    },
    {
      callout: callouts[1], // "WHOA!"
      samples: synthVocalPhrase({
        duration: 0.38,
        seed: 4202,
        formantScale: 1.05,
        openQuotient: 0.66,
        jitter: 0.012,
        echoTaps: [{ delayMs: 75, gain: 0.08 }],
        keyframes: [
          { t: 0.0, f0: 215, vowel: 'oo', amp: 0.88, breath: 0.16, rasp: 0.08, vibRate: 5.5, vibDepth: 3.0 },
          { t: 0.34, f0: 260, vowel: 'oh', amp: 1.02, breath: 0.16, rasp: 0.1, vibRate: 5.8, vibDepth: 3.5 },
          { t: 0.72, f0: 210, vowel: 'ah', amp: 0.58, breath: 0.2, rasp: 0.1, vibRate: 5.2, vibDepth: 2.5 },
          { t: 1.0, f0: 178, vowel: 'uh', amp: 0.08, breath: 0.22, rasp: 0.08, vibRate: 4.5, vibDepth: 1.5 },
        ],
      }),
    },
    {
      callout: callouts[2], // "ACK!"
      samples: synthVocalPhrase({
        duration: 0.30,
        seed: 4203,
        formantScale: 1.05,
        openQuotient: 0.64,
        jitter: 0.013,
        echoTaps: [{ delayMs: 75, gain: 0.08 }],
        keyframes: [
          { t: 0.0, f0: 248, vowel: 'ae', amp: 0.96, breath: 0.18, rasp: 0.12, vibRate: 5.5, vibDepth: 2.5 },
          { t: 0.4, f0: 222, vowel: 'eh', amp: 0.9, breath: 0.22, fricative: 0.18, fricativeHz: 2400, rasp: 0.14, vibRate: 5.0, vibDepth: 2.0 },
          { t: 1.0, f0: 176, vowel: 'uh', amp: 0.08, breath: 0.26, fricative: 0.08, fricativeHz: 2000, rasp: 0.1, vibRate: 4.5, vibDepth: 1.5 },
        ],
      }),
    },
  ];
}

function buildNecromancerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Necromancer];
  return [
    {
      callout: callouts[0], // "GRAAH..."
      samples: synthVocalPhrase({
        duration: 0.45,
        seed: 4301,
        formantScale: 0.94,
        openQuotient: 0.64,
        jitter: 0.018,
        jawChatter: { hz: 7.5, depth: 0.12, startT: 0.15, endT: 0.85 },
        echoTaps: [
          { delayMs: 72, gain: 0.14 },
          { delayMs: 140, gain: 0.07 },
        ],
        keyframes: [
          { t: 0.0, f0: 168, vowel: 'ah', amp: 0.92, breath: 0.28, rasp: 0.34, vibRate: 5.0, vibDepth: 3.0 },
          { t: 0.34, f0: 152, vowel: 'aw', amp: 1.0, breath: 0.32, rasp: 0.38, vibRate: 5.2, vibDepth: 3.5 },
          { t: 0.72, f0: 118, vowel: 'uh', amp: 0.58, breath: 0.38, rasp: 0.36, vibRate: 4.5, vibDepth: 2.0 },
          { t: 1.0, f0: 102, vowel: 'oo', amp: 0.08, breath: 0.34, rasp: 0.28, vibRate: 4.0, vibDepth: 1.5 },
        ],
      }),
    },
    {
      callout: callouts[1], // "CURSES!"
      samples: synthVocalPhrase({
        duration: 0.44,
        seed: 4302,
        formantScale: 0.94,
        openQuotient: 0.62,
        jitter: 0.017,
        jawChatter: { hz: 8.2, depth: 0.1, startT: 0.1, endT: 0.8 },
        echoTaps: [
          { delayMs: 72, gain: 0.14 },
          { delayMs: 140, gain: 0.07 },
        ],
        keyframes: [
          { t: 0.0, f0: 175, vowel: 'uh', amp: 0.9, breath: 0.26, rasp: 0.28, vibRate: 5.5, vibDepth: 3.5 },
          { t: 0.36, f0: 158, vowel: 'eh', amp: 0.96, breath: 0.3, fricative: 0.22, fricativeHz: 3200, rasp: 0.32, vibRate: 5.5, vibDepth: 3.5 },
          { t: 0.74, f0: 122, vowel: 'ih', amp: 0.55, breath: 0.38, fricative: 0.26, fricativeHz: 3400, rasp: 0.3, vibRate: 4.8, vibDepth: 2.0 },
          { t: 1.0, f0: 104, vowel: 'uh', amp: 0.08, breath: 0.34, fricative: 0.12, fricativeHz: 3000, rasp: 0.24, vibRate: 4.0, vibDepth: 1.5 },
        ],
      }),
    },
    {
      callout: callouts[2], // "HSSSS..."
      samples: synthVocalPhrase({
        duration: 0.42,
        seed: 4303,
        formantScale: 0.94,
        openQuotient: 0.66,
        jitter: 0.018,
        echoTaps: [
          { delayMs: 72, gain: 0.14 },
          { delayMs: 140, gain: 0.07 },
        ],
        keyframes: [
          { t: 0.0, f0: 158, vowel: 'ih', amp: 0.84, breath: 0.44, fricative: 0.28, fricativeHz: 3100, rasp: 0.3, vibRate: 5.0, vibDepth: 2.5 },
          { t: 0.42, f0: 132, vowel: 'eh', amp: 0.82, breath: 0.48, fricative: 0.32, fricativeHz: 2900, rasp: 0.34, vibRate: 4.8, vibDepth: 2.5 },
          { t: 1.0, f0: 102, vowel: 'uh', amp: 0.08, breath: 0.46, fricative: 0.2, fricativeHz: 2600, rasp: 0.26, vibRate: 4.0, vibDepth: 1.5 },
        ],
      }),
    },
  ];
}

function buildPyromancerVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Pyromancer];
  return [
    {
      callout: callouts[0], // "AAAH!"
      samples: synthVocalPhrase({
        duration: 0.40,
        seed: 4401,
        formantScale: 1.12,
        openQuotient: 0.64,
        jitter: 0.013,
        fireDrive: 1.08,
        keyframes: [
          { t: 0.0, f0: 315, vowel: 'ah', amp: 0.94, breath: 0.16, rasp: 0.12, vibRate: 6.2, vibDepth: 4.5 },
          { t: 0.28, f0: 340, vowel: 'ae', amp: 1.04, breath: 0.18, rasp: 0.16, vibRate: 6.5, vibDepth: 5.0 },
          { t: 0.68, f0: 255, vowel: 'ah', amp: 0.64, breath: 0.22, rasp: 0.14, vibRate: 5.8, vibDepth: 3.5 },
          { t: 1.0, f0: 208, vowel: 'oh', amp: 0.08, breath: 0.24, rasp: 0.1, vibRate: 5.0, vibDepth: 2.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "YOWCH!"
      samples: synthVocalPhrase({
        duration: 0.36,
        seed: 4402,
        formantScale: 1.12,
        openQuotient: 0.63,
        jitter: 0.014,
        fireDrive: 1.08,
        keyframes: [
          { t: 0.0, f0: 290, vowel: 'ee', amp: 0.9, breath: 0.16, rasp: 0.1, vibRate: 6.0, vibDepth: 4.0 },
          { t: 0.32, f0: 335, vowel: 'ah', amp: 1.02, breath: 0.18, rasp: 0.14, vibRate: 6.4, vibDepth: 4.5 },
          { t: 0.72, f0: 245, vowel: 'oo', amp: 0.58, breath: 0.22, fricative: 0.18, fricativeHz: 2600, rasp: 0.14, vibRate: 5.5, vibDepth: 3.0 },
          { t: 1.0, f0: 205, vowel: 'uh', amp: 0.08, breath: 0.24, fricative: 0.12, fricativeHz: 2200, rasp: 0.1, vibRate: 5.0, vibDepth: 2.0 },
        ],
      }),
    },
    {
      callout: callouts[2], // "HOT!"
      samples: synthVocalPhrase({
        duration: 0.32,
        seed: 4403,
        formantScale: 1.12,
        openQuotient: 0.64,
        jitter: 0.013,
        fireDrive: 1.08,
        keyframes: [
          { t: 0.0, f0: 325, vowel: 'ah', amp: 0.96, breath: 0.22, rasp: 0.14, vibRate: 6.0, vibDepth: 3.5 },
          { t: 0.42, f0: 295, vowel: 'aw', amp: 0.9, breath: 0.24, rasp: 0.16, vibRate: 5.8, vibDepth: 3.5 },
          { t: 1.0, f0: 210, vowel: 'oh', amp: 0.08, breath: 0.28, rasp: 0.12, vibRate: 5.0, vibDepth: 2.0 },
        ],
      }),
    },
  ];
}

function buildShadowbladeVariants(): ClassDeathVoiceVariant[] {
  const callouts = CLASS_DEATH_VOICE_CALLOUTS[ClassId.Shadowblade];
  return [
    {
      callout: callouts[0], // "KHH...!"
      samples: synthVocalPhrase({
        duration: 0.32,
        seed: 4501,
        formantScale: 0.98,
        openQuotient: 0.72,
        jitter: 0.014,
        echoTaps: [{ delayMs: 52, gain: 0.1 }],
        keyframes: [
          { t: 0.0, f0: 210, vowel: 'uh', amp: 0.92, breath: 0.42, fricative: 0.2, fricativeHz: 2400, rasp: 0.18, vibRate: 5.0, vibDepth: 2.0 },
          { t: 0.45, f0: 162, vowel: 'uh', amp: 0.74, breath: 0.48, fricative: 0.22, fricativeHz: 2100, rasp: 0.2, vibRate: 4.5, vibDepth: 1.5 },
          { t: 1.0, f0: 128, vowel: 'oo', amp: 0.08, breath: 0.44, fricative: 0.1, fricativeHz: 1800, rasp: 0.14, vibRate: 4.0, vibDepth: 1.0 },
        ],
      }),
    },
    {
      callout: callouts[1], // "GAH!"
      samples: synthVocalPhrase({
        duration: 0.34,
        seed: 4502,
        formantScale: 0.98,
        openQuotient: 0.7,
        jitter: 0.014,
        echoTaps: [{ delayMs: 52, gain: 0.1 }],
        keyframes: [
          { t: 0.0, f0: 215, vowel: 'ah', amp: 0.96, breath: 0.28, rasp: 0.2, vibRate: 5.5, vibDepth: 2.5 },
          { t: 0.35, f0: 188, vowel: 'eh', amp: 0.88, breath: 0.32, rasp: 0.22, vibRate: 5.0, vibDepth: 2.0 },
          { t: 1.0, f0: 132, vowel: 'uh', amp: 0.08, breath: 0.38, rasp: 0.16, vibRate: 4.2, vibDepth: 1.5 },
        ],
      }),
    },
    {
      callout: callouts[2], // "TCHK!"
      samples: synthVocalPhrase({
        duration: 0.28,
        seed: 4503,
        formantScale: 0.98,
        openQuotient: 0.68,
        jitter: 0.014,
        echoTaps: [{ delayMs: 52, gain: 0.1 }],
        keyframes: [
          { t: 0.0, f0: 196, vowel: 'ih', amp: 0.9, breath: 0.34, fricative: 0.26, fricativeHz: 2900, rasp: 0.18, vibRate: 5.0, vibDepth: 2.0 },
          { t: 0.48, f0: 156, vowel: 'eh', amp: 0.7, breath: 0.4, fricative: 0.18, fricativeHz: 2400, rasp: 0.2, vibRate: 4.5, vibDepth: 1.5 },
          { t: 1.0, f0: 125, vowel: 'uh', amp: 0.08, breath: 0.42, fricative: 0.08, fricativeHz: 2000, rasp: 0.14, vibRate: 4.0, vibDepth: 1.0 },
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
