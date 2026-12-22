// Shared jsdom stubs for browser APIs used at import time or during unit tests.
const createGradientStub = () => ({
  addColorStop() {},
});

function createContext2DStub(canvas: HTMLCanvasElement): Record<string, unknown> {
  return {
    canvas,
    fillStyle: '#000000',
    strokeStyle: '#000000',
    lineWidth: 1,
    lineCap: 'butt',
    lineJoin: 'miter',
    miterLimit: 10,
    globalAlpha: 1,
    globalCompositeOperation: 'source-over',
    font: '10px sans-serif',
    textAlign: 'start',
    textBaseline: 'alphabetic',
    shadowColor: 'rgba(0,0,0,0)',
    shadowBlur: 0,
    shadowOffsetX: 0,
    shadowOffsetY: 0,
    filter: 'none',
    imageSmoothingEnabled: true,
    save() {},
    restore() {},
    resetTransform() {},
    setTransform() {},
    transform() {},
    getTransform() {
      return { a: 1, b: 0, c: 0, d: 1, e: 0, f: 0 };
    },
    translate() {},
    scale() {},
    rotate() {},
    beginPath() {},
    closePath() {},
    moveTo() {},
    lineTo() {},
    arc() {},
    arcTo() {},
    ellipse() {},
    rect() {},
    roundRect() {},
    quadraticCurveTo() {},
    bezierCurveTo() {},
    fill() {},
    stroke() {},
    clip() {},
    fillRect() {},
    strokeRect() {},
    clearRect() {},
    drawImage() {},
    fillText() {},
    strokeText() {},
    measureText(text: string) {
      return { width: text.length * 6 };
    },
    createLinearGradient: createGradientStub,
    createRadialGradient: createGradientStub,
    createConicGradient: createGradientStub,
    createPattern() {
      return null;
    },
    setLineDash() {},
    getLineDash() {
      return [];
    },
    getImageData(_sx: number, _sy: number, sw: number, sh: number) {
      return { data: new Uint8ClampedArray(Math.max(1, sw * sh * 4)), width: sw, height: sh };
    },
    putImageData() {},
    createImageData(sw: number, sh: number) {
      return { data: new Uint8ClampedArray(Math.max(1, sw * sh * 4)), width: sw, height: sh };
    },
  };
}

if (typeof HTMLCanvasElement !== 'undefined') {
  HTMLCanvasElement.prototype.getContext = function getContext(contextId: string) {
    if (contextId === '2d') {
      return createContext2DStub(this) as unknown as CanvasRenderingContext2D;
    }
    return null;
  } as HTMLCanvasElement['getContext'];

  HTMLCanvasElement.prototype.toDataURL = function toDataURL() {
    return 'data:image/png;base64,';
  };
}

if (typeof HTMLImageElement !== 'undefined') {
  Object.defineProperty(HTMLImageElement.prototype, 'decode', {
    configurable: true,
    value: () => Promise.resolve(),
  });
}

if (typeof HTMLDialogElement !== 'undefined') {
  if (!HTMLDialogElement.prototype.showModal) {
    HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
      this.open = true;
    };
  }
  if (!HTMLDialogElement.prototype.close) {
    HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
      this.open = false;
      this.dispatchEvent(new Event('close'));
    };
  }
}

function createAudioParam(initial = 0) {
  return {
    value: initial,
    defaultValue: initial,
    setValueAtTime(v: number) {
      this.value = v;
      return this;
    },
    linearRampToValueAtTime(v: number) {
      this.value = v;
      return this;
    },
    exponentialRampToValueAtTime(v: number) {
      this.value = v;
      return this;
    },
    setTargetAtTime(v: number) {
      this.value = v;
      return this;
    },
    setValueCurveAtTime() {
      return this;
    },
    cancelScheduledValues() {
      return this;
    },
    cancelAndHoldAtTime() {
      return this;
    },
  };
}

