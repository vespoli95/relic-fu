import * as THREE from 'three';
import { ClassId } from '../config/types';
import { setUnityEuler } from '../core/visualFactory';
import { ClassDefinition } from './classCatalog';
import { CharacterGeometry } from './characterGeometry';

export interface RigExtras {
  capePivot?: THREE.Object3D;
  plumePivot?: THREE.Object3D;
  shieldPivot?: THREE.Object3D;
  swordPivot?: THREE.Object3D;
  cloakPivot?: THREE.Object3D;
  bowLimbTop?: THREE.Object3D;
  bowLimbBot?: THREE.Object3D;
  bowString?: THREE.Object3D;
  lowerString?: THREE.Object3D;
  soulLantern?: THREE.Object3D;
  scythePivot?: THREE.Object3D;
  handFlame?: THREE.Object3D;
  phoenixOrb?: THREE.Object3D;
  hatPivot?: THREE.Object3D;
  staffPivot?: THREE.Object3D;
  scarfLPivot?: THREE.Object3D;
  scarfRPivot?: THREE.Object3D;
  leftDagger?: THREE.Object3D;
  rightDagger?: THREE.Object3D;
}

export interface CharacterVisualRig {
  root: THREE.Group;
  groundRingGroup: THREE.Group | null;
  bodyPivot: THREE.Group;
  headPivot: THREE.Group;
  leftFoot: THREE.Object3D;
  rightFoot: THREE.Object3D;
  leftArm: THREE.Object3D;
  rightArm: THREE.Object3D;
  weaponMuzzle: THREE.Object3D;
  nockedArrow: THREE.Object3D | null;
  bodyRestPos: THREE.Vector3;
  headRestPos: THREE.Vector3;
  rightArmRestPos: THREE.Vector3;
  rightArmRestQuat: THREE.Quaternion;
  leftArmRestPos: THREE.Vector3;
  leftArmRestQuat: THREE.Quaternion;
  extras: RigExtras;
  bodyMeshes: THREE.Mesh[];
  outlineMeshes: THREE.Mesh[];
  outlineMaterial: THREE.MeshBasicMaterial | null;
  ringMaterials: THREE.Material[];
  instanceMaterials: THREE.MeshStandardMaterial[];
  originalColors: THREE.Color[];
}

const BODY_PIVOT_Y = 0.45;
const HEAD_PIVOT_Y = 1.44;
const sharedOuterRingGeo = new THREE.RingGeometry(0.75, 0.9, 32);
const sharedAccentRingGeo = new THREE.RingGeometry(0.55, 0.77, 32);

type XYZ = [number, number, number];
type Build = (g: CharacterGeometry) => void;
const parts = new Map<string, ReturnType<CharacterGeometry['finish']>>();
const ink = 0x101327, gold = 0xffb532, pale = 0xffeb93, steel = 0xb9d4ef;
const leather = 0x643628, bone = 0xffeabb, violet = 0xc56bff, cyan = 0x3cfdff;
const sides = [-1, 1] as const;

function pivot(parent: THREE.Object3D, name: string, pos: XYZ, rotation: XYZ = [0, 0, 0]) {
  const group = new THREE.Group();
  group.name = name;
  group.position.set(...pos);
  setUnityEuler(group, ...rotation);
  parent.add(group);
  return group;
}

