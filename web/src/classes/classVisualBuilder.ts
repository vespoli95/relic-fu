import * as THREE from 'three';
import { ClassId } from '../config/types';
import {
  PrimitiveKind,
  rgb,
  RgbaColor,
  setUnityEuler,
  VisualFactory,
} from '../core/visualFactory';
import { ClassDefinition } from './classCatalog';

export interface CharacterVisualRig {
  root: THREE.Group;
  leftFoot: THREE.Object3D;
  rightFoot: THREE.Object3D;
  leftArm: THREE.Object3D;
  rightArm: THREE.Object3D;
  weaponMuzzle: THREE.Object3D;
  nockedArrow: THREE.Object3D | null;
  rightArmRestPos: THREE.Vector3;
  rightArmRestQuat: THREE.Quaternion;
  leftArmRestPos: THREE.Vector3;
  leftArmRestQuat: THREE.Quaternion;
  bodyMeshes: THREE.Mesh[];
  instanceMaterials: THREE.MeshStandardMaterial[];
  originalColors: THREE.Color[];
}

function makeTrackedMat(
  col: RgbaColor,
  metallic: number,
  smoothness: number,
  emission: RgbaColor | undefined,
  tracker: THREE.MeshStandardMaterial[]
): THREE.MeshStandardMaterial {
  const mat = VisualFactory.createUniqueLitMaterial(col, metallic, smoothness, emission);
  tracker.push(mat);
  return mat;
}

function addPart(
  kind: PrimitiveKind,
  parent: THREE.Object3D,
  name: string,
  localPos: [number, number, number],
  localScale: [number, number, number],
  mat: THREE.Material,
  meshes: THREE.Mesh[]
): THREE.Mesh {
  const mesh = VisualFactory.createPrimitiveVisual(
    kind,
    parent,
    name,
    localPos,
    localScale,
    mat,
    true
  );
  meshes.push(mesh);
  return mesh;
}

