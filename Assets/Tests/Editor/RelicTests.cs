using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.AI;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>What every relic does, for a fighter who hits and for one who shoots, and how relics come and go.</summary>
    public class RelicTests : DuelTest
    {
        private static readonly ClassId[] MeleeAndRanged = { ClassId.Templar, ClassId.Necromancer };
        private static RelicAura Aura(FighterController fighter) => Get<RelicAura>(fighter, "_aura");

        /// <summary>Puts both in place with full health, and lets the hero land one basic attack.</summary>
        private IEnumerator Strike()
        {
            CombatProjectile.ClearAll();
            Hero.TeleportTo(Here);
            Rival.TeleportTo(Here + Vector3.left * 1.8f);
            while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal();
            yield return Wait(1.2f);
            Mine.Frame.ThrowPressed = true;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the attack missed", 2);
        }

        [UnityTest] public IEnumerator TheSilverArmThrowsRivalsFar([ValueSource(nameof(MeleeAndRanged))] ClassId id) => Play(Arm(id));
        private IEnumerator Arm(ClassId id)
        {
            Fight(id);
            // Toward the open middle of the arena, so no wall stops them.
            IEnumerator Throw(List<float> thrown)
            {
                yield return Strike();
                yield return Wait(.8f);
                thrown.Add(Vector3.Distance(Rival.transform.position, Here + Vector3.left * 1.8f));
            }
            var far = new List<float>();
            yield return Throw(far);
            Hero.TakeRelic(RelicKind.SilverArm);
            yield return Throw(far);
            Assert.Greater(far[1], far[0] * 2.4f, "the Silver Arm hardly throws");
            Assert.Less(far[1], far[0] * 3.6f, "the Silver Arm throws too far");
        }

        [UnityTest] public IEnumerator TheBloodPhialHealsButNotWithEveryQuickHit([ValueSource(nameof(MeleeAndRanged))] ClassId id) => Play(Phial(id));
        private IEnumerator Phial(ClassId id)
        {
            Fight(id);
            Hero.TakeRelic(RelicKind.BloodPhial);
            yield return Settle();
            Hero.ReceiveHit(null, Vector3.right, 3, "test");
            int hurt = Hero.CurrentHealth;
            yield return Settle(); // It pushed the hero away.
            yield return Strike();
            Assert.AreEqual(hurt + 1, Hero.CurrentHealth, "a hit did not heal");
            yield return Wait(.5f);
            Rival.ReceiveHit(Hero, Vector3.left, 1, "test");
            Assert.AreEqual(hurt + 1, Hero.CurrentHealth, "it healed again too soon");
            yield return Wait(Config.relics.phialSeconds);
            Rival.ReceiveHit(Hero, Vector3.left, 1, "test");
            Assert.AreEqual(hurt + 2, Hero.CurrentHealth);
        }

        /// <summary>The fuzz test found this: the rest of that frame put the body back, where nobody could see it but everyone ran into it.</summary>
        [UnityTest] public IEnumerator WhoeverFallsToAThornIsOutOfTheWay() => Play(FallToAThorn());
        private IEnumerator FallToAThorn()
        {
            Fight(ClassId.Templar);
            Rival.TakeRelic(RelicKind.Thorn);
            yield return Settle();
            Hero.ReceiveHit(null, Vector3.right, Hero.MaxHealth - 1, "test");
            yield return Settle(); // It pushed the hero away.
            yield return Strike();
            yield return Frames(2);
            Assert.IsFalse(Hero.IsAlive, "the thorn did not hurt");
            Assert.IsFalse(Hero.GetComponent<CharacterController>().enabled, "the fallen fighter is still in the way");
            Assert.AreEqual(1, Match.Slots[Rival.SlotIndex].MatchKills);
        }

        [UnityTest] public IEnumerator TheThornHurtsWhoeverHits([ValueSource(nameof(MeleeAndRanged))] ClassId id) => Play(Prick(id));
        private IEnumerator Prick(ClassId id)
        {
            Fight(id);
            Rival.TakeRelic(RelicKind.Thorn);
            Hero.TakeRelic(RelicKind.Thorn); // A thorn must not answer a thorn.
            yield return Strike();
            int lost = id == ClassId.Templar ? 2 : 1;
            Assert.AreEqual(Hero.MaxHealth - 1, Hero.CurrentHealth, "the thorn did not hurt the attacker once");
            Assert.AreEqual(Rival.MaxHealth - lost, Rival.CurrentHealth, "two thorns kept answering each other");
            yield return Settle();
            Rival.ReceiveHit(null, Vector3.left, 1, "test"); // Lava, lightning
            Assert.AreEqual(Hero.MaxHealth - 1, Hero.CurrentHealth);
        }

        [UnityTest] public IEnumerator TheGoldenSkullSavesOnceButNotFromSuddenDeath() => Play(Skull());
        private IEnumerator Skull()
        {
            Fight(ClassId.Ranger);
            Rival.TakeRelic(RelicKind.GoldenSkull);
            yield return Settle();
            Rival.ReceiveHit(Hero, Vector3.left, 2, "test");
            Assert.AreEqual(RelicKind.GoldenSkull, Rival.ActiveRelic, "an ordinary hit broke it");
            yield return Settle();
            Rival.ReceiveHit(Hero, Vector3.left, 99, "test");
            Assert.IsTrue(Rival.IsAlive);
            Assert.AreEqual(Config.relics.skullHealth, Rival.CurrentHealth);
            Assert.AreEqual(RelicKind.None, Rival.ActiveRelic, "it should break");
            Assert.IsEmpty(RelicShrine.Active, "a broken relic was left behind");
            yield return Settle();
            Rival.TakeRelic(RelicKind.GoldenSkull);
            Rival.ReceiveLethalHit(null, Vector3.left, "Sudden Death Ring");
            Assert.IsFalse(Rival.IsAlive, "it saved a fighter from sudden death");
        }

        [UnityTest] public IEnumerator TheGoldenFootKicksWithALeap([ValueSource(nameof(MeleeAndRanged))] ClassId id) => Play(Foot(id));
        private IEnumerator Foot(ClassId id)
        {
            Fight(id);
            IEnumerator Leap()
            {
                Hero.TeleportTo(Here);
                Rival.TeleportTo(Here + Vector3.left * 2);
                yield return Wait(1.2f);
                Mine.Frame.Move = Vector2.left;
                Mine.Frame.LeapPressed = true;
                yield return Wait(.4f);
                Mine.Frame.Move = default;
            }
            yield return Leap();
            Assert.AreEqual(Rival.MaxHealth, Rival.CurrentHealth, "a plain leap hurt");
            Hero.TakeRelic(RelicKind.GoldenFoot);
            yield return Leap();
            Assert.AreEqual(Rival.MaxHealth - Config.relics.footDamage, Rival.CurrentHealth, "a leap should hurt once");
        }

        [UnityTest] public IEnumerator TheAngelStrikesTheNearestRivalInSight([ValueSource(nameof(MeleeAndRanged))] ClassId id) => Play(Angel(id));
        private IEnumerator Angel(ClassId id)
        {
            Fight(id, walls: 4);
            Rival.TeleportTo(Here + Vector3.left * (Config.relics.angelRange + 2));
            Hero.TakeRelic(RelicKind.Angel);
            yield return Wait(2);
            Assert.AreEqual(Rival.MaxHealth, Rival.CurrentHealth, "it struck someone far away");
            Rival.TeleportTo(There);
            yield return Until(() => Rival.CurrentHealth == Rival.MaxHealth - Config.relics.angelDamage, "it never struck", 2);
            yield return Wait(.25f);
            var angel = Object.FindAnyObjectByType<AngelFlight>();
            Assert.IsNotNull(angel, "nobody can see the angel strike");
            Assert.Less(Vector3.Distance(angel.transform.position, There), 1.6f, "the angel did not fly to the rival");
            yield return Wait(1.5f);
            Assert.IsNull(Object.FindAnyObjectByType<AngelFlight>(), "the angel never went home");
            Assert.AreEqual(Rival.MaxHealth - Config.relics.angelDamage, Rival.CurrentHealth, "it struck again too soon");

            var wall = Playtest.FreeWall();
            Vector3 at = wall.transform.position, across = wall.transform.forward;
            Hero.TeleportTo(at - across * 1.1f);
            Rival.TeleportTo(at + across * 1.1f);
            yield return Wait(Config.relics.angelSeconds);
            Assert.AreEqual(Rival.MaxHealth - Config.relics.angelDamage, Rival.CurrentHealth, "it struck through a wall");
        }

        [UnityTest] public IEnumerator OneRelicWaitsAtATime() => Play(OneAtATime());
        private IEnumerator OneAtATime()
        {
            Fight(ClassId.Templar);
            Hero.TeleportTo(new Vector3(-9, 0, -6));
            Rival.TeleportTo(new Vector3(-9, 0, -4));
            Config.match.enableRelicShrines = true;
            Config.match.shrineSpawnInterval = 3;
            var seen = new List<RelicKind>();
            for (int i = 0; i < 4; i++)
            {
                yield return Until(() => RelicShrine.Active.Count == 1, "no relic appeared", 20);
                var shrine = RelicShrine.Active[0];
                Assert.IsFalse(shrine.Dropped);
                Assert.AreEqual((shrine.Kind, -1), (Relics.NewsOf, Relics.NewsFor));
                if (i > 0) Assert.AreNotEqual(seen[i - 1], shrine.Kind, "the same relic twice in a row");
                seen.Add(shrine.Kind);
                yield return Wait(i == 0 ? 4 : .2f);
                Assert.AreEqual(1, RelicShrine.Active.Count, "a second one appeared while the first still waits");
                Hero.TeleportTo(shrine.transform.position);
                yield return Until(() => Hero.ActiveRelic == shrine.Kind, "it was not picked up", 1);
                Assert.AreEqual((shrine.Kind, 0), (Relics.NewsOf, Relics.NewsFor));
                Assert.IsNotNull(Aura(Hero), "nobody can see who has it");
                yield return Frames(2);
                Assert.IsEmpty(RelicShrine.Active);
                Hero.TeleportTo(new Vector3(-9, 0, -6));
            }
        }

        [UnityTest] public IEnumerator AKnockedOutFighterDropsTheRelic() => Play(Dropping());
        private IEnumerator Dropping()
        {
            Fight(ClassId.Templar); // For its empty arena
            Playtest.StartMatch(Match, ClassId.Templar, ClassId.Ranger, ClassId.Witch);
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new Hands());
            (Hero, Rival) = (Match.Fighters[0], Match.Fighters[1]);
            Match.Fighters[2].TeleportTo(new Vector3(-9, 0, -6));
            Hero.TeleportTo(Here + Vector3.forward * 4);
            Rival.TeleportTo(There);
            yield return Settle();
            Rival.TakeRelic(RelicKind.Thorn);
            Rival.ReceiveHit(null, Vector3.left, 99, "test");
            var dropped = RelicShrine.Active.Single();
            Assert.AreEqual((RelicKind.Thorn, true, RelicKind.None), (dropped.Kind, dropped.Dropped, Rival.ActiveRelic));
            Assert.Less(Vector3.Distance(dropped.transform.position, There), 1.5f);
            Assert.IsFalse(RelicShrine.IsOneWaiting, "a dropped relic keeps new ones away");
            Hero.TeleportTo(dropped.transform.position);
            yield return Frames(3);
            Assert.AreEqual(RelicKind.None, Hero.ActiveRelic, "it was gone before anyone could see it");
            yield return Until(() => Hero.ActiveRelic == RelicKind.Thorn, "nobody could take it", 2);

            // Outside the ring of sudden death nobody could fetch it.
            Set(Match, "<CurrentSuddenDeathRadius>k__BackingField", 5f);
            var inside = RelicShrine.Drop(new Vector3(12, 0, 0), RelicKind.Angel);
            Assert.Less(inside.transform.position.magnitude, 5);
        }

        [UnityTest] public IEnumerator BotsFetchRelicsAndKick() => Play(Bots());
        private IEnumerator Bots()
        {
            Config.match.botDifficulty = 1;
            Fight(ClassId.Warlord);
            Rival.TeleportTo(new Vector3(-9, 0, -6));
            Playtest.Control(Hero, new BotInputSource());
            // A bot may leave one, but not all of them.
            for (int i = 0; i < 5 && Hero.ActiveRelic == RelicKind.None; i++)
            {
                RelicShrine.ClearAll();
                Hero.TeleportTo(Here);
                RelicShrine.Spawn(Here + new Vector3(0, 0, -7), RelicKind.GoldenFoot);
                for (float end = Time.time + 3; Time.time < end && Hero.ActiveRelic == RelicKind.None;)
                {
                    while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal();
                    yield return null;
                }
            }
            Assert.AreEqual(RelicKind.GoldenFoot, Hero.ActiveRelic, "a bot walked past every relic");
            Hero.TeleportTo(Here);
            Rival.TeleportTo(Here + Vector3.left * 2.4f);
            yield return Until(() => { while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal(); return Hero.IsDashing; }, "a bot never kicked", 20);
        }

        [UnityTest] public IEnumerator EveryRelicHasALookAndWords() => Play(Looks());
        private IEnumerator Looks()
        {
            Fight(ClassId.Bandit);
            var meshes = new HashSet<Mesh>();
            var inks = new HashSet<Color>();
            var shapes = new HashSet<object>();
            var outline = Get<List<Material>>(Hero, "_instanceMaterials").Find(m => m.GetFloat("_Cull") == 1);
            var dark = outline.color;
            foreach (var kind in Relics.All)
            {
                Assert.IsNotEmpty(Relics.Name(kind));
                Assert.IsNotEmpty(Relics.Effect(kind));
                Assert.IsNotNull(Resources.Load<Texture2D>("Scenery/Relics/" + kind), kind + " has no picture");
                Assert.AreEqual(Relics.Ink(kind), Inks.Snap(Relics.Ink(kind)), kind + " changes color in bursts and texts");
                CollectionAssert.DoesNotContain(Inks.All, Relics.Ink(kind), kind + " has the color of ordinary effects");
                Assert.IsTrue(inks.Add(Relics.Ink(kind)), kind + " has the color of another relic");
                var shrine = RelicShrine.Spawn(There + Vector3.back * 6, kind);
                yield return Frames(3);
                var model = shrine.transform.Find(kind.ToString()).GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(meshes.Add(model), kind + " looks like another relic");
                Assert.That(model.bounds.size.y, Is.InRange(1.1f, 1.8f), kind + " has the wrong size");
                // The same aura around the relic and around whoever takes it.
                var aura = shrine.GetComponentInChildren<RelicAura>();
                Assert.AreEqual(Relics.Ink(kind), aura.Ink);
                var shades = Relics.Shades(kind);
                foreach (var part in aura.GetComponentsInChildren<MeshFilter>())
                {
                    CollectionAssert.IsSubsetOf(new[] { shades.Light, shades.Main, shades.Deep, shades.Line }, part.sharedMesh.colors, part.name + " is not drawn in the relic's shades");
                }
                Assert.IsTrue(shapes.Add(Get<object>(aura, "_shape")), kind + " has the pattern of another relic");
                Object.Destroy(shrine.gameObject);
                Hero.TakeRelic(kind);
                yield return Frames(2);
                Assert.AreEqual(Relics.Ink(kind), Aura(Hero).Ink);
                Assert.IsTrue(Aura(Hero).Visible);
                Assert.Less(Vector4.Distance(Relics.Ink(kind).linear, outline.color), .02f, "the outline kept another color");
            }
            // It stays on the ground under a leap, and a bot who hides hides it too.
            Mine.Frame.LeapPressed = true;
            yield return Until(() => Hero.transform.position.y > .5f, "did not leap", 1);
            yield return null;
            Assert.Less(Aura(Hero).transform.Find("Floor").position.y, .1f, "the light jumped along");
            Assert.IsTrue(Hero.IsBot);
            Hero.ActivateStealth(1);
            yield return Frames(2);
            Assert.IsFalse(Aura(Hero).Visible, "the aura gives a hidden bot away");
            Hero.BreakStealth();
            Assert.AreEqual(1, Resources.Load<Texture2D>("Props/Relics/inks").height / 16, "the colors were imported as something else");
            Hero.TakeRelic(RelicKind.None);
            yield return Frames(2);
            Assert.IsEmpty(Object.FindObjectsByType<RelicAura>());
            Assert.Less(Vector4.Distance(dark, outline.color), .02f, "the outline stayed colored");
            Assert.IsEmpty(Relics.Name(RelicKind.None) + Relics.Effect(RelicKind.None));
        }

        [UnityTest] public IEnumerator AGuestSeesRelicsWaitingAndCarried() => Play(Guest());
        private IEnumerator Guest()
        {
            Fight(ClassId.Templar);
            yield return Settle();
            Hero.TakeRelic(RelicKind.Angel);
            RelicShrine.Spawn(There + Vector3.back * 6, RelicKind.GoldenSkull);
            RelicShrine.Drop(There + Vector3.back * 3, RelicKind.Thorn);
            OnlineFx.Set(OnlineFx.Mode.Record);
            Hero.ReceiveHit(null, Vector3.zero, 1, "test");
            OnlineFx.Take();
            Set(Hero, "_relicTimer", 0f);
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the angel never struck", 2);
            var effects = OnlineFx.Take();
            OnlineFx.Set(OnlineFx.Mode.Normal);
            var frame = OnlineFrame.Read(OnlineFrame.Capture(Match, 1).Write());

            // The same fight again, as a guest who only knows the host's message.
            Fight(ClassId.Templar);
            Hero.BecomePuppet();
            var from = frame.Fighters.Find(f => f.Slot == Hero.SlotIndex);
            Hero.Follow(from, from, 0, .03f);
            foreach (var thing in frame.Shrines) RelicShrine.SpawnPuppet(thing);
            Assert.AreEqual(RelicKind.Angel, Hero.ActiveRelic);
            CollectionAssert.AreEquivalent(new[] { (RelicKind.GoldenSkull, false), (RelicKind.Thorn, true) }, RelicShrine.Active.Select(s => (s.Kind, s.Dropped)));
            Hero.TakeRelic(RelicKind.Thorn);
            Assert.AreEqual(RelicKind.Angel, Hero.ActiveRelic, "a guest changed the host's fight");
            OnlineFx.Replay(effects, Match.Fighters);
            Assert.IsNotNull(Object.FindAnyObjectByType<AngelFlight>(), "the guest's angel stayed at home");
            from.Relic = 200; // Damaged
            Hero.Follow(from, from, 0, .03f);
            from.Relic = 0;
            Hero.Follow(from, from, 0, .03f);
            Assert.AreEqual(RelicKind.None, Hero.ActiveRelic);
            yield return null;
        }
    }

    /// <summary>These need no match, so they are not with the tests that start one.</summary>
    public class RelicColorTests
    {
        [Test] public void OnlyRelicsArePastel()
        {
            foreach (var ink in Inks.All) Assert.AreEqual(ink, Inks.Snap(ink));
            Assert.AreEqual(Inks.Ivory, Inks.Snap(Color.white));
            Assert.AreEqual(Inks.Gold, Inks.Snap(new Color(1f, .85f, .25f)));
            foreach (var pastel in Inks.Pastels)
            {
                // A guest gets them rounded.
                var sent = pastel.Main + new Color(.001f, -.001f, .001f, 0);
                Assert.AreEqual(pastel.Main, Inks.Snap(sent));
            }
        }
    }
}
