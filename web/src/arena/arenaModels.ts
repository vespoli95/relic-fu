import * as THREE from 'three';
import { patina, projectWear } from '../core/weathering';
import type { PillarStyle, RuneKind } from './arenaThemeBlueprints';

// A finite library shared across rounds. Bake each prop's parts and pigments
// into a single flat-shaded mesh, including the darker undersides of foliage.
const library = new Map<string, THREE.BufferGeometry>();
const paint = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.9, map: patina,
  color: new THREE.Color(2.1, 2.2, 2.28) });
const leaf = new THREE.IcosahedronGeometry(1);
const box = new THREE.BoxGeometry();
const gem = new THREE.OctahedronGeometry();
const turn = Math.PI * 2;

class Model {
  private positions: number[] = [];
  private colors: number[] = [];

  part(shape: THREE.BufferGeometry, color: number, x: number, y: number, z: number,
       w: number, h: number, d: number, yaw = 0, roll = 0, shade = 0): void {
    const pigment = new THREE.Color(color);
    const rotation = new THREE.Euler(0, yaw, roll, 'YXZ');
    const point = new THREE.Vector3();
    const vertices = shape.getAttribute('position');
    for (let i = 0; i < (shape.index?.count ?? vertices.count); i++) {
      point.fromBufferAttribute(vertices, shape.index?.getX(i) ?? i);
      const light = 1 + shade * point.y;
      point.set(point.x * w, point.y * h, point.z * d).applyEuler(rotation);
      this.positions.push(point.x + x, point.y + y, point.z + z);
      this.colors.push(pigment.r * light, pigment.g * light, pigment.b * light);
    }
  }

  tier(color: number, y: number, bottom: number, top: number, h: number,
       sides = 8, x = 0, z = 0, yaw = Math.PI / sides): void {
    const shape = new THREE.CylinderGeometry(top, bottom, h, sides, 1, false, yaw);
    this.part(shape, color, x, y + h / 2, z, 1, 1, 1, 0, 0, 0.32 / h);
  }

  finish(): THREE.BufferGeometry {
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(this.positions, 3));
    geometry.setAttribute('color', new THREE.Float32BufferAttribute(this.colors, 3));
    geometry.computeVertexNormals();
    projectWear(geometry, 0.31);
    return geometry;
  }
}

function model(key: string, build: (m: Model) => void): THREE.Mesh {
  let geometry = library.get(key);
  if (!geometry) {
    const m = new Model();
    build(m);
    geometry = m.finish();
    library.set(key, geometry);
  }
  const mesh = new THREE.Mesh(geometry, paint);
  mesh.name = key;
  mesh.castShadow = mesh.receiveShadow = true;
  return mesh;
}

export function gardenTree(i: number, ancient: boolean, blossom = false): THREE.Mesh {
  const pine = !ancient && i % 2 === 0;
  const colors = ancient ? [0xda5527, 0xf79f21, 0x62972f] : [0xac4e24, 0xb58032, 0x768344];
  const tone = blossom ? [0xfd8fb0,0xf94b89,0xffc9d6][i%3] : colors[ancient ? i % 3 : Math.floor(i / 2) % 3];
  const tree = model(pine ? 'Cypress' : 'Oak_' + tone, m => {
    m.tier(0x583024, 0, 0.37, 0.17, 2.6, 7);
    for (let j = 0; j < 6; j++) {
      const angle = j * turn / 6;
      const x = Math.cos(angle), z = -Math.sin(angle);
      m.part(leaf, j % 2 ? 0x386c35 : 0x649533, x * 0.64, 0.13, z * 0.64,
        0.66, 0.26, 0.42, angle, 0, 0.45);
      if (pine) continue;
      const y = 2.35 + (j % 3) * 0.29;
      m.part(box, 0x79422b, x * 0.41, y - 0.52, z * 0.41, 0.19, 1.33, 0.19, angle, -0.72);
      m.part(leaf, tone, x * 0.82, y, z * 0.82, 0.88, 0.84, 0.79, angle, 0.2, 0.66);
    }
    if (pine) {
      [0x1f4031, 0x36553a, 0x506943, 0x839053].forEach((color, j) => {
        const r = 1.22 - j * 0.19;
        const y = 1.04 + j * 0.82;
        m.tier(0x15483b, y - 0.2, r * 0.56, r, 0.2, 9, 0, 0, j);
        m.tier(color, y, r, 0, 1.92, 9, 0, 0, j);
      });
    } else {
      m.part(new THREE.DodecahedronGeometry(), tone, -0.12, 3.25, 0, 1.24, 1.09, 1.18, 0, 0.3, 0.62);
      const tips = new THREE.Color(tone).lerp(new THREE.Color(0xffeb8e), 0.27).getHex();
      for (let j = 0; j < 5; j++) {
        m.part(leaf, tips, Math.cos(j * 2.4) * 0.86, 3.42 + j * 0.095,
          Math.sin(j * 2.4) * 0.86, 0.62, 0.51, 0.55, j);
      }
    }
  });
  tree.rotation.y = i * 2.4;
  tree.scale.setScalar((ancient ? 1.14 : 0.89) + (i % 4) * 0.045);
  return tree;
}

