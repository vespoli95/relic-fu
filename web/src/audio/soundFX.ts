import { clips } from './soundClips';
import { ConfigManager } from '../config/configManager';
import { ClassId } from '../config/types';
import { AudioEngine } from './audioEngine';
import {
  CLASS_DEATH_VOICE_CALLOUTS,
  synthesizeAllClassDeathVoices,
} from './classDeathVoices';

export enum SfxType {
  BowRelease = 'BowRelease',
  FireballCast = 'FireballCast',
  FireballExplode = 'FireballExplode',
  SoulBoltCast = 'SoulBoltCast',
  HeavySlash = 'HeavySlash',
  QuickSlash = 'QuickSlash',
  HitDamage = 'HitDamage',
  Slash = 'Slash',
  Clash = 'Clash',
  Dash = 'Dash',
  Jump = 'Jump',
  Land = 'Land',
  Splash = 'Splash',
  Ability = 'Ability',
  AbilityTemplar = 'AbilityTemplar',
  AbilityRanger = 'AbilityRanger',
  AbilityNecromancer = 'AbilityNecromancer',
  AbilityPyromancer = 'AbilityPyromancer',
  AbilityShadowblade = 'AbilityShadowblade',
  Kill = 'Kill',
  DeathTemplar = 'DeathTemplar',
  DeathRanger = 'DeathRanger',
  DeathNecromancer = 'DeathNecromancer',
  DeathPyromancer = 'DeathPyromancer',
  DeathShadowblade = 'DeathShadowblade',
  Portal = 'Portal',
  CrateBreak = 'CrateBreak',
  ShrinePickup = 'ShrinePickup',
  CountdownTick = 'CountdownTick',
  RoundWin = 'RoundWin',
}

const SAMPLE_RATE = 44100;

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

function clamp01(v: number): number {
  return clamp(v, 0, 1);
}

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function smoothEnvelope(t: number, attackFrac = 0.08, releasePower = 2.0): number {
  const attack = attackFrac > 0.0001 ? clamp01(t / attackFrac) : 1;
  const release = Math.pow(clamp01(1 - t), releasePower);
  const endFade = t > 0.94 ? clamp01((1 - t) / 0.06) : 1;
  return attack * release * endFade;
}

function softLimit(data: Float32Array): Float32Array {
  for (let i = 0; i < data.length; i++) {
    data[i] = Math.tanh(data[i] * 1.15);
  }
  return data;
}

function synthBowRelease(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.28 * (white - lp);

    const strFreq = lerp(290, 175, t);
    phase += (2 * Math.PI * strFreq) / SAMPLE_RATE;
    const twang =
      (Math.sin(phase) * 0.55 + Math.sin(phase * 2.02) * 0.22) * Math.exp(-time * 22);
    const zip = lp * Math.sin(t * Math.PI) * 0.65;

    data[i] = (twang + zip) * smoothEnvelope(t, 0.03, 1.5) * 0.34;
  }
  return softLimit(data);
}

function synthRangerVolley(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.3 * (white - lp);

    let sum = 0;
    for (let k = 0; k < 3; k++) {
      const lt = time - k * 0.045;
      if (lt < 0) continue;
      const f = 260 + k * 55;
      sum += Math.sin(2 * Math.PI * f * lt) * Math.exp(-lt * 24) * 0.45;
    }
    const air = lp * Math.sin(t * Math.PI) * 0.85;
    data[i] = (sum + air) * smoothEnvelope(t, 0.04, 1.4) * 0.34;
  }
  return softLimit(data);
}

function synthHeavyCleave(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    const cut = lerp(1400, 340, t);
    const alpha = clamp(cut / (cut + SAMPLE_RATE / (2 * Math.PI)), 0.02, 0.8);
    lp += alpha * (white - lp);

    const f = lerp(180, 74, t);
    phase += (2 * Math.PI * f) / SAMPLE_RATE;
    const weight = Math.sin(phase) * 0.5;
    const glint = Math.sin(2 * Math.PI * 1180 * time) * Math.exp(-time * 26) * 0.16;

    data[i] = (lp * 1.45 + weight + glint) * smoothEnvelope(t, 0.06, 1.6) * 0.36;
  }
  return softLimit(data);
}

