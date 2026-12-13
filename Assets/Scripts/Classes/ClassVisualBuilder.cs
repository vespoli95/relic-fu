using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Classes
{
    /// <summary>
    /// Builds charming, high-readability top-down 3D character models for each mystical medieval class
    /// using Unity primitives so the MVP looks great out-of-the-box with zero external asset dependencies.
    /// </summary>
    public static class ClassVisualBuilder
    {
        public static GameObject BuildCharacterMesh(
            Transform parent,
            ClassDefinition classDef,
            List<Renderer> outRenderers,
            List<Material> outInstanceMaterials)
        {
            var root = new GameObject($"Visual_{classDef.Id}");
            root.transform.SetParent(parent, false);

            var primaryMat = new Material(VisualFactory.CreateLitMaterial(classDef.PrimaryColor, 0.15f, 0.4f));
            var secondaryMat = new Material(VisualFactory.CreateLitMaterial(classDef.SecondaryColor, 0.2f, 0.35f));
            var accentMat = new Material(VisualFactory.CreateLitMaterial(classDef.AccentColor, 0.4f, 0.7f, classDef.AccentColor * 0.45f));
            var skinMat = new Material(VisualFactory.CreateLitMaterial(new Color(0.95f, 0.84f, 0.72f), 0.05f, 0.3f));

            outInstanceMaterials.Add(primaryMat);
            outInstanceMaterials.Add(secondaryMat);
            outInstanceMaterials.Add(accentMat);
            outInstanceMaterials.Add(skinMat);

            // Chunky Boomerang Fu-style torso
            AddPart(PrimitiveType.Capsule, root.transform, "Body", new Vector3(0f, 0.75f, 0f), new Vector3(0.88f, 0.65f, 0.88f), primaryMat, outRenderers);

            // Ground selection/team ring
            AddPart(PrimitiveType.Cylinder, root.transform, "BaseRing", new Vector3(0f, 0.04f, 0f), new Vector3(1.22f, 0.03f, 1.22f), accentMat, outRenderers);

            // Class-specific headgear & silhouette props
            switch (classDef.Id)
            {
                case ClassId.Templar:
                    // Knight helm, golden visor & broad pauldrons
                    AddPart(PrimitiveType.Cube, root.transform, "Helm", new Vector3(0f, 1.48f, 0f), new Vector3(0.64f, 0.62f, 0.64f), primaryMat, outRenderers);
                    AddPart(PrimitiveType.Cube, root.transform, "Visor", new Vector3(0f, 1.48f, 0.31f), new Vector3(0.52f, 0.14f, 0.08f), accentMat, outRenderers);
                    AddPart(PrimitiveType.Cube, root.transform, "Crest", new Vector3(0f, 1.86f, 0f), new Vector3(0.14f, 0.26f, 0.56f), accentMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "PauldronL", new Vector3(-0.54f, 1.05f, 0f), Vector3.one * 0.42f, secondaryMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "PauldronR", new Vector3(0.54f, 1.05f, 0f), Vector3.one * 0.42f, secondaryMat, outRenderers);
                    break;

                case ClassId.Druid:
                    // Hooded head + stag antlers + leaf cloak
                    AddPart(PrimitiveType.Sphere, root.transform, "Head", new Vector3(0f, 1.46f, 0f), Vector3.one * 0.62f, primaryMat, outRenderers);
                    AddPart(PrimitiveType.Cube, root.transform, "Mantle", new Vector3(0f, 1.08f, -0.15f), new Vector3(0.95f, 0.3f, 0.72f), secondaryMat, outRenderers);
                    var antL = AddPart(PrimitiveType.Cube, root.transform, "AntlerL", new Vector3(-0.34f, 1.88f, 0.05f), new Vector3(0.12f, 0.56f, 0.12f), secondaryMat, outRenderers);
                    antL.transform.localRotation = Quaternion.Euler(0f, 0f, 26f);
                    var antR = AddPart(PrimitiveType.Cube, root.transform, "AntlerR", new Vector3(0.34f, 1.88f, 0.05f), new Vector3(0.12f, 0.56f, 0.12f), secondaryMat, outRenderers);
                    antR.transform.localRotation = Quaternion.Euler(0f, 0f, -26f);
                    AddPart(PrimitiveType.Sphere, root.transform, "GroveGem", new Vector3(0f, 1.46f, 0.30f), Vector3.one * 0.18f, accentMat, outRenderers);
                    break;

                case ClassId.Necromancer:
                    // Deep cowl, skull face, glowing eyes & floating rune orb
                    AddPart(PrimitiveType.Sphere, root.transform, "Hood", new Vector3(0f, 1.48f, -0.04f), new Vector3(0.74f, 0.72f, 0.74f), secondaryMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "Skull", new Vector3(0f, 1.46f, 0.14f), Vector3.one * 0.46f, skinMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "EyeL", new Vector3(-0.12f, 1.50f, 0.36f), Vector3.one * 0.1f, accentMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "EyeR", new Vector3(0.12f, 1.50f, 0.36f), Vector3.one * 0.1f, accentMat, outRenderers);
                    AddPart(PrimitiveType.Sphere, root.transform, "SoulOrb", new Vector3(-0.68f, 1.38f, 0.2f), Vector3.one * 0.24f, accentMat, outRenderers);
                    break;

                case ClassId.Pyromancer:
                    // Pointed ember witch hat with glowing crown ring
                    AddPart(PrimitiveType.Sphere, root.transform, "Head", new Vector3(0f, 1.44f, 0f), Vector3.one * 0.56f, skinMat, outRenderers);
                    AddPart(PrimitiveType.Cylinder, root.transform, "HatBrim", new Vector3(0f, 1.68f, 0f), new Vector3(1.18f, 0.06f, 1.18f), secondaryMat, outRenderers);
                    AddPart(PrimitiveType.Cylinder, root.transform, "HatBand", new Vector3(0f, 1.76f, 0f), new Vector3(0.68f, 0.08f, 0.68f), accentMat, outRenderers);
                    var coneMid = AddPart(PrimitiveType.Cylinder, root.transform, "HatMid", new Vector3(0f, 2.02f, -0.05f), new Vector3(0.46f, 0.28f, 0.46f), primaryMat, outRenderers);
                    coneMid.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    var coneTip = AddPart(PrimitiveType.Cube, root.transform, "HatTip", new Vector3(0f, 2.34f, -0.14f), new Vector3(0.22f, 0.34f, 0.22f), accentMat, outRenderers);
                    coneTip.transform.localRotation = Quaternion.Euler(-22f, 45f, 0f);
                    break;

                default: // Shadowblade
                    // Sleek fae assassin cowl, trailing scarf & moon brow crest
                    AddPart(PrimitiveType.Sphere, root.transform, "Cowl", new Vector3(0f, 1.46f, 0f), Vector3.one * 0.58f, secondaryMat, outRenderers);
                    AddPart(PrimitiveType.Cube, root.transform, "EyesGlow", new Vector3(0f, 1.48f, 0.27f), new Vector3(0.36f, 0.09f, 0.08f), accentMat, outRenderers);
                    var scarf = AddPart(PrimitiveType.Cube, root.transform, "ScarfTail", new Vector3(0f, 1.16f, -0.52f), new Vector3(0.34f, 0.14f, 0.68f), accentMat, outRenderers);
                    scarf.transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    break;
            }

            return root;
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
            var r = go.GetComponent<Renderer>();
            if (r != null) renderers.Add(r);
            return go;
        }
    }
}
