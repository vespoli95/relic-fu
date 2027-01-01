using System;
using System.IO;
using UnityEngine;

namespace RelicRumble.Config
{
    /// <summary>
    /// What one person chose for themselves on this PC: volume, screen and controls. Rules and balance stay in
    /// game_config.json. An online host's rules, presets and resets never touch these.
    /// </summary>
    [Serializable]
    public class PersonalSettings
    {
        public const string FileName = "settings.json";
        /// <summary>Raise it when the privacy text changes in a way players should see again.</summary>
        public const int PrivacyVersion = 2;
        public const float MaxTextScale = 1.3f;
        public static readonly int[] FrameLimits = { 30, 60, 90, 120, 144, 165, 240, 0 }; // 0 is no limit.

        public string language = ""; // One of Words.Languages. Empty is the language of Windows.

        public float masterVolume = .65f;
        public float musicVolume = .3f;
        public float effectsVolume = 1f;

        public bool fullscreen;
        public int width, height; // 0 is automatic.
        public bool vSync = true;
        public int frameLimit = 60; // Only counts when V-Sync is off.
        public bool showFps = true;

        public bool vibration = true;
        public ControlBindings controls = new();

        // Accessibility. Nothing here changes the game until someone asks for it.
        public float shake = 1f;
        public bool reducedFlashing;
        public float textScale = 1f; // Match text only. Menus have fixed places.
        public bool teamMarks;

        public int privacySeen;
        public bool tutorialShown; // Its button in the main menu lights up only the first time.
        public string onlineId = ""; // Unity's ID for this player, so they can ask about their data.

        /// <summary>For tests: keeps the file somewhere else.</summary>
        internal static string Folder;
        private static PersonalSettings _current;
        private static bool _isNew;

        public static PersonalSettings Current => _current ?? Load();
        public static string FilePath => Path.Combine(Folder ?? Application.persistentDataPath, FileName);

        public static PersonalSettings Load()
        {
            _current = null;
            _isNew = !File.Exists(FilePath);
            try
            {
                if (!_isNew) _current = JsonUtility.FromJson<PersonalSettings>(File.ReadAllText(FilePath));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RelicRumble] {FilePath} can't be read, so your settings start over. {e.Message}");
            }
            _current ??= new PersonalSettings();
            _current.Sanitize();
            return _current;
        }

        public static void Save()
        {
            try
            {
                Current.Sanitize();
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
                _isNew = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RelicRumble] Your settings could not be saved. {e.Message}");
            }
        }

        private void Sanitize()
        {
            // A damaged file can hold NaN, which clamping lets through.
            static float Within(float value, float low, float high, float usual) => float.IsNaN(value) ? usual : Mathf.Clamp(value, low, high);
            masterVolume = Within(masterVolume, 0f, 1f, .65f);
            musicVolume = Within(musicVolume, 0f, 1f, .3f);
            effectsVolume = Within(effectsVolume, 0f, 1f, 1f);
            shake = Within(shake, 0f, 1f, 1f);
            textScale = Within(textScale, 1f, MaxTextScale, 1f);
            if (width < 640 || height < 360) width = height = 0;
            if (Array.IndexOf(FrameLimits, frameLimit) < 0) frameLimit = 60;
            onlineId ??= "";
            language ??= "";
            controls ??= new ControlBindings();
            controls.Sanitize();
        }

        // ---- Screen ----

        /// <summary>How large the picture should be on a display of this size.</summary>
        public Vector2Int PictureSize(int displayWidth, int displayHeight)
        {
            var display = new Vector2Int(Mathf.Max(1280, displayWidth), Mathf.Max(720, displayHeight));
            if (width == 0) return fullscreen ? display : new Vector2Int(1280, 720);
            return new Vector2Int(Mathf.Min(width, display.x), Mathf.Min(height, display.y));
        }

        public static Vector2Int DisplaySize => Display.main != null
            ? new Vector2Int(Display.main.systemWidth, Display.main.systemHeight)
            : new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);

        public void ApplyScreen()
        {
#if UNITY_STANDALONE
            var size = PictureSize(DisplaySize.x, DisplaySize.y);
            Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
        }

        public void ApplyFrameRate()
        {
            QualitySettings.vSyncCount = vSync ? 1 : 0;
            Application.targetFrameRate = frameLimit > 0 ? frameLimit : -1;
        }

        /// <summary>Unity remembers the last window by itself, so this only steps in when something was chosen here.</summary>
        public void ApplyAtLaunch()
        {
            ApplyFrameRate();
            if (Application.isEditor || Application.isBatchMode) return;
            if (_isNew) fullscreen = Screen.fullScreen;
            else if (width > 0 || fullscreen != Screen.fullScreen) ApplyScreen();
        }
    }
}
