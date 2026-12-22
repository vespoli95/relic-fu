using System;
using System.Collections;
using System.Collections.Generic;
using RelicFu.AI;
using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Input;
using RelicFu.Platform;
using UnityEngine;

namespace RelicFu.Core
{
    public enum MatchState
    {
        Lobby,
        Countdown,
        Playing,
        RoundOver,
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
    }

    /// <summary>
    /// Orchestrates the fast-paced couch party loop:
    /// - Up to 6 fighters (Humans + AI Bots)
    /// - Free-For-All OR Team Mode (Sun vs Moon)
    /// - Rotating Medieval Arenas + Mid-Round Relic Shrines
    /// - Dramatic Final-Kill Slow-Mo Cam + Post-Match Party Awards
    /// - Live game_config.json hot-reloading
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        public MatchState State { get; private set; } = MatchState.Lobby;
        public bool IsGameplayActive => State == MatchState.Playing && !_isTuningMenuOpen;
        public float RoundTimerRemaining { get; private set; }
        public float CountdownRemaining { get; private set; }
        public float CurrentSuddenDeathRadius { get; private set; } = 99f;
        public bool IsSuddenDeath => State == MatchState.Playing && RoundTimerRemaining <= 0f;
        public string StatusBanner { get; private set; } = "CHOOSE YOUR MYSTICAL CLASS";
        public string KillFeedText { get; private set; } = "";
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
            RefreshTimeScale();
        }

        private void OnDestroy()
        {
            ConfigManager.OnConfigChanged -= HandleConfigChanged;
            Time.timeScale = 1f;
        }

        private void HandleConfigChanged(GameConfigData _)
        {
            RefreshTimeScale();
        }

        private void InitializeDefaultSlots()
        {
            Slots.Clear();
            int botCount = ConfigManager.Current.match.botCount;
            int totalPlayers = Mathf.Clamp(1 + botCount, 2, 6);

            ClassId[] defaults =
            {
                ClassId.Ranger,
                ClassId.Templar,
                ClassId.Pyromancer,
                ClassId.Necromancer,
                ClassId.Bandit,
                ClassId.Witch
            };

            for (int i = 0; i < 6; i++)
            {
                bool isHuman = i == 0 || (i < HumanInputSource.ConnectedGamepadCount);
                bool joined = i < totalPlayers || isHuman;
                Slots.Add(new PlayerSlotSetup
                {
                    SlotIndex = i,
                    Name = isHuman ? $"Player {i + 1}" : $"Bot {i}",
                    IsBot = !isHuman,
                    IsJoined = joined,
                    TeamIndex = i % 2,
                    SelectedClass = defaults[i % defaults.Length],
                    Score = 0
                });
            }
        }

        public void SetTuningMenuOpen(bool open)
        {
            _isTuningMenuOpen = open;
            RefreshTimeScale();
            OnStateChanged?.Invoke();
        }

        private void RefreshTimeScale()
        {
            float basePace = Mathf.Clamp(ConfigManager.Current.match.gamePaceScale, 0.35f, 1.5f);
            if (_isTuningMenuOpen)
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
            if (Slots[slotIndex].SelectedClass == classId) return;
            Slots[slotIndex].SelectedClass = classId;
            OnStateChanged?.Invoke();
        }

        public void ToggleSlotTeam(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= Slots.Count) return;
            Slots[slotIndex].TeamIndex = 1 - Slots[slotIndex].TeamIndex;
            OnStateChanged?.Invoke();
        }

        public void ToggleSlotMode(int slotIndex)
        {
            if (slotIndex <= 0 || slotIndex >= Slots.Count) return;
            var slot = Slots[slotIndex];
            if (!slot.IsJoined)
            {
                slot.IsJoined = true;
                slot.IsBot = true;
                slot.Name = $"Bot {slotIndex}";
            }
            else if (slot.IsBot)
            {
                slot.IsBot = false;
                slot.Name = $"Player {slotIndex + 1}";
            }
            else
            {
                slot.IsJoined = false;
                slot.Name = "Open Slot";
            }
            OnStateChanged?.Invoke();
        }

        public void StartNewMatch()
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                Slots[i].Score = 0;
                Slots[i].MatchKills = 0;
                Slots[i].MatchDeflects = 0;
            }
            RoundNumber = 0;
            StartNextRound();
        }

        public void ReturnToLobby()
        {
            if (_flowCoroutine != null) StopCoroutine(_flowCoroutine);
            _slowMoTimer = 0f;
            _hitStopTimer = 0f;
            RefreshTimeScale();
            ClearRoundEntities();
            State = MatchState.Lobby;
            StatusBanner = "CHOOSE YOUR MYSTICAL CLASS";
            KillFeedText = "";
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
            ArenaBuilder.Instance?.BuildArena(RoundNumber);
            SpawnFighters();

            var matchCfg = ConfigManager.Current.match;
            var arenaCfg = ConfigManager.Current.arena;
            RoundTimerRemaining = matchCfg.roundTimeSeconds;
            _shrineSpawnTimer = matchCfg.shrineSpawnInterval * 0.65f;
            CurrentSuddenDeathRadius = Mathf.Max(arenaCfg.arenaWidth, arenaCfg.arenaDepth) * 0.65f;
            ArenaBuilder.Instance?.UpdateSuddenDeathVisual(false, CurrentSuddenDeathRadius);

            State = MatchState.Countdown;
            CountdownRemaining = matchCfg.roundStartCountdown;
            int lastTick = Mathf.CeilToInt(CountdownRemaining);
            string arenaTitle = ArenaBuilder.Instance != null ? ArenaBuilder.Instance.CurrentArenaName : "Arena";
            StatusBanner = $"ROUND {RoundNumber} • {arenaTitle.ToUpper()}";
            OnStateChanged?.Invoke();

            while (CountdownRemaining > 0f)
            {
                if (!_isTuningMenuOpen)
                {
                    CountdownRemaining -= Time.unscaledDeltaTime;
                    int tick = Mathf.CeilToInt(CountdownRemaining);
                    if (tick != lastTick && tick > 0)
                    {
                        lastTick = tick;
                        SoundFX.Play(SfxType.CountdownTick, 0.7f);
                    }
                    StatusBanner = CountdownRemaining > 0.55f
                        ? $"ROUND {RoundNumber} ({arenaTitle}) — {Mathf.Max(1, tick)}"
                        : "FIGHT!";
                }
                yield return null;
            }

            SoundFX.Play(SfxType.Ability, 0.65f);
            State = MatchState.Playing;
            StatusBanner = "";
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

                IInputSource input = slot.IsBot
                    ? (IInputSource)new BotInputSource()
                    : new HumanInputSource(slot.SlotIndex);

                Vector3 spawn = ArenaBuilder.Instance != null
                    ? ArenaBuilder.Instance.GetSpawnPoint(spawnCursor)
                    : new Vector3(spawnCursor * 3f - 4f, 0f, 0f);
                spawnCursor++;

                int team = isTeams ? slot.TeamIndex : -1;
                controller.Initialize(slot.SlotIndex, slot.Name, classDef, input, slot.IsBot, spawn, team);
                Fighters.Add(controller);
            }

            CameraRig.Instance?.SetTargets(Fighters);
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
            if (attacker != null && attacker != victim && attacker.SlotIndex >= 0 && attacker.SlotIndex < Slots.Count)
            {
                Slots[attacker.SlotIndex].MatchKills++;
            }

            string killerName = attacker != null && attacker != victim ? attacker.DisplayName : "The Arena";
            KillFeedText = $"{killerName} felled {victim.DisplayName} ({sourceLabel})";
            _killFeedTimer = 2.8f;

            SwitchPlatformConfig.Instance?.PulseRumble(victim.SlotIndex, 0.6f, 0.8f, 0.18f);
            if (attacker != null && !attacker.IsBot)
                SwitchPlatformConfig.Instance?.PulseRumble(attacker.SlotIndex, 0.2f, 0.5f, 0.10f);

            CheckRoundEndCondition();
        }

        private void CheckRoundEndCondition()
        {
            if (State != MatchState.Playing) return;

            bool isTeams = ConfigManager.Current.match.teamMode;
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
            bool isTeams = ConfigManager.Current.match.teamMode;
            bool matchFinished = false;
            string winnerHeadline = "";

            if (isTeams && winningTeam >= 0)
            {
                string teamLabel = winningTeam == 0 ? "SUN TEAM (GOLD)" : "MOON TEAM (AZURE)";
                StatusBanner = $"{teamLabel} WINS ROUND {RoundNumber}!";
                SoundFX.Play(SfxType.RoundWin, 0.95f);

                for (int i = 0; i < Slots.Count; i++)
                {
                    if (Slots[i].IsJoined && Slots[i].TeamIndex == winningTeam)
                    {
                        Slots[i].Score++;
                        if (Slots[i].Score >= ConfigManager.Current.match.pointsToWin)
                        {
                            matchFinished = true;
                            winnerHeadline = $"{teamLabel} CLAIMS THE RELIC CROWN!";
                        }
                    }
                }
            }
            else if (winner != null)
            {
                var slot = Slots[winner.SlotIndex];
                slot.Score++;
                StatusBanner = $"{slot.Name} ({winner.ClassDef.Tuning.displayName}) WINS ROUND {RoundNumber}!";
                SoundFX.Play(SfxType.RoundWin, 0.95f);

                if (slot.Score >= ConfigManager.Current.match.pointsToWin)
                {
                    matchFinished = true;
                    winnerHeadline = $"{slot.Name} CLAIMS THE RELIC CROWN!";
                }
            }
            else
            {
                StatusBanner = "DOUBLE KO! DRAW ROUND";
            }

            OnStateChanged?.Invoke();

            float wait = ConfigManager.Current.match.roundEndDelay;
            float elapsed = 0f;
            while (elapsed < wait)
            {
                if (!_isTuningMenuOpen) elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            _slowMoTimer = 0f;
            RefreshTimeScale();

            if (matchFinished)
            {
                State = MatchState.MatchOver;
                StatusBanner = winnerHeadline;
                OnStateChanged?.Invoke();
            }
            else
            {
                StartNextRound();
            }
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
                summary += $"Slayer Award: {topKiller.Name} ({topKiller.MatchKills} KOs)";
            if (topDeflector != null && topDeflector.MatchDeflects > 0)
                summary += (summary.Length > 0 ? "   •   " : "") + $"Deflect Master: {topDeflector.Name} ({topDeflector.MatchDeflects} deflects)";
            return summary;
        }

        private void Update()
        {
            if (!_isTuningMenuOpen)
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
                    KillFeedText = "Hot-reloaded game_config.json!";
                    _killFeedTimer = 2.0f;
                    OnStateChanged?.Invoke();
                }
            }

            if (_killFeedTimer > 0f)
            {
                _killFeedTimer -= Time.unscaledDeltaTime;
                if (_killFeedTimer <= 0f) KillFeedText = "";
            }

            if (!IsGameplayActive) return;

            var matchCfg = ConfigManager.Current.match;

            // Mid-round Relic Shrine spawner
            if (matchCfg.enableRelicShrines)
            {
                _shrineSpawnTimer -= Time.deltaTime;
                if (_shrineSpawnTimer <= 0f)
                {
                    _shrineSpawnTimer = matchCfg.shrineSpawnInterval;
                    Vector3 spot = ArenaBuilder.Instance != null
                        ? ArenaBuilder.Instance.GetRandomSafeInteriorPoint()
                        : Vector3.zero;
                    RelicShrine.SpawnRandom(spot);
                    KillFeedText = "A Mystical Relic Shrine has manifested!";
                    _killFeedTimer = 2.2f;
                }
            }

            // Round countdown & Sudden Death ring
            RoundTimerRemaining -= Time.deltaTime;
            if (RoundTimerRemaining <= 0f)
            {
                CurrentSuddenDeathRadius = Mathf.Max(2.2f, CurrentSuddenDeathRadius - matchCfg.suddenDeathShrinkSpeed * Time.deltaTime);
                ArenaBuilder.Instance?.UpdateSuddenDeathVisual(true, CurrentSuddenDeathRadius);
                StatusBanner = "SUDDEN DEATH — STAY INSIDE THE RUNE RING!";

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