const finishes: Record<PillarStyle, [number, number, number]> = {
  sunstone_column: [0x493e36, 0x8c3626, 0xe4aa57],
  sea_bastion_pier: [0x39383c, 0x326664, 0xcf8542],
  crystal_obelisk: [0x322a39, 0x65477a, 0x94d9e4],
  mossy_monolith: [0x413d34, 0x637642, 0xc6b666],
};

const enamels: Partial<Record<RuneKind, [number, number, number]>> = {
  lava: [0x2c1e31,0xab291b,0xff9b17], frost:[0x1a4071,0x537e9f,0xbdffff],
  sand:[0x272139,0x08858c,0xffcf42], bloom:[0x442035,0xa81340,0xffab9c],
  time:[0x2a1f25,0x8b4326,0xffca45], storm:[0x1a154a,0x49588b,0x61fff3],
};

// Short landmarks share the full pillar footprint and block shots like the tall columns.
export function lowCover(style: PillarStyle, kind: RuneKind): THREE.Mesh {
  const [stone, enamel, rim] = enamels[kind] ?? finishes[style];
  return model('Cover_' + kind, m => {
    m.tier(stone, 0, 1.08, 1.08, .24);
    m.tier(rim, .24, 1.08, .96, .1);
    if (kind === 'frost' || kind === 'arcane') {
      const colors = kind === 'frost' ? [0x2489cf,0xb7faff,0x56ccff] : [0x6034bb,0xee98ff,0x946dff];
      for (const [i,x] of [-.53,.08,.55].entries()) {
        const h = [1.27,2.27,1.54][i];
        m.tier(colors[i], .34, .44, .35, h*.63, 5, x, i === 1 ? -.28 : .29);
        m.tier(i === 1 ? 0xffffff : colors[i+1] ?? rim, .34+h*.63, .35, 0, h*.37, 5, x, i === 1 ? -.28 : .29);
      }
    } else if (kind === 'sand' || kind === 'bloom') {
      const lantern = kind === 'bloom';
      m.tier(enamel,.34,.84,.68,.62,4);
      m.tier(lantern ? 0xffe083 : rim,.96,.68,.68,.61,4);
      m.tier(stone,1.57,1.26,1.26,.12,4);
      m.tier(enamel,1.69,1.26,.36,.46,4);
      m.tier(rim,2.15,.32,0,.37,4);
      for (const x of [-.46,.46]) for (const z of [-.46,.46]) {
        m.part(box,stone,x,1.27,z,.1,.66,.1);
      }
    } else if (kind === 'time' || kind === 'tide') {
      // A brass gear or a rope-wrapped capstan.
      m.tier(enamel,.34,.72,.68,1.02);
      for (let i=0;i<4;i++) m.tier(kind==='time' ? rim : 0xb67b40,.54+i*.16,.79,.76,.14,12);
      m.tier(stone,1.36,.94,.94,.18,12);
      if (kind === 'time') {
        for (let i=0;i<10;i++) {
          const a = i*turn/10;
          m.part(box,rim,.84*Math.sin(a),1.62,.84*Math.cos(a),.27,.25,.28,a);
        }
      }
      m.tier(rim,1.54,.79,.79,.19,10);
      m.tier(stone,1.73,.47,.43,.19,6);
    } else if (kind === 'thorn') {
      m.tier(0x562e22,.34,.84,.68,1.3,7);
      m.tier(0xd99954,1.64,.59,.59,.045,7);
      m.tier(0x9e5928,1.685,.36,.36,.025,7);
      for (let i=0;i<6;i++) {
        const a = i*turn/6;
        m.part(leaf,i%2 ? 0x519735 : 0x94ab36,.62*Math.sin(a),.76+i*.12,.62*Math.cos(a),.39,.52,.35,a);
      }
    } else {
      // Open braziers with a raised bowl and three tongues of flame.
      m.tier(enamel,.34,.82,.48,.71);
      m.tier(stone,1.05,.5,1.04,.45);
      m.tier(rim,1.5,1.04,1.04,.14);
      const fire = kind === 'storm' ? 0x64ecff : kind === 'lava' ? 0xff4712 : 0xffae20;
      for (const x of [-.42,0,.42]) {
        m.part(gem,x ? fire : 0xffefa3,x,1.82,x ? .08 : -.12,.42,x ? .58 : .94,.46,0,-x*.6);
      }
    }
  });
}

