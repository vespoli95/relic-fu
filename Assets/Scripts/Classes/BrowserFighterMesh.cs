using System.Collections.Generic;
using System.IO;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Classes
{
    // Mesh data is shared by lobby portraits and fighters. The material belongs
    // to the individual rig so that stealth and damage flashes stay local.
    internal sealed class BrowserFighterMesh
    {
        private static readonly Dictionary<ClassId, BrowserFighterMesh> Models = new();
        private static readonly string[] Parts = { "Body", "BootL", "BootR", "LeftArmPivot", "RightArmPivot", "NockedArrow" };
        private readonly Mesh[] meshes = new Mesh[Parts.Length];
        private readonly Vector3[] pivots = new Vector3[Parts.Length];
        private readonly Vector3 muzzle;

        private static Vector3 ReadPoint(BinaryReader reader) =>
            new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * .0001f;

        // Written by web/scripts/exportUnityFighters.mjs. Vertices are deliberately
        // separate per triangle so RecalculateNormals keeps the faceted shading.
        private BrowserFighterMesh(ClassId id)
        {
            var asset = Resources.Load<TextAsset>("Fighters/" + id);
            using var reader = new BinaryReader(new MemoryStream(asset.bytes));
            muzzle = ReadPoint(reader);
            int partCount = id == ClassId.Ranger ? 6 : 5;
            for (int i = 0; i < partCount; i++)
            {
                pivots[i] = ReadPoint(reader);
                int count = reader.ReadUInt16() * 3;
                var vertices = new Vector3[count];
                var colors = new Color32[count];
                var triangles = new int[count];
                for (int j = 0; j < count; j += 3)
                {
                    var color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
                    for (int k = j; k < j + 3; k++)
                    {
                        vertices[k] = ReadPoint(reader);
                        colors[k] = color;
                        triangles[k] = k;
                    }
                }
                var mesh = new Mesh { name = $"{id}_{Parts[i]}", vertices = vertices, colors32 = colors, triangles = triangles };
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                meshes[i] = mesh;
            }
        }

        public static void Attach(ClassId id, CharacterVisualRig rig, List<Renderer> renderers, List<Material> materials)
        {
            if (!Models.TryGetValue(id, out var model) || model.meshes[0] == null)
                Models[id] = model = new BrowserFighterMesh(id);

            var material = new Material(Resources.Load<Shader>("Fighters/FighterPaint"));
            materials?.Add(material);
            Transform Part(int i)
            {
                var part = new GameObject(Parts[i]);
                part.transform.SetParent(rig.Root.transform, false);
                part.transform.localPosition = model.pivots[i];
                part.AddComponent<MeshFilter>().sharedMesh = model.meshes[i];
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderers?.Add(renderer);
                return part.transform;
            }

            Part(0);
            rig.LeftFoot = Part(1);
            rig.RightFoot = Part(2);
            rig.LeftArm = Part(3);
            rig.RightArm = Part(4);
            if (id == ClassId.Ranger)
            {
                var arrow = Part(5);
                arrow.SetParent(rig.LeftArm, true);
                rig.NockedArrow = arrow.gameObject;
                rig.ArrowRestPos = arrow.localPosition;
            }
            if (id == ClassId.Bandit)
            {
                // Angle both blades down as in the web fighter's crouched idle pose.
                rig.LeftArm.localRotation = rig.RightArm.localRotation = Quaternion.Euler(24f, 0f, 0f);
            }
            rig.WeaponMuzzle = new GameObject("WeaponMuzzle").transform;
            rig.WeaponMuzzle.SetParent(rig.Root.transform, false);
            rig.WeaponMuzzle.localPosition = model.muzzle;
        }
    }
}
