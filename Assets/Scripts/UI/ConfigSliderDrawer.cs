using System.Collections.Generic;
using RelicFu.Arena;
using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;

namespace RelicFu.UI
{
    /// <summary>
    /// Live in-game Config Sliders Drawer (toggle with F1 / Tab / Switch Start).
    /// Supports Quick Presets (Balanced Party, Hyper Chaos, Tactical Duel), toggles,
    /// live slider dragging, arena rebuilding, and saving directly to game_config.json.
    /// </summary>
    public class ConfigSliderDrawer : MonoBehaviour
    {
        private const float RefWidth = 1280f;
        private const float RefHeight = 720f;

        public bool IsOpen { get; private set; }

        private List<SliderDescriptor> _sliders;
        private readonly string[] _tabs = { "All", "Match", "Movement", "Combat", "Arena", "Classes" };
        private int _selectedTab;
        private Vector2 _scrollPos;
        private string _toastMessage = "";
        private float _toastTimer;
        private Texture2D _whiteTex;

        private void Awake()
        {
            _sliders = ConfigManager.BuildSliderDescriptors();
        }

        public void Toggle() => SetOpen(!IsOpen);

        public void SetOpen(bool open)
        {
            IsOpen = open;
            MatchManager.Instance?.SetTuningMenuOpen(open);
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastMessage = "";
            }
        }

