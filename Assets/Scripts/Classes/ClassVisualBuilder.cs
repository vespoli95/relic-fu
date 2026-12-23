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
        public Vector3 ArrowRestPos, LeftFootRestPos, RightFootRestPos;
        public Vector3 RightArmRestPos;
        public Quaternion RightArmRestRot;
        public Vector3 LeftArmRestPos;
        public Quaternion LeftArmRestRot;
    }

    /// <summary>
    /// Builds articulated characters for the arena and the lobby portrait studio.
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

            var rig = new CharacterVisualRig { Root = root };
            if (includeBaseRing)
            {
                var ring = MakeTrackedMat(classDef.AccentColor, .45f, .78f, classDef.AccentColor * .6f, outInstanceMaterials);
                AddPart(PrimitiveType.Cylinder, root.transform, "BaseRing", new Vector3(0, .035f, 0),
                    new Vector3(1.26f, .028f, 1.26f), ring, outRenderers);
            }

            BrowserFighterMesh.Attach(classDef.Id, rig, outRenderers, outInstanceMaterials);

            rig.LeftFootRestPos = rig.LeftFoot.localPosition;
            rig.RightFootRestPos = rig.RightFoot.localPosition;
            rig.RightArmRestPos = rig.RightArm.localPosition;
            rig.RightArmRestRot = rig.RightArm.localRotation;
            rig.LeftArmRestPos = rig.LeftArm.localPosition;
            rig.LeftArmRestRot = rig.LeftArm.localRotation;
            return rig;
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
