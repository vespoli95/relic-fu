import * as THREE from 'three';

// One source for object-space wear and the larger stains baked into the floor.
// A neutral fallback keeps all meshes visible if the image fails to load.
const source = new Image();
source.src = new URL('../art/patina.webp', import.meta.url).href;
const canvas = document.createElement('canvas');
canvas.width = canvas.height = 1;
const ctx = canvas.getContext('2d')!;
ctx.fillStyle = '#a7a7a7';
ctx.fillRect(0, 0, 1, 1);

export const patina = new THREE.CanvasTexture(canvas);
patina.wrapS = patina.wrapT = THREE.MirroredRepeatWrapping;
patina.colorSpace = THREE.SRGBColorSpace;
export const weatheringReady = source.decode().then(() => {
  canvas.width = canvas.height = 1024;
  ctx.drawImage(source, 0, 0, canvas.width, canvas.height);
  patina.needsUpdate = true;
}).catch(() => console.warn('Patina unavailable, using plain surfaces.'));

export function weatherGround(c: CanvasRenderingContext2D, size: number, strength: number): void {
  if (canvas.width === 1) return;
  c.save();
  c.resetTransform();
  c.globalCompositeOperation = 'multiply';
  c.globalAlpha = strength;
  for (let x = 0; x < c.canvas.width; x += size) {
    for (let y = 0; y < c.canvas.height; y += size) {
      c.drawImage(canvas, x, y, size, size);
    }
  }
  c.restore();
}

// Project each flat face along its dominant normal. Bake once into the shared
// mesh so the detail follows every animated joint without extra draw calls.
export function projectWear(geometry: THREE.BufferGeometry, scale: number): void {
  const p = geometry.getAttribute('position');
  const n = geometry.getAttribute('normal');
  const uv = new Float32Array(p.count * 2);
  for (let i = 0; i < p.count; i++) {
    const x = Math.abs(n.getX(i)), y = Math.abs(n.getY(i)), z = Math.abs(n.getZ(i));
    uv[i * 2] = (x > y && x > z ? p.getZ(i) : p.getX(i)) * scale + 0.33;
    uv[i * 2 + 1] = (y >= x && y > z ? p.getZ(i) : p.getY(i)) * scale + 0.61;
  }
  geometry.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
}

// The factory also supplies untextured spell effects. Keep architecture in a
// separate cache so adding a map never changes a shared combat material.
const finishes = new WeakMap<THREE.MeshStandardMaterial, THREE.MeshStandardMaterial>();
export function weathered(base: THREE.MeshStandardMaterial): THREE.MeshStandardMaterial {
  const cached = finishes.get(base);
  if (cached) return cached;
  const material = base.clone();
  material.map = patina;
  material.color.multiplyScalar(1.82);
  material.roughness = Math.max(0.53, material.roughness);
  finishes.set(base, material);
  return material;
}