function synthAirWhoosh(
  duration: number,
  noiseStartHz: number,
  noiseEndHz: number,
  toneStartHz: number,
  toneEndHz: number,
  amp: number,
  seed: number
): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let hp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const white = rng() * 2 - 1;

    const cutoff = lerp(noiseStartHz, noiseEndHz, t);
    const alphaLp = clamp(cutoff / (cutoff + SAMPLE_RATE / (2 * Math.PI)), 0.01, 0.85);
    lp += alphaLp * (white - lp);

    const hpCut = cutoff * 0.35;
    const alphaHp = clamp(hpCut / (hpCut + SAMPLE_RATE / (2 * Math.PI)), 0.005, 0.5);
    hp += alphaHp * (lp - hp);
    const bandNoise = lp - hp;

    const toneFreq = lerp(toneStartHz, toneEndHz, t);
    phase += (2 * Math.PI * toneFreq) / SAMPLE_RATE;
    const warmBody = Math.sin(phase) * 0.25;

    const env = Math.sin(Math.pow(t, 0.7) * Math.PI) * smoothEnvelope(t, 0.12, 1.3);
    data[i] = (bandNoise * 1.6 + warmBody) * env * amp;
  }
  return softLimit(data);
}

function synthSoftCatch(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const freq = lerp(210, 105, t);
    phase += (2 * Math.PI * freq) / SAMPLE_RATE;
    const thump = Math.sin(phase) * 0.75;

    const white = rng() * 2 - 1;
    lp += 0.12 * (white - lp);
    const tap = lp * Math.pow(1 - t, 5) * 0.5;

    data[i] = (thump + tap) * smoothEnvelope(t, 0.06, 2.2) * 0.3;
  }
  return softLimit(data);
}

function synthSteelSlash(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let hp = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;

    const cutoff = lerp(2400, 620, t);
    const aLp = clamp(cutoff / (cutoff + SAMPLE_RATE / (2 * Math.PI)), 0.02, 0.9);
    lp += aLp * (white - lp);
    hp += aLp * 0.4 * (lp - hp);
    const sliceAir = (lp - hp) * 1.45;

    const sheen =
      (Math.sin(2 * Math.PI * 1680 * time) * 0.14 +
        Math.sin(2 * Math.PI * 2510 * time) * 0.08) *
      Math.pow(1 - t, 3.2);

    data[i] = (sliceAir + sheen) * smoothEnvelope(t, 0.08, 1.8) * 0.32;
  }
  return softLimit(data);
}

function synthSteelClash(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.32 * (white - lp);
    const strikeClick = lp * Math.exp(-time * 85) * 0.85;

    const p1 = Math.sin(2 * Math.PI * 660 * time) * Math.exp(-time * 13) * 0.42;
    const p2 = Math.sin(2 * Math.PI * 1045 * time) * Math.exp(-time * 18) * 0.28;
    const p3 = Math.sin(2 * Math.PI * 1580 * time) * Math.exp(-time * 26) * 0.16;

    const env = smoothEnvelope(t, 0.015, 1.0);
    data[i] = (strikeClick + p1 + p2 + p3) * env * 0.36;
  }
  return softLimit(data);
}

function synthTemplarWard(duration: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const freqs = [329.63, 493.88, 659.25, 987.77];

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    let sum = 0;
    for (let k = 0; k < freqs.length; k++) {
      const decay = Math.exp(-time * (4.5 + k * 2.2));
      sum += Math.sin(2 * Math.PI * freqs[k] * time) * decay * (0.45 / (k + 1));
    }
    data[i] = sum * smoothEnvelope(t, 0.04, 1.1) * 0.42;
  }
  return softLimit(data);
}

function synthNecroBlink(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phaseA = 0;
  let phaseB = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const white = rng() * 2 - 1;
    lp += 0.1 * (white - lp);

    const fA = lerp(260, 520, t * t);
    const fB = lerp(311.13, 622.25, t * t);
    phaseA += (2 * Math.PI * fA) / SAMPLE_RATE;
    phaseB += (2 * Math.PI * fB) / SAMPLE_RATE;

    const wraith =
      (Math.sin(phaseA) * 0.45 + Math.sin(phaseB) * 0.35) * Math.sin(t * Math.PI);
    const breath = lp * 0.9 * Math.sin(t * Math.PI);
    data[i] = (wraith + breath) * smoothEnvelope(t, 0.1, 1.3) * 0.3;
  }
  return softLimit(data);
}