export function pillarBody(style: PillarStyle, variant: number, kind: RuneKind): THREE.Mesh {
  return model(kind + variant, m => {
    const [stone, primary, rim] = enamels[kind] ?? finishes[style];
    const enamel = variant === 1 ? stone : primary;
    const dark = 0x131829;
    m.tier(dark, 0, 1.08, 1.08, 0.18);
    m.tier(rim, 0.18, 1.08, 0.94, 0.12);
    m.tier(stone, 0.3, 0.94, 0.81, 0.22);
    m.tier(enamel, 0.52, 0.81, 0.76, 1.17);
    for (let i = 0; i < 4; i++) {
      const a = i * Math.PI / 2;
      const x = Math.sin(a), z = Math.cos(a);
      m.part(box, stone, x * 0.72, 1.1, z * 0.72, 0.48, 1.23, 0.09, a);
      m.part(gem, rim, x * 0.77, 1.1, z * 0.77, 0.17, 0.43, 0.09, a);
    }
    if (variant === 1) {
      m.tier(rim, 0.55, 0.85, 0.85, 0.1);
      m.tier(rim, 1.53, 0.84, 0.84, 0.1);
    } else if (variant === 2) {
      for (let j = 0; j < 4; j++) {
        const a = (j + 0.5) * turn / 4;
        m.part(box, rim, 0.77 * Math.sin(a), 1.1, 0.77 * Math.cos(a), 0.12, 1.18, 0.1, a);
      }
    }
    m.tier(dark, 1.69, 0.82, 1.04, 0.24);
    m.tier(rim, 1.93, 1.04, 1.04, 0.12);
    m.tier(stone, 2.05, 1.04, 0.93, 0.13);
    m.tier(dark, 2.18, 0.71, 0.71, 0.04);
    if (style === 'sunstone_column') {
      const rays = [8, 4, 6][variant];
      for (let i = 0; i < rays; i++) {
        const a = i * turn / rays + variant * 0.26;
        m.part(gem, rim, 0.49 * Math.sin(a), 2.23, 0.49 * Math.cos(a), 0.105, 0.09, 0.32, a);
      }
      if (variant === 1) {
        m.part(gem, 0x61dfff, 0, 2.48, 0, 0.37, 0.51, 0.37);
      } else {
        m.tier(variant ? 0xff8652 : 0xffed9b, 2.22, 0.33, 0.22, variant ? 0.4 : 0.22);
      }
    } else if (style === 'sea_bastion_pier') {
      m.tier(rim, 2.22, 0.58, 0.39, 0.16);
      for (const x of [-0.31, 0.31]) {
        m.part(box, stone, x, 2.71, 0, 0.09, 0.74, 0.1);
      }
      m.tier([0x32b4ab, 0xe77c3a, 0x68b8dc][variant], 3.04, 0.56, 0.1, 0.24 + variant * 0.1, 6 - variant);
      if (variant === 1) m.tier(rim, 3.38, 0.09, 0.09, 0.17);
    } else if (style === 'mossy_monolith') {
      for (let j = 0; j < 8; j++) {
        const a = j * turn / 8;
        m.part(leaf, j % 2 ? 0x6bb539 : 0x349254, Math.sin(a) * 0.57, 2.22,
          Math.cos(a) * 0.57, 0.38, 0.24, 0.43, a);
      }
      m.tier(0xffdb94, 2.22, 0.21, 0.12, 0.4);
      m.tier([0xf15d28, 0xdf4776, 0xffb726][variant], 2.62, 0.53, 0.19, 0.31, 9);
      for (let j = 0; j < variant; j++) {
        const x = j ? -0.51 : 0.47;
        m.tier(0xffdfab, 2.31, 0.095, 0.06, 0.21, 6, x, 0.33);
        m.tier(0xff8852, 2.52, 0.26, 0.07, 0.17, 7, x, 0.33);
      }
      for (let j = 0; j < 4; j++) {
        m.tier(0xffecb1, 2.81, 0.09, 0.06, 0.07, 5, Math.sin(j * 1.57) * 0.26, Math.cos(j * 1.57) * 0.26);
      }
    } else {
      m.tier(rim, 2.22, 0.55, 0.46, 0.12);
      m.tier(enamel, 2.34, 0.4, 0.4, 0.04);
      for (let j = 0; j < variant * 2; j++) {
        const a = j * Math.PI / variant;
        m.part(gem, rim, 0.72 * Math.cos(a), 2.39, 0.72 * Math.sin(a), 0.14, 0.37, 0.14);
      }
    }
  });
}

