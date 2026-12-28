#if UNITY_EDITOR
using System.Collections.Generic;
using RelicRumble.Config;
using UnityEditor;
using UnityEngine;

namespace RelicRumble.EditorTools
{
    /// <summary>
    /// Unity Editor Window (Tools -> RelicRumble -> Config Sliders Editor)
    /// Lets you drag sliders, toggle modes, or apply presets in Unity Edit Mode and write directly to game_config.json.
    /// </summary>
    public class RelicRumbleConfigWindow : EditorWindow
    {
        private List<SliderDescriptor> _sliders;
        private Vector2 _scroll;

        [MenuItem("Tools/RelicRumble/Config Sliders Editor")]
        public static void ShowWindow()
        {
            var win = GetWindow<RelicRumbleConfigWindow>("RelicRumble Sliders");
            win.minSize = new Vector2(480, 560);
            win.Show();
        }

        [MenuItem("Tools/RelicRumble/Open game_config.json")]
        public static void OpenConfigJson()
        {
            string path = ConfigManager.StreamingConfigPath;
            if (!System.IO.File.Exists(path))
            {
                ConfigManager.Save(ConfigManager.Current);
            }
            EditorUtility.RevealInFinder(path);
        }

        private void OnEnable()
        {
            ConfigManager.Load();
            _sliders = ConfigManager.BuildSliderDescriptors();
        }

        private void OnGUI()
        {
            if (_sliders == null) _sliders = ConfigManager.BuildSliderDescriptors();
            var cfg = ConfigManager.Current;

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Relic Rumble — Game Config Sliders", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                $"Editing: {ConfigManager.StreamingConfigPath}\n" +
                "Saved edits hot-reload automatically during Play Mode and ship in StreamingAssets.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save to JSON", GUILayout.Height(26)))
            {
                ConfigManager.Save(cfg);
                AssetDatabase.Refresh();
            }
            if (GUILayout.Button("Reload JSON", GUILayout.Height(26)))
            {
                ConfigManager.Load();
            }
            if (GUILayout.Button("Reset Defaults", GUILayout.Height(26)))
            {
                if (EditorUtility.DisplayDialog("Reset Config", "Reset all sliders in game_config.json to defaults?", "Reset", "Cancel"))
                {
                    ConfigManager.ResetToDefaults(true);
                    AssetDatabase.Refresh();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Preset: Balanced")) ConfigManager.ApplyPreset("Default");
            if (GUILayout.Button("Preset: Hyper Chaos")) ConfigManager.ApplyPreset("HyperChaos");
            if (GUILayout.Button("Preset: Tactical Duel")) ConfigManager.ApplyPreset("TacticalDuel");
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            string currentCategory = "";
            for (int i = 0; i < _sliders.Count; i++)
            {
                var s = _sliders[i];
                if (s.Category != currentCategory)
                {
                    currentCategory = s.Category;
                    EditorGUILayout.Space(8);
                    EditorGUILayout.LabelField(currentCategory, EditorStyles.boldLabel);
                }

                float cur = s.Getter(cfg);
                float next;
                if (s.IsToggle)
                {
                    bool toggled = EditorGUILayout.Toggle(s.Label, cur > 0.5f);
                    next = toggled ? 1f : 0f;
                }
                else
                {
                    next = s.WholeNumbers
                        ? EditorGUILayout.IntSlider(s.Label, Mathf.RoundToInt(cur), Mathf.RoundToInt(s.Min), Mathf.RoundToInt(s.Max))
                        : EditorGUILayout.Slider(s.Label, cur, s.Min, s.Max);
                }

                if (Mathf.Abs(next - cur) > 0.0001f)
                {
                    s.Setter(cfg, next);
                    ConfigManager.NotifyLiveEdit();
                }
            }

            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