function synthPyroNova(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let subPhase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;

    const cut = lerp(1100, 240, t);
    const alpha = clamp(cut / (cut + SAMPLE_RATE / (2 * Math.PI)), 0.01, 0.7);
    lp += alpha * (white - lp);

    const subFreq = lerp(135, 48, Math.sqrt(t));
    subPhase += (2 * Math.PI * subFreq) / SAMPLE_RATE;
    const boom = Math.sin(subPhase) * Math.exp(-time * 9) * 0.65;
    const crackle = rng() > 0.992 ? rng() * 0.7 : 0;

    data[i] = (lp * 1.4 + boom + crackle) * smoothEnvelope(t, 0.05, 1.6) * 0.36;
  }
  return softLimit(data);
}

function synthShadowMist(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let hp = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;

    const cut = lerp(1500, 520, t);
    const aLp = clamp(cut / (cut + SAMPLE_RATE / (2 * Math.PI)), 0.01, 0.75);
    lp += aLp * (white - lp);
    hp += aLp * 0.45 * (lp - hp);
    const mist = (lp - hp) * 1.5;

    const shimmer = Math.sin(2 * Math.PI * 880 * time) * Math.exp(-time * 10) * 0.12;
    data[i] = (mist + shimmer) * smoothEnvelope(t, 0.14, 1.5) * 0.28;
  }
  return softLimit(data);
}

function synthKillImpact(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const freq = lerp(150, 44, Math.pow(t, 0.65));
    phase += (2 * Math.PI * freq) / SAMPLE_RATE;
    const punch = Math.sin(phase) * Math.exp(-time * 8) * 0.75;

    const white = rng() * 2 - 1;
    lp += 0.18 * (white - lp);
    const burst = lp * Math.exp(-time * 20) * 0.5;

    const chime = Math.sin(2 * Math.PI * 587.33 * time) * Math.exp(-time * 12) * 0.16;
    data[i] = (punch + burst + chime) * smoothEnvelope(t, 0.02, 1.3) * 0.44;
  }
  return softLimit(data);
}

function synthPortalWarp(duration: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  let p1 = 0;
  let p2 = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const f1 = lerp(320, 640, t);
    const f2 = lerp(480, 960, t);
    p1 += (2 * Math.PI * f1) / SAMPLE_RATE;
    p2 += (2 * Math.PI * f2) / SAMPLE_RATE;
    const s = Math.sin(p1) * 0.55 + Math.sin(p2) * 0.35;
    data[i] = s * Math.sin(t * Math.PI) * smoothEnvelope(t, 0.12, 1.2) * 0.24;
  }
  return softLimit(data);
}

function synthWoodShatter(duration: number, seed: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let phase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.22 * (white - lp);

    const f = lerp(175, 82, t);
    phase += (2 * Math.PI * f) / SAMPLE_RATE;
    const thud = Math.sin(phase) * Math.exp(-time * 18) * 0.55;

    const snap1 = Math.exp(-Math.abs(time - 0.01) * 140);
    const snap2 = Math.exp(-Math.abs(time - 0.045) * 120) * 0.7;
    const snap3 = Math.exp(-Math.abs(time - 0.085) * 110) * 0.45;
    const cracks = lp * (snap1 + snap2 + snap3) * 1.15;

    data[i] = (thud + cracks) * smoothEnvelope(t, 0.02, 1.5) * 0.36;
  }
  return softLimit(data);
}

function synthWoodTick(duration: number, freq: number): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const s =
      Math.sin(2 * Math.PI * freq * time) * 0.7 +
      Math.sin(2 * Math.PI * (freq * 2) * time) * 0.22 * Math.exp(-time * 28);
    data[i] = s * smoothEnvelope(t, 0.04, 2.6) * 0.22;
  }
  return softLimit(data);
}

function synthHarpArpeggio(
  duration: number,
  freqs: number[],
  staggerSeconds: number,
  amp: number
): Float32Array {
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    let sum = 0;

    for (let k = 0; k < freqs.length; k++) {
      const localT = time - k * staggerSeconds;
      if (localT < 0) continue;

      const noteAttack = clamp01(localT / 0.008);
      const noteDecay = Math.exp(-localT * 6.5);
      const fund = Math.sin(2 * Math.PI * freqs[k] * localT);
      const harmonic =
        Math.sin(2 * Math.PI * freqs[k] * 2 * localT) * 0.25 * Math.exp(-localT * 12);
      sum += (fund + harmonic) * noteAttack * noteDecay;
    }

    const endFade = t > 0.9 ? clamp01((1 - t) / 0.1) : 1;
    data[i] = (sum / Math.sqrt(freqs.length)) * endFade * amp;
  }
  return softLimit(data);
}

