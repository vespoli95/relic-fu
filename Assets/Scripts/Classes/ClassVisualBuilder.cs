using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Classes
{
    public class CharacterVisualRig
    {
        public GameObject Root;
        public Transform LeftFoot;
        public Transform RightFoot;
        public Transform LeftArm;
        public Transform RightArm;
        public Transform WeaponMuzzle;
        public GameObject NockedArrow;
        public Vector3 RightArmRestPos;
        public Quaternion RightArmRestRot;
        public Vector3 LeftArmRestPos;
        public Quaternion LeftArmRestRot;
    }

    /// <summary>
    /// Builds rich, articulated, stylized 3D medieval fantasy character designs for all 5 classes
    /// (Templar, Ranger, Necromancer, Pyromancer, Shadowblade) — used identically both in-game
    /// and in the live Lobby 3D Character Portrait Studio.
    /// </summary>
    public static class ClassVisualBuilder
    {
        public static CharacterVisualRig BuildCharacterMesh(
            Transform parent,
            ClassDefinition classDef,
            List<Renderer> outRenderers,
            List<Material> outInstanceMaterials,
            bool includeBaseRing = true)
        {
            var root = new GameObject($"Visual_{classDef.Id}");
            root.transform.SetParent(parent, false);

            var primaryMat = MakeTrackedMat(classDef.PrimaryColor, 0.18f, 0.42f, null, outInstanceMaterials);
            var secondaryMat = MakeTrackedMat(classDef.SecondaryColor, 0.22f, 0.35f, null, outInstanceMaterials);
            var accentMat = MakeTrackedMat(classDef.AccentColor, 0.45f, 0.78f, classDef.AccentColor * 0.6f, outInstanceMaterials);
            var skinMat = MakeTrackedMat(new Color(0.95f, 0.82f, 0.70f), 0.05f, 0.28f, null, outInstanceMaterials);
            var leatherMat = MakeTrackedMat(new Color(0.32f, 0.20f, 0.12f), 0.08f, 0.25f, null, outInstanceMaterials);
            var darkMetalMat = MakeTrackedMat(new Color(0.24f, 0.27f, 0.33f), 0.72f, 0.65f, null, outInstanceMaterials);
            var brightSteelMat = MakeTrackedMat(new Color(0.84f, 0.88f, 0.94f), 0.80f, 0.82f, null, outInstanceMaterials);
            var goldMat = MakeTrackedMat(new Color(0.96f, 0.76f, 0.22f), 0.72f, 0.80f, new Color(0.65f, 0.48f, 0.10f), outInstanceMaterials);
            var woodMat = MakeTrackedMat(new Color(0.45f, 0.27f, 0.14f), 0.08f, 0.25f, null, outInstanceMaterials);
            var boneMat = MakeTrackedMat(new Color(0.90f, 0.87f, 0.78f), 0.12f, 0.38f, null, outInstanceMaterials);

            var rig = new CharacterVisualRig { Root = root };

            // Ground selection ring (omitted in portrait studio)
            if (includeBaseRing)
            {
                AddPart(PrimitiveType.Cylinder, root.transform, "BaseRing", new Vector3(0f, 0.035f, 0f), new Vector3(1.26f, 0.028f, 1.26f), accentMat, outRenderers);
            }

            // Articulated feet/boots
            var bootMat = classDef.Id == ClassId.Templar ? brightSteelMat : (classDef.Id == ClassId.Shadowblade || classDef.Id == ClassId.Necromancer ? darkMetalMat : leatherMat);
            rig.LeftFoot = AddPart(PrimitiveType.Cube, root.transform, "BootL", new Vector3(-0.21f, 0.16f, 0.04f), new Vector3(0.24f, 0.28f, 0.34f), bootMat, outRenderers).transform;
            rig.RightFoot = AddPart(PrimitiveType.Cube, root.transform, "BootR", new Vector3(0.21f, 0.16f, 0.04f), new Vector3(0.24f, 0.28f, 0.34f), bootMat, outRenderers).transform;

            // Left & Right shoulder/arm pivots
            var leftArmPivot = new GameObject("LeftArmPivot").transform;
            leftArmPivot.SetParent(root.transform, false);
            leftArmPivot.localPosition = new Vector3(-0.48f, 1.06f, 0.04f);
            rig.LeftArm = leftArmPivot;

            var rightArmPivot = new GameObject("RightArmPivot").transform;
            rightArmPivot.SetParent(root.transform, false);
            rightArmPivot.localPosition = new Vector3(0.48f, 1.06f, 0.04f);
            rig.RightArm = rightArmPivot;

            switch (classDef.Id)
            {
                case ClassId.Templar:
                    BuildTemplar(root.transform, rig, primaryMat, secondaryMat, accentMat, brightSteelMat, goldMat, leatherMat, outRenderers);
                    break;
                case ClassId.Ranger:
                    BuildRanger(root.transform, rig, primaryMat, secondaryMat, accentMat, skinMat, leatherMat, woodMat, goldMat, boneMat, outRenderers);
                    break;
                case ClassId.Necromancer:
                    BuildNecromancer(root.transform, rig, primaryMat, secondaryMat, accentMat, boneMat, darkMetalMat, outRenderers);
                    break;
                case ClassId.Pyromancer:
                    BuildPyromancer(root.transform, rig, primaryMat, secondaryMat, accentMat, skinMat, goldMat, woodMat, outRenderers);
                    break;
                default: // Shadowblade
                    BuildShadowblade(root.transform, rig, primaryMat, secondaryMat, accentMat, darkMetalMat, brightSteelMat, leatherMat, outRenderers);
                    break;
            }

            if (rig.WeaponMuzzle == null)
            {
                var muzzle = new GameObject("WeaponMuzzle").transform;
                muzzle.SetParent(root.transform, false);
                muzzle.localPosition = new Vector3(0f, 1.0f, 0.95f);
                rig.WeaponMuzzle = muzzle;
            }

            rig.RightArmRestPos = rig.RightArm.localPosition;
            rig.RightArmRestRot = rig.RightArm.localRotation;
            rig.LeftArmRestPos = rig.LeftArm.localPosition;
            rig.LeftArmRestRot = rig.LeftArm.localRotation;
            return rig;
        }

        private static void BuildTemplar(
            Transform root, CharacterVisualRig rig,
            Material plateMat, Material tabardMat, Material accentMat, Material steelMat, Material goldMat, Material leatherMat,
            List<Renderer> r)
        {
            // Armored greaves & breastplate + royal blue tabard
            AddPart(PrimitiveType.Cube, root, "Breastplate", new Vector3(0f, 0.84f, 0f), new Vector3(0.78f, 0.72f, 0.56f), plateMat, r);
            AddPart(PrimitiveType.Cube, root, "TabardFront", new Vector3(0f, 0.64f, 0.25f), new Vector3(0.46f, 0.78f, 0.10f), tabardMat, r);
            AddPart(PrimitiveType.Cube, root, "ChestCrossV", new Vector3(0f, 0.82f, 0.31f), new Vector3(0.09f, 0.34f, 0.04f), goldMat, r);
            AddPart(PrimitiveType.Cube, root, "ChestCrossH", new Vector3(0f, 0.87f, 0.31f), new Vector3(0.24f, 0.08f, 0.04f), goldMat, r);
            AddPart(PrimitiveType.Cube, root, "Belt", new Vector3(0f, 0.52f, 0f), new Vector3(0.82f, 0.14f, 0.60f), leatherMat, r);
            AddPart(PrimitiveType.Cube, root, "BeltBuckle", new Vector3(0f, 0.52f, 0.31f), new Vector3(0.20f, 0.16f, 0.06f), goldMat, r);

            // Flowing royal-blue cape
            var cape = AddPart(PrimitiveType.Cube, root, "KnightCape", new Vector3(0f, 0.74f, -0.36f), new Vector3(0.72f, 0.94f, 0.09f), tabardMat, r);
            cape.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            // Broad layered pauldrons
            AddPart(PrimitiveType.Sphere, root, "PauldronL", new Vector3(-0.50f, 1.14f, 0f), new Vector3(0.44f, 0.36f, 0.44f), plateMat, r);
            AddPart(PrimitiveType.Sphere, root, "PauldronTrimL", new Vector3(-0.52f, 1.16f, 0f), new Vector3(0.46f, 0.12f, 0.46f), goldMat, r);
            AddPart(PrimitiveType.Sphere, root, "PauldronR", new Vector3(0.50f, 1.14f, 0f), new Vector3(0.44f, 0.36f, 0.44f), plateMat, r);
            AddPart(PrimitiveType.Sphere, root, "PauldronTrimR", new Vector3(0.52f, 1.16f, 0f), new Vector3(0.46f, 0.12f, 0.46f), goldMat, r);

            // Greathelm with glowing golden T-visor and crimson-gold plume
            AddPart(PrimitiveType.Cube, root, "GreatHelm", new Vector3(0f, 1.52f, 0f), new Vector3(0.56f, 0.58f, 0.56f), steelMat, r);
            AddPart(PrimitiveType.Cube, root, "HelmCrown", new Vector3(0f, 1.78f, 0f), new Vector3(0.60f, 0.10f, 0.60f), goldMat, r);
            AddPart(PrimitiveType.Cube, root, "VisorH", new Vector3(0f, 1.56f, 0.28f), new Vector3(0.42f, 0.09f, 0.06f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "VisorV", new Vector3(0f, 1.46f, 0.28f), new Vector3(0.10f, 0.24f, 0.06f), accentMat, r);
            var plume = AddPart(PrimitiveType.Cube, root, "HelmPlume", new Vector3(0f, 1.92f, -0.10f), new Vector3(0.14f, 0.30f, 0.58f), accentMat, r);
            plume.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);

            // Left Arm + Golden-trimmed Sun Kite Shield
            rig.LeftArm.localRotation = Quaternion.Euler(14f, 18f, 0f);
            AddPart(PrimitiveType.Cube, rig.LeftArm, "ArmL", new Vector3(0f, -0.18f, 0.14f), new Vector3(0.22f, 0.42f, 0.22f), plateMat, r);
            var shield = AddPart(PrimitiveType.Cube, rig.LeftArm, "KiteShield", new Vector3(-0.08f, -0.16f, 0.36f), new Vector3(0.54f, 0.72f, 0.10f), tabardMat, r);
            AddPart(PrimitiveType.Cube, shield.transform, "ShieldRim", Vector3.zero, new Vector3(1.10f, 1.08f, 0.65f), goldMat, r);
            AddPart(PrimitiveType.Cube, shield.transform, "ShieldCrossV", new Vector3(0f, 0f, 0.45f), new Vector3(0.20f, 0.72f, 0.30f), accentMat, r);
            AddPart(PrimitiveType.Cube, shield.transform, "ShieldCrossH", new Vector3(0f, 0.10f, 0.45f), new Vector3(0.62f, 0.18f, 0.30f), accentMat, r);

            // Right Arm + Radiant Greatsword
            rig.RightArm.localRotation = Quaternion.Euler(24f, -10f, 0f);
            AddPart(PrimitiveType.Cube, rig.RightArm, "ArmR", new Vector3(0f, -0.16f, 0.14f), new Vector3(0.22f, 0.42f, 0.22f), plateMat, r);
            var swordRoot = new GameObject("RadiantGreatsword").transform;
            swordRoot.SetParent(rig.RightArm, false);
            swordRoot.localPosition = new Vector3(0.06f, -0.14f, 0.36f);
            swordRoot.localRotation = Quaternion.Euler(52f, 0f, 0f);
            AddPart(PrimitiveType.Cylinder, swordRoot, "SwordGrip", new Vector3(0f, -0.18f, 0f), new Vector3(0.08f, 0.22f, 0.08f), leatherMat, r);
            AddPart(PrimitiveType.Sphere, swordRoot, "SwordPommel", new Vector3(0f, -0.36f, 0f), Vector3.one * 0.14f, goldMat, r);
            AddPart(PrimitiveType.Cube, swordRoot, "SwordGuard", new Vector3(0f, 0.02f, 0f), new Vector3(0.46f, 0.10f, 0.12f), goldMat, r);
            AddPart(PrimitiveType.Cube, swordRoot, "SwordBlade", new Vector3(0f, 0.68f, 0f), new Vector3(0.18f, 1.24f, 0.06f), steelMat, r);
            AddPart(PrimitiveType.Cube, swordRoot, "SwordGlowCore", new Vector3(0f, 0.68f, 0f), new Vector3(0.07f, 1.12f, 0.08f), accentMat, r);

            var muzzle = new GameObject("SwordTip").transform;
            muzzle.SetParent(swordRoot, false);
            muzzle.localPosition = new Vector3(0f, 1.2f, 0f);
            rig.WeaponMuzzle = muzzle;
        }

        private static void BuildRanger(
            Transform root, CharacterVisualRig rig,
            Material cloakMat, Material leatherMat, Material accentMat, Material skinMat, Material beltMat, Material woodMat, Material goldMat, Material featherMat,
            List<Renderer> r)
        {
            // Forest tunic & leather jerkin
            AddPart(PrimitiveType.Cube, root, "RangerTunic", new Vector3(0f, 0.78f, 0f), new Vector3(0.68f, 0.74f, 0.48f), cloakMat, r);
            AddPart(PrimitiveType.Cube, root, "LeatherVest", new Vector3(0f, 0.86f, 0.03f), new Vector3(0.70f, 0.48f, 0.50f), leatherMat, r);
            AddPart(PrimitiveType.Cube, root, "RangerBelt", new Vector3(0f, 0.54f, 0f), new Vector3(0.73f, 0.13f, 0.54f), beltMat, r);
            AddPart(PrimitiveType.Cube, root, "BeltClasp", new Vector3(0f, 0.54f, 0.28f), new Vector3(0.16f, 0.14f, 0.05f), goldMat, r);

            // Asymmetric leather pauldron & sweeping green forest cloak
            AddPart(PrimitiveType.Sphere, root, "ShoulderGuardL", new Vector3(-0.42f, 1.12f, 0f), new Vector3(0.36f, 0.28f, 0.38f), leatherMat, r);
            var cloak = AddPart(PrimitiveType.Cube, root, "ForestCloak", new Vector3(0f, 0.78f, -0.32f), new Vector3(0.70f, 0.90f, 0.10f), cloakMat, r);
            cloak.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

            // Back Quiver with feathered arrows sticking out!
            var quiver = new GameObject("ArrowQuiver").transform;
            quiver.SetParent(root, false);
            quiver.localPosition = new Vector3(0.18f, 1.00f, -0.36f);
            quiver.localRotation = Quaternion.Euler(12f, 0f, -24f);
            AddPart(PrimitiveType.Cylinder, quiver, "QuiverTube", Vector3.zero, new Vector3(0.24f, 0.44f, 0.24f), beltMat, r);
            for (int i = 0; i < 3; i++)
            {
                float ox = (i - 1) * 0.06f;
                AddPart(PrimitiveType.Cylinder, quiver, $"QuiverShaft_{i}", new Vector3(ox, 0.44f, 0f), new Vector3(0.035f, 0.18f, 0.035f), woodMat, r);
                AddPart(PrimitiveType.Cube, quiver, $"QuiverFletch_{i}", new Vector3(ox, 0.56f, 0f), new Vector3(0.09f, 0.10f, 0.03f), i == 1 ? accentMat : featherMat, r);
            }

            // Head + Ranger Hood + Iconic Feathered Plume
            AddPart(PrimitiveType.Sphere, root, "Head", new Vector3(0f, 1.46f, 0.04f), Vector3.one * 0.52f, skinMat, r);
            AddPart(PrimitiveType.Sphere, root, "Hood", new Vector3(0f, 1.50f, -0.04f), new Vector3(0.62f, 0.58f, 0.62f), cloakMat, r);
            var hoodBrim = AddPart(PrimitiveType.Cube, root, "HoodVisor", new Vector3(0f, 1.66f, 0.20f), new Vector3(0.56f, 0.12f, 0.30f), cloakMat, r);
            hoodBrim.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
            var feather = AddPart(PrimitiveType.Cube, root, "CapFeather", new Vector3(-0.26f, 1.78f, -0.06f), new Vector3(0.08f, 0.36f, 0.16f), accentMat, r);
            feather.transform.localRotation = Quaternion.Euler(-22f, 0f, 24f);
            // Bright focused eyes
            AddPart(PrimitiveType.Cube, root, "EyeL", new Vector3(-0.10f, 1.48f, 0.27f), new Vector3(0.08f, 0.05f, 0.04f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "EyeR", new Vector3(0.10f, 1.48f, 0.27f), new Vector3(0.08f, 0.05f, 0.04f), accentMat, r);

            // Left Arm holding Curved Recurve Longbow forward!
            rig.LeftArm.localPosition = new Vector3(-0.36f, 1.04f, 0.16f);
            rig.LeftArm.localRotation = Quaternion.Euler(0f, 12f, 0f);
            AddPart(PrimitiveType.Cube, rig.LeftArm, "BowArmL", new Vector3(0f, -0.06f, 0.24f), new Vector3(0.18f, 0.18f, 0.48f), cloakMat, r);

            var bowRoot = new GameObject("RecurveLongbow").transform;
            bowRoot.SetParent(rig.LeftArm, false);
            bowRoot.localPosition = new Vector3(0.08f, 0.0f, 0.56f);
            AddPart(PrimitiveType.Cube, bowRoot, "BowGrip", Vector3.zero, new Vector3(0.08f, 0.28f, 0.10f), beltMat, r);
            var limbTop = AddPart(PrimitiveType.Cube, bowRoot, "BowLimbTop", new Vector3(0f, 0.38f, -0.10f), new Vector3(0.07f, 0.54f, 0.09f), woodMat, r);
            limbTop.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
            var limbBot = AddPart(PrimitiveType.Cube, bowRoot, "BowLimbBot", new Vector3(0f, -0.38f, -0.10f), new Vector3(0.07f, 0.54f, 0.09f), woodMat, r);
            limbBot.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);
            AddPart(PrimitiveType.Cube, bowRoot, "BowTipTop", new Vector3(0f, 0.64f, -0.20f), new Vector3(0.09f, 0.12f, 0.09f), goldMat, r);
            AddPart(PrimitiveType.Cube, bowRoot, "BowTipBot", new Vector3(0f, -0.64f, -0.20f), new Vector3(0.09f, 0.12f, 0.09f), goldMat, r);
            AddPart(PrimitiveType.Cube, bowRoot, "BowString", new Vector3(0f, 0f, -0.22f), new Vector3(0.025f, 1.24f, 0.025f), featherMat, r);

            // Nocked glowing arrow sitting on the bow (pulled back & brightened during charge!)
            var arrowObj = new GameObject("NockedArrow");
            arrowObj.transform.SetParent(bowRoot, false);
            arrowObj.transform.localPosition = new Vector3(0.06f, 0.02f, 0.05f);
            AddPart(PrimitiveType.Cube, arrowObj.transform, "ArrowShaft", Vector3.zero, new Vector3(0.045f, 0.045f, 0.88f), woodMat, r);
            AddPart(PrimitiveType.Cube, arrowObj.transform, "ArrowHead", new Vector3(0f, 0f, 0.46f), new Vector3(0.12f, 0.05f, 0.18f), accentMat, r);
            AddPart(PrimitiveType.Cube, arrowObj.transform, "ArrowFletch", new Vector3(0f, 0f, -0.38f), new Vector3(0.14f, 0.04f, 0.16f), accentMat, r);
            rig.NockedArrow = arrowObj;

            var muzzle = new GameObject("BowMuzzle").transform;
            muzzle.SetParent(bowRoot, false);
            muzzle.localPosition = new Vector3(0.06f, 0.02f, 0.45f);
            rig.WeaponMuzzle = muzzle;

            // Right drawing arm
            rig.RightArm.localPosition = new Vector3(0.34f, 1.02f, 0.10f);
            rig.RightArm.localRotation = Quaternion.Euler(0f, -24f, 0f);
            AddPart(PrimitiveType.Cube, rig.RightArm, "DrawArmR", new Vector3(-0.08f, -0.06f, 0.16f), new Vector3(0.18f, 0.18f, 0.36f), cloakMat, r);
        }

        private static void BuildNecromancer(
            Transform root, CharacterVisualRig rig,
            Material robeMat, Material darkMat, Material accentMat, Material boneMat, Material metalMat,
            List<Renderer> r)
        {
            // Tall ritual robes + bone ribcage breastplate
            AddPart(PrimitiveType.Cylinder, root, "LowerRobe", new Vector3(0f, 0.50f, 0f), new Vector3(0.84f, 0.46f, 0.78f), darkMat, r);
            AddPart(PrimitiveType.Cube, root, "UpperRobe", new Vector3(0f, 0.96f, 0f), new Vector3(0.70f, 0.56f, 0.50f), robeMat, r);
            // Stylized bone ribs on chest
            for (int i = 0; i < 3; i++)
            {
                AddPart(PrimitiveType.Cube, root, $"BoneRib_{i}", new Vector3(0f, 0.76f + i * 0.13f, 0.25f), new Vector3(0.46f - i * 0.04f, 0.06f, 0.07f), boneMat, r);
            }
            AddPart(PrimitiveType.Cube, root, "BoneCollarL", new Vector3(-0.40f, 1.24f, -0.06f), new Vector3(0.24f, 0.22f, 0.32f), boneMat, r);
            AddPart(PrimitiveType.Cube, root, "BoneCollarR", new Vector3(0.40f, 1.24f, -0.06f), new Vector3(0.24f, 0.22f, 0.32f), boneMat, r);

            // Deep ominous cowl + skull face + glowing amethyst eyes
            AddPart(PrimitiveType.Sphere, root, "DeepCowl", new Vector3(0f, 1.54f, -0.05f), new Vector3(0.72f, 0.72f, 0.72f), darkMat, r);
            AddPart(PrimitiveType.Sphere, root, "SkullFace", new Vector3(0f, 1.50f, 0.14f), new Vector3(0.44f, 0.48f, 0.42f), boneMat, r);
            AddPart(PrimitiveType.Sphere, root, "GlowEyeL", new Vector3(-0.11f, 1.54f, 0.34f), Vector3.one * 0.11f, accentMat, r);
            AddPart(PrimitiveType.Sphere, root, "GlowEyeR", new Vector3(0.11f, 1.54f, 0.34f), Vector3.one * 0.11f, accentMat, r);

            // Floating shoulder Soul Orb
            AddPart(PrimitiveType.Sphere, root, "SoulLantern", new Vector3(-0.62f, 1.48f, 0.18f), Vector3.one * 0.26f, accentMat, r);

            // Left casting arm
            AddPart(PrimitiveType.Cube, rig.LeftArm, "SleeveL", new Vector3(0f, -0.18f, 0.12f), new Vector3(0.22f, 0.44f, 0.22f), robeMat, r);

            // Right Arm + Tall Bone Reaper Scythe!
            rig.RightArm.localRotation = Quaternion.Euler(16f, -6f, 0f);
            AddPart(PrimitiveType.Cube, rig.RightArm, "SleeveR", new Vector3(0f, -0.16f, 0.14f), new Vector3(0.22f, 0.44f, 0.22f), robeMat, r);

            var scythe = new GameObject("BoneReaperScythe").transform;
            scythe.SetParent(rig.RightArm, false);
            scythe.localPosition = new Vector3(0.10f, -0.04f, 0.36f);
            scythe.localRotation = Quaternion.Euler(24f, 0f, 0f);
            AddPart(PrimitiveType.Cylinder, scythe, "ScytheHaft", new Vector3(0f, 0.24f, 0f), new Vector3(0.08f, 1.05f, 0.08f), metalMat, r);
            AddPart(PrimitiveType.Sphere, scythe, "ScytheSkull", new Vector3(0f, 1.24f, 0f), Vector3.one * 0.22f, boneMat, r);
            var bladeA = AddPart(PrimitiveType.Cube, scythe, "ScytheBladeA", new Vector3(-0.34f, 1.22f, 0.12f), new Vector3(0.68f, 0.18f, 0.07f), boneMat, r);
            bladeA.transform.localRotation = Quaternion.Euler(0f, -18f, 14f);
            var bladeEdge = AddPart(PrimitiveType.Cube, scythe, "ScytheGlowEdge", new Vector3(-0.38f, 1.15f, 0.14f), new Vector3(0.68f, 0.08f, 0.09f), accentMat, r);
            bladeEdge.transform.localRotation = Quaternion.Euler(0f, -18f, 14f);

            var muzzle = new GameObject("ScytheMuzzle").transform;
            muzzle.SetParent(scythe, false);
            muzzle.localPosition = new Vector3(0f, 1.24f, 0.35f);
            rig.WeaponMuzzle = muzzle;
        }

        private static void BuildPyromancer(
            Transform root, CharacterVisualRig rig,
            Material robeMat, Material darkMat, Material accentMat, Material skinMat, Material goldMat, Material woodMat,
            List<Renderer> r)
        {
            // Flared crimson & obsidian ember robes + golden sash
            AddPart(PrimitiveType.Cylinder, root, "WitchSkirt", new Vector3(0f, 0.48f, 0f), new Vector3(0.86f, 0.44f, 0.80f), robeMat, r);
            AddPart(PrimitiveType.Cylinder, root, "SkirtTrim", new Vector3(0f, 0.10f, 0f), new Vector3(0.90f, 0.07f, 0.84f), goldMat, r);
            AddPart(PrimitiveType.Cube, root, "WitchBodice", new Vector3(0f, 0.96f, 0f), new Vector3(0.66f, 0.54f, 0.48f), darkMat, r);
            AddPart(PrimitiveType.Cube, root, "EmberSash", new Vector3(0f, 0.68f, 0f), new Vector3(0.72f, 0.14f, 0.54f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "EmberMantle", new Vector3(0f, 1.16f, -0.08f), new Vector3(0.84f, 0.22f, 0.52f), robeMat, r);

            // Head + fiery hair + iconic crooked Ember Witch Hat!
            AddPart(PrimitiveType.Sphere, root, "Head", new Vector3(0f, 1.44f, 0.02f), Vector3.one * 0.52f, skinMat, r);
            AddPart(PrimitiveType.Sphere, root, "FieryHair", new Vector3(0f, 1.42f, -0.10f), new Vector3(0.58f, 0.50f, 0.48f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "EyeL", new Vector3(-0.10f, 1.46f, 0.25f), new Vector3(0.08f, 0.06f, 0.04f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "EyeR", new Vector3(0.10f, 1.46f, 0.25f), new Vector3(0.08f, 0.06f, 0.04f), accentMat, r);

            AddPart(PrimitiveType.Cylinder, root, "HatBrim", new Vector3(0f, 1.66f, 0f), new Vector3(1.18f, 0.05f, 1.18f), darkMat, r);
            AddPart(PrimitiveType.Cylinder, root, "HatBand", new Vector3(0f, 1.73f, 0f), new Vector3(0.64f, 0.08f, 0.64f), goldMat, r);
            var hatMid = AddPart(PrimitiveType.Cylinder, root, "HatMid", new Vector3(0f, 1.98f, -0.05f), new Vector3(0.46f, 0.28f, 0.46f), robeMat, r);
            hatMid.transform.localRotation = Quaternion.Euler(-14f, 0f, 6f);
            var hatTip = AddPart(PrimitiveType.Cube, root, "HatTip", new Vector3(0.04f, 2.30f, -0.16f), new Vector3(0.22f, 0.34f, 0.22f), accentMat, r);
            hatTip.transform.localRotation = Quaternion.Euler(-26f, 45f, 12f);

            // Left spellcasting arm with mini flame spark
            rig.LeftArm.localRotation = Quaternion.Euler(20f, 12f, 0f);
            AddPart(PrimitiveType.Cube, rig.LeftArm, "ArmL", new Vector3(0f, -0.14f, 0.16f), new Vector3(0.20f, 0.40f, 0.20f), robeMat, r);
            AddPart(PrimitiveType.Sphere, rig.LeftArm, "HandFlame", new Vector3(0f, -0.10f, 0.42f), Vector3.one * 0.20f, accentMat, r);

            // Right Arm + Tall Phoenix Flame Staff!
            rig.RightArm.localRotation = Quaternion.Euler(18f, -6f, 0f);
            AddPart(PrimitiveType.Cube, rig.RightArm, "ArmR", new Vector3(0f, -0.14f, 0.14f), new Vector3(0.20f, 0.40f, 0.20f), robeMat, r);

            var staff = new GameObject("PhoenixFlameStaff").transform;
            staff.SetParent(rig.RightArm, false);
            staff.localPosition = new Vector3(0.10f, -0.04f, 0.36f);
            staff.localRotation = Quaternion.Euler(22f, 0f, 0f);
            AddPart(PrimitiveType.Cylinder, staff, "StaffPole", new Vector3(0f, 0.22f, 0f), new Vector3(0.08f, 1.02f, 0.08f), woodMat, r);
            AddPart(PrimitiveType.Cube, staff, "StaffCradleL", new Vector3(-0.14f, 1.24f, 0f), new Vector3(0.07f, 0.32f, 0.08f), goldMat, r);
            AddPart(PrimitiveType.Cube, staff, "StaffCradleR", new Vector3(0.14f, 1.24f, 0f), new Vector3(0.07f, 0.32f, 0.08f), goldMat, r);
            AddPart(PrimitiveType.Sphere, staff, "PhoenixOrb", new Vector3(0f, 1.32f, 0f), Vector3.one * 0.34f, accentMat, r);

            var muzzle = new GameObject("StaffMuzzle").transform;
            muzzle.SetParent(staff, false);
            muzzle.localPosition = new Vector3(0f, 1.32f, 0.28f);
            rig.WeaponMuzzle = muzzle;
        }

        private static void BuildShadowblade(
            Transform root, CharacterVisualRig rig,
            Material armorMat, Material darkMat, Material accentMat, Material darkMetalMat, Material steelMat, Material leatherMat,
            List<Renderer> r)
        {
            // Sleek dark assassin cuirass + sash + cyan trim
            AddPart(PrimitiveType.Cube, root, "AssassinTorso", new Vector3(0f, 0.80f, 0f), new Vector3(0.66f, 0.72f, 0.46f), armorMat, r);
            AddPart(PrimitiveType.Cube, root, "ChestStrapA", new Vector3(0f, 0.86f, 0.24f), new Vector3(0.56f, 0.09f, 0.05f), leatherMat, r);
            AddPart(PrimitiveType.Cube, root, "Belt", new Vector3(0f, 0.52f, 0f), new Vector3(0.70f, 0.13f, 0.52f), darkMat, r);
            AddPart(PrimitiveType.Cube, root, "BeltGem", new Vector3(0f, 0.52f, 0.27f), new Vector3(0.14f, 0.11f, 0.05f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "HighCollar", new Vector3(0f, 1.22f, -0.02f), new Vector3(0.56f, 0.22f, 0.50f), darkMat, r);

            // Flowing dual-tail cyan-trimmed assassin scarf
            var scarfL = AddPart(PrimitiveType.Cube, root, "ScarfTailL", new Vector3(-0.14f, 1.04f, -0.46f), new Vector3(0.20f, 0.11f, 0.72f), accentMat, r);
            scarfL.transform.localRotation = Quaternion.Euler(-22f, -12f, 0f);
            var scarfR = AddPart(PrimitiveType.Cube, root, "ScarfTailR", new Vector3(0.14f, 0.96f, -0.42f), new Vector3(0.18f, 0.10f, 0.58f), armorMat, r);
            scarfR.transform.localRotation = Quaternion.Euler(-28f, 14f, 0f);

            // Sleek cowl + face mask + glowing cyan assassin eyes + crescent brow crest
            AddPart(PrimitiveType.Sphere, root, "Cowl", new Vector3(0f, 1.48f, 0f), new Vector3(0.56f, 0.56f, 0.56f), darkMat, r);
            AddPart(PrimitiveType.Cube, root, "EyesGlow", new Vector3(0f, 1.50f, 0.26f), new Vector3(0.36f, 0.09f, 0.06f), accentMat, r);
            AddPart(PrimitiveType.Cube, root, "BrowCrest", new Vector3(0f, 1.66f, 0.22f), new Vector3(0.26f, 0.07f, 0.07f), steelMat, r);

            // Both Arms + Twin Curved Moonsteel Daggers!
            rig.LeftArm.localRotation = Quaternion.Euler(26f, 16f, 0f);
            AddPart(PrimitiveType.Cube, rig.LeftArm, "ArmL", new Vector3(0f, -0.14f, 0.16f), new Vector3(0.18f, 0.38f, 0.18f), armorMat, r);
            BuildDagger(rig.LeftArm, new Vector3(-0.04f, -0.10f, 0.36f), Quaternion.Euler(68f, -12f, 0f), darkMetalMat, steelMat, accentMat, r);

            rig.RightArm.localRotation = Quaternion.Euler(26f, -16f, 0f);
            AddPart(PrimitiveType.Cube, rig.RightArm, "ArmR", new Vector3(0f, -0.14f, 0.16f), new Vector3(0.18f, 0.38f, 0.18f), armorMat, r);
            BuildDagger(rig.RightArm, new Vector3(0.04f, -0.10f, 0.36f), Quaternion.Euler(68f, 12f, 0f), darkMetalMat, steelMat, accentMat, r);

            var muzzle = new GameObject("DaggerStrikePoint").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0f, 0.95f, 0.85f);
            rig.WeaponMuzzle = muzzle;
        }

        private static void BuildDagger(Transform parent, Vector3 pos, Quaternion rot, Material hiltMat, Material bladeMat, Material glowMat, List<Renderer> r)
        {
            var dagger = new GameObject("MoonsteelDagger").transform;
            dagger.SetParent(parent, false);
            dagger.localPosition = pos;
            dagger.localRotation = rot;
            AddPart(PrimitiveType.Cylinder, dagger, "Hilt", new Vector3(0f, -0.12f, 0f), new Vector3(0.065f, 0.14f, 0.065f), hiltMat, r);
            AddPart(PrimitiveType.Cube, dagger, "Guard", Vector3.zero, new Vector3(0.22f, 0.06f, 0.08f), hiltMat, r);
            AddPart(PrimitiveType.Cube, dagger, "Blade", new Vector3(0f, 0.34f, 0f), new Vector3(0.11f, 0.62f, 0.045f), bladeMat, r);
            AddPart(PrimitiveType.Cube, dagger, "EdgeGlow", new Vector3(0f, 0.36f, 0.025f), new Vector3(0.055f, 0.56f, 0.03f), glowMat, r);
        }

        private static Material MakeTrackedMat(Color col, float metallic, float smoothness, Color? emission, List<Material> tracker)
        {
            var mat = new Material(VisualFactory.CreateLitMaterial(col, metallic, smoothness, emission));
            tracker?.Add(mat);
            return mat;
        }

        private static GameObject AddPart(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            List<Renderer> renderers)
        {
            var go = VisualFactory.CreatePrimitiveVisual(type, parent, name, localPos, localScale, mat, false);
            var rend = go.GetComponent<Renderer>();
            if (rend != null && renderers != null) renderers.Add(rend);
            return go;
        }
    }
}