export function floatingCrystal(blue: boolean): THREE.Mesh {
  return model(blue ? 'Sapphire' : 'Amethyst', m => {
    m.tier(blue ? 0x137ce9 : 0x9833e8, -0.71, 0, 0.53, 0.49, 6);
    m.tier(blue ? 0x37ccff : 0xe780ff, -0.22, 0.53, 0.49, 0.59, 6);
    m.tier(blue ? 0xaaffff : 0xffceff, 0.37, 0.49, 0, 0.54, 6);
  });
}

export function towerRoof(style: PillarStyle, alternate: boolean, kind: RuneKind): THREE.Mesh {
  const [stone, enamel, rim] = enamels[kind] ?? finishes[style];
  return model('Roof_' + kind + alternate, m => {
    if (kind === 'sand' || kind === 'time' || kind === 'frost') {
      const steps = kind === 'time' ? 3 : 5;
      for (let j=0;j<steps;j++) {
        const rad = 2.24 - j*(1.66/steps);
        m.tier(j%2 ? enamel : stone,j*.45,rad,rad-.24,.36,4);
        m.tier(rim,j*.45+.36,rad-.24,rad-.24,.09,4);
      }
      m.tier(rim,steps*.45,.59,0,.66,4);
      return;
    }
    const contrast = style === 'sunstone_column' ? 0x45434a : style === 'crystal_obelisk' ? 0x246bd1 : 0xd77331;
    const tile = alternate ? contrast : enamel;
    m.tier(stone, 0, 1.46, 1.84, 0.22, 12);
    m.tier(rim, 0.22, 1.84, 1.84, 0.09, 12);
    for (let i = 0; i < 3; i++) {
      const r = 1.84 - i * 0.56;
      const y = 0.31 + i * 0.74;
      m.tier(tile, y, r, r - 0.72, 0.74, 12);
      if (i < 2) m.tier(stone, y + 0.67, r - 0.54, r - 0.54, 0.07, 12);
    }
    m.tier(rim, 2.22, 0.37, 0.09, 0.49);
  });
}

