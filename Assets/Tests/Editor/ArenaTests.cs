using System.Collections;
using System.Linq;
using NUnit.Framework;
using RelicFu.Arena;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicFu.Tests
{
    /// <summary>What the arenas do to fighters.</summary>
    public class ArenaTests : DuelTest
    {
        private static int[] Arenas => Enumerable.Range(1, 10).ToArray();

        [UnityTest] public IEnumerator EveryArenaShowsItsOwnProps() => Play(Props());
        private IEnumerator Props()
        {
            foreach (int arena in Arenas)
            {
                Config.arena.arenaPreset = arena;
                ArenaBuilder.Instance.BuildArena();
                yield return null; // The last arena is gone after this frame.
                // Some arenas have no plants or no fountain.
                foreach (var (model, part) in new[] { ("banner", "Cloth"), ("foliage0", "Plant"), ("centerpiece", "Jets") })
                    if (Resources.Load($"Props/{arena}/{model}") != null)
                        Assert.IsNotNull(GameObject.Find(part), $"{ArenaThemeBlueprints.Get(arena).Name} still has the shared {model}");
            }
        }

        [UnityTest] public IEnumerator AnArenaThatComesBackLooksNew() => Play(ComesBack());
        private IEnumerator ComesBack()
        {
            MeshRenderer Floor(int arena)
            {
                Config.arena.arenaPreset = arena;
                ArenaBuilder.Instance.BuildArena();
                return ArenaBuilder.Instance.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "CourtyardFloor");
            }
            Mesh Model(Component part) => part.GetComponent<MeshFilter>().sharedMesh;
            var first = Floor(1);
            var (model, paint) = (Model(first), first.sharedMaterial);
            yield return null;
            Assert.AreNotSame(model, Model(Floor(2)));
            yield return null;
            var again = Floor(1);
            yield return null;
            Assert.IsTrue(paint == null && again.sharedMaterial != null, "an arena should clean up its own paint and no other");
            Assert.AreSame(model, Model(again), "the models should be kept instead of read again");
            Assert.Greater(Model(again).vertexCount, 0);
        }

        [UnityTest] public IEnumerator EveryRuneDoesItsJob([ValueSource(nameof(Arenas))] int arena) => Play(Rune(arena));
        private IEnumerator Rune(int arena)
        {
            Fight(ClassId.Ranger, arena: arena);
            var bp = ArenaThemeBlueprints.Get(arena);
            var rune = Object.FindAnyObjectByType<ArenaRune>();
            Assert.IsNotNull(rune, bp.Name + " has no rune");
            var at = rune.transform.position;
            // The other seals must not interfere.
            foreach (var other in Object.FindObjectsByType<ArenaRune>()) Set(other, "_remaining", 60f);
            Rival.TeleportTo(at + new Vector3(3, 0, 0));
            Hero.TeleportTo(at + new Vector3(.3f, 0, 0));
            yield return Settle();
            Hero.TeleportTo(at + new Vector3(.3f, 0, 0));
            yield return Wait(.3f);
            Vector3 start = Hero.transform.position;
            var kind = bp.Rune;
            if (kind == "bloom") Hero.ReceiveHit(null, Vector3.left, 1, "test");
            if (kind == "arcane" || kind == "time") Set(Hero, "_abilityCooldownTimer", 4f);
            if (kind == "bloom") { yield return Settle(); Hero.TeleportTo(at + new Vector3(.3f, 0, 0)); yield return Wait(.3f); }
            float cooldown = Hero.AbilityCooldownSecondsRemaining;
            int health = Hero.CurrentHealth;
            Set(rune, "_remaining", 0f);
            yield return Frames(2);
            switch (kind)
            {
                case "sun": Assert.IsTrue(Hero.HasAegisWard); break;
                case "tide": Assert.IsTrue(Hero.IsAirborne); break;
                case "arcane": Assert.AreEqual(0, Hero.AbilityCooldownSecondsRemaining); break;
                case "time": Assert.That(Hero.AbilityCooldownSecondsRemaining, Is.InRange(cooldown * .4f, cooldown * .55f)); break;
                case "bloom": Assert.AreEqual(health + 1, Hero.CurrentHealth); break;
                case "thorn": Assert.Less(Get<float>(Rival, "_slowFactor"), 1); break;
                case "frost": Assert.Less(Get<float>(Hero, "_slowFactor"), 1); break;
                case "sand": Assert.Less(Get<float>(Hero, "_slowFactor"), 1); break;
                case "lava": case "storm": Assert.AreEqual(health - 1, Hero.CurrentHealth); break;
                default: Assert.Fail("no test for the rune " + kind); break;
            }
            Assert.Greater(Get<float>(rune, "_remaining"), 0, "the rune should rest after use");
            if (kind == "time" || kind == "tide")
            {
                Hero.TeleportTo(at + new Vector3(-4, 0, 0));
                var shot = CombatProjectile.Spawn(Rival, ProjectileKind.Arrow, at + Vector3.up * .85f + Vector3.back * .4f, Vector3.forward, 10, 30, 1, "test");
                yield return Frames(3);
                Assert.IsTrue(shot != null);
                if (kind == "time") Assert.Less(shot.Velocity.magnitude, 9);
                else Assert.Greater(shot.Velocity.magnitude, 11);
            }
            yield return Wait(.6f);
        }

        [UnityTest] public IEnumerator PortalsMoveFightersAndShots() => Play(Portals());
        private IEnumerator Portals()
        {
            Fight(ClassId.Ranger, arena: 3);
            Rival.TeleportTo(new Vector3(0, 0, 9));
            var gate = Object.FindAnyObjectByType<RunicPortal>();
            Vector3 exit = gate.LinkedPortal.transform.position;
            yield return Settle();
            Hero.TeleportTo(gate.transform.position);
            yield return Frames(2);
            var flat = Hero.transform.position - exit;
            flat.y = 0;
            Assert.Less(flat.magnitude, 1, "the portal did not move the fighter");
            yield return Wait(1);
            Hero.TeleportTo(new Vector3(0, 0, -9));
            var shot = CombatProjectile.Spawn(Hero, ProjectileKind.Arrow, gate.transform.position + Vector3.up * .85f, Vector3.forward, 5, 40, 1, "test");
            yield return Frames(2);
            Assert.IsTrue(shot != null);
            flat = shot.transform.position - exit;
            flat.y = 0;
            Assert.Less(flat.magnitude, 1.5f, "the portal did not move the shot");
        }

        [UnityTest] public IEnumerator FightersSwimInTheMoat() => Play(Moat());
        private IEnumerator Moat()
        {
            Fight(ClassId.Bandit, arena: 2);
            var water = Object.FindAnyObjectByType<MoatWaterHazard>();
            Assert.IsNotNull(water);
            Hero.TeleportTo(water.transform.position);
            yield return Frames(2);
            Assert.IsTrue(water.Contains(Hero.transform.position) && Hero.IsSwimming);
            Mine.Frame.Move = Vector2.up;
            yield return Wait(.6f);
            Assert.Greater(Get<int>(water, "_count"), 0, "swimming left no ripples");
            Hero.TeleportTo(new Vector3(0, 0, 0));
            Mine.Frame.Move = default;
            yield return Wait(1);
            Assert.AreEqual(0, Get<int>(water, "_count"), "the ripples never faded");
        }

        [UnityTest] public IEnumerator TheFountainWardsWhoeverHoldsIt() => Play(Fountain());
        private IEnumerator Fountain()
        {
            Fight(ClassId.Ranger);
            var fountain = Object.FindAnyObjectByType<SunstoneFountain>();
            Vector3 at = fountain.transform.position;
            Hero.TeleportTo(at);
            Rival.TeleportTo(at + Vector3.right);
            yield return Wait(1);
            SunstoneFountain.Capture(out float charge, out _);
            Assert.AreEqual(0, charge, "two fighters should block the fountain");
            Rival.TeleportTo(at + Vector3.right * 4);
            yield return Wait(.6f);
            SunstoneFountain.Capture(out charge, out _);
            Assert.Greater(charge, .2f);
            Vector3 before = Rival.transform.position;
            yield return Until(() => Hero.HasAegisWard, "the fountain never erupted", 3);
            SunstoneFountain.Capture(out charge, out float cooldown);
            Assert.AreEqual(0, charge);
            Assert.Greater(cooldown, 8);
            yield return Wait(.3f);
            Assert.Greater((Rival.transform.position - at).magnitude, (before - at).magnitude + .3f, "the rival was not pushed away");

            SunstoneFountain.Follow(.7f, 0);
            Hero.TeleportTo(at + Vector3.left * 8);
            yield return Wait(.4f);
            SunstoneFountain.Capture(out charge, out _);
            Assert.That(charge, Is.InRange(.1f, .69f), "the charge should drain while nobody stands there");
        }

        [UnityTest] public IEnumerator FightersJumpOverAWallAndCutItDown() => Play(Wall());
        private IEnumerator Wall()
        {
            Fight(ClassId.Warlord, walls: 4);
            var arena = ArenaBuilder.Instance;
            var wall = Playtest.FreeWall();
            Vector3 at = wall.transform.position, across = -wall.transform.forward;
            var way = new Vector2(across.x, across.z);
            Rival.TeleportTo(new Vector3(15, 0, -10));
            Hero.TeleportTo(at);
            yield return Frames(3);
            Assert.AreEqual(BreakableWall.Height, Hero.transform.position.y, .05f, "a fighter should stand on the wall");

            Hero.TeleportTo(at - across * 1.2f);
            Mine.Frame.Move = way;
            Mine.Frame.JumpPressed = true;
            yield return Until(() => Vector3.Dot(Hero.transform.position - at, across) > 1.2f, "could not jump over the wall", 2);
            Mine.Frame.Move = default;
            Assert.AreEqual(BreakableWall.Strength, wall.Left);

            var whole = wall.GetComponent<MeshFilter>().sharedMesh;
            Hero.TeleportTo(at - across * 1.2f);
            Mine.Frame.Aim = way;
            yield return Settle();
            Mine.Frame.ThrowPressed = true;
            yield return Until(() => wall.Left < BreakableWall.Strength, "a swing did not hurt the wall", 1);
            Assert.AreEqual(BreakableWall.Strength - 1, wall.Left, "one swing is one hit");
            Assert.AreNotEqual(whole, wall.GetComponent<MeshFilter>().sharedMesh, "a damaged wall should look damaged");
            yield return Until(() => { Mine.Frame.ThrowPressed = true; return wall.Left == 0; }, "swings did not break the wall", 6);
            Assert.IsFalse(wall.gameObject.activeSelf);
            Assert.AreEqual(0, arena.SampleGroundElevation(at.x, at.z, 10), "the broken wall still blocks");
            Assert.IsFalse(arena.SweepElevatedWalls(at - across * 2, at + across * 2, .2f, .85f, out _));

            // The next round has it back.
            Fight(ClassId.Warlord, walls: 4);
            Assert.AreEqual(BreakableWall.Strength, Playtest.FreeWall().Left);
        }

        [UnityTest] public IEnumerator ABarrelStopsAtAWallAndBlowsItUp() => Play(BarrelAtWall());
        private IEnumerator BarrelAtWall()
        {
            Fight(ClassId.Pyromancer, walls: 4);
            var wall = Playtest.FreeWall();
            Vector3 at = wall.transform.position, across = -wall.transform.forward;
            yield return Settle();

            // A fireball strikes and explodes at once, which is still one hit.
            CombatProjectile.Spawn(Hero, ProjectileKind.Fireball, at - across * 1.8f + Vector3.up * .85f, across, 15, 12, 1, "test");
            yield return Until(() => wall.Left < BreakableWall.Strength, "a fireball did not hurt the wall", 1);
            yield return Wait(.5f);
            Assert.AreEqual(BreakableWall.Strength - 1, wall.Left);

            var barrel = ArenaBuilder.Instance.GetComponentInChildren<AlchemistBarrel>();
            barrel.transform.position = at - across * 1.6f;
            Physics.SyncTransforms();
            barrel.Ignite(across, Hero, immediate: false);
            yield return Until(() =>
            {
                Assert.Less(Vector3.Dot(barrel.transform.position - at, across), BreakableWall.Depth * -.5f, "the barrel slid through the wall");
                return wall.Left == 0;
            }, "the barrel did not blow up the wall", 3);
        }

        [UnityTest] public IEnumerator GuestsSeeTheHostsWalls() => Play(HostsWalls());
        private IEnumerator HostsWalls()
        {
            Fight(ClassId.Ranger, walls: 4);
            var walls = ArenaBuilder.Instance.GetComponentsInChildren<BreakableWall>();
            Assert.AreEqual(9, walls.Length);
            const uint whole = 0b11_11111111_11111111;
            Assert.AreEqual(whole, BreakableWall.Capture());
            BreakableWall.Follow(0b01_11111111_10110110);
            Assert.AreEqual((2, 1, 3, 2, 1), (walls[0].Left, walls[1].Left, walls[2].Left, walls[3].Left, walls[8].Left));
            BreakableWall.Follow(whole);
            Assert.AreEqual(0b01_11111111_10110110u, BreakableWall.Capture(), "an old message mended a wall");
            BreakableWall.Follow(0b01_11111111_10110100);
            Assert.IsTrue(!walls[0].gameObject.activeSelf && walls[1].gameObject.activeSelf);
            yield return null;
        }

        [UnityTest] public IEnumerator PlatformsBlockAndCarry() => Play(Platforms());
        private IEnumerator Platforms()
        {
            foreach (int id in new[] { 1, 4, 7, 9 })
            {
                Fight(ClassId.Ranger, arena: id);
                var arena = ArenaBuilder.Instance;
                foreach (var e in ArenaThemeBlueprints.Get(id).ElevatedStructures)
                {
                    var top = new Vector3(e.Nx * ArenaBuilder.Width, 0, -e.Nz * ArenaBuilder.Depth);
                    Assert.AreEqual(e.TopY, arena.SampleGroundElevation(top.x, top.z, 10), .01f);
                    Assert.AreEqual(0, arena.SampleGroundElevation(top.x, top.z, 0), .01f, "you can't stand on a platform from below");
                    // Walking on the ground, the platform is a wall on every side.
                    foreach (var side in new[] { new Vector3(.4f, 0, 0), new Vector3(-.4f, 0, 0), new Vector3(0, 0, .4f), new Vector3(0, 0, -.4f) })
                    {
                        var inside = top + Vector3.Scale(side, new Vector3(e.Width, 0, e.Depth));
                        var pushed = arena.ResolveElevatedWallCollision(inside, .5f, 0) - top;
                        Assert.IsTrue(Mathf.Abs(pushed.x) > e.Width * .5f || Mathf.Abs(pushed.z) > e.Depth * .5f, $"{e.Name} did not push a fighter out");
                    }
                    Assert.AreEqual(top, arena.ResolveElevatedWallCollision(top, .5f, e.TopY), "a fighter on top was pushed off");
                    Assert.IsTrue(arena.SweepElevatedWalls(top + Vector3.left * 9, top, .2f, .5f, out var hit));
                    Assert.Less(hit.x, top.x);
                    Assert.IsFalse(arena.SweepElevatedWalls(top + Vector3.left * 9, top, .2f, e.TopY + 1, out _), "a high shot hit the platform");
                }
                for (int i = 0; i < 20; i++)
                {
                    var spot = arena.GetRandomSafeInteriorPoint();
                    Assert.IsFalse(arena.IsInMoat(spot), "a shrine would stand in the water");
                }
                yield return null;
            }
        }
    }
}