export const ClassVisualBuilder = {
  buildCharacterMesh(
    parent: THREE.Object3D,
    classDef: ClassDefinition,
    includeBaseRing = true
  ): CharacterVisualRig {
    const id = classDef.id;
    const root = pivot(parent, `Visual_${ClassId[id]}`, [0, 0, 0]);
    const bodyMeshes: THREE.Mesh[] = [];
    const outlineMeshes: THREE.Mesh[] = [];
    const ringMaterials: THREE.Material[] = [];
    const extras: RigExtras = {};
    const outlineMaterial = includeBaseRing
      ? new THREE.MeshBasicMaterial({ color: 0x0a0d14, side: THREE.BackSide })
      : null;
    // Geometry is shared across lobby and match rigs. Hits and stealth affect only this fighter.
    const material = new THREE.MeshStandardMaterial({
      vertexColors: true, roughness: 0.69, metalness: 0.06,
      color: new THREE.Color(0.92, 0.92, 0.92),
    });
    const instanceMaterials = [material];
    function attach(parent: THREE.Object3D, name: string, build: Build) {
      const key = id + ':' + name;
      let data = parts.get(key);
      if (!data) {
        const g = new CharacterGeometry();
        build(g);
        data = g.finish();
        parts.set(key, data);
      }
      const mesh = new THREE.Mesh(data.surface, material);
      mesh.name = name;
      mesh.castShadow = mesh.receiveShadow = true;
      parent.add(mesh);
      bodyMeshes.push(mesh);
      if (outlineMaterial && data.outline) {
        const outline = new THREE.Mesh(data.outline, outlineMaterial);
        outline.name = name + '_Outline';
        mesh.add(outline);
        outlineMeshes.push(outline);
      }
      return mesh;
    }

    let groundRingGroup: THREE.Group | null = null;
    if (includeBaseRing) {
      groundRingGroup = new THREE.Group();
      groundRingGroup.name = 'GroundRingGroup';
      parent.add(groundRingGroup);

      const outerRimMat = new THREE.MeshBasicMaterial({
        color: 0x090b12,
        side: THREE.DoubleSide,
      });
      const outerRim = new THREE.Mesh(sharedOuterRingGeo, outerRimMat);
      outerRim.name = 'BaseRingRim';
      outerRim.position.set(0, 0.044, 0);
      outerRim.rotation.x = -Math.PI / 2;
      outerRim.castShadow = false;
      outerRim.receiveShadow = false;
      groundRingGroup.add(outerRim);

      const ac = classDef.accentColor;
      const accentRingMat = new THREE.MeshBasicMaterial({
        color: new THREE.Color(ac.r, ac.g, ac.b),
        side: THREE.DoubleSide,
      });
      const accentRing = new THREE.Mesh(sharedAccentRingGeo, accentRingMat);
      accentRing.name = 'BaseRing';
      accentRing.position.set(0, 0.048, 0);
      accentRing.rotation.x = -Math.PI / 2;
      accentRing.castShadow = false;
      accentRing.receiveShadow = false;
      groundRingGroup.add(accentRing);

      ringMaterials.push(outerRimMat, accentRingMat);
    }

    const knight = id === ClassId.Templar;
    const ranger = id === ClassId.Ranger;
    const necro = id === ClassId.Necromancer;
    const pyro = id === ClassId.Pyromancer;
    const cloth = knight ? 0x1959be : ranger ? 0x148359 : necro ? 0x62269d : pyro ? 0xd72e20 : 0x22449b;
    const trim = necro ? bone : id === ClassId.Shadowblade ? cyan : gold;
    const bodyPivot = pivot(root, 'BodyPivot', [0, BODY_PIVOT_Y, 0]);
    const headPivot = pivot(bodyPivot, 'HeadPivot', [0, HEAD_PIVOT_Y - BODY_PIVOT_Y, 0]);
    const leftArm = pivot(bodyPivot, 'LeftArmPivot', [-0.48, 0.61, 0.04]);
    const rightArm = pivot(bodyPivot, 'RightArmPivot', [0.48, 0.61, 0.04]);
    let nockedArrow: THREE.Object3D | null = null;
    let weaponMuzzle: THREE.Object3D;

    const boot = (x: number) => {
      const shoe = attach(root, 'Boot', g => {
        g.profile(ink, [[-0.15, 0.16, 0.22], [-0.08, 0.17, 0.23]], 8);
        g.profile(knight ? steel : ranger ? leather : 0x30304b,
          [[-0.09, 0.17, 0.22], [0.02, 0.17, 0.21], [0.09, 0.13, 0.14, 0, -0.04], [0.27, 0.14, 0.14, 0, -0.04]], 8);
        g.profile(trim, [[0.12, 0.15, 0.16, 0, -0.04], [0.17, 0.15, 0.16, 0, -0.04]], 8, 0);
      });
      shoe.position.set(x, 0.16, 0.04);
      return shoe;
    };
    const leftFoot = boot(-0.21), rightFoot = boot(0.21);
    attach(bodyPivot, 'Costume', g => costume(g, id, cloth, trim));
    attach(headPivot, 'Head', g => face(g, id, cloth));

    for (const side of sides) {
      const arm = side === 1 ? rightArm : leftArm;
      const hand: XYZ = ranger ? (side === -1 ? [0.08, 0, 0.54] : [-0.16, -0.06, 0.32])
        : [side * 0.045, -0.14, 0.32];
      attach(arm, side === 1 ? 'RightSleeve' : 'LeftSleeve', g => {
        const elbow: XYZ = [0, -0.16, 0.08];
        g.line(knight ? steel : cloth, [0, 0.04, -0.05], elbow, 0.133, 0.11, 0.032);
        g.line(knight ? 0x6584ab : ranger ? leather : 0x383251, elbow, hand, 0.13, 0.112, 0.032);
        if (!ranger) {
          g.line(trim, [hand[0] * 0.72, -0.149, 0.22], [hand[0], -0.14, 0.265], 0.124, 0.116);
        }
        g.line(trim, elbow, [hand[0] * 0.23, -0.155, hand[2] * 0.23 + 0.062], 0.137, 0.127);
        g.oval(knight ? steel : 0x352737, ...hand, 0.11, 0.115, 0.112, 0.03);
      });
    }

    if (knight || ranger) {
      const cape = pivot(bodyPivot, 'Cape', [0, 0.73, ranger ? -0.22 : -0.26], [14, 0, 0]);
      attach(cape, 'Mantle', g => {
        g.profile(cloth, [[-0.88, 0.53, 0.09, 0, -0.11], [-0.4, 0.45, 0.08, 0, -0.08], [0, 0.32, 0.11]], 8);
        g.profile(gold, [[-0.91, 0.54, 0.1, 0, -0.11], [-0.85, 0.54, 0.1, 0, -0.11]], 8, 0);
        g.jewel(ranger ? 0x9eff72 : pale, 0, -0.54, -0.18, 0.12, 0.23, 0.024);
      });
      if (knight) extras.capePivot = cape;
      else extras.cloakPivot = cape;
    }

    if (knight) {
      extras.plumePivot = pivot(headPivot, 'Plume', [0, 0.36, 0.02], [-16, 0, 0]);
      attach(extras.plumePivot, 'Plume', g => {
        g.profile(0x2363e1, [[-0.025, 0.065, 0.07], [0.115, 0.124, 0.19, 0, -0.07],
          [0.24, 0.082, 0.28, 0, -0.16], [0.31, 0.025, 0.09, 0, -0.21]], 8);
        g.line(gold, [0, 0.22, -0.29], [0, 0.045, -0.57], 0.111, 0.012);
      });
      setUnityEuler(leftArm, 14, 18, 0);
      extras.shieldPivot = pivot(leftArm, 'KiteShield', [-0.08, -0.16, 0.36]);
      attach(extras.shieldPivot, 'Shield', shield);
      setUnityEuler(rightArm, 24, -10, 0);
      const sword = pivot(rightArm, 'RadiantGreatsword', [0.06, -0.14, 0.36], [52, 0, 0]);
      extras.swordPivot = sword;
      attach(sword, 'Sunblade', g => blade(g, false));
      weaponMuzzle = pivot(sword, 'SwordTip', [0, 1.2, 0]);
    } else if (ranger) {
      leftArm.position.set(-0.36, 0.59, 0.16);
      rightArm.position.set(0.34, 0.57, 0.1);
      setUnityEuler(leftArm, 0, 12, 0);
      setUnityEuler(rightArm, 0, -24, 0);
      const bow = pivot(leftArm, 'RecurveLongbow', [0.08, 0, 0.56]);
      attach(bow, 'Grip', g => g.line(leather, [0, -0.15, 0], [0, 0.15, 0], 0.069));
      for (const s of sides) {
        const limb = pivot(bow, 'Limb', [0, s * 0.12, 0], [-22 * s, 0, 0]);
        if (s > 0) extras.bowLimbTop = limb;
        else extras.bowLimbBot = limb;
        attach(limb, 'Yew' + s, g => {
          g.line(gold, [0, 0, 0], [0, s * 0.14, 0.045], 0.071, 0.059, 0.019);
          g.line(0x9e5323, [0, s * 0.14, 0.045], [0, s * 0.46, -0.035], 0.061, 0.034, 0.019);
          g.line(0xabff64, [0, s * 0.44, -0.035], [0, s * 0.61, 0.026], 0.046, 0.01);
          g.jewel(gold, 0, s * 0.55, 0, 0.046, 0.066, 0.052);
        });
      }
      const string = (g: CharacterGeometry) => g.line(bone, [0, 0, 0], [0, 1, 0], 0.009);
      extras.bowString = attach(bow, 'BowString', string);
      extras.lowerString = attach(bow, 'BowString', string);
      nockedArrow = pivot(bow, 'NockedArrow', [0.06, 0.02, 0.05]);
      attach(nockedArrow, 'Arrow', g => {
        g.line(leather, [0, 0, -0.43], [0, 0, 0.46], 0.021);
        g.jewel(0xbaff6a, 0, 0, 0.46, 0.08, 0.05, 0.14, 2);
        g.jewel(gold, 0, 0, -0.37, 0.065, 0.045, 0.11);
      });
      weaponMuzzle = pivot(bow, 'BowMuzzle', [0.06, 0.02, 0.45]);
    } else if (necro) {
      extras.soulLantern = attach(bodyPivot, 'SoulLantern', g => {
        g.jewel(0xe782ff, 0, 0, 0, 0.52, 0.77, 0.52, 3);
        for (const s of sides) {
          g.line(ink, [0, s * 0.74, 0], [0, s * 0.43, 0], 0.14, 0.41);
          g.jewel(bone, s * 0.43, 0, 0, 0.091, 0.48, 0.1);
        }
      });
      extras.soulLantern.position.set(-0.62, 1.03, 0.18);
      extras.soulLantern.scale.setScalar(0.24);
      setUnityEuler(rightArm, 16, -6, 0);
      const scythe = pivot(rightArm, 'BoneReaperScythe', [0.1, -0.04, 0.36], [24, 0, 0]);
      extras.scythePivot = scythe;
      attach(scythe, 'Reaper', g => {
        g.line(ink, [0, -0.81, 0], [0, 1.32, 0], 0.049, 0.056, 0.024);
        for (const y of [-0.78, 0.18, 0.9, 1.08]) g.line(gold, [0, y, 0], [0, y + 0.075, 0], 0.067);
        g.panel(bone, [[0.13, 1.39], [-0.23, 1.39], [-0.55, 1.24], [-0.78, 0.98],
          [-0.86, 0.68], [-0.62, 0.94], [-0.32, 1.08], [0.08, 1.14]], 0.03, 0.078, 0.04);
        g.panel(violet, [[-0.86, 0.68], [-0.59, 1.02], [-0.31, 1.16], [0, 1.19],
          [0, 1.12], [-0.32, 1.05], [-0.62, 0.91]], 0.035, 0.088, 0, 2.1);
        g.jewel(ink, 0, 1.27, 0.075, 0.18, 0.23, 0.085);
        g.jewel(violet, 0, 1.27, 0.14, 0.104, 0.15, 0.062, 2);
      }).rotation.set(0, -0.7, -0.27, 'ZXY');
      weaponMuzzle = pivot(scythe, 'ScytheMuzzle', [0, 1.24, 0.35]);
    } else if (pyro) {
      extras.hatPivot = pivot(headPivot, 'WitchHatPivot', [0, 0.22, 0]);
      attach(extras.hatPivot, 'EmberHat', hat);
      setUnityEuler(leftArm, 20, 12, 0);
      extras.handFlame = attach(leftArm, 'HandFlame', fire);
      extras.handFlame.position.set(0, -0.1, 0.42);
      extras.handFlame.scale.setScalar(0.2);
      setUnityEuler(rightArm, 18, -6, 0);
      const staff = pivot(rightArm, 'PhoenixFlameStaff', [0.1, -0.04, 0.36], [22, 0, 0]);
      extras.staffPivot = staff;
      attach(staff, 'Phoenix', g => {
        g.line(0x592430, [0, -0.8, 0], [0, 1.13, 0], 0.046, 0.056, 0.02);
        for (const y of [-0.8, 0.19, 0.88]) g.line(gold, [0, y, 0], [0, y + 0.11, 0], 0.061, 0.071);
        for (const s of sides) {
          g.panel(gold, [[0, 0.94], [s * 0.2, 1.11], [s * 0.29, 1.42], [s * 0.16, 1.27],
            [s * 0.12, 1.16], [0, 1.12]], 0, 0.094, 0.02);
        }
        g.jewel(0xff3c14, 0, 1.04, 0.061, 0.081, 0.11, 0.05, 2);
      });
      extras.phoenixOrb = attach(staff, 'PhoenixOrb', fire);
      extras.phoenixOrb.position.y = 1.32;
      extras.phoenixOrb.scale.setScalar(0.34);
      weaponMuzzle = pivot(staff, 'StaffMuzzle', [0, 1.32, 0.28]);
    } else {
      for (const s of sides) {
        const tail = pivot(bodyPivot, 'ScarfTail', [s * 0.14, s < 0 ? 0.71 : 0.67, -0.18],
          [s < 0 ? -22 : -28, s < 0 ? -12 : 14, 0]);
        attach(tail, 'Silk' + s, g => {
          const end: XYZ = [s * 0.34, 0.06, s < 0 ? -0.92 : -0.76];
          g.line(s < 0 ? cyan : 0x368cfa, [0, 0, 0], [s * 0.17, 0, -0.46], 0.105, 0.085, 0.024);
          g.line(s < 0 ? cyan : 0x368cfa, [s * 0.17, 0, -0.46], end, 0.09, 0.001);
        });
        const arm = s < 0 ? leftArm : rightArm;
        setUnityEuler(arm, 26, -16 * s, 0);
        const dagger = pivot(arm, 'MoonsteelDagger', [0.04 * s, -0.1, 0.36], [68, 12 * s, 0]);
        attach(dagger, 'Dagger', g => blade(g, true));
        if (s < 0) {
          extras.scarfLPivot = tail;
          extras.leftDagger = dagger;
        } else {
          extras.scarfRPivot = tail;
          extras.rightDagger = dagger;
        }
      }
      weaponMuzzle = pivot(bodyPivot, 'DaggerStrikePoint', [0, 0.5, 0.85]);
    }

    const originalColors = instanceMaterials.map((m) => m.color.clone());

    return {
      root,
      groundRingGroup,
      bodyPivot,
      headPivot,
      leftFoot,
      rightFoot,
      leftArm,
      rightArm,
      weaponMuzzle,
      nockedArrow,
      bodyRestPos: bodyPivot.position.clone(),
      headRestPos: headPivot.position.clone(),
      rightArmRestPos: rightArm.position.clone(),
      rightArmRestQuat: rightArm.quaternion.clone(),
      leftArmRestPos: leftArm.position.clone(),
      leftArmRestQuat: leftArm.quaternion.clone(),
      extras,
      bodyMeshes,
      outlineMeshes,
      outlineMaterial,
      ringMaterials,
      instanceMaterials,
      originalColors,
    };
  },
};