export function towerGarden(alternate: boolean): THREE.Mesh {
  return model('RuinGarden_' + alternate, m => {
    m.tier(0x34462d, 0, 1.3, 1.5, 0.24, 10);
    for (let i = 0; i < 9; i++) {
      const a = turn * i / 9;
      const x = Math.sin(a), z = Math.cos(a);
      m.part(leaf, i % 2 ? 0x538638 : 0x93bc42, x, 0.32, z, 0.7, 0.65, 0.66, a);
      m.part(leaf, 0x397444, 1.31 * x, -0.14, 1.31 * z, 0.24, 0.49 + i % 3 * 0.29, 0.16, a);
    }
    m.part(leaf, alternate ? 0xff9e2f : 0xbadb53, 0, 0.63, 0, 1.01, 0.7, 1.01);
  });
}

export function battlement(style: PillarStyle): THREE.Mesh {
  const [stone, enamel, rim] = finishes[style];
  return model('Battlement_' + style, m => {
    m.part(box, stone, 0, -0.37, 0, 1.08, 0.26, 1.12);
    m.part(box, enamel, 0, 0.06, 0, 0.91, 0.62, 0.97);
    m.part(box, rim, 0, 0.37, 0, 1, 0.11, 1.03);
    m.part(box, stone, 0, 0.48, 0, 1.04, 0.15, 1.08);
    m.part(box, enamel, 0, 0.62, 0, 0.82, 0.13, 0.86);
  });
}

export function rockyOutcrop(): THREE.Mesh {
  return model('Basalt', m => {
    for (let j = 0; j < 7; j++) {
      const a = turn * j / 7;
      const h = 0.38 + (j % 3) * 0.23;
      const x = Math.sin(a) * 0.91, z = Math.cos(a) * 0.78;
      m.tier(0x324358, 0, 0.72, 0.47, h, 5, x, z, a);
      m.tier(0x667389, h, 0.47, 0.3, 0.14, 5, x, z, a);
    }
    m.tier(0x485970, 0, 0.89, 0.64, 1.15, 6);
    m.tier(0x8795a1, 1.15, 0.64, 0.45, 0.18, 6);
  });
}

export const sparkle = new THREE.OctahedronGeometry(0.57);
export const ember = new THREE.IcosahedronGeometry(0.5);

export function roofInlay(style: PillarStyle): THREE.Mesh {
  const [stone, enamel, rim] = finishes[style];
  return model('Terrace_' + style, m => {
    for (const side of [-1, 1]) {
      m.part(box, enamel, 0.43 * side, 0, 0, 0.035, 0.016, 0.89);
      m.part(box, enamel, 0, 0, 0.43 * side, 0.825, 0.016, 0.035);
    }
    if (style === 'sea_bastion_pier') {
      for (let i = -2; i <= 2; i++) {
        m.part(box, 0x70442a, 0, 0, i * 0.14, 0.82, 0.014, 0.014);
      }
    } else {
      m.part(box, stone, 0, 0, 0, 0.32, 0.016, 0.32, Math.PI / 4);
      m.part(box, rim, 0, 0.01, 0, 0.26, 0.014, 0.26, Math.PI / 4);
      m.part(box, enamel, 0, 0.018, 0, 0.2, 0.014, 0.2, Math.PI / 4);
    }
  });
}

