using System;
using System.Collections.Generic;
using System.Linq;
using RelicRumble.Arena;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RelicRumble.UI
{
    /// <summary>
    /// The Settings screen. Sound, Screen, Controls and Accessibility belong to the person at this PC and save by themselves.
    /// Tuning (F1) edits the rules and balance in game_config.json, live. Mouse, keyboard and gamepads all work.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public enum Page { Sound, Screen, Controls, Accessibility, Tuning }

        /// <summary>One setting. It can be a switch, a choice, a slider, or a remappable control.</summary>
        private sealed class Row
        {
            public string Category = "", Label, Hint;
            public float Min, Max = 1, Step = .05f;
            public string[] Options;
            public Func<float> Get;
            public Action<float> Set;
            public Func<float, string> Show = v => $"{Mathf.RoundToInt(v * 100)}%";
            public Func<bool> Locked = () => false;
            public BindAction? Bind;
            public bool PlaysSample;
            public bool IsBind => Bind.HasValue;
            public bool IsSwitch => Options == Switch || Options == TuningSwitch;
        }

        private const float RefWidth = 1280f, RefHeight = 720f, Width = 962f;
        private static readonly string[] Switch = { "OFF", "ON" }, TuningSwitch = { "DISABLED", "ENABLED" };
        private static readonly string[] Groups = { "All", "Match", "Movement", "Combat", "Arena", "Classes" };
        private static readonly string[] Devices = { "Gamepad", "Keyboard 1", "Keyboard 2" };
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

        public bool IsOpen { get; private set; }
        internal Page Current { get; private set; }
        internal bool CapturesInput => _listening || _bugOpen;
        internal bool IsListening => _listening;
        internal bool IsBugReportOpen => _bugOpen;

        private readonly Dictionary<Page, List<Row>> _rows = new();
        private readonly Dictionary<BindDevice, List<Row>> _controlRows = new();
        private int _group;
        private Vector2 _scroll;
        private string _toastMessage = "";
        private float _toastTimer;
        private PartyHudUI _ui;
        private GUIStyle _stud, _trackStyle, _gripStyle;
        private Texture2D _track, _grip;

        // Controls remapping state.
        private BindDevice _controlDevice = BindDevice.Keyboard1;
        private bool _listening;
        private BindDevice _listenDevice;
        private BindAction _listenAction;
        private int _listenAt = -1;

        // Report a bug modal state.
        private bool _bugOpen, _bugOpened;
        private int _bugPick, _bugOpenedAt = -1;
        private float _bugCopiedUntil;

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

            var vibrationRow = OnOff("Gamepad vibration", "Your gamepad shakes at your knockouts.", () => Mine.vibration, on => Mine.vibration = on);
            var deviceRow = new Row
            {
                Label = "Controls for", Hint = "Pick a device to view or change its buttons.", Options = Devices,
                Max = Devices.Length - 1, Step = 1, Get = () => (int)_controlDevice,
                Set = v => { _controlDevice = (BindDevice)Mathf.RoundToInt(v); _listening = false; _scroll = Vector2.zero; }
            };
            foreach (BindDevice device in Enum.GetValues(typeof(BindDevice)))
            {
                var list = new List<Row> { vibrationRow, deviceRow };
                string header = Devices[(int)device];
                foreach (var action in ControlBindings.ActionsFor(device))
                    list.Add(new Row { Category = header, Label = ControlBindings.ActionName(action), Bind = action });
                _controlRows[device] = list;
            }
            _rows[Page.Controls] = _controlRows[BindDevice.Keyboard1];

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
            Label = label, Hint = hint, Get = get, PlaysSample = sample,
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
            if (Current == Page.Controls) return _controlRows[_controlDevice];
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
            else
            {
                Mine.vibration = fresh.vibration;
                Mine.controls = fresh.controls;
                _listening = false;
            }
            Touched();
            ShowToast("Back to the defaults.");
        }

        private (Rect at, string label, bool primary, Action press)[] BottomButtons()
        {
            if (!Tuning) return new (Rect, string, bool, Action)[]
            {
                (new Rect(159, 617, 160, 28), "RESET THIS PAGE", false, ResetPage),
                (new Rect(921, 617, 200, 28), "REPORT A BUG", false, OpenBugReport)
            };
            void Preset(string label, string key)
            {
                ConfigManager.ApplyPreset(key);
                ShowToast(Words.Pack("Applied {0} preset!", label));
            }
            return new (Rect, string, bool, Action)[]
            {
                (new Rect(159, 617, 138, 28), "SAVE CONFIG", true, () => { ConfigManager.Save(); ShowToast("Saved to game_config.json!"); }),
                (new Rect(305, 617, 160, 28), "RELOAD FROM DISK", false, () => { ConfigManager.Load(); ShowToast("Reloaded game_config.json!"); }),
                (new Rect(473, 617, 132, 28), "REBUILD ARENA", false, () =>
                {
                    ArenaBuilder.Instance?.BuildArena(Mathf.Max(1, MatchManager.Instance != null ? MatchManager.Instance.RoundNumber : 1));
                    ShowToast("Rebuilt arena!");
                }),
                (new Rect(613, 617, 136, 28), "RESET DEFAULTS", false, () => { ConfigManager.ResetToDefaults(true); ShowToast("Reset to defaults!"); }),
                (new Rect(836, 617, 77, 28), "Balanced", false, () => Preset("Balanced", "Default")),
                (new Rect(919, 617, 97, 28), "Hyper Chaos", false, () => Preset("Hyper Chaos", "HyperChaos")),
                (new Rect(1022, 617, 99, 28), "Tactical Duel", false, () => Preset("Tactical Duel", "TacticalDuel"))
            };
        }

        // ---- Opening, closing and saving ----

        public void SetOpen(bool open, Page page = Page.Sound)
        {
            if (open != IsOpen) SoundFX.Menu(open ? MenuCue.Confirm : MenuCue.Back);
            if (open)
            {
                ShowPage(page);
                _openedAt = Time.frameCount;
                // Windows can switch the window behind the game's back.
                if (!Application.isEditor) Mine.fullscreen = Screen.fullScreen;
            }
            else
            {
                _listening = false;
                _bugOpen = false;
                if (_saveIn >= 0) SaveMine();
            }
            IsOpen = open;
            // A guest's fight goes on.
            MatchManager.Instance?.SetTuningMenuOpen(open && !IsGuest);
        }

        private void ShowPage(Page page)
        {
            Current = (Page)Mathf.Clamp((int)page, 0, PageCount - 1);
            _scroll = Vector2.zero;
            _toastMessage = "";
            _listening = false;
            _bugOpen = false;
            _button = 0;
            _focus = Tuning ? 1 : 0;
        }

        internal void OpenBugReport()
        {
            _listening = false;
            _bugOpen = true;
            _bugOpened = false;
            _bugPick = 0;
            _bugOpenedAt = Time.frameCount;
        }

        private void StartListening(BindDevice device, BindAction action)
        {
            _listening = true;
            _listenDevice = device;
            _listenAction = action;
            _listenAt = Time.frameCount;
            _toastMessage = "";
        }

        private void ApplyBind(BindDevice device, BindAction action, string code)
        {
            _listening = false;
            if (Mine.controls.TrySet(device, action, code)) { SoundFX.Menu(MenuCue.Confirm); Touched(); return; }
            ShowToast(device == BindDevice.Gamepad ? "That button is already used." : "That key is already used.", true);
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
            if (_listening) { ReadListening(); return; }
            if (_bugOpen) { ReadBugReport(); return; }

            var input = MenuInput.Read();
            if (input.Back) { SetOpen(false); return; }
            if (input.Page != 0)
            {
                SoundFX.Menu(MenuCue.Move);
                ShowPage((Page)(((int)Current + input.Page + PageCount) % PageCount));
            }
            int x = MenuInput.Repeat(input.X, input.HeldX, ref _waitX), y = MenuInput.Repeat(input.Y, input.HeldY, ref _waitY);
            if (x == 0 && y == 0 && !input.Confirm) return;
            _keysLead = true;

            var rows = Rows();
            int first = Tuning ? 1 : 0, last = first + rows.Count;
            if (y != 0)
            {
                MenuInput.Move(ref _focus, Mathf.Clamp(_focus - y, 0, last + 1));
                ScrollToFocus(rows, first);
                return;
            }
            if (_focus < first)
            {
                if (x == 0) return;
                MenuInput.Move(ref _group, (_group + x + Groups.Length) % Groups.Length);
                _scroll = Vector2.zero;
            }
            else if (_focus == last)
            {
                var buttons = BottomButtons();
                MenuInput.Move(ref _button, Mathf.Clamp(_button + x, 0, buttons.Length - 1));
                if (input.Confirm) { SoundFX.Menu(MenuCue.Confirm); buttons[_button].press(); }
            }
            else
            {
                var row = rows[_focus - first];
                if (row.Locked()) return;
                if (row.IsBind)
                {
                    if (input.Confirm) { SoundFX.Menu(MenuCue.Confirm); StartListening(_controlDevice, row.Bind.Value); }
                    return;
                }
                float now = row.Get();
                if (row.IsSwitch) row.Set(1 - now);
                else if (x != 0) row.Set(Mathf.Clamp(now + x * row.Step, row.Min, row.Max));
                else if (row.Options != null) row.Set(now >= row.Max ? row.Min : now + 1);
                if (!row.PlaysSample && row.Get() != now)
                    SoundFX.Menu(MenuCue.Move, pressed: input.X != 0 || input.Confirm);
            }
        }

        private void ReadListening()
        {
            if (Time.frameCount == _listenAt) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { SoundFX.Menu(MenuCue.Back); _listening = false; return; }
            foreach (var pad in Gamepad.all)
                if (pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame) { SoundFX.Menu(MenuCue.Back); _listening = false; return; }

            if (_listenDevice == BindDevice.Gamepad)
            {
                foreach (var pad in Gamepad.all)
                    foreach (var button in ControlBindings.PadButtons)
                        if (pad[button].wasPressedThisFrame) { ApplyBind(BindDevice.Gamepad, _listenAction, button.ToString()); return; }
                return;
            }

            if (kb != null)
            {
                foreach (var k in kb.allKeys)
                {
                    if (!k.wasPressedThisFrame) continue;
                    if (ControlBindings.IsReservedKey(k.keyCode))
                    {
                        _listening = false;
                        ShowToast("That key can't be used.", true);
                        return;
                    }
                    ApplyBind(_listenDevice, _listenAction, k.keyCode.ToString());
                    return;
                }
            }
            if (_listenDevice == BindDevice.Keyboard1 && Mouse.current != null)
            {
                var mouse = Mouse.current;
                if (mouse.leftButton.wasPressedThisFrame) ApplyBind(BindDevice.Keyboard1, _listenAction, ControlBindings.MouseLeft);
                else if (mouse.rightButton.wasPressedThisFrame) ApplyBind(BindDevice.Keyboard1, _listenAction, ControlBindings.MouseRight);
                else if (mouse.middleButton.wasPressedThisFrame) ApplyBind(BindDevice.Keyboard1, _listenAction, ControlBindings.MouseMiddle);
            }
        }

        private void ReadBugReport()
        {
            if (Time.frameCount == _bugOpenedAt) return;
            var input = MenuInput.Read();
            if (input.Back) { SoundFX.Menu(MenuCue.Back); _bugOpen = false; return; }
            if (input.X != 0) MenuInput.Move(ref _bugPick, Mathf.Clamp(_bugPick + input.X, 0, 2));
            if (input.Confirm) { SoundFX.Menu(_bugPick == 2 ? MenuCue.Back : MenuCue.Confirm); ChooseBugAction(_bugPick); }
        }

        private void ChooseBugAction(int pick)
        {
            if (pick == 0)
            {
                BugReport.OpenReport();
                _bugOpened = true;
            }
            else if (pick == 1)
            {
                GUIUtility.systemCopyBuffer = BugReport.Email;
                _bugCopiedUntil = Time.unscaledTime + 1.6f;
            }
            else _bugOpen = false;
        }

        private void ScrollToFocus(List<Row> rows, int first)
        {
            int at = _focus - first;
            if (at <= 0) { _scroll.y = 0; return; }
            if (at >= rows.Count) return;
            float y = Heights(rows, at), height = RowHeight(rows[at]);
            _scroll.y = Mathf.Max(0, Mathf.Clamp(_scroll.y, y + height + 8 - ListView.height, y - 50));
        }

        // ---- Drawing ----

        private Rect ListView => new(159, 147, 978, 457);
        private float RowHeight(Row row) => Tuning ? 33f : row.IsBind ? 33f : 58f;

        /// <summary>How far down a row starts, category headers included.</summary>
        private float Heights(List<Row> rows, int count)
        {
            float y = 0;
            for (int i = 0; i <= count && i < rows.Count; i++)
            {
                if (rows[i].Category != (i == 0 ? "" : rows[i - 1].Category)) y += 42;
                if (i < count) y += RowHeight(rows[i]);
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

        private bool _toastError;

        private void OnGUI()
        {
            if (!IsOpen) return;
            if (_ui == null) _ui = GetComponent<PartyHudUI>();
            if (_ui == null) return;
            _ui.PrepareHud();
            PrepareStyles();
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));
            _ui.TrackMenuPointer();
            if ((Event.current.mousePosition - _mouse).magnitude > 1) _keysLead = false;
            _mouse = Event.current.mousePosition;

            bool prevEnabled = GUI.enabled;
            GUI.enabled = !_bugOpen && !_listening;

            _ui.MenuPage();
            _ui.Text(new Rect(159, 47, 160, 50), "Settings", 35, PartyHudUI.BlueInk, TextAnchor.MiddleLeft, _ui.Grenze);
            for (int i = 0; i < PageCount; i++)
            {
                bool active = i == (int)Current;
                if (_ui.WoodButton(new Rect(330 + i * 138, 58, 132, 28), ((Page)i).ToString(), 15, active, cue: MenuCue.Move)) ShowPage((Page)i);
            }
            if (_ui.WoodButton(new Rect(1022, 58, 99, 28), "CLOSE [ESC]", 13, cue: MenuCue.Back)) SetOpen(false);

            var rows = Rows();
            if (Tuning) DrawGroups();
            else _ui.Text(new Rect(159, 110, Width, 28), About[(int)Current], 16, PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
            DrawRows(rows);
            if (Current == Page.Accessibility) _ui.DrawTagExample(new Rect(159, 410, Width, 170));

            var buttons = BottomButtons();
            for (int i = 0; i < buttons.Length; i++)
            {
                var (at, label, primary, press) = buttons[i];
                if (_ui.WoodButton(at, label, 13, primary)) press();
                if (_keysLead && _button == i && _focus == rows.Count + (Tuning ? 1 : 0)) _ui.Outline(at, Lit, 2);
            }
            if (Tuning) _ui.Text(new Rect(757, 617, 74, 28), "Presets:", 14, PartyHudUI.InkMid, TextAnchor.MiddleRight);
            bool toast = !string.IsNullOrEmpty(_toastMessage);
            if (toast) _ui.Text(new Rect(760, 648, 361, 24), _toastMessage, 14,
                _toastError ? Rubric : new Color32(31, 80, 39, 255), TextAnchor.MiddleRight);
            _ui.Text(new Rect(159, 650, toast ? 590 : Width, 22), Tuning ? Words.Pack("Active Config: {0}", Words.Raw(ConfigManager.ActiveConfigPath)) :
                "Changes save by themselves.", Tuning ? 12 : 14, new Color32(95, 65, 36, 255), TextAnchor.MiddleLeft, _ui.Italic);

            GUI.enabled = prevEnabled;
            if (_bugOpen) DrawBugReport();

            GUI.matrix = prevMatrix;
        }

        private void DrawGroups()
        {
            for (int i = 0; i < Groups.Length; i++)
            {
                bool active = i == _group;
                var at = new Rect(159 + i * 161.35f, 110, 155.3f, 28);
                if (_ui.WoodButton(at, Groups[i], 14, active, cue: MenuCue.Move))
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
            float extra = Current == Page.Controls ? 28f : 10f;
            float height = Heights(rows, rows.Count) + extra;
            float beforeScroll = _scroll.y;
            bool overList = view.Contains(Event.current.mousePosition);
            _scroll.y = ScrollBar(view, height, _scroll.y);
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0, 0, Width, height), GUIStyle.none, GUIStyle.none);
            string category = "";
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Category != category)
                {
                    category = rows[i].Category;
                    _ui.DrawRect(new Rect(0, y + 10, Width, 27), PartyHudUI.BlueInk);
                    if (Current == Page.Controls)
                    {
                        _ui.Text(new Rect(16, y + 10, 470, 27), Words.Upper("Action"), 13, new Color32(238, 201, 120, 255), TextAnchor.MiddleLeft);
                        _ui.Text(new Rect(500, y + 10, 250, 27), Words.Upper(_controlDevice == BindDevice.Gamepad ? "Button" : "Key"), 13, new Color32(238, 201, 120, 255));
                    }
                    else
                    {
                        _ui.Text(new Rect(16, y + 10, 600, 27), Words.Upper(category.StartsWith(ClassGroup) ? Words.Pack("Class: {0}", category.Substring(ClassGroup.Length)) : category), 13, new Color32(238, 201, 120, 255), TextAnchor.MiddleLeft);
                    }
                    y += 42;
                }
                float rowHeight = RowHeight(rows[i]);
                if (overList && !rows[i].Locked()) _ui.HoverCue(new Rect(0, y, Width, rowHeight));
                bool focused = _keysLead && _focus == i + (Tuning ? 1 : 0);
                if (rows[i].IsBind) DrawBindRow(rows[i], new Rect(0, y, Width, rowHeight), focused);
                else DrawRow(rows[i], new Rect(0, y, Width, rowHeight), focused);
                y += rowHeight;
            }
            if (Current == Page.Controls)
                _ui.Text(new Rect(14, y + 5, Width - 28, 22), FixedControlsNote(), 14, PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
            GUI.EndScrollView();
            if (_scroll.y != beforeScroll && GUI.enabled) SoundFX.Menu(MenuCue.Move);
        }

        private string FixedControlsNote() => _controlDevice switch
        {
            BindDevice.Gamepad => Words.Pack("Move: {0}  •  Aim: {1}  •  Pause: {2}  •  Settings: {3}",
                "Left stick or D-pad", "Right stick", "Start", "Select"),
            BindDevice.Keyboard1 => Words.Pack("Aim: {0}  •  Pause: {1}  •  Settings: {2}",
                "Mouse", "Esc", "F1 or Tab"),
            _ => Words.Pack("Aim: {0}  •  Pause: {1}  •  Settings: {2}",
                "Where you walk", "Esc", "F1 or Tab")
        };

        private string AltBindHint(BindDevice device, BindAction action)
        {
            var b = Mine.controls;
            string code = b.Get(device, action);
            if (device == BindDevice.Keyboard1)
            {
                if (action == BindAction.Attack && code == ControlBindings.MouseLeft && !b.UsesKeyboard("J"))
                    return Words.Pack("or {0}", Words.Raw("J"));
                if (action == BindAction.Ability && code == "E" && !b.UsesKeyboard(ControlBindings.MouseRight))
                    return Words.Pack("or {0}", "Right click");
            }
            else if (device == BindDevice.Gamepad)
            {
                if (action == BindAction.Ability && code == "North" && !b.UsesPad("RightTrigger"))
                    return Words.Pack("or {0}", Words.Raw("RB / RT"));
            }
            return "";
        }

        private void DrawBindRow(Row row, Rect at, bool focused)
        {
            var action = row.Bind.Value;
            bool waiting = _listening && _listenDevice == _controlDevice && _listenAction == action;
            if (waiting || focused || (!_keysLead && !_listening && at.Contains(Event.current.mousePosition)))
                _ui.DrawRect(at, new Color(.45f, .29f, .11f, waiting || focused ? .22f : .12f));
            if (waiting || focused) _ui.DrawRect(new Rect(at.x, at.y, 4, at.height), Wine);
            _ui.DrawRect(new Rect(at.x, at.yMax - 1, at.width, 1), Rule);

            _ui.Text(new Rect(14, at.y, 470, at.height), row.Label, 16, PartyHudUI.Ink, TextAnchor.MiddleLeft);

            var buttonRect = new Rect(500, at.y + 3.5f, 250, 26);
            string label = waiting
                ? (_controlDevice == BindDevice.Gamepad ? "Press a button..." : "Press a key...")
                : ControlBindings.ButtonLabel(Mine.controls.Get(_controlDevice, action));

            bool prevEnabled = GUI.enabled;
            if (waiting) GUI.enabled = true;
            if (_ui.WoodButton(buttonRect, label, 14, waiting) && !_listening)
                StartListening(_controlDevice, action);
            if (waiting) _ui.Outline(buttonRect, Lit, 2);
            GUI.enabled = prevEnabled;

            string note = waiting
                ? (_controlDevice == BindDevice.Gamepad ? "Start to cancel" : "Esc to cancel")
                : AltBindHint(_controlDevice, action);
            if (!string.IsNullOrEmpty(note))
                _ui.Text(new Rect(762, at.y, 194, at.height), note, 13, waiting ? Rubric : PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
        }

        private void DrawRow(Row row, Rect at, bool focused)
        {
            bool locked = row.Locked(), active = GUI.enabled;
            if (focused || (!_keysLead && active && at.Contains(Event.current.mousePosition))) _ui.DrawRect(at, new Color(.45f, .29f, .11f, focused ? .22f : .12f));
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
                if (_ui.WoodButton(new Rect(left, middle - 13, 87, 26), row.Options[on ? 1 : 0], 13, on, cue: MenuCue.Move)) row.Set(on ? 0 : 1);
            }
            else if (row.Options != null)
            {
                if (_ui.WoodButton(new Rect(left, middle - 13, 34, 26), "<", 15, enabled: value > row.Min, cue: MenuCue.Move)) row.Set(value - 1);
                _ui.Text(new Rect(left + 40, middle - 15, 170, 30), row.Options[Mathf.Clamp(Mathf.RoundToInt(value), 0, row.Options.Length - 1)], 17, Rubric);
                if (_ui.WoodButton(new Rect(left + 216, middle - 13, 34, 26), ">", 15, enabled: value < row.Max, cue: MenuCue.Move)) row.Set(value + 1);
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
            if (Mathf.Abs(next - value) > .0001f)
            {
                row.Set(next);
                if (!row.PlaysSample && row.Get() != value) SoundFX.Menu(MenuCue.Move);
            }
        }

        private void DrawBugReport()
        {
            _ui.Chronicle(new Rect(0, 0, RefWidth, RefHeight), 236, 196);
            _ui.Text(new Rect(290, 152, 700, 46), "Report a bug", 42, PartyHudUI.BlueInk, TextAnchor.MiddleLeft, _ui.Grenze);
            _ui.DrawRect(new Rect(290, 206, 700, 1), new Color(.37f, .23f, .09f, .48f));

            _ui.Text(new Rect(290, 218, 700, 78),
                "Nothing is sent by itself. This opens a draft email with your game version, Windows version, graphics card and language, and opens the log folder.",
                18, PartyHudUI.Ink, TextAnchor.UpperLeft, wrap: true);

            var warn = new Rect(290, 304, 700, 56);
            _ui.DrawRect(warn, new Color(.525f, .12f, .086f, .12f));
            _ui.Outline(warn, new Color(.525f, .12f, .086f, .42f));
            _ui.Text(new Rect(306, 308, 668, 48),
                "The log file can contain your Windows user name. Attach it only if you want to.",
                16, Rubric, TextAnchor.MiddleLeft, wrap: true);

            _ui.Text(new Rect(290, 374, 360, 30), "If no mail app opens, write to:", 16, PartyHudUI.InkMid, TextAnchor.MiddleLeft, _ui.Italic);
            _ui.Text(new Rect(654, 374, 336, 30), Words.Raw(BugReport.Email), 18, Rubric, TextAnchor.MiddleRight);

            string folder = BugReport.LogFolder();
            _ui.Text(new Rect(290, 412, 700, 38), Words.Pack("Log folder: {0}", Words.Raw(folder)), 13, PartyHudUI.InkMid, TextAnchor.UpperLeft, wrap: true);

            if (_bugOpened)
                _ui.Text(new Rect(290, 458, 700, 26), "Opened your email app and log folder.", 15, new Color32(31, 80, 39, 255), TextAnchor.MiddleLeft);

            bool copied = Time.unscaledTime < _bugCopiedUntil;
            var actions = new[]
            {
                (new Rect(290, 506, 250, 44), "Open email & logs", true),
                (new Rect(556, 506, 210, 44), copied ? "COPIED!" : "Copy email", false),
                (new Rect(782, 506, 208, 44), "Back", false)
            };
            for (int i = 0; i < actions.Length; i++)
            {
                var (at, label, accent) = actions[i];
                if (_ui.ActionButton(at, label, accent, i == 2 ? MenuCue.Back : MenuCue.Confirm)) ChooseBugAction(i);
                if (_bugPick == i) _ui.Outline(at, Lit, 2);
            }
        }

        private void ShowToast(string msg, bool error = false)
        {
            _toastMessage = msg;
            _toastError = error;
            _toastTimer = 2.5f;
        }
    }
}
