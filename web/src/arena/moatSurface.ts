import * as THREE from 'three';
import type { MoatStyle } from './arenaInteractables';
import { rgb, toThreeColor } from '../core/visualFactory';

const MAX_RIPPLES = 16;
const LIFETIME = 0.78;
const plane = new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2);

// Local XZ coordinates keep the ripple radius circular, even on long canals.
export class MoatSurface {
  private readonly ripples = Array.from({ length: MAX_RIPPLES }, () => new THREE.Vector3());
  private readonly material: THREE.ShaderMaterial;

  constructor(parent: THREE.Object3D, width: number, depth: number, style: MoatStyle) {
    this.material = new THREE.ShaderMaterial({
      uniforms: {
        size: { value: new THREE.Vector2(width, depth) },
        time: { value: 0 },
        phase: { value: parent.position.x },
        water: { value: toThreeColor(style.waterColor ?? rgb(0.08, 0.44, 0.66)) },
        glow: { value: toThreeColor(style.waterEmissive ?? rgb(0.06, 0.26, 0.44)) },
        foam: { value: toThreeColor(style.foamColor ?? rgb(0.68, 0.92, 1)) },
        ripples: { value: this.ripples },
        count: { value: 0 },
      },
      vertexShader: /* glsl */ `
        uniform vec2 size;
        varying vec2 p;
        void main() {
          p = position.xz * size;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        }
      `,
      fragmentShader: /* glsl */ `
        varying vec2 p;
        uniform vec2 size;
        uniform float time, phase;
        uniform vec3 water, glow, foam;
        uniform vec3 ripples[${MAX_RIPPLES}];
        uniform int count;

        void main() {
          float t = time + phase;
          vec2 shore = size * 0.5 - abs(p);
          float edge = min(shore.x, shore.y);
          float swell = sin(4.0*p.x + 2.2*p.y + t) + sin(6.3*p.y - 1.6*t);
          vec2 q = p + 0.045 * vec2(sin(5.0*p.y + t), swell);
          float crests = cos(13.0*q.y - 2.1*t) + sin(5.0*q.x + 1.5*t + q.y + 1.6*swell);
          float shallows = 1.0 - smoothstep(0.0, 0.82, edge);
          vec3 deep = water * vec3(0.12, 0.32, 0.60);
          vec3 color = mix(deep, water + glow * 0.62, 0.13 + 0.76 * shallows + 0.072 * swell);

          // Moving bands of refracted light and broken whitecaps.
          float caustic = abs(sin(q.x*8.3 + t) + cos(q.y*8.0 - t) + 0.48*swell);
          color += glow * (0.32 - 0.32*smoothstep(0.0, 0.19, caustic));
          float glint = smoothstep(1.76, 1.99, crests) * smoothstep(-0.8, 0.62, swell);
          float lip = edge - 0.055 - 0.023*swell;
          float froth = 1.0 - smoothstep(0.01, 0.044, abs(lip));
          color = mix(color, foam, 0.76 * max(glint, froth));

          float breakup = smoothstep(-1.3, 0.9, swell + 0.55 * crests);
          float wake = 0.0;
          for (int i = 0; i < ${MAX_RIPPLES}; i++) {
            if (i >= count) break;
            vec3 stroke = ripples[i];
            float age = clamp((time - stroke.z) / ${LIFETIME}, 0.0, 1.0);
            float r = length(p - stroke.xy) + 0.026 * swell + 0.014 * crests;
            float d = r - (0.22 + 0.82 * age);
            float ring = 1.0 - smoothstep(0.013, 0.069, abs(d));
            float spray = 1.0 - smoothstep(0.0, 0.09, abs(d + 0.17));
            float crest = ring * (0.3 + 0.7 * breakup) + 0.6 * spray * (1.0 - breakup);
            wake = max(wake, crest * (1.0 - smoothstep(0.12, 1.0, age)));
          }
          gl_FragColor = vec4(mix(color, foam * 1.4, wake), 1.0);
          #include <colorspace_fragment>
        }
      `,
    });
    const mesh = new THREE.Mesh(plane, this.material);
    mesh.name = 'MoatWater';
    mesh.scale.set(width, 1, depth);
    mesh.position.y = 0.062;
    parent.add(mesh);
  }

  update(time: number): void {
    this.material.uniforms.time.value = time;
    this.trim(time, MAX_RIPPLES);
  }

  ripple(x: number, z: number, time: number): void {
    this.trim(time, MAX_RIPPLES - 1);
    const count = this.material.uniforms.count;
    this.ripples[count.value++].set(x, z, time);
  }

  // Reuse the same small uniform buffer. Drop the oldest strokes first.
  private trim(time: number, capacity: number): void {
    const count = this.material.uniforms.count;
    let drop = Math.max(0, count.value - capacity);
    while (drop < count.value && time - this.ripples[drop].z >= LIFETIME) drop++;
    if (drop === 0) return;
    count.value -= drop;
    for (let i = 0; i < count.value; i++) this.ripples[i].copy(this.ripples[i + drop]);
  }

  dispose(): void {
    this.material.dispose();
  }
}