function shield(g: CharacterGeometry): void {
  const plate = (color: number, r: number, z: number) => {
    g.panel(color, [[0, r * 0.95], [-r, r * 0.66], [-r * 0.83, -r * 0.48], [0, -r * 1.3],
      [r * 0.83, -r * 0.48], [r, r * 0.66]], z, 0.069, z === 0 ? 0.04 : 0);
  };
  plate(gold, 0.37, 0);
  plate(0x143b96, 0.309, 0.042);
  g.panel(pale, [[-0.046, 0.22], [0.046, 0.22], [0.046, 0.086], [0.188, 0.086],
    [0.188, 0.005], [0.046, 0.005], [0, -0.31], [-0.046, 0.005], [-0.188, 0.005],
    [-0.188, 0.086], [-0.046, 0.086]], 0.083);
  g.jewel(gold, 0, 0.05, 0.11, 0.072, 0.096, 0.04);
}

function blade(g: CharacterGeometry, short: boolean): void {
  const h = short ? 0.69 : 1.31, w = short ? 0.088 : 0.123;
  const edge = short ? cyan : pale, guard = short ? 0x45538c : gold;
  g.line(leather, [0, -h * 0.28, 0], [0, 0, 0], 0.052);
  g.jewel(guard, 0, -h * 0.28, 0, 0.083, 0.1, 0.083);
  g.panel(steel, [[-w, 0], [-w, 0.68 * h], [0, h], [w, 0.68 * h], [w, 0]], 0, 0.072, 0.033);
  g.jewel(edge, 0, 0.49 * h, 0, w * 0.6, 0.49 * h, 0.105, 1.9);
  for (const s of sides) g.line(guard, [0, 0, 0], [s * w * 2.3, 0.1, 0], 0.072, 0.038);
  g.jewel(edge, 0, 0.024, 0, w, 0.14, 0.115, 1.55);
}

