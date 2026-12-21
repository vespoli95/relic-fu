import * as THREE from 'three';
import { weatherGround } from '../core/weathering';
import type { RuneKind, SurroundStyle } from './arenaThemeBlueprints';

const surfaces = new Map<RuneKind, THREE.MeshStandardMaterial>();

// One small, repeatable canvas per landscape. Paint wrapped marks at the
// edges so the ground can extend with the arena without visible seams.
export function terrain(style: SurroundStyle, kind: RuneKind): THREE.MeshStandardMaterial {
  const cached = surfaces.get(kind);
  if (cached) return cached;
  const size = 512;
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext('2d')!;
  const backgrounds: Partial<Record<RuneKind,string>> = {
    lava:'#ba331b', frost:'#277cab', sand:'#d69045', time:'#272437', bloom:'#304545', storm:'#353067',
  };
  const ocean = style === 'sea_cliffs' && kind !== 'time';
  const sky = style === 'astral_void' && kind !== 'lava';
  const forest = style === 'overgrown_forest';
  let seed = 8421;
  const random = () => (seed = seed * 16807 % 2147483647) / 2147483647;
  ctx.fillStyle = sky ? '#291a51' : ocean ? '#2f7283' : forest ? '#657043' : '#8b9249';
  ctx.fillStyle = backgrounds[kind] ?? ctx.fillStyle;
  ctx.fillRect(0, 0, size, size);

  function spot(x: number, y: number, w: number, h: number, color: string): void {
    ctx.fillStyle = color;
    for (const u of [x, x < w ? x + size : x - size]) {
      for (const v of [y, y < h ? y + size : y - size]) {
        if (u < -w || v < -h || u > size + w || v > size + h) continue;
        ctx.beginPath();
        ctx.ellipse(u, v, w, h, 0, 0, Math.PI * 2);
        ctx.fill();
      }
    }
  }

  for (let i = 0; i < 95; i++) {
    const x = random() * size, y = random() * size;
    const r = 14 + random() * 48;
    const tint = kind==='lava' ? i%2 ? '#ffac184d' : '#64163166' :
      kind==='sand' ? '#ffe8882b' : kind==='time' ? '#100d293d' : sky ? '#9762fc09' : ocean ? '#63ebf51a' :
      i % 2 ? '#213e3516' : '#c1dc671a';
    spot(x, y, r, r * (ocean ? 0.23 : 0.67), tint);
  }
  for (let i = 0; i < 240; i++) {
    const x = random() * size, y = random() * size;
    if (kind==='lava' || kind==='sand' || kind==='time' || kind==='bloom') {
      const color = kind==='lava' ? '#ffcf45' : kind==='time' ? '#feb65399' : kind==='bloom' ? '#ff9abac9' : '#8743155c';
      spot(x,y,kind==='lava' ? 9 : 3,1.6,color);
    } else if (sky) {
      spot(x, y, 1.4, 1.4, '#d5dfffaa');
      if (i % 12 === 0) {
        spot(x, y, 6, 0.9, '#acccff');
        spot(x, y, 1, 8, '#caadff');
      }
    } else if (ocean) {
      spot(x, y, 4 + random() * 17, 1.5, '#b4ffff64');
      spot((x + 6) % size, (y + 4) % size, 5, 1, '#6de9ff77');
    } else {
      const color = i % 7 ? '#28553170' : '#ffdd85ce';
      spot(x, y, 1.6, 3.2, color);
      spot((x + 4) % size, (y + 2) % size, 1.6, 2.1, color);
    }
  }
  weatherGround(ctx, size, ocean || sky ? 0.45 : 0.94);
  const map = new THREE.CanvasTexture(canvas);
  map.colorSpace = THREE.SRGBColorSpace;
  map.wrapS = map.wrapT = THREE.RepeatWrapping;
  map.repeat.set(5, 4);
  const material = new THREE.MeshStandardMaterial({ map, roughness: 0.95 });
  surfaces.set(kind, material);
  return material;
}