        private void OnGUI()
        {
            if (!IsOpen) return;

            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_sliders == null) _sliders = ConfigManager.BuildSliderDescriptors();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(0f, 0f, 0f, 0.58f));

            Rect panel = new Rect(140, 26, 1000, 668);
            DrawRect(panel, new Color(0.10f, 0.11f, 0.16f, 0.97f));
            DrawRect(new Rect(panel.x, panel.y, panel.width, 6), new Color(1f, 0.80f, 0.25f));

            GUI.Label(new Rect(panel.x + 20, panel.y + 12, 460, 28), "RELIC FU — LIVE CONFIG SLIDERS (game_config.json)");

            // Quick Presets Row
            GUI.Label(new Rect(panel.x + 485, panel.y + 14, 70, 24), "Presets:");
            if (GUI.Button(new Rect(panel.x + 550, panel.y + 11, 110, 26), "Balanced"))
            {
                ConfigManager.ApplyPreset("Default");
                ShowToast("Applied Balanced preset!");
            }
            if (GUI.Button(new Rect(panel.x + 666, panel.y + 11, 110, 26), "Hyper Chaos"))
            {
                ConfigManager.ApplyPreset("HyperChaos");
                ShowToast("Applied Hyper Chaos preset!");
            }
            if (GUI.Button(new Rect(panel.x + 782, panel.y + 11, 110, 26), "Tactical Duel"))
            {
                ConfigManager.ApplyPreset("TacticalDuel");
                ShowToast("Applied Tactical Duel preset!");
            }
            if (GUI.Button(new Rect(panel.x + panel.width - 96, panel.y + 11, 78, 26), "CLOSE"))
            {
                SetOpen(false);
            }

            // Category Tabs
            float tabW = (panel.width - 40f) / _tabs.Length;
            for (int i = 0; i < _tabs.Length; i++)
            {
                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = (i == _selectedTab) ? new Color(1f, 0.82f, 0.30f) : Color.white;
                if (GUI.Button(new Rect(panel.x + 20 + i * tabW, panel.y + 46, tabW - 6, 28), _tabs[i]))
                {
                    _selectedTab = i;
                    _scrollPos = Vector2.zero;
                }
                GUI.backgroundColor = prevBg;
            }

            // Scrollable Sliders
            Rect scrollViewRect = new Rect(panel.x + 20, panel.y + 84, panel.width - 40, 480);
            var filtered = GetFilteredSliders();
            float rowH = 34f;
            float contentH = filtered.Count * rowH + 8f;
            for (int i = 0; i < filtered.Count; i++)
                if (i == 0 || filtered[i].Category != filtered[i - 1].Category) contentH += 28f;

            _scrollPos = GUI.BeginScrollView(scrollViewRect, _scrollPos, new Rect(0, 0, scrollViewRect.width - 22, contentH));

            var cfg = ConfigManager.Current;
            string lastCat = "";
            float y = 4f;

            for (int i = 0; i < filtered.Count; i++)
            {
                var s = filtered[i];
                if (s.Category != lastCat)
                {
                    lastCat = s.Category;
                    DrawRect(new Rect(0, y, scrollViewRect.width - 24, 24), new Color(0.18f, 0.20f, 0.28f, 0.9f));
                    GUI.Label(new Rect(8, y + 2, 420, 22), $"  {lastCat.ToUpper()}");
                    y += 28f;
                }

                float cur = s.Getter(cfg);
                GUI.Label(new Rect(10, y + 4, 270, 24), s.Label);

                if (s.IsToggle)
                {
                    bool isOn = cur > 0.5f;
                    if (GUI.Button(new Rect(290, y + 3, 120, 24), isOn ? "ENABLED" : "DISABLED"))
                    {
                        s.Setter(cfg, isOn ? 0f : 1f);
                        ConfigManager.NotifyLiveEdit();
                    }
                }
                else
                {
                    float next = GUI.HorizontalSlider(new Rect(290, y + 10, 480, 18), cur, s.Min, s.Max);
                    if (s.WholeNumbers) next = Mathf.Round(next);

                    string valStr = s.WholeNumbers ? $"{Mathf.RoundToInt(next)}" : $"{next:0.00}";
                    GUI.Label(new Rect(788, y + 4, 110, 24), valStr);

                    if (Mathf.Abs(next - cur) > 0.0001f)
                    {
                        s.Setter(cfg, next);
                        ConfigManager.NotifyLiveEdit();
                    }
                }

                y += rowH;
            }

            GUI.EndScrollView();

            // Footer Action Bar
            float btnY = panel.y + panel.height - 86;
            if (GUI.Button(new Rect(panel.x + 20, btnY, 210, 38), "SAVE TO game_config.json"))
            {
                ConfigManager.Save();
                ShowToast("Saved to game_config.json!");
            }
            if (GUI.Button(new Rect(panel.x + 242, btnY, 170, 38), "RELOAD FROM DISK"))
            {
                ConfigManager.Load();
                ShowToast("Reloaded game_config.json!");
            }
            if (GUI.Button(new Rect(panel.x + 424, btnY, 170, 38), "REBUILD ARENA"))
            {
                ArenaBuilder.Instance?.BuildArena(Mathf.Max(1, MatchManager.Instance != null ? MatchManager.Instance.RoundNumber : 1));
                ShowToast("Rebuilt arena!");
            }
            if (GUI.Button(new Rect(panel.x + 606, btnY, 165, 38), "RESET DEFAULTS"))
            {
                ConfigManager.ResetToDefaults(true);
                ShowToast("Reset to defaults!");
            }

            if (!string.IsNullOrEmpty(_toastMessage))
            {
                GUI.Label(new Rect(panel.x + 784, btnY + 8, 200, 28), _toastMessage);
            }

            GUI.Label(new Rect(panel.x + 20, panel.y + panel.height - 34, panel.width - 40, 24),
                $"Active Config File: {ConfigManager.ActiveConfigPath}");

            GUI.matrix = prevMatrix;
        }

        private List<SliderDescriptor> GetFilteredSliders()
        {
            string tab = _tabs[_selectedTab];
            if (tab == "All") return _sliders;

            var result = new List<SliderDescriptor>();
            for (int i = 0; i < _sliders.Count; i++)
            {
                var s = _sliders[i];
                if (tab == "Classes")
                {
                    if (s.Category.StartsWith("Class:")) result.Add(s);
                }
                else if (s.Category == tab)
                {
                    result.Add(s);
                }
            }
            return result;
        }

        private void ShowToast(string msg)
        {
            _toastMessage = msg;
            _toastTimer = 2.5f;
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }
    }
}