function synthDeathTemplar(duration: number, seed: number): Float32Array {
  // Heavy plate armor crash + clattering shield/helm bounces + solemn cathedral bell toll
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let subPhase = 0;
  const bellFreqs = [164.81, 246.94, 329.63, 493.88, 659.25];
  const clankTimes = [0.02, 0.21, 0.37, 0.53];
  const clankFreqs = [880, 1240, 1020, 1480];

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.28 * (white - lp);

    const subF = lerp(130, 44, Math.pow(t, 0.5));
    subPhase += (2 * Math.PI * subF) / SAMPLE_RATE;
    const impact = Math.sin(subPhase) * Math.exp(-time * 7.5) * 0.65;
    const crash = lp * Math.exp(-time * 16) * 0.55;

    let clanks = 0;
    for (let k = 0; k < clankTimes.length; k++) {
      const lt = time - clankTimes[k];
      if (lt < 0) continue;
      const amp = 0.26 / (1 + k * 0.45);
      clanks +=
        (Math.sin(2 * Math.PI * clankFreqs[k] * lt) * 0.65 +
          Math.sin(2 * Math.PI * (clankFreqs[k] * 1.49) * lt) * 0.35) *
        Math.exp(-lt * 26) *
        amp;
    }

    let bell = 0;
    for (let k = 0; k < bellFreqs.length; k++) {
      const decay = Math.exp(-time * (2.6 + k * 1.1));
      bell += Math.sin(2 * Math.PI * bellFreqs[k] * time) * decay * (0.36 / (k + 1));
    }

    data[i] = (impact + crash + clanks + bell * clamp01(time / 0.03)) * smoothEnvelope(t, 0.015, 1.0) * 0.52;
  }
  return softLimit(data);
}

function synthDeathRanger(duration: number, seed: number): Float32Array {
  // Snapping taut bowstring + clattering quiver arrows + mournful woodland flute sigh
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let hp = 0;
  let snapPhase = 0;
  let flutePhase = 0;
  const rattleTimes = [0.13, 0.22, 0.31, 0.42];

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.22 * (white - lp);
    hp += 0.08 * (lp - hp);
    const breathNoise = lp - hp;

    // Bowstring snap dropping rapidly
    const snapFreq = lerp(520, 115, clamp01(time / 0.16));
    snapPhase += (2 * Math.PI * snapFreq) / SAMPLE_RATE;
    const twang =
      (Math.sin(snapPhase) * 0.6 + Math.sin(snapPhase * 2.04) * 0.25) * Math.exp(-time * 18);

    // Arrow/bow wooden rattles
    let rattles = 0;
    for (let k = 0; k < rattleTimes.length; k++) {
      const lt = time - rattleTimes[k];
      if (lt < 0) continue;
      const rf = 680 + k * 115;
      rattles += Math.sin(2 * Math.PI * rf * lt) * Math.exp(-lt * 55) * 0.24;
    }

    // Descending breathy woodland flute sigh (A4 -> D4)
    const vibrato = Math.sin(2 * Math.PI * 5.8 * time) * 6;
    const fluteF = lerp(440, 277.18, Math.pow(t, 0.85)) + vibrato;
    flutePhase += (2 * Math.PI * fluteF) / SAMPLE_RATE;
    const fluteEnv = clamp01((time - 0.04) / 0.08) * Math.exp(-time * 3.0);
    const flute = (Math.sin(flutePhase) * 0.46 + Math.sin(flutePhase * 2) * 0.12 + breathNoise * 0.55) * fluteEnv;

    data[i] = (twang + rattles + flute) * smoothEnvelope(t, 0.015, 1.15) * 0.5;
  }
  return softLimit(data);
}

