using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.AI;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>What spike traps do. Where they stand is checked in Playtest.cs.</summary>
    public class TrapTests : DuelTest
    {
        /// <summary>A fight in arena 1 with open floor around the trap, and the rival out of the way.</summary>
        private SpikeTrap Arm(ClassId hero)
        {
            Fight(hero, traps: 3);
            Rival.TeleportTo(new Vector3(-18, 0, -8));
            return ArenaBuilder.Instance.GetComponentsInChildren<SpikeTrap>().Single(trap => trap.name == "SpikeTrap_1");
        }

        private static Transform Spikes(SpikeTrap trap) => trap.transform.Find("Spikes");

        [UnityTest] public IEnumerator ATrapHurtsWhoeverStandsOnItOnce() => Play(Standing());
        private IEnumerator Standing()
        {
            var trap = Arm(ClassId.Ranger);
            Vector3 at = trap.transform.position;
            yield return Settle();
            Assert.IsTrue(trap.IsReady && !Spikes(trap).gameObject.activeSelf, "nobody is on it yet");
            int health = Hero.CurrentHealth;
            Hero.TeleportTo(at + Vector3.right * .3f);
            yield return Frames(2);
            Assert.IsFalse(trap.IsReady, "a step should set it off");
            yield return Wait(SpikeTrap.Fuse * .5f);
            Assert.IsTrue(!trap.IsUp && Spikes(trap).gameObject.activeSelf, "the tips should warn first");
            Assert.AreEqual(health, Hero.CurrentHealth, "it hurt before the spikes were up");
            yield return Until(() => trap.IsUp, "the spikes never came");
            yield return Frames(3);
            Assert.AreEqual(health - SpikeTrap.Damage, Hero.CurrentHealth);
            Assert.AreEqual(2, SpikeTrap.Damage);
            yield return Wait(.15f);
            Assert.Greater(Hero.transform.position.x, at.x + .5f, "the spikes should throw a fighter off");
            // Once each time, also for someone who lands on it again.
            Hero.TeleportTo(at);
            yield return Wait(.5f);
            Assert.IsTrue(trap.IsUp);
            Assert.AreEqual(health - SpikeTrap.Damage, Hero.CurrentHealth, "the same spikes hurt twice");
            // It rests, and then works again.
            Hero.TeleportTo(at + Vector3.right * 4);
            yield return Until(() => !trap.IsUp, "the spikes never went down");
            yield return Wait(.5f);
            Assert.IsTrue(!trap.IsReady && !Spikes(trap).gameObject.activeSelf);
            Hero.TeleportTo(at);
            yield return Wait(1);
            Assert.AreEqual(health - SpikeTrap.Damage, Hero.CurrentHealth, "a resting trap hurt");
            yield return Until(() => Hero.CurrentHealth == health - SpikeTrap.Damage * 2, "it never went off again");
        }

        [UnityTest] public IEnumerator RunningJumpingAndDashingGetPastATrap() => Play(Crossing());
        private IEnumerator Crossing()
        {
            var trap = Arm(ClassId.Templar); // The slowest
            Assert.AreEqual(SlowestSpeed(), Config.GetClassTuning(ClassId.Templar).moveSpeedMultiplier, .001f, "another class is slower now, so test that one");
            Vector3 at = trap.transform.position;
            yield return Settle();

            Hero.TeleportTo(at + Vector3.right * 3.5f);
            Mine.Frame.Move = Vector2.left;
            yield return Until(() => Hero.transform.position.x < at.x - 1.3f, "could not walk over the trap");
            Assert.IsFalse(trap.IsReady, "running over it should set it off");
            Mine.Frame.Move = default;
            yield return Until(() => trap.IsReady, "it never got ready again", 20);
            Assert.AreEqual(Hero.MaxHealth, Hero.CurrentHealth, "running straight across should be fast enough");

            Hero.TeleportTo(at + Vector3.right * 3);
            Mine.Frame.Move = Vector2.left;
            yield return Until(() => Hero.transform.position.x < at.x + 1.6f, "did not walk");
            Mine.Frame.JumpPressed = true;
            yield return Until(() => Hero.transform.position.x < at.x - 1.3f, "could not jump over the trap");
            Assert.IsTrue(trap.IsReady, "jumping over it should not set it off");
            Mine.Frame.Move = default;

            // Through spikes that are up. A teleport keeps the fighter's speed, so stop first.
            yield return Settle();
            Hero.TeleportTo(at + Vector3.right * 1.5f);
            yield return Wait(1.2f);
            Assert.IsTrue(trap.IsReady && !trap.Covers(Hero.transform.position), "the dash should start beside the trap");
            Assert.AreEqual(Hero.MaxHealth, Hero.CurrentHealth, "it hurt before the dash");
            Set(trap, "_left", SpikeTrap.Rest + SpikeTrap.Stay);
            Mine.Frame.Move = Vector2.left;
            Mine.Frame.DashPressed = true;
            yield return Until(() => Hero.transform.position.x < at.x - 1.25f, "could not dash through the spikes");
            Assert.IsTrue(trap.IsUp);
            Assert.AreEqual(Hero.MaxHealth, Hero.CurrentHealth, "a dash should get through");
        }

        private static float SlowestSpeed() => ClassCatalog.All.Min(def => Config.GetClassTuning(def.Id).moveSpeedMultiplier);

        [UnityTest] public IEnumerator AGuestsTrapsFollowTheHosts() => Play(GuestTraps());
        private IEnumerator GuestTraps()
        {
            var trap = Arm(ClassId.Ranger);
            yield return Settle();
            var host = new List<float>();
            SpikeTrap.Capture(host);
            CollectionAssert.AreEqual(new[] { 0f, 0f, 0f }, host);
            SpikeTrap.Follow(new List<float> { 0, SpikeTrap.Rest + SpikeTrap.Stay * .5f, 0 });
            yield return Frames(2);
            Assert.IsTrue(trap.IsUp && Spikes(trap).gameObject.activeSelf, "a guest did not see the spikes");
            Assert.AreEqual(0, Spikes(trap).localPosition.y, .001f, "the spikes should be all the way up");
            Assert.AreEqual(1, ArenaBuilder.Instance.GetComponentsInChildren<SpikeTrap>().Count(t => !t.IsReady));
            SpikeTrap.Follow(new List<float> { 0, 0, 0 });
            yield return Frames(2);
            Assert.IsTrue(trap.IsReady && !Spikes(trap).gameObject.activeSelf);
        }

        [UnityTest] public IEnumerator BotsWalkAroundTraps() => Play(Bots());
        private IEnumerator Bots()
        {
            var trap = Arm(ClassId.Templar);
            Vector3 at = trap.transform.position;
            // Past it on the left and on the right, and straight at someone who stands on it.
            foreach (float side in new[] { -.4f, .4f })
            {
                Vector3 spot = at + new Vector3(4, 0, side), goal = at + new Vector3(-4, 0, side);
                for (int i = 0; i < 300 && (goal - spot).magnitude > .3f; i++)
                {
                    spot += SpikeTrap.WayAround(spot, (goal - spot).normalized) * .1f;
                    Assert.IsFalse(trap.Covers(spot), "a bot's way leads over the trap");
                }
                Assert.Less((goal - spot).magnitude, .31f, "a bot never got past the trap");
            }
            Assert.AreEqual(Vector3.zero, SpikeTrap.WayAround(at + Vector3.right * 1.6f, Vector3.left));
            Assert.AreEqual(Vector3.left, SpikeTrap.WayAround(at + Vector3.right * 4, Vector3.left), "the trap is still far away");
            // On it, every way leads off.
            Assert.Greater(SpikeTrap.WayAround(at + Vector3.right * .5f, Vector3.left).x, .9f);
            Assert.AreEqual(Vector3.left, SpikeTrap.WayAround(at, Vector3.left));
            // Relics stay away from traps.
            Assert.IsTrue(SpikeTrap.IsNear(at + Vector3.right * 2, 2.8f) && !SpikeTrap.IsNear(at + Vector3.right * 3, 2.8f));

            // A real bot with a rival on the other side.
            var bot = new BotInputSource();
            Playtest.Control(Hero, bot);
            Hero.TeleportTo(at + new Vector3(4, 0, .3f));
            Rival.TeleportTo(at + new Vector3(-4, 0, .3f));
            yield return Until(() =>
            {
                Set(bot, "_careful", true);
                return (Hero.transform.position - Rival.transform.position).magnitude < 3;
            }, "the bot never got to its rival", 20);
            Assert.AreEqual(Hero.MaxHealth, Hero.CurrentHealth, "a bot that looks where it's going got hurt");
        }
    }
}
