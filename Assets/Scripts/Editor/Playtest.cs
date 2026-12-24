#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RelicFu.EditorTools
{
    /// <summary>
    /// Headless combat playtest for GitHub. Plays the real game with scripted input:
    /// every class must move, land its basic attack, use its ability and win a duel,
    /// then all eight bots fight one full round.
    /// Unity -batchmode -projectPath . -executeMethod RelicFu.EditorTools.Playtest.RunFromCli (without -quit)
    /// </summary>
    public static class Playtest
    {
        private const string RequestKey = "RelicFu.Playtest";
        // A clear lane in arena 1, away from the fountain, pools, platforms and sun seals.
        private static readonly Vector3 Near = new(6.5f, 0f, 3.5f), Far = new(9f, 0f, 3.5f), Mark = new(4f, 0f, 3.5f);
        private static readonly List<string> Results = new(), Failures = new();
        private static string _gameException;

        public static void RunFromCli()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity");
            // Entering play mode reloads scripts, so leave a note for the hook below.
            SessionState.SetBool(RequestKey, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            if (SessionState.GetBool(RequestKey, false)) EditorApplication.update += Begin;
        }

        private static void Begin()
        {
            if (!Application.isPlaying || MatchManager.Instance == null) return;
            EditorApplication.update -= Begin;
            SessionState.EraseBool(RequestKey);
            Application.logMessageReceived += (message, stack, type) =>
            {
                // The Editor logs harmless exceptions of its own when it runs headless.
                if (type == LogType.Exception && stack.Contains("RelicFu.")) _gameException ??= $"{message} {stack.Split('\n')[0]}";
            };
            MatchManager.Instance.StartCoroutine(RunAll(MatchManager.Instance));
        }

        private static IEnumerator RunAll(MatchManager match)
        {
            // Fixed steps run as fast as the machine allows and play out the same on a slow one.
            Time.captureDeltaTime = 1f / 30f;
            UnityEngine.Random.InitState(1);
            if (Camera.main != null) Camera.main.cullingMask = 0;
            match.OpenLobby(); // Leave the title screen, as any button press does.
            var cfg = ConfigManager.Current;
            cfg.match.battleTitleSeconds = cfg.match.roundStartCountdown = cfg.match.hitStopDuration = 0f;
            cfg.match.teamMode = false;
            cfg.arena.arenaPreset = 1;

            int pillars = cfg.arena.pillarCount, crates = cfg.arena.destructibleCrateCount;
            bool shrines = cfg.match.enableRelicShrines;
            cfg.arena.pillarCount = cfg.arena.destructibleCrateCount = 0;
            cfg.match.enableRelicShrines = false;
            foreach (var def in ClassCatalog.All)
                yield return Attempt(match, def.Id.ToString(), Duel(match, def.Id));

            cfg.arena.pillarCount = pillars;
            cfg.arena.destructibleCrateCount = crates;
            cfg.match.enableRelicShrines = shrines;
            yield return Attempt(match, "Eight-bot round", Brawl(match));

            // GitHub turns these lines into notes on the run's page.
            foreach (string failure in Failures) Debug.Log("::error title=Playtest failed::" + failure);
            if (Failures.Count == 0) Debug.Log("::notice title=Playtest passed::" + string.Join(" | ", Results));
            EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
        }

        /// <summary>Runs one test. A failed check or a game exception fails it, and the next one still runs.</summary>
        private static IEnumerator Attempt(MatchManager match, string name, IEnumerator test)
        {
            _gameException = null;
            var steps = new Stack<IEnumerator>();
            steps.Push(test);
            while (steps.Count > 0)
            {
                string error = _gameException;
                bool more = false;
                try { if (error == null) more = steps.Peek().MoveNext(); }
                catch (Exception e) { error = e.Message; }
                if (error != null)
                {
                    Failures.Add($"{name}: {error}");
                    break;
                }
                if (!more) steps.Pop();
                else if (steps.Peek().Current is IEnumerator inner) steps.Push(inner);
                else yield return null;
            }
            match.ReturnToLobby();
            yield return null;
        }

        private static IEnumerator Duel(MatchManager match, ClassId id)
        {
            StartMatch(match, id, ClassId.Templar);
            FighterController hero = match.Fighters[0], dummy = match.Fighters[1];
            var input = new ScriptedInput { Target = dummy };
            Control(hero, input);
            Control(dummy, new ScriptedInput());

            // Walk in and land a basic attack.
            hero.TeleportTo(Far);
            dummy.TeleportTo(Mark);
            input.Walk = input.Attack = true;
            yield return Until(() => dummy.CurrentHealth < dummy.MaxHealth, 6f, "the basic attack never landed");
            Check(Vector3.Distance(hero.transform.position, Far) > .5f, "did not move");
            int basic = dummy.MaxHealth - dummy.CurrentHealth;

            // Stand still and use the ability.
            input.Walk = input.Attack = false;
            CombatProjectile.ClearAll();
            hero.TeleportTo(Near);
            dummy.TeleportTo(Mark);
            yield return Wait(.6f);
            int before = dummy.CurrentHealth;
            input.Ability = true;
            yield return Until(() => hero.AbilityCooldownNormalized > 0f, 1f, "the ability did not activate");
            input.Ability = false;
            if (id == ClassId.Bandit) Check(hero.IsAmbushReady, "Smoke Bomb did not hide him");
            else yield return Until(() => dummy.CurrentHealth < before, 2f, "the ability never hit");
            string ability = id == ClassId.Bandit ? "stealth" : (before - dummy.CurrentHealth).ToString();

            // Finish the fight.
            hero.TeleportTo(Far);
            dummy.TeleportTo(Mark);
            input.Walk = input.Attack = true;
            yield return Until(() => !dummy.IsAlive, 12f, "could not knock out the target");
            yield return null;
            var slot = match.Slots[0];
            Check(match.State == MatchState.RoundOver && slot.Score == 1 && slot.MatchKills == 1,
                $"the win was not counted ({match.State}, score {slot.Score}, knockouts {slot.MatchKills})");
            Results.Add($"{id} attack {basic}, ability {ability}");
        }

        private static IEnumerator Brawl(MatchManager match)
        {
            StartMatch(match, ClassCatalog.All.Select(def => def.Id).ToArray());
            float start = Time.time;
            // Sudden death closes the arena, so every round has to end.
            yield return Until(() => match.State != MatchState.Playing, 150f, "the round never ended");
            int alive = match.Fighters.Count(f => f.IsAlive), knockouts = match.Slots.Sum(s => s.MatchKills);
            Check(match.State == MatchState.RoundOver && alive <= 1, $"ended with {alive} fighters standing");
            Check(knockouts > 0, "no bot knocked out another");
            Results.Add($"Eight-bot round {knockouts} knockouts in {Time.time - start:0}s");
        }

        private static void StartMatch(MatchManager match, params ClassId[] classes)
        {
            for (int i = 0; i < match.Slots.Count; i++)
                match.Slots[i] = new PlayerSlotSetup {
                    SlotIndex = i, Name = "Bot " + (i + 1), IsBot = true, IsJoined = i < classes.Length,
                    TeamIndex = i % 2, SelectedClass = classes[Mathf.Min(i, classes.Length - 1)]
                };
            match.StartNewMatch();
            Check(match.IsGameplayActive && match.Fighters.Count == classes.Length, "the match did not start");
        }

        private static void Control(FighterController fighter, IInputSource input)
        {
            var field = typeof(FighterController).GetField("_input", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(field != null, "FighterController._input was renamed, so update Playtest.cs");
            field.SetValue(fighter, input);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;) yield return null;
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string failure)
        {
            for (float end = Time.time + seconds; !done();)
            {
                Check(Time.time < end, failure);
                yield return null;
            }
        }

        private static void Check(bool ok, string failure)
        {
            if (!ok) throw new InvalidOperationException(failure);
        }

        /// <summary>Presses the same buttons a player would, aimed at the target. With no target it stands still.</summary>
        private class ScriptedInput : IInputSource
        {
            public FighterController Target;
            public bool Walk, Attack, Ability;

            public FighterInputFrame PollInput(FighterController self)
            {
                FighterInputFrame frame = default;
                if (Target == null) return frame;
                Vector3 to = Target.transform.position - self.transform.position;
                frame.Aim = new Vector2(to.x, to.z).normalized;
                if (Walk && new Vector2(to.x, to.z).magnitude > 1.6f) frame.Move = frame.Aim;
                frame.HasCursorWorldPos = true;
                frame.CursorWorldPos = Target.transform.position;
                // Hold, then let go, so the Ranger's bow draws and fires.
                frame.ThrowPressed = frame.ThrowHeld = Attack && Mathf.Repeat(Time.time, .6f) < .4f;
                frame.AbilityPressed = Ability;
                return frame;
            }
        }
    }
}
#endif
