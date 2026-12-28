using System;
using System.Collections.Generic;
using System.Linq;
using RelicRumble.Arena;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    /// <summary>
    /// The Settings screen. Sound, Screen and Controls belong to the person at this PC and save by themselves.
    /// Tuning (F1) edits the rules and balance in game_config.json, live. Mouse, keyboard and gamepads all work.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public enum Page { Sound, Screen, Controls, Accessibility, Tuning }

        /// <summary>One setting. With options it is a choice between them, otherwise a slider.</summary>
        private sealed class Row
        {
            public string Category = "", Label, Hint;
            public float Min, Max = 1, Step = .05f;
            public string[] Options;
            public Func<float> Get;
            public Action<float> Set;
            public Func<float, string> Show = v => $"{Mathf.RoundToInt(v * 100)}%";
            public Func<bool> Locked = () => false;
            public bool IsSwitch => Options == Switch || Options == TuningSwitch;
        }

        private const float RefWidth = 1280f, RefHeight = 720f, Width = 962f;
        private static readonly string[] Switch = { "OFF", "ON" }, TuningSwitch = { "DISABLED", "ENABLED" };
        private static readonly string[] Groups = { "All", "Match", "Movement", "Combat", "Arena", "Classes" };
        private const string ClassGroup = "Class: ";
        private static readonly string[] About =
        {
            "How loud the game is on this PC.",
            "How the game is shown on this PC.",
            "The buttons for everyone playing at this PC.",
            "All of this is off until you change it. It only changes what you see on this PC.",
            ""
        };
        private static readonly Color Cream = new Color32(247, 228, 191, 255);
        private static readonly Color Rubric = new Color32(84, 16, 10, 255);
        private static readonly Color Wine = new Color32(134, 31, 22, 255);
        private static readonly Color Lit = new Color32(239, 200, 112, 255);
        private static readonly Color Rule = new Color(.38f, .24f, .09f, .25f);
        private static readonly string[][] Buttons =
        {
            new[] { "", "Gamepad", "Keyboard 1", "Keyboard 2" },
            new[] { "Move", "Left stick or D-pad", "W A S D", "Arrow keys" },
            new[] { "Aim", "Right stick", "Mouse", "Where you walk" },
            new[] { "Attack", "Bottom button", "Left click or J", "Right Shift or Num 1" },
            new[] { "Jump", "Left button", "Space", "Period or Num 2" },
            new[] { "Dash", "Right button or left trigger", "Left Shift or L", "Right Ctrl or Num 3" },
            new[] { "Ability", "Top button or right trigger", "Right click or E", "Enter or Num 0" },
            new[] { "Pause", "Start", "Esc", "Esc" },
            new[] { "Settings", "Select", "F1 or Tab", "F1 or Tab" }
        };

        public bool IsOpen { get; private set; }
        internal Page Current { get; private set; }

        private readonly Dictionary<Page, List<Row>> _rows = new();
        private int _group;
        private Vector2 _scroll;
        private string _toastMessage = "";
        private float _toastTimer;
        private PartyHudUI _ui;
        private GUIStyle _stud, _trackStyle, _gripStyle;
        private Texture2D _track, _grip;

        // The row that keys and gamepads act on. The groups come before the rows, and the bottom buttons after them.
        private int _focus, _button, _openedAt = -1;
        private bool _keysLead;
        private Vector2 _mouse;
        private float _waitX, _waitY, _saveIn = -1, _nextSample;

        private static PersonalSettings Mine => PersonalSettings.Current;
        // An online host's rules apply to every guest, so guests have nothing to tune.
        private static bool IsGuest => OnlineRoom.Instance != null && OnlineRoom.Instance.IsGuest;
        // The tutorial has fixed rules too.
        private static int PageCount => IsGuest || MatchManager.Instance?.Tutorial != null ? 4 : 5;
        private bool Tuning => Current == Page.Tuning;

        // ---- What can be set ----

        private void Awake()
        {
            useGUILayout = false;
            _rows[Page.Sound] = new List<Row>
            {
                Volume("Master volume", "Everything you hear.", () => Mine.masterVolume, v => Mine.masterVolume = v),
                Volume("Music", "The title, lobby and battle themes.", () => Mine.musicVolume, v => Mine.musicVolume = v),
                Volume("Sound effects", "Blades, spells, voices and horns.", () => Mine.effectsVolume, v => Mine.effectsVolume = v, true)
            };

            var display = PersonalSettings.DisplaySize;
            var sizes = new List<Vector2Int> { Vector2Int.zero };
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080),
                new Vector2Int(2560, 1440), new Vector2Int(3840, 2160) })
                if (size.x <= Mathf.Max(1280, display.x) && size.y <= Mathf.Max(720, display.y)) sizes.Add(size);
            var limits = PersonalSettings.FrameLimits;
            _rows[Page.Screen] = new List<Row>
            {
                Choice("Language", "For everything you read. Online, everyone sees their own.", Words.Languages.Select(l => Words.Raw(l.Name)).ToArray(),
                    () => Words.Index, i => Mine.language = Words.Languages[i].Code),
#if UNITY_STANDALONE
                OnOff("Fullscreen", "F11 switches it too.", () => Mine.fullscreen, on => { Mine.fullscreen = on; Mine.ApplyScreen(); }),
                Choice("Resolution", "Automatic fills the screen, or opens a 1280 x 720 window.",
                    sizes.Select(s => s.x == 0 ? "Automatic" : $"{s.x} x {s.y}").ToArray(),
                    () => Mathf.Max(0, sizes.IndexOf(new Vector2Int(Mine.width, Mine.height))),
                    i => { Mine.width = sizes[i].x; Mine.height = sizes[i].y; Mine.ApplyScreen(); }),
#endif
                OnOff("V-Sync", "Follows your monitor, so the picture never tears.", () => Mine.vSync, on => { Mine.vSync = on; Mine.ApplyFrameRate(); }),
                Choice("Frame limit", "Used when V-Sync is off.", limits.Select(l => l == 0 ? "No limit" : Words.Pack("{0} FPS", l)).ToArray(),
                    () => Array.IndexOf(limits, Mine.frameLimit), i => { Mine.frameLimit = limits[i]; Mine.ApplyFrameRate(); }, () => Mine.vSync),
                OnOff("FPS counter", "Shows frames per second during a match.", () => Mine.showFps, on => Mine.showFps = on)
            };
            _rows[Page.Controls] = new List<Row>
            {
                OnOff("Gamepad vibration", "Your gamepad shakes at your knockouts.", () => Mine.vibration, on => Mine.vibration = on)
            };
            var letters = Volume("Match text size", "Names, health and cooldowns during a match.", () => Mine.textScale, v => Mine.textScale = v);
            letters.Min = 1;
            letters.Max = PersonalSettings.MaxTextScale;
            _rows[Page.Accessibility] = new List<Row>
            {
                Volume("Screen shake", "How hard heavy hits shake the picture.", () => Mine.shake, v => Mine.shake = v),
                OnOff("Reduced flashing", "Hits, sparks, lightning and warnings flash less.", () => Mine.reducedFlashing, on => Mine.reducedFlashing = on),
                letters,
                OnOff("Team marks", "A sun or a moon beside every fighter in team games.", () => Mine.teamMarks, on => Mine.teamMarks = on)
            };
            _rows[Page.Tuning] = ConfigManager.BuildSliderDescriptors().Select(s => new Row
            {
                Category = s.Category, Label = s.Label, Min = s.Min, Max = s.Max,
                Step = s.WholeNumbers ? 1 : (s.Max - s.Min) / 40,
                Options = s.IsToggle ? TuningSwitch : null,
                Show = v => s.WholeNumbers ? Mathf.RoundToInt(v).ToString() : v.ToString("0.00"),
                Get = () => s.Getter(ConfigManager.Current),
                Set = v => { s.Setter(ConfigManager.Current, s.WholeNumbers ? Mathf.Round(v) : v); ConfigManager.NotifyLiveEdit(); }
            }).ToList();
        }

        private Row Volume(string label, string hint, Func<float> get, Action<float> set, bool sample = false) => new()
        {
            Label = label, Hint = hint, Get = get,
            Set = v =>
            {
                set(Mathf.Round(v * 100) / 100);
                Touched();
                if (!sample || Time.unscaledTime < _nextSample) return;
                _nextSample = Time.unscaledTime + .25f;
                SoundFX.Sample();
            }
        };

        private Row OnOff(string label, string hint, Func<bool> get, Action<bool> set) => new()
        {
            Label = label, Hint = hint, Options = Switch, Get = () => get() ? 1 : 0, Set = v => { set(v > .5f); Touched(); }
        };

        private Row Choice(string label, string hint, string[] options, Func<int> get, Action<int> set, Func<bool> locked = null) => new()
        {
            Label = label, Hint = hint, Options = options, Max = options.Length - 1, Step = 1, Get = () => get(),
            Set = v => { set(Mathf.RoundToInt(v)); Touched(); }, Locked = locked ?? (() => false)
        };

        private List<Row> Rows()
        {
            var rows = _rows[Current];
            if (!Tuning || _group == 0) return rows;
            string group = Groups[_group];
            return rows.FindAll(r => group == "Classes" ? r.Category.StartsWith(ClassGroup) : r.Category == group);
        }

        private void ResetPage()
        {
            var fresh = new PersonalSettings();
            if (Current == Page.Sound)
            {
                Mine.masterVolume = fresh.masterVolume;
                Mine.musicVolume = fresh.musicVolume;
                Mine.effectsVolume = fresh.effectsVolume;
            }
            else if (Current == Page.Screen)
            {
                bool resize = Mine.fullscreen != fresh.fullscreen || Mine.width != fresh.width;
                Mine.fullscreen = fresh.fullscreen;
                Mine.width = fresh.width;
                Mine.height = fresh.height;
                Mine.vSync = fresh.vSync;
                Mine.frameLimit = fresh.frameLimit;
                Mine.showFps = fresh.showFps;
                Mine.ApplyFrameRate();
                if (resize) Mine.ApplyScreen();
            }
            else if (Current == Page.Accessibility)
            {
                Mine.shake = fresh.shake;
                Mine.reducedFlashing = fresh.reducedFlashing;
                Mine.textScale = fresh.textScale;
                Mine.teamMarks = fresh.teamMarks;
            }
            else Mine.vibration = fresh.vibration;
            Touched();
            ShowToast("Back to the defaults.");
        }

        private (Rect at, string label, string art, Action press)[] BottomButtons()
        {
            if (!Tuning) return new (Rect, string, string, Action)[] { (new Rect(159, 617, 160, 28), "RESET THIS PAGE", "Wood", ResetPage) };
            void Preset(string label, string key)
            {
                ConfigManager.ApplyPreset(key);
                ShowToast(Words.Pack("Applied {0} preset!", label));
            }
            return new (Rect, string, string, Action)[]
            {
                (new Rect(159, 617, 138, 28), "SAVE CONFIG", "Wax", () => { ConfigManager.Save(); ShowToast("Saved to game_config.json!"); }),
                (new Rect(305, 617, 160, 28), "RELOAD FROM DISK", "Wood", () => { ConfigManager.Load(); ShowToast("Reloaded game_config.json!"); }),
                (new Rect(473, 617, 132, 28), "REBUILD ARENA", "Wood", () =>
                {
                    ArenaBuilder.Instance?.BuildArena(Mathf.Max(1, MatchManager.Instance != null ? MatchManager.Instance.RoundNumber : 1));
                    ShowToast("Rebuilt arena!");
                }),
                (new Rect(613, 617, 136, 28), "RESET DEFAULTS", "Wood", () => { ConfigManager.ResetToDefaults(true); ShowToast("Reset to defaults!"); }),
                (new Rect(836, 617, 77, 28), "Balanced", "Wood", () => Preset("Balanced", "Default")),
                (new Rect(919, 617, 97, 28), "Hyper Chaos", "Wood", () => Preset("Hyper Chaos", "HyperChaos")),
                (new Rect(1022, 617, 99, 28), "Tactical Duel", "Wood", () => Preset("Tactical Duel", "TacticalDuel"))
            };
        }

        // ---- Opening, closing and saving ----

        public void SetOpen(bool open, Page page = Page.Sound)
        {
            if (open)
            {
                ShowPage(page);
                _openedAt = Time.frameCount;
                // Windows can switch the window behind the game's back.
                if (!Application.isEditor) Mine.fullscreen = Screen.fullScreen;
            }
            else if (_saveIn >= 0) SaveMine();
            IsOpen = open;
            // A guest's fight goes on.
            MatchManager.Instance?.SetTuningMenuOpen(open && !IsGuest);
        }

        private void ShowPage(Page page)
        {
            Current = (Page)Mathf.Clamp((int)page, 0, PageCount - 1);
            _scroll = Vector2.zero;
            _toastMessage = "";
            _button = 0;
            _focus = Tuning ? 1 : 0;
        }

        private void Touched() => _saveIn = .5f;

        private void SaveMine()
        {
            _saveIn = -1;
            PersonalSettings.Save();
        }

        private void Update()
        {
            if (_saveIn >= 0 && (_saveIn -= Time.unscaledDeltaTime) < 0) SaveMine();
            if (_toastTimer > 0f && (_toastTimer -= Time.unscaledDeltaTime) <= 0f) _toastMessage = "";
        }

        private void OnApplicationQuit()
        {
            if (_saveIn >= 0) SaveMine();
        }

        // ---- Keyboard and gamepads ----

        /// <summary>Follows the keys while the screen is open.</summary>
        internal void ReadKeys()
        {
            // The press that opened the screen must not also change something.
            if (Time.frameCount == _openedAt) return;
            var input = MenuInput.Read();
            if (input.Back) { SetOpen(false); return; }
            if (input.Page != 0) ShowPage((Page)(((int)Current + input.Page + PageCount) % PageCount));
            int x = MenuInput.Repeat(input.X, input.HeldX, ref _waitX), y = MenuInput.Repeat(input.Y, input.HeldY, ref _waitY);
            if (x == 0 && y == 0 && !input.Confirm) return;
            _keysLead = true;

            var rows = Rows();
            int first = Tuning ? 1 : 0, last = first + rows.Count;
            if (y != 0)
            {
                _focus = Mathf.Clamp(_focus - y, 0, last);
                ScrollToFocus(rows, first);
                return;
            }
            if (_focus < first)
            {
                if (x == 0) return;
                _group = (_group + x + Groups.Length) % Groups.Length;
                _scroll = Vector2.zero;
            }
            else if (_focus == last)
            {
                var buttons = BottomButtons();
                _button = Mathf.Clamp(_button + x, 0, buttons.Length - 1);
                if (input.Confirm) buttons[_button].press();
            }
            else
            {
                var row = rows[_focus - first];
                if (row.Locked()) return;
                float now = row.Get();
                if (row.IsSwitch) row.Set(1 - now);
                else if (x != 0) row.Set(Mathf.Clamp(now + x * row.Step, row.Min, row.Max));
                else if (row.Options != null) row.Set(now >= row.Max ? row.Min : now + 1);
            }
        }

        private void ScrollToFocus(List<Row> rows, int first)
        {
            int at = _focus - first;
            if (at <= 0) { _scroll.y = 0; return; }
            if (at >= rows.Count) return;
            float y = Heights(rows, at), height = RowHeight;
            _scroll.y = Mathf.Max(0, Mathf.Clamp(_scroll.y, y + height + 8 - ListView.height, y - 50));
        }

        // ---- Drawing ----

        private Rect ListView => new(159, 147, 978, 457);
        private float RowHeight => Tuning ? 33f : 58f;

        /// <summary>How far down a row starts, category headers included.</summary>
        private float Heights(List<Row> rows, int count)
        {
            float y = 0;
            for (int i = 0; i <= count && i < rows.Count; i++)
            {
                if (rows[i].Category != (i == 0 ? "" : rows[i - 1].Category)) y += 42;
                if (i < count) y += RowHeight;
            }
            return y;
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

        /// <summary>A scroll bar beside a long page. Returns the new position.</summary>
        internal float ScrollBar(Rect view, float height, float at)
        {
            PrepareStyles();
            if (height <= view.height) return 0;
            _gripStyle.fixedHeight = view.height * view.height / height;
            return GUI.VerticalSlider(new Rect(view.xMax - 10, view.y, 10, view.height), at, 0f, height - view.height, _trackStyle, _gripStyle);
        }

        private void OnGUI()
        {
            if (!IsOpen) return;
            if (_ui == null) _ui = GetComponent<PartyHudUI>();
            if (_ui == null) return;
            _ui.PrepareHud();
            PrepareStyles();
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));
            if ((Event.current.mousePosition - _mouse).magnitude > 1) _keysLead = false;
            _mouse = Event.current.mousePosition;

            // Positions follow .sliders-panel in the web stylesheet.
            _ui.Backdrop("Settings");
            _ui.Text(new Rect(159, 47, 160, 50), "Settings", 32, Rubric, TextAnchor.MiddleLeft, _ui.Grenze);
            for (int i = 0; i < PageCount; i++)
            {
                bool active = i == (int)Current;
                if (_ui.MenuButton(new Rect(330 + i * 138, 58, 132, 28), active ? "TabActive" : "Tab", ((Page)i).ToString(), 15,
                    active ? Cream : PartyHudUI.Ink)) ShowPage((Page)i);
            }
            if (_ui.MenuButton(new Rect(1022, 58, 99, 28), "Wax", "CLOSE [ESC]", 13, Cream)) SetOpen(false);

            var rows = Rows();
            if (Tuning) DrawGroups();
            else _ui.Text(new Rect(159, 110, Width, 28), About[(int)Current], 16, PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
            DrawRows(rows);
            if (Current == Page.Controls) DrawButtonTable();
            if (Current == Page.Accessibility) _ui.DrawTagExample(new Rect(159, 410, Width, 170));

            var buttons = BottomButtons();
            for (int i = 0; i < buttons.Length; i++)
            {
                var (at, label, art, press) = buttons[i];
                if (_ui.MenuButton(at, art, label, 13, Cream)) press();
                if (_keysLead && _button == i && _focus == rows.Count + (Tuning ? 1 : 0)) _ui.Outline(at, Lit, 2);
            }
            if (Tuning) _ui.Text(new Rect(757, 617, 74, 28), "Presets:", 14, PartyHudUI.InkMid, TextAnchor.MiddleRight);
            bool toast = !string.IsNullOrEmpty(_toastMessage);
            if (toast) _ui.Text(new Rect(760, 648, 361, 24), _toastMessage, 14, new Color32(31, 80, 39, 255), TextAnchor.MiddleRight);
            _ui.Text(new Rect(159, 650, toast ? 590 : Width, 22), Tuning ? Words.Pack("Active Config: {0}", Words.Raw(ConfigManager.ActiveConfigPath)) :
                "Changes save by themselves.", Tuning ? 12 : 14, new Color32(95, 65, 36, 255), TextAnchor.MiddleLeft, _ui.Italic);

            GUI.matrix = prevMatrix;
        }

        private void DrawGroups()
        {
            for (int i = 0; i < Groups.Length; i++)
            {
                bool active = i == _group;
                var at = new Rect(159 + i * 161.35f, 110, 155.3f, 28);
                if (_ui.MenuButton(at, active ? "TabActive" : "Tab", Groups[i], 14, active ? Cream : PartyHudUI.Ink))
                {
                    _group = i;
                    _scroll = Vector2.zero;
                }
                if (_keysLead && _focus == 0 && active) _ui.Outline(at, Cream, 2);
            }
        }

        private void DrawRows(List<Row> rows)
        {
            var view = ListView;
            float height = Heights(rows, rows.Count) + 10f;
            _scroll.y = ScrollBar(view, height, _scroll.y);
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0, 0, Width, height), GUIStyle.none, GUIStyle.none);
            string category = "";
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Category != category)
                {
                    category = rows[i].Category;
                    _ui.Piece("Category", new Rect(0, y + 10, Width, 27));
                    _ui.Text(new Rect(16, y + 10, 600, 27), Words.Upper(category.StartsWith(ClassGroup) ? Words.Pack("Class: {0}", category.Substring(ClassGroup.Length)) : category), 13, new Color32(238, 201, 120, 255), TextAnchor.MiddleLeft);
                    y += 42;
                }
                DrawRow(rows[i], new Rect(0, y, Width, RowHeight), _keysLead && _focus == i + (Tuning ? 1 : 0));
                y += RowHeight;
            }
            GUI.EndScrollView();
        }

        private void DrawRow(Row row, Rect at, bool focused)
        {
            bool locked = row.Locked(), active = GUI.enabled;
            if (focused || (!_keysLead && at.Contains(Event.current.mousePosition))) _ui.DrawRect(at, new Color(.45f, .29f, .11f, focused ? .22f : .12f));
            if (focused) _ui.DrawRect(new Rect(at.x, at.y, 4, at.height), Wine);
            _ui.DrawRect(new Rect(at.x, at.yMax - 1, at.width, 1), Rule);
            var tint = GUI.color;
            if (locked) GUI.color = new Color(1, 1, 1, .45f);
            GUI.enabled = active && !locked;
            if (Tuning) _ui.Text(new Rect(10, at.y, 270, at.height), row.Label, 14, PartyHudUI.Ink, TextAnchor.MiddleLeft);
            else
            {
                _ui.Text(new Rect(14, at.y + 7, 420, 25), row.Label, 19, PartyHudUI.Ink, TextAnchor.MiddleLeft);
                _ui.Text(new Rect(14, at.y + 31, 470, 20), row.Hint, 15, PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
            }

            float left = Tuning ? 289 : 500, middle = at.y + (at.height - 1) / 2, value = row.Get();
            if (row.IsSwitch)
            {
                bool on = value > .5f;
                if (_ui.MenuButton(new Rect(left, middle - 13, 87, 26), on ? "On" : "Wood", row.Options[on ? 1 : 0], 13, Cream)) row.Set(on ? 0 : 1);
            }
            else if (row.Options != null)
            {
                if (_ui.MenuButton(new Rect(left, middle - 13, 34, 26), "Arrow", "<", 15, Cream, value > row.Min)) row.Set(value - 1);
                _ui.Text(new Rect(left + 40, middle - 15, 170, 30), row.Options[Mathf.Clamp(Mathf.RoundToInt(value), 0, row.Options.Length - 1)], 17, Rubric);
                if (_ui.MenuButton(new Rect(left + 216, middle - 13, 34, 26), "Arrow", ">", 15, Cream, value < row.Max)) row.Set(value + 1);
            }
            else DrawSlider(row, new Rect(left + 2, middle - 9, 862 - left, 18), value);
            GUI.enabled = active;
            GUI.color = tint;
        }

        private void DrawSlider(Row row, Rect track, float value)
        {
            float next = GUI.HorizontalSlider(track, value, row.Min, row.Max, GUIStyle.none, _stud);
            float x = track.x + 7 + Mathf.InverseLerp(row.Min, row.Max, next) * (track.width - 14), y = track.y;
            _ui.DrawRect(new Rect(track.x, y + 6, track.width, 6), new Color(.47f, .33f, .22f, .53f));
            _ui.DrawRect(new Rect(track.x, y + 6, x - track.x, 6), Wine);
            _ui.DrawRect(new Rect(track.x, y + 5, track.width, 2), new Color(.1f, .05f, .03f, .5f));
            _ui.DrawRect(new Rect(track.x, y + 11, track.width, 1), new Color(1f, .88f, .64f, .47f));
            _ui.Piece("Stud", new Rect(x - 7, y + 2, 14, 14));
            _ui.Text(new Rect(870, y - 6, 82, 30), row.Show(next), Tuning ? 14 : 17, Rubric, TextAnchor.MiddleRight);
            if (Mathf.Abs(next - value) > .0001f) row.Set(next);
        }

        private void DrawButtonTable()
        {
            float[] left = { 173, 330, 612, 862 };
            for (int i = 0; i < Buttons.Length; i++)
            {
                float y = 224 + i * 38;
                if (i == 0) _ui.Piece("Category", new Rect(159, y + 5, Width, 27));
                else _ui.DrawRect(new Rect(159, y + 37, Width, 1), Rule);
                for (int c = 0; c < left.Length; c++)
                    _ui.Text(new Rect(left[c], y, 250, 38), Buttons[i][c], i == 0 ? 14 : 16, i == 0 ? new Color32(238, 201, 120, 255) :
                        c == 0 ? Rubric : PartyHudUI.Ink, TextAnchor.MiddleLeft);
            }
        }

        private void ShowToast(string msg)
        {
            _toastMessage = msg;
            _toastTimer = 2.5f;
        }
    }
}