export const ClassVisualBuilder = {
  buildCharacterMesh(
    parent: THREE.Object3D,
    classDef: ClassDefinition,
    includeBaseRing = true
  ): CharacterVisualRig {
    const root = new THREE.Group();
    root.name = `Visual_${ClassId[classDef.id]}`;
    parent.add(root);

    const bodyMeshes: THREE.Mesh[] = [];
    const instanceMaterials: THREE.MeshStandardMaterial[] = [];

    const primaryMat = makeTrackedMat(
      classDef.primaryColor,
      0.18,
      0.42,
      undefined,
      instanceMaterials
    );
    const secondaryMat = makeTrackedMat(
      classDef.secondaryColor,
      0.22,
      0.35,
      undefined,
      instanceMaterials
    );
    const accentMat = makeTrackedMat(
      classDef.accentColor,
      0.45,
      0.78,
      rgb(classDef.accentColor.r * 0.6, classDef.accentColor.g * 0.6, classDef.accentColor.b * 0.6),
      instanceMaterials
    );
    const skinMat = makeTrackedMat(rgb(0.95, 0.82, 0.7), 0.05, 0.28, undefined, instanceMaterials);
    const leatherMat = makeTrackedMat(
      rgb(0.32, 0.2, 0.12),
      0.08,
      0.25,
      undefined,
      instanceMaterials
    );
    const darkMetalMat = makeTrackedMat(
      rgb(0.24, 0.27, 0.33),
      0.72,
      0.65,
      undefined,
      instanceMaterials
    );
    const brightSteelMat = makeTrackedMat(
      rgb(0.84, 0.88, 0.94),
      0.8,
      0.82,
      undefined,
      instanceMaterials
    );
    const goldMat = makeTrackedMat(
      rgb(0.96, 0.76, 0.22),
      0.72,
      0.8,
      rgb(0.65, 0.48, 0.1),
      instanceMaterials
    );
    const woodMat = makeTrackedMat(rgb(0.45, 0.27, 0.14), 0.08, 0.25, undefined, instanceMaterials);
    const boneMat = makeTrackedMat(rgb(0.9, 0.87, 0.78), 0.12, 0.38, undefined, instanceMaterials);

    if (includeBaseRing) {
      addPart(
        'cylinder',
        root,
        'BaseRing',
        [0, 0.035, 0],
        [1.26, 0.028, 1.26],
        accentMat,
        bodyMeshes
      );
    }

    const bootMat =
      classDef.id === ClassId.Templar
        ? brightSteelMat
        : classDef.id === ClassId.Shadowblade || classDef.id === ClassId.Necromancer
          ? darkMetalMat
          : leatherMat;

    const leftFoot = addPart(
      'cube',
      root,
      'BootL',
      [-0.21, 0.16, 0.04],
      [0.24, 0.28, 0.34],
      bootMat,
      bodyMeshes
    );
    const rightFoot = addPart(
      'cube',
      root,
      'BootR',
      [0.21, 0.16, 0.04],
      [0.24, 0.28, 0.34],
      bootMat,
      bodyMeshes
    );

    const leftArm = new THREE.Group();
    leftArm.name = 'LeftArmPivot';
    leftArm.position.set(-0.48, 1.06, 0.04);
    leftArm.rotation.order = 'YXZ';
    root.add(leftArm);

    const rightArm = new THREE.Group();
    rightArm.name = 'RightArmPivot';
    rightArm.position.set(0.48, 1.06, 0.04);
    rightArm.rotation.order = 'YXZ';
    root.add(rightArm);

    let weaponMuzzle: THREE.Object3D | null = null;
    let nockedArrow: THREE.Object3D | null = null;

    switch (classDef.id) {
      case ClassId.Templar:
        weaponMuzzle = buildTemplar(
          root,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          brightSteelMat,
          goldMat,
          leatherMat,
          bodyMeshes
        );
        break;
      case ClassId.Ranger: {
        const res = buildRanger(
          root,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          skinMat,
          leatherMat,
          woodMat,
          goldMat,
          boneMat,
          bodyMeshes
        );
        weaponMuzzle = res.muzzle;
        nockedArrow = res.nockedArrow;
        break;
      }
      case ClassId.Necromancer:
        weaponMuzzle = buildNecromancer(
          root,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          boneMat,
          darkMetalMat,
          bodyMeshes
        );
        break;
      case ClassId.Pyromancer:
        weaponMuzzle = buildPyromancer(
          root,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          skinMat,
          goldMat,
          woodMat,
          bodyMeshes
        );
        break;
      default:
        weaponMuzzle = buildShadowblade(
          root,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          darkMetalMat,
          brightSteelMat,
          leatherMat,
          bodyMeshes
        );
        break;
    }

    if (!weaponMuzzle) {
      const muzzle = new THREE.Group();
      muzzle.name = 'WeaponMuzzle';
      muzzle.position.set(0, 1.0, 0.95);
      root.add(muzzle);
      weaponMuzzle = muzzle;
    }

    const originalColors = instanceMaterials.map((m) => m.color.clone());

    return {
      root,
      leftFoot,
      rightFoot,
      leftArm,
      rightArm,
      weaponMuzzle,
      nockedArrow,
      rightArmRestPos: rightArm.position.clone(),
      rightArmRestQuat: rightArm.quaternion.clone(),
      leftArmRestPos: leftArm.position.clone(),
      leftArmRestQuat: leftArm.quaternion.clone(),
      bodyMeshes,
      instanceMaterials,
      originalColors,
    };
  },
};

