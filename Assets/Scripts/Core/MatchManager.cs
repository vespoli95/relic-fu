using System;
using System.Collections;
using System.Collections.Generic;
using RelicRumble.AI;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Input;
using RelicRumble.Platform;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.Core
{
    public enum MatchState
    {
        Title,
        Lobby,
        Countdown,
        Playing,
        RoundOver,
        Standings,
        MatchOver
    }

    public class PlayerSlotSetup
    {
        public int SlotIndex;
        public string Name;
        public bool IsBot;
        public bool IsJoined;
        public int TeamIndex; // 0 = Sun (Gold), 1 = Moon (Azure) when TeamMode is on
        public ClassId SelectedClass;
        public int Score;
        public int MatchKills;
        public int MatchDeflects;
        public int Outlasted, Points, Gained, Rank;
        public int KnockoutFrame;
        public bool WonRound;
        public PhoneInput Phone;
        public OnlineSeat Online;
        public int Pad = -1;
    }

    /// <summary>
    /// Orchestrates the fast-paced couch party loop:
    /// - Up to 8 fighters (Humans + AI Bots)
    /// - Free-For-All OR Team Mode (Sun vs Moon)
    /// - Rotating Medieval Arenas + Mid-Round Relics
    /// - Dramatic Final-Kill Slow-Mo Cam + Post-Match Party Awards
    /// - Live game_config.json hot-reloading
    /// </summary>
    public partial class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        public MatchState State { get; private set; } = MatchState.Title;
        public bool IsPaused { get; private set; }
        public bool IsTuningMenuOpen => _isTuningMenuOpen;
        public bool IsFrozen => IsPaused || _isTuningMenuOpen;
        public bool IsGameplayActive => State == MatchState.Playing && !IsFrozen;
        public float AutoStart { get; private set; }
        public List<PlayerSlotSetup> Standings { get; } = new();
        private bool _checkRound;

        public void Pause(bool paused)
        {
            if (State == MatchState.Title || State == MatchState.Lobby || State == MatchState.MatchOver || IsOnlineGuest) return;
            IsPaused = paused;
            RefreshTimeScale();
        }
        public float RoundTimerRemaining { get; private set; }
        public float CountdownRemaining { get; private set; }
        /// <summary>While this runs, the fighters walk in over the drawbridge. Only before the first round.</summary>
        public float EntranceRemaining { get; private set; }
        public float EntranceElapsed => ConfigManager.Current.match.entranceSeconds - EntranceRemaining;
        public float TitleDuration { get; private set; }
        public float TitleRemaining { get; private set; }
        public float CurrentSuddenDeathRadius { get; private set; } = 99f;
        /// <summary>Seconds since the round was won, until the scores show. Each PC counts its own.</summary>
        public float WinnerSeconds { get; private set; }
        /// <summary>How far the camera is on its way to the winner, from 0 to 1. It waits for the slow motion to end.</summary>
        public float WinnerZoom
        {
            get
            {
                var cfg = ConfigManager.Current.match;
                if (State != MatchState.RoundOver || cfg.winnerZoomSeconds <= 0f) return 0f;
                return Mathf.SmoothStep(0f, 1f, (WinnerSeconds - cfg.finalKillSlowMoDuration) / cfg.winnerZoomSeconds);
            }
        }
        /// <summary>How dark the screen is between the end of a round and its scores, from 0 to 1. The tutorial shows no scores.</summary>
        public float RoundFade
        {
            get
            {
                var cfg = ConfigManager.Current.match;
                float fade = Mathf.Min(cfg.roundFadeSeconds, cfg.roundEndDelay * .5f);
                if (fade <= 0f || Tutorial != null) return 0f;
                if (State == MatchState.RoundOver) return Mathf.Clamp01((WinnerSeconds - cfg.roundEndDelay + fade) / fade);
                return State == MatchState.Standings || State == MatchState.MatchOver ? Mathf.Clamp01(1f - _scoresSeconds / fade) : 0f;
            }
        }
        private float _scoresSeconds;
        public bool IsSuddenDeath => State == MatchState.Playing && RoundTimerRemaining <= 0f;
        // Kept packed, so guests can show them in their own language.
        private string _banner = "CHOOSE YOUR MYSTICAL CLASS", _killFeed = "";
        public string StatusBanner => Words.Show(_banner);
        public string KillFeedText => Words.Show(_killFeed);
        public int RoundNumber { get; private set; }

        public List<PlayerSlotSetup> Slots { get; } = new List<PlayerSlotSetup>();
        public List<FighterController> Fighters { get; } = new List<FighterController>();

        public event Action OnStateChanged;

        private bool _isTuningMenuOpen;
        private float _hitStopTimer;
        private float _slowMoTimer;
        private float _shrineSpawnTimer;
        private float _configPollTimer;
        private float _killFeedTimer;
        private Coroutine _flowCoroutine;

        private void Awake()
        {
            Instance = this;
            InitializeDefaultSlots();
            ConfigManager.OnConfigChanged += HandleConfigChanged;
            Inks.Apply();
            RefreshTimeScale();
        }

        private void OnDestroy()
        {
            ConfigManager.OnConfigChanged -= HandleConfigChanged;
            CloseTutorial();
            Time.timeScale = 1f;
        }

        private void HandleConfigChanged(GameConfigData _)
        {
            Inks.Apply();
            RefreshTimeScale();
        }

        private void InitializeDefaultSlots()
        {
            Slots.Clear();
            int botCount = ConfigManager.Current.match.botCount;
            for (int i = 0; i < 8; i++)
            {
                bool bot = i > 0 && i <= botCount;
                Slots.Add(new PlayerSlotSetup
                {
                    SlotIndex = i, Name = bot ? $"Bot {i}" : "Open Slot",
                    IsBot = true, IsJoined = bot, TeamIndex = i % 2,
                    SelectedClass = ClassCatalog.GetByIndex(UnityEngine.Random.Range(0, ClassCatalog.All.Count)).Id
                });
            }
        }

        /// <summary>A random class, but not the one this seat had.</summary>
        private static ClassId AnotherClass(ClassId old) =>
            ClassCatalog.GetByIndex((int)old + UnityEngine.Random.Range(1, ClassCatalog.All.Count)).Id;

        // Leaves the title and its main menu. Matches return to the lobby.
        public void OpenLobby()
        {
            if (State != MatchState.Title) return;
            State = MatchState.Lobby;
            OnStateChanged?.Invoke();
        }

        /// <summary>Goes back to the title and its main menu. Everyone keeps their seat.</summary>
        public void OpenMenu()
        {
            if (State != MatchState.Lobby || IsOnline) return;
            AutoStart = 0;
            State = MatchState.Title;
            OnStateChanged?.Invoke();
        }

        // Online games have one player per PC. Guests only change their own class and team.
        private static bool IsOnline => OnlineRoom.Instance != null && (OnlineRoom.Instance.IsHost || OnlineRoom.Instance.IsGuest);
        private static bool IsOnlineGuest => OnlineRoom.Instance != null && OnlineRoom.Instance.IsGuest;
        public static bool CanEdit(PlayerSlotSetup slot) => !IsOnline || OnlineRoom.Instance.CanEdit(slot);
        public void NotifySlots() => OnStateChanged?.Invoke();

        public void JoinPad(int pad)
        {
            if (State != MatchState.Lobby || IsOnline || Slots.Exists(s => s.Pad == pad)) return;
            var slot = Slots.Find(s => !s.IsJoined);
            if (slot == null) return;
            slot.IsJoined = true;
            slot.IsBot = false;
            slot.Pad = pad;
            slot.Name = $"Gamepad {pad + 1}";
        }

        public void Remove(PlayerSlotSetup slot)
        {
            if (IsOnlineGuest || (IsOnline && slot.SlotIndex == 0)) return;
            if (slot.Online != null) OnlineRoom.Instance.Kick(slot);
            slot.Online = null;
            slot.Phone = null;
            slot.Pad = -1;
            slot.IsJoined = false;
            slot.IsBot = true;
            slot.Name = "Open Slot";
            // Whoever sits here next starts with a new one.
            slot.SelectedClass = AnotherClass(slot.SelectedClass);
            OnStateChanged?.Invoke();
        }

        public void SetTuningMenuOpen(bool open)
        {
            _isTuningMenuOpen = open;
            RefreshTimeScale();
            OnStateChanged?.Invoke();
        }

        private void RefreshTimeScale()
        {
            if (IsOnlineGuest) { Time.timeScale = _hostTimeScale; return; }
            float basePace = Mathf.Clamp(ConfigManager.Current.match.gamePaceScale, 0.35f, 1.5f);
            if (IsFrozen)
            {
                Time.timeScale = 0f;
            }
            else if (_hitStopTimer > 0f)
            {
                Time.timeScale = 0.05f;
            }
            else if (_slowMoTimer > 0f)
            {
                Time.timeScale = Mathf.Min(ConfigManager.Current.match.finalKillSlowMoScale, basePace);
            }
            else
            {
                Time.timeScale = basePace;
            }
        }

        public void CycleSlotClass(int slotIndex, int delta)
        {
            if (slotIndex < 0 || slotIndex >= Slots.Count) return;
            var classes = ClassCatalog.All;
            for (int i = 0; i < classes.Count; i++)
            {
                if (classes[i].Id != Slots[slotIndex].SelectedClass) continue;
                SetSlotClass(slotIndex, ClassCatalog.GetByIndex(i + delta).Id);
                return;
            }
        }

        public void SetSlotClass(int slotIndex, ClassId classId)
        {
            if (slotIndex < 0 || slotIndex >= Slots.Count) return;
            if (Slots[slotIndex].SelectedClass == classId || !CanEdit(Slots[slotIndex])) return;
            if (IsOnlineGuest) { OnlineRoom.Instance.PickClass(classId); return; }
            Slots[slotIndex].SelectedClass = classId;
            OnStateChanged?.Invoke();
        }

        public void ToggleSlotTeam(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= Slots.Count) return;
            if (!CanEdit(Slots[slotIndex])) return;
            if (IsOnlineGuest) { OnlineRoom.Instance.SwitchTeam(); return; }
            Slots[slotIndex].TeamIndex = 1 - Slots[slotIndex].TeamIndex;
            OnStateChanged?.Invoke();
        }

        public void ToggleSlotMode(int slotIndex)
        {
            if (State != MatchState.Lobby || IsOnlineGuest || slotIndex < 0 || slotIndex >= Slots.Count) return;
            var slot = Slots[slotIndex];
            if (slot.Phone != null) slot.Phone.Kick();
            if (!slot.IsJoined)
            {
                slot.IsJoined = true;
                slot.IsBot = slotIndex != 0;
                slot.Name = slot.IsBot ? $"Bot {slotIndex}" : "Player 1";
            }
            else if (slot.IsBot && slotIndex == 1 && !IsOnline)
            {
                slot.IsBot = false;
                slot.Name = "Player 2";
            }
            else { Remove(slot); return; }
            OnStateChanged?.Invoke();
        }

        /// <summary>The second player on the keyboard has the second seat. A bot makes way for them.</summary>
        public bool CanJoinSecondKeyboard => State == MatchState.Lobby && !IsOnline && Slots[0].IsJoined && (!Slots[1].IsJoined || Slots[1].IsBot);

        public void JoinSecondKeyboard()
        {
            if (!CanJoinSecondKeyboard) return;
            if (!Slots[1].IsJoined) ToggleSlotMode(1);
            ToggleSlotMode(1);
        }

        public bool CanStart()
        {
            if (IsOnlineGuest) return false;
            int joined = 0, teams = 0;
            foreach (var slot in Slots)
            {
                if (!slot.IsJoined) continue;
                if (State == MatchState.Lobby && slot.Phone != null && !slot.Phone.Connected) return false;
                joined++;
                teams |= 1 << slot.TeamIndex;
            }
            return joined >= 2 && (!ConfigManager.Current.match.teamMode || teams == 3);
        }

        public void StartFromLobby()
        {
            if (IsOnlineGuest) return;
            if (!Slots.Exists(s => s.IsJoined)) ToggleSlotMode(0);
            var first = Slots.Find(s => s.IsJoined);
            if (!Slots.Exists(s => s.IsJoined && s != first))
            {
                // A single bot selected before Quick Match needs a keyboard opponent.
                var rival = first.IsBot && !Slots[0].IsJoined
                    ? Slots[0] : Slots.Find(s => s.SlotIndex > 0 && !s.IsJoined);
                rival.TeamIndex = 1 - first.TeamIndex;
                ToggleSlotMode(rival.SlotIndex);
            }
            StartNewMatch();
        }

        public void StartNewMatch()
        {
            if (IsOnlineGuest) return;
            if (!CanStart()) return;
            Standings.Clear();
            _relicSpots.Clear();
            _relicMisses = 0;
            if (State == MatchState.MatchOver)
            {
                foreach (var s in Slots)
                {
                    if (s.Phone == null || s.Phone.Connected) continue;
                    s.Phone = null;
                    s.IsBot = true;
                    s.Name = $"Bot {s.SlotIndex + 1}";
                }
            }
            AutoStart = 0;
            IsPaused = false;
            for (int i = 0; i < Slots.Count; i++)
            {
                Slots[i].Score = Slots[i].Points = Slots[i].Outlasted = 0;
                Slots[i].WonRound = false;
                if (Slots[i].Phone != null) Slots[i].Phone.Ready = false;
                Slots[i].MatchKills = 0;
                Slots[i].MatchDeflects = 0;
            }
            RoundNumber = 0;
            StartNextRound();
        }

        public void ReturnToLobby()
        {
            CloseTutorial();
            IsPaused = false;
            _checkRound = false;
            AutoStart = 0;
            foreach (var slot in Slots)
            {
                if (slot.Phone == null) continue;
                slot.Phone.Ready = false;
                if (!slot.Phone.Connected) Remove(slot);
            }
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            TitleRemaining = EntranceRemaining = 0f;
            _slowMoTimer = 0f;
            _hitStopTimer = 0f;
            RefreshTimeScale();
            ClearRoundEntities();
            ForgetHost();
            State = MatchState.Lobby;
            if (PhoneRoom.Instance != null) PhoneRoom.Instance.Visible = false;
            _banner = "CHOOSE YOUR MYSTICAL CLASS";
            _killFeed = "";
            OnStateChanged?.Invoke();
        }

        public void StartNextRound()
        {
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _flowCoroutine = StartCoroutine(RunRoundRoutine());
        }

        private IEnumerator RunRoundRoutine()
        {
            _slowMoTimer = 0f;
            _hitStopTimer = 0f;
            RefreshTimeScale();
            ClearRoundEntities();

            RoundNumber++;
            CountRound++;
            ArenaBuilder.Instance?.BuildArena(RoundNumber);
            SpawnFighters();

            var matchCfg = ConfigManager.Current.match;
            RoundTimerRemaining = matchCfg.roundTimeSeconds;
            // The first relic comes early enough to matter in a short round.
            _shrineSpawnTimer = matchCfg.shrineSpawnInterval * 0.35f;
            CurrentSuddenDeathRadius = Mathf.Max(ArenaBuilder.Width, ArenaBuilder.Depth) * 0.65f;
            ArenaBuilder.Instance?.UpdateSuddenDeathVisual(false, CurrentSuddenDeathRadius);

            State = MatchState.Countdown;
            CountdownRemaining = matchCfg.roundStartCountdown;
            string arenaTitle = ArenaBuilder.Instance != null ? ArenaBuilder.Instance.CurrentArenaName : "Arena";
            TitleDuration = Mathf.Max(0f, matchCfg.battleTitleSeconds);
            TitleRemaining = 0f;
            EntranceRemaining = RoundNumber == 1 && ArenaBuilder.Instance != null ? matchCfg.entranceSeconds : 0f;
            _banner = Words.Pack("ROUND {0} • {1}", RoundNumber, Words.Upper(arenaTitle));
            OnStateChanged?.Invoke();

            if (EntranceRemaining > 0f)
            {
                var entrance = new Entrance(Fighters, ArenaBuilder.Instance, EntranceRemaining);
                entrance.Show(0f, 0f);
                // Let the slow arena-loading frame pass, so nobody jumps ahead.
                yield return null;
                while (EntranceRemaining > 0f)
                {
                    yield return null;
                    if (IsFrozen) continue;
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                    EntranceRemaining = Mathf.Max(0f, EntranceRemaining - dt);
                    entrance.Show(EntranceElapsed, dt);
                }
                entrance.Finish();
            }
            else if (CountdownRemaining > 0f) yield return null;

            for (int last = 0; CountdownRemaining > 0f;)
            {
                int number = Mathf.CeilToInt(CountdownRemaining);
                if (number != last && !IsFrozen)
                {
                    last = number;
                    SoundFX.Play(SfxType.WarDrum, 0.75f, 0f);
                }
                yield return null;
                if (!IsFrozen) CountdownRemaining = Mathf.Max(0f, CountdownRemaining - Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            }

            TitleRemaining = TitleDuration;
            if (RoundNumber == 1 && TitleRemaining > 0f) SoundFX.Play(SfxType.BattleHorns, 0.95f, 0f);
            SoundFX.Play(SfxType.WarDrum, 1f, 0f);
            SoundFX.Play(SfxType.Clash, 0.5f);
            State = MatchState.Playing;
            foreach (var slot in Slots) slot.Phone?.Haptic("round_start");
            _banner = "";
            OnStateChanged?.Invoke();
        }

        private void SpawnFighters()
        {
            Fighters.Clear();
            int spawnCursor = 0;
            bool isTeams = ConfigManager.Current.match.teamMode;

            for (int i = 0; i < Slots.Count; i++)
            {
                var slot = Slots[i];
                if (!slot.IsJoined) continue;

                var classDef = ClassCatalog.Get(slot.SelectedClass);
                var go = new GameObject($"Fighter_Slot{slot.SlotIndex}_{classDef.Id}");
                var controller = go.AddComponent<FighterController>();

                slot.KnockoutFrame = int.MaxValue;
                slot.Phone?.Reset();
                slot.Online?.Input.Reset();
                IInputSource input = Tutorial != null ? Tutorial.InputFor(i) : slot.Phone != null ? (IInputSource)slot.Phone : slot.Online != null ? slot.Online.Input : slot.IsBot
                    ? (IInputSource)new BotInputSource()
                    // One player per PC online, so the first gamepad works without joining.
                    : IsOnline ? new HumanInputSource(0, 0)
                    : new HumanInputSource(slot.Pad >= 0 ? -1 : slot.SlotIndex, slot.Pad);

                Vector3 spawn = Tutorial != null ? Tutorial.SpawnFor(i) : ArenaBuilder.Instance != null
                    ? ArenaBuilder.Instance.GetSpawnPoint(spawnCursor)
                    : new Vector3(spawnCursor * 3f - 4f, 0f, 0f);
                spawnCursor++;

                int team = isTeams ? slot.TeamIndex : -1;
                controller.Initialize(slot.SlotIndex, slot.Name, classDef, input, slot.IsBot, spawn, team);
                Fighters.Add(controller);
            }

            CameraRig.Instance?.SetTargets(Fighters);
        }

        // Where relics have appeared in this match, in any of its rounds.
        private readonly List<Vector3> _relicSpots = new();
        private int _relicMisses;

        /// <summary>Finds a place for the next relic, well away from where the earlier ones of this match were.</summary>
        internal bool TryFindRelicSpot(out Vector3 best)
        {
            best = Vector3.zero;
            var free = new List<Vector3>();
            for (int i = 0; i < 16 && ArenaBuilder.Instance != null; i++)
            {
                if (!ArenaBuilder.Instance.TryGetInteriorPoint(out var spot)) continue;
                // In sudden death, not where the ring is about to be.
                if (new Vector2(spot.x, spot.z).magnitude > CurrentSuddenDeathRadius - 4f) continue;
                // A fountain, a seal or a trap would hide under the altar.
                if (SunstoneFountain.IsNear(spot, 3.4f) || ArenaRune.IsNear(spot, 2.8f) || SpikeTrap.IsNear(spot, 2.8f)) continue;
                free.Add(spot);
            }
            // They move closer together when a long match has filled the arena, but never onto the same spot.
            foreach (float apart in new[] { 3.5f, 2.2f, 1.2f })
            {
                float far = -1f;
                foreach (var spot in free)
                {
                    if (_relicSpots.Exists(old => new Vector2(old.x - spot.x, old.z - spot.z).sqrMagnitude < apart * apart)) continue;
                    // Somewhere everyone has to walk to: the spot whose closest fighter is the farthest away.
                    float near = float.MaxValue;
                    foreach (var f in Fighters)
                        if (f != null && f.IsAlive) near = Mathf.Min(near, Vector3.Distance(f.transform.position, spot));
                    if (near <= far) continue;
                    far = near;
                    best = spot;
                }
                if (far < 0f) continue;
                _relicSpots.Add(best);
                _relicMisses = 0;
                return true;
            }
            // Several misses in a row mean that no room is left, or a small arena would get no more relics. Forget the oldest spots.
            // Sudden death leaves too little room to tell.
            if (free.Count > 0 && !IsSuddenDeath && ++_relicMisses >= 8)
            {
                _relicSpots.RemoveRange(0, Mathf.Min(5, _relicSpots.Count));
                _relicMisses = 0;
            }
            return false;
        }

        private void ClearRoundEntities()
        {
            CombatProjectile.ClearAll();
            HazardZone.ClearAll();
            RelicShrine.ClearAll();
            for (int i = 0; i < Fighters.Count; i++)
            {
                if (Fighters[i] != null) Destroy(Fighters[i].gameObject);
            }
            Fighters.Clear();
        }

        public void TriggerHitStop(float scale = 1f)
        {
            float dur = ConfigManager.Current.match.hitStopDuration * scale;
            if (dur <= 0.001f) return;
            _hitStopTimer = Mathf.Max(_hitStopTimer, dur);
            RefreshTimeScale();
        }

        public void RecordDeflect(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < Slots.Count)
            {
                Slots[slotIndex].MatchDeflects++;
            }
        }

        public void OnFighterEliminated(FighterController victim, FighterController attacker, string sourceLabel)
        {
            if (attacker != null && attacker != victim && (attacker.TeamIndex < 0 || attacker.TeamIndex != victim.TeamIndex) && attacker.SlotIndex >= 0 && attacker.SlotIndex < Slots.Count)
            {
                Slots[attacker.SlotIndex].MatchKills++;
                Slots[attacker.SlotIndex].Phone?.Haptic("kill");
            }

            string victimName = Words.Name(victim.DisplayName);
            _killFeed = attacker != null && attacker != victim
                ? Words.Pack("{0} felled {1} ({2})", Words.Name(attacker.DisplayName), victimName, sourceLabel)
                : Words.Pack("The Arena felled {0} ({1})", victimName, sourceLabel);
            _killFeedTimer = 2.8f;

            SwitchPlatformConfig.Instance?.PulseRumble(Slots[victim.SlotIndex].Pad, 0.6f, 0.8f, 0.18f);
            if (attacker != null && !attacker.IsBot)
                SwitchPlatformConfig.Instance?.PulseRumble(Slots[attacker.SlotIndex].Pad, 0.2f, 0.5f, 0.10f);

            Slots[victim.SlotIndex].KnockoutFrame = Time.frameCount;
            _checkRound = true;
        }

        private void LateUpdate()
        {
            // Finish the whole simulation frame before resolving simultaneous knockouts.
            if (!_checkRound) return;
            _checkRound = false;
            if (Tutorial != null) EndTutorialFight();
            else CheckRoundEndCondition();
        }

        private void CheckRoundEndCondition()
        {
            if (State != MatchState.Playing) return;

            bool isTeams = Fighters.Exists(f => f.TeamIndex >= 0);
            int aliveCount = 0;
            FighterController lastAlive = null;
            int aliveTeamMask = 0;
            int survivingTeam = -1;

            for (int i = 0; i < Fighters.Count; i++)
            {
                var f = Fighters[i];
                if (f != null && f.IsAlive)
                {
                    aliveCount++;
                    lastAlive = f;
                    if (isTeams && f.TeamIndex >= 0)
                    {
                        aliveTeamMask |= (1 << f.TeamIndex);
                        survivingTeam = f.TeamIndex;
                    }
                }
            }

            bool roundFinished = isTeams
                ? (aliveCount == 0 || aliveTeamMask == 1 || aliveTeamMask == 2)
                : (aliveCount <= 1);

            if (roundFinished)
            {
                // Dramatic Final-Kill Slow-Mo!
                _slowMoTimer = ConfigManager.Current.match.finalKillSlowMoDuration;
                RefreshTimeScale();

                if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
                _flowCoroutine = StartCoroutine(HandleRoundEndRoutine(lastAlive, isTeams ? survivingTeam : -1));
            }
        }

        private IEnumerator HandleRoundEndRoutine(FighterController winner, int winningTeam)
        {
            State = MatchState.RoundOver;
            TitleRemaining = 0f;
            Standings.Clear();
            foreach (var slot in Slots)
            {
                if (!slot.IsJoined) continue;
                slot.WonRound = winningTeam >= 0 ? slot.TeamIndex == winningTeam : winner != null && slot.SlotIndex == winner.SlotIndex;
                if (slot.WonRound) slot.Phone?.Haptic("round_win");
                if (slot.Phone != null) slot.Phone.Ready = false;
                Standings.Add(slot);
            }
            bool isTeams = Fighters.Exists(f => f.TeamIndex >= 0);
            bool matchFinished = false;
            string winnerHeadline = "";

            if (isTeams && winningTeam >= 0)
            {
                string teamLabel = winningTeam == 0 ? "SUN TEAM (GOLD)" : "MOON TEAM (AZURE)";
                _banner = Words.Pack("{0} WINS ROUND {1}!", teamLabel, RoundNumber);
                SoundFX.Play(SfxType.RoundWin, 0.95f);

                for (int i = 0; i < Slots.Count; i++)
                {
                    if (Slots[i].IsJoined && Slots[i].TeamIndex == winningTeam)
                    {
                        Slots[i].Score++;
                        if (Slots[i].Score >= ConfigManager.Current.match.pointsToWin)
                        {
                            matchFinished = true;
                            winnerHeadline = Words.Pack("{0} CLAIMS THE RELIC CROWN!", teamLabel);
                        }
                    }
                }
            }
            else if (winner != null)
            {
                var slot = Slots[winner.SlotIndex];
                slot.Score++;
                _banner = Words.Pack("{0} ({1}) WINS ROUND {2}!", Words.Name(slot.Name), winner.ClassDef.Tuning.displayName, RoundNumber);
                SoundFX.Play(SfxType.RoundWin, 0.95f);

                if (slot.Score >= ConfigManager.Current.match.pointsToWin)
                {
                    matchFinished = true;
                    winnerHeadline = Words.Pack("{0} CLAIMS THE RELIC CROWN!", Words.Name(slot.Name));
                }
            }
            else
            {
                _banner = "DOUBLE KO! DRAW ROUND";
            }

            OnStateChanged?.Invoke();

            if (winner != null) SoundFX.Voice(winner.ClassDef.Id, "Victory", winner.transform.position.x);
            ScoreRound(Standings, isTeams);
            // The same clock as the camera and the fade, so the screen is always dark when the scores come.
            while (WinnerSeconds < ConfigManager.Current.match.roundEndDelay) yield return null;

            _slowMoTimer = 0f;
            RefreshTimeScale();

            if (matchFinished)
            {
                State = MatchState.MatchOver;
                _banner = winnerHeadline;
                OnStateChanged?.Invoke();
            }
            else
            {
                State = MatchState.Standings;
                CountdownRemaining = 3;
                OnStateChanged?.Invoke();
                while (CountdownRemaining > 0)
                {
                    if (!IsFrozen) CountdownRemaining -= Time.unscaledDeltaTime;
                    yield return null;
                }
                StartNextRound();
            }
        }

        public static void ScoreRound(List<PlayerSlotSetup> rows, bool teams)
        {
            foreach (var slot in rows)
            {
                foreach (var other in rows)
                    if ((!teams || other.TeamIndex != slot.TeamIndex) && other.KnockoutFrame < slot.KnockoutFrame)
                        slot.Outlasted++;
                int points = 100 * slot.Score + 10 * slot.MatchKills + slot.Outlasted;
                slot.Gained = points - slot.Points;
                slot.Points = points;
            }
            rows.Sort((a, b) => a.Points == b.Points ? a.SlotIndex.CompareTo(b.SlotIndex) : b.Points.CompareTo(a.Points));
            for (int i = 0; i < rows.Count; i++)
                rows[i].Rank = i > 0 && rows[i].Points == rows[i - 1].Points ? rows[i - 1].Rank : i + 1;
        }

        private void UpdateReadyCountdown()
        {
            bool any = false;
            foreach (var s in Slots)
            {
                if (s.Phone == null) continue;
                if (!s.Phone.Ready) { AutoStart = 0; return; }
                any = true;
            }
            if (!any || !CanStart() || IsFrozen) { AutoStart = 0; return; }
            if (AutoStart <= 0) AutoStart = 3;
            AutoStart -= Time.unscaledDeltaTime;
            if (AutoStart <= 0) StartNewMatch();
        }

        public string BuildAwardsSummary()
        {
            PlayerSlotSetup topKiller = null;
            PlayerSlotSetup topDeflector = null;
            for (int i = 0; i < Slots.Count; i++)
            {
                var s = Slots[i];
                if (!s.IsJoined) continue;
                if (topKiller == null || s.MatchKills > topKiller.MatchKills) topKiller = s;
                if (topDeflector == null || s.MatchDeflects > topDeflector.MatchDeflects) topDeflector = s;
            }

            string summary = "";
            if (topKiller != null && topKiller.MatchKills > 0)
                summary += Words.Pack("Slayer Award: {0} ({1} KOs)", Words.Name(topKiller.Name), topKiller.MatchKills);
            if (topDeflector != null && topDeflector.MatchDeflects > 0)
                summary += (summary.Length > 0 ? "   •   " : "") + Words.Pack("Deflect Master: {0} ({1} deflects)", Words.Name(topDeflector.Name), topDeflector.MatchDeflects);
            return Words.Show(summary);
        }

        private void Update()
        {
            if (State != MatchState.Standings && State != MatchState.MatchOver) _scoresSeconds = 0f;
            else if (!IsFrozen) _scoresSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (State != MatchState.RoundOver) WinnerSeconds = 0f;
            else if (!IsFrozen)
            {
                // Hold the wide shot through a final fall, then start the usual zoom.
                WinnerSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                if (Fighters.Exists(f => f != null && f.Falling))
                    WinnerSeconds = Mathf.Min(WinnerSeconds, ConfigManager.Current.match.finalKillSlowMoDuration);
            }
            if (IsOnlineGuest) return; // OnlineWatch follows the host's match.
            if (State == MatchState.Lobby) UpdateReadyCountdown();
            if (!IsFrozen)
            {
                bool changed = false;
                if (_hitStopTimer > 0f)
                {
                    _hitStopTimer -= Time.unscaledDeltaTime;
                    if (_hitStopTimer <= 0f) changed = true;
                }
                if (_slowMoTimer > 0f)
                {
                    _slowMoTimer -= Time.unscaledDeltaTime;
                    if (_slowMoTimer <= 0f) changed = true;
                }
                if (changed) RefreshTimeScale();
            }

            // Hot-reload external edits to game_config.json every 0.75s
            _configPollTimer += Time.unscaledDeltaTime;
            if (_configPollTimer >= 0.75f)
            {
                _configPollTimer = 0f;
                if (ConfigManager.PollExternalFileChange())
                {
                    _killFeed = "Hot-reloaded game_config.json!";
                    _killFeedTimer = 2.0f;
                    OnStateChanged?.Invoke();
                }
            }

            if (_killFeedTimer > 0f)
            {
                _killFeedTimer -= Time.unscaledDeltaTime;
                if (_killFeedTimer <= 0f) _killFeed = "";
            }

            if (!IsGameplayActive) return;
            if (TitleRemaining > 0f) TitleRemaining = Mathf.Max(0f, TitleRemaining - Time.unscaledDeltaTime);
            if (Tutorial != null) { Tutorial.Update(Time.deltaTime); return; }

            var matchCfg = ConfigManager.Current.match;

            // One relic waits at a time. The next one comes a while after someone took it.
            if (matchCfg.enableRelicShrines && !RelicShrine.IsOneWaiting)
            {
                _shrineSpawnTimer -= Time.deltaTime;
                if (_shrineSpawnTimer <= 0f)
                {
                    bool found = TryFindRelicSpot(out var spot);
                    // Without a spot, look again soon, but not in every frame.
                    _shrineSpawnTimer = found ? matchCfg.shrineSpawnInterval : .1f;
                    if (found) RelicShrine.SpawnRandom(spot);
                }
            }

            // Round countdown & Sudden Death ring
            RoundTimerRemaining -= Time.deltaTime;
            if (RoundTimerRemaining <= 0f)
            {
                CurrentSuddenDeathRadius = Mathf.Max(2.2f, CurrentSuddenDeathRadius - matchCfg.suddenDeathShrinkSpeed * Time.deltaTime);
                ArenaBuilder.Instance?.UpdateSuddenDeathVisual(true, CurrentSuddenDeathRadius);
                _banner = "SUDDEN DEATH — STAY INSIDE THE RUNE RING!";

                for (int i = 0; i < Fighters.Count; i++)
                {
                    var f = Fighters[i];
                    if (f == null || !f.IsAlive) continue;
                    Vector3 flat = new Vector3(f.transform.position.x, 0f, f.transform.position.z);
                    if (flat.magnitude > CurrentSuddenDeathRadius)
                    {
                        f.ReceiveLethalHit(null, -flat.normalized, "Sudden Death Ring");
                    }
                }
            }
        }
    }
}