function fire(g: CharacterGeometry): void {
  g.profile(0xff5311, [[-0.5, 0.15, 0.15], [-0.12, 0.51, 0.51], [0.32, 0.37, 0.37, 0.09],
    [0.9, 0.01, 0.01, -0.16]], 7, 0, 1.8);
  for (const s of sides) {
    g.jewel(pale, 0, -0.072, s * 0.44, 0.296, 0.42, 0.144, 2.4);
    g.jewel(0xff9719, s * 0.343, 0.064, 0, 0.208, 0.512, 0.27, 2);
  }
}

function hat(g: CharacterGeometry): void {
  g.profile(0x5d1926, [[-0.03, 0.59, 0.5], [0.026, 0.63, 0.55], [0.089, 0.36, 0.34]], 14);
  g.profile(gold, [[0.012, 0.64, 0.555], [0.047, 0.62, 0.54]], 14, 0);
  g.profile(0xe83818, [[0.055, 0.38, 0.35], [0.31, 0.255, 0.24, -0.055, -0.04],
    [0.5, 0.16, 0.14, -0.13, -0.14], [0.63, 0.086, 0.075, -0.25, -0.18],
    [0.67, 0.006, 0.006, -0.44, -0.2]], 10);
  g.profile(ink, [[0.071, 0.397, 0.37], [0.19, 0.336, 0.31, -0.028, -0.02]], 10, 0);
  g.jewel(gold, -0.02, 0.164, 0.32, 0.12, 0.14, 0.063);
  g.jewel(0xff4117, -0.02, 0.166, 0.37, 0.068, 0.086, 0.035, 2);
  g.jewel(pale, -0.43, 0.6, -0.2, 0.052, 0.098, 0.055, 1.7);
}

