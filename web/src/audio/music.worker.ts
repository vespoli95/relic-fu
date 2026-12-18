const SAMPLE_RATE = 44100;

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

// Model each string as a set of decaying partials. The lute's paired strings
// sound a few cents apart, with a short delay as the pick catches the second.
type StringVoice = 'harp' | 'lute';

function pluck(voice: StringVoice, midi: number, rng: () => number): Float32Array {
  const lute = voice === 'lute';
  const freq = midiToFreq(midi);
  const position = (lute ? 0.145 : 0.28) + rng() * 0.025;
  const sample = new Float32Array(SAMPLE_RATE * (lute ? 2 : 4));
  for (let course = 0; course < (lute ? 2 : 1); course++) {
    const start = course * Math.round(SAMPLE_RATE * 0.007);
    for (let h = 1; h <= 18; h++) {
      const hz = freq * h * (1 + 0.000012 * h * h + course * 0.003);
      if (hz > 8500) break;
      const speed = 2 * Math.PI * hz / SAMPLE_RATE;
      const damping = (lute ? 3.9 : 1.65) * (1 + hz / 1600 + (h - 1) * 0.36);
      const decay = Math.exp(-damping / SAMPLE_RATE);
      const strength = Math.sin(Math.PI * h * position) / Math.sin(Math.PI * position);
      const level = strength * (lute ? 0.55 : 1) / h ** 1.48;
      const end = Math.min(sample.length, start + Math.ceil(8 * SAMPLE_RATE / damping));
      // Advance a damped sine by recurrence, avoiding trig per sample.
      const coefficient = 2 * Math.cos(speed) * decay;
      const loss = decay * decay;
      let previous = 0;
      let current = level * Math.sin(speed) * decay;
      for (let i = start + 1; i < end; i++) {
        sample[i] += current;
        const next = coefficient * current - loss * previous;
        previous = current;
        current = next;
      }
    }
  }
  for (let i = 0; i < sample.length; i++) {
    const t = i / SAMPLE_RATE;
    if (t < 0.025) sample[i] += (rng() - 0.5) * (lute ? 0.2 : 0.06) * Math.exp(-230 * t);
    sample[i] *= Math.min(1, t * (lute ? 500 : 200));
  }
  return sample;
}

// Centre and rim strokes excite different drumhead modes and snare buzz.
function tabor(rim: boolean, rng: () => number): Float32Array {
  const sample = new Float32Array(SAMPLE_RATE * 0.6);
  let low = 0;
  let high = 0;
  for (let i = 0; i < sample.length; i++) {
    const t = i / SAMPLE_RATE;
    const phase = 2 * Math.PI * ((rim ? 177 : 116) * t + 0.7 * (1 - Math.exp(-85 * t)));
    low += 0.54 * (rng() * 2 - 1 - low);
    high += 0.14 * (low - high);
    const skin = Math.sin(phase) + 0.52 * Math.sin(phase * 1.59) + 0.24 * Math.sin(phase * 2.14);
    const buzz = (low - high) * ((rim ? 1.3 : 0.63) + 1.2 * Math.exp(-240 * t));
    sample[i] = Math.min(1, t * 1100) *
      (skin * Math.exp(-(rim ? 24 : 15) * t) + buzz * Math.exp(-22 * t));
  }
  return sample;
}

// D Dorian, six eighths per bar. Lowercase notes are an octave higher.
// A dash holds the previous note and a dot leaves a rest.
const pitches: Record<string, number> = {
  C: 60, D: 62, E: 64, F: 65, G: 67, A: 69, B: 71, c: 72, d: 74, e: 76, f: 77, g: 79, a: 81,
};
const tavern = [
  ['D-FA-G', 'F-ED--', 'E-Gc-B', 'A--.GA', 'B-dc-B', 'A-GF--', 'G-EE-F', 'D--.DE'],
  ['F-Ad-c', 'B-GA--', 'c-BG-E', 'A--.GA', 'B-cd-B', 'A-GF-D', 'E-GE--', 'D---..'],
  ['d-ef-e', 'd-cA--', 'B-cd-B', 'A--.GA', 'c-de-c', 'd-AF--', 'G-AB-G', 'A---..'],
  ['d-ef-d', 'c-BA-G', 'B-dc-B', 'A--.GA', 'B-GA-F', 'G-ED-F', 'E-GE--', 'D---..'],
];
const march = [
  ['D-DAFG', 'A-GF-D', 'E-GcGE', 'D--.DE', 'F-Ad-A', 'B-GBAG', 'E-GE-C', 'D--A-G'],
  ['D-DAFG', 'A-cd-A', 'c-BG-E', 'D--DEF', 'G-Bd-B', 'A-FG-A', 'G-EC-E', 'D---.A'],
  ['d-Ad-e', 'f-ed-c', 'B-Gd-B', 'A--.GA', 'c-Gc-d', 'e-cA-G', 'B-GE-G', 'A--ABc'],
  ['d-Ad-e', 'f-ed-A', 'B-dG-B', 'A--.GA', 'B-GA-F', 'G-ED-F', 'E-GC-E', 'D---..'],
];
const roots: Record<string, number> = {
  D: 50, C: 48, G: 43, F: 41, A: 45,
};
const tavernBass = ['DDCAGFCD', 'DGCAGFCD', 'DFGACDGA', 'DCGAGDCD'];
const marchBass = ['DDCDDGCD', 'DDCDGFCD', 'DFGACAGA', 'DDGAGDCD'];

