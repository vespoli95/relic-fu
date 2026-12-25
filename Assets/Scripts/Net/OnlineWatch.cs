using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEngine;

namespace RelicFu.Net
{
    /// <summary>
    /// Shows a guest the host's fight, slightly late so that uneven connections still look smooth, and sends their controls.
    /// </summary>
    internal sealed class OnlineWatch
    {
        private readonly OnlineGuest _guest;
        private readonly List<OnlineFrame> _frames = new();
        private readonly Dictionary<int, CombatProjectile> _shots = new();
        private readonly Dictionary<int, HazardZone> _zones = new();
        private readonly Dictionary<int, RelicShrine> _shrines = new();
        private readonly HashSet<int> _seen = new();
        private OnlineMatchInfo _shown;
        private float _ahead, _nextSend;
        private bool _clockSet;
        private int _round = -1;

        /// <summary>Set while a menu has the keyboard, so typing and clicking don't move the fighter.</summary>
        public static bool HandsOff;
        /// <summary>The player at this PC. Tests swap in a scripted one.</summary>
        public static IInputSource Hands = new HumanInputSource(0, 0);

        public OnlineWatch(OnlineGuest guest) => _guest = guest;

        public void Update(MatchManager match)
        {
            if (_guest.Match != null && _guest.Match != _shown) match.Follow(_shown = _guest.Match);
            bool fighting = match.State != MatchState.Lobby && match.State != MatchState.Title;
            if (!fighting || _round != match.CountRound)
            {
                _round = fighting ? match.CountRound : -1;
                _frames.Clear();
                _shots.Clear();
                _zones.Clear();
                _shrines.Clear();
            }

            float now = Time.realtimeSinceStartup;
            while (_guest.Frames.Count > 0)
            {
                var frame = _guest.Frames.Dequeue();
                // The quickest message is the best guide to the host's clock. Drift back slowly in case the route changes.
                float ahead = frame.Time - now;
                _ahead = !_clockSet || ahead > _ahead || ahead < _ahead - 2 ? ahead : Mathf.Lerp(_ahead, ahead, .01f);
                _clockSet = true;
                if (fighting && frame.Round == match.CountRound) _frames.Add(frame);
            }
            float moment = now + _ahead - ConfigManager.Current.online.smoothingMs * .001f;
            while (_guest.Effects.Count > 0)
            {
                var (time, round, bytes) = _guest.Effects.Peek();
                bool stale = !fighting || (round != match.CountRound && time < moment);
                if (!stale && (time > moment || round != match.CountRound)) break;
                _guest.Effects.Dequeue();
                // After a long stall, skip what is over instead of playing it all at once.
                if (!stale && time > moment - 1) OnlineFx.Replay(bytes, match.Fighters);
            }
            if (!fighting) return;

            while (_frames.Count > 1 && _frames[1].Time <= moment) _frames.RemoveAt(0);
            if (_frames.Count > 0) Show(match, moment);
            SendControls(match, now);
        }

        private void Show(MatchManager match, float moment)
        {
            var from = _frames[0];
            var to = _frames.Count > 1 ? _frames[1] : from;
            float t = to == from ? 0 : Mathf.Clamp01((moment - from.Time) / Mathf.Max(.001f, to.Time - from.Time));
            match.Follow(from);

            foreach (var fighter in match.Fighters)
            {
                int i = from.Fighters.FindIndex(f => f.Slot == fighter.SlotIndex), j = to.Fighters.FindIndex(f => f.Slot == fighter.SlotIndex);
                if (i >= 0) fighter.Follow(from.Fighters[i], j >= 0 ? to.Fighters[j] : from.Fighters[i], t, Time.deltaTime);
            }
            FighterController Owner(int slot) => match.Fighters.Find(f => f.SlotIndex == slot);

            Sync(_shots, from.Shots, thing => CombatProjectile.SpawnPuppet(thing, Owner(thing.Owner)));
            foreach (var shot in from.Shots)
            {
                int next = to.Shots.FindIndex(s => s.Id == shot.Id);
                if (_shots[shot.Id] != null) _shots[shot.Id].Follow(shot, next >= 0 ? to.Shots[next] : shot, t);
            }
            Sync(_zones, from.Zones, thing => HazardZone.SpawnPuppet(thing, Owner(thing.Owner)));
            Sync(_shrines, from.Shrines, thing => RelicShrine.Spawn(thing.Position, (RelicBlessingType)thing.Kind));
            DestructibleCrate.Follow(from.Crates);
            BreakableWall.Follow(from.Walls);
            AlchemistBarrel.Follow(from.Barrels, to.Barrels, t);
            ArenaRune.Follow(from.Runes);
            SunstoneFountain.Follow(from.FountainCharge, from.FountainCooldown);
        }

        // Makes what has appeared and removes what has gone.
        private void Sync<T>(Dictionary<int, T> shown, List<ThingFrame> wanted, System.Func<ThingFrame, T> make) where T : MonoBehaviour
        {
            _seen.Clear();
            foreach (var thing in wanted)
            {
                _seen.Add(thing.Id);
                if (!shown.ContainsKey(thing.Id)) shown.Add(thing.Id, make(thing));
            }
            if (_seen.Count == shown.Count) return;
            foreach (int id in new List<int>(shown.Keys))
            {
                if (_seen.Contains(id)) continue;
                if (shown[id] != null) Object.Destroy(shown[id].gameObject);
                shown.Remove(id);
            }
        }

        private void SendControls(MatchManager match, float now)
        {
            var own = match.Fighters.Find(f => f.SlotIndex == _guest.Seat);
            if (own == null) return;
            var input = Hands.PollInput(own);
            bool playing = match.IsGameplayActive && own.IsAlive && !HandsOff;
            own.ShowReticle(playing && input.HasCursorWorldPos, input.CursorWorldPos);
            bool send = now >= _nextSend;
            if (send) _nextSend = now + 1f / ConfigManager.Current.online.updatesPerSecond;
            _guest.Steer(playing ? input : default, match.CountRound, send);
        }
    }
}
