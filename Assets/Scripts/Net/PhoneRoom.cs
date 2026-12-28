using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.Net
{
    public sealed class PhoneRoom : MonoBehaviour
    {
        public static PhoneRoom Instance { get; private set; }
        public bool Visible;
        public string Room { get; private set; }
        public string Url { get; private set; }
        public Texture2D Code { get; private set; }
        public string Error { get; private set; }
        private ControllerServer _server;
        private float _nextSync;
        private string[] _addresses;
        private int _address;
        private string _language;
        private MatchManager Match => MatchManager.Instance;

        private void Awake() => Instance = this;

        public void Open()
        {
            Visible = true;
            if (_server != null) return;
            try
            {
                Error = null;
                _addresses = Dns.GetHostAddresses(Dns.GetHostName())
                    .Where(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                    .Select(ip => ip.ToString()).DefaultIfEmpty("127.0.0.1").ToArray();
                const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
                Room = new string(Enumerable.Range(0, 4).Select(_ => alphabet[UnityEngine.Random.Range(0, alphabet.Length)]).ToArray());
                _language = Words.Code;
                _server = new ControllerServer(PhonePage.Controller(), Resources.Load<TextAsset>("Bridge").bytes, Room);
                _address = -1;
                NextAddress();
            }
            catch (SocketException e) { Error = e.Message; }
        }

        public void NextAddress()
        {
            _address = (_address + 1) % _addresses.Length;
            Url = $"http://{_addresses[_address]}:{_server.Port}/?room={Room}&t=ws";
            var matrix = RoomCode.Encode(Url);
            if (Code == null) Code = new Texture2D(37, 37, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < 37; y++)
            for (int x = 0; x < 37; x++)
            {
                bool dark = x >= 4 && x < 33 && y >= 4 && y < 33 && matrix[x - 4, y - 4];
                Code.SetPixel(x, 36 - y, dark ? Color.black : Color.white);
            }
            Code.Apply();
        }

        public void Online() => Application.OpenURL($"http://127.0.0.1:{_server.Port}/bridge#{Room}");

        public void CloseRoom()
        {
            Visible = false;
            foreach (var slot in Match.Slots)
                if (slot.Phone != null) { slot.Phone.Kick(); Match.Remove(slot); }
            _server?.Dispose();
            _server = null;
            Room = null;
        }

        private void OnDestroy()
        {
            _server?.Dispose();
            if (Code != null) Destroy(Code);
            Instance = null;
        }

        private void Update()
        {
            if (_server == null) return;
            // Phones that are already open change when they load the page again.
            if (_language != Words.Code) { _language = Words.Code; _server.Controller = PhonePage.Controller(); }
            for (int i = 0; i < 160 && _server.Inbox.TryDequeue(out var packet); i++)
            {
                try { Receive(packet.client, packet.text); }
                catch (ArgumentException) { /* Ignore invalid JSON. */ }
            }
            if (Time.unscaledTime < _nextSync) return;
            _nextSync = Time.unscaledTime + .08f;
            foreach (var slot in Match.Slots)
            {
                if (slot.Phone == null) continue;
                if (slot.Phone.Connected) Sync(slot);
                else if (Match.State == MatchState.Lobby && Time.unscaledTime - slot.Phone.DisconnectedAt > 8f)
                    Match.Remove(slot);
            }
        }

        private static string Clean(string name, string fallback)
        {
            string clean = Regex.Replace(name ?? "", @"[^\p{L}\p{N} _!.\-']", "").Trim();
            return clean.Length == 0 ? fallback : clean.Substring(0, Math.Min(clean.Length, 14));
        }

        private void Receive(ControllerServer.Client client, string text)
        {
            var slot = Match.Slots.Find(s => s.Phone?.Client == client);
            if (text == null)
            {
                if (slot == null) return;
                slot.Phone.Client = null;
                slot.Phone.Ready = false;
                slot.Phone.DisconnectedAt = Time.unscaledTime;
                return;
            }
            var p = JsonUtility.FromJson<PhonePacket>(text);
            if (p == null) return;
            if (p.type == "join" && slot == null)
            {
                if (string.IsNullOrEmpty(p.clientId) || p.clientId.Length > 100) return;
                slot = Match.Slots.Find(s => s.Phone?.Id == p.clientId);
                if (slot == null && Match.State == MatchState.Lobby)
                {
                    slot = Match.Slots.Find(s => !s.IsJoined)
                        ?? Match.Slots.Find(s => s.IsBot)
                        ?? Match.Slots.Find(s => s.Phone?.Connected == false);
                    // A final phone can take the keyboard seat in a full TV party.
                    if (slot == null && Match.Slots.Count(s => s.Phone?.Connected == true) == 7 &&
                        Match.Slots[0].Phone == null && Match.Slots[0].Pad < 0) slot = Match.Slots[0];
                    if (slot != null) Match.Remove(slot);
                }
                if (slot == null)
                {
                    client.Send("{\"type\":\"room_full\",\"reason\":\"Room full or match in progress\"}", true);
                    return;
                }
                slot.Phone ??= new PhoneInput { Id = p.clientId };
                slot.Phone.Client = client;
                slot.Phone.Reset();
                slot.Name = Clean(p.name, slot.IsJoined ? slot.Name : $"Player {slot.SlotIndex + 1}");
                slot.IsJoined = true;
                slot.IsBot = false;
                Sync(slot, true);
                return;
            }
            if (slot == null) return;
            if (p.type == "ping")
                client.Send(JsonUtility.ToJson(new Pong { t = p.t }));
            if (p.type == "input" && Match.IsGameplayActive) slot.Phone.Apply(p);
            if (p.type != "lobby_action") return;
            if (p.action == "pause" || p.action == "resume") Match.Pause(p.action == "pause");
            if (p.action == "toggle_qr" && Match.State == MatchState.Lobby) Visible = !Visible;
            if (p.action == "toggle_ready" && Match.State == MatchState.MatchOver)
            {
                slot.Phone.Ready = !slot.Phone.Ready;
                if (Match.Slots.TrueForAll(s => s.Phone == null || !s.Phone.Connected || s.Phone.Ready)) Match.StartNewMatch();
                return;
            }
            if (Match.State != MatchState.Lobby) return;
            switch (p.action)
            {
                case "set_class": Match.SetSlotClass(slot.SlotIndex, ClassCatalog.GetByIndex(p.classId).Id); break;
                case "cycle_class": Match.CycleSlotClass(slot.SlotIndex, Math.Sign(p.delta)); break;
                case "toggle_team": Match.ToggleSlotTeam(slot.SlotIndex); break;
                case "toggle_ready": slot.Phone.Ready = !slot.Phone.Ready; break;
                case "request_start": Match.StartNewMatch(); break;
                case "set_name": slot.Name = Clean(p.name, slot.Name); break;
            }
            _nextSync = 0;
        }

        [Serializable] private class Pong { public string type = "pong"; public double t; }
        [Serializable] private class Hero
        {
            public int id;
            public string name, title, accentHex, primaryHex, weaponName, basicAttackName, basicAttackSummary;
            public string abilityName, abilityRoleTag, abilityDescription;
            public float abilityCooldown;
            public bool isBow, isMelee;
        }
        [Serializable] private class Result
        {
            public int slotIndex, classId, teamIndex, wins, kills, outlasted, points, gained, rank;
            public string name;
            public bool wonRound;
        }
        [Serializable] private class State
        {
            public string type, roomCode, matchState, arenaName, banner, name, blessing;
            public bool teamMode, ready, alive, isAirborne, paused, wonRound;
            public int slotIndex, classId, teamIndex, maxPlayers, roundNumber, wins, pointsToWin, hp, maxHp;
            public int joinedCount, connectedPhoneCount, readyPhoneCount, lobbyAutoStartSec;
            public float primaryCd, abilityCd, abilityActiveRem, dashCd, chargeNorm;
            public Hero[] classes;
        }
        [Serializable] private class Results : State { public Result[] standings; }
        [Serializable] private class RoundResults : Results { public int nextRoundIn; }

        private static string Shown(string name) => Words.Show(Words.Name(name));

        private void Sync(PlayerSlotSetup slot, bool welcome = false)
        {
            var mm = Match;
            var fighter = mm.Fighters.Find(f => f != null && f.SlotIndex == slot.SlotIndex);
            // Unity serializes null arrays as []. Omit standings until results are visible.
            // The touch controller distinguishes rematch votes by the absence of nextRoundIn.
            State state;
            if (!welcome && (mm.State == MatchState.Standings || mm.State == MatchState.MatchOver))
            {
                Results results = mm.State == MatchState.Standings
                    ? new RoundResults { nextRoundIn = Mathf.CeilToInt(mm.CountdownRemaining) }
                    : new Results();
                results.standings = mm.Standings.Select(s => new Result {
                    slotIndex = s.SlotIndex, name = Shown(s.Name), classId = (int)s.SelectedClass, teamIndex = s.TeamIndex,
                    wins = s.Score, wonRound = s.WonRound, kills = s.MatchKills, outlasted = s.Outlasted,
                    points = s.Points, gained = s.Gained, rank = s.Rank
                }).ToArray();
                state = results;
            }
            else state = new State();
            state.type = welcome ? "welcome" : "state_sync";
            if (welcome)
            {
                state.classes = ClassCatalog.All.Select(c => new Hero {
                    id = (int)c.Id, name = Words.Show(c.Tuning.displayName), title = Words.Show(c.Tuning.title),
                    isBow = c.Id == ClassId.Ranger, isMelee = c.IsMelee,
                    accentHex = "#" + ColorUtility.ToHtmlStringRGB(c.AccentColor),
                    primaryHex = "#" + ColorUtility.ToHtmlStringRGB(c.PrimaryColor),
                    weaponName = Words.Show(c.Tuning.weaponName), basicAttackName = Words.Show(c.BasicAttackName), basicAttackSummary = Words.Show(c.BasicAttackSummary),
                    abilityName = Words.Show(c.Tuning.abilityName), abilityRoleTag = Words.Show(c.AbilityRoleTag),
                    abilityDescription = Words.Show(c.Tuning.abilityDescription), abilityCooldown = c.Tuning.abilityCooldown
                }).ToArray();
            }
            state.roomCode = Room;
            state.matchState = mm.State.ToString();
            state.arenaName = Words.Show(ArenaBuilder.Instance.CurrentArenaName);
            state.banner = mm.StatusBanner;
            state.name = Shown(slot.Name);
            state.blessing = fighter != null ? Relics.Name(fighter.ActiveRelic) : "";
            state.teamMode = ConfigManager.Current.match.teamMode;
            state.ready = slot.Phone.Ready;
            state.paused = mm.IsFrozen;
            state.wonRound = slot.WonRound;
            state.slotIndex = slot.SlotIndex;
            state.classId = (int)slot.SelectedClass;
            state.teamIndex = slot.TeamIndex;
            state.maxPlayers = mm.Slots.Count;
            state.roundNumber = mm.RoundNumber;
            state.wins = slot.Score;
            state.pointsToWin = ConfigManager.Current.match.pointsToWin;
            state.alive = fighter?.IsAlive ?? false;
            state.hp = fighter?.CurrentHealth ?? 0;
            state.maxHp = fighter?.MaxHealth ?? ConfigManager.Current.combat.fighterMaxHealth;
            state.primaryCd = fighter?.PrimaryCooldownNormalized ?? 0;
            state.abilityCd = fighter?.AbilityCooldownNormalized ?? 0;
            state.dashCd = fighter?.DashCooldownNormalized ?? 0;
            state.abilityActiveRem = fighter?.AbilityActiveSecondsRemaining ?? 0;
            state.chargeNorm = fighter?.ChargeNormalized ?? 0;
            state.isAirborne = fighter?.IsAirborne ?? false;
            state.joinedCount = mm.Slots.Count(s => s.IsJoined);
            state.readyPhoneCount = mm.Slots.Count(s => s.Phone?.Ready == true);
            state.connectedPhoneCount = mm.Slots.Count(s => s.Phone?.Connected == true);
            state.lobbyAutoStartSec = Mathf.CeilToInt(mm.AutoStart);
            slot.Phone.Client.Send(JsonUtility.ToJson(state));
        }
    }
}
