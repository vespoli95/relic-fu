using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.EditorTools;
using RelicRumble.Net;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace RelicRumble.Tests
{
    /// <summary>
    /// Starts the real game for each test and opens the lobby. Time runs in fixed steps, as fast as the machine allows.
    /// Write a test as: [UnityTest] public IEnumerator Name() => Play(Steps());
    /// </summary>
    public abstract class GameTest
    {
        protected static MatchManager Match => MatchManager.Instance;
        protected static GameConfigData Config => ConfigManager.Current;

        private byte[] _savedConfig;
        private bool _optionsOn;
        private EnterPlayModeOptions _options;
        private InputSettings.BackgroundBehavior _background;
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private static string _gameException;

        [OneTimeSetUp]
        public void KeepSettings()
        {
            _savedConfig = File.ReadAllBytes(ConfigManager.StreamingConfigPath);
            _optionsOn = EditorSettings.enterPlayModeOptionsEnabled;
            _options = EditorSettings.enterPlayModeOptions;
            _background = InputSystem.settings.backgroundBehavior;
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            // Reloading scripts for every test would be slow and would forget which lines ran.
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        }

        [OneTimeTearDown]
        public void RestoreSettings()
        {
            File.WriteAllBytes(ConfigManager.StreamingConfigPath, _savedConfig);
            EditorSettings.enterPlayModeOptionsEnabled = _optionsOn;
            EditorSettings.enterPlayModeOptions = _options;
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
        }

        [UnitySetUp]
        public IEnumerator StartGame()
        {
            // The Editor logs harmless errors of its own when it runs headless. The game's own are checked in Play.
            LogAssert.ignoreFailingMessages = true;
            _gameException = null;
            Application.logMessageReceived += Listen;
            MusicPlayer.Quiet = !WithMusic;
            EditorSceneManager.OpenScene("Assets/Scenes/Arena.unity");
            UnityEngine.Random.InitState(1);
            UseTestSettings();
            PersonalSettings.Current.privacySeen = PersonalSettings.PrivacyVersion;
            PersonalSettings.Save();
            yield return new EnterPlayMode(false);
            while (MatchManager.Instance == null) yield return null;
            Time.captureDeltaTime = 1f / 30f;
            UnityEngine.Random.InitState(1);
            if (Camera.main != null) Camera.main.cullingMask = 0;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            OnlineRoom.Codes = new Playtest.LocalCodes();
            Config.match.entranceSeconds = Config.match.battleTitleSeconds = Config.match.roundStartCountdown = Config.match.hitStopDuration = 0f;
            Config.match.teamMode = false;
            Config.arena.arenaPreset = 1;
            Config.arena.trapCount = 0; // A test that wants traps asks for them.
            if (!StartsOnTitle) Match.OpenLobby();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator StopGame()
        {
            Application.logMessageReceived -= Listen;
            MusicPlayer.Quiet = false;
            Time.captureDeltaTime = 0f;
            Playtest.CloseOnline();
            foreach (var device in Devices) InputSystem.RemoveDevice(device);
            Devices.Clear();
            File.WriteAllBytes(ConfigManager.StreamingConfigPath, _savedConfig);
            PersonalSettings.Folder = null;
            yield return null;
        }

        /// <summary>Starts with fresh personal settings in a folder of their own, so tests never touch the real ones.</summary>
        internal static void UseTestSettings()
        {
            PersonalSettings.Folder = Path.Combine(Application.temporaryCachePath, "settings-test");
            if (File.Exists(PersonalSettings.FilePath)) File.Delete(PersonalSettings.FilePath);
            PersonalSettings.Load().language = "en"; // Whatever this machine speaks
        }

        protected virtual bool StartsOnTitle => false;
        protected virtual bool WithMusic => false;

        private static void Listen(string message, string stack, LogType type)
        {
            if (type == LogType.Exception && stack.Contains("RelicRumble.")) _gameException ??= $"{message} {stack.Split('\n')[0]}";
        }

        /// <summary>Runs steps inside steps, and fails the test if the game throws.</summary>
        protected static IEnumerator Play(IEnumerator test)
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(test);
            while (steps.Count > 0)
            {
                Assert.IsNull(_gameException, "the game threw: " + _gameException);
                if (!steps.Peek().MoveNext()) steps.Pop();
                else if (steps.Peek().Current is IEnumerator inner) steps.Push(inner);
                else yield return null;
            }
            Assert.IsNull(_gameException, "the game threw: " + _gameException);
        }

        protected static IEnumerator Frames(int count = 1)
        {
            for (int end = Time.frameCount + count; Time.frameCount < end;) yield return null;
        }

        /// <summary>Lets that much game time pass.</summary>
        protected static IEnumerator Wait(float seconds)
        {
            float limit = Time.unscaledTime + seconds * 20 + 1;
            for (float end = Time.time + seconds; Time.time < end;)
            {
                Assert.Less(Time.unscaledTime, limit, "game time stands still, so this would wait forever");
                yield return null;
            }
        }

        protected static IEnumerator Until(Func<bool> done, string failure, float seconds = 10f)
        {
            for (float end = Time.unscaledTime + seconds; !done();)
            {
                Assert.Less(Time.unscaledTime, end, failure);
                yield return null;
            }
        }

        // ---- Private parts of the game ----

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        protected static T Get<T>(object target, string field)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.IsNotNull(info, $"{target.GetType().Name}.{field} was renamed, so update this test");
            return (T)info.GetValue(target);
        }

        protected static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.IsNotNull(info, $"{target.GetType().Name}.{field} was renamed, so update this test");
            info.SetValue(target, value);
        }

        // ---- Keyboard and gamepads ----

        private static readonly List<InputDevice> Devices = new();

        protected static T Plug<T>() where T : InputDevice
        {
            var device = InputSystem.AddDevice<T>();
            Devices.Add(device);
            return device;
        }

        protected static IEnumerator Press(Keyboard keyboard, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return Frames(2);
        }

        protected static IEnumerator Hold(Keyboard keyboard, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return Frames(2);
        }

        protected static IEnumerator Press(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState(button));
            yield return Frames(2);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return Frames(2);
        }

        // ---- Menus ----

        private static readonly Type Utility = typeof(GUIUtility), Clip = Utility.Assembly.GetType("UnityEngine.GUIClip");
        private static object _guiState;

        /// <summary>Gives a menu one event, the way Unity does. Headless Unity never draws menus by itself.</summary>
        private static void Send(MonoBehaviour menu, EventType type, Vector2 at)
        {
            _guiState ??= Activator.CreateInstance(Utility.Assembly.GetType("UnityEngine.ObjectGUIState"), true);
            var target = RenderTexture.GetTemporary(1280, 720);
            var before = RenderTexture.active;
            RenderTexture.active = target;
            Utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { _guiState });
            try
            {
                // Menus are laid out at 1280 by 720.
                var mouse = new Vector2(at.x * Screen.width / 1280f, at.y * Screen.height / 720f);
                Event.current = new Event { type = type, button = 0, clickCount = 1, mousePosition = mouse };
                Utility.GetMethod("ResetGlobalState", Any).Invoke(null, null);
                GUI.enabled = true;
                GUI.color = GUI.backgroundColor = GUI.contentColor = Color.white;
                // Without a window, Unity never notes where the mouse is. Moving the input by that much has the same result.
                var noted = (Vector2)Clip.GetMethod("Internal_GetAbsoluteMousePosition", Any).Invoke(null, null);
                Clip.GetMethod("Internal_PushParentClip", Any, null, new[] { typeof(Matrix4x4), typeof(Matrix4x4), typeof(Rect), typeof(bool) }, null)
                    .Invoke(null, new object[] { Matrix4x4.identity, Matrix4x4.Translate(noted - mouse), new Rect(0, 0, Screen.width, Screen.height), true });
                try { menu.GetType().GetMethod("OnGUI", Any).Invoke(menu, null); }
                finally { Clip.GetMethod("Internal_PopParentClip", Any).Invoke(null, null); }
            }
            catch (TargetInvocationException e) when (e.InnerException is ExitGUIException) { }
            catch (TargetInvocationException e) { throw new Exception($"{menu.GetType().Name}.OnGUI: {e.InnerException}"); }
            finally
            {
                Utility.GetMethod("EndContainer", Any).Invoke(null, null);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        protected static void Draw(MonoBehaviour menu, float mouseX = -9, float mouseY = -9)
        {
            Send(menu, EventType.Layout, new Vector2(mouseX, mouseY));
            Send(menu, EventType.Repaint, new Vector2(mouseX, mouseY));
        }

        /// <summary>Draws the menu and clicks a spot on it, in 1280 by 720 positions.</summary>
        protected static void Click(MonoBehaviour menu, float x, float y)
        {
            Draw(menu, x, y);
            Send(menu, EventType.MouseDown, new Vector2(x, y));
            Send(menu, EventType.MouseUp, new Vector2(x, y));
            Draw(menu, x, y);
        }
    }
}