function buildTemplar(
  root: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  plateMat: THREE.Material,
  tabardMat: THREE.Material,
  accentMat: THREE.Material,
  steelMat: THREE.Material,
  goldMat: THREE.Material,
  leatherMat: THREE.Material,
  r: THREE.Mesh[]
): THREE.Object3D {
  addPart('cube', root, 'Breastplate', [0, 0.84, 0], [0.78, 0.72, 0.56], plateMat, r);
  addPart('cube', root, 'TabardFront', [0, 0.64, 0.25], [0.46, 0.78, 0.1], tabardMat, r);
  addPart('cube', root, 'ChestCrossV', [0, 0.82, 0.31], [0.09, 0.34, 0.04], goldMat, r);
  addPart('cube', root, 'ChestCrossH', [0, 0.87, 0.31], [0.24, 0.08, 0.04], goldMat, r);
  addPart('cube', root, 'Belt', [0, 0.52, 0], [0.82, 0.14, 0.6], leatherMat, r);
  addPart('cube', root, 'BeltBuckle', [0, 0.52, 0.31], [0.2, 0.16, 0.06], goldMat, r);

  const cape = addPart('cube', root, 'KnightCape', [0, 0.74, -0.36], [0.72, 0.94, 0.09], tabardMat, r);
  setUnityEuler(cape, 14, 0, 0);

  addPart('sphere', root, 'PauldronL', [-0.5, 1.14, 0], [0.44, 0.36, 0.44], plateMat, r);
  addPart('sphere', root, 'PauldronTrimL', [-0.52, 1.16, 0], [0.46, 0.12, 0.46], goldMat, r);
  addPart('sphere', root, 'PauldronR', [0.5, 1.14, 0], [0.44, 0.36, 0.44], plateMat, r);
  addPart('sphere', root, 'PauldronTrimR', [0.52, 1.16, 0], [0.46, 0.12, 0.46], goldMat, r);

  addPart('cube', root, 'GreatHelm', [0, 1.52, 0], [0.56, 0.58, 0.56], steelMat, r);
  addPart('cube', root, 'HelmCrown', [0, 1.78, 0], [0.6, 0.1, 0.6], goldMat, r);
  addPart('cube', root, 'VisorH', [0, 1.56, 0.28], [0.42, 0.09, 0.06], accentMat, r);
  addPart('cube', root, 'VisorV', [0, 1.46, 0.28], [0.1, 0.24, 0.06], accentMat, r);
  const plume = addPart('cube', root, 'HelmPlume', [0, 1.92, -0.1], [0.14, 0.3, 0.58], accentMat, r);
  setUnityEuler(plume, -16, 0, 0);

  setUnityEuler(leftArm, 14, 18, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.18, 0.14], [0.22, 0.42, 0.22], plateMat, r);
  const shield = addPart('cube', leftArm, 'KiteShield', [-0.08, -0.16, 0.36], [0.54, 0.72, 0.1], tabardMat, r);
  addPart('cube', shield, 'ShieldRim', [0, 0, 0], [1.1, 1.08, 0.65], goldMat, r);
  addPart('cube', shield, 'ShieldCrossV', [0, 0, 0.45], [0.2, 0.72, 0.3], accentMat, r);
  addPart('cube', shield, 'ShieldCrossH', [0, 0.1, 0.45], [0.62, 0.18, 0.3], accentMat, r);

  setUnityEuler(rightArm, 24, -10, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.16, 0.14], [0.22, 0.42, 0.22], plateMat, r);
  const swordRoot = new THREE.Group();
  swordRoot.name = 'RadiantGreatsword';
  swordRoot.position.set(0.06, -0.14, 0.36);
  setUnityEuler(swordRoot, 52, 0, 0);
  rightArm.add(swordRoot);

  addPart('cylinder', swordRoot, 'SwordGrip', [0, -0.18, 0], [0.08, 0.22, 0.08], leatherMat, r);
  addPart('sphere', swordRoot, 'SwordPommel', [0, -0.36, 0], [0.14, 0.14, 0.14], goldMat, r);
  addPart('cube', swordRoot, 'SwordGuard', [0, 0.02, 0], [0.46, 0.1, 0.12], goldMat, r);
  addPart('cube', swordRoot, 'SwordBlade', [0, 0.68, 0], [0.18, 1.24, 0.06], steelMat, r);
  addPart('cube', swordRoot, 'SwordGlowCore', [0, 0.68, 0], [0.07, 1.12, 0.08], accentMat, r);

  const muzzle = new THREE.Group();
  muzzle.name = 'SwordTip';
  muzzle.position.set(0, 1.2, 0);
  swordRoot.add(muzzle);
  return muzzle;
}

