import * as THREE from 'three';

const quad = new THREE.PlaneGeometry();
function flameBatch(count: number): THREE.InstancedBufferGeometry {
  const geometry = new THREE.InstancedBufferGeometry();
  geometry.setIndex(quad.index);
  geometry.setAttribute('position', quad.attributes.position);
  geometry.setAttribute('uv', quad.attributes.uv);
  geometry.instanceCount = count;
  return geometry;
}

const batches = { fireball: quad, pool: flameBatch(17), nova: flameBatch(38) };

// Each batch draws camera-facing flames in one pass. The first pool instance
// lies flat so the burning ground always matches the damage radius.
export function createFire(parent: THREE.Object3D, kind: keyof typeof batches, radius = 1) {
  const material = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    side: THREE.DoubleSide,
    forceSinglePass: true,
    defines: { [kind.toUpperCase()]: 1 },
    uniforms: {
      time: { value: Math.random() * 20 },
      radius: { value: radius },
      progress: { value: 0 },
    },
    vertexShader: /* glsl */ `
      uniform float radius, progress;
      varying vec2 coord;
      varying float seed;
      void main() {
        coord = vec2(uv.x * 2.0 - 1.0, uv.y);
        seed = float(gl_InstanceID);
        vec4 center = modelViewMatrix[3];
        #ifdef FIREBALL
          // Project the local flight axis so the wake follows turns and reflections.
          vec2 back = -normalize(modelViewMatrix[2].xy);
          vec2 across = vec2(back.y, -back.x);
          center.xy += length(modelViewMatrix[0].xyz) *
            (across * coord.x * 0.8 + back * (uv.y * 3.1 - 0.7));
        #else
          #ifdef POOL
            if (gl_InstanceID == 0) {
              gl_Position = projectionMatrix * modelViewMatrix *
                vec4(coord.x * radius, 0.0, position.y * 2.0 * radius, 1.0);
              return;
            }
            float angle = seed * 2.4;
            float dist = sqrt((seed - 1.0) / 16.0) * radius * 0.84;
            float size = radius * (1.0 - progress * 0.8);
          #else
            float angle = seed * 6.283185 / 38.0;
            float dist = radius * (1.0 - 0.78 * pow(1.0 - progress, 2.0));
            float size = 0.4 + 1.8 * sin(progress * 3.14159);
          #endif
          center = modelViewMatrix * vec4(cos(angle)*dist, 0.0, sin(angle)*dist, 1.0);
          center.xy += vec2(coord.x * 0.42, (uv.y - 0.12) *
            (0.82 + 0.42 * fract(seed * 0.618))) * size;
        #endif
        gl_Position = projectionMatrix * center;
      }
    `,
    fragmentShader: /* glsl */ `
      uniform float time, progress;
      varying vec2 coord;
      varying float seed;
      float hash(vec2 p) {
        vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
        q += dot(q, q.yzx + 33.33);
        return fract((q.x + q.y) * q.z);
      }
      float noise(vec2 p) {
        vec2 i = floor(p), f = fract(p);
        f = f*f*(3.0-2.0*f);
        return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),
                   mix(hash(i+vec2(0,1)),hash(i+1.0),f.x),f.y);
      }
      void main() {
        float h = coord.y;
        vec2 flow = vec2(coord.x * 2.5 + seed * 7.0, h * 3.5 - time * 4.8);
        float n = noise(flow) * 0.52 + noise(flow * 2.3) * 0.3 + noise(flow * 4.7) * 0.18;
        float x = coord.x + (noise(flow * 0.52) - 0.5) * h * 0.85;
        float heat, alpha;
        #ifdef POOL
        if (seed < 0.5) {
          float r = length(vec2(coord.x, h * 2.0 - 1.0));
          heat = 0.02 + 0.53 * noise(coord * 8.0 + n) + 0.28 * smoothstep(0.84, 0.98, r);
          alpha = (1.0 - smoothstep(0.96, 1.01, r)) * 0.88;
        } else
        #endif
        {
          #ifdef FIREBALL
            float d = length(vec2(x, min(0.0, h - 0.23) * 3.9));
            float streaks = noise(vec2(x * 15.0, h * 4.0 - time * 9.0));
            d += (streaks - 0.5) * smoothstep(0.2, 0.72, h) * 0.6;
            heat = 1.25 - d * 1.65 - max(h - 0.23, 0.0) * 1.65
                   + (n - 0.5) * (0.28 + h);
          #else
            heat = 1.1 - abs(x) * 0.95 - h * 1.25 + (n - 0.5) * 1.14;
            heat -= max(0.0, 0.24 - h) * 2.6;
          #endif
          alpha = smoothstep(-0.12, 0.47, heat) * smoothstep(0.0, 0.2, h)
                * (1.0 - smoothstep(0.82, 1.0, max(abs(coord.x),h)));
        }
        vec3 color = mix(vec3(0.91,0.045,0.002), vec3(1.0,0.32,0.008),
                         smoothstep(0.05,0.6,heat));
        color = mix(color, vec3(1.0,0.93,0.32), smoothstep(0.48,0.88,heat));
        color = mix(color, vec3(1.0,1.0,0.91), smoothstep(0.85,1.15,heat));
        gl_FragColor = vec4(color, alpha * (1.0 - progress * progress));
      }
    `,
  });
  const mesh = new THREE.Mesh(batches[kind], material);
  mesh.name = kind;
  mesh.frustumCulled = false; // Vertex shader expands the shared unit quad.
  parent.add(mesh);
  return material;
}
