using System.Collections.Generic;
using RelicRumble.AI;
using RelicRumble.Arena;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RelicRumble.Core
{
    /// <summary>What the tutorial teaches, in order.</summary>
    public enum Lesson { Move, Attack, Jump, Dash, Ability, TakeRelic, Throw, Fight }

    /// <summary>
    /// A practice round for one player against a training bot. Each lesson waits until the fighter has really made its move.
    /// It has rules of its own, and gives the lobby back as it was.
    /// </summary>
    public sealed class Tutorial
    {
        public const int Lessons = 8;
        /// <summary>How long a finished lesson stays on the screen.</summary>
        public const float PraiseSeconds = .9f;
        private const float WalkMeters = 5f;

        // An open part of the first arena, with room to throw the bot in every direction.
        internal static readonly Vector3 Home = new(5.5f, 0f, 3.2f);
        private static readonly Vector3 Start = new(-.3f, 0f, 2.9f);
        private static readonly Vector3[] RelicSpots = { new(-4.4f, 0f, -1.4f), new(10.5f, 0f, 6.8f), new(3f, 0f, -3.6f) };

        public Lesson Lesson { get; private set; }
        /// <summary>Seconds since the lesson's move was made, or -1 until then.</summary>
        public float DoneFor { get; private set; } = -1f;
        public bool IsLessonDone => DoneFor >= 0f;
        public FighterController Player { get; private set; }
        public FighterController Bot { get; private set; }
        /// <summary>Whether the player last used a gamepad, so the right buttons are shown.</summary>
        public bool OnPad => _input.OnPad;

        private readonly List<(bool joined, bool bot, string name, int team, ClassId hero, int pad)> _seats = new();
        private readonly TutorialInput _input;
        private TrainingBot _bot;
        private Vector3 _lastSpot;
        private float _walked;
        private int _botHealth;

        internal Tutorial(List<PlayerSlotSetup> slots, bool onPad)
        {
            foreach (var s in slots) _seats.Add((s.IsJoined, s.IsBot, s.Name, s.TeamIndex, s.SelectedClass, s.Pad));
            _input = new TutorialInput(onPad);
        }

        /// <summary>The standard rules, whatever was changed in the lobby or in Tuning, with a bot that hardly tries.</summary>
        internal static GameConfigData Rules()
        {
            var rules = GameConfigData.CreateDefault();
            rules.match.enableRelicShrines = false; // The only relic is part of the lessons.
            rules.match.botDifficulty = .1f;
            rules.arena.arenaPreset = 1;
            rules.arena.wallCount = rules.arena.destructibleCrateCount = rules.arena.trapCount = 0;
            return rules;
        }

        internal void TakeSeats(List<PlayerSlotSetup> slots)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                slot.IsJoined = i < 2;
                slot.IsBot = i > 0;
                slot.Name = i == 0 ? "Player 1" : "Bot 1";
                slot.SelectedClass = i == 0 ? ClassId.Templar : ClassId.Warlord;
                slot.Pad = -1;
                slot.WonRound = false;
            }
        }

        internal void GiveSeatsBack(List<PlayerSlotSetup> slots)
        {
            for (int i = 0; i < slots.Count; i++)
                (slots[i].IsJoined, slots[i].IsBot, slots[i].Name, slots[i].TeamIndex, slots[i].SelectedClass, slots[i].Pad) = _seats[i];
        }

        internal IInputSource InputFor(int seat) => seat == 0 ? _input : _bot = new TrainingBot();
        internal Vector3 SpawnFor(int seat) => ArenaBuilder.ClampToSafeArenaPoint(seat == 0 ? Start : Home);

        internal void Begin(Lesson lesson, FighterController player, FighterController bot)
        {
            Player = player;
            Bot = bot;
            _botHealth = bot.CurrentHealth;
            // The lessons after the relic need it, and it goes with its fighter.
            Teach(lesson > Lesson.TakeRelic ? Lesson.TakeRelic : lesson);
        }

        private void Teach(Lesson lesson)
        {
            Lesson = lesson;
            DoneFor = -1f;
            _walked = 0f;
            _lastSpot = Player.transform.position;
            _input.HasJumped = false;
            if (lesson == Lesson.Ability) Player.Recharge(1f); // It may have been tried before.
            if (lesson != Lesson.Fight) return;
            Fill(Player);
            Fill(Bot);
            _bot.Fights = true;
            MatchManager.Instance.ShowBattle();
        }

        internal void Update(float dt)
        {
            // No single hit does more than two, so nobody falls before they should.
            if (Player.CurrentHealth <= 2) Fill(Player);
            bool struck = Bot.CurrentHealth < _botHealth && Player.PrimaryCooldownNormalized > 0f;
            if (Lesson != Lesson.Fight && Bot.CurrentHealth <= 4) Fill(Bot);
            _botHealth = Bot.CurrentHealth;

            Vector3 step = Player.transform.position - _lastSpot;
            _lastSpot = Player.transform.position;
            step.y = 0f;
            if (_input.IsWalking) _walked += step.magnitude;

            if (IsLessonDone)
            {
                DoneFor += dt;
                if (DoneFor >= PraiseSeconds) Teach(Lesson + 1);
                return;
            }
            if (Lesson == Lesson.TakeRelic) OfferRelic();
            if (!IsMade(struck)) return;
            DoneFor = 0f;
            SoundFX.Play(SfxType.Clash, .5f, 0f);
        }

        private bool IsMade(bool struck) => Lesson switch
        {
            Lesson.Move => _walked >= WalkMeters,
            Lesson.Attack => struck,
            Lesson.Jump => _input.HasJumped && Player.IsAirborne,
            Lesson.Dash => Player.IsDashing,
            Lesson.Ability => Player.AbilityCooldownNormalized > 0f,
            Lesson.TakeRelic => Player.ActiveRelic == RelicKind.SilverArm,
            Lesson.Throw => struck,
            _ => false // The last one ends with a knockout.
        };

        /// <summary>Puts the Silver Arm a few steps away from both. If the bot stumbles into it, it gives it back.</summary>
        private void OfferRelic()
        {
            if (Bot.ActiveRelic != RelicKind.None) Bot.TakeRelic(RelicKind.None);
            if (RelicShrine.IsOneWaiting || Player.ActiveRelic != RelicKind.None) return;
            Vector3 best = RelicSpots[0];
            float nearest = float.MaxValue;
            foreach (var spot in RelicSpots)
            {
                float far = Vector3.Distance(spot, Player.transform.position);
                if (far < 3f || far >= nearest || Vector3.Distance(spot, Bot.transform.position) < 3f) continue;
                nearest = far;
                best = spot;
            }
            RelicShrine.Spawn(ArenaBuilder.ClampToSafeArenaPoint(best), RelicKind.SilverArm);
            SoundFX.Play(SfxType.RelicAppears, .8f, 0f);
        }

        private static void Fill(FighterController fighter)
        {
            while (fighter.IsAlive && fighter.CurrentHealth < fighter.MaxHealth) fighter.Heal();
        }
    }

    /// <summary>The keyboard and mouse, and whichever gamepad was used last. One person plays, so nobody has to join.</summary>
    internal sealed class TutorialInput : IInputSource
    {
        public bool OnPad { get; private set; }
        public bool IsWalking { get; private set; }
        public bool HasJumped;
        private HumanInputSource _source = new(0, 0);
        private int _pad;

        public TutorialInput(bool onPad) => OnPad = onPad;

        public FighterInputFrame PollInput(FighterController fighter)
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if ((keys != null && keys.anyKey.wasPressedThisFrame) ||
                (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))) OnPad = false;
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                if (!IsUsed(Gamepad.all[i])) continue;
                OnPad = true;
                if (i == _pad) continue;
                _pad = i;
                _source = new HumanInputSource(0, i);
            }
            var frame = _source.PollInput(fighter);
            IsWalking = frame.Move.sqrMagnitude > .04f;
            HasJumped |= frame.JumpPressed;
            return frame;
        }

        private static bool IsUsed(Gamepad pad) => pad.leftStick.ReadValue().magnitude > .4f || pad.dpad.ReadValue().magnitude > .4f ||
            pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
            pad.buttonNorth.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
            pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame;
    }

    /// <summary>Watches the player and walks back to its place after a hit. In the last lesson it fights like any other bot.</summary>
    internal sealed class TrainingBot : IInputSource
    {
        public bool Fights;
        private readonly BotInputSource _fighter = new();
        private float _calm;
        private int _health;

        public FighterInputFrame PollInput(FighterController self)
        {
            if (Fights) return _fighter.PollInput(self);
            FighterInputFrame frame = default;
            var player = MatchManager.Instance.Tutorial?.Player;
            if (player == null) return frame;
            Vector3 look = player.transform.position - self.transform.position;
            frame.Aim = new Vector2(look.x, look.z).normalized;

            _calm = self.CurrentHealth == _health ? _calm + Time.deltaTime : 0f;
            _health = self.CurrentHealth;
            Vector3 way = Tutorial.Home - self.transform.position;
            way.y = 0f;
            if (_calm < 1f || way.magnitude < .5f) return frame;
            // The fountain and the pools can be in between.
            if (way.magnitude > 1.5f) way = ArenaBuilder.Instance.Routes.Next(self.transform.position, Tutorial.Home) - self.transform.position;
            frame.Move = new Vector2(way.x, way.z).normalized * .7f;
            return frame;
        }
    }

    // How the match runs the tutorial.
    public partial class MatchManager
    {
        /// <summary>The practice round that is running, or null.</summary>
        public Tutorial Tutorial { get; private set; }

        /// <summary>The tutorial's last fight is won, and the camera has shown the winner.</summary>
        public bool IsTutorialOver => Tutorial != null && State == MatchState.RoundOver && WinnerSeconds >= ConfigManager.Current.match.roundEndDelay;

        /// <summary>Goes from the main menu to the practice round.</summary>
        public void StartTutorial(bool onPad = false)
        {
            if (State != MatchState.Title || IsOnline) return;
            Tutorial = new Tutorial(Slots, onPad);
            ConfigManager.Borrow(JsonUtility.ToJson(Tutorial.Rules()));
            TeachFrom(Lesson.Move);
        }

        /// <summary>Starts the practice round again from a lesson.</summary>
        public void TeachFrom(Lesson lesson)
        {
            if (Tutorial == null) return;
            IsPaused = _checkRound = false;
            _slowMoTimer = _hitStopTimer = 0f;
            RefreshTimeScale();
            ClearRoundEntities();
            Tutorial.TakeSeats(Slots);
            RoundNumber = 1;
            ArenaBuilder.Instance.BuildArena(RoundNumber);
            SpawnFighters();
            // The clock stands still, so sudden death never comes.
            RoundTimerRemaining = ConfigManager.Current.match.roundTimeSeconds;
            CurrentSuddenDeathRadius = 99f;
            CountdownRemaining = EntranceRemaining = TitleRemaining = 0f;
            _banner = _killFeed = "";
            State = MatchState.Playing;
            Tutorial.Begin(lesson, Fighters[0], Fighters[1]);
            OnStateChanged?.Invoke();
        }

        internal void ShowBattle()
        {
            TitleDuration = TitleRemaining = ConfigManager.Current.match.battleTitleSeconds;
            SoundFX.Play(SfxType.WarDrum, 1f, 0f);
        }

        // Someone fell. Only the bot can, and only in the last fight, unless something unforeseen hits harder than it should.
        private void EndTutorialFight()
        {
            if (Tutorial.Lesson != Lesson.Fight || !Tutorial.Player.IsAlive) { TeachFrom(Tutorial.Lesson); return; }
            _slowMoTimer = ConfigManager.Current.match.finalKillSlowMoDuration;
            RefreshTimeScale();
            TitleRemaining = 0f;
            Slots[0].WonRound = true;
            State = MatchState.RoundOver;
            SoundFX.Play(SfxType.RoundWin, 0.95f);
            SoundFX.Voice(Tutorial.Player.ClassDef.Id, "Victory", Tutorial.Player.transform.position.x);
            OnStateChanged?.Invoke();
        }

        /// <summary>Gives back the seats and the rules the lobby had before.</summary>
        private void CloseTutorial()
        {
            if (Tutorial == null) return;
            Tutorial.GiveSeatsBack(Slots);
            Tutorial = null;
            ConfigManager.Return();
        }
    }
}
