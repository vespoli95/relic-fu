using System;
using System.Linq;
using RelicRumble.Arena;
using RelicRumble.Config;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.Core
{
    // Online: the host describes its match, and a guest's match follows it instead of running its own.
    public partial class MatchManager
    {
        /// <summary>Goes up with every new arena, so late messages from the last round can be told apart.</summary>
        public byte CountRound { get; private set; }

        private float _hostTimeScale = 1f;
        private int _shownRound = -1;

        internal OnlineMatchInfo DescribeMatch() => new()
        {
            state = (int)State, roundNumber = RoundNumber, countRound = CountRound, titleSeconds = TitleDuration,
            banner = _banner, killFeed = _killFeed,
            standings = Standings.Select(s => s.SlotIndex).ToArray(),
            scores = Slots.Where(s => s.IsJoined).Select(s => new OnlineScore {
                seat = s.SlotIndex, wins = s.Score, kills = s.MatchKills, deflects = s.MatchDeflects, outlasted = s.Outlasted,
                points = s.Points, gained = s.Gained, rank = s.Rank, wonRound = s.WonRound
            }).ToArray()
        };

        /// <summary>Takes over the host's state and scores, and builds each new round's arena and fighters.</summary>
        internal void Follow(OnlineMatchInfo info)
        {
            var state = Enum.IsDefined(typeof(MatchState), info.state) ? (MatchState)info.state : MatchState.Lobby;
            if (state == MatchState.Lobby || state == MatchState.Title)
            {
                ForgetHost();
                if (State != MatchState.Lobby) ReturnToLobby();
                return;
            }
            foreach (var score in info.scores ?? Array.Empty<OnlineScore>())
            {
                if (score.seat < 0 || score.seat >= Slots.Count) continue;
                var slot = Slots[score.seat];
                slot.Score = score.wins; slot.MatchKills = score.kills; slot.MatchDeflects = score.deflects; slot.Outlasted = score.outlasted;
                slot.Points = score.points; slot.Gained = score.gained; slot.Rank = score.rank; slot.WonRound = score.wonRound;
            }
            Standings.Clear();
            foreach (int seat in info.standings ?? Array.Empty<int>())
                if (seat >= 0 && seat < Slots.Count) Standings.Add(Slots[seat]);
            RoundNumber = info.roundNumber;
            TitleDuration = info.titleSeconds > 0f ? Mathf.Min(info.titleSeconds, 10f) : 0f;
            _banner = info.banner ?? "";
            _killFeed = info.killFeed ?? "";
            if (info.countRound != _shownRound)
            {
                _shownRound = info.countRound;
                CountRound = (byte)info.countRound;
                ClearRoundEntities();
                ArenaBuilder.Instance?.BuildArena(RoundNumber);
                // Until the host's first frame of this round arrives. The last round's clock may have run out.
                RoundTimerRemaining = ConfigManager.Current.match.roundTimeSeconds;
                ArenaBuilder.Instance?.UpdateSuddenDeathVisual(false, 99f);
                SpawnFighters();
                foreach (var fighter in Fighters) fighter.BecomePuppet();
                TitleRemaining = 0f;
                EntranceRemaining = state == MatchState.Countdown && RoundNumber == 1 ? ConfigManager.Current.match.entranceSeconds : 0f;
                // Out of sight, until the host's first frame shows them on their way in.
                if (EntranceRemaining > 0f && ArenaBuilder.Instance != null)
                    foreach (var fighter in Fighters) fighter.transform.position = ArenaBuilder.Instance.Gate + Vector3.back * 25f;
            }
            if (State == state) return;
            State = state;
            OnStateChanged?.Invoke();
        }

        // The next round to arrive needs its arena and fighters, even if it is the round this guest just left.
        private void ForgetHost()
        {
            _shownRound = -1;
            _hostTimeScale = 1f;
        }

        /// <summary>Copies the clocks of one moment.</summary>
        internal void Follow(OnlineFrame frame)
        {
            RoundTimerRemaining = frame.RoundTimer;
            EntranceRemaining = frame.Entrance;
            CountdownRemaining = frame.Countdown;
            TitleRemaining = frame.Title;
            CurrentSuddenDeathRadius = frame.DeathRadius;
            IsPaused = frame.Frozen;
            _hostTimeScale = Mathf.Clamp(frame.TimeScale, 0f, 1.5f);
            RefreshTimeScale();
            ArenaBuilder.Instance?.UpdateSuddenDeathVisual(IsSuddenDeath, CurrentSuddenDeathRadius);
        }
    }
}