function buildRanger(
  root: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  cloakMat: THREE.Material,
  leatherMat: THREE.Material,
  accentMat: THREE.Material,
  skinMat: THREE.Material,
  beltMat: THREE.Material,
  woodMat: THREE.Material,
  goldMat: THREE.Material,
  featherMat: THREE.Material,
  r: THREE.Mesh[]
): { muzzle: THREE.Object3D; nockedArrow: THREE.Object3D } {
  addPart('cube', root, 'RangerTunic', [0, 0.78, 0], [0.68, 0.74, 0.48], cloakMat, r);
  addPart('cube', root, 'LeatherVest', [0, 0.86, 0.03], [0.7, 0.48, 0.5], leatherMat, r);
  addPart('cube', root, 'RangerBelt', [0, 0.54, 0], [0.73, 0.13, 0.54], beltMat, r);
  addPart('cube', root, 'BeltClasp', [0, 0.54, 0.28], [0.16, 0.14, 0.05], goldMat, r);

  addPart('sphere', root, 'ShoulderGuardL', [-0.42, 1.12, 0], [0.36, 0.28, 0.38], leatherMat, r);
  const cloak = addPart('cube', root, 'ForestCloak', [0, 0.78, -0.32], [0.7, 0.9, 0.1], cloakMat, r);
  setUnityEuler(cloak, 14, 0, 0);

  const quiver = new THREE.Group();
  quiver.name = 'ArrowQuiver';
  quiver.position.set(0.18, 1.0, -0.36);
  setUnityEuler(quiver, 12, 0, -24);
  root.add(quiver);
  addPart('cylinder', quiver, 'QuiverTube', [0, 0, 0], [0.24, 0.44, 0.24], beltMat, r);
  for (let i = 0; i < 3; i++) {
    const ox = (i - 1) * 0.06;
    addPart('cylinder', quiver, `QuiverShaft_${i}`, [ox, 0.44, 0], [0.035, 0.18, 0.035], woodMat, r);
    addPart(
      'cube',
      quiver,
      `QuiverFletch_${i}`,
      [ox, 0.56, 0],
      [0.09, 0.1, 0.03],
      i === 1 ? accentMat : featherMat,
      r
    );
  }

  addPart('sphere', root, 'Head', [0, 1.46, 0.04], [0.52, 0.52, 0.52], skinMat, r);
  addPart('sphere', root, 'Hood', [0, 1.5, -0.04], [0.62, 0.58, 0.62], cloakMat, r);
  const hoodBrim = addPart('cube', root, 'HoodVisor', [0, 1.66, 0.2], [0.56, 0.12, 0.3], cloakMat, r);
  setUnityEuler(hoodBrim, 16, 0, 0);
  const feather = addPart('cube', root, 'CapFeather', [-0.26, 1.78, -0.06], [0.08, 0.36, 0.16], accentMat, r);
  setUnityEuler(feather, -22, 0, 24);
  addPart('cube', root, 'EyeL', [-0.1, 1.48, 0.27], [0.08, 0.05, 0.04], accentMat, r);
  addPart('cube', root, 'EyeR', [0.1, 1.48, 0.27], [0.08, 0.05, 0.04], accentMat, r);

  leftArm.position.set(-0.36, 1.04, 0.16);
  setUnityEuler(leftArm, 0, 12, 0);
  addPart('cube', leftArm, 'BowArmL', [0, -0.06, 0.24], [0.18, 0.18, 0.48], cloakMat, r);

  const bowRoot = new THREE.Group();
  bowRoot.name = 'RecurveLongbow';
  bowRoot.position.set(0.08, 0, 0.56);
  leftArm.add(bowRoot);
  addPart('cube', bowRoot, 'BowGrip', [0, 0, 0], [0.08, 0.28, 0.1], beltMat, r);
  const limbTop = addPart('cube', bowRoot, 'BowLimbTop', [0, 0.38, -0.1], [0.07, 0.54, 0.09], woodMat, r);
  setUnityEuler(limbTop, -22, 0, 0);
  const limbBot = addPart('cube', bowRoot, 'BowLimbBot', [0, -0.38, -0.1], [0.07, 0.54, 0.09], woodMat, r);
  setUnityEuler(limbBot, 22, 0, 0);
  addPart('cube', bowRoot, 'BowTipTop', [0, 0.64, -0.2], [0.09, 0.12, 0.09], goldMat, r);
  addPart('cube', bowRoot, 'BowTipBot', [0, -0.64, -0.2], [0.09, 0.12, 0.09], goldMat, r);
  addPart('cube', bowRoot, 'BowString', [0, 0, -0.22], [0.025, 1.24, 0.025], featherMat, r);

  const nockedArrow = new THREE.Group();
  nockedArrow.name = 'NockedArrow';
  nockedArrow.position.set(0.06, 0.02, 0.05);
  bowRoot.add(nockedArrow);
  addPart('cube', nockedArrow, 'ArrowShaft', [0, 0, 0], [0.045, 0.045, 0.88], woodMat, r);
  addPart('cube', nockedArrow, 'ArrowHead', [0, 0, 0.46], [0.12, 0.05, 0.18], accentMat, r);
  addPart('cube', nockedArrow, 'ArrowFletch', [0, 0, -0.38], [0.14, 0.04, 0.16], accentMat, r);

  const muzzle = new THREE.Group();
  muzzle.name = 'BowMuzzle';
  muzzle.position.set(0.06, 0.02, 0.45);
  bowRoot.add(muzzle);

  rightArm.position.set(0.34, 1.02, 0.1);
  setUnityEuler(rightArm, 0, -24, 0);
  addPart('cube', rightArm, 'DrawArmR', [-0.08, -0.06, 0.16], [0.18, 0.18, 0.36], cloakMat, r);

  return { muzzle, nockedArrow };
}

