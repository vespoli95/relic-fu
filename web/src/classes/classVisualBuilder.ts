import * as THREE from 'three';
import { patina } from '../core/weathering';
import { ClassId } from '../config/types';
import { setUnityEuler } from '../core/visualFactory';
import { ClassDefinition } from './classCatalog';
import { CharacterGeometry } from './characterGeometry';

export interface RigExtras {
  frostCrystal?: THREE.Object3D;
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
const ink = 0x101327, gold = 0xe2a54c, pale = 0xffe1a1, steel = 0xb5bbc0;
const leather = 0x784327, bone = 0xffeabb, violet = 0xc56bff, cyan = 0x3cfdff;
const ivory = 0xfff2cb, scarlet = 0xc62229, garnet = 0x961c34;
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
      vertexColors: true, roughness: 0.66, metalness: 0.14, map: patina,
      // Offset the darker arena lighting so fighters stand out from the floor.
      color: new THREE.Color(2.6, 2.65, 2.75).multiplyScalar(includeBaseRing ? 1.38 : 1),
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
    const warlord = id === ClassId.Warlord;
    const witch = id === ClassId.Witch;
    const priest = id === ClassId.Priest;
    const cloth = warlord ? 0xb93a0e : witch ? 0x214e79 : priest ? ivory : knight ? 0x2c4e86 : ranger ? 0x417441 : necro ? 0x673c82 : pyro ? 0xb12f1b : 0x203554;
    const trim = witch ? 0xb7ffff : necro ? bone : gold;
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
        g.line(knight ? 0x6584ab : ranger || id === ClassId.Bandit ? leather : priest ? garnet : 0x383251, elbow, hand, 0.13, 0.112, 0.032);
        if (!ranger) {
          g.line(trim, [hand[0] * 0.72, -0.149, 0.22], [hand[0], -0.14, 0.265], 0.124, 0.116);
        }
        g.line(trim, elbow, [hand[0] * 0.23, -0.155, hand[2] * 0.23 + 0.062], 0.137, 0.127);
        g.oval(knight ? steel : 0x352737, ...hand, 0.11, 0.115, 0.112, 0.03);
      });
    }

    if (knight || ranger || warlord || witch) {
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
    } else if (witch) {
      extras.hatPivot = pivot(headPivot, 'MidnightHat', [0, .18, 0]);
      attach(extras.hatPivot, 'FrostHat', frostHat);
      setUnityEuler(leftArm, -4, -8, 0);
      extras.frostCrystal = attach(leftArm, 'FrostCrystal', g => {
        g.jewel(0x16c4ff, 0, 0, 0, .142, .213, .142, 1.8);
        for (const s of sides) g.jewel(0xdcffff, 0, 0, s * .114, .055, .161, .04, 2);
      });
      extras.frostCrystal.position.set(-.05, .17, .34);
      setUnityEuler(rightArm, 5, 6, -8);
      const staff = pivot(rightArm, 'CrescentStaff', [.05, -.14, .32], [4, 0, -5]);
      attach(staff, 'Moon', g => {
        g.line(ink, [0, -.73, 0], [0, .83, 0], .052, .062, .022);
        for (const y of [-.73, -.21, .15, .62]) g.line(gold, [0, y, 0], [0, y + .08, 0], .074);
        g.panel(gold, [[0, .7], [-.19, .8], [-.28, 1.02], [-.2, 1.22], [-.05, 1.32],
          [-.13, 1.06], [0, .91], [.15, .95], [.3, 1.13], [.24, .86]], 0, .12, .03);
        g.jewel(cyan, .06, 1.13, 0, .09, .215, .09, 2.3);
        g.jewel(0xffffff, .06, 1.13, .03, .161, .044, .046, 2);
        g.jewel(cyan, 0, .78, .062, .072, .102, .043, 1.8);
      });
      weaponMuzzle = pivot(bodyPivot, 'SpellOrigin', [0, .51, .68]);
    } else if (warlord) {
      setUnityEuler(rightArm, 8, 8, -8);
      const weapon = pivot(rightArm, 'BasaltMaul', [.05,-.14,.32], [8,0,-6]);
      attach(weapon, 'Relic', g => {
        g.line(ink,[0,-.65,0],[0,1,0],.064,.061,.025);
        for (const y of [-.64,-.23,.19,.69]) g.line(trim,[0,y,0],[0,y+.09,0],.081);
        g.profile(0x352f3c,[[.58,.35,.23],[.69,.49,.29],[1.02,.49,.29],[1.13,.35,.23]],8);
        for (const s of sides) {
          g.line(gold,[s*.26,.86,0],[s*.35,.86,0],.345);
          g.line(steel,[s*.37,.86,0],[s*.52,.86,0],.31,.285,.03);
        }
        g.jewel(gold,0,.85,.28,.23,.24,.075);
        g.jewel(0xff4409,0,.85,.35,.128,.16,.052,2);
      });
      weaponMuzzle = pivot(bodyPivot, 'StrikeOrigin', [0,.51,.68]);
    } else if (priest) {
      const book = pivot(leftArm, 'PrayerBook', [-.06, -.12, .42], [-9, -12, 8]);
      attach(book, 'Scripture', g => {
        for (const z of [-.09, .09]) {
          g.panel(garnet, [[-.2, -.26], [.2, -.26], [.2, .26], [-.2, .26]], z, .05, .028);
        }
        g.panel(bone, [[-.18, -.24], [.18, -.24], [.18, .24], [-.18, .24]], 0, .15);
        g.line(gold, [-.18, -.26, .1], [-.18, .26, .1], .026);
        cross(g, 0, .035, .123, .11);
      });
      setUnityEuler(rightArm, 8, 6, -12);
      const mace = pivot(rightArm, 'SunburstMace', [.05, -.14, .32], [5, 0, -4]);
      attach(mace, 'Sunburst', g => {
        g.line(garnet, [0, -.28, 0], [0, .73, 0], .058, .072, .022);
        for (const y of [-.29, .12, .49]) g.line(gold, [0, y, 0], [0, y + .09, 0], .087);
        g.oval(gold, 0, .79, 0, .23, .23, .2, .03);
        for (let i = 0; i < 8; i++) {
          const a = i * Math.PI / 4, x = Math.sin(a), y = Math.cos(a);
          g.line(gold, [.16*x, .79+.16*y, 0], [.35*x, .79+.35*y, 0], .105, .013, .018);
        }
        g.jewel(ivory, 0, .79, .17, .16, .17, .095, 2);
        g.jewel(0xff9900, 0, .79, .24, .079, .104, .035, 1.7);
      });
      weaponMuzzle = pivot(bodyPivot, 'VolleyOrigin', [0, .54, .64]);
    } else {
      for (const s of sides) {
        const tail = pivot(bodyPivot, 'ScarfTail', [s * 0.14, s < 0 ? 0.71 : 0.67, -0.18],
          [s < 0 ? -22 : -28, s < 0 ? -12 : 14, 0]);
        attach(tail, 'Scarf' + s, g => {
          const end: XYZ = [s * 0.34, 0.06, s < 0 ? -0.92 : -0.76];
          g.line(s < 0 ? scarlet : garnet, [0, 0, 0], [s * 0.17, 0, -0.46], 0.105, 0.085, 0.024);
          g.line(s < 0 ? scarlet : garnet, [s * 0.17, 0, -0.46], end, 0.09, 0.001);
        });
        const arm = s < 0 ? leftArm : rightArm;
        setUnityEuler(arm, 26, -16 * s, 0);
        const dagger = pivot(arm, 'SteelDagger', [0.04 * s, -0.1, 0.36], [68, 12 * s, 0]);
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
  plate(0x253d65, 0.309, 0.042);
  for (const side of sides) {
    for (const [x, y] of [[0.29, 0.19], [0.245, -0.13], [0.115, -0.3]]) {
      g.oval(ink, side * x, y, 0.07, 0.027, 0.027, 0.015);
      g.jewel(gold, side * x, y, 0.087, 0.023, 0.023, 0.014);
    }
  }
  g.panel(pale, [[-0.046, 0.22], [0.046, 0.22], [0.046, 0.086], [0.188, 0.086],
    [0.188, 0.005], [0.046, 0.005], [0, -0.31], [-0.046, 0.005], [-0.188, 0.005],
    [-0.188, 0.086], [-0.046, 0.086]], 0.083);
  g.jewel(gold, 0, 0.05, 0.11, 0.072, 0.096, 0.04);
}

function blade(g: CharacterGeometry, short: boolean): void {
  const h = short ? 0.69 : 1.31, w = short ? 0.088 : 0.123;
  const edge = short ? 0x96dbef : pale, guard = gold;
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

function cross(g: CharacterGeometry, x: number, y: number, z: number, size: number): void {
  g.line(gold, [x, y - size * 1.55, z], [x, y + size, z], size * .28);
  g.line(gold, [x - size, y, z], [x + size, y, z], size * .28);
}

function frostHat(g: CharacterGeometry): void {
  // An upturned brim, long crooked crown and a tiny star hanging from the tip.
  g.profile(ink, [[-.055, .43, .41], [.028, .747, .62], [.07, .74, .6], [.12, .4, .37]], 14);
  g.profile(0x4adce4, [[.024, .758, .63], [.05, .757, .622]], 14, 0);
  g.profile(0x22204b, [[.075, .43, .39], [.36, .3, .28], [.61, .213, .19, .085],
    [.77, .14, .13, .012], [.86, .102, .09, -.16], [.89, .015, .023, -.41]], 10);
  g.profile(0x1682a1, [[.092, .433, .395], [.221, .385, .352]], 12, 0);
  g.jewel(gold, 0, .194, .38, .139, .149, .042);
  g.jewel(cyan, 0, .193, .414, .074, .098, .034, 1.8);
  g.line(gold, [-.38, .89, 0], [-.38, .72, 0], .013);
  g.jewel(gold, -.38, .65, 0, .078, .123, .052);
  g.jewel(pale, -.38, .65, 0, .116, .036, .041);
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
  const bandit = id === ClassId.Bandit, priest = id === ClassId.Priest;
  const robe = necro || pyro || priest || id === ClassId.Witch;
  g.profile(knight ? steel : ranger ? leather : cloth,
    [[-0.14, 0.38, 0.27], [0.14, 0.315, 0.235], [0.56, knight ? 0.455 : 0.395, 0.295],
      [0.72, 0.37, 0.24], [0.84, 0.22, 0.19]]);
  if (robe) {
    g.profile(necro ? 0x291742 : pyro ? 0x9e1e22 : priest ? 0xd6bb88 : 0x1a3967, [[-0.37, 0.53, 0.46], [-0.21, 0.48, 0.42], [0.27, 0.306, 0.24]], 12);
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
  } else if (priest) {
    for (const s of sides) {
      const x = s * .19;
      g.line(garnet, [x, .7, .245], [x, .16, .25], .086);
      g.line(garnet, [x, .16, .25], [x, -.29, .425], .086, .101);
      g.line(gold, [x, -.28, .43], [x, -.235, .411], .108);
    }
  } else {
    for (const s of sides) {
      if (ranger && s === -1) continue;
      g.line(bandit ? 0x4d2920 : leather, [s * 0.28, 0.69, 0.178], [-s * 0.21, 0.14, 0.294], 0.062);
    }
  }
  g.profile(ink, [[0.034, 0.4, 0.327], [0.184, 0.386, 0.31]], 10, 0);
  g.jewel(trim, 0, 0.109, 0.324, 0.143, 0.116, 0.053);
  g.jewel(cloth, 0, 0.109, 0.363, 0.075, 0.059, 0.035);
  for (const s of sides) {
    // Leather belt with brass studs.
    g.line(leather, [s * 0.1, 0.1, 0.321], [s * 0.3, 0.1, 0.22], 0.06);
    for (let i = 0; i < 3; i++) {
      g.jewel(gold, s * (0.137 + i * 0.06), 0.1, 0.36 - 0.03 * i, 0.019, 0.019, 0.017);
    }
    const x = s * 0.45;
    const shoulder = knight ? steel : necro ? bone : bandit ? leather : priest ? garnet : cloth;
    const width = knight || id === ClassId.Warlord ? .283 : .217;
    if (id === ClassId.Warlord) {
      g.line(steel,[x,.7,0],[s*.63,.87,0],.21,.13);
      g.line(bone,[s*.63,.87,0],[s*.72,1.04,0],.1,.002);
    }
    g.profile(shoulder, [[0.55, width, 0.22, x], [0.71, width * 0.93, 0.21, x],
      [0.83, width * 0.54, 0.145, x * 0.91]], 8);
    g.profile(trim, [[0.555, width + 0.016, 0.237, x], [0.622, width + 0.01, 0.23, x]], 8, 0);
    for (const offset of [-0.09, 0.09]) {
      g.jewel(ink, x + offset, 0.586, 0.214, 0.027, 0.027, 0.022);
      g.jewel(pale, x + offset, 0.587, 0.226, 0.016, 0.016, 0.015);
    }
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
  g.profile(bandit ? scarlet : priest ? garnet : cloth, [[0.638, 0.405, 0.319], [0.74, 0.438, 0.346],
    [0.85, 0.333, 0.264]], 10, 0.031);
  g.jewel(trim, 0, 0.72, 0.33, 0.094, 0.115, 0.053, 1.4);
}

// Head origin follows the animator's neck joint (1.44 above the floor).
function face(g: CharacterGeometry, id: ClassId, cloth: number): void {
  if (id === ClassId.Warlord) {
    g.oval(0xb96340,0,-.03,0,.339,.32,.341,.046);
    g.profile(0x772415,[[-.47,.06,.07,0,.21],[-.22,.319,.255,0,.11],[-.045,.326,.22,0,.114]]);
    g.profile(0x3a3643,[[.092,.395,.386],[.26,.352,.345],[.389,.193,.238],[.455,.042,.078]]);
    g.profile(gold,[[.061,.409,.39],[.152,.402,.386]],12,0);
    g.jewel(0xff550c,0,.207,.36,.095,.145,.042,2);
    for (const s of sides) {
      g.line(gold,[s*.28,.21,0],[s*.43,.21,0],.181,.162);
      g.line(bone,[s*.405,.21,0],[s*.608,.31,0],.143,.097,.024);
      g.line(bone,[s*.608,.31,0],[s*.61,.613,0],.102,.006,.022);
      g.oval(ink,s*.121,.002,.318,.047,.064,.034);
      g.line(0xe05a19,[0,-.078,.353],[s*.253,-.138,.32],.069,.096);
      g.jewel(0xca4011,s*.107,-.274,.28,.093,.184,.068);
    }
    g.oval(0xff9757,0,-.047,.36,.076,.058,.052);
    return;
  }
  if (id === ClassId.Witch) {
    const hair = 0xb1c9ef;
    g.oval(hair, 0, -.09, -.115, .394, .45, .37, .036);
    g.oval(0x995654, 0, -.03, .102, .292, .267, .275);
    for (const s of sides) {
      g.profile(hair, [[-.53, .044, .05, s*.431, .17], [-.31, .114, .143, s*.29, .21],
        [.04, .116, .171, s*.305, .13], [.2, .082, .13, s*.243, .1]], 8);
      g.oval(ink, s*.107, -.007, .361, .06, .071, .025);
      g.jewel(cyan, s*.107, .005, .384, .027, .043, .016, 2);
      g.line(ink, [s*.045, .069, .373], [s*.19, .086, .319], .018, .025);
      g.jewel(gold, s*.271, -.164, .341, .044, .079, .028);
      g.line(hair, [0, .168, .257], [s*.32, .053, .214], .1, .052);
    }
    g.line(garnet, [-.044, -.106, .364], [.052, -.094, .364], .014);
    return;
  }
  if (id === ClassId.Priest) {
    const beard = 0xe7dcca;
    g.oval(0xb96a48, 0, -.016, .017, .334, .306, .34, .033);
    g.profile(beard, [[-.43, .053, .062, 0, .289], [-.247, .263, .218, 0, .18],
      [-.102, .328, .203, 0, .119]], 10);
    for (const s of sides) {
      g.oval(beard, s*.281, -.04, .075, .088, .201, .17);
      g.oval(ink, s*.114, 0, .342, .043, .055, .024);
      g.line(beard, [s*.045, .065, .358], [s*.213, .085, .265], .031, .047);
      g.line(beard, [0, -.094, .364], [s*.209, -.155, .297], .055, .073);
    }
    g.oval(0xe8905b, 0, -.057, .36, .069, .055, .059);
    g.profile(ivory, [[.118, .355, .34], [.504, .372, .29], [.772, .023, .181]], 10);
    g.profile(gold, [[.107, .372, .352], [.193, .374, .343]], 10, 0);
    g.panel(garnet, [[-.117, .187], [-.117, .566], [0, .724], [.117, .566], [.117, .187]], .308, .07);
    cross(g, 0, .483, .353, .105);
    g.jewel(scarlet, 0, .15, .35, .06, .064, .034);
    return;
  }
  if (id === ClassId.Bandit) {
    const felt = 0x241f2c;
    g.oval(0x542820, 0, -.02, -.073, .36, .31, .335, .037);
    g.oval(0xbb6743, 0, -.02, .091, .31, .266, .29);
    for (const s of sides) {
      g.oval(ink, s*.113, .026, .363, .054, .068, .029);
      g.oval(ivory, s*.111, .044, .391, .016, .023, .008);
      g.line(felt, [s*.036, .085, .383], [s*.222, .136, .279], .024, .039);
      g.jewel(0x48201e, s*.283, .013, .154, .07, .19, .091);
    }
    g.jewel(gold, -.324, -.113, .185, .048, .085, .046);
    // The high red kerchief meets the scarf at the neck.
    g.profile(scarlet, [[-.345, .15, .1, 0, .23], [-.181, .331, .254, 0, .124],
      [-.049, .345, .31, 0, .093]], 12);
    g.panel(scarlet, [[-.21, -.056], [0, -.003], [.21, -.056], [0, -.233]], .386, .031);
    g.profile(felt, [[.127, .457, .438], [.161, .601, .538], [.211, .594, .537],
      [.24, .354, .349], [.428, .318, .292], [.463, .231, .203]], 12);
    g.profile(leather, [[.205, .378, .365], [.308, .359, .35]], 12, 0);
    g.profile(gold, [[.17, .609, .548], [.19, .606, .546]], 12, 0);
    g.jewel(gold, -.288, .274, .231, .085, .087, .057);
    g.panel(scarlet, [[-.29, .267], [-.328, .456], [-.45, .588], [-.672, .606],
      [-.523, .528], [-.593, .518], [-.445, .435]], .169, .066, .021);
    g.line(gold, [-.28, .265, .222], [-.493, .523, .214], .019, .006);
    return;
  }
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

  const pyro = id === ClassId.Pyromancer;
  if (id === ClassId.Necromancer) {
    const hood = 0x331853;
    g.profile(hood, [[-0.202, 0.317, 0.29, 0, -0.03], [0.06, 0.395, 0.38, 0, -0.04],
      [0.259, 0.325, 0.32, 0, -0.057], [0.372, 0.175, 0.228, 0, -0.121],
      [0.406, 0.048, 0.06, 0, -0.266]], 12);
    g.oval(ink, 0, 0.009, 0.21, 0.322, 0.277, 0.17);
    for (const s of sides) {
      g.line(violet, [s * 0.291, 0.079, 0.296], [0, 0.295, 0.29], 0.027, 0.047);
      g.line(bone, [s * 0.26, 0.193, 0], [s * 0.412, 0.341, -0.04], 0.101, 0.062, 0.024);
      g.line(bone, [s * 0.412, 0.33, -0.04], [s * 0.386, 0.525, -0.105], 0.064, 0.003);
    }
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
