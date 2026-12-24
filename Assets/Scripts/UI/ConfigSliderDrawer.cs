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
        private static readonly Color Cream = new Color32(247, 228, 191, 255);
        private static readonly Color Rubric = new Color32(84, 16, 10, 255);
        private static readonly Color Wine = new Color32(134, 31, 22, 255);
        private static readonly Color Rule = new Color(.38f, .24f, .09f, .25f);

        public bool IsOpen { get; private set; }

        private List<SliderDescriptor> _sliders;
        private readonly string[] _tabs = { "All", "Match", "Movement", "Combat", "Arena", "Classes" };
        private int _selectedTab;
        private Vector2 _scrollPos;
        private string _toastMessage = "";
        private float _toastTimer;
        private PartyHudUI _ui;
        private GUIStyle _stud, _trackStyle, _gripStyle;
        private Texture2D _track, _grip;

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

        private void PrepareStyles()
        {
            if (_stud != null) return;
            _track = Solid(new Color(.38f, .24f, .09f, .22f));
            _grip = Solid(new Color32(122, 80, 38, 255));
            _trackStyle = new GUIStyle { normal = { background = _track } };
            _gripStyle = new GUIStyle { fixedWidth = 10f, normal = { background = _grip } };
            _stud = new GUIStyle { fixedWidth = 14f, fixedHeight = 18f };
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private void OnDestroy()
        {
            if (_track != null) Destroy(_track);
            if (_grip != null) Destroy(_grip);
        }

        private void Preset(float x, float width, string label, string key)
        {
            if (!_ui.MenuButton(new Rect(x, 58, width, 28), "Wood", label, 13, Cream)) return;
            ConfigManager.ApplyPreset(key);
            ShowToast($"Applied {label} preset!");
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            if (_ui == null) _ui = GetComponent<PartyHudUI>();
            if (_ui == null) return;
            _ui.PrepareHud();
            PrepareStyles();
            if (_sliders == null) _sliders = ConfigManager.BuildSliderDescriptors();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

            // Positions follow .sliders-panel in the web stylesheet.
            _ui.Backdrop("Settings");
            _ui.Text(new Rect(159, 47, 340, 50), "Game Settings", 32, Rubric, TextAnchor.MiddleLeft, _ui.Grenze);
            _ui.Text(new Rect(600, 58, 116, 28), "Presets:", 14, PartyHudUI.InkMid, TextAnchor.MiddleRight);
            Preset(724, 77, "Balanced", "Default");
            Preset(809, 97, "Hyper Chaos", "HyperChaos");
            Preset(915, 99, "Tactical Duel", "TacticalDuel");
            if (_ui.MenuButton(new Rect(1022, 58, 99, 28), "Wax", "CLOSE [ESC]", 13, Cream)) SetOpen(false);

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool active = i == _selectedTab;
                if (!_ui.MenuButton(new Rect(159 + i * 161.35f, 110, 155.3f, 28), active ? "TabActive" : "Tab",
                    _tabs[i], 14, active ? Cream : PartyHudUI.Ink)) continue;
                _selectedTab = i;
                _scrollPos = Vector2.zero;
            }

            DrawSliders(new Rect(159, 147, 978, 457));

            if (_ui.MenuButton(new Rect(159, 617, 138, 28), "Wax", "SAVE CONFIG", 13, Cream))
            {
                ConfigManager.Save();
                ShowToast("Saved to game_config.json!");
            }
            if (_ui.MenuButton(new Rect(305, 617, 160, 28), "Wood", "RELOAD FROM DISK", 13, Cream))
            {
                ConfigManager.Load();
                ShowToast("Reloaded game_config.json!");
            }
            if (_ui.MenuButton(new Rect(473, 617, 132, 28), "Wood", "REBUILD ARENA", 13, Cream))
            {
                ArenaBuilder.Instance?.BuildArena(Mathf.Max(1, MatchManager.Instance != null ? MatchManager.Instance.RoundNumber : 1));
                ShowToast("Rebuilt arena!");
            }
            if (_ui.MenuButton(new Rect(613, 617, 136, 28), "Wood", "RESET DEFAULTS", 13, Cream))
            {
                ConfigManager.ResetToDefaults(true);
                ShowToast("Reset to defaults!");
            }
            if (!string.IsNullOrEmpty(_toastMessage))
                _ui.Text(new Rect(760, 617, 361, 28), _toastMessage, 14, new Color32(31, 80, 39, 255), TextAnchor.MiddleRight);
            _ui.Text(new Rect(159, 650, 962, 22), $"Active Config: {ConfigManager.ActiveConfigPath}", 12,
                new Color32(95, 65, 36, 255), TextAnchor.MiddleLeft, _ui.Italic);

            GUI.matrix = prevMatrix;
        }

        private void DrawSliders(Rect view)
        {
            const float rowHeight = 33f, headerHeight = 42f, width = 962f;
            var filtered = GetFilteredSliders();
            float height = filtered.Count * rowHeight + 10f;
            for (int i = 0; i < filtered.Count; i++)
                if (i == 0 || filtered[i].Category != filtered[i - 1].Category) height += headerHeight;

            if (height > view.height)
            {
                _gripStyle.fixedHeight = view.height * view.height / height;
                _scrollPos.y = GUI.VerticalSlider(new Rect(view.xMax - 10, view.y, 10, view.height), _scrollPos.y,
                    0f, height - view.height, _trackStyle, _gripStyle);
            }
            _scrollPos = GUI.BeginScrollView(view, _scrollPos, new Rect(0, 0, width, height), GUIStyle.none, GUIStyle.none);
            var cfg = ConfigManager.Current;
            string category = "";
            float y = 0f;
            foreach (var s in filtered)
            {
                if (s.Category != category)
                {
                    category = s.Category;
                    _ui.Piece("Category", new Rect(0, y + 10, width, 27));
                    _ui.Text(new Rect(16, y + 10, 600, 27), category.ToUpper(), 13, new Color32(238, 201, 120, 255), TextAnchor.MiddleLeft);
                    y += headerHeight;
                }
                var row = new Rect(0, y, width, rowHeight);
                if (row.Contains(Event.current.mousePosition)) _ui.DrawRect(row, new Color(.45f, .29f, .11f, .12f));
                _ui.DrawRect(new Rect(0, y + rowHeight - 1, width, 1), Rule);
                _ui.Text(new Rect(10, y, 270, rowHeight), s.Label, 14, PartyHudUI.Ink, TextAnchor.MiddleLeft);

                float value = s.Getter(cfg);
                if (s.IsToggle)
                {
                    bool on = value > .5f;
                    if (_ui.MenuButton(new Rect(289, y + 3, 87, 26), on ? "On" : "Wood", on ? "ENABLED" : "DISABLED", 13, Cream))
                    {
                        s.Setter(cfg, on ? 0f : 1f);
                        ConfigManager.NotifyLiveEdit();
                    }
                }
                else
                {
                    var track = new Rect(291, y + 7, 573, 18);
                    float next = GUI.HorizontalSlider(track, value, s.Min, s.Max, GUIStyle.none, _stud);
                    if (s.WholeNumbers) next = Mathf.Round(next);
                    float x = track.x + 7 + Mathf.InverseLerp(s.Min, s.Max, next) * (track.width - 14);
                    _ui.DrawRect(new Rect(track.x, y + 13, track.width, 6), new Color(.47f, .33f, .22f, .53f));
                    _ui.DrawRect(new Rect(track.x, y + 13, x - track.x, 6), Wine);
                    _ui.DrawRect(new Rect(track.x, y + 12, track.width, 2), new Color(.1f, .05f, .03f, .5f));
                    _ui.DrawRect(new Rect(track.x, y + 18, track.width, 1), new Color(1f, .88f, .64f, .47f));
                    _ui.Piece("Stud", new Rect(x - 7, y + 9, 14, 14));
                    _ui.Text(new Rect(870, y, 82, rowHeight), s.WholeNumbers ? Mathf.RoundToInt(next).ToString() : next.ToString("0.00"),
                        14, Rubric, TextAnchor.MiddleRight);
                    if (Mathf.Abs(next - value) > .0001f)
                    {
                        s.Setter(cfg, next);
                        ConfigManager.NotifyLiveEdit();
                    }
                }
                y += rowHeight;
            }
            GUI.EndScrollView();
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
    }
}