export function flowerBed(i: number): THREE.Mesh {
  const color = [0xff5471, 0xffce45, 0x9368ff, 0xff9e70][i % 4];
  return model('Flowers_' + color, m => {
    m.tier(0x38643d, 0, 1, 0.86, 0.31);
    for (let j = 0; j < 8; j++) {
      const r = j === 0 ? 0 : 0.7;
      const x = Math.sin(j * turn / 7) * r, z = Math.cos(j * turn / 7) * r;
      m.part(leaf, 0x51a852, x, 0.32, z, 0.48, 0.34, 0.48, j);
      m.part(leaf, j % 3 ? color : 0xffedac, x, 0.64, z, 0.24, 0.17, 0.24);
    }
  });
}

// All breakables stay inside the same 1.25-unit collider.
export function cargo(variant: number, wood: THREE.Color, iron: THREE.Color): THREE.Mesh {
  return model(`Cargo_${variant}_${wood.getHex()}_${iron.getHex()}`, m => {
    const stave = wood.getHex();
    const groove = wood.clone().multiplyScalar(.35).getHex();
    const hoop = iron.clone().multiplyScalar(.45).getHex();
    if (variant === 1) {
      m.part(box,groove,0,.54,0,1.04,1.08,1.04);
      for (const side of [-1,1]) {
        m.part(box,stave,0,.54,.53*side,1.03,.85,.05);
        m.part(box,stave,.53*side,.54,0,.05,.85,1.03);
        m.part(box,hoop,0,.54+side*.46,0,1.12,.13,1.12);
        m.part(box,0xd39954,0,1.12,0,1.34,.06,.12,side*.785);
        m.part(box,groove,0,.54,.56*side,1.14,.12,.04,0,.68);
      }
    } else if (variant === 2) {
      m.part(box,stave,0,.42,0,1.1,.84,.86);
      m.part(box,groove,0,.78,0,1.14,.11,.91);
      m.part(box,stave,0,.94,0,1.1,.22,.83);
      for (const x of [-.38,.38]) m.part(box,hoop,x,.55,0,.12,1.08,.93);
      m.part(box,0xf9bb52,0,.71,.478,.22,.31,.06);
    } else {
      m.tier(stave,0,.49,.58,.54,12);
      m.tier(stave,.54,.58,.49,.66,12);
      for (const y of [.18,.92]) m.tier(hoop,y,.56,.56,.11,12);
      m.tier(groove,1.2,.49,.49,.055,12);
      m.tier(stave,1.255,.43,.43,.02,12);
      for (const z of [-.16,.16]) m.part(box,groove,0,1.28,z,.74,.012,.026);
      m.tier(groove,1.28,.09,.075,.055,7,.23);
    }
  });
}

// These attach to the animated body so warning pulses, knockback and
// respawns move the ornaments along with the fuse.
export function fuseTrim(variant: number, pod: boolean): THREE.Mesh {
  return model(`FuseTrim_${pod}_${variant}`, m => {
    if (pod) {
      const count = 4 + variant;
      for (let j = 0; j < count; j++) {
        const a = turn * j / count;
        m.part(gem, [0x46802c, 0x799025, 0x23724a][variant],
          0.32 * Math.cos(a), 0.32, -0.32 * Math.sin(a), 0.11, 0.27, 0.115, a, -0.74);
      }
      m.tier(0x5c4721, 0.46, 0.15, 0.09, 0.06);
    } else {
      m.tier(0x4c2225, 1, 0.45, 0.44, 0.03, 12);
      const count = [4, 6, 3][variant];
      for (let j = 0; j < count; j++) {
        const a = turn * j / count;
        m.part(box, 0xffbd47, 0.29 * Math.cos(a), 1.045, -0.29 * Math.sin(a),
          0.28, 0.034, 0.088, a);
      }
      m.tier(0x191822, 1.03, 0.19, 0.145, 0.11);
      if (variant === 1) m.tier(0x50232b, -0.1, 0.51, 0.51, 0.2, 12);
    }
  });
}