function buildNecromancer(
  root: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  robeMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  boneMat: THREE.Material,
  metalMat: THREE.Material,
  r: THREE.Mesh[]
): THREE.Object3D {
  addPart('cylinder', root, 'LowerRobe', [0, 0.5, 0], [0.84, 0.46, 0.78], darkMat, r);
  addPart('cube', root, 'UpperRobe', [0, 0.96, 0], [0.7, 0.56, 0.5], robeMat, r);
  for (let i = 0; i < 3; i++) {
    addPart('cube', root, `BoneRib_${i}`, [0, 0.76 + i * 0.13, 0.25], [0.46 - i * 0.04, 0.06, 0.07], boneMat, r);
  }
  addPart('cube', root, 'BoneCollarL', [-0.4, 1.24, -0.06], [0.24, 0.22, 0.32], boneMat, r);
  addPart('cube', root, 'BoneCollarR', [0.4, 1.24, -0.06], [0.24, 0.22, 0.32], boneMat, r);

  addPart('sphere', root, 'DeepCowl', [0, 1.54, -0.05], [0.72, 0.72, 0.72], darkMat, r);
  addPart('sphere', root, 'SkullFace', [0, 1.5, 0.14], [0.44, 0.48, 0.42], boneMat, r);
  addPart('sphere', root, 'GlowEyeL', [-0.11, 1.54, 0.34], [0.11, 0.11, 0.11], accentMat, r);
  addPart('sphere', root, 'GlowEyeR', [0.11, 1.54, 0.34], [0.11, 0.11, 0.11], accentMat, r);
  addPart('sphere', root, 'SoulLantern', [-0.62, 1.48, 0.18], [0.26, 0.26, 0.26], accentMat, r);

  addPart('cube', leftArm, 'SleeveL', [0, -0.18, 0.12], [0.22, 0.44, 0.22], robeMat, r);

  setUnityEuler(rightArm, 16, -6, 0);
  addPart('cube', rightArm, 'SleeveR', [0, -0.16, 0.14], [0.22, 0.44, 0.22], robeMat, r);

  const scythe = new THREE.Group();
  scythe.name = 'BoneReaperScythe';
  scythe.position.set(0.1, -0.04, 0.36);
  setUnityEuler(scythe, 24, 0, 0);
  rightArm.add(scythe);

  addPart('cylinder', scythe, 'ScytheHaft', [0, 0.24, 0], [0.08, 1.05, 0.08], metalMat, r);
  addPart('sphere', scythe, 'ScytheSkull', [0, 1.24, 0], [0.22, 0.22, 0.22], boneMat, r);
  const bladeA = addPart('cube', scythe, 'ScytheBladeA', [-0.34, 1.22, 0.12], [0.68, 0.18, 0.07], boneMat, r);
  setUnityEuler(bladeA, 0, -18, 14);
  const bladeEdge = addPart('cube', scythe, 'ScytheGlowEdge', [-0.38, 1.15, 0.14], [0.68, 0.08, 0.09], accentMat, r);
  setUnityEuler(bladeEdge, 0, -18, 14);

  const muzzle = new THREE.Group();
  muzzle.name = 'ScytheMuzzle';
  muzzle.position.set(0, 1.24, 0.35);
  scythe.add(muzzle);
  return muzzle;
}