function createAudioNodeStub(extra: Record<string, unknown> = {}) {
  return {
    connect(target: unknown) {
      return target;
    },
    disconnect() {},
    start() {},
    stop() {},
    addEventListener() {},
    removeEventListener() {},
    ...extra,
  };
}

class MockAudioContext {
  sampleRate = 44100;
  currentTime = 0;
  state: AudioContextState = 'running';
  destination = createAudioNodeStub();

  resume() {
    this.state = 'running';
    return Promise.resolve();
  }
  suspend() {
    this.state = 'suspended';
    return Promise.resolve();
  }
  close() {
    this.state = 'closed';
    return Promise.resolve();
  }
  createGain() {
    return createAudioNodeStub({ gain: createAudioParam(1) });
  }
  createOscillator() {
    return createAudioNodeStub({
      type: 'sine',
      frequency: createAudioParam(440),
      detune: createAudioParam(0),
      setPeriodicWave() {},
    });
  }
  createBiquadFilter() {
    return createAudioNodeStub({
      type: 'lowpass',
      frequency: createAudioParam(350),
      Q: createAudioParam(1),
      gain: createAudioParam(0),
    });
  }
  createBufferSource() {
    return createAudioNodeStub({
      buffer: null,
      loop: false,
      loopStart: 0,
      loopEnd: 0,
      playbackRate: createAudioParam(1),
      detune: createAudioParam(0),
    });
  }
  createBuffer(channels: number, length: number, sampleRate: number) {
    const channelData = Array.from({ length: Math.max(1, channels) }, () => new Float32Array(Math.max(1, length)));
    return {
      numberOfChannels: channels,
      length,
      sampleRate,
      duration: length / sampleRate,
      getChannelData: (ch: number) => channelData[ch] ?? channelData[0],
      copyToChannel() {},
      copyFromChannel() {},
    };
  }
  createDynamicsCompressor() {
    return createAudioNodeStub({
      threshold: createAudioParam(-24),
      knee: createAudioParam(30),
      ratio: createAudioParam(12),
      attack: createAudioParam(0.003),
      release: createAudioParam(0.25),
    });
  }
  createWaveShaper() {
    return createAudioNodeStub({ curve: null, oversample: 'none' });
  }
  createStereoPanner() {
    return createAudioNodeStub({ pan: createAudioParam(0) });
  }
  createDelay() {
    return createAudioNodeStub({ delayTime: createAudioParam(0) });
  }
  createConvolver() {
    return createAudioNodeStub({ buffer: null, normalize: true });
  }
  createPeriodicWave() {
    return {};
  }
}

if (typeof window !== 'undefined') {
  Object.defineProperty(window, 'AudioContext', {
    configurable: true,
    writable: true,
    value: MockAudioContext,
  });

  if (!window.matchMedia) {
    Object.defineProperty(window, 'matchMedia', {
      configurable: true,
      value: (query: string) => ({
        matches: false,
        media: query,
        onchange: null,
        addListener() {},
        removeListener() {},
        addEventListener() {},
        removeEventListener() {},
        dispatchEvent: () => false,
      }),
    });
  }
}

if (typeof navigator !== 'undefined') {
  if (!navigator.getGamepads) {
    Object.defineProperty(navigator, 'getGamepads', {
      configurable: true,
      value: () => [],
    });
  }
  if (!navigator.vibrate) {
    Object.defineProperty(navigator, 'vibrate', {
      configurable: true,
      value: () => true,
    });
  }
}

if (typeof globalThis.ResizeObserver === 'undefined') {
  globalThis.ResizeObserver = class {
    observe() {}
    unobserve() {}
    disconnect() {}
  };
}

if (typeof URL !== 'undefined') {
  if (!URL.createObjectURL) {
    URL.createObjectURL = () => 'blob:mock';
  }
  if (!URL.revokeObjectURL) {
    URL.revokeObjectURL = () => {};
  }
}
