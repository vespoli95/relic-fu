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

export interface RigExtras {
  capePivot?: THREE.Object3D;
  plumePivot?: THREE.Object3D;
  shieldPivot?: THREE.Object3D;
  swordPivot?: THREE.Object3D;
  cloakPivot?: THREE.Object3D;
  featherPivot?: THREE.Object3D;
  bowLimbTop?: THREE.Object3D;
  bowLimbBot?: THREE.Object3D;
  bowString?: THREE.Object3D;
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

function addBodyPart(
  kind: PrimitiveKind,
  bodyPivot: THREE.Object3D,
  name: string,
  worldPos: [number, number, number],
  localScale: [number, number, number],
  mat: THREE.Material,
  meshes: THREE.Mesh[]
): THREE.Mesh {
  return addPart(
    kind,
    bodyPivot,
    name,
    [worldPos[0], worldPos[1] - BODY_PIVOT_Y, worldPos[2]],
    localScale,
    mat,
    meshes
  );
}

function addHeadPart(
  kind: PrimitiveKind,
  headPivot: THREE.Object3D,
  name: string,
  worldPos: [number, number, number],
  localScale: [number, number, number],
  mat: THREE.Material,
  meshes: THREE.Mesh[]
): THREE.Mesh {
  return addPart(
    kind,
    headPivot,
    name,
    [worldPos[0], worldPos[1] - HEAD_PIVOT_Y, worldPos[2]],
    localScale,
    mat,
    meshes
  );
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
    const outlineMeshes: THREE.Mesh[] = [];
    const ringMaterials: THREE.Material[] = [];
    const instanceMaterials: THREE.MeshStandardMaterial[] = [];
    const extras: RigExtras = {};

    const primaryMat = makeTrackedMat(
      classDef.primaryColor,
      0.18,
      0.42,
      rgb(
        classDef.primaryColor.r * 0.28,
        classDef.primaryColor.g * 0.28,
        classDef.primaryColor.b * 0.28
      ),
      instanceMaterials
    );
    const secondaryMat = makeTrackedMat(
      classDef.secondaryColor,
      0.22,
      0.35,
      rgb(
        classDef.secondaryColor.r * 0.18,
        classDef.secondaryColor.g * 0.18,
        classDef.secondaryColor.b * 0.18
      ),
      instanceMaterials
    );
    const accentMat = makeTrackedMat(
      classDef.accentColor,
      0.45,
      0.78,
      rgb(
        classDef.accentColor.r * 0.92,
        classDef.accentColor.g * 0.92,
        classDef.accentColor.b * 0.92
      ),
      instanceMaterials
    );
    const skinMat = makeTrackedMat(
      rgb(0.95, 0.82, 0.7),
      0.05,
      0.28,
      rgb(0.95 * 0.16, 0.82 * 0.16, 0.7 * 0.16),
      instanceMaterials
    );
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
      rgb(0.84 * 0.16, 0.88 * 0.16, 0.94 * 0.16),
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
    const boneMat = makeTrackedMat(
      rgb(0.9, 0.87, 0.78),
      0.12,
      0.38,
      rgb(0.9 * 0.16, 0.87 * 0.16, 0.78 * 0.16),
      instanceMaterials
    );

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

    const bodyPivot = new THREE.Group();
    bodyPivot.name = 'BodyPivot';
    bodyPivot.position.set(0, BODY_PIVOT_Y, 0);
    bodyPivot.rotation.order = 'YXZ';
    root.add(bodyPivot);

    const headPivot = new THREE.Group();
    headPivot.name = 'HeadPivot';
    headPivot.position.set(0, HEAD_PIVOT_Y - BODY_PIVOT_Y, 0);
    headPivot.rotation.order = 'YXZ';
    bodyPivot.add(headPivot);

    const leftArm = new THREE.Group();
    leftArm.name = 'LeftArmPivot';
    leftArm.position.set(-0.48, 1.06 - BODY_PIVOT_Y, 0.04);
    leftArm.rotation.order = 'YXZ';
    bodyPivot.add(leftArm);

    const rightArm = new THREE.Group();
    rightArm.name = 'RightArmPivot';
    rightArm.position.set(0.48, 1.06 - BODY_PIVOT_Y, 0.04);
    rightArm.rotation.order = 'YXZ';
    bodyPivot.add(rightArm);

    let weaponMuzzle: THREE.Object3D | null = null;
    let nockedArrow: THREE.Object3D | null = null;

    switch (classDef.id) {
      case ClassId.Templar:
        weaponMuzzle = buildTemplar(
          bodyPivot,
          headPivot,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          brightSteelMat,
          goldMat,
          leatherMat,
          bodyMeshes,
          extras
        );
        break;
      case ClassId.Ranger: {
        const res = buildRanger(
          bodyPivot,
          headPivot,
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
          bodyMeshes,
          extras
        );
        weaponMuzzle = res.muzzle;
        nockedArrow = res.nockedArrow;
        break;
      }
      case ClassId.Necromancer:
        weaponMuzzle = buildNecromancer(
          bodyPivot,
          headPivot,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          boneMat,
          darkMetalMat,
          bodyMeshes,
          extras
        );
        break;
      case ClassId.Pyromancer:
        weaponMuzzle = buildPyromancer(
          bodyPivot,
          headPivot,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          skinMat,
          goldMat,
          woodMat,
          bodyMeshes,
          extras
        );
        break;
      default:
        weaponMuzzle = buildShadowblade(
          bodyPivot,
          headPivot,
          leftArm,
          rightArm,
          primaryMat,
          secondaryMat,
          accentMat,
          darkMetalMat,
          brightSteelMat,
          leatherMat,
          bodyMeshes,
          extras
        );
        break;
    }

    if (!weaponMuzzle) {
      const muzzle = new THREE.Group();
      muzzle.name = 'WeaponMuzzle';
      muzzle.position.set(0, 1.0 - BODY_PIVOT_Y, 0.95);
      bodyPivot.add(muzzle);
      weaponMuzzle = muzzle;
    }

    let outlineMaterial: THREE.MeshBasicMaterial | null = null;
    if (includeBaseRing) {
      outlineMaterial = new THREE.MeshBasicMaterial({
        color: 0x0a0d14,
        side: THREE.BackSide,
      });
      const clampOutline = (v: number): number => Math.max(1.06, Math.min(1.3, v));
      for (const mesh of bodyMeshes) {
        if (mesh.name === 'BaseRing' || mesh.name === 'BaseRingRim') continue;
        const sx = Math.abs(mesh.scale.x);
        const sy = Math.abs(mesh.scale.y);
        const sz = Math.abs(mesh.scale.z);
        if (Math.min(sx, sy, sz) < 0.09) continue;

        const outline = new THREE.Mesh(mesh.geometry, outlineMaterial);
        outline.name = `${mesh.name}_Outline`;
        outline.scale.set(
          clampOutline(1 + 0.085 / sx),
          clampOutline(1 + 0.085 / sy),
          clampOutline(1 + 0.085 / sz)
        );
        outline.castShadow = false;
        outline.receiveShadow = false;
        mesh.add(outline);
        outlineMeshes.push(outline);
      }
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

function buildTemplar(
  body: THREE.Object3D,
  head: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  plateMat: THREE.Material,
  tabardMat: THREE.Material,
  accentMat: THREE.Material,
  steelMat: THREE.Material,
  goldMat: THREE.Material,
  leatherMat: THREE.Material,
  r: THREE.Mesh[],
  extras: RigExtras
): THREE.Object3D {
  addBodyPart('cube', body, 'Breastplate', [0, 0.84, 0], [0.78, 0.72, 0.56], plateMat, r);
  addBodyPart('cube', body, 'TabardFront', [0, 0.64, 0.25], [0.46, 0.78, 0.1], tabardMat, r);
  addBodyPart('cube', body, 'ChestCrossV', [0, 0.82, 0.31], [0.09, 0.34, 0.04], goldMat, r);
  addBodyPart('cube', body, 'ChestCrossH', [0, 0.87, 0.31], [0.24, 0.08, 0.04], goldMat, r);
  addBodyPart('cube', body, 'Belt', [0, 0.52, 0], [0.82, 0.14, 0.6], leatherMat, r);
  addBodyPart('cube', body, 'BeltBuckle', [0, 0.52, 0.31], [0.2, 0.16, 0.06], goldMat, r);

  // Hinged Knight Cape
  const capePivot = new THREE.Group();
  capePivot.name = 'KnightCapePivot';
  capePivot.position.set(0, 1.18 - BODY_PIVOT_Y, -0.26);
  setUnityEuler(capePivot, 14, 0, 0);
  body.add(capePivot);
  addPart('cube', capePivot, 'KnightCape', [0, -0.44, -0.06], [0.72, 0.94, 0.09], tabardMat, r);
  extras.capePivot = capePivot;

  addBodyPart('sphere', body, 'PauldronL', [-0.5, 1.14, 0], [0.44, 0.36, 0.44], plateMat, r);
  addBodyPart('sphere', body, 'PauldronTrimL', [-0.52, 1.16, 0], [0.46, 0.12, 0.46], goldMat, r);
  addBodyPart('sphere', body, 'PauldronR', [0.5, 1.14, 0], [0.44, 0.36, 0.44], plateMat, r);
  addBodyPart('sphere', body, 'PauldronTrimR', [0.52, 1.16, 0], [0.46, 0.12, 0.46], goldMat, r);

  addHeadPart('cube', head, 'GreatHelm', [0, 1.52, 0], [0.56, 0.58, 0.56], steelMat, r);
  addHeadPart('cube', head, 'HelmCrown', [0, 1.78, 0], [0.6, 0.1, 0.6], goldMat, r);
  addHeadPart('cube', head, 'VisorH', [0, 1.56, 0.28], [0.42, 0.09, 0.06], accentMat, r);
  addHeadPart('cube', head, 'VisorV', [0, 1.46, 0.28], [0.1, 0.24, 0.06], accentMat, r);

  const plumePivot = new THREE.Group();
  plumePivot.name = 'HelmPlumePivot';
  plumePivot.position.set(0, 1.82 - HEAD_PIVOT_Y, 0.02);
  setUnityEuler(plumePivot, -16, 0, 0);
  head.add(plumePivot);
  addPart('cube', plumePivot, 'HelmPlume', [0, 0.1, -0.14], [0.14, 0.3, 0.58], accentMat, r);
  extras.plumePivot = plumePivot;

  setUnityEuler(leftArm, 14, 18, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.18, 0.14], [0.22, 0.42, 0.22], plateMat, r);
  const shield = addPart('cube', leftArm, 'KiteShield', [-0.08, -0.16, 0.36], [0.54, 0.72, 0.1], tabardMat, r);
  addPart('cube', shield, 'ShieldRim', [0, 0, 0], [1.1, 1.08, 0.65], goldMat, r);
  addPart('cube', shield, 'ShieldCrossV', [0, 0, 0.45], [0.2, 0.72, 0.3], accentMat, r);
  addPart('cube', shield, 'ShieldCrossH', [0, 0.1, 0.45], [0.62, 0.18, 0.3], accentMat, r);
  extras.shieldPivot = shield;

  setUnityEuler(rightArm, 24, -10, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.16, 0.14], [0.22, 0.42, 0.22], plateMat, r);
  const swordRoot = new THREE.Group();
  swordRoot.name = 'RadiantGreatsword';
  swordRoot.position.set(0.06, -0.14, 0.36);
  setUnityEuler(swordRoot, 52, 0, 0);
  rightArm.add(swordRoot);
  extras.swordPivot = swordRoot;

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
  body: THREE.Object3D,
  head: THREE.Object3D,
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
  r: THREE.Mesh[],
  extras: RigExtras
): { muzzle: THREE.Object3D; nockedArrow: THREE.Object3D } {
  addBodyPart('cube', body, 'RangerTunic', [0, 0.78, 0], [0.68, 0.74, 0.48], cloakMat, r);
  addBodyPart('cube', body, 'LeatherVest', [0, 0.86, 0.03], [0.7, 0.48, 0.5], leatherMat, r);
  addBodyPart('cube', body, 'RangerBelt', [0, 0.54, 0], [0.73, 0.13, 0.54], beltMat, r);
  addBodyPart('cube', body, 'BeltClasp', [0, 0.54, 0.28], [0.16, 0.14, 0.05], goldMat, r);

  addBodyPart('sphere', body, 'ShoulderGuardL', [-0.42, 1.12, 0], [0.36, 0.28, 0.38], leatherMat, r);

  const cloakPivot = new THREE.Group();
  cloakPivot.name = 'ForestCloakPivot';
  cloakPivot.position.set(0, 1.18 - BODY_PIVOT_Y, -0.22);
  setUnityEuler(cloakPivot, 14, 0, 0);
  body.add(cloakPivot);
  addPart('cube', cloakPivot, 'ForestCloak', [0, -0.4, -0.06], [0.7, 0.9, 0.1], cloakMat, r);
  extras.cloakPivot = cloakPivot;

  const quiver = new THREE.Group();
  quiver.name = 'ArrowQuiver';
  quiver.position.set(0.18, 1.0 - BODY_PIVOT_Y, -0.36);
  setUnityEuler(quiver, 12, 0, -24);
  body.add(quiver);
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

  addHeadPart('sphere', head, 'Head', [0, 1.46, 0.04], [0.52, 0.52, 0.52], skinMat, r);
  addHeadPart('sphere', head, 'Hood', [0, 1.5, -0.04], [0.62, 0.58, 0.62], cloakMat, r);
  const hoodBrim = addHeadPart('cube', head, 'HoodVisor', [0, 1.66, 0.2], [0.56, 0.12, 0.3], cloakMat, r);
  setUnityEuler(hoodBrim, 16, 0, 0);

  const featherPivot = new THREE.Group();
  featherPivot.name = 'CapFeatherPivot';
  featherPivot.position.set(-0.24, 1.64 - HEAD_PIVOT_Y, -0.02);
  setUnityEuler(featherPivot, -22, 0, 24);
  head.add(featherPivot);
  addPart('cube', featherPivot, 'CapFeather', [-0.02, 0.16, -0.04], [0.08, 0.36, 0.16], accentMat, r);
  extras.featherPivot = featherPivot;

  addHeadPart('cube', head, 'EyeL', [-0.1, 1.48, 0.27], [0.08, 0.05, 0.04], accentMat, r);
  addHeadPart('cube', head, 'EyeR', [0.1, 1.48, 0.27], [0.08, 0.05, 0.04], accentMat, r);

  leftArm.position.set(-0.36, 1.04 - BODY_PIVOT_Y, 0.16);
  setUnityEuler(leftArm, 0, 12, 0);
  addPart('cube', leftArm, 'BowArmL', [0, -0.06, 0.24], [0.18, 0.18, 0.48], cloakMat, r);

  const bowRoot = new THREE.Group();
  bowRoot.name = 'RecurveLongbow';
  bowRoot.position.set(0.08, 0, 0.56);
  leftArm.add(bowRoot);
  addPart('cube', bowRoot, 'BowGrip', [0, 0, 0], [0.08, 0.28, 0.1], beltMat, r);

  const limbTopPivot = new THREE.Group();
  limbTopPivot.position.set(0, 0.12, 0);
  setUnityEuler(limbTopPivot, -22, 0, 0);
  bowRoot.add(limbTopPivot);
  addPart('cube', limbTopPivot, 'BowLimbTop', [0, 0.26, 0], [0.07, 0.54, 0.09], woodMat, r);
  addPart('cube', limbTopPivot, 'BowTipTop', [0, 0.54, 0], [0.09, 0.12, 0.09], goldMat, r);
  extras.bowLimbTop = limbTopPivot;

  const limbBotPivot = new THREE.Group();
  limbBotPivot.position.set(0, -0.12, 0);
  setUnityEuler(limbBotPivot, 22, 0, 0);
  bowRoot.add(limbBotPivot);
  addPart('cube', limbBotPivot, 'BowLimbBot', [0, -0.26, 0], [0.07, 0.54, 0.09], woodMat, r);
  addPart('cube', limbBotPivot, 'BowTipBot', [0, -0.54, 0], [0.09, 0.12, 0.09], goldMat, r);
  extras.bowLimbBot = limbBotPivot;

  const bowString = addPart('cube', bowRoot, 'BowString', [0, 0, -0.22], [0.025, 1.24, 0.025], featherMat, r);
  extras.bowString = bowString;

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

  rightArm.position.set(0.34, 1.02 - BODY_PIVOT_Y, 0.1);
  setUnityEuler(rightArm, 0, -24, 0);
  addPart('cube', rightArm, 'DrawArmR', [-0.08, -0.06, 0.16], [0.18, 0.18, 0.36], cloakMat, r);

  return { muzzle, nockedArrow };
}

function buildNecromancer(
  body: THREE.Object3D,
  head: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  robeMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  boneMat: THREE.Material,
  metalMat: THREE.Material,
  r: THREE.Mesh[],
  extras: RigExtras
): THREE.Object3D {
  addBodyPart('cylinder', body, 'LowerRobe', [0, 0.5, 0], [0.84, 0.46, 0.78], darkMat, r);
  addBodyPart('cube', body, 'UpperRobe', [0, 0.96, 0], [0.7, 0.56, 0.5], robeMat, r);
  for (let i = 0; i < 3; i++) {
    addBodyPart('cube', body, `BoneRib_${i}`, [0, 0.76 + i * 0.13, 0.25], [0.46 - i * 0.04, 0.06, 0.07], boneMat, r);
  }
  addBodyPart('cube', body, 'BoneCollarL', [-0.4, 1.24, -0.06], [0.24, 0.22, 0.32], boneMat, r);
  addBodyPart('cube', body, 'BoneCollarR', [0.4, 1.24, -0.06], [0.24, 0.22, 0.32], boneMat, r);

  addHeadPart('sphere', head, 'DeepCowl', [0, 1.54, -0.05], [0.72, 0.72, 0.72], darkMat, r);
  addHeadPart('sphere', head, 'SkullFace', [0, 1.5, 0.14], [0.44, 0.48, 0.42], boneMat, r);
  addHeadPart('sphere', head, 'GlowEyeL', [-0.11, 1.54, 0.34], [0.11, 0.11, 0.11], accentMat, r);
  addHeadPart('sphere', head, 'GlowEyeR', [0.11, 1.54, 0.34], [0.11, 0.11, 0.11], accentMat, r);

  const soulLantern = addBodyPart(
    'sphere',
    body,
    'SoulLantern',
    [-0.62, 1.48, 0.18],
    [0.26, 0.26, 0.26],
    accentMat,
    r
  );
  extras.soulLantern = soulLantern;

  addPart('cube', leftArm, 'SleeveL', [0, -0.18, 0.12], [0.22, 0.44, 0.22], robeMat, r);

  setUnityEuler(rightArm, 16, -6, 0);
  addPart('cube', rightArm, 'SleeveR', [0, -0.16, 0.14], [0.22, 0.44, 0.22], robeMat, r);

  const scythe = new THREE.Group();
  scythe.name = 'BoneReaperScythe';
  scythe.position.set(0.1, -0.04, 0.36);
  setUnityEuler(scythe, 24, 0, 0);
  rightArm.add(scythe);
  extras.scythePivot = scythe;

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
  body: THREE.Object3D,
  head: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  robeMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  skinMat: THREE.Material,
  goldMat: THREE.Material,
  woodMat: THREE.Material,
  r: THREE.Mesh[],
  extras: RigExtras
): THREE.Object3D {
  addBodyPart('cylinder', body, 'WitchSkirt', [0, 0.48, 0], [0.86, 0.44, 0.8], robeMat, r);
  addBodyPart('cylinder', body, 'SkirtTrim', [0, 0.1, 0], [0.9, 0.07, 0.84], goldMat, r);
  addBodyPart('cube', body, 'WitchBodice', [0, 0.96, 0], [0.66, 0.54, 0.48], darkMat, r);
  addBodyPart('cube', body, 'EmberSash', [0, 0.68, 0], [0.72, 0.14, 0.54], accentMat, r);
  addBodyPart('cube', body, 'EmberMantle', [0, 1.16, -0.08], [0.84, 0.22, 0.52], robeMat, r);

  addHeadPart('sphere', head, 'Head', [0, 1.44, 0.02], [0.52, 0.52, 0.52], skinMat, r);
  addHeadPart('sphere', head, 'FieryHair', [0, 1.42, -0.1], [0.58, 0.5, 0.48], accentMat, r);
  addHeadPart('cube', head, 'EyeL', [-0.1, 1.46, 0.25], [0.08, 0.06, 0.04], accentMat, r);
  addHeadPart('cube', head, 'EyeR', [0.1, 1.46, 0.25], [0.08, 0.06, 0.04], accentMat, r);

  const hatPivot = new THREE.Group();
  hatPivot.name = 'WitchHatPivot';
  hatPivot.position.set(0, 1.66 - HEAD_PIVOT_Y, 0);
  head.add(hatPivot);
  addPart('cylinder', hatPivot, 'HatBrim', [0, 0, 0], [1.18, 0.05, 1.18], darkMat, r);
  addPart('cylinder', hatPivot, 'HatBand', [0, 0.07, 0], [0.64, 0.08, 0.64], goldMat, r);
  const hatMid = addPart('cylinder', hatPivot, 'HatMid', [0, 0.32, -0.05], [0.46, 0.28, 0.46], robeMat, r);
  setUnityEuler(hatMid, -14, 0, 6);
  const hatTip = addPart('cube', hatPivot, 'HatTip', [0.04, 0.64, -0.16], [0.22, 0.34, 0.22], accentMat, r);
  setUnityEuler(hatTip, -26, 45, 12);
  extras.hatPivot = hatPivot;

  setUnityEuler(leftArm, 20, 12, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.14, 0.16], [0.2, 0.4, 0.2], robeMat, r);
  const handFlame = addPart('sphere', leftArm, 'HandFlame', [0, -0.1, 0.42], [0.2, 0.2, 0.2], accentMat, r);
  extras.handFlame = handFlame;