function synthDeathNecromancer(duration: number, seed: number): Float32Array {
  // Eerie descending banshee wraith wail + dry xylophone-like rattling skull & rib bones
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let wailA = 0;
  let wailB = 0;
  const boneTimes = [0.06, 0.15, 0.25, 0.36, 0.48, 0.61];
  const boneFreqs = [1320, 980, 1540, 1120, 1680, 1210];

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;
    lp += 0.14 * (white - lp);

    const vib = Math.sin(2 * Math.PI * 9.5 * time) * (14 + 10 * t);
    const fA = lerp(620, 185, Math.pow(t, 0.72)) + vib;
    const fB = lerp(659, 198, Math.pow(t, 0.72)) - vib * 0.7; // Eerie dissonant beating
    wailA += (2 * Math.PI * fA) / SAMPLE_RATE;
    wailB += (2 * Math.PI * fB) / SAMPLE_RATE;
    const wailEnv = Math.sin(Math.pow(t, 0.55) * Math.PI) * Math.exp(-time * 1.8);
    const wail = (Math.sin(wailA) * 0.42 + Math.sin(wailB) * 0.34 + lp * 0.75) * wailEnv;

    let bones = 0;
    for (let k = 0; k < boneTimes.length; k++) {
      const lt = time - boneTimes[k];
      if (lt < 0) continue;
      bones +=
        (Math.sin(2 * Math.PI * boneFreqs[k] * lt) * 0.7 +
          Math.sin(2 * Math.PI * (boneFreqs[k] * 1.72) * lt) * 0.3) *
        Math.exp(-lt * 65) *
        (0.32 / (1 + k * 0.2));
    }

    data[i] = (wail + bones) * smoothEnvelope(t, 0.02, 1.05) * 0.52;
  }
  return softLimit(data);
}

function synthDeathPyromancer(duration: number, seed: number): Float32Array {
  // Brief breathy intake -> booming Phoenix supernova blast + crackling embers & whimsical descending shimmer
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let subPhase = 0;
  let hatPhase = 0;

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;

    const blastT = Math.max(0, time - 0.05);
    const cut = time < 0.05 ? lerp(400, 1800, time / 0.05) : lerp(1900, 190, clamp01(blastT / (duration - 0.05)));
    const alpha = clamp(cut / (cut + SAMPLE_RATE / (2 * Math.PI)), 0.01, 0.75);
    lp += alpha * (white - lp);

    let boom = 0;
    let roar = 0;
    let crackle = 0;
    if (time < 0.05) {
      roar = lp * (time / 0.05) * 0.55;
    } else {
      const btNorm = clamp01(blastT / (duration - 0.05));
      const subF = lerp(165, 36, Math.pow(btNorm, 0.5));
      subPhase += (2 * Math.PI * subF) / SAMPLE_RATE;
      boom = Math.sin(subPhase) * Math.exp(-blastT * 6.2) * 0.85;
      roar = lp * Math.exp(-blastT * 3.8) * 1.25;
      crackle = rng() > 0.986 ? (rng() * 2 - 1) * 0.65 * Math.exp(-blastT * 2.5) : 0;
    }

    // Subtle magical descending ember whistle for the floating witch hat
    const hatF = lerp(740, 420, t) + Math.sin(2 * Math.PI * 6 * time) * 12;
    hatPhase += (2 * Math.PI * hatF) / SAMPLE_RATE;
    const hatShimmer = Math.sin(hatPhase) * clamp01((time - 0.14) / 0.12) * Math.exp(-time * 3.4) * 0.14;

    data[i] = (boom + roar + crackle + hatShimmer) * smoothEnvelope(t, 0.02, 1.1) * 0.5;
  }
  return softLimit(data);
}

function synthDeathShadowblade(duration: number, seed: number): Float32Array {
  // Crystalline shadow-decoy shatter + twin dagger blade-stab rings + fading mist hiss
  const len = Math.max(128, Math.round(SAMPLE_RATE * duration));
  const data = new Float32Array(len);
  const rng = createSeededRng(seed);
  let lp = 0;
  let hp = 0;
  const glassFreqs = [2280, 3190, 4120, 5240];

  for (let i = 0; i < len; i++) {
    const t = i / len;
    const time = i / SAMPLE_RATE;
    const white = rng() * 2 - 1;

    const cut = lerp(3400, 480, t);
    const aLp = clamp(cut / (cut + SAMPLE_RATE / (2 * Math.PI)), 0.02, 0.9);
    lp += aLp * (white - lp);
    hp += aLp * 0.42 * (lp - hp);
    const mist = (lp - hp) * (0.95 * Math.exp(-time * 3.2) + 0.55 * Math.exp(-time * 24));

    let shatter = 0;
    for (let k = 0; k < glassFreqs.length; k++) {
      shatter +=
        Math.sin(2 * Math.PI * glassFreqs[k] * time) *
        Math.exp(-time * (18 + k * 5)) *
        (0.24 / (1 + k * 0.35));
    }

    // Twin Moonsteel Dagger stab rings at 0.22s and 0.31s
    let daggers = 0;
    const stab1 = time - 0.22;
    if (stab1 >= 0) {
      daggers +=
        (Math.sin(2 * Math.PI * 1480 * stab1) * 0.55 + Math.sin(2 * Math.PI * 2220 * stab1) * 0.25) *
        Math.exp(-stab1 * 14) *
        0.34;
    }
    const stab2 = time - 0.31;
    if (stab2 >= 0) {
      daggers +=
        (Math.sin(2 * Math.PI * 1760 * stab2) * 0.55 + Math.sin(2 * Math.PI * 2640 * stab2) * 0.25) *
        Math.exp(-stab2 * 14) *
        0.34;
    }

    data[i] = (mist + shatter + daggers) * smoothEnvelope(t, 0.012, 1.1) * 0.48;
  }
  return softLimit(data);
}

