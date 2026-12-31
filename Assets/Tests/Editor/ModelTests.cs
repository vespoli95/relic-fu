using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>The models that come from Blender: whether they load, have their paint and move as the game expects.</summary>
    public class ModelTests : GameTest
    {
        private static readonly string[] Moves =
            { "Idle", "Run", "Dash", "Swim", "Float", "Jump0", "Jump1", "Jump2", "Attack-1", "Attack1", "Cast" };

        // Where shots and blows start, at rest and halfway through the attack and the ability. Moving one changes how a fighter plays.
        private static readonly Dictionary<ClassId, Vector3[]> Muzzles = new()
        {
            [ClassId.Templar] = new Vector3[] { new(.291f, 1.176f, -1.46f), new(-.74f, .811f, -1.235f), new(.82f, 2.255f, .797f) },
            [ClassId.Ranger] = new Vector3[] { new(-.169f, 1.06f, -1.106f), new(-.416f, 1.502f, -.841f), new(-.172f, 1.359f, -.958f) },
            [ClassId.Necromancer] = new Vector3[] { new(.433f, 1.643f, -1.578f), new(-.519f, 1.922f, -1.475f), new(1.237f, 1.426f, -1.421f) },
            [ClassId.Pyromancer] = new Vector3[] { new(.426f, 1.567f, -1.508f), new(.841f, 2.304f, -.996f), new(.478f, -.395f, -.964f) },
            [ClassId.Bandit] = new Vector3[] { new(0f, .665f, -.946f), new(.487f, .286f, -.851f), new(.048f, .09f, -.973f) },
            [ClassId.Warlord] = new Vector3[] { new(0f, .96f, -.68f), new(-.293f, .781f, -.729f), new(0f, .447f, -.839f) },
            [ClassId.Witch] = new Vector3[] { new(0f, .96f, -.68f), new(.236f, .785f, -.753f), new(-.013f, 1.207f, -.68f) },
            [ClassId.Priest] = new Vector3[] { new(0f, .99f, -.64f), new(-.281f, .82f, -.7f), new(0f, 1.283f, -.646f) }
        };

        private readonly List<Renderer> _skins = new();
        private readonly List<Material> _paints = new();

        private CharacterVisualRig Build(ClassId id, bool inMatch)
        {
            _skins.Clear();
            _paints.Clear();
            return ClassVisualBuilder.BuildCharacterMesh(new GameObject(id.ToString()).transform, ClassCatalog.Get(id), _skins, _paints, inMatch);
        }

        private static Vector3 Muzzle(CharacterVisualRig rig) => rig.Root.transform.InverseTransformPoint(rig.WeaponMuzzle.position);

        [UnityTest] public IEnumerator EveryFighterHasItsMoves() => Play(Moving());
        private IEnumerator Moving()
        {
            foreach (var def in ClassCatalog.All)
            {
                var rig = Build(def.Id, true);
                yield return null;
                var moves = new List<string>(Moves);
                if (def.Id == ClassId.Ranger) moves.Add("Draw");
                if (def.Id == ClassId.Bandit) moves.Add("Ambush");
                foreach (string move in moves)
                    foreach (float progress in new[] { 0f, .5f, 1f })
                        Assert.DoesNotThrow(() => rig.Motion.Pose(move, progress, 1), $"{def.Id} has no {move}");

                var expected = Muzzles[def.Id];
                var shown = new[] { ("Idle", 0f), ("Attack1", .5f), ("Cast", .5f) };
                for (int i = 0; i < shown.Length; i++)
                {
                    rig.Motion.Pose(shown[i].Item1, shown[i].Item2, 1);
                    var at = Muzzle(rig);
                    Assert.Less(Vector3.Distance(expected[i], at), .02f, $"{def.Id}'s {shown[i].Item1} strikes from {at} instead of {expected[i]}");
                }
                // A new move starts from the last one instead of jumping to its first frame.
                rig.Motion.Pose("Idle", 0, 1);
                rig.Motion.Pose("Attack1", .5f, 1 / 34f);
                float way = Vector3.Distance(expected[0], expected[1]);
                Assert.Less(Vector3.Distance(expected[0], Muzzle(rig)), way * .8f, def.Id + " jumps into its attack");
                Assert.Less(Vector3.Distance(expected[1], Muzzle(rig)), way * .8f, def.Id + " doesn't begin its attack");
                Object.Destroy(rig.Root.transform.parent.gameObject);
            }
        }

        [UnityTest] public IEnumerator EveryFighterIsPainted() => Play(Painted());
        private IEnumerator Painted()
        {
            foreach (var def in ClassCatalog.All)
                foreach (bool inMatch in new[] { true, false })
                {
                    var rig = Build(def.Id, inMatch);
                    yield return null;
                    Assert.IsNotEmpty(_skins);
                    foreach (var skin in _skins)
                    {
                        Assert.IsNotNull(((SkinnedMeshRenderer)skin).sharedMesh, $"{def.Id}'s {skin.name} is empty");
                        CollectionAssert.Contains(_paints, skin.sharedMaterial, $"{def.Id}'s {skin.name} has a paint of its own, so it won't flash or fade");
                        Assert.AreEqual("RelicRumble/Surface", skin.sharedMaterial.shader.name);
                        bool line = skin.sharedMaterial.GetFloat("_Cull") == 1f;
                        Assert.AreEqual(skin.name.EndsWith("Outline"), line, $"{def.Id}'s {skin.name} has the wrong paint");
                        if (!line) Assert.AreEqual(256, skin.sharedMaterial.mainTexture.width, $"{def.Id}'s {skin.name} has no colors");
                    }
                    Assert.AreEqual(inMatch, _skins.Exists(skin => skin.name == "Outline"), "only a fighter in a match has a dark line");
                    Assert.AreEqual(inMatch, _skins.Exists(skin => skin.name == "Outline" && skin.gameObject.activeInHierarchy));
                    Assert.AreEqual(def.Id == ClassId.Ranger, rig.NockedArrow != null, "only the Ranger has an arrow on the string");
                    if (rig.NockedArrow != null) Assert.IsNotEmpty(rig.NockedArrow.GetComponentsInChildren<SkinnedMeshRenderer>());
                    Object.Destroy(rig.Root.transform.parent.gameObject);
                }
        }

        [UnityTest] public IEnumerator EveryRelicStandsOnItsAltar() => Play(Standing());
        private IEnumerator Standing()
        {
            yield return null;
            foreach (string name in new List<string>(System.Array.ConvertAll(Relics.All, kind => kind.ToString())) { "altar" })
            {
                var model = Relics.Model(new GameObject(name).transform, name);
                var box = model.GetComponent<MeshFilter>().sharedMesh.bounds;
                Assert.AreEqual(0, box.min.y, .05f, name + " doesn't stand on the ground");
                Assert.That(box.size.y, Is.InRange(1.1f, 1.8f), name + " has the wrong size");
                Assert.AreEqual(256, model.GetComponent<MeshRenderer>().sharedMaterial.mainTexture.width, name + " has no colors");
                Object.Destroy(model.parent.gameObject);
            }
        }
    }
}