// Dimensions follow the configured arena depth, so the moat owns this geometry.
export function moatCoping(width: number, depth: number, stone: THREE.Color): THREE.Mesh {
  const m = new Model();
  const shade = (factor: number) => stone.clone().multiplyScalar(factor).getHex();
  const x = width / 2 + 0.14, z = depth / 2 + 0.14;
  m.part(box, shade(0.23), 0, 0.022, 0, width + 0.63, 0.06, depth + 0.63);
  for (const sign of [-1, 1]) {
    for (const across of [false, true]) {
      const span = across ? width : depth;
      const count = Math.max(2, Math.round(span / 0.85));
      const step = span / count;
      for (let i = 0; i < count; i++) {
        const along = (i + 0.5) * step - span / 2;
        const color = shade([0.86, 0.65, 1.03, 0.73][i % 4]);
        m.part(box, color, across ? along : sign * x, 0.065, across ? sign * z : along,
          across ? step - 0.028 : 0.29, 0.075, across ? 0.29 : step - 0.028);
      }
      // Thin bronze lip along the inner edge.
      m.part(box, 0xdf9d4a, across ? 0 : sign * (x - 0.126), 0.105,
        across ? sign * (z - 0.126) : 0, across ? span : 0.045, 0.023, across ? 0.045 : span);
    }
    for (const side of [-1, 1]) {
      const cx = side * x, cz = sign * z;
      m.tier(0x253344, 0.045, 0.224, 0.198, 0.094, 8, cx, cz);
      m.tier(0xbd712e, 0.139, 0.155, 0.113, 0.126, 8, cx, cz);
      m.tier(0xffc45c, 0.265, 0.172, 0.148, 0.065, 8, cx, cz);
      m.tier(0x2d555b, 0.33, 0.086, 0.074, 0.026, 8, cx, cz);
    }
  }
  const mesh = new THREE.Mesh(m.finish(), paint);
  mesh.name = 'MoatCoping';
  mesh.receiveShadow = true;
  return mesh;
}