  setUnityEuler(rightArm, 18, -6, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.14, 0.14], [0.2, 0.4, 0.2], robeMat, r);

  const staff = new THREE.Group();
  staff.name = 'PhoenixFlameStaff';
  staff.position.set(0.1, -0.04, 0.36);
  setUnityEuler(staff, 22, 0, 0);
  rightArm.add(staff);
  extras.staffPivot = staff;

  addPart('cylinder', staff, 'StaffPole', [0, 0.22, 0], [0.08, 1.02, 0.08], woodMat, r);
  addPart('cube', staff, 'StaffCradleL', [-0.14, 1.24, 0], [0.07, 0.32, 0.08], goldMat, r);
  addPart('cube', staff, 'StaffCradleR', [0.14, 1.24, 0], [0.07, 0.32, 0.08], goldMat, r);
  const phoenixOrb = addPart('sphere', staff, 'PhoenixOrb', [0, 1.32, 0], [0.34, 0.34, 0.34], accentMat, r);
  extras.phoenixOrb = phoenixOrb;

  const muzzle = new THREE.Group();
  muzzle.name = 'StaffMuzzle';
  muzzle.position.set(0, 1.32, 0.28);
  staff.add(muzzle);
  return muzzle;
}

function buildShadowblade(
  body: THREE.Object3D,
  head: THREE.Object3D,
  leftArm: THREE.Object3D,
  rightArm: THREE.Object3D,
  armorMat: THREE.Material,
  darkMat: THREE.Material,
  accentMat: THREE.Material,
  darkMetalMat: THREE.Material,
  steelMat: THREE.Material,
  leatherMat: THREE.Material,
  r: THREE.Mesh[],
  extras: RigExtras
): THREE.Object3D {
  addBodyPart('cube', body, 'AssassinTorso', [0, 0.8, 0], [0.66, 0.72, 0.46], armorMat, r);
  addBodyPart('cube', body, 'ChestStrapA', [0, 0.86, 0.24], [0.56, 0.09, 0.05], leatherMat, r);
  addBodyPart('cube', body, 'Belt', [0, 0.52, 0], [0.7, 0.13, 0.52], darkMat, r);
  addBodyPart('cube', body, 'BeltGem', [0, 0.52, 0.27], [0.14, 0.11, 0.05], accentMat, r);
  addBodyPart('cube', body, 'HighCollar', [0, 1.22, -0.02], [0.56, 0.22, 0.5], darkMat, r);

  // Hinged twin streaming assassin scarves
  const scarfLPivot = new THREE.Group();
  scarfLPivot.name = 'ScarfTailLPivot';
  scarfLPivot.position.set(-0.14, 1.16 - BODY_PIVOT_Y, -0.18);
  setUnityEuler(scarfLPivot, -22, -12, 0);
  body.add(scarfLPivot);
  addPart('cube', scarfLPivot, 'ScarfTailL', [0, -0.06, -0.32], [0.2, 0.11, 0.72], accentMat, r);
  extras.scarfLPivot = scarfLPivot;

  const scarfRPivot = new THREE.Group();
  scarfRPivot.name = 'ScarfTailRPivot';
  scarfRPivot.position.set(0.14, 1.12 - BODY_PIVOT_Y, -0.18);
  setUnityEuler(scarfRPivot, -28, 14, 0);
  body.add(scarfRPivot);
  addPart('cube', scarfRPivot, 'ScarfTailR', [0, -0.06, -0.26], [0.18, 0.1, 0.58], armorMat, r);
  extras.scarfRPivot = scarfRPivot;

  addHeadPart('sphere', head, 'Cowl', [0, 1.48, 0], [0.56, 0.56, 0.56], darkMat, r);
  addHeadPart('cube', head, 'EyesGlow', [0, 1.5, 0.26], [0.36, 0.09, 0.06], accentMat, r);
  addHeadPart('cube', head, 'BrowCrest', [0, 1.66, 0.22], [0.26, 0.07, 0.07], steelMat, r);

  setUnityEuler(leftArm, 26, 16, 0);
  addPart('cube', leftArm, 'ArmL', [0, -0.14, 0.16], [0.18, 0.38, 0.18], armorMat, r);
  extras.leftDagger = buildDagger(
    leftArm,
    [-0.04, -0.1, 0.36],
    [68, -12, 0],
    darkMetalMat,
    steelMat,
    accentMat,
    r
  );

  setUnityEuler(rightArm, 26, -16, 0);
  addPart('cube', rightArm, 'ArmR', [0, -0.14, 0.16], [0.18, 0.38, 0.18], armorMat, r);
  extras.rightDagger = buildDagger(
    rightArm,
    [0.04, -0.1, 0.36],
    [68, 12, 0],
    darkMetalMat,
    steelMat,
    accentMat,
    r
  );

  const muzzle = new THREE.Group();
  muzzle.name = 'DaggerStrikePoint';
  muzzle.position.set(0, 0.95 - BODY_PIVOT_Y, 0.85);
  body.add(muzzle);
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
): THREE.Group {
  const dagger = new THREE.Group();
  dagger.name = 'MoonsteelDagger';
  dagger.position.set(pos[0], pos[1], pos[2]);
  setUnityEuler(dagger, eulerDeg[0], eulerDeg[1], eulerDeg[2]);
  parent.add(dagger);
  addPart('cylinder', dagger, 'Hilt', [0, -0.12, 0], [0.065, 0.14, 0.065], hiltMat, r);
  addPart('cube', dagger, 'Guard', [0, 0, 0], [0.22, 0.06, 0.08], hiltMat, r);
  addPart('cube', dagger, 'Blade', [0, 0.34, 0], [0.11, 0.62, 0.045], bladeMat, r);
  addPart('cube', dagger, 'EdgeGlow', [0, 0.36, 0.025], [0.055, 0.56, 0.03], glowMat, r);
  return dagger;
}
