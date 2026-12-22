import { Gamepads } from './input/gamepads';
import * as THREE from 'three';
import { ArenaBuilder } from './arena/arenaBuilder';
import { AudioEngine } from './audio/audioEngine';
import { MusicPlayer } from './audio/musicPlayer';
import { SoundFX } from './audio/soundFX';
import { ConfigManager } from './config/configManager';
import { CameraRig } from './core/cameraRig';
import { MatchManager, MatchState } from './core/matchManager';
import { VisualFactory } from './core/visualFactory';
import { BrowserInput } from './input/humanInputSource';
import { PhoneRoomHost } from './net/phoneRoomHost';
import { weatheringReady } from './core/weathering';
import './ui/manuscript.css';
import './styles.css';
import { ClassPortraitStudio } from './ui/classPortraitStudio';
import { ConfigSliderDrawer } from './ui/configSliderDrawer';
import { FloatingTextOverlay } from './ui/floatingTextOverlay';
import { FpsCounter } from './ui/fpsCounter';
import { PartyHudUI } from './ui/partyHudUI';

function setupLighting(scene: THREE.Scene): {
  ambient: THREE.AmbientLight;
  hemi: THREE.HemisphereLight;
  sun: THREE.DirectionalLight;
} {
  const ambient = new THREE.AmbientLight(0x6e7590, 1.35);
  scene.add(ambient);

  const hemi = new THREE.HemisphereLight(0xdce6ff, 0x2b2d3c, 0.85);
  scene.add(hemi);

  const sun = new THREE.DirectionalLight(0xfff0d6, 1.85);
  sun.position.set(-24, 25, 12);
  sun.castShadow = true;
  sun.shadow.mapSize.set(1024, 1024);
  sun.shadow.camera.near = 2;
  sun.shadow.camera.far = 110;
  const extent = 34;
  sun.shadow.camera.left = -extent;
  sun.shadow.camera.right = extent;
  sun.shadow.camera.top = extent;
  sun.shadow.camera.bottom = -extent;
  sun.shadow.bias = -0.0004;
  sun.shadow.normalBias = 0.025;
  scene.add(sun);

  return { ambient, hemi, sun };
}

async function bootstrap(): Promise<void> {
  const canvas = document.getElementById('game-canvas') as HTMLCanvasElement;
  const hudRoot = document.getElementById('hud-root') as HTMLElement;
  const floatingRoot = document.getElementById('floating-text-root') as HTMLElement;
  const slidersRoot = document.getElementById('sliders-root') as HTMLElement;
  const fpsCounterEl = document.getElementById('fps-counter');

  await Promise.all([ConfigManager.init(), weatheringReady]);

  const renderer = new THREE.WebGLRenderer({
    canvas,
    antialias: true,
    powerPreference: 'high-performance',
  });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(window.innerWidth, window.innerHeight, false);
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  renderer.outputColorSpace = THREE.SRGBColorSpace;

  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0.08, 0.09, 0.13);

  const camera = new THREE.PerspectiveCamera(
    42,
    Math.max(1, window.innerWidth) / Math.max(1, window.innerHeight),
    0.3,
    220
  );

  const lights = setupLighting(scene);
  VisualFactory.attachScene(scene);
  CameraRig.attach(camera);
  BrowserInput.attach(canvas, camera);

  AudioEngine.attachUnlockListeners();
  AudioEngine.onUnlocked(() => SoundFX.init());
  MusicPlayer.init();

  ArenaBuilder.attachScene(scene);
  ArenaBuilder.attachLighting(lights.ambient, lights.hemi, lights.sun);
  ArenaBuilder.buildArena(1);

  MatchManager.init(scene);
  PhoneRoomHost.init();
  ClassPortraitStudio.init();
  FloatingTextOverlay.attach(floatingRoot);
  ConfigSliderDrawer.attach(slidersRoot);
  PartyHudUI.attach(hudRoot);
  FpsCounter.attach(fpsCounterEl);

  const handleResize = (): void => {
    const w = Math.max(1, window.innerWidth);
    const h = Math.max(1, window.innerHeight);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
    renderer.setSize(w, h, false);
  };
  window.addEventListener('resize', handleResize);

  let lastTime = performance.now();
  const loop = (now: number): void => {
    FpsCounter.tick(now);
    const unscaledDt = Math.min(0.05, Math.max(0.0001, (now - lastTime) / 1000));
    lastTime = now;

    Gamepads.poll();
    PartyHudUI.handleShortcuts();
    ConfigSliderDrawer.update(unscaledDt);
    MatchManager.update(unscaledDt);
    PhoneRoomHost.update(unscaledDt);
    CameraRig.update(unscaledDt);
    MusicPlayer.update(unscaledDt, MatchManager.isMatchInProgress, MatchManager.isPaused);
    ClassPortraitStudio.update(unscaledDt, MatchManager.state === MatchState.Lobby);

    const w = window.innerWidth;
    const h = window.innerHeight;
    FloatingTextOverlay.update(unscaledDt, camera, w, h);
    PartyHudUI.updateFrame(camera, w, h);

    // In the lobby the opaque painting covers the entire arena.
    if (MatchManager.state !== MatchState.Lobby) renderer.render(scene, camera);
    BrowserInput.endFrame();
    requestAnimationFrame(loop);
  };

  requestAnimationFrame(loop);
}

void bootstrap();