function compose(battle: boolean): Float32Array {
  const score = battle ? march : tavern;
  const step = 60 / (3 * (battle ? 120 : 76));
  const mix = new Float32Array(Math.round(score.length * 8 * 6 * step * SAMPLE_RATE));
  const rng = createRng(battle ? 1909 : 1404);
  const bank = new Map<string, Float32Array>();
  const drum = tabor(false, rng);
  const rim = tabor(true, rng);

  function play(sample: Float32Array, beat: number, gain: number, duration = Infinity): void {
    const offset = beat === 0 ? 0 : (rng() - 0.5) * 0.012;
    const start = Math.round((beat * step + offset) * SAMPLE_RATE);
    const count = Math.min(sample.length, Math.round(duration * step * SAMPLE_RATE));
    const level = gain * (0.92 + rng() * 0.16);
    for (let i = 0; i < count; i++) {
      const release = Math.min(1, (count - i) / (0.045 * SAMPLE_RATE));
      mix[(start + i) % mix.length] += sample[i] * level * release;
    }
  }

  function pick(voice: StringVoice, beat: number, note: number, gain: number, duration?: number): void {
    const key = voice + note;
    if (!bank.has(key)) bank.set(key, pluck(voice, note, rng));
    play(bank.get(key)!, beat, gain, duration);
  }

  score.forEach((phrase, section) => {
    const bass = (battle ? marchBass : tavernBass)[section];
    phrase.forEach((notes, index) => {
      const at = (section * 8 + index) * 6;
      const root = roots[bass[index]];
      const cadence = index === 7;
      const luteLeads = battle ? section !== 2 : section === 1;
      const lead = luteLeads ? 'lute' : 'harp';
      const backing = lead === 'lute' ? 'harp' : 'lute';
      for (let i = 0; i < notes.length; i++) {
        const note = pitches[notes[i]];
        if (!note) continue;
        let length = 1;
        while (notes[i + length] === '-') length++;
        const accent = i % 3 === 0 ? 1 : 0.78;
        pick(lead, at + i, note, accent, length + (lead === 'harp' ? 2 : 0.4));
        // Short pipe answers leave the opening and last cadence to the strings.
        if ((section === 2 || (section === 3 && index < 4)) && index % 2 && !cadence) {
          renderMedievalFlute(mix, at + i, length * 0.86, note, 0.44, step, rng);
        }
      }

      // Broken open fifths, brushed upward on the second pulse.
      pick(backing, at, root, 0.83, 5.9);
      pick(backing, at + 0.12, root + 7, 0.43, 3);
      if (!cadence || section === 0) {
        if (battle || index % 2) pick(backing, at + 2, root + 12, 0.35, 1.4);
        pick(backing, at + 3, root + 7, 0.59, 2.8);
        pick(backing, at + 3.11, root + 12, 0.42, 2.7);
        if (index % 2 === 0) pick(backing, at + 5, root + 7, 0.31, 1.4);
      }
      if (battle) {
        play(drum, at, 1.08);
        if (section !== 2 || index >= 4) {
          play(rim, at + 2, 0.38);
          play(rim, at + 3, 0.79);
          if (index % 2) play(drum, at + 5, 0.57);
          if (index % 4 === 3) {
            play(rim, at + 4.5, 0.36);
            play(rim, at + 5.5, 0.46);
          }
        }
      } else if (section > 0 && !cadence) {
        play(drum, at, 0.44);
        play(rim, at + 3, 0.26);
        if (index % 2) play(rim, at + 5, 0.15);
      }
    });
  });
  applyCathedralReverb(mix, battle ? 0.15 : 0.22);
  normalizeAndSoftLimit(mix, battle ? 1 : 1.08);
  return mix;
}

for (const battle of [false, true]) {
  const samples = compose(battle);
  self.postMessage({ battle, samples }, { transfer: [samples.buffer] });
}