type VoiceAction = 'Attack' | 'Ability' | 'Hurt' | 'Death' | 'Victory';
const voiceNames = {
  [ClassId.Templar]: 'templar',
  [ClassId.Ranger]: 'ranger',
  [ClassId.Necromancer]: 'necro',
  [ClassId.Pyromancer]: 'pyro',
  [ClassId.Shadowblade]: 'shadow',
  [ClassId.Warlord]: 'templar',
  [ClassId.Oracle]: 'pyro',
  [ClassId.Kitsune]: 'ranger',
} as const;

type Layer = [keyof typeof clips, number, number];
const layers: Partial<Record<SfxType, Layer[]>> = {
  HeavySlash: [['blade', 0.66, 0.84]],
  QuickSlash: [['blade', 0.54, 1.32]],
  Slash: [['blade', 0.5, 1]],
  Clash: [['steel', 0.72, 1]],
  HitDamage: [['hit', 0.85, 0.85]],
  Kill: [['hit', 0.8, 0.7]],
  Dash: [['cloth', 0.54, 1.35]],
  Jump: [['step', 0.47, 1.2]],
  Land: [['step', 0.85, 0.82]],
  Splash: [['splash', 0.8, 1.16]],
  CrateBreak: [['wood', 0.78, 1]],
  BowRelease: [['bow', 0.54, 1.3]],
  FireballCast: [['fire', 0.57, 1.4]],
  FireballExplode: [['blast', 0.72, 1], ['fire', 0.46, 0.72]],
  SoulBoltCast: [['warp', 0.32, 1.6]],
  Portal: [['warp', 0.55, 0.88]],
  AbilityTemplar: [['ward', 0.44, 1.1], ['hit', 0.6, 0.7]],
  AbilityPyromancer: [['blast', 0.64, 0.8], ['fire', 0.57, 0.68]],
  AbilityRanger: [['bow', 0.52, 0.92]],
  AbilityNecromancer: [['warp', 0.48, 0.75]],
  AbilityShadowblade: [['cloth', 0.48, 0.76]],
};

class SoundFXImpl {
  private sprite?: AudioBuffer;
  private output?: DynamicsCompressorNode;
  private lastClip = new Map<keyof typeof clips, number>();
  private nextVoice = 0;
  private nextAttack = new Map<ClassId, number>();
  private buffers = new Map<SfxType, AudioBuffer>();
  private deathVoiceBanks = new Map<ClassId, Array<{ callout: string; buffer: AudioBuffer }>>();
  private lastVoiceVariant = new Map<ClassId, number>();
  private lastDeathYellScheduledSec = 0;
  private lastPlayedMs = new Map<SfxType, number>();
  private initialized = false;