// Body coordinates are local to the waist pivot, 0.45 above the floor.
function costume(g: CharacterGeometry, id: ClassId, cloth: number, trim: number): void {
  const knight = id === ClassId.Templar, ranger = id === ClassId.Ranger;
  const necro = id === ClassId.Necromancer, pyro = id === ClassId.Pyromancer;
  const shadow = id === ClassId.Shadowblade;
  const robe = necro || pyro;
  g.profile(knight ? steel : ranger ? leather : cloth,
    [[-0.14, 0.38, 0.27], [0.14, 0.315, 0.235], [0.56, knight ? 0.455 : 0.395, 0.295],
      [0.72, 0.37, 0.24], [0.84, 0.22, 0.19]]);
  if (robe) {
    g.profile(necro ? 0x291742 : 0x9e1e22, [[-0.37, 0.53, 0.46], [-0.21, 0.48, 0.42], [0.27, 0.306, 0.24]], 12);
    g.profile(trim, [[-0.35, 0.536, 0.47], [-0.296, 0.517, 0.46]], 12, 0);
    for (let j = 0; j < 8; j++) {
      const a = j * Math.PI / 4;
      g.line(cloth, [0.29 * Math.sin(a), 0.18, 0.22 * Math.cos(a)],
        [0.48 * Math.sin(a), -0.28, 0.41 * Math.cos(a)], 0.077, 0.024);
    }
  }
  if (knight) {
    g.panel(cloth, [[-0.21, 0.68], [0.21, 0.68], [0.18, -0.14], [0, -0.24], [-0.18, -0.14]], 0.286);
    g.line(gold, [0, 0.23, 0.32], [0, 0.62, 0.32], 0.04);
    g.line(gold, [-0.14, 0.5, 0.32], [0.14, 0.5, 0.32], 0.04);
  } else if (necro) {
    for (let i = 0; i < 3; i++) {
      const y = 0.33 + i * 0.125;
      for (const s of sides) g.line(bone, [0, y, 0.29], [s * (0.19 + i * 0.034), y + 0.08, 0.204], 0.032, 0.042);
    }
  } else {
    for (const s of sides) {
      if (ranger && s === -1) continue;
      g.line(shadow ? ink : leather, [s * 0.28, 0.69, 0.178], [-s * 0.21, 0.14, 0.294], 0.062);
    }
  }
  g.profile(ink, [[0.034, 0.4, 0.327], [0.184, 0.386, 0.31]], 10, 0);
  g.jewel(trim, 0, 0.109, 0.324, 0.143, 0.116, 0.053);
  g.jewel(cloth, 0, 0.109, 0.363, 0.075, 0.059, 0.035);
  for (const s of sides) {
    const x = s * 0.45;
    const shoulder = knight ? steel : necro ? bone : shadow ? 0x23315c : cloth;
    const width = knight ? 0.283 : 0.217;
    g.profile(shoulder, [[0.55, width, 0.22, x], [0.71, width * 0.93, 0.21, x],
      [0.83, width * 0.54, 0.145, x * 0.91]], 8);
    g.profile(trim, [[0.555, width + 0.016, 0.237, x], [0.622, width + 0.01, 0.23, x]], 8, 0);
    if (necro) g.line(bone, [x, 0.754, 0], [s * 0.59, 1.04, -0.09], 0.105, 0.005);
    if (knight) g.jewel(gold, x, 0.751, 0.146, 0.097, 0.091, 0.088);
  }
  if (ranger) {
    g.line(leather, [-0.02, 0.11, -0.35], [0.395, 0.954, -0.34], 0.122, 0.165, 0.038);
    g.line(gold, [0.365, 0.889, -0.34], [0.401, 0.96, -0.34], 0.178);
    for (const s of [-1, 0, 1]) {
      const x = 0.53 + s * 0.119;
      g.line(leather, [0.4 + s * 0.094, 0.94, -0.34], [x, 1.25, -0.34], 0.021);
      g.jewel(s ? pale : 0x83fd66, x, 1.23, -0.34, 0.061, 0.128, 0.043);
    }
  }
  g.profile(shadow ? 0x1664af : cloth, [[0.638, 0.405, 0.319], [0.74, 0.438, 0.346],
    [0.85, 0.333, 0.264]], 10, 0.031);
  g.jewel(trim, 0, 0.72, 0.33, 0.094, 0.115, 0.053, 1.4);
}

