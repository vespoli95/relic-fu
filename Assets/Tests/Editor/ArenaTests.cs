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
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>What the arenas do to fighters.</summary>
    public class ArenaTests : DuelTest
    {
        private static int[] Arenas => Enumerable.Range(1, ArenaThemeBlueprints.Count).ToArray();

        [UnityTest] public IEnumerator EveryArenaShowsItsOwnProps() => Play(Props());
        private IEnumerator Props()
        {
            foreach (int arena in Arenas)
            {
                Config.arena.arenaPreset = arena;
                ArenaBuilder.Instance.BuildArena();
                yield return null; // The last arena is gone after this frame.
                // Some arenas have no plants or no fountain.
                foreach (var (model, part) in new[] { ("banner", "Cloth"), ("foliage0", "Plant"), ("spout", "Jets"), ("portal", "Veil") })
                    if (Resources.Load($"Props/{arena}/{model}") != null)
                        Assert.IsNotNull(GameObject.Find(part), $"{ArenaThemeBlueprints.Get(arena).Name} still has the shared {model}");
            }
        }

        [UnityTest] public IEnumerator EveryArenaIsACastle([ValueSource(nameof(Arenas))] int arena) => Play(Castle(arena));
        private IEnumerator Castle(int id)
        {
            Fight(ClassId.Ranger, arena: id);
            var bp = ArenaThemeBlueprints.Get(id);
            foreach (int small in new[] { 0, 8 })
            {
                Config.arena.smallMaxFighters = small;
                ArenaBuilder.Instance.BuildArena();
                Assert.AreEqual(small > 0, ArenaBuilder.IsSmall);
                float w = ArenaBuilder.Width, d = ArenaBuilder.Depth;
                Vector3 gate = ArenaBuilder.Instance.Gate, gatehouse = default;
                string place = $"{bp.Name}, {w} m wide: ";
                var castle = ArenaBuilder.Instance.GetComponentsInChildren<Transform>().Single(t => t.name == "Castle");
                Assert.IsEmpty(castle.GetComponentsInChildren<Collider>(), place + "the castle is only for show");

                // A building may lean over the edge of the floor by less than a fighter's own width.
                bool OnFloor(Vector3 at, float inwards) => new[] { Vector3.zero, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }
                    .All(side => Physics.Raycast(new Vector3(at.x, 5, at.z) + side * inwards, Vector3.down, 10, 1 << 1));
                // Where the camera stands when it shows the whole arena. See CameraRig.
                var eye = Quaternion.Euler(58, 0, 0) * Vector3.back * (small > 0 ? 38 : 50);
                var standing = new System.Collections.Generic.List<(string name, Bounds box)>();
                foreach (var part in bp.Castle)
                {
                    var at = ArenaCastle.PlaceOf(part, w, d);
                    if (part.Model == "gatehouse") gatehouse = at;
                    var shown = castle.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == part.Model && (r.transform.position - at).magnitude < .01f);
                    Assert.IsNotNull(shown, $"{place}there is no {part.Model} at {at}");
                    var box = shown.bounds;
                    Assert.Greater(box.size.y, 1.5f, $"{place}the {part.Model} has no model");
                    for (float x = 0; x <= 1; x += .125f)
                    for (float z = 0; z <= 1; z += .125f)
                        Assert.IsFalse(OnFloor(new Vector3(Mathf.Lerp(box.min.x, box.max.x, x), 0, Mathf.Lerp(box.min.z, box.max.z, z)), .5f), $"{place}the {part.Model} stands on the floor");
                    // The border wall already hides about a metre.
                    foreach (float x in new[] { box.min.x, box.center.x, box.max.x })
                    foreach (float z in new[] { box.min.z, box.max.z })
                    {
                        var way = new Vector3(x, box.max.y, z) - eye;
                        Assert.IsFalse(OnFloor(eye - way * (eye.y / way.y), 1), $"{place}the {part.Model} hides the floor");
                    }
                    foreach (var other in standing)
                        Assert.IsFalse(box.Intersects(other.box), $"{place}the {part.Model} runs into the {other.name}");
                    standing.Add((part.Model, box));
                    // The barbican's towers stand beside the road, and the bridge comes down between them.
                    if (part.Model != "barbican")
                        Assert.IsTrue(box.min.z > gate.z || box.min.x > gate.x + 1.65f || box.max.x < gate.x - 1.65f, $"{place}the {part.Model} blocks the road");
                }

                // Nothing stands between the camera and the portcullis: no prop, and none of the wall that was there.
                foreach (var other in ArenaBuilder.Instance.GetComponentsInChildren<MeshRenderer>())
                {
                    var box = other.bounds;
                    if (box.max.y < .1f || other.transform.IsChildOf(castle) || other.name.StartsWith("AmbientMote")) continue;
                    if (other.name.StartsWith("RunePillar_")) box.max = new Vector3(box.max.x, box.max.y * .75f, box.max.z); // They get narrower at the top.
                    foreach (float x in new[] { -1f, 0, 1 })
                    foreach (float y in new[] { 1f, 1.6f, 2.1f })
                    {
                        var way = gatehouse + new Vector3(x, y, -.2f) - eye;
                        Assert.IsFalse(box.IntersectRay(new Ray(eye, way), out float far) && far < way.magnitude, $"{place}{other.name} hides the portcullis");
                    }
                }

                // The old gatehouse and corner towers made way.
                foreach (var t in ArenaBuilder.Instance.GetComponentsInChildren<Transform>())
                    Assert.IsFalse(t.name == "GateRecess" || t.name == "DruidMossCap" || t.name.StartsWith("CornerTower_"), $"{place}the old {t.name} is still there");
                Assert.GreaterOrEqual(castle.GetComponentsInChildren<MeshRenderer>().Count(r => r.name == "corner"), 4);

                // Battlements run along every wall, and stop at the gates.
                var teeth = castle.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("curtain")).ToArray();
                bool HasTeeth(Vector3 at) => teeth.Any(t => { var p = t.InverseTransformPoint(at); return Mathf.Abs(p.x) < 1.21f && Mathf.Abs(p.z) < .5f; });
                for (int i = 0; i < bp.Polygon.Length; i++)
                {
                    Vector2 a = bp.Polygon[i], b = bp.Polygon[(i + 1) % bp.Polygon.Length];
                    Vector3 from = new(a.x * w, 0, -a.y * d), to = new(b.x * w, 0, -b.y * d), along = (to - from).normalized;
                    var onWall = Vector3.Cross(along, Vector3.up) * (.57f * w / 41);
                    for (float far = 1; far < (to - from).magnitude - 1; far += .5f)
                    {
                        var at = from + along * far + onWall;
                        if ((at - gate).magnitude < 3 || (at - gatehouse).magnitude < 3.6f) continue;
                        Assert.IsTrue(HasTeeth(at), $"{place}there are no battlements at {at}");
                    }
                }
                Assert.IsFalse(HasTeeth(gate + Vector3.back * .6f), place + "battlements stand in the drawbridge's opening");
                Assert.IsFalse(HasTeeth(gatehouse + Vector3.forward * .6f), place + "battlements stand in the gatehouse");
                yield return null;
            }
        }

        [UnityTest] public IEnumerator AMoatGoesAroundEveryArenaOnLand([ValueSource(nameof(Arenas))] int arena) => Play(Moated(arena));
        private IEnumerator Moated(int id)
        {
            Fight(ClassId.Ranger, arena: id);
            var bp = ArenaThemeBlueprints.Get(id);
            foreach (int small in new[] { 0, 8 })
            {
                Config.arena.smallMaxFighters = small;
                ArenaBuilder.Instance.BuildArena();
                yield return null;
                yield return null; // What floats has moved to where it floats now.
                string place = $"{bp.Name}, {ArenaBuilder.Width} m wide: ";
                var arena = ArenaBuilder.Instance;
                var moat = arena.GetComponentInChildren<ArenaMoat>();
                if (id == 2 || id == 6)
                {
                    Assert.IsNull(moat, place + "it already stands in the sea");
                    continue;
                }
                Assert.IsNotNull(moat, place + "there is no moat");
                Assert.IsEmpty(moat.GetComponentsInChildren<Collider>(), place + "the moat is only for show");
                foreach (string part in new[] { "Ground", "Banks", "Water" })
                    Assert.Greater(moat.transform.Find(part).GetComponent<MeshFilter>().sharedMesh.vertexCount, 100, place + "the moat has no " + part);

                // The water stays off the floor and below it.
                var water = moat.transform.Find("Water").GetComponent<MeshFilter>().sharedMesh;
                var points = water.vertices;
                foreach (var at in points)
                    Assert.IsTrue(at.y < -.3f && !Physics.Raycast(new Vector3(at.x, 5, at.z), Vector3.down, 10, 1 << 1), $"{place}there is water on the floor at {at}");
                // Whichever way you leave, you come to the water.
                var triangles = water.triangles;
                bool Wet(Vector2 at)
                {
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        float Side(int a, int b) => (points[triangles[i + b]].x - points[triangles[i + a]].x) * (at.y - points[triangles[i + a]].z) -
                            (points[triangles[i + b]].z - points[triangles[i + a]].z) * (at.x - points[triangles[i + a]].x);
                        if (Side(0, 1) <= .001f && Side(1, 2) <= .001f && Side(2, 0) <= .001f) return true;
                    }
                    return false;
                }
                for (int angle = 0; angle < 360; angle += 3)
                {
                    var way = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    float far = 0;
                    while (far < 60 && moat.Beyond(way.x * far, way.y * far) < ArenaMoat.Width * .5f) far += .1f;
                    Assert.IsTrue(far < 60 && Wet(way * far), $"{place}the moat has a gap at {way * far}");
                }
                // The lowered bridge lies on both banks.
                foreach (float x in new[] { -1.4f, 0, 1.4f })
                {
                    float hinge = arena.Gate.z - Drawbridge.Hinge;
                    Assert.LessOrEqual(moat.Beyond(arena.Gate.x + x, hinge), 0, place + "the drawbridge starts in the water");
                    Assert.GreaterOrEqual(moat.Beyond(arena.Gate.x + x, hinge - Drawbridge.Length), ArenaMoat.Width, place + "the drawbridge is too short");
                }
                // It goes around the buildings, and nothing else is left standing in it.
                foreach (var part in bp.Castle.Where(p => p.Model != "barbican" && p.Model != "bartizan"))
                {
                    var at = ArenaCastle.PlaceOf(part, ArenaBuilder.Width, ArenaBuilder.Depth);
                    Assert.Less(moat.Beyond(at.x, at.z), 0, $"{place}the {part.Model} stands in the water");
                }
                foreach (var t in arena.GetComponentsInChildren<Transform>())
                {
                    Assert.IsFalse(t.name is "CastleTerraceStep" or "RuinMossTerrace" or "HarborSeaWallBase" or "SanctumPlinth" or "LeylineHaloOuter", $"{place}the old {t.name} is still there");
                    if (t.parent != null && t.parent.name == "Stretched" && ArenaCastle.Outside.Any(o => t.name.StartsWith(o)))
                        Assert.Greater(moat.Beyond(t.position.x, t.position.z), ArenaMoat.Width, $"{place}{t.name} stands in the water");
                }
            }
        }

        [UnityTest] public IEnumerator NewArenasOpenThroughTheGate([Values(11,12,13,14)] int id) => Play(Opening(id));
        private IEnumerator Opening(int id)
        {
            Config.arena.arenaPreset = id;
            Config.match.entranceSeconds = 7;
            Config.match.roundStartCountdown = 3;
            foreach (int count in new[] { 4, 8 })
            {
                Playtest.Seat(Match, ClassCatalog.All.Take(count).Select(def => def.Id).ToArray());
                Match.StartNewMatch();
                var arena = ArenaBuilder.Instance;
                var bridge = arena.GetComponentInChildren<Drawbridge>();
                Assert.IsNotNull(arena.GetComponentInChildren<ArenaMoat>());
                Assert.AreEqual(7f, Match.EntranceRemaining);
                var crossed = new HashSet<int>();
                yield return Until(() =>
                {
                    foreach (var fighter in Match.Fighters)
                    {
                        var at = fighter.transform.position;
                        float outside = arena.Gate.z - at.z;
                        if (outside > Drawbridge.Hinge && outside < Drawbridge.Hinge + Drawbridge.Length)
                        {
                            Assert.Less(Mathf.Abs(at.x - arena.Gate.x), Drawbridge.HalfWidth);
                            Assert.Greater(Entrance.BridgeAt(Match.EntranceElapsed, count), .9f);
                            crossed.Add(fighter.SlotIndex);
                        }
                        if (outside < -.1f) Assert.IsFalse(arena.OverGap(at) || arena.IsInMoat(at));
                    }
                    return Match.EntranceRemaining <= 0;
                }, "The opening walk never ended", 20);
                Assert.AreEqual(count, crossed.Count);
                Assert.AreEqual(0f, bridge.Open);
                foreach (var fighter in Match.Fighters)
                    Assert.Less(Vector3.Distance(fighter.transform.position, arena.GetSpawnPoint(fighter.SlotIndex)), .05f);
                Match.StartNextRound();
                Assert.AreEqual(0f, Match.EntranceRemaining);
                Match.ReturnToLobby();
                yield return null;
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

        private static readonly int[] Seals = { 5, 6, 7, 10 };

        [UnityTest] public IEnumerator EveryRuneDoesItsJob([ValueSource(nameof(Seals))] int arena) => Play(Rune(arena));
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
            int health = Hero.CurrentHealth;
            Set(rune, "_remaining", 0f);
            yield return Frames(2);
            switch (bp.Rune)
            {
                case "frost": Assert.Less(Get<float>(Hero, "_slowFactor"), 1); break;
                case "sand": Assert.Less(Get<float>(Hero, "_slowFactor"), 1); break;
                case "lava": case "storm": Assert.AreEqual(health - 1, Hero.CurrentHealth); break;
                default: Assert.Fail("no test for the rune " + bp.Rune); break;
            }
            Assert.Greater(Get<float>(rune, "_remaining"), 0, "the rune should rest after use");
            yield return Wait(.6f);
        }

        [UnityTest] public IEnumerator OnlyDangerousSealsAreLeft() => Play(OnlyDanger());
        private IEnumerator OnlyDanger()
        {
            foreach (int arena in Arenas)
            {
                Config.arena.arenaPreset = arena;
                ArenaBuilder.Instance.BuildArena();
                yield return null; // The last arena is gone after this frame.
                var bp = ArenaThemeBlueprints.Get(arena);
                int seals = Object.FindObjectsByType<ArenaRune>().Length;
                Assert.AreEqual(bp.Pads.Length, seals, bp.Name);
                Assert.AreEqual(Seals.Contains(arena), seals > 0 && bp.Hazard, bp.Name + " has the wrong seals");
            }
        }

        [UnityTest] public IEnumerator AGuestsSealsFollowTheHosts() => Play(GuestSeals());
        private IEnumerator GuestSeals()
        {
            Fight(ClassId.Ranger, arena: 5);
            yield return Settle();
            var seals = Object.FindObjectsByType<ArenaRune>();
            foreach (var seal in seals) Set(seal, "_remaining", 2f);
            var host = new List<float>();
            ArenaRune.Capture(host);
            Assert.AreEqual(seals.Length, host.Count);
            ArenaRune.Follow(host.Select(_ => 1.5f).ToList());
            foreach (var seal in seals)
            {
                Assert.AreEqual(1.5f, Get<float>(seal, "_remaining"));
                Assert.IsNull(Get<Transform[]>(seal, "_shards"), "a seal erupted too early");
            }
            // The host's timer starts over when its seal erupts.
            ArenaRune.Follow(host.Select(_ => 5f).ToList());
            foreach (var seal in seals) Assert.IsTrue(Get<Transform[]>(seal, "_shards").All(s => s.gameObject.activeSelf), "a guest did not see the eruption");
            yield return Wait(.6f);
            foreach (var seal in seals) Assert.IsFalse(Get<Transform[]>(seal, "_shards").Any(s => s.gameObject.activeSelf), "an eruption never ended");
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

        [UnityTest] public IEnumerator TheFountainIsOnlyForShow([Values(1, 3, 4)] int arena) => Play(Fountain(arena));
        private IEnumerator Fountain(int arena)
        {
            Fight(ClassId.Ranger, arena: arena);
            var fountain = Object.FindAnyObjectByType<SunstoneFountain>();
            Vector3 at = fountain.transform.position;
            Assert.IsFalse(fountain.transform.Find("Crystal").gameObject.activeInHierarchy, "the crystal looks like something to pick up");
            Assert.IsTrue(SunstoneFountain.IsNear(at + Vector3.right * 2, 3) && !SunstoneFountain.IsNear(at + Vector3.right * 4, 3));
            yield return Settle();
            Hero.TeleportTo(at);
            Rival.TeleportTo(at + Vector3.right * 4);
            var turned = fountain.transform.Find("Water").localRotation;
            yield return Wait(.3f);
            Vector3 rival = Rival.transform.position;
            // The old one gave a shield and a blast after 1.6 seconds.
            float until = Time.time + 2.2f;
            while (Time.time < until)
            {
                Assert.IsFalse(Hero.HasAegisWard, "the fountain still gives a shield");
                yield return null;
            }
            Assert.Less((Rival.transform.position - rival).magnitude, .1f, "the fountain still pushes rivals away");
            Assert.Greater(Quaternion.Angle(turned, fountain.transform.Find("Water").localRotation), 1, "the water stands still");
        }

        [UnityTest] public IEnumerator FightersLeapOverAWallAndCutItDown() => Play(Wall());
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
            Mine.Frame.LeapPressed = true;
            yield return Until(() => Vector3.Dot(Hero.transform.position - at, across) > 1.2f, "could not leap over the wall", 2);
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

        [UnityTest] public IEnumerator TowersBreakLikeWalls() => Play(Towers());
        private IEnumerator Towers()
        {
            Fight(ClassId.Ranger, cover: true);
            var arena = ArenaBuilder.Instance;
            Rival.TeleportTo(new Vector3(15, 0, -10));
            var towers = arena.GetComponentsInChildren<BreakableWall>().Where(w => w.IsTower).ToArray();
            Assert.AreEqual(ArenaThemeBlueprints.Get(1).KeepPillars.Length, towers.Length);
            var tower = towers[0];
            var at = tower.transform.position;
            var look = GameObject.Find("RunePillar_" + tower.name.Substring("Pillar_".Length)).transform;
            var upright = look.localRotation;
            Assert.AreNotEqual(Vector2.zero, arena.WayIntoView(at + Vector3.forward * 1.6f));

            // An arrow is a hit too, and it stops there.
            var arrow = CombatProjectile.Spawn(Hero, ProjectileKind.Arrow, at + new Vector3(0, .85f, -2.2f), Vector3.forward, 15, 12, 1, "test");
            yield return Until(() => arrow == null, "the arrow flew through the tower", 1);
            Assert.AreEqual(BreakableWall.Strength - 1, tower.Left);
            Assert.Greater(Quaternion.Angle(upright, look.localRotation), 3, "a damaged tower should look damaged");
            yield return Wait(.3f);
            BreakableWall.HitNear(at + Vector3.back * 1.2f, .6f);
            yield return Wait(.3f);
            Assert.IsTrue(Physics.CheckSphere(at + Vector3.up, .3f, 1 << 0), "it fell too early");
            BreakableWall.HitNear(at + Vector3.back * 1.2f, .6f);
            Assert.AreEqual(0, tower.Left);
            yield return Frames(2);
            Assert.IsFalse(look.gameObject.activeSelf || Physics.CheckSphere(at + Vector3.up, .3f, 1 << 0), "the broken tower is still there");
            Assert.AreEqual(Vector2.zero, arena.WayIntoView(at + Vector3.forward * 1.6f), "a broken tower hides nobody");

            // Guests get them after the walls.
            int bit = arena.GetComponentsInChildren<BreakableWall>(true).Count(w => !w.IsTower) * 2;
            Assert.AreEqual(0u, BreakableWall.Capture() >> bit & 3);
            Assert.AreEqual(3u, BreakableWall.Capture() >> bit + 2 & 3);
            BreakableWall.Follow(BreakableWall.Capture() & ~(3u << bit + 2));
            Assert.AreEqual(0, towers[1].Left);
            Assert.IsFalse(towers[1].gameObject.activeSelf);
        }

        [UnityTest] public IEnumerator RelicsStayDryAndNeverShareASpot([Values(1, 2, 6, 8)] int id) => Play(RelicSpots(id));
        private IEnumerator RelicSpots(int id)
        {
            foreach (int small in new[] { 0, 8 })
            {
                Fight(ClassId.Ranger, cover: true, arena: id);
                Config.arena.smallMaxFighters = small;
                var arena = ArenaBuilder.Instance;
                arena.BuildArena();
                yield return null;
                var spots = new System.Collections.Generic.List<Vector3>();
                for (int tries = 0; spots.Count < 25 && tries < 300; tries++)
                    if (Match.TryFindRelicSpot(out var spot)) spots.Add(spot);
                Assert.AreEqual(25, spots.Count, "relics ran out of room");
                for (int i = 0; i < spots.Count; i++)
                {
                    Assert.IsFalse(arena.IsInMoat(spots[i], ArenaBuilder.RelicRoom - .01f), $"{spots[i]} is in the water or at its edge");
                    for (int j = 0; j < i; j++)
                        Assert.Greater(new Vector2(spots[i].x - spots[j].x, spots[i].z - spots[j].z).magnitude, 1.19f, "two relics on one spot");
                }
                // Someone who falls while swimming leaves it on the bank.
                foreach (var pool in arena.GetComponentsInChildren<MoatWaterHazard>())
                {
                    var dropped = RelicShrine.Drop(pool.transform.position, RelicKind.Thorn);
                    Assert.IsFalse(arena.IsInMoat(dropped.transform.position, ArenaBuilder.RelicRoom - .01f), "a dropped relic lies in the water");
                }
            }
        }

        [UnityTest] public IEnumerator SmallArenasNeverRunOutOfRelics() => Play(CrowdedRelics());
        private IEnumerator CrowdedRelics()
        {
            Config.arena.arenaWidth = 24;
            Config.arena.arenaDepth = 16;
            Fight(ClassId.Ranger);
            yield return null;
            // Far more than fit at once, so the oldest spots have to become free again.
            var spots = new System.Collections.Generic.List<Vector3>();
            for (int tries = 0; spots.Count < 60 && tries < 1500; tries++)
                if (Match.TryFindRelicSpot(out var spot)) spots.Add(spot);
            Assert.AreEqual(60, spots.Count, "no more relics came");
            for (int i = 1; i < spots.Count; i++)
                Assert.Greater(new Vector2(spots[i].x - spots[i - 1].x, spots[i].z - spots[i - 1].z).magnitude, 1.19f, "two relics in a row on one spot");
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

        [UnityTest] public IEnumerator NewArenasRotateAndKeepDryRoutes() => Play(Realms());
        private IEnumerator Realms()
        {
            Fight(ClassId.Ranger);
            var arena = ArenaBuilder.Instance;
            Config.arena.arenaPreset = 0;
            foreach (int round in new[] { 10, 11, 12, 13, 14, 15 })
            {
                arena.BuildArena(round);
                Assert.AreEqual(round == 15 ? 1 : round, arena.CurrentArenaThemeIndex);
            }
            foreach (int id in new[] { 11, 12, 13, 14 })
            foreach (int limit in new[] { 0, 4 })
            {
                Config.arena.arenaPreset = id;
                Config.arena.smallMaxFighters = limit;
                arena.BuildArena();
                Assert.AreEqual(id, arena.CurrentArenaThemeIndex);
                Assert.AreEqual(limit == 4, ArenaBuilder.IsSmall);
                for (int j = 0; j < 8; j++)
                {
                    var at = arena.GetSpawnPoint(j);
                    Assert.IsFalse(arena.OverGap(at, .5f));
                    for (int k = 0; k < 100 && at.magnitude > 1; k++)
                    {
                        at = arena.Routes.Next(at, Vector3.zero);
                        Assert.IsFalse(arena.OverGap(at, .45f));
                    }
                    Assert.LessOrEqual(at.magnitude, 1, $"Arena {id}, spawn {j} has no path to the centre");
                }
                for (int j = 0; j < 12; j++)
                    Assert.IsFalse(arena.OverGap(arena.GetRandomSafeInteriorPoint(), .5f));
            }
            Config.arena.arenaPreset = 1;
            arena.BuildArena();
            yield return null;
        }

        [UnityTest] public IEnumerator OpenEdgesCarryFightersAway([Values(11,14)] int id) => Play(OverEdge(id));
        private IEnumerator OverEdge(int id)
        {
            Fight(ClassId.Ranger, arena: id);
            var arena = ArenaBuilder.Instance;
            Rival.TeleportTo(Vector3.zero);
            Hero.TeleportTo(Vector3.right * (id == 11 ? 5.9f : 6.95f));
            Assert.IsFalse(arena.OverGap(Hero.transform.position));
            yield return Settle();
            int kills = Match.Slots[Rival.SlotIndex].MatchKills;
            Hero.ReceiveHit(Rival, Vector3.right, 1, "Attack");
            Hero.ApplyKnockback(Vector3.right * 10);
            for (int step = 0; Hero.IsAlive && step < 20; step++) yield return null;
            Assert.IsFalse(Hero.IsAlive);
            Assert.IsTrue(Hero.Falling);
            Assert.AreEqual(kills + 1, Match.Slots[Rival.SlotIndex].MatchKills);
            Assert.IsTrue(Rival.IsAlive);
            var frame = Hero.Capture();
            Rival.BecomePuppet();
            Rival.Follow(frame, frame, 0, .016f);
            Assert.IsTrue(Rival.Falling, "guest should see the fall");
            Assert.IsFalse(Rival.IsAlive);
            for (int step = 0; Hero.Falling && step < 150; step++) yield return null;
            Assert.IsFalse(Hero.Falling);
            Assert.AreEqual(0, Hero.CurrentHealth);
            Fight(ClassId.Ranger, arena: id);
            Assert.IsTrue(Hero.IsAlive && !Hero.Falling);
        }

        [UnityTest] public IEnumerator TheWeirHasDrySpansAndDeepChannels() => Play(CrossWeir());
        private IEnumerator CrossWeir()
        {
            Fight(ClassId.Ranger, arena: 11);
            var arena = ArenaBuilder.Instance;
            Rival.TeleportTo(Vector3.zero);
            foreach (var span in arena.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Crossing")))
            {
                Hero.TeleportTo(span.position);
                yield return null;
                Assert.IsTrue(Hero.IsAlive && !Hero.IsSwimming);
                Assert.IsTrue(arena.OverGap(span.position + Vector3.forward * 2.7f));
            }
            // Bots leap along their own bank, not into the channel or over it.
            Hero.TeleportTo(Vector3.right * 3);
            Assert.IsFalse(AI.BotInputSource.CanLeap(Hero, Vector3.right));
            Assert.IsTrue(AI.BotInputSource.CanLeap(Hero, Vector3.left));
            Hero.TeleportTo(Vector3.right * 5.9f);
            Mine.Frame.LeapPressed = true;
            Mine.Frame.Move = Vector2.right;
            for (int j = 0; j < 25 && !arena.OverGap(Hero.transform.position); j++) yield return null;
            Assert.IsTrue(Hero.IsAirborne && arena.OverGap(Hero.transform.position));
            Assert.IsTrue(Hero.IsAlive, "only landing in a gap is lethal");
            Hero.TeleportTo(Vector3.left * 3);
        }

        [UnityTest] public IEnumerator AShortcutOpensThroughTheHedges() => Play(Hedge());
        private IEnumerator Hedge()
        {
            Fight(ClassId.Ranger, arena: 13, walls: 4);
            var arena = ArenaBuilder.Instance;
            var wall = arena.GetComponentsInChildren<BreakableWall>().Single(w => w.name == "BreakableWall_2_0");
            var at = wall.transform.position;
            Assert.AreEqual(BreakableWall.Height, arena.SampleGroundElevation(at.x, at.z, 10));
            BreakableWall.HitNear(at, .5f, BreakableWall.Strength);
            yield return null;
            Assert.AreEqual(0, arena.SampleGroundElevation(at.x, at.z, 10));
        }

        [UnityTest] public IEnumerator PlatformsBlockAndCarry() => Play(Platforms());
        private IEnumerator Platforms()
        {
            foreach (int id in new[] { 1, 4, 7, 9, 12 })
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
                    Assert.IsFalse(arena.IsInMoat(spot, ArenaBuilder.RelicRoom - .01f), "a relic would stand in the water");
                }
                yield return null;
            }
        }
    }

    /// <summary>What the layouts list, without starting the game.</summary>
    public class LayoutTests
    {
        [Test] public void NoTwoArenasShareACastle()
        {
            var castles = Enumerable.Range(1, ArenaThemeBlueprints.Count).Select(id => string.Join(" ", ArenaThemeBlueprints.Get(id).Castle.Select(p => p.Model).OrderBy(m => m))).ToArray();
            Assert.AreEqual(castles.Length, castles.Distinct().Count());
            foreach (int id in Enumerable.Range(1, ArenaThemeBlueprints.Count))
            {
                Assert.AreEqual(1, ArenaThemeBlueprints.Get(id).Castle.Count(p => p.Model == "gatehouse"));
                Assert.Greater(ArenaThemeBlueprints.Get(id).Castle.Length, 1, "a castle is more than its gate");
            }
        }
    }
}
