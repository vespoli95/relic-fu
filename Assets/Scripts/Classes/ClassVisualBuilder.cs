using System.Collections.Generic;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.Classes
{
    public class CharacterVisualRig
    {
        public GameObject Root;
        public Transform Ground;
        internal FighterMotion Motion;
        public Transform LeftFoot;
        public Transform RightFoot;
        public Transform LeftArm;
        public Transform RightArm;
        public Transform WeaponMuzzle;
        public GameObject NockedArrow;
        public Vector3 ArrowRestPos;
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
                rig.Ground = new GameObject("Ground indicators").transform;
                rig.Ground.SetParent(parent, false);
                var rim = CombatShapes.Ink(((Color)new Color32(9,11,18,255)).linear);
                var ring = CombatShapes.Ink(classDef.AccentColor);
                outInstanceMaterials.Add(rim);
                outInstanceMaterials.Add(ring);
                CombatShapes.Ring(rig.Ground, "BaseRingRim", .044f, .75f, .9f, rim);
                CombatShapes.Ring(rig.Ground, "BaseRing", .048f, .55f, .77f, ring);
            }
            // Portraits use the same model without the match ring and ink outline.
            rig.Motion = new FighterMotion(classDef.Id,rig,outRenderers,outInstanceMaterials,includeBaseRing);
            return rig;
        }
    }
}
