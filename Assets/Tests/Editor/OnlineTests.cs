using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Input;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>What travels between players, without a connection.</summary>
    public class OnlineMessageTests
    {
        [Test]
        public void ControlsSurviveTheTrip()
        {
            var sent = new ControlsFrame { Round = 3 };
            sent.Add(new FighterInputFrame { ThrowPressed = true, ThrowHeld = true, LeapPressed = true });
            sent.Add(new FighterInputFrame { Move = new Vector2(.6f, -.8f), Aim = Vector2.up, ThrowReleased = true, AbilityPressed = true,
                HasCursorWorldPos = true, CursorWorldPos = new Vector3(4.5f, 0, -7.25f) });
            Assert.IsTrue(ControlsFrame.TryRead(sent.Write(), out var got));
            Assert.AreEqual((3, 1, 1, 1, 1), ((int)got.Round, (int)got.Press, (int)got.Release, (int)got.Leap, (int)got.Ability));
            Assert.IsTrue(got.HasCursor && !got.Held);
            Assert.Less((got.Move - new Vector2(.6f, -.8f)).magnitude, .02f);
            Assert.Less((got.Cursor - new Vector3(4.5f, 0, -7.25f)).magnitude, .02f);
            Assert.IsFalse(ControlsFrame.TryRead(new byte[7], out _));
        }

        [Test]
        public void FramesSurviveTheTripAndDamagedOnesAreDropped()
        {
            var sent = new OnlineFrame { Time = 12.5f, Round = 7, Frozen = true, TimeScale = .5f, RoundTimer = 33.25f, Entrance = 4.4f, Countdown = 2, Title = 1, DeathRadius = 18, Crates = 0b1011, Walls = 0x90000006 };
            sent.Fighters.Add(new FighterFrame { Slot = 5, Health = 3, Relic = 2, Flags = FighterFlags.Alive | FighterFlags.Ward, Position = new Vector3(1.5f, .25f, -8), Yaw = 270, Pose = 4, Progress = .5f, ActiveSeconds = 2 });
            sent.Shots.Add(new ThingFrame { Id = 900, Kind = 3, Owner = 5, Position = Vector3.one, Yaw = 90 });
            sent.Zones.Add(new ThingFrame { Id = 65535, Kind = 1, Owner = -1, Radius = 1.45f, Duration = 3, Elapsed = 1 });
            sent.Shrines.Add(new ThingFrame { Id = 1, Kind = 104, Owner = -1 });
            sent.Barrels.Add(new BarrelFrame { Alive = true, Ignited = true, Position = new Vector3(3, 0, 4), Fuse = .4f });
            sent.Runes.Add(5);
            sent.Traps.Add(4.5f);
            var bytes = sent.Write();
            var got = OnlineFrame.Read(bytes);
            Assert.AreEqual((12.5f, (byte)7, true, 0b1011u, 0x90000006u), (got.Time, got.Round, got.Frozen, got.Crates, got.Walls));
            Assert.AreEqual(33.25f, got.RoundTimer, .01f);
            Assert.AreEqual(4.4f, got.Entrance, .03f);
            var fighter = got.Fighters.Single();
            Assert.AreEqual((5, 3, 2, 4), (fighter.Slot, fighter.Health, fighter.Relic, fighter.Pose));
            Assert.IsTrue(fighter.Has(FighterFlags.Ward) && !fighter.Has(FighterFlags.Stealth));
            Assert.AreEqual(270, fighter.Yaw, .1f);
            Assert.Less((fighter.Position - new Vector3(1.5f, .25f, -8)).magnitude, .01f);
            Assert.AreEqual((900, 3, 5), (got.Shots[0].Id, got.Shots[0].Kind, got.Shots[0].Owner));
            Assert.AreEqual(1.45f, got.Zones[0].Radius, .03f);
            Assert.AreEqual((104, -1), (got.Shrines[0].Kind, got.Shrines[0].Owner));
            Assert.IsTrue(got.Barrels[0].Alive && got.Barrels[0].Ignited);
            Assert.AreEqual(5, got.Runes[0], .1f);
            Assert.AreEqual(4.5f, got.Traps[0], .02f);
            for (int length = 1; length < bytes.Length; length += 5) Assert.IsNull(OnlineFrame.Read(bytes.Take(length).ToArray()), $"cut off at {length}");
        }

        [Test]
        public void WordsSurviveTheTrip()
        {
            var got = OnlineMessage.Parse(new OnlineMessage { type = "hello", name = "Zoé", value = 4 }.Json());
            Assert.AreEqual(("hello", "Zoé", 4), (got.type, got.name, got.value));
            Assert.IsNull(OnlineMessage.Parse("{ broken"));
        }

        [Test]
        public void PressesReachTheHostOnceEach()
        {
            var seat = new OnlineSeat { Peer = 2 };
            var controls = new ControlsFrame();
            seat.Input.Apply(controls);
            controls.Add(new FighterInputFrame { ThrowPressed = true, LeapPressed = true });
            controls.Add(new FighterInputFrame { ThrowReleased = true });
            seat.Input.Apply(controls);
            seat.Input.Apply(controls); // The same message twice
            var first = seat.Input.PollInput(null);
            Assert.IsTrue(first.ThrowPressed && first.ThrowHeld && first.ThrowReleased && first.LeapPressed && !first.AbilityPressed);
            var second = seat.Input.PollInput(null);
            Assert.IsFalse(second.ThrowPressed || second.LeapPressed);
            seat.Input.Reset();
            controls.Add(new FighterInputFrame { LeapPressed = true });
            seat.Input.Apply(controls);
            Assert.IsFalse(seat.Input.PollInput(null).LeapPressed, "presses from before a new round should be forgotten");
        }

        [Test]
        public void OldAndRepeatedPhoneControlsAreIgnored()
        {
            var phone = new PhoneInput();
            var field = typeof(PhoneInput).GetField("_frame", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            FighterInputFrame Held() => (FighterInputFrame)field.GetValue(phone);
            phone.Apply(new PhonePacket { seq = 5, moveX = 1, attackHeld = true });
            phone.Apply(new PhonePacket { seq = 5, moveX = -1 });
            phone.Apply(new PhonePacket { seq = 4, moveX = -1 });
            phone.Apply(new PhonePacket { seq = -1, moveX = -1 });
            var frame = Held();
            Assert.AreEqual(1, frame.Move.x);
            Assert.IsTrue(frame.ThrowPressed && frame.ThrowHeld);
            phone.Apply(new PhonePacket { seq = 6, moveX = float.NaN, moveZ = 1 });
            frame = Held();
            Assert.AreEqual(new Vector2(0, -1), frame.Move);
            Assert.IsTrue(frame.ThrowReleased);
        }
    }

    /// <summary>Connections on this PC, without a game.</summary>
    public class OnlineLinkTests
    {
        [TearDown] public void GoodLine() => OnlineLink.TestLine = null;

        [Test]
        public void EveryGuestGetsInOnABadConnection()
        {
            // One message in five gets lost, so many first answers from the hosts do too.
            OnlineLink.TestLine = (20f, 20, 5);
            var links = new List<OnlineLink>();
            var heard = new HashSet<string>();
            try
            {
                var hosts = Enumerable.Range(0, 3).Select(i => new OnlineLink(new OnlineRoute { Port = (ushort)(47830 + i) }, true)).ToArray();
                links.AddRange(hosts);
                for (int i = 0; i < 36; i++)
                {
                    var guest = new OnlineLink(new OnlineRoute { Port = (ushort)(47830 + i % 3) }, false);
                    links.Add(guest);
                    guest.Send(OnlineLink.HostPeer, "{guest " + i + "}");
                }
                for (float end = Time.realtimeSinceStartup + 25; heard.Count < 36 && Time.realtimeSinceStartup < end;)
                {
                    foreach (var link in links) link.Update();
                    foreach (var host in hosts)
                        while (host.Inbox.Count > 0)
                            if (host.Inbox.Dequeue().text is { } text) heard.Add(text);
                    System.Threading.Thread.Sleep(5);
                }
            }
            finally { foreach (var link in links) link.Dispose(); }
            Assert.AreEqual(36, heard.Count, "some guests never got through");
        }
    }

    public class OnlineLeapTests : DuelTest
    {
        [UnityTest] public IEnumerator GuestTimesOnlyRechargedLeaps() => Play(RepeatLeaps());

        private IEnumerator RepeatLeaps()
        {
            Config.movement.dashRecoveryDelay = 1; // Long enough to look while it recharges on the ground.
            Fight(ClassId.Templar);
            yield return Settle();
            Rival.BecomePuppet();

            // Show the guest the same quantized cooldown and flags it gets over the wire.
            bool Ready()
            {
                var sent = new OnlineFrame();
                sent.Fighters.Add(Hero.Capture());
                var seen = OnlineFrame.Read(sent.Write()).Fighters.Single();
                Rival.Follow(seen, seen, 0, Time.deltaTime);
                return OnlineProbe.ReadyToLeap(Rival);
            }

            Assert.IsTrue(Ready());
            for (int i = 0; i < 4; i++)
            {
                Mine.Frame.LeapPressed = true;
                yield return Until(() => Hero.IsAirborne, "a charged leap did not launch", 2);
                Assert.IsFalse(Ready());
                yield return Until(() => !Hero.IsAirborne, "leap never landed", 2);
                yield return Wait(.2f);
                Assert.IsFalse(Ready(), "the guest tried again while Leap was recharging");
                Assert.IsFalse(Rival.IsAirborne);
                Assert.Greater(Rival.DashCooldownNormalized, 0f);
                yield return Until(Ready, "guest never saw a full recharge", 3);
            }
        }
    }

    /// <summary>A real host and guest on this PC. Joining, refusals and dropping out are tested in Playtest.cs, which runs after every build.</summary>
    public class OnlineGameTests : DuelTest
    {
        [UnitySetUp]
        public IEnumerator UseRealTime()
        {
            // Connections need real time to answer.
            Time.captureDeltaTime = 0;
            yield return null;
        }

        [UnityTest] public IEnumerator AGuestCanLeaveTheFight() => Play(LeaveFight());
        private IEnumerator LeaveFight()
        {
            var ui = Object.FindAnyObjectByType<PartyHudUI>();
            using var host = new OnlineLink(new Playtest.LocalCodes().Join("PLAY22").Result, true);
            var seats = Enumerable.Range(0, 8).Select(i => new OnlineSeatInfo { joined = i < 3, bot = i == 1, online = i == 2, connected = true, name = "Seat " + i, classId = i, team = i % 2 }).ToArray();
            OnlineRoom.Instance.Join("PLAY22");
            yield return Until(() => { host.Update(); return host.Inbox.Count > 0; }, "the game did not say hello");
            int guest = host.Inbox.Dequeue().peer;
            host.Send(guest, new OnlineMessage { type = "seat", value = 2 }.Json());
            host.Send(guest, new OnlineMessage { type = "config", config = JsonUtility.ToJson(Config) }.Json());
            host.Send(guest, new OnlineMessage { type = "lobby", seats = seats }.Json());
            yield return Until(() => { host.Update(); return OnlineRoom.Instance.IsGuest; }, "the game did not join");
            host.Send(guest, new OnlineMessage { type = "seat", value = 610 }.Json()); // There are eight.
            Draw(ui); // The lobby, as a guest
            bool teams = Config.match.teamMode;
            Click(ui, 390, 640);
            Assert.AreEqual(PartyHudUI.LobbySheet.Rules, Get<PartyHudUI.LobbySheet>(ui, "_lobbySheet"));
            Click(ui, 350, 222);
            Assert.AreEqual(teams, Config.match.teamMode, "guest changed the mode");
            Click(ui, 350, 295);
            Assert.IsFalse(ui.PickingArena, "guest opened the arena picker");
            Click(ui, 104, 39);
            Click(ui, 482, 274);
            Click(ui, 260, 230);
            Assert.AreEqual(3, Match.Slots.Count(s => s.IsJoined), "guest edited the party");
            Click(ui, 165, 640);
            Assert.AreEqual(MatchState.Lobby, Match.State);
            Assert.IsFalse(Match.CanStart(), "only the host can start");
            var info = new OnlineMatchInfo { state = (int)MatchState.Playing, roundNumber = 1, countRound = 1, titleSeconds = float.NaN, banner = "Fight", scores = new OnlineScore[0], standings = new[] { 0, 1, 2 } };
            host.Send(guest, new OnlineMessage { type = "match", match = info }.Json());
            yield return Until(() => { host.Update(); return Match.Fighters.Count == 3; }, "the fight did not start");
            Assert.AreEqual((2, 0f), (OnlineRoom.Instance.OwnSeat, Match.TitleDuration));
            // A pose that only the Bandit has, for the Templar.
            var seen = Match.Fighters[0].Capture();
            seen.Pose = 9;
            Match.Fighters[0].Follow(seen, seen, 0, .1f);
            Draw(ui);
            Click(ui, 1210, 80); // Leave
            Assert.IsTrue(Get<bool>(ui, "_leaving"));
            Click(ui, 261, 353); // Keep playing
            Assert.IsFalse(Get<bool>(ui, "_leaving"));

            // A new match starts with the entrance. The host's clock lowers this PC's drawbridge.
            Config.match.entranceSeconds = 7;
            (info.state, info.countRound) = ((int)MatchState.Countdown, 2);
            host.Send(guest, new OnlineMessage { type = "match", match = info }.Json());
            yield return Until(() => { host.Update(); return Match.State == MatchState.Countdown; }, "the next match did not start");
            Assert.Greater(Match.EntranceRemaining, 0);
            foreach (var fighter in Match.Fighters) Assert.Less(fighter.transform.position.z, ArenaBuilder.Instance.Gate.z - 9, "a fighter stood inside before the host's first message");
            var bridge = ArenaBuilder.Instance.GetComponentInChildren<Drawbridge>();
            yield return Until(() =>
            {
                host.SendFast(guest, new OnlineFrame { Time = Time.realtimeSinceStartup, Round = 2, TimeScale = 1, Entrance = 5.2f, Countdown = 3 }.Write());
                host.Update();
                return bridge.Open == 1;
            }, "the guest's drawbridge stayed up");
            Assert.AreEqual(5.2f, Match.EntranceRemaining, .03f);

            // A guest's own camera closes in on the winner.
            info.state = (int)MatchState.RoundOver;
            info.scores = new[] { new OnlineScore { seat = 1, wonRound = true } };
            host.Send(guest, new OnlineMessage { type = "match", match = info }.Json());
            yield return Until(() => { host.Update(); return Match.WinnerZoom == 1; }, "the guest's camera never arrived");
            yield return Frames(2);
            var winner = Match.Fighters.Find(f => f.SlotIndex == 1);
            var way = winner.transform.position + Vector3.up * (.8f * winner.FighterScale) - CameraRig.Instance.transform.position;
            Assert.AreEqual(Config.arena.winnerZoomDistance, way.magnitude, .1f);

            info.state = (int)MatchState.MatchOver;
            host.Send(guest, new OnlineMessage { type = "match", match = info }.Json());
            yield return Until(() => { host.Update(); return Match.State == MatchState.MatchOver; }, "the match did not end");
            Click(ui, 783, 596); // Leave game
            Assert.AreEqual(OnlineStatus.Off, OnlineRoom.Instance.Status);
            Assert.AreEqual(MatchState.Title, Match.State);
        }

        [UnityTest] public IEnumerator RecordedEffectsPlayBack() => Play(Effects());
        private IEnumerator Effects()
        {
            Fight(ClassId.Pyromancer);
            yield return Frames(2);
            OnlineFx.Set(OnlineFx.Mode.Record);
            Assert.IsNull(OnlineFx.Take());
            Assert.IsTrue(OnlineFx.Burst(Here, Color.red, 9, 5, .3f, .2f));
            OnlineFx.Ring(Here, Color.white, .2f, 3, .4f);
            OnlineFx.Sound(SfxType.Clash, .5f, 0);
            OnlineFx.Voice(ClassId.Witch, "Attack", 2);
            OnlineFx.Clip("Slam", Hero.transform, Here, Vector3.left, Vector3.one);
            OnlineFx.Text(Here, new string('x', 60), Color.green, 1);
            OnlineFx.Shake(.5f, .2f);
            OnlineFx.Tether(Here, There, 1);
            OnlineFx.Nova(Here, 4);
            var bytes = OnlineFx.Take();
            Assert.IsNotNull(bytes);

            // A guest shows none of its own effects, only the host's.
            OnlineFx.Set(OnlineFx.Mode.Mute);
            Assert.IsFalse(OnlineFx.Burst(Here, Color.red, 9, 5, .3f, .2f));
            foreach (var burst in Object.FindObjectsByType<TransientBurstEffect>()) Object.Destroy(burst.gameObject);
            yield return null;
            OnlineFx.Replay(bytes, Match.Fighters);
            Assert.IsNotEmpty(Object.FindObjectsByType<TransientBurstEffect>());
            Assert.IsNotEmpty(Object.FindObjectsByType<TransientRingPulse>());
            OnlineFx.Replay(bytes.Take(5).ToArray(), Match.Fighters); // Cut off
            OnlineFx.Replay(new byte[] { 200 }, Match.Fighters); // Nonsense
            OnlineFx.Replay(new byte[] { 5, 0, 0, 0, 0, 0, 0, 255, 255, 255, 255, 255, 255 }, Match.Fighters); // A callout of impossible length
            OnlineFx.Set(OnlineFx.Mode.Normal);
            yield return Wait(.5f);
        }
    }
}