function buildPyromancer(
  root: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  robeMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  skinMat: THREE.Material,
  goldMat: THREE.Material,
  woodMat: THREE.Material,
  r: THREE.Mesh[]
): THREE.Object3D {
  addPart('cylinder', root, 'WitchSkirt', [0, 0.48, 0], [0.86, 0.44, 0.8], robeMat, r);
  addPart('cylinder', root, 'SkirtTrim', [0, 0.1, 0], [0.9, 0.07, 0.84], goldMat, r);
  addPart('cube', root, 'WitchBodice', [0, 0.96, 0], [0.66, 0.54, 0.48], darkMat, r);
  addPart('cube', root, 'EmberSash', [0, 0.68, 0], [0.72, 0.14, 0.54], accentMat, r);
  addPart('cube', root, 'EmberMantle', [0, 1.16, -0.08], [0.84, 0.22, 0.52], robeMat, r);

  addPart('sphere', root, 'Head', [0, 1.44, 0.02], [0.52, 0.52, 0.52], skinMat, r);
  addPart('sphere', root, 'FieryHair', [0, 1.42, -0.1], [0.58, 0.5, 0.48], accentMat, r);
  addPart('cube', root, 'EyeL', [-0.1, 1.46, 0.25], [0.08, 0.06, 0.04], accentMat, r);
  addPart('cube', root, 'EyeR', [0.1, 1.46, 0.25], [0.08, 0.06, 0.04], accentMat, r);

  addPart('cylinder', root, 'HatBrim', [0, 1.66, 0], [1.18, 0.05, 1.18], darkMat, r);
  addPart('cylinder', root, 'HatBand', [0, 1.73, 0], [0.64, 0.08, 0.64], goldMat, r);
  const hatMid = addPart('cylinder', root, 'HatMid', [0, 1.98, -0.05], [0.46, 0.28, 0.46], robeMat, r);
  setUnityEuler(hatMid, -14, 0, 6);
  const hatTip = addPart('cube', root, 'HatTip', [0.04, 2.3, -0.16], [0.22, 0.34, 0.22], accentMat, r);
  setUnityEuler(hatTip, -26, 45, 12);

  setUnityEuler(leftArm, 20, 12, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.14, 0.16], [0.2, 0.4, 0.2], robeMat, r);
  addPart('sphere', leftArm, 'HandFlame', [0, -0.1, 0.42], [0.2, 0.2, 0.2], accentMat, r);

  setUnityEuler(rightArm, 18, -6, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.14, 0.14], [0.2, 0.4, 0.2], robeMat, r);

  const staff = new THREE.Group();
  staff.name = 'PhoenixFlameStaff';
  staff.position.set(0.1, -0.04, 0.36);
  setUnityEuler(staff, 22, 0, 0);
  rightArm.add(staff);

  addPart('cylinder', staff, 'StaffPole', [0, 0.22, 0], [0.08, 1.02, 0.08], woodMat, r);
  addPart('cube', staff, 'StaffCradleL', [-0.14, 1.24, 0], [0.07, 0.32, 0.08], goldMat, r);
  addPart('cube', staff, 'StaffCradleR', [0.14, 1.24, 0], [0.07, 0.32, 0.08], goldMat, r);
  addPart('sphere', staff, 'PhoenixOrb', [0, 1.32, 0], [0.34, 0.34, 0.34], accentMat, r);

  const muzzle = new THREE.Group();
  muzzle.name = 'StaffMuzzle';
  muzzle.position.set(0, 1.32, 0.28);
  staff.add(muzzle);
  return muzzle;
}

