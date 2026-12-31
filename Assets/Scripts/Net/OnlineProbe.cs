using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RelicRumble.AI;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>
    /// Lets GitHub play a real online match with two copies of the finished game and no screen. Only these arguments start it:
    /// RelicRumble.exe -batchmode -nographics -onlineTest host|guest -onlineFolder folder [-onlineLocal]
    /// The host writes its invite code to code.txt, and the guest waits for that file. At the end both write down the result.
    /// </summary>
    internal sealed class OnlineProbe : MonoBehaviour
    {
        private const float Limit = 420f;
        private string _role, _folder, _crash;
        private readonly Hands _hands = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Check()
        {
            string role = Argument("-onlineTest");
            if (role != "host" && role != "guest") return;
            var probe = new GameObject("OnlineProbe").AddComponent<OnlineProbe>();
            probe._role = role;
            probe._folder = Argument("-onlineFolder") ?? ".";
        }

        private static string Argument(string name)
        {
            string[] all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        private void Start()
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type == LogType.Exception) _crash ??= $"{message} {stack.Split('\n')[0]}";
            };
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-onlineLocal") >= 0) OnlineRoom.Codes = new ThisComputer();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(_role == "host" ? Host() : Join());
            while (steps.Count > 0)
            {
                bool more = false;
                string error = _crash;
                try { if (error == null) more = steps.Peek().MoveNext(); }
                catch (Exception e) { error = e.Message; }
                if (error == null && Time.realtimeSinceStartup > Limit) error = "took too long";
                if (error != null)
                {
                    Write("error", $"The {_role} stopped: {error}");
                    Application.Quit(1);
                    yield break;
                }
                if (!more) steps.Pop();
                else if (steps.Peek().Current is IEnumerator inner) steps.Push(inner);
                else yield return null;
            }
            Application.Quit(0);
        }

        // Written under another name first, so nobody reads half a file.
        private void Write(string name, string text)
        {
            string path = Path.Combine(_folder, name + ".txt"), part = path + ".part";
            Directory.CreateDirectory(_folder);
            File.WriteAllText(part, text + "\n");
            if (File.Exists(path)) File.Delete(path);
            File.Move(part, path);
            Debug.Log($"[RelicRumble] Online test {name}: {text}");
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string failure)
        {
            for (float end = Time.realtimeSinceStartup + seconds; !done();)
            {
                if (Time.realtimeSinceStartup > end) throw new InvalidOperationException($"{failure}. {OnlineRoom.Instance.Notice}");
                yield return null;
            }
        }

        private static IEnumerator OpenLobby()
        {
            yield return Until(() => MatchManager.Instance != null && OnlineRoom.Instance != null, 20, "the game did not start");
            MatchManager.Instance.OpenLobby();
            foreach (var slot in MatchManager.Instance.Slots) MatchManager.Instance.Remove(slot);
        }

        private IEnumerator Host()
        {
            yield return OpenLobby();
            var match = MatchManager.Instance;
            var room = OnlineRoom.Instance;
            // One short round. Sudden death makes sure it ends.
            var rules = ConfigManager.Current.match;
            rules.pointsToWin = 1;
            rules.roundTimeSeconds = 30;
            rules.suddenDeathShrinkSpeed = 4;
            rules.battleTitleSeconds = rules.entranceSeconds = 0;
            rules.teamMode = false;
            room.Create();
            yield return Until(() => room.IsHost, 30, "could not create a game");
            Write("code", room.Code);

            PlayerSlotSetup guest = null;
            yield return Until(() => (guest = match.Slots.Find(s => s.Online?.Connected == true)) != null, 200, "nobody joined");
            foreach (var slot in match.Slots) if (!slot.IsJoined) match.ToggleSlotMode(slot.SlotIndex);
            match.StartFromLobby();
            yield return Until(() => match.State != MatchState.Lobby, 5, "the match did not start");

            bool left = false, returned = false;
            yield return Until(() =>
            {
                left |= !guest.Online.Connected;
                returned |= left && guest.Online.Connected;
                return returned && match.State == MatchState.MatchOver;
            }, 120, "the guest did not leave and come back, or the match did not end");
            Write("host", Result(match));
            // The guest leaves once it has seen the result.
            for (float end = Time.realtimeSinceStartup + 15; guest.Online?.Connected == true && Time.realtimeSinceStartup < end;) yield return null;
            room.Leave();
        }

        private IEnumerator Join()
        {
            yield return OpenLobby();
            var match = MatchManager.Instance;
            var room = OnlineRoom.Instance;
            string file = Path.Combine(_folder, "code.txt");
            yield return Until(() => File.Exists(file), 60, "the host never shared a code");
            string code = File.ReadAllText(file).Trim();
            OnlineWatch.Hands = _hands;

            room.Join(code);
            yield return Until(() => room.IsGuest, 30, "could not join");
            FighterController own = null;
            yield return Until(() => match.IsGameplayActive && (own = match.Fighters.Find(f => f.SlotIndex == room.OwnSeat)) != null, 60, "did not see the match start");

            // The time from a button press until this screen shows it, which is what a player feels.
            var waits = new List<float>();
            for (int i = 0; i < 4 && own != null && own.IsAlive; i++)
            {
                // Landing doesn't recharge Leap. Wait for the host's cooldown before timing a new press.
                yield return Until(() => own == null || !own.IsAlive || ReadyToLeap(own), 5, "leap never recharged");
                if (own == null || !own.IsAlive) break;
                float pressed = Time.realtimeSinceStartup;
                _hands.Leap = true;
                while (own != null && own.IsAlive && !own.IsAirborne && Time.realtimeSinceStartup < pressed + 2) yield return null;
                if (own == null || !own.IsAlive) break;
                if (!own.IsAirborne) throw new InvalidOperationException($"leap {i + 1} never showed");
                waits.Add(Time.realtimeSinceStartup - pressed);
                yield return Until(() => own == null || !own.IsAlive || !own.IsAirborne, 5, "a leap never landed");
                for (float end = Time.realtimeSinceStartup + .2f; Time.realtimeSinceStartup < end;) yield return null;
            }
            if (waits.Count == 0) throw new InvalidOperationException("the guest was knocked out before it could leap");
            _hands.Playing = true;
            for (float end = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < end;) yield return null;

            room.Leave();
            if (match.State != MatchState.Lobby || room.Status != OnlineStatus.Off) throw new InvalidOperationException("leaving did not go back to the lobby");
            for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) yield return null;
            room.Join(code);
            yield return Until(() => room.IsGuest && match.State != MatchState.Lobby, 30, "could not come back");
            yield return Until(() => match.State == MatchState.MatchOver, 90, "did not see the match end");
            // The last movements arrive just after the news that it is over.
            for (float end = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < end;) yield return null;
            Write("guest", Result(match));
            Write("lag", $"{waits.Average() * 1000:0} ms from button press to screen, {waits.Max() * 1000:0} ms at worst");
            room.Leave();
            // Give the goodbye time to leave.
            for (float end = Time.realtimeSinceStartup + 1; Time.realtimeSinceStartup < end;) yield return null;
        }

        internal static bool ReadyToLeap(FighterController fighter) =>
            !fighter.IsAirborne && !fighter.IsDashing && fighter.DashCooldownNormalized <= 0f;

        private static string Result(MatchManager match) => string.Join("\n", match.Slots.Select(s =>
        {
            var fighter = match.Fighters.Find(f => f.SlotIndex == s.SlotIndex);
            return $"{s.SlotIndex + 1} {s.Name}, {s.SelectedClass}: health {(fighter == null ? -1 : fighter.CurrentHealth)}, " +
                $"standing {fighter != null && fighter.IsAlive}, wins {s.Score}, KOs {s.MatchKills}, points {s.Points}, rank {s.Rank}";
        }));

        /// <summary>Leaps when told to, then plays like a bot.</summary>
        private sealed class Hands : IInputSource
        {
            private readonly BotInputSource _bot = new();
            public bool Leap, Playing;

            public FighterInputFrame PollInput(FighterController fighter)
            {
                if (Playing) return _bot.PollInput(fighter);
                bool leap = Leap;
                Leap = false;
                return new FighterInputFrame { LeapPressed = leap };
            }
        }

        private sealed class ThisComputer : IOnlineCodes
        {
            private const string Code = "LOCAL2";
            private static readonly OnlineRoute Route = new() { Code = Code, Port = 47823 };
            public Task<OnlineRoute> Create(int guests) => Task.FromResult(Route);
            public Task<OnlineRoute> Join(string code) => code == Code ? Task.FromResult(Route) : throw new OnlineException(OnlineRoom.NoSuchGame);
        }
    }
}