  init(): void {
    if (this.initialized) return;
    const ctx = AudioEngine.ensureContext();
    if (!ctx) return;
    this.initialized = true;
    const output = ctx.createDynamicsCompressor();
    output.threshold.value = -12;
    output.ratio.value = 4;
    output.knee.value = 10;
    output.release.value = 0.16;
    output.connect(AudioEngine.effectsOutput(ctx));
    this.output = output;
    void fetch(new URL('./combat.mp3', import.meta.url))
      .then(response => {
        if (!response.ok) throw new Error(response.statusText);
        return response.arrayBuffer();
      })
      .then(data => ctx.decodeAudioData(data))
      .then(buffer => { this.sprite = buffer; })
      .catch(error => console.warn('Using synthesized effects only', error));

    const rawMap: Array<[SfxType, Float32Array]> = [
      [SfxType.BowRelease, synthBowRelease(0.16, 101)],
      [SfxType.FireballCast, synthAirWhoosh(0.18, 520, 240, 140, 88, 0.32, 102)],
      [SfxType.FireballExplode, synthPyroNova(0.28, 108)],
      [SfxType.SoulBoltCast, synthNecroBlink(0.2, 109)],
      [SfxType.HeavySlash, synthHeavyCleave(0.2, 110)],
      [SfxType.QuickSlash, synthSteelSlash(0.12, 111)],
      [SfxType.HitDamage, synthSoftCatch(0.13, 112)],
      [SfxType.Slash, synthSteelSlash(0.14, 103)],
      [SfxType.Clash, synthSteelClash(0.24, 104)],
      [SfxType.Dash, synthAirWhoosh(0.14, 340, 880, 120, 75, 0.26, 105)],
      [SfxType.Jump, synthAirWhoosh(0.12, 260, 720, 190, 430, 0.25, 113)],
      [SfxType.Ability, synthHarpArpeggio(0.3, [392, 493.88, 587.33], 0.045, 0.24)],
      [SfxType.AbilityTemplar, synthTemplarWard(0.42)],
      [SfxType.AbilityRanger, synthRangerVolley(0.32, 202)],
      [SfxType.AbilityNecromancer, synthNecroBlink(0.34, 203)],
      [SfxType.AbilityPyromancer, synthPyroNova(0.44, 204)],
      [SfxType.AbilityShadowblade, synthShadowMist(0.32, 205)],
      [SfxType.Kill, synthKillImpact(0.36, 106)],
      [SfxType.DeathTemplar, synthDeathTemplar(0.95, 301)],
      [SfxType.DeathRanger, synthDeathRanger(0.78, 302)],
      [SfxType.DeathNecromancer, synthDeathNecromancer(0.92, 303)],
      [SfxType.DeathPyromancer, synthDeathPyromancer(0.9, 304)],
      [SfxType.DeathShadowblade, synthDeathShadowblade(0.82, 305)],
      [SfxType.Portal, synthPortalWarp(0.28)],
      [SfxType.CrateBreak, synthWoodShatter(0.22, 107)],
      [SfxType.ShrinePickup, synthHarpArpeggio(0.48, [523.25, 659.25, 783.99, 1046.5], 0.055, 0.26)],
      [SfxType.CountdownTick, synthWoodTick(0.11, 440)],
      [SfxType.RoundWin, synthHarpArpeggio(0.65, [392, 493.88, 587.33, 783.99], 0.075, 0.28)],
    ];

    for (const [type, samples] of rawMap) {
      const buf = ctx.createBuffer(1, samples.length, SAMPLE_RATE);
      buf.getChannelData(0).set(samples);
      this.buffers.set(type, buf);
    }

    const voiceMap = synthesizeAllClassDeathVoices();
    for (const [classId, variants] of voiceMap) {
      const bank: Array<{ callout: string; buffer: AudioBuffer }> = [];
      for (const variant of variants) {
        const buf = ctx.createBuffer(1, variant.samples.length, SAMPLE_RATE);
        buf.getChannelData(0).set(variant.samples);
        bank.push({ callout: variant.callout, buffer: buf });
      }
      this.deathVoiceBanks.set(classId, bank);
    }
  }

  private start(ctx: AudioContext, buffer: AudioBuffer, volume: number, rate: number,
    x: number, when: number, region?: readonly [number, number]): void {
    const src = ctx.createBufferSource();
    src.buffer = buffer;
    src.playbackRate.value = rate;
    const gain = ctx.createGain();
    gain.gain.value = clamp01(volume);
    const pan = ctx.createStereoPanner();
    pan.pan.value = clamp(1.5 * x / ConfigManager.current.arena.arenaWidth, -0.8, 0.8);
    src.connect(gain).connect(pan).connect(this.output!);
    if (region) src.start(when, region[0] / 1000, region[1] / 1000);
    else src.start(when);
  }

  private pick(name: keyof typeof clips): readonly [number, number] {
    const bank = clips[name];
    const prev = this.lastClip.get(name);
    const index = prev === undefined ? Math.floor(Math.random() * bank.length)
      : (prev + 1 + Math.floor(Math.random() * (bank.length - 1))) % bank.length;
    this.lastClip.set(name, index);
    return bank[index];
  }