// Head origin follows the animator's neck joint (1.44 above the floor).
function face(g: CharacterGeometry, id: ClassId, cloth: number): void {
  if (id === ClassId.Templar) {
    g.profile(0x99b6da, [[-0.21, 0.215, 0.241], [-0.1, 0.32, 0.297], [0.22, 0.358, 0.351],
      [0.33, 0.265, 0.26], [0.385, 0.122, 0.135]], 10);
    g.profile(gold, [[0.185, 0.377, 0.364], [0.263, 0.349, 0.338]], 10, 0);
    g.panel(ink, [[-0.286, 0.165], [0.286, 0.165], [0.25, 0.014], [0, -0.047], [-0.25, 0.014]], 0.327, 0.049);
    for (const s of sides) {
      g.panel(pale, [[s * 0.057, 0.09], [s * 0.217, 0.128], [s * 0.187, 0.063],
        [s * 0.061, 0.037]], 0.361, 0.02, 0, 2);
      g.line(gold, [s * 0.293, 0.167, 0.344], [0, 0.124, 0.353], 0.035);
      g.jewel(steel, s * 0.256, -0.027, 0.238, 0.098, 0.176, 0.084);
      g.jewel(gold, s * 0.334, 0.239, -0.035, 0.081, 0.155, 0.107);
    }
    g.jewel(gold, 0, 0.093, 0.367, 0.064, 0.28, 0.058);
    g.jewel(cloth, 0, 0.228, 0.363, 0.064, 0.08, 0.05);
    return;
  }

  const necro = id === ClassId.Necromancer, shadow = id === ClassId.Shadowblade;
  const pyro = id === ClassId.Pyromancer;
  if (necro || shadow) {
    const hood = necro ? 0x331853 : 0x162140;
    g.profile(hood, [[-0.202, 0.317, 0.29, 0, -0.03], [0.06, 0.395, 0.38, 0, -0.04],
      [0.259, 0.325, 0.32, 0, -0.057], [0.372, 0.175, 0.228, 0, -0.121],
      [0.406, 0.048, 0.06, 0, -0.266]], 12);
    g.oval(ink, 0, 0.009, 0.21, 0.322, 0.277, 0.17);
    for (const s of sides) {
      const edge = shadow ? 0x3984d9 : violet;
      g.line(edge, [s * 0.291, 0.079, 0.296], [0, 0.295, 0.29], 0.027, 0.047);
      if (necro) {
        g.line(bone, [s * 0.26, 0.193, 0], [s * 0.412, 0.341, -0.04], 0.101, 0.062, 0.024);
        g.line(bone, [s * 0.412, 0.33, -0.04], [s * 0.386, 0.525, -0.105], 0.064, 0.003);
      }
      if (shadow) g.line(0x2967c2, [s * 0.29, 0.11, 0.13], [0, 0.396, -0.216], 0.036, 0.019);
    }
  }
  if (shadow) {
    for (const s of sides) {
      g.panel(cyan, [[s * 0.043, 0.042], [s * 0.228, 0.113], [s * 0.172, 0.018], [s * 0.068, -0.007]], 0.381, 0.023, 0, 2.6);
      g.line(0x2866ad, [0, -0.054, 0.38], [s * 0.262, -0.111, 0.261], 0.048, 0.085);
    }
    g.jewel(cyan, 0, 0.253, 0.314, 0.058, 0.092, 0.043, 2);
    g.jewel(0x3977da, 0, 0.353, -0.072, 0.11, 0.055, 0.22);
    g.jewel(cyan, 0, 0.395, -0.088, 0.055, 0.018, 0.129, 1.8);
  } else if (necro) {
    g.oval(bone, 0, 0.048, 0.314, 0.238, 0.203, 0.137);
    g.panel(bone, [[-0.148, 0], [0.148, 0], [0.126, -0.167], [-0.126, -0.167]], 0.386, 0.047);
    g.jewel(ink, 0, -0.048, 0.431, 0.029, 0.047, 0.022);
    for (const s of sides) {
      g.oval(ink, s * 0.102, 0.055, 0.422, 0.094, 0.082, 0.044);
      g.jewel(violet, s * 0.1, 0.055, 0.465, 0.049, 0.059, 0.024, 3.4);
      g.line(ink, [s * 0.049, -0.17, 0.411], [s * 0.049, -0.109, 0.411], 0.013);
    }
  } else {
    const hair = pyro ? 0xe24a16 : 0x302237;
    if (pyro) {
      g.oval(hair, 0, -0.01, -0.081, 0.347, 0.327, 0.299, 0.044);
    } else {
      // Swept hair, a wrapped brow and a high knot visible from the arena camera.
      g.profile(hair, [[-0.17, 0.26, 0.24, 0, -0.075], [0.13, 0.37, 0.353],
        [0.286, 0.318, 0.29, 0, -0.038], [0.381, 0.156, 0.155, 0, -0.106]], 12);
      g.profile(cloth, [[0.14, 0.38, 0.374], [0.232, 0.358, 0.351]], 12, 0);
      g.jewel(gold, 0, 0.187, 0.37, 0.078, 0.081, 0.035);
      g.line(gold, [0, 0.34, -0.103], [0, 0.422, -0.137], 0.173, 0.163);
      g.oval(hair, 0, 0.49, -0.164, 0.213, 0.155, 0.19, 0.035);
    }
    const z = pyro ? 0.02 : 0.125;
    g.oval(pyro ? 0xffbd85 : 0xc87950, 0, -0.004, z, 0.274, 0.251, 0.261, 0.024);
    const front = z + 0.249;
    for (const s of sides) {
      g.oval(ink, s * 0.107, 0.002, front, 0.041, 0.071, 0.028);
      g.oval(0xffffff, s * 0.107 - 0.008, 0.028, front + 0.026, 0.014, 0.017, 0.01);
      g.line(hair, [s * 0.051, 0.092, front], [s * 0.171, 0.126, front - 0.026], 0.018, 0.027);
      g.jewel(hair, s * 0.233, 0.032, z + 0.109, 0.085, 0.204, 0.076);
      if (!pyro) g.line(cloth, [s * 0.116, -0.101, 0.335], [s * 0.201, -0.067, 0.29], 0.015, 0.025);
      if (pyro) g.jewel(0xff8829, s * 0.301, -0.078, 0.029, 0.083, 0.26, 0.097);
    }
    g.line(0x842f27, [-0.042, -0.096, front - 0.012], [0.047, -0.087, front - 0.012], 0.012);
  }
}
