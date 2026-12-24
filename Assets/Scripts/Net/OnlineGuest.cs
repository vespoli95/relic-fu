using System;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Net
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
    /// Every online message. Guests send hello, class, team and name. Hosts send seat, lobby, config, refused and kicked.
    /// Keep hello and refused readable by older builds, so that a mismatch can still be explained.
    /// </summary>
    [Serializable]
    public class OnlineMessage
    {
        public string type, build, id, name, reason, config;
        public int value;
        public OnlineSeatInfo[] seats;

        public static OnlineMessage Parse(string text)
        {
            try { return JsonUtility.FromJson<OnlineMessage>(text); }
            catch (ArgumentException) { return null; }
        }

        public string Json() => JsonUtility.ToJson(this);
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

        private readonly OnlineLink _link;

        public OnlineGuest(OnlineRoute route, string build, string id, string name)
        {
            _link = new OnlineLink(route, false);
            Send(new OnlineMessage { type = "hello", build = build, id = id, name = name });
        }

        public void PickClass(ClassId id) => Send(new OnlineMessage { type = "class", value = (int)id });
        public void SwitchTeam() => Send(new OnlineMessage { type = "team" });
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
                var message = OnlineMessage.Parse(text);
                switch (message?.type)
                {
                    case "seat": Seat = message.value; break;
                    case "lobby": if (message.seats?.Length == OnlineRoom.Seats) Lobby = message.seats; break;
                    case "config": Config = message.config; break;
                    case "refused": End(OnlineRoom.Explain(message.reason)); break;
                    case "kicked": End(OnlineRoom.Kicked); break;
                }
            }
        }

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
