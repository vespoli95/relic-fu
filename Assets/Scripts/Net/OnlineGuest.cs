using System;
using System.Collections.Generic;
using System.IO;
using RelicRumble.Config;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>One seat in the shared lobby, as the host describes it.</summary>
    [Serializable]
    public class OnlineSeatInfo
    {
        public bool joined, bot, online, connected;
        public string name;
        public int classId, team;
    }

    /// <summary>
    /// Every online message in words. Guests send hello, class and team. Hosts send seat, lobby, config, match, refused and kicked.
    /// Fights travel separately, as OnlineFrame, OnlineFx and ControlsFrame.
    /// Keep hello and refused readable by older builds, so that a mismatch can still be explained.
    /// </summary>
    [Serializable]
    public class OnlineMessage
    {
        public string type, build, id, name, reason, config;
        public int value;
        public OnlineSeatInfo[] seats;
        public OnlineMatchInfo match;

        public static OnlineMessage Parse(string text)
        {
            try { return JsonUtility.FromJson<OnlineMessage>(text); }
            catch (ArgumentException) { return null; }
        }

        public string Json() => JsonUtility.ToJson(this);
    }

    /// <summary>The parts of a match that change now and then: its state, headlines and scores.</summary>
    [Serializable]
    public class OnlineMatchInfo
    {
        public int state, roundNumber, countRound; // countRound goes up with every new arena, also after a rematch.
        public float titleSeconds;
        public string banner, killFeed;
        public OnlineScore[] scores;
        public int[] standings; // Seats, best first.
    }

    [Serializable]
    public class OnlineScore
    {
        public int seat, wins, kills, deflects, outlasted, points, gained, rank;
        public bool wonRound;
    }

    /// <summary>A guest's side of an online game. It knows nothing about the local match, so tests can run several.</summary>
    public sealed class OnlineGuest : IDisposable
    {
        public int Seat { get; private set; } = -1;
        public bool Joined => Ended == null && Seat >= 0 && Lobby != null;
        /// <summary>Why the game is over for this guest, or null while it lasts.</summary>
        public string Ended { get; private set; }
        public OnlineSeatInfo[] Lobby { get; private set; }
        public string Config { get; private set; }
        public OnlineMatchInfo Match { get; private set; }
        /// <summary>Moments of the fight and their effects, oldest first. Whoever shows them takes them out.</summary>
        public readonly Queue<OnlineFrame> Frames = new();
        public readonly Queue<(float time, byte round, byte[] bytes)> Effects = new();

        private readonly OnlineLink _link;

        public OnlineGuest(OnlineRoute route, string build, string id, string name)
        {
            _link = new OnlineLink(route, false);
            Send(new OnlineMessage { type = "hello", build = build, id = id, name = name });
        }

        public void PickClass(ClassId id) => Send(new OnlineMessage { type = "class", value = (int)id });
        public void SwitchTeam() => Send(new OnlineMessage { type = "team" });

        private ControlsFrame _controls;

        /// <summary>Notes what the player did this frame, and passes it on when it is time to send.</summary>
        public void Steer(FighterInputFrame input, byte round, bool send)
        {
            _controls.Round = round;
            _controls.Add(input);
            if (send) _link.SendFast(OnlineLink.HostPeer, _controls.Write());
        }

        private void Send(OnlineMessage message) => _link.Send(OnlineLink.HostPeer, message.Json());

        public void Update()
        {
            if (Ended != null) return;
            _link.Update();
            while (Ended == null && _link.Inbox.Count > 0)
            {
                string text = _link.Inbox.Dequeue().text;
                if (text == null)
                {
                    End(Seat < 0 ? OnlineRoom.NoAnswer : _link.ClosedByPeer ? OnlineRoom.HostLeft : OnlineRoom.Dropped);
                    return;
                }
                Recorder?.Invoke(text, null);
                var message = OnlineMessage.Parse(text);
                switch (message?.type)
                {
                    case "seat": if (message.value >= 0 && message.value < OnlineRoom.Seats) Seat = message.value; break;
                    case "lobby": if (message.seats?.Length == OnlineRoom.Seats) Lobby = message.seats; break;
                    case "config": Config = message.config; break;
                    case "match": Match = message.match; break;
                    case "refused": End(OnlineRoom.Explain(message.reason)); break;
                    case "kicked": End(OnlineRoom.Kicked); break;
                }
            }
            if (Ended == null) ReadPackets();
        }

        private void ReadPackets()
        {
            while (_link.Packets.Count > 0)
            {
                byte[] bytes = _link.Packets.Dequeue().bytes;
                Recorder?.Invoke(null, bytes);
                if (bytes[0] == (byte)OnlinePacket.Frame && OnlineFrame.Read(bytes) is { } frame) Frames.Enqueue(frame);
                if (bytes[0] == (byte)OnlinePacket.Effects && bytes.Length > 6)
                    Effects.Enqueue((BitConverter.ToSingle(bytes, 1), bytes[5], new ArraySegment<byte>(bytes, 6, bytes.Length - 6).ToArray()));
            }
            // Nobody is watching if these pile up.
            while (Frames.Count > 300) Frames.Dequeue();
            while (Effects.Count > 300) Effects.Dequeue();
        }

        /// <summary>For tests: hears every message from the host as it arrived.</summary>
        public Action<string, byte[]> Recorder;

        private void End(string why)
        {
            Ended = why;
            _link.Dispose();
        }

        public void Dispose()
        {
            Ended ??= "";
            _link.Dispose();
        }
    }
}
