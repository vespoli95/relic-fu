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
        [UnityTest] public IEnumerator EveryArenaFitsAtBothSizes() => Play(Playtest.BothSizes(Match));

        private static int[] Arenas => Enumerable.Range(1, 10).ToArray();

        [UnityTest] public IEnumerator EveryArenaShowsItsOwnProps([ValueSource(nameof(Arenas))] int arena) => Play(Props(arena));
        private IEnumerator Props(int arena)
        {
            Fight(ClassId.Templar, arena: arena);
            yield return Frames(3);
            // Some arenas have no plants or no fountain.
            foreach (var (model, part) in new[] { ("banner", "Cloth"), ("foliage0", "Plant"), ("centerpiece", "Jets") })
                if (Resources.Load($"Props/{arena}/{model}") != null)
                    Assert.IsNotNull(GameObject.Find(part), $"{ArenaThemeBlueprints.Get(arena).Name} still has the shared {model}");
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