  voice(id: ClassId, action: VoiceAction, x: number): boolean {
    const ctx = AudioEngine.context;
    const master = ConfigManager.current.audio?.masterVolume ?? 0.65;
    if (!ctx || ctx.state !== 'running' || !this.sprite || AudioEngine.isMuted ||
        !AudioEngine.isUnlocked || master <= 0.001) return false;
    const now = ctx.currentTime;
    if (action !== 'Death' && action !== 'Victory') {
      if (now < this.nextVoice) return false;
      if (action === 'Attack') {
        if (now < (this.nextAttack.get(id) ?? 0) || Math.random() > 0.38) return false;
        this.nextAttack.set(id, now + 2.2);
      }
    }
    const when = action === 'Victory' ? Math.max(now, this.lastDeathYellScheduledSec + 1.15)
      : action === 'Death' ? this.scheduleDeath(now) : now;
    const level = { Attack: 0.42, Ability: 0.63, Hurt: 0.48, Death: 0.84, Victory: 0.7 }[action];
    const region = this.pick(`${voiceNames[id]}${action}`);
    this.nextVoice = when + Math.min(0.95, region[1] / 1000 + 0.1);
    this.start(ctx, this.sprite, master * level, 0.96 + Math.random() * 0.08, x, when, region);
    return true;
  }

  play(type: SfxType, volumeScale = 1, pitchJitter = 0.05, x = 0): void {
    if (AudioEngine.isMuted || !AudioEngine.isUnlocked) return;
    const ctx = AudioEngine.context;
    if (!ctx || ctx.state !== 'running') return;

    if (!this.initialized) this.init();

    const master = ConfigManager.current.audio?.masterVolume ?? 0.65;
    if (master <= 0.001) return;

    const nowMs = performance.now();
    const prev = this.lastPlayedMs.get(type);
    if (prev !== undefined && nowMs - prev < 35) return;
    this.lastPlayedMs.set(type, nowMs);

    const rate = 1 + (Math.random() * 2 - 1) * pitchJitter;
    const volume = master * volumeScale;
    const extras = this.sprite && layers[type];
    const buffer = this.buffers.get(type);
    if (buffer) this.start(ctx, buffer, volume * (extras ? 0.68 : 1), rate, x, ctx.currentTime);
    if (extras && this.sprite) {
      for (const [name, level, pitch] of extras) {
        this.start(ctx, this.sprite, volume * level, rate * pitch, x, ctx.currentTime, this.pick(name));
      }
    }
  }

  private scheduleDeath(now: number): number {
    this.lastDeathYellScheduledSec = Math.min(now + 0.35, Math.max(now, this.lastDeathYellScheduledSec + 0.085));
    return this.lastDeathYellScheduledSec;
  }

  // The comic caption also appears when audio is disabled.
  playClassDeathYell(classId: ClassId, volumeScale = 1.25, pitchJitter = 0.055, x = 0): string {
    const callouts = CLASS_DEATH_VOICE_CALLOUTS[classId] ?? CLASS_DEATH_VOICE_CALLOUTS[ClassId.Templar];
    const count = callouts.length;
    const prevIdx = this.lastVoiceVariant.get(classId);

    let idx = 0;
    if (count > 1) {
      if (prevIdx !== undefined && prevIdx >= 0 && prevIdx < count) {
        const offset = 1 + Math.floor(Math.random() * (count - 1));
        idx = (prevIdx + offset) % count;
      } else {
        idx = Math.floor(Math.random() * count);
      }
    }
    this.lastVoiceVariant.set(classId, idx);
    const callout = callouts[idx];

    if (AudioEngine.isMuted || !AudioEngine.isUnlocked) return callout;
    const ctx = AudioEngine.context;
    if (!ctx || ctx.state !== 'running') return callout;

    if (!this.initialized) this.init();

    const master = ConfigManager.current.audio?.masterVolume ?? 0.65;
    if (master <= 0.001) return callout;

    if (this.voice(classId, 'Death', x)) return callout;
    const bank = this.deathVoiceBanks.get(classId);
    const entry = bank?.[idx];
    if (!entry) return callout;

    const startSec = this.scheduleDeath(ctx.currentTime);
    const rate = 1 + (Math.random() * 2 - 1) * pitchJitter;
    this.start(ctx, entry.buffer, master * volumeScale, rate, x, startSec);
    return callout;
  }
}

export const SoundFX = new SoundFXImpl();
