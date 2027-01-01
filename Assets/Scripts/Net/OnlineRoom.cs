using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Net
{
    public enum OnlineStatus { Off, Creating, Hosting, Joining, Guest }

    /// <summary>A seat taken by someone on another PC. The host keeps it while they reconnect.</summary>
    public sealed class OnlineSeat
    {
        internal int Peer;
        internal string Id;
        internal float DroppedAt;
        internal readonly OnlineInput Input;
        public bool Connected => Peer != 0;
        public OnlineSeat() => Input = new OnlineInput(this);
    }

    /// <summary>
    /// Private online games. The host's lobby is the real one: guests see a copy and ask for changes to their own seat.
    /// The host also runs the fight. Guests send their controls, and OnlineWatch shows them what the host sees.
    /// </summary>
    public sealed class OnlineRoom : MonoBehaviour
    {
        public const int Seats = 8;
        public const string
            NoSuchGame = "No game uses that code. Check it and try again.",
            NoAnswer = "That game didn't answer. Check the code and your connection.",
            HostLeft = "The host left, so the game has ended.",
            Dropped = "You lost the connection to the host. Join again with the same code.",
            Kicked = "The host removed you from the game.",
            Closed = "The online connection was lost, so your game has closed.",
            Trouble = "Couldn't reach the online service. Check your connection and try again.";
        private const float SeatHoldSeconds = 20f, SyncSeconds = .1f;

        public static OnlineRoom Instance { get; private set; }
        public static IOnlineCodes Codes = new RelayCodes();

        public OnlineStatus Status { get; private set; }
        public bool IsHost => Status == OnlineStatus.Hosting;
        public bool IsGuest => Status == OnlineStatus.Guest;
        public string Code { get; private set; }
        /// <summary>The last thing that went wrong, for the menu to show.</summary>
        public string Notice { get; private set; }
        public int OwnSeat => IsGuest ? _guest.Seat : 0;
        /// <summary>True on a guest's PC, where the fight only follows the host's.</summary>
        public static bool IsWatching => Instance != null && Instance.IsGuest;
        /// <summary>The seat of the person at this PC.</summary>
        public static int LocalSeat => Instance != null ? Instance.OwnSeat : 0;

        // Every build gets its own ID. The Editor has none, so it only plays with other Editors.
        public static string Build => Application.version + "/" + Application.buildGUID;

        public string PlayerName
        {
            get => PlayerPrefs.GetString("online.name", "");
            set => PlayerPrefs.SetString("online.name", CleanName(value, ""));
        }

        private OnlineLink _link;
        private OnlineGuest _guest;
        private List<PlayerSlotSetup> _ownSlots;
        private OnlineSeatInfo[] _shown;
        private string _shownConfig, _sentLobby, _sentConfig, _sentMatch;
        private OnlineWatch _watch;
        private float _nextFrame;
        private bool _configChanged;
        private float _nextSync;
        private int _attempt;
        private string _lastCode;
        private MatchManager Match => MatchManager.Instance;

        private void Awake()
        {
            Instance = this;
            ConfigManager.OnConfigChanged += NoteConfig;
        }

        private void OnDestroy()
        {
            ConfigManager.OnConfigChanged -= NoteConfig;
            Leave();
            Instance = null;
        }

        private void NoteConfig(GameConfigData _) => _configChanged = true;

        public static string Explain(string reason) => reason switch
        {
            "build" => "That game has another version. Ask the host to update and send a new code.",
            "full" => "That game is full.",
            "started" => "That match has already started. Join when it ends.",
            _ => "The host didn't let you in."
        };

        public static string CleanName(string name, string fallback)
        {
            string clean = Regex.Replace(name ?? "", @"[^\p{L}\p{N} _!.\-']", "").Trim();
            return clean.Length == 0 ? fallback : clean.Substring(0, Math.Min(clean.Length, 14));
        }

        public static string CleanCode(string code) => Regex.Replace((code ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");

        public async void Create()
        {
            if (Status != OnlineStatus.Off || Match.State != MatchState.Lobby) return;
            int attempt = Begin(OnlineStatus.Creating);
            try
            {
                if (!await IsNewest(attempt)) return;
                // Spare connections let a ninth player hear that the game is full.
                var route = await Codes.Create(Seats + 2);
                if (attempt != _attempt) return;
                _link = new OnlineLink(route, true);
                Code = route.Code;
                Status = OnlineStatus.Hosting;
                TakeHostSeat();
            }
            catch (Exception e) { Fail(attempt, e); }
        }

        public async void Join(string code)
        {
            if (Status != OnlineStatus.Off || Match.State != MatchState.Lobby) return;
            code = CleanCode(code);
            if (code.Length < 6) { Notice = NoSuchGame; return; }
            int attempt = Begin(OnlineStatus.Joining);
            try
            {
                // Someone who drops out has to get back in, even if a new version came out during the match.
                if (code != _lastCode && !await IsNewest(attempt)) return;
                var route = await Codes.Join(code);
                if (attempt != _attempt) return;
                _guest = new OnlineGuest(route, Build, PlayerId(), PlayerName);
                Code = code;
            }
            catch (Exception e) { Fail(attempt, e); }
        }

        // With an older version, this stops and the update takes over the screen.
        private async Task<bool> IsNewest(int attempt)
        {
            bool newest = GameUpdater.Instance == null || await GameUpdater.Instance.MayPlayOnline();
            if (attempt != _attempt) return false;
            if (!newest) Leave();
            return newest;
        }

        /// <summary>Closes the game as its host, leaves it as a guest, or gives up on connecting.</summary>
        public void Leave(string notice = null)
        {
            _attempt++;
            Notice = notice;
            if (Status == OnlineStatus.Off) return;
            var was = Status;
            Status = OnlineStatus.Off;
            Code = null;
            _link?.Dispose();
            _guest?.Dispose();
            _link = null;
            _guest = null;
            _watch = null;
            OnlineFx.Set(OnlineFx.Mode.Normal);
            if (Match == null) return;
            if (was == OnlineStatus.Hosting)
            {
                bool fighting = Match.State != MatchState.Lobby && Match.State != MatchState.Title;
                foreach (var slot in Match.Slots)
                {
                    if (slot.Online == null) continue;
                    slot.Online.Peer = 0; // Bots finish a fight that is under way.
                    slot.Online = null;
                    if (fighting) slot.IsBot = true;
                    else Match.Remove(slot);
                }
                if (Match.Slots[0].IsJoined && !Match.Slots[0].IsBot) Match.Slots[0].Name = "Player 1";
            }
            if (_ownSlots != null)
            {
                Match.Slots.Clear();
                Match.Slots.AddRange(_ownSlots);
                _ownSlots = null;
                ConfigManager.Return();
                if (Match.State != MatchState.Lobby && Match.State != MatchState.Title) Match.ReturnToLobby();
            }
            Match.NotifySlots();
        }

        private int Begin(OnlineStatus status)
        {
            Status = status;
            Notice = null;
            _sentLobby = _sentConfig = _sentMatch = _shownConfig = null;
            _shown = null;
            _configChanged = true;
            return ++_attempt;
        }

        private void Fail(int attempt, Exception e)
        {
            if (attempt != _attempt) return;
            if (!(e is OnlineException)) Debug.LogWarning($"[RelicRumble] Online play: {e.Message}");
            Leave(e is OnlineException ? e.Message : Trouble);
        }

        // Lets a player who drops out get their seat back.
        private static string PlayerId()
        {
            string id = PlayerPrefs.GetString("online.id", "");
            if (id.Length > 0) return id;
            id = Guid.NewGuid().ToString("N");
            PlayerPrefs.SetString("online.id", id);
            return id;
        }

        private void Update()
        {
            if (IsHost) UpdateHost();
            else if (_guest != null) UpdateGuest();
        }

        // ---- Host ----

        // One player per PC: other local players give up their seats, and bots stay.
        private void TakeHostSeat()
        {
            if (PhoneRoom.Instance != null && PhoneRoom.Instance.Room != null) PhoneRoom.Instance.CloseRoom();
            for (int i = 1; i < Match.Slots.Count; i++)
                if (Match.Slots[i].IsJoined && !Match.Slots[i].IsBot) Match.Remove(Match.Slots[i]);
            var own = Match.Slots[0];
            own.IsJoined = true;
            own.IsBot = false;
            own.Name = CleanName(PlayerName, "Player 1");
            Match.NotifySlots();
        }

        /// <summary>The host edits everything except other people's class and team.</summary>
        public bool CanEdit(PlayerSlotSetup slot) => IsGuest ? slot.SlotIndex == _guest.Seat : slot.Online == null;

        /// <summary>Tells a guest that the host has removed them. The caller frees the seat.</summary>
        public void Kick(PlayerSlotSetup slot)
        {
            if (_link == null || !slot.Online.Connected) return;
            _link.Send(slot.Online.Peer, new OnlineMessage { type = "kicked" }.Json());
            _link.Close(slot.Online.Peer);
        }

        private void UpdateHost()
        {
            _link.Update();
            if (_link.Broken) { Leave(Closed); return; }
            while (_link.Inbox.Count > 0)
            {
                var (peer, text) = _link.Inbox.Dequeue();
                Receive(peer, text);
            }
            while (_link.Packets.Count > 0)
            {
                var (peer, bytes) = _link.Packets.Dequeue();
                var seat = Match.Slots.Find(s => s.Online?.Peer == peer)?.Online;
                if (seat != null && bytes[0] == (byte)OnlinePacket.Controls && ControlsFrame.TryRead(bytes, out var controls) &&
                    controls.Round == Match.CountRound) seat.Input.Apply(controls);
            }
            OnlineFx.Set(Match.Slots.Exists(s => s.Online?.Connected == true) ? OnlineFx.Mode.Record : OnlineFx.Mode.Normal);
            if (Time.realtimeSinceStartup >= _nextSync) SyncLobby();
            SendMatch();
        }

        private void SyncLobby()
        {
            _nextSync = Time.realtimeSinceStartup + SyncSeconds;
            foreach (var slot in Match.Slots)
                if (slot.Online?.Connected == false && Match.State == MatchState.Lobby &&
                    Time.realtimeSinceStartup - slot.Online.DroppedAt > SeatHoldSeconds) Match.Remove(slot);

            string lobby = new OnlineMessage { type = "lobby", seats = Match.Slots.Select(Describe).ToArray() }.Json();
            if (lobby != _sentLobby) Broadcast(_sentLobby = lobby);
            if (!_configChanged) return;
            _configChanged = false;
            string config = new OnlineMessage { type = "config", config = JsonUtility.ToJson(ConfigManager.Current) }.Json();
            if (config != _sentConfig) Broadcast(_sentConfig = config);
        }

        // Goes out at once, so that a new round's arena is ready before its first frames.
        private void SendMatch()
        {
            string match = new OnlineMessage { type = "match", match = Match.DescribeMatch() }.Json();
            if (match == _sentMatch) return;
            // The lobby and rules come first, because guests build the arena from them.
            SyncLobby();
            Broadcast(_sentMatch = match);
        }

        // After every fighter has moved.
        private void LateUpdate()
        {
            if (!IsHost) return;
            if (Match.State == MatchState.Lobby || Match.State == MatchState.Title) { OnlineFx.Take(); return; } // Menu clicks stay here.
            float now = Time.realtimeSinceStartup;
            if (now < _nextFrame) return;
            _nextFrame = Mathf.Max(now - .02f, _nextFrame) + 1f / ConfigManager.Current.online.updatesPerSecond;
            byte round = Match.CountRound;
            byte[] effects = OnlineFx.Take();
            byte[] frame = null, sparks = null;
            foreach (var slot in Match.Slots)
            {
                if (slot.Online?.Connected != true) continue;
                _link.SendFast(slot.Online.Peer, frame ??= OnlineFrame.Capture(Match, round).Write());
                if (effects == null) continue;
                if (sparks == null)
                {
                    sparks = new byte[effects.Length + 6];
                    sparks[0] = (byte)OnlinePacket.Effects;
                    BitConverter.GetBytes(now).CopyTo(sparks, 1);
                    sparks[5] = round;
                    effects.CopyTo(sparks, 6);
                }
                _link.Send(slot.Online.Peer, sparks);
            }
        }

        private static OnlineSeatInfo Describe(PlayerSlotSetup slot) => new()
        {
            joined = slot.IsJoined, bot = slot.IsBot, online = slot.Online != null, connected = slot.Online?.Connected ?? true,
            name = slot.Name, classId = (int)slot.SelectedClass, team = slot.TeamIndex
        };

        private void Broadcast(string text)
        {
            foreach (var slot in Match.Slots)
                if (slot.Online?.Connected == true) _link.Send(slot.Online.Peer, text);
        }

        private void Receive(int peer, string text)
        {
            var slot = Match.Slots.Find(s => s.Online?.Peer == peer);
            if (text == null)
            {
                if (slot == null) return;
                slot.Online.Peer = 0;
                slot.Online.DroppedAt = Time.realtimeSinceStartup;
                Match.NotifySlots();
                return;
            }
            var message = OnlineMessage.Parse(text);
            if (message == null) return;
            if (slot == null)
            {
                if (message.type == "hello") Welcome(peer, message);
                return;
            }
            if (Match.State != MatchState.Lobby) return;
            if (message.type == "class" && Enum.IsDefined(typeof(ClassId), message.value)) slot.SelectedClass = (ClassId)message.value;
            if (message.type == "team") slot.TeamIndex = 1 - slot.TeamIndex;
            Match.NotifySlots();
        }

        private void Welcome(int peer, OnlineMessage hello)
        {
            void Refuse(string reason)
            {
                _link.Send(peer, new OnlineMessage { type = "refused", reason = reason }.Json());
                _link.Close(peer);
            }
            if (hello.build != Build) { Refuse("build"); return; }
            string id = string.IsNullOrEmpty(hello.id) || hello.id.Length > 100 ? "guest" : hello.id;
            var slot = Match.Slots.Find(s => s.Online?.Id == id);
            // A second copy of the game on one PC shares its ID, so it counts as another player.
            if (slot?.Online.Connected == true) { slot = null; id += "#" + peer; }
            if (slot == null)
            {
                if (Match.State != MatchState.Lobby) { Refuse("started"); return; }
                slot = Match.Slots.Find(s => !s.IsJoined) ?? Match.Slots.Find(s => s.IsBot)
                    ?? Match.Slots.Find(s => s.Online?.Connected == false);
                if (slot == null) { Refuse("full"); return; }
                Match.Remove(slot);
                slot.IsJoined = true;
                slot.IsBot = false;
                slot.Name = CleanName(hello.name, $"Player {slot.SlotIndex + 1}");
                slot.Online = new OnlineSeat { Id = id };
            }
            slot.Online.Peer = peer;
            slot.Online.Input.Reset();
            _link.Send(peer, new OnlineMessage { type = "seat", value = slot.SlotIndex }.Json());
            // Send this guest everything, including what the others already have.
            _sentLobby = _sentConfig = _sentMatch = null;
            _configChanged = true;
            _nextSync = 0;
            Match.NotifySlots();
        }

        // ---- Guest ----

        public void PickClass(ClassId id) => _guest?.PickClass(id);
        public void SwitchTeam() => _guest?.SwitchTeam();

        private void UpdateGuest()
        {
            _guest.Update();
            if (_guest.Ended != null) { Leave(_guest.Ended); return; }
            if (!_guest.Joined) return;
            if (Status == OnlineStatus.Joining)
            {
                Status = OnlineStatus.Guest;
                _lastCode = Code;
                if (PhoneRoom.Instance != null && PhoneRoom.Instance.Room != null) PhoneRoom.Instance.CloseRoom();
                _ownSlots = new List<PlayerSlotSetup>(Match.Slots);
                Match.Slots.Clear();
                for (int i = 0; i < Seats; i++) Match.Slots.Add(new PlayerSlotSetup { SlotIndex = i });
                OnlineFx.Set(OnlineFx.Mode.Mute);
                _watch = new OnlineWatch(_guest);
            }
            if (_guest.Config != _shownConfig) ConfigManager.Borrow(_shownConfig = _guest.Config);
            if (_guest.Lobby != _shown) ShowLobby();
            _watch.Update(Match);
        }

        private void ShowLobby()
        {
            _shown = _guest.Lobby;
            for (int i = 0; i < Seats; i++)
            {
                var seat = _shown[i];
                var slot = Match.Slots[i];
                slot.IsJoined = seat.joined;
                slot.IsBot = seat.bot;
                slot.Name = CleanName(seat.name, "Open Slot");
                slot.TeamIndex = seat.team == 1 ? 1 : 0;
                slot.SelectedClass = ClassCatalog.Get((ClassId)seat.classId).Id;
                slot.Online = seat.online ? new OnlineSeat { Peer = seat.connected ? 1 : 0 } : null;
            }
            Match.NotifySlots();
        }
    }
}
