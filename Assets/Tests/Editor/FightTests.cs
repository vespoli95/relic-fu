using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Input;
using RelicRumble.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>A hero and a rival with scripted hands, in a clear lane of arena 1.</summary>
    public abstract class DuelTest : GameTest
    {
        // The same lane as in Playtest.cs.
        protected static readonly Vector3 Here = new(6.5f, 0f, 3.5f), There = new(4f, 0f, 3.5f);

        /// <summary>Holds whatever the test puts in it. Presses last one frame.</summary>
        protected class Hands : IInputSource
        {
            public FighterInputFrame Frame;
            public FighterInputFrame PollInput(FighterController self)
            {
                var now = Frame;
                Frame.LeapPressed = Frame.AbilityPressed = Frame.ThrowPressed = Frame.ThrowReleased = false;
                return now;
            }
        }

        protected FighterController Hero, Rival;
        protected Hands Mine, Theirs;

        protected void Fight(ClassId hero, ClassId rival = ClassId.Templar, bool cover = false, int arena = 1, int walls = 0, int traps = 0)
        {
            Config.arena.arenaPreset = arena;
            Config.arena.pillarCount = cover ? 3 : 0;
            Config.arena.wallCount = cover ? 4 : walls;
            Config.arena.destructibleCrateCount = cover ? 8 : 0;
            Config.arena.trapCount = traps;
            Config.arena.smallMaxFighters = 0;
            Config.match.enableRelicShrines = false;
            Playtest.StartMatch(Match, hero, rival);
            Hero = Match.Fighters[0];
            Rival = Match.Fighters[1];
            Playtest.Control(Hero, Mine = new Hands());
            Playtest.Control(Rival, Theirs = new Hands());
            Hero.TeleportTo(Here);
            Rival.TeleportTo(There);
            Mine.Frame.Aim = Vector2.left;
            Theirs.Frame.Aim = Vector2.right;
        }

        /// <summary>Lets the short protection after a teleport or a hit run out.</summary>
        protected static IEnumerator Settle() => Wait(.8f);
    }

    public class FightTests : DuelTest
    {
        [UnityTest] public IEnumerator TheAttackBarFollowsTheRealAttacks() => Play(AttackBar());
        private IEnumerator AttackBar()
        {
            foreach (var def in ClassCatalog.All)
            {
                Fight(def.Id);
                yield return Settle();
                Mine.Frame.ThrowPressed = Mine.Frame.ThrowHeld = true;
                yield return Wait(.1f);
                Mine.Frame.ThrowHeld = false;
                Mine.Frame.ThrowReleased = true;
                yield return Until(() => Get<float>(Hero, "_primaryCooldownTimer") > 0, $"the {def.Id} did not attack");
                Assert.AreEqual(FighterLevels.AttackWait(def), Get<float>(Hero, "_lastPrimaryCooldownMax"), .0001f, $"the {def.Id} attacks at another speed than the bar says");
            }

            var bandit = ClassCatalog.Get(ClassId.Bandit);
            var ranger = ClassCatalog.Get(ClassId.Ranger);
            Assert.Greater(FighterLevels.Attack(bandit), FighterLevels.Attack(ranger), "two daggers hurt more than quick arrows");
            float before = FighterLevels.Attack(bandit);
            bandit.Tuning.attackSpeedMultiplier *= .8f;
            Assert.Less(FighterLevels.Attack(bandit), before, "slower attacks are weaker");
            // Faster hits than a rival can take add nothing.
            before = FighterLevels.Attack(ranger);
            ranger.Tuning.attackSpeedMultiplier = 3;
            Assert.AreEqual(before, FighterLevels.Attack(ranger), .0001f);
            before = FighterLevels.Recharge(ranger);
            ranger.Tuning.abilityCooldown += 1;
            Assert.Less(FighterLevels.Recharge(ranger), before, "a longer wait has a shorter bar");
            ranger.Tuning.moveSpeedMultiplier = 9;
            Assert.AreEqual(1, FighterLevels.Speed(ranger), "a bar is never more than full");
        }

        [UnityTest] public IEnumerator ShakeAndFlashesCanBeTurnedDown() => Play(Calmer());
        private IEnumerator Calmer()
        {
            var mine = PersonalSettings.Current;
            Fight(ClassId.Templar);
            yield return Settle();
            float Shake(float share)
            {
                mine.shake = share;
                Set(CameraRig.Instance, "_shakeMagnitude", 0f);
                Set(CameraRig.Instance, "_shakeRemaining", 0f);
                CameraRig.Instance.AddShake(1, .2f);
                return Get<float>(CameraRig.Instance, "_shakeMagnitude");
            }
            float full = Shake(1);
            Assert.AreEqual(Config.match.screenShakeIntensity, full, .0001f);
            Assert.AreEqual(full / 2, Shake(.5f), .0001f);
            Assert.AreEqual(0, Shake(0), "the camera still shakes");
            Assert.AreEqual(0, Get<float>(CameraRig.Instance, "_shakeRemaining"));

            var paint = Get<List<Material>>(Rival, "_instanceMaterials").FindAll(m => m != null && m.HasProperty("_Flash"));
            Assert.IsNotEmpty(paint);
            foreach (bool calm in new[] { false, true })
            {
                mine.reducedFlashing = calm;
                int health = Rival.CurrentHealth;
                Rival.ReceiveHit(Hero, Vector3.left, 1, "test");
                Assert.Less(Rival.CurrentHealth, health);
                foreach (var mat in paint)
                    if (calm) Assert.Less(mat.GetFloat("_Flash"), .5f, "the fighter turned white");
                    else Assert.AreEqual(1, mat.GetFloat("_Flash"));
                yield return Settle();
                foreach (var mat in paint) Assert.AreEqual(0, mat.GetFloat("_Flash"), "the flash never ended");
            }

            // The title fight's sparks lose their white centers.
            var actors = new TitleFight.Actor[8];
            var shards = new List<TitleFight.Shard>();
            int Sparks(bool calm)
            {
                mine.reducedFlashing = calm;
                int count = 0;
                for (float t = 2; t < 8; t += .03f)
                {
                    TitleFight.Evaluate(t, actors, shards);
                    count += shards.Count;
                }
                return count;
            }
            Assert.Less(Sparks(true), Sparks(false));
        }

        [UnityTest] public IEnumerator FightersLeap() => Play(Leaps());
        private IEnumerator Leaps()
        {
            Config.movement.dashRecoveryDelay = 1; // Long enough to try again in the meantime.
            Fight(ClassId.Pyromancer);
            Rival.TeleportTo(new Vector3(15, 0, -10)); // Out of the way
            yield return Settle();

            // A tap forward: up and away at once, protected, and half as far as the old dash (6.6 m).
            Vector3 start = Hero.transform.position;
            Mine.Frame.Move = Vector2.left;
            Mine.Frame.LeapPressed = true;
            yield return Frames(1);
            Mine.Frame.Move = default;
            yield return Frames(1);
            Assert.IsTrue(Hero.IsDashing && Hero.IsAirborne && Hero.IsInvulnerable);
            Assert.Greater(Hero.DashCooldownNormalized, 0);
            int health = Hero.CurrentHealth;
            Hero.ReceiveHit(Rival, Vector3.right, 1, "test");
            Assert.AreEqual(health, Hero.CurrentHealth, "a leap should dodge hits");
            yield return Until(() => !Hero.IsAirborne, "never landed", 2);
            Assert.AreEqual(3.3f, start.x - Hero.transform.position.x, .35f, "a leap should go half as far as the dash did");

            // Not again until it has recharged.
            Mine.Frame.LeapPressed = true;
            yield return Frames(4);
            Assert.IsFalse(Hero.IsAirborne, "it leapt before it had recharged");
            yield return Wait(1.2f);
            Assert.AreEqual(0, Hero.DashCooldownNormalized);

            // Standing still, straight up.
            start = Hero.transform.position;
            Mine.Frame.LeapPressed = true;
            yield return Frames(2);
            Assert.IsTrue(Hero.IsAirborne && Hero.IsInvulnerable);
            Assert.IsFalse(Hero.IsDashing, "a leap on the spot went somewhere");
            float top = 0;
            yield return Until(() => { top = Mathf.Max(top, Hero.transform.position.y); return !Hero.IsAirborne; }, "never landed", 2);
            Assert.AreEqual(1.95f, top, .2f, "it should go as high as the old jump");
            Assert.Less(Vector3.Distance(start, Hero.transform.position), .1f, "it did not land where it started");
            Assert.Greater(Hero.DashCooldownNormalized, 0, "going straight up needs to recharge too");

            // Holding the direction all the way. Bots use the same number to see where they would land.
            yield return Wait(1.3f);
            Hero.TeleportTo(Here);
            yield return Settle();
            Mine.Frame.Move = Vector2.left;
            yield return Wait(.3f);
            start = Hero.transform.position;
            Mine.Frame.LeapPressed = true;
            yield return Until(() => Hero.IsAirborne, "did not leap", 1);
            yield return Until(() => !Hero.IsAirborne, "never landed", 2);
            Mine.Frame.Move = default;
            float run = Config.movement.baseMoveSpeed * Hero.Tuning.moveSpeedMultiplier;
            Assert.AreEqual(FighterController.LeapMeters(run), start.x - Hero.transform.position.x, .5f);
        }

        [UnityTest] public IEnumerator ALeapLetsGoOfTheBowAndNeverSlowsAFastFighter() => Play(LeapDetails());
        private IEnumerator LeapDetails()
        {
            Fight(ClassId.Ranger);
            Rival.TeleportTo(new Vector3(15, 0, -10));
            yield return Settle();
            Mine.Frame.ThrowPressed = Mine.Frame.ThrowHeld = true;
            yield return Wait(.2f);
            Assert.Greater(Hero.ChargeNormalized, 0);
            Mine.Frame.ThrowHeld = false;
            Mine.Frame.LeapPressed = true;
            yield return Frames(1);
            Assert.AreEqual(0, Hero.ChargeNormalized, "the bow is still drawn");

            Fight(ClassId.Bandit);
            Rival.TeleportTo(new Vector3(15, 0, -10));
            yield return Settle();
            Config.movement.baseMoveSpeed = 12;
            Mine.Frame.Move = Vector2.left;
            yield return Wait(.35f);
            float before = Get<Vector3>(Hero, "_velocity").magnitude;
            Assert.Greater(before, Config.movement.dashSpeed);
            Mine.Frame.LeapPressed = true;
            yield return Frames(2);
            Assert.IsTrue(Hero.IsDashing);
            Assert.GreaterOrEqual(Get<Vector3>(Hero, "_velocity").magnitude, before - .01f, "the leap slowed them down");
        }

        [UnityTest] public IEnumerator MeleeHitsWhatIsInFrontAndInReach() => Play(Melee());
        private IEnumerator Melee()
        {
            Fight(ClassId.Warlord);
            Rival.TeleportTo(Here + Vector3.left * 1.8f);
            yield return Settle();
            Mine.Frame.Aim = Vector2.right; // Facing away
            yield return Frames(2);
            Mine.Frame.ThrowPressed = true;
            yield return Frames(2);
            Assert.AreEqual(Rival.MaxHealth, Rival.CurrentHealth, "a swing hit something behind the fighter");
            Hero.TeleportTo(Here);
            yield return Wait(1.5f);
            Mine.Frame.Aim = Vector2.left;
            yield return Frames(2);
            Mine.Frame.ThrowPressed = true;
            yield return Frames(3);
            Assert.AreEqual(Rival.MaxHealth - 2, Rival.CurrentHealth, "melee should take 2 health");
            Assert.Greater(Hero.PrimaryCooldownNormalized, 0);
            Rival.Heal();
            Assert.AreEqual(Rival.MaxHealth - 1, Rival.CurrentHealth);
        }

        [UnityTest] public IEnumerator CloseCallsGoToTheAttacker() => Play(CloseCalls());
        private IEnumerator CloseCalls()
        {
            float margin = Config.combat.hitMargin;
            Assert.Greater(margin, 0);
            IEnumerator Swing(Vector3 way, bool hits, string what)
            {
                Hero.TeleportTo(Here);
                Rival.TeleportTo(Here + way);
                yield return Wait(1.5f);
                Hero.TeleportTo(Here);
                while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal();
                yield return Frames(2);
                Mine.Frame.ThrowPressed = true;
                yield return Frames(2);
                Assert.AreEqual(hits, Rival.CurrentHealth < Rival.MaxHealth, what);
            }
            Fight(ClassId.Bandit);
            float reach = Hero.MeleeReach;
            yield return Swing(Vector3.left * (reach + margin * .6f), true, "just out of reach should still hit");
            yield return Swing(Vector3.left * (reach + margin * 2f), false, "the blades are too long");
            // 53 degrees is the edge of the Bandit's swing.
            yield return Swing(Quaternion.Euler(0, 56, 0) * Vector3.left * 1.9f, true, "the edge of the swing should still hit");
            yield return Swing(Quaternion.Euler(0, 75, 0) * Vector3.left * 1.9f, false, "the swing is too wide");
        }

        [UnityTest] public IEnumerator FightersKeepTheirDistance() => Play(Distance());
        private IEnumerator Distance()
        {
            Fight(ClassId.Templar);
            Hero.TeleportTo(There + Vector3.right * 2);
            yield return Settle();
            Mine.Frame.Move = Vector2.left;
            float apart = 9;
            for (float end = Time.time + .6f; Time.time < end; apart = Mathf.Min(apart, Vector3.Distance(Hero.transform.position, Rival.transform.position))) yield return null;
            Assert.That(apart, Is.InRange(1.03f, 1.2f), "two fighters should stop a body's width apart");
        }

        [UnityTest] public IEnumerator AWardBlocksOneHitAndSendsShotsBack() => Play(Ward());
        private IEnumerator Ward()
        {
            Fight(ClassId.Ranger);
            yield return Settle();
            Rival.GrantAegisWard(5);
            Assert.IsTrue(Rival.HasAegisWard);
            Assert.Greater(Rival.AbilityActiveSecondsRemaining, 4);
            Rival.ReceiveHit(Hero, Vector3.left, 2, "test");
            Assert.AreEqual(Rival.MaxHealth, Rival.CurrentHealth);
            Assert.IsFalse(Rival.HasAegisWard, "a ward should break after one hit");

            Rival.GrantAegisWard(5);
            var shot = CombatProjectile.Spawn(Hero, ProjectileKind.Arrow, Hero.MuzzleWorldPosition, Vector3.left, 20, 20, 1, "test");
            yield return Until(() => shot == null || shot.Owner == Rival, "the shot was not reflected", 2);
            Assert.AreEqual(1, Match.Slots[1].MatchDeflects);
            yield return Until(() => Hero.CurrentHealth < Hero.MaxHealth, "the reflected shot did not hit its owner", 2);
            Assert.AreEqual(Rival.MaxHealth, Rival.CurrentHealth);
        }

        [UnityTest] public IEnumerator AFullDrawHitsHarderThanAQuickShot() => Play(Bow());
        private IEnumerator Bow()
        {
            Fight(ClassId.Ranger);
            yield return Settle();
            Mine.Frame.ThrowHeld = true;
            yield return Frames(3);
            Assert.That(Hero.ChargeNormalized, Is.InRange(.01f, .5f));
            Mine.Frame.ThrowHeld = false;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "a quick shot missed", 2);
            Assert.AreEqual(Rival.MaxHealth - 1, Rival.CurrentHealth);
            Rival.Heal();

            Hero.TeleportTo(Here);
            Rival.TeleportTo(There);
            yield return Wait(1.5f);
            Mine.Frame.ThrowHeld = true;
            yield return Until(() => Hero.ChargeNormalized >= 1, "the bow never drew fully", 3);
            Mine.Frame.ThrowHeld = false;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "a full draw missed", 2);
            Assert.AreEqual(Rival.MaxHealth - 2, Rival.CurrentHealth);
        }

        [UnityTest] public IEnumerator AnAmbushHitsHardAndEndsStealth() => Play(Ambush());
        private IEnumerator Ambush()
        {
            Fight(ClassId.Bandit);
            Rival.TeleportTo(Here + Vector3.left * 1.6f);
            yield return Settle();
            Mine.Frame.AbilityPressed = true;
            yield return Until(() => Hero.IsStealthed, "did not vanish", 1);
            Mine.Frame.ThrowPressed = true;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the ambush missed", 1);
            Assert.AreEqual(Rival.MaxHealth - FighterController.AmbushDamage, Rival.CurrentHealth);
            Assert.IsFalse(Hero.IsStealthed, "attacking should end stealth");
            yield return Settle();
            Rival.ReceiveLethalHit(Hero, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.RoundOver, "the round did not end", 1);
            Assert.AreEqual(1, Match.Slots[0].MatchKills);
            StringAssert.Contains("felled", Match.KillFeedText);
        }

        [UnityTest] public IEnumerator StealthAndSlowsWearOff() => Play(WearOff());
        private IEnumerator WearOff()
        {
            Fight(ClassId.Bandit);
            yield return Settle();
            Hero.ActivateStealth(.3f);
            Hero.ApplySlow(.3f, .4f);
            Assert.IsTrue(Hero.IsStealthed);
            Mine.Frame.Move = Vector2.right;
            yield return Wait(.25f);
            float slow = Hero.transform.position.x - Here.x;
            yield return Wait(.4f);
            Assert.IsFalse(Hero.IsStealthed);
            Hero.TeleportTo(Here);
            yield return Wait(.25f);
            Assert.Greater(Hero.transform.position.x - Here.x, slow, "the slow never wore off");
        }

        [UnityTest] public IEnumerator TheStrongestSlowCounts() => Play(Slows());
        private IEnumerator Slows()
        {
            Fight(ClassId.Bandit);
            yield return Settle();
            Hero.ApplySlow(.4f, .5f);
            Hero.ApplySlow(.7f, 1.2f);
            Assert.AreEqual(.4f, Get<float>(Hero, "_slowFactor"), "a weak slow replaced a strong one");
            yield return Wait(.7f);
            Assert.AreEqual(.7f, Get<float>(Hero, "_slowFactor"), "the weak slow should go on after the strong one");
            yield return Wait(.7f);
            Assert.AreEqual(1f, Get<float>(Hero, "_slowFactor"), "the slows never wore off");
        }

        [UnityTest] public IEnumerator AVolleyUpCloseLandsItsStrongArrow() => Play(VolleyUpClose());
        private IEnumerator VolleyUpClose()
        {
            Fight(ClassId.Ranger);
            Hero.TeleportTo(There + Vector3.right * 1.2f);
            yield return Settle();
            Mine.Frame.AbilityPressed = true;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the volley missed", 1);
            Assert.AreEqual(Rival.MaxHealth - 2, Rival.CurrentHealth);
        }

        private static ClassId[] Shooters => ClassCatalog.All.Where(c => !c.IsMelee).Select(c => c.Id).ToArray();

        [UnityTest] public IEnumerator ShotsHitARivalWhoStandsClose([ValueSource(nameof(Shooters))] ClassId id) => Play(PointBlank(id));
        private IEnumerator PointBlank(ClassId id)
        {
            Fight(id);
            // As close as two fighters can stand.
            Hero.TeleportTo(There + Vector3.right * 1.13f);
            yield return Settle();
            Mine.Frame.ThrowPressed = Mine.Frame.ThrowHeld = true;
            yield return Frames(2);
            Mine.Frame.ThrowHeld = false;
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the shot went past a rival at arm's length", 1);
        }

        [UnityTest] public IEnumerator RangerBotsFirePowerArrows() => Play(BotBow());
        private IEnumerator BotBow()
        {
            Assert.AreEqual(.55f, Config.match.botDifficulty, "this is about the difficulty players start with");
            Fight(ClassId.Ranger);
            Playtest.Control(Hero, new RelicRumble.AI.BotInputSource());
            yield return Until(() =>
            {
                while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal();
                return CombatProjectile.AllActive.Any(shot => Get<string>(shot, "_sourceLabel") == "Power Arrow");
            }, "a Ranger bot never drew its bow fully", 30);
        }

        [UnityTest] public IEnumerator TeammatesCantHurtEachOther() => Play(Teammates());
        private IEnumerator Teammates()
        {
            Config.match.teamMode = true;
            Config.match.friendlyFire = false;
            Config.arena.arenaPreset = 1;
            // Seats alternate teams, so the first and third fight together.
            Playtest.StartMatch(Match, ClassId.Pyromancer, ClassId.Ranger, ClassId.Priest);
            Hero = Match.Fighters[0];
            var friend = Match.Fighters[2];
            foreach (var fighter in Match.Fighters) Playtest.Control(fighter, new Hands());
            yield return Settle();
            Assert.IsTrue(Hero.IsProtectedAlly(friend));
            Assert.IsFalse(Hero.IsProtectedAlly(Match.Fighters[1]) || Hero.IsProtectedAlly(Hero) || Hero.IsProtectedAlly(null));
            friend.ReceiveHit(Hero, Vector3.left, 1, "test");
            Assert.AreEqual(friend.MaxHealth, friend.CurrentHealth);
            Config.match.friendlyFire = true;
            friend.ReceiveHit(Hero, Vector3.left, 1, "test");
            Assert.AreEqual(friend.MaxHealth - 1, friend.CurrentHealth);
        }

        [UnityTest] public IEnumerator HazardsHurtRivalsButNotTheirOwner() => Play(Hazards());
        private IEnumerator Hazards()
        {
            Fight(ClassId.Pyromancer);
            yield return Settle();
            HazardZone.SpawnFireEmber(There, Hero, 1.4f, .5f);
            HazardZone.SpawnFireEmber(Here, Hero, 1.4f, .5f);
            yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, "the fire did not burn", 1);
            Assert.AreEqual(Hero.MaxHealth, Hero.CurrentHealth, "a fire burned its owner");
            yield return Until(() => Object.FindObjectsByType<HazardZone>().Length == 0, "the fires never went out", 4);

            Rival.TeleportTo(There);
            yield return Settle();
            HazardZone.SpawnBrambleSnare(There, Hero, 2, 1, .3f);
            Theirs.Frame.Move = Vector2.left;
            yield return Wait(.3f);
            float snared = There.x - Rival.transform.position.x;
            yield return Wait(1.2f);
            Rival.TeleportTo(There);
            yield return Wait(.3f);
            Assert.Greater(There.x - Rival.transform.position.x, snared * 1.3f, "the brambles did not slow");

            Theirs.Frame.Move = default;
            Rival.TeleportTo(There);
            yield return Settle();
            int before = Rival.CurrentHealth;
            HazardZone.SpawnWraithDecoy(There + Vector3.right, Hero, 5);
            yield return Until(() => Rival.CurrentHealth < before, "the wraith did not explode near a rival", 2);
            HazardZone.SpawnWraithDecoy(There, Hero, 5);
            HazardZone.ClearAll();
            yield return Frames(2);
            Assert.IsEmpty(Object.FindObjectsByType<HazardZone>());
        }

        [UnityTest] public IEnumerator ShotsBreakCratesAndSetOffBarrels() => Play(Cover());
        private IEnumerator Cover()
        {
            // Sunken Moat Keep has the most crates and barrels.
            Fight(ClassId.Pyromancer, cover: true, arena: 2);
            var aside = new Vector3(2, 0, -11);
            Rival.TeleportTo(aside);
            yield return Settle();
            var crates = Object.FindObjectsByType<DestructibleCrate>().OrderByDescending(c => c.transform.position.x).ToArray();
            Assert.Greater(crates.Length, 2);
            uint standing = DestructibleCrate.Standing();
            int i = 0;
            // An arrow stops at a crate, and a charged one goes through.
            foreach (var kind in new[] { ProjectileKind.Arrow, ProjectileKind.ChargedArrow, ProjectileKind.Fireball })
            {
                var crate = crates[i++];
                var from = crate.transform.position + new Vector3(0, .85f, -1.1f);
                var shot = CombatProjectile.Spawn(Hero, kind, from, Vector3.forward, 15, 12, 1, "test");
                yield return Until(() => crate == null, $"{kind} did not break a crate", 1);
                Assert.AreEqual(kind == ProjectileKind.ChargedArrow, shot != null, $"{kind} after a crate");
                CombatProjectile.ClearAll();
            }
            Assert.AreNotEqual(standing, DestructibleCrate.Standing());

            var barrel = Object.FindObjectsByType<AlchemistBarrel>().OrderByDescending(b => b.transform.position.x).First();
            var at = barrel.transform.position;
            // Too far for the fireball itself, so that only the barrel's blast can hurt.
            Rival.TeleportTo(at + Vector3.left * 2.7f);
            yield return Settle();
            int before = Rival.CurrentHealth;
            CombatProjectile.Spawn(Hero, ProjectileKind.Fireball, at + new Vector3(0, .85f, -1.2f), Vector3.forward, 15, 12, 1, "test");
            yield return Until(() => Rival.CurrentHealth < before, "the barrel did not explode", 2);
            var frames = new System.Collections.Generic.List<Net.BarrelFrame>();
            AlchemistBarrel.Capture(frames);
            Assert.IsTrue(frames.Any(b => !b.Alive));
            // Barrels come back when nobody stands in the way.
            Rival.TeleportTo(aside);
            Config.match.roundTimeSeconds = 180;
            yield return Until(() => { frames.Clear(); AlchemistBarrel.Capture(frames); return frames.All(b => b.Alive); }, "the barrel never came back", 30);
        }

        [UnityTest] public IEnumerator EveryShotFliesAndFades() => Play(Shots());
        private IEnumerator Shots()
        {
            Fight(ClassId.Necromancer);
            yield return Settle();
            foreach (ProjectileKind kind in System.Enum.GetValues(typeof(ProjectileKind)))
            {
                // Let the push from the last hit run out before lining up again.
                yield return Settle();
                Hero.TeleportTo(Here);
                Rival.TeleportTo(There);
                yield return Wait(.3f);
                while (Rival.CurrentHealth < Rival.MaxHealth) Rival.Heal();
                CombatProjectile.Spawn(Hero, kind, Hero.MuzzleWorldPosition, Vector3.left, 16, 14, 1, "test");
                yield return Until(() => Rival.CurrentHealth < Rival.MaxHealth, kind + " did not hit", 2);
            }
            Rival.TeleportTo(new Vector3(-12, 0, -8));
            foreach (var kind in new[] { ProjectileKind.Fireball, ProjectileKind.Arrow })
            {
                var shot = CombatProjectile.Spawn(Hero, kind, Hero.MuzzleWorldPosition, Vector3.back, 16, 4, 1, "test");
                yield return Until(() => shot == null, kind + " never ran out", 3);
            }
            // Straight at a wall, which ends it early.
            var last = CombatProjectile.Spawn(Hero, ProjectileKind.Ice, Hero.MuzzleWorldPosition, Vector3.right, 30, 400, 1, "test");
            yield return Until(() => last == null, "a shot went through the outer wall", 3);
        }

        [UnityTest] public IEnumerator AbilitiesSoundDifferentAndDoNotShoutTheirNames() => Play(OwnSounds());
        private IEnumerator OwnSounds()
        {
            var heard = new HashSet<string>();
            foreach (var def in ClassCatalog.All)
            {
                Fight(def.Id);
                Rival.TeleportTo(new Vector3(15, 0, -10)); // Nobody gets hit, so only the ability itself is heard.
                yield return Settle();
                var overlay = Object.FindAnyObjectByType<FloatingTextOverlay>();
                var entries = Get<IList>(overlay, "_entries");
                entries.Clear();
                var voices = Get<List<AudioSource>>(SoundFX.Instance, "_voices");
                foreach (var voice in voices) voice.clip = null;
                Assert.IsTrue(Hero.GetComponent<ClassAbilityRunner>().TryActivate(), def.Id + " did not use its ability");
                var played = voices.FindAll(voice => voice.clip != null);
                Assert.AreEqual(1, played.Count, def.Id + "'s ability should make one sound");
                string sound = played[0].clip.name;
                Assert.IsTrue(heard.Add(sound), $"{def.Id} shares the sound \"{sound}\"");
                string name = Words.Show(Words.Upper(def.Tuning.abilityName));
                foreach (var entry in entries)
                    StringAssert.DoesNotContain(name, Get<GUIContent>(entry, "Text").text.ToUpperInvariant(), def.Id.ToString());
                Match.ReturnToLobby();
                yield return Frames(2);
            }
        }

        [UnityTest] public IEnumerator ASlamSendsShotsBack() => Play(Slam());
        private IEnumerator Slam()
        {
            Fight(ClassId.Templar, ClassId.Ranger);
            yield return Settle();
            var shot = CombatProjectile.Spawn(Rival, ProjectileKind.Arrow, Here + new Vector3(-1.6f, .85f, 0), Vector3.right, 1, 30, 1, "test");
            Mine.Frame.AbilityPressed = true;
            yield return Until(() => shot != null && shot.Owner == Hero, "the slam did not deflect a shot", 1);
        }

        [UnityTest] public IEnumerator TheFighterSizeFollowsTheSlider() => Play(Size());
        private IEnumerator Size()
        {
            Fight(ClassId.Witch);
            Config.arena.fighterScale = 1.2f;
            yield return Frames(3);
            Assert.AreEqual(1.2f, Hero.FighterScale, .001f);
        }
    }
}