function buildShadowblade(
  root: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  armorMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  darkMetalMat: THREE.Material,
  steelMat: THREE.Material,
  leatherMat: THREE.Material,
  r: THREE.Mesh[]
): THREE.Object3D {
  addPart('cube', root, 'AssassinTorso', [0, 0.8, 0], [0.66, 0.72, 0.46], armorMat, r);
  addPart('cube', root, 'ChestStrapA', [0, 0.86, 0.24], [0.56, 0.09, 0.05], leatherMat, r);
  addPart('cube', root, 'Belt', [0, 0.52, 0], [0.7, 0.13, 0.52], darkMat, r);
  addPart('cube', root, 'BeltGem', [0, 0.52, 0.27], [0.14, 0.11, 0.05], accentMat, r);
  addPart('cube', root, 'HighCollar', [0, 1.22, -0.02], [0.56, 0.22, 0.5], darkMat, r);

  const scarfL = addPart('cube', root, 'ScarfTailL', [-0.14, 1.04, -0.46], [0.2, 0.11, 0.72], accentMat, r);
  setUnityEuler(scarfL, -22, -12, 0);
  const scarfR = addPart('cube', root, 'ScarfTailR', [0.14, 0.96, -0.42], [0.18, 0.1, 0.58], armorMat, r);
  setUnityEuler(scarfR, -28, 14, 0);

  addPart('sphere', root, 'Cowl', [0, 1.48, 0], [0.56, 0.56, 0.56], darkMat, r);
  addPart('cube', root, 'EyesGlow', [0, 1.5, 0.26], [0.36, 0.09, 0.06], accentMat, r);
  addPart('cube', root, 'BrowCrest', [0, 1.66, 0.22], [0.26, 0.07, 0.07], steelMat, r);

  setUnityEuler(leftArm, 26, 16, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.14, 0.16], [0.18, 0.38, 0.18], armorMat, r);
  buildDagger(leftArm, [-0.04, -0.1, 0.36], [68, -12, 0], darkMetalMat, steelMat, accentMat, r);

  setUnityEuler(rightArm, 26, -16, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.14, 0.16], [0.18, 0.38, 0.18], armorMat, r);
  buildDagger(rightArm, [0.04, -0.1, 0.36], [68, 12, 0], darkMetalMat, steelMat, accentMat, r);

  const muzzle = new THREE.Group();
  muzzle.name = 'DaggerStrikePoint';
  muzzle.position.set(0, 0.95, 0.85);
  root.add(muzzle);
  return muzzle;
}

function buildDagger(
  parent: THREE.Object3D,
  pos: [number, number, number],
  eulerDeg: [number, number, number],
  hiltMat: THREE.Material,
  bladeMat: THREE.Material,
  glowMat: THREE.Material,
  r: THREE.Mesh[]
): void {
  const dagger = new THREE.Group();
  dagger.name = 'MoonsteelDagger';
  dagger.position.set(pos[0], pos[1], pos[2]);
  setUnityEuler(dagger, eulerDeg[0], eulerDeg[1], eulerDeg[2]);
  parent.add(dagger);
  addPart('cylinder', dagger, 'Hilt', [0, -0.12, 0], [0.065, 0.14, 0.065], hiltMat, r);
  addPart('cube', dagger, 'Guard', [0, 0, 0], [0.22, 0.06, 0.08], hiltMat, r);
  addPart('cube', dagger, 'Blade', [0, 0.34, 0], [0.11, 0.62, 0.045], bladeMat, r);
  addPart('cube', dagger, 'EdgeGlow', [0, 0.36, 0.025], [0.055, 0.56, 0.03], glowMat, r);
}
