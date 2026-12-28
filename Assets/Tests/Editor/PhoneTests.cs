using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using RelicRumble.Core;
using RelicRumble.Config;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>Pretend phones that connect to the real room over a WebSocket, as the controller page does.</summary>
    public class PhoneTests : GameTest
    {
        private sealed class Phone : IDisposable
        {
            private readonly ClientWebSocket _socket = new();
            public readonly List<string> Heard = new();
            public string Last(string type) { lock (Heard) return Heard.LastOrDefault(m => m.Contains($"\"type\":\"{type}\"")); }

            public Phone(string address, string room, string id, string name)
            {
                _socket.Options.SetRequestHeader("Origin", "http://" + address);
                Task.Run(async () =>
                {
                    await _socket.ConnectAsync(new Uri($"ws://{address}/ws-relay?room={room}"), CancellationToken.None);
                    await SendAsync($"{{\"type\":\"join\",\"clientId\":\"{id}\",\"name\":\"{name}\"}}");
                    var buffer = new byte[65536];
                    while (_socket.State == WebSocketState.Open)
                    {
                        int length = 0;
                        WebSocketReceiveResult part;
                        do
                        {
                            part = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), CancellationToken.None);
                            length += part.Count;
                        } while (!part.EndOfMessage);
                        lock (Heard) Heard.Add(Encoding.UTF8.GetString(buffer, 0, length));
                    }
                });
            }

            private Task SendAsync(string text) => _socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, CancellationToken.None);
            public void Send(string text) => SendAsync(text).Wait(2000);
            public void Act(string action, string more = "") => Send($"{{\"type\":\"lobby_action\",\"action\":\"{action}\"{more}}}");
            public void Dispose() => _socket.Dispose();
        }

        private static PhoneRoom Room => PhoneRoom.Instance;
        private static string Address => "127.0.0.1:" + new Uri(Room.Url).Port;

        private static string Ask(string request)
        {
            using var tcp = new TcpClient("127.0.0.1", new Uri(Room.Url).Port) { ReceiveTimeout = 2000 };
            var stream = tcp.GetStream();
            var bytes = Encoding.ASCII.GetBytes(request);
            stream.Write(bytes, 0, bytes.Length);
            var answer = new byte[64];
            int read = stream.Read(answer, 0, answer.Length);
            return Encoding.ASCII.GetString(answer, 0, read);
        }

        [UnityTest] public IEnumerator PhonesJoinPickAndPlay() => Play(Phones());
        private IEnumerator Phones()
        {
            Time.captureDeltaTime = 0; // The network needs real time.
            foreach (var slot in Match.Slots) Match.Remove(slot);
            Room.Open();
            Assert.IsNull(Room.Error);
            using var ada = new Phone(Address, Room.Room, "ada", "Ada<>");
            yield return Until(() => Match.Slots[0].Phone != null, "the phone did not join");
            using var bo = new Phone(Address, Room.Room, "bo", "");
            yield return Until(() => Match.Slots[1].Phone != null, "the second phone did not join");
            var seat = Match.Slots[0];
            Assert.AreEqual("Ada", seat.Name);
            Assert.AreEqual("Player 2", Match.Slots[1].Name);
            yield return Until(() => ada.Last("welcome") != null && ada.Last("state_sync") != null, "the phone heard nothing");
            StringAssert.Contains("Templar", ada.Last("welcome"));

            ada.Send("not json");
            ada.Send("{\"type\":\"ping\",\"t\":5}");
            yield return Until(() => ada.Last("pong") != null, "no answer to a ping");
            ada.Act("set_class", ",\"classId\":3");
            yield return Until(() => (int)seat.SelectedClass == 3, "the class did not change");
            ada.Act("cycle_class", ",\"delta\":1");
            yield return Until(() => (int)seat.SelectedClass != 3, "the class did not step on");
            int team = seat.TeamIndex;
            ada.Act("toggle_team");
            yield return Until(() => seat.TeamIndex != team, "the team did not change");
            ada.Act("set_name", ",\"name\":\"Countess Ada of Montreal\"");
            yield return Until(() => seat.Name == "Countess Ada o", "the name did not change");
            bool visible = Room.Visible;
            ada.Act("toggle_qr");
            yield return Until(() => Room.Visible != visible, "the code did not hide");

            // The match starts by itself once every phone is ready.
            ada.Act("toggle_ready");
            yield return Until(() => seat.Phone.Ready, "not ready");
            Assert.AreEqual(0, Match.AutoStart);
            bo.Act("toggle_ready");
            yield return Until(() => Match.AutoStart > 0, "the countdown did not start");
            Draw(UnityEngine.Object.FindAnyObjectByType<UI.PartyHudUI>());
            yield return Until(() => Match.IsGameplayActive, "the match did not start");

            var fighter = Match.Fighters[0];
            Vector3 start = fighter.transform.position;
            int seq = 0;
            yield return Until(() =>
            {
                // The phone's Z runs down the screen.
                float z = start.z > 0 ? 1 : -1;
                ada.Send($"{{\"type\":\"input\",\"seq\":{seq++},\"moveZ\":{z},\"aimZ\":{z},\"attackHeld\":true,\"dashPressed\":{(seq == 5 ? "true" : "false")}}}");
                return (fighter.transform.position - start).magnitude > 1.5f;
            }, "the phone did not move its fighter");
            yield return Until(() => ada.Last("haptic") != null, "the phone never buzzed");
            ada.Act("pause");
            yield return Until(() => Match.IsPaused, "did not pause");
            ada.Act("resume");
            yield return Until(() => !Match.IsPaused, "did not resume");

            // A phone that drops gets a bot, and can come back to its own seat.
            bo.Dispose();
            yield return Until(() => !Match.Slots[1].Phone.Connected, "nobody noticed the phone dropping");
            using var late = new Phone(Address, Room.Room, "late", "Late");
            yield return Until(() => late.Last("room_full") != null, "a new phone was not refused mid-match");
            using var back = new Phone(Address, Room.Room, "bo", "Bo");
            yield return Until(() => Match.Slots[1].Phone.Connected, "the phone could not come back");

            Config.match.pointsToWin = 1;
            yield return Wait(.5f);
            Match.Fighters[1].ReceiveLethalHit(fighter, Vector3.left, "test");
            yield return Until(() => Match.State == MatchState.MatchOver, "the match did not end", 15);
            yield return Until(() => ada.Last("state_sync").Contains("\"standings\":[{"), "the phone got no scores");
            ada.Act("toggle_ready");
            back.Act("toggle_ready");
            yield return Until(() => Match.State != MatchState.MatchOver, "voting did not start a rematch");
            Match.ReturnToLobby();
            Match.ToggleSlotMode(1);
            yield return Until(() => back.Last("kicked") != null, "a removed phone was not told");
            Room.CloseRoom();
            Assert.IsTrue(Room.Room == null && Match.Slots.All(s => s.Phone == null));
        }

        [UnityTest] public IEnumerator TheRoomServesItsPageAndRefusesStrangers() => Play(Server());
        private IEnumerator Server()
        {
            Room.Open();
            StringAssert.StartsWith("HTTP/1.1 200", Ask($"GET /?room={Room.Room} HTTP/1.1\r\nHost: {Address}\r\n\r\n"));
            StringAssert.StartsWith("HTTP/1.1 200", Ask($"GET /bridge HTTP/1.1\r\nHost: {Address}\r\n\r\n"));
            StringAssert.StartsWith("HTTP/1.1 403", Ask($"GET /ws-relay?room=NOPE HTTP/1.1\r\nHost: {Address}\r\nOrigin: http://{Address}\r\n\r\n"));
            StringAssert.StartsWith("HTTP/1.1 403", Ask($"GET /ws-relay?room={Room.Room} HTTP/1.1\r\nHost: {Address}\r\nOrigin: http://evil.example\r\n\r\n"));
            Assert.IsEmpty(Ask($"GET / HTTP/1.1\r\nHost: evil.example\r\n\r\n"), "another site's name should get no answer");
            Assert.IsEmpty(Ask($"POST / HTTP/1.1\r\nHost: {Address}\r\n\r\n"));
            yield return null;
        }
    }
}