// Silhouettes outside the playable polygon. Each motif shares one painted
// geometry, even the individual teeth, petals and sail stripes.
export function landmark(kind: RuneKind): THREE.Mesh {
  return model('Horizon_' + kind, m => {
    const gold = 0xffc451, dark = 0x242138, ivory = 0xffefbb;
    if (kind === 'tide') {
      m.tier(0xc0faff,0,2.5,2.5,.06,12);
      m.tier(0x5e3225,.04,.94,1.44,.73,6);
      m.tier(gold,.77,1.47,1.47,.1,6);
      m.tier(0x934a24,.87,.1,.08,3.35);
      for (let j=-2;j<=2;j++) {
        const z = .55-.098*j*j;
        m.part(box, j%2 ? 0x117491 : ivory,0,2.51+j*.45,z,2.65-Math.abs(j)*.24,.49,.15,0,0,.45);
      }
      m.part(box,0xfe4824,.52,3.99,0,1.12,.38,.1);
    } else if (kind === 'thorn' || kind === 'bloom') {
      for (let i=0;i<4;i++) {
        const x = i ? Math.cos(i*2)*1.45 : 0, z = i ? Math.sin(i*2)*1.45 : 0;
        const r = i ? .61 : 1.49;
        m.tier(0xffdfb6,0,r*.42,r*.22,r*1.54,7,x,z);
        m.tier(0xffcc88,r*1.34,r*.53,r,.22*r,9,x,z);
        m.tier(i%2 ? 0xec344a : 0xea5a21,r*1.56,r,.48*r,.55*r,9,x,z);
        m.tier(ivory,r*2.11,.48*r,.18*r,.11*r,8,x,z);
        for (let j=0;j<6;j++) {
          const a = j*turn/6;
          m.part(gem,ivory,x+.74*r*Math.sin(a),1.88*r,z+.74*r*Math.cos(a),.14*r,.13*r,.14*r);
        }
      }
    } else if (kind==='lava' || kind==='frost') {
      const ice = kind==='frost';
      for (let i=0;i<8;i++) {
        const a = i*turn/7, x = i ? Math.cos(a)*1.44 : 0, z = i ? Math.sin(a)*1.44 : 0;
        const h = i ? .57 + (i%3)*.61 : 3.3;
        m.tier(ice ? 0x46aecf : 0x382539,0,.99,.8,h,6,x,z);
        m.tier(ice ? 0xbbffff : 0xff651a,h,.81,.78,.22,6,x,z);
        m.tier(ice ? 0xe5fcff : 0x512c35,h+.22,.8,ice ? .08 : .71,.53,6,x,z);
      }
    } else if (kind === 'sand') {
      for (let i=0;i<6;i++) m.tier(i===5 ? gold : 0xc97930,i*.7,4-i*.65,3.42-i*.65,.68,4);
      m.tier(0x955126,0,.33,.17,3,7,2,1.55);
      for (let i=0;i<9;i++) {
        const a = i*turn/9;
        m.part(leaf,i%2 ? 0x358652 : 0x64b441,2+Math.cos(a),3.1,1.55-Math.sin(a),1.34,.23,.45,a,.26);
      }
    } else if (kind==='storm') {
      for (let i=0;i<8;i++) {
        m.part(leaf,i%3 ? 0x898bd9 : 0xd5cdff,Math.sin(i*2)*2.6,i%2,Math.cos(i*2)*1.38,2,1.6,1.95,i,0,.67);
      }
    } else if (kind==='sun') {
      m.tier(0xf0cf90,0,1.29,.85,3.4);
      m.tier(0x3e53bb,3.4,1.2,0,1.55);
      for (let i=0;i<4;i++) {
        const a = i*Math.PI/2+.46;
        m.part(box,0x8c4921,Math.cos(a)*1.18,2.9+Math.sin(a)*1.18,1.25,2.47,.12,.16,0,a);
        m.part(box,ivory,Math.cos(a)*1.64,2.9+Math.sin(a)*1.64,1.29,1.62,.52,.12,0,a);
      }
      m.part(leaf,gold,0,2.9,1.5,.32,.32,.26);
    } else {
      const clock = kind==='time';
      m.tier(dark,0,2.52,2.52,.3,24);
      m.tier(clock ? gold : 0x858aff,.3,2.5,2.5,.18,24);
      m.tier(dark,.48,2.19,2.19,.05,24);
      for (let i=0;i<16;i++) {
        const a = i*turn/16;
        if (clock) m.part(box,0xe09238,Math.sin(a)*2.52,.22,Math.cos(a)*2.52,.6,.41,.63,a);
        m.part(gem,ivory,Math.sin(a)*1.88,.56,Math.cos(a)*1.88,.12,.11,.25,a);
      }
      if (!clock) {
        for (let j=0;j<3;j++) {
          const arc = new THREE.TorusGeometry(1.63,.064,5,24);
          m.part(arc,j ? gold : 0xa7faff,0,1,0,1,1,1,j*turn/3);
          const angle = j*turn/3;
          m.part(leaf,0xa6cfff,1.64*Math.sin(angle),1,1.64*Math.cos(angle),.26,.26,.26);
        }
        m.part(gem,0x84eaff,0,1,0,.81,1.47,.81);
        return;
      }
      m.part(box,gold,.76,.6,0,1.62,.1,.125);
      m.part(box,gold,0,.6,.55,.19,.12,1.19);
      m.part(leaf,0xeb5a27,0,.65,0,.42,.55,.42);
    }
  });
}

export function wallRelief(kind: RuneKind, style: PillarStyle): THREE.Mesh {
  const [stone, enamel, rim] = enamels[kind] ?? finishes[style];
  return model('Relief_' + kind, m => {
    m.part(box,stone,0,0,0,.94,.15,.96);
    m.part(box,enamel,0,.09,0,.89,.048,.78);
    m.part(gem,rim,0,.14,0,.32,.07,.31);
    for (const s of [-1,1]) {
      m.part(box,rim,s*.414,.112,0,.048,.085,.86);
      m.part(box,rim,0,.112,s*.38,.84,.088,.06);
    }
  });
}
