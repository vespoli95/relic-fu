using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using RelicFu.Net;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.UI
{
    /// <summary>
    /// Resolution-independent (720p Switch handheld & 1080p docked/desktop) UI for:
    /// - 8-Slot Couch Party Class Selection Lobby with FFA/Teams, Arena Picker & Shrine Toggle
    /// - Live Round HUD (score pips, active Relic Blessing badge, ability & dash bars, kill feed)
    /// - Match Victory overlay with Party Awards & instant rematch
    /// </summary>
    public class PartyHudUI : MonoBehaviour
    {
        private const float RefWidth = 1280f;
        private const float RefHeight = 720f;

        private ConfigSliderDrawer _sliderDrawer;
        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerBannerStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _accentButtonStyle;
        private GUIStyle _codexBodyStyle;
        private GUIStyle _codexSubStyle;
        private bool _stylesReady;
        private int _focusedSlotIndex;
        private readonly Texture2D[] _cards = new Texture2D[8];
        private Texture2D _citadel;
        private bool _model, _pickingArena;
        private Texture2D[] _previews;
        private static readonly Color Ink = new(.088f, .059f, .061f, .96f);
        private static readonly Color Gold = new(.93f, .73f, .35f);

        private void Awake()
        {
            _sliderDrawer = GetComponent<ConfigSliderDrawer>();
            _citadel = Resources.Load<Texture2D>("Media/citadel");
            foreach (var c in ClassCatalog.All)
                _cards[(int)c.Id] = Resources.Load<Texture2D>("Media/" + c.Id.ToString().ToLowerInvariant());
        }

        private void Update()
        {
#if UNITY_STANDALONE
            if (WasFullscreenTogglePressed())
            {
                ToggleFullscreen();
            }
#endif
            if (MatchManager.Instance == null) return;

            if (MatchManager.Instance.State != MatchState.Lobby) _pickingArena = false;
            if (_pickingArena)
            {
                if (WasEscapePressed()) _pickingArena = false;
                return;
            }
            if (MatchManager.Instance.State == MatchState.Lobby && PhoneRoom.Instance != null && PhoneRoom.Instance.Visible)
            {
                if (WasEscapePressed()) PhoneRoom.Instance.Visible = false;
                return;
            }
            if (HumanInputSource.WasMenuTogglePressed())
            {
                if (_sliderDrawer != null) _sliderDrawer.Toggle();
            }

            if (_sliderDrawer != null && _sliderDrawer.IsOpen)
            {
                if (WasEscapePressed()) _sliderDrawer.SetOpen(false);
                return;
            }

            var mm = MatchManager.Instance;
#if ENABLE_INPUT_SYSTEM
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                var pad = Gamepad.all[i];
                if (mm.State != MatchState.Lobby)
                {
                    if (pad.startButton.wasPressedThisFrame) mm.Pause(!mm.IsPaused);
                    continue;
                }
                var slot = mm.Slots.Find(s => s.Pad == i);
                if (slot == null)
                {
                    if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) mm.JoinPad(i);
                    continue;
                }
                if (pad.dpad.left.wasPressedThisFrame) mm.CycleSlotClass(slot.SlotIndex, -1);
                if (pad.dpad.right.wasPressedThisFrame) mm.CycleSlotClass(slot.SlotIndex, 1);
                if (pad.buttonWest.wasPressedThisFrame) mm.ToggleSlotTeam(slot.SlotIndex);
                if (pad.buttonEast.wasPressedThisFrame) mm.Remove(slot);
                if (pad.startButton.wasPressedThisFrame) mm.StartFromLobby();
            }
#endif
            if (mm.State == MatchState.Lobby)
            {
                HandleLobbyShortcuts();
            }
            else if (MatchManager.Instance.State == MatchState.MatchOver)
            {
                if (WasEscapePressed()) mm.ReturnToLobby();
                else if (WasConfirmPressed()) mm.StartNewMatch();
            }
            else
            {
                if (WasEscapePressed()) mm.Pause(!mm.IsPaused);
            }
        }

        private void HandleLobbyShortcuts()
        {
            var slots = MatchManager.Instance.Slots;
            int targetSlot = (_focusedSlotIndex >= 0 && _focusedSlotIndex < slots.Count && slots[_focusedSlotIndex].IsJoined) ? _focusedSlotIndex : 0;
            if (WasLeftPressed()) MatchManager.Instance.CycleSlotClass(targetSlot, -1);
            if (WasRightPressed()) MatchManager.Instance.CycleSlotClass(targetSlot, 1);
            if (WasConfirmPressed()) MatchManager.Instance.StartFromLobby();
        }

        private bool WasLeftPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame);
            return kb;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow);
#endif
        }

        private bool WasRightPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame);
            return kb;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.D) || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow);
#endif
        }

        private bool WasConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
            bool pad = MatchManager.Instance.State == MatchState.MatchOver && Gamepad.all.Count > 0 && Gamepad.all[0].buttonSouth.wasPressedThisFrame;
            return kb || pad;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.Space);
#endif
        }

        private bool WasEscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.Escape);
#endif
        }

#if UNITY_STANDALONE
        private static void ToggleFullscreen()
        {
            if (Screen.fullScreen)
            {
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            }
            else
            {
                int w = Display.main != null ? Display.main.systemWidth : Screen.currentResolution.width;
                int h = Display.main != null ? Display.main.systemHeight : Screen.currentResolution.height;
                Screen.SetResolution(Mathf.Max(1280, w), Mathf.Max(720, h), FullScreenMode.FullScreenWindow);
            }
        }

        private static bool WasFullscreenTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.F11);
#endif
        }
#endif

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _whiteTex = new Texture2D(1, 1);
            _whiteTex.SetPixel(0, 0, Color.white);
            _whiteTex.Apply();

            Font font = VisualFactory.GetDefaultFont();

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 40,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _titleStyle.normal.textColor = new Color(1f, 0.86f, 0.42f);

            _subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter
            };
            _subtitleStyle.normal.textColor = new Color(0.84f, 0.87f, 0.94f);

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _headerStyle.normal.textColor = Color.white;

            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 12,
                wordWrap = true,
                alignment = TextAnchor.UpperCenter
            };
            _bodyStyle.normal.textColor = new Color(0.88f, 0.90f, 0.94f);

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 11,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            _smallStyle.normal.textColor = new Color(0.80f, 0.84f, 0.92f);

            _centerBannerStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _centerBannerStyle.normal.textColor = new Color(1f, 0.92f, 0.55f);

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };

            _accentButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 19,
                fontStyle = FontStyle.Bold
            };
            _accentButtonStyle.normal.textColor = new Color(1f, 0.95f, 0.72f);

            _codexSubStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _codexSubStyle.normal.textColor = Color.white;

            _codexBodyStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            _codexBodyStyle.normal.textColor = new Color(0.90f, 0.92f, 0.97f);
        }

        private void OnGUI()
        {
            if (MatchManager.Instance == null || (_sliderDrawer != null && _sliderDrawer.IsOpen)) return;
            EnsureStyles();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

            switch (MatchManager.Instance.State)
            {
                case MatchState.Lobby:
                    DrawLobby();
                    break;
                case MatchState.Standings:
                case MatchState.MatchOver:
                    DrawMatchOverOverlay();
                    break;
                default:
                    DrawInMatchHud();
                    break;
            }

            if (MatchManager.Instance.IsPaused) DrawPause();
            GUI.matrix = prevMatrix;
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }

        private void DrawLobby()
        {
            var mm = MatchManager.Instance;
            var cfg = ConfigManager.Current;
            var room = PhoneRoom.Instance;
            GUI.DrawTexture(new Rect(0, 0, RefWidth, RefHeight), _citadel, ScaleMode.ScaleAndCrop);
            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(.06f,.035f,.028f,.65f));
            if (_pickingArena)
            {
                DrawArenaPicker();
                return;
            }
            if (room != null && room.Visible)
            {
                DrawRoom(room);
                return;
            }

            var slots = mm.Slots;
            var focus = slots[_focusedSlotIndex];
            if (!focus.IsJoined)
            {
                focus = slots.Find(s => s.IsJoined) ?? slots[0];
                _focusedSlotIndex = focus.SlotIndex;
            }
            var hero = ClassCatalog.Get(focus.SelectedClass);
            var tuning = hero.Tuning;
            GUI.Label(new Rect(14, 6, 208, 60), "RELIC FU", _titleStyle);
            if (GUI.Button(new Rect(240, 19, 138, 36), cfg.match.teamMode ? "Sun vs Moon" : "Free for all", _buttonStyle))
            {
                cfg.match.teamMode = !cfg.match.teamMode;
                ConfigManager.NotifyLiveEdit();
            }
            if (GUI.Button(new Rect(388, 19, 215, 36), cfg.arena.arenaPreset == 0 ? "Rotate all arenas" :
                ArenaBuilder.GetThemeName(cfg.arena.arenaPreset), _buttonStyle))
            {
                _pickingArena = true;
            }
            if (GUI.Button(new Rect(613, 19, 107, 36), cfg.match.enableRelicShrines ? "Shrines on" : "Shrines off", _buttonStyle))
            {
                cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
                ConfigManager.NotifyLiveEdit();
            }
            if (GUI.Button(new Rect(730, 19, 130, 36), $"First to {cfg.match.pointsToWin} wins", _buttonStyle))
            {
                cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 1 : cfg.match.pointsToWin + 1;
                ConfigManager.NotifyLiveEdit();
            }
            if (GUI.Button(new Rect(870, 19, 105, 36), "Tuning  F1", _buttonStyle)) _sliderDrawer?.Toggle();
#if UNITY_STANDALONE
            if (GUI.Button(new Rect(985, 19, 150, 36), Screen.fullScreen ? "Windowed" : "Fullscreen", _buttonStyle)) ToggleFullscreen();
            if (GUI.Button(new Rect(1145, 19, 110, 36), "Quit", _buttonStyle)) Application.Quit();
#endif
            DrawRect(new Rect(24, 72, 1232, 2), Gold);
            DrawRect(new Rect(24, 88, 765, 522), Ink);
            GUI.Label(new Rect(48, 96, 714, 32), focus.IsJoined ? $"Choose a fighter for {focus.Name}" : "Choose your fighter", _headerStyle);
            for (int i = 0; i < ClassCatalog.All.Count; i++)
            {
                var def = ClassCatalog.GetByIndex(i);
                var card = new Rect(41 + (i % 4) * 112, 143 + (i / 4) * 187, 103, 176);
                bool selected = def == hero;
                DrawRect(new Rect(card.x - 2, card.y - 2, 107, 180), selected ? Gold : new Color(.34f,.25f,.16f));
                GUI.DrawTexture(card, _cards[(int)def.Id], ScaleMode.ScaleAndCrop);
                DrawRect(new Rect(card.x, card.yMax - 27, 103, 27), Ink);
                GUI.Label(new Rect(card.x, card.yMax - 26, 103, 26), def.Tuning.displayName.ToUpper(), _smallStyle);
                if (GUI.Button(card, "", GUIStyle.none))
                {
                    if (!focus.IsJoined) mm.ToggleSlotMode(focus.SlotIndex);
                    mm.SetSlotClass(focus.SlotIndex, def.Id);
                }
            }
            var portrait = new Rect(502, 141, 268, 367);
            if (ClassPortraitStudio.Instance != null) ClassPortraitStudio.Instance.Preview = _model ? hero.Id : (ClassId?)null;
            Texture model = ClassPortraitStudio.Instance?.GetPortrait(hero.Id);
            GUI.DrawTexture(portrait, _model && model != null ? model : _cards[(int)hero.Id], _model ? ScaleMode.ScaleToFit : ScaleMode.ScaleAndCrop);
            if (GUI.Button(new Rect(702, 148, 61, 27), _model ? "Art" : "3D", _buttonStyle)) _model = !_model;
            DrawRect(new Rect(502, 448, 268, 60), Ink);
            GUI.Label(new Rect(507, 450, 258, 30), tuning.displayName, _headerStyle);
            GUI.Label(new Rect(507, 478, 258, 22), tuning.title + "  •  " + tuning.weaponName, _smallStyle);
            DrawRect(new Rect(42, 521, 730, 1), hero.AccentColor);
            GUI.Label(new Rect(44, 528, 323, 23), hero.BasicAttackName, _codexSubStyle);
            GUI.Label(new Rect(44, 554, 320, 52), hero.BasicAttackSummary, _codexBodyStyle);
            GUI.Label(new Rect(380, 528, 390, 23), $"{tuning.abilityName}   •   {tuning.abilityCooldown:0.#}s", _codexSubStyle);
            GUI.Label(new Rect(380, 554, 392, 52), tuning.abilityDescription, _codexBodyStyle);

            DrawRect(new Rect(805, 88, 451, 522), Ink);
            int joined = slots.FindAll(s => s.IsJoined).Count;
            GUI.Label(new Rect(818, 96, 425, 32), $"Party   •   {joined} / {slots.Count}", _headerStyle);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                float y = 139 + i * 58;
                if (!s.IsJoined)
                {
                    if (GUI.Button(new Rect(820, y, 420, 49), i == 0 ? "+   Join with keyboard and mouse" : $"+   Add bot   •   Slot {i + 1}", _buttonStyle))
                    {
                        mm.ToggleSlotMode(i);
                        _focusedSlotIndex = i;
                    }
                    continue;
                }
                var def = ClassCatalog.Get(s.SelectedClass);
                DrawRect(new Rect(820, y, 420, 49), s == focus ? new Color(.34f,.21f,.115f) : new Color(.17f,.12f,.11f));
                DrawRect(new Rect(820, y, 4, 49), def.AccentColor);
                GUI.DrawTexture(new Rect(829, y + 3, 37, 43), _cards[(int)def.Id], ScaleMode.ScaleAndCrop);
                string tag = s.Phone == null ? "" : !s.Phone.Connected ? " • Away" : s.Phone.Ready ? " • Ready" : " • Phone";
                GUI.Label(new Rect(870, y + 1, 153, 23), s.Name + tag, _smallStyle);
                GUI.Label(new Rect(870, y + 22, 153, 23), def.Tuning.displayName, _subtitleStyle);
                if (GUI.Button(new Rect(825, y, 198, 49), "", GUIStyle.none)) _focusedSlotIndex = i;
                if (GUI.Button(new Rect(1028, y + 9, 32, 31), "<", _buttonStyle)) mm.CycleSlotClass(i, -1);
                if (GUI.Button(new Rect(1063, y + 9, 32, 31), ">", _buttonStyle)) mm.CycleSlotClass(i, 1);
                if (cfg.match.teamMode && GUI.Button(new Rect(1100, y + 9, 56, 31), s.TeamIndex == 0 ? "Sun" : "Moon", _buttonStyle)) mm.ToggleSlotTeam(i);
                if (GUI.Button(new Rect(1162, y + 9, 73, 31), s.IsBot && i == 1 ? "Keys 2" : "Remove", _buttonStyle)) mm.ToggleSlotMode(i);
            }
            DrawRect(new Rect(24, 625, 1232, 2), Gold);
            GUI.Label(new Rect(26, 642, 585, 25), "WASD move    •    Mouse aim    •    Left click attack    •    Right click ability    •    Space jump    •    Shift dash", _smallStyle);
            GUI.Label(new Rect(26, 670, 585, 23), "Press A on a gamepad to join   •   D-pad to choose   •   Start to fight   •   Esc to pause", _smallStyle);
            if (room != null && GUI.Button(new Rect(623, 643, 288, 53), room.Room == null ? "Join by phone" : $"Phone room   {room.Room}", _accentButtonStyle)) room.Open();
            string label = mm.AutoStart > 0 ? $"Starting in {Mathf.CeilToInt(mm.AutoStart)}" : joined < 2 ? "Quick match  ·  Enter" :
                mm.CanStart() ? "Start match  ·  Enter" : "Check teams or phones";
            if (GUI.Button(new Rect(926, 643, 330, 53), label, _accentButtonStyle))
            {
                mm.StartFromLobby();
            }
        }

        private void DrawArenaPicker()
        {
            if (_previews == null)
            {
                _previews = new Texture2D[ArenaThemeBlueprints.Count];
                for (int i = 0; i < _previews.Length; i++) _previews[i] = Resources.Load<Texture2D>("Media/" + (i + 1));
            }
            GUI.Label(new Rect(34, 19, 580, 56), "Choose an arena", _titleStyle);
            if (GUI.Button(new Rect(800, 26, 260, 44), "Rotate all arenas", _accentButtonStyle)) SelectArena(0);
            if (GUI.Button(new Rect(1075, 26, 168, 44), "Back", _buttonStyle)) _pickingArena = false;
            for (int i = 0; i < _previews.Length; i++)
            {
                var bp = ArenaThemeBlueprints.Get(i + 1);
                var rect = new Rect(36 + i % 5 * 244, 96 + i / 5 * 294, 231, 274);
                bool selected = bp.Id == ConfigManager.Current.arena.arenaPreset;
                DrawRect(rect, selected ? Gold : Ink);
                DrawRect(new Rect(rect.x + 3, rect.y + 3, 225, 268), Ink);
                GUI.DrawTexture(new Rect(rect.x + 5, rect.y + 5, 221, 124), _previews[i]);
                DrawRect(new Rect(rect.x + 5, rect.y + 129, 221, 3), bp.RuneColor);
                GUI.Label(new Rect(rect.x + 5, rect.y + 144, 221, 26), bp.Name, _headerStyle);
                GUI.Label(new Rect(rect.x + 5, rect.y + 172, 221, 22), bp.Subtitle, _smallStyle);
                GUI.Label(new Rect(rect.x + 16, rect.y + 206, 199, 60), bp.Hint, _bodyStyle);
                if (GUI.Button(rect, "", GUIStyle.none)) SelectArena(bp.Id);
            }
        }

        private void SelectArena(int preset)
        {
            ConfigManager.Current.arena.arenaPreset = preset;
            ConfigManager.NotifyLiveEdit();
            ArenaBuilder.Instance.BuildArena(1);
            _pickingArena = false;
        }

        private void DrawRoom(PhoneRoom room)
        {
            DrawRect(new Rect(303, 62, 674, 590), Ink);
            GUI.Label(new Rect(320, 72, 640, 56), $"Phone room   {room.Room}", _titleStyle);
            if (room.Error == null)
            {
                if (GUI.Button(new Rect(329, 182, 146, 68), "Phones only", _buttonStyle))
                    foreach (var slot in MatchManager.Instance.Slots)
                        if (slot.IsJoined && slot.Phone == null) MatchManager.Instance.Remove(slot);
                GUI.Label(new Rect(330, 263, 145, 100), "Free all keyboard, gamepad and bot slots for phones.", _bodyStyle);
                GUI.DrawTexture(new Rect(492, 142, 296, 296), room.Code);
                GUI.Label(new Rect(310, 449, 660, 28), "Scan on the same Wi-Fi, or open this address on your phone.", _subtitleStyle);
                GUI.Label(new Rect(310, 481, 660, 28), room.Url, _headerStyle);
                if (GUI.Button(new Rect(332, 530, 186, 38), "Switch network", _buttonStyle)) room.NextAddress();
                if (GUI.Button(new Rect(527, 530, 226, 38), "Open WebRTC bridge", _buttonStyle)) room.Online();
                if (GUI.Button(new Rect(762, 530, 180, 38), "Close room", _buttonStyle)) room.CloseRoom();
            }
            else GUI.Label(new Rect(340, 260, 600, 100), room.Error, _headerStyle);
            if (GUI.Button(new Rect(470, 583, 340, 48), "Back to party", _accentButtonStyle)) room.Visible = false;
        }

        private void DrawPause()
        {
            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(.03f,.02f,.01f,.74f));
            GUI.Label(new Rect(350, 225, 580, 60), "Paused", _titleStyle);
            GUI.Label(new Rect(250, 292, 780, 44), ArenaBuilder.Instance.RuneHint, _subtitleStyle);
            if (GUI.Button(new Rect(460, 357, 360, 50), "Resume", _accentButtonStyle)) MatchManager.Instance.Pause(false);
            if (GUI.Button(new Rect(460, 423, 360, 50), "Return to party", _buttonStyle)) MatchManager.Instance.ReturnToLobby();
        }

        private void DrawInMatchHud()
        {
            var mm = MatchManager.Instance;
            GUI.enabled = !mm.IsPaused;
            int targetScore = ConfigManager.Current.match.pointsToWin;

            int count = mm.Fighters.Count;
            float maxRowW = RefWidth - 270f;
            float gap = 10f;
            float cardW = Mathf.Min(210f, (maxRowW - gap * Mathf.Max(0, count - 1)) / Mathf.Max(1, count));
            float startX = 18f;

            for (int i = 0; i < count; i++)
            {
                var f = mm.Fighters[i];
                if (f == null) continue;
                var slot = mm.Slots[f.SlotIndex];

                Rect r = new Rect(startX + i * (cardW + gap), 14, cardW, 82);
                DrawRect(r, f.IsAlive ? new Color(0.10f, 0.12f, 0.18f, 0.88f) : new Color(0.18f, 0.08f, 0.10f, 0.72f));

                Color stripe = f.TeamIndex == 0 ? new Color(1f, 0.8f, 0.2f)
                    : (f.TeamIndex == 1 ? new Color(0.28f, 0.74f, 1f) : f.ClassDef.AccentColor);
                DrawRect(new Rect(r.x, r.y, 6f, r.height), stripe);

                string hpTag = f.IsAlive ? $"{f.CurrentHealth}/{f.MaxHealth}HP" : "KO";
                GUI.Label(new Rect(r.x + 10, r.y + 3, r.width - 14, 20), $"{slot.Name}  {hpTag}", _smallStyle);

                // Score pips
                float pipSize = Mathf.Min(11f, (r.width - 28f) / Mathf.Max(1, targetScore) - 3f);
                for (int p = 0; p < targetScore; p++)
                {
                    Color pipCol = p < slot.Score ? new Color(1f, 0.84f, 0.25f) : new Color(0.28f, 0.30f, 0.38f);
                    DrawRect(new Rect(r.x + 12 + p * (pipSize + 3f), r.y + 25, pipSize, pipSize), pipCol);
                }

                // Active Relic Blessing Tag
                if (f.ActiveBlessing != RelicBlessingType.None)
                {
                    GUI.Label(new Rect(r.x + 10, r.y + 38, r.width - 14, 16), $"★ {RelicShrine.GetBlessingDisplayName(f.ActiveBlessing)}", _smallStyle);
                }

                // Ability Cooldown Bar
                float abilReady = 1f - f.AbilityCooldownNormalized;
                DrawRect(new Rect(r.x + 12, r.y + 57, r.width - 22, 8), new Color(0.2f, 0.22f, 0.28f));
                DrawRect(new Rect(r.x + 12, r.y + 57, (r.width - 22) * abilReady, 8), abilReady >= 0.99f ? f.ClassDef.AccentColor : new Color(0.45f, 0.52f, 0.65f));

                // Dash Cooldown Bar
                float dashReady = 1f - f.DashCooldownNormalized;
                DrawRect(new Rect(r.x + 12, r.y + 69, r.width - 22, 5), new Color(0.2f, 0.22f, 0.28f));
                DrawRect(new Rect(r.x + 12, r.y + 69, (r.width - 22) * dashReady, 5), Color.white);
            }

            // Top-right Match Timer + Quick Buttons
            Rect timerBox = new Rect(RefWidth - 236, 14, 218, 42);
            DrawRect(timerBox, mm.IsSuddenDeath ? new Color(0.65f, 0.12f, 0.14f, 0.92f) : new Color(0.10f, 0.12f, 0.18f, 0.88f));
            string arenaShort = ArenaBuilder.Instance != null ? ArenaBuilder.Instance.CurrentArenaName : "Arena";
            string timeText = mm.IsSuddenDeath ? "SUDDEN DEATH!" : $"R{mm.RoundNumber} • {Mathf.CeilToInt(mm.RoundTimerRemaining)}s";
            GUI.Label(new Rect(timerBox.x, timerBox.y + 2, timerBox.width, 22), timeText, _headerStyle);
            GUI.Label(new Rect(timerBox.x, timerBox.y + 23, timerBox.width, 18), arenaShort, _smallStyle);

            if (GUI.Button(new Rect(RefWidth - 236, 62, 122, 28), "Sliders [F1]", _buttonStyle))
            {
                _sliderDrawer?.Toggle();
            }
            if (GUI.Button(new Rect(RefWidth - 108, 62, 90, 28), "Pause", _buttonStyle))
            {
                mm.Pause(true);
            }

            if (!string.IsNullOrEmpty(mm.StatusBanner))
            {
                DrawRect(new Rect(RefWidth * 0.5f - 370, 110, 740, 54), new Color(0.06f, 0.07f, 0.11f, 0.74f));
                GUI.Label(new Rect(RefWidth * 0.5f - 370, 110, 740, 54), mm.StatusBanner, _centerBannerStyle);
            }

            if (!string.IsNullOrEmpty(mm.KillFeedText))
            {
                DrawRect(new Rect(RefWidth * 0.5f - 280, RefHeight - 128, 560, 28), new Color(0.08f, 0.09f, 0.14f, 0.84f));
                GUI.Label(new Rect(RefWidth * 0.5f - 280, RefHeight - 126, 560, 24), mm.KillFeedText, _subtitleStyle);
            }

            DrawWorldHealthBars(mm);
            if (mm.State == MatchState.Countdown)
                GUI.Label(new Rect(200, 170, 880, 30), ArenaBuilder.Instance.RuneHint, _subtitleStyle);
            DrawPlayerActionDock(mm);
            GUI.enabled = true;
        }

        private void DrawWorldHealthBars(MatchManager mm)
        {
            if (mm.State != MatchState.Playing && mm.State != MatchState.Countdown) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < mm.Fighters.Count; i++)
            {
                var f = mm.Fighters[i];
                if (f == null || !f.IsAlive || (f.IsStealthed && f.IsBot)) continue;

                Vector3 worldHead = f.transform.position + Vector3.up * (2.25f * f.FighterScale);
                Vector3 sp = cam.WorldToScreenPoint(worldHead);
                if (sp.z <= 0f) continue;

                float rx = (sp.x / Screen.width) * RefWidth;
                float ry = ((Screen.height - sp.y) / Screen.height) * RefHeight;

                int maxHp = Mathf.Max(1, f.MaxHealth);
                float totalW = 46f;
                float segGap = 2f;
                float segW = (totalW - segGap * (maxHp - 1)) / maxHp;
                float startX = rx - totalW * 0.5f;
                float barY = ry - 8f;

                DrawRect(new Rect(startX - 2f, barY - 2f, totalW + 4f, 10f), new Color(0.05f, 0.06f, 0.10f, 0.80f));
                for (int h = 0; h < maxHp; h++)
                {
                    bool filled = h < f.CurrentHealth;
                    Color segCol = filled
                        ? new Color(0.32f, 0.92f, 0.42f)
                        : new Color(0.24f, 0.14f, 0.16f, 0.85f);
                    DrawRect(new Rect(startX + h * (segW + segGap), barY, segW, 6f), segCol);
                }
            }
        }

        private void DrawPlayerActionDock(MatchManager mm)
        {
            if (mm.State != MatchState.Playing && mm.State != MatchState.Countdown) return;

            FighterController p1 = null;
            for (int i = 0; i < mm.Fighters.Count; i++)
            {
                if (mm.Fighters[i] != null && !mm.Fighters[i].IsBot && mm.Fighters[i].SlotIndex == 0)
                {
                    p1 = mm.Fighters[i];
                    break;
                }
            }
            if (p1 == null || !p1.IsAlive) return;

            var cls = p1.ClassDef;
            var tuning = cls.Tuning;

            float dockW = 860f;
            float dockH = 82f;
            float dockX = (RefWidth - dockW) * 0.5f;
            float dockY = RefHeight - dockH - 12f;

            DrawRect(new Rect(dockX, dockY, dockW, dockH), new Color(0.07f, 0.08f, 0.13f, 0.88f));
            DrawRect(new Rect(dockX, dockY, dockW, 3f), cls.AccentColor);

            // Tile 1: Class Basic Attack [LMB]
            Rect t1 = new Rect(dockX + 10f, dockY + 10f, 168f, 62f);
            DrawRect(t1, new Color(0.12f, 0.14f, 0.21f, 0.92f));
            float priReady = 1f - p1.PrimaryCooldownNormalized;
            string atkTitle = $"[LMB] {cls.BasicAttackName.ToUpper()}";
            string atkSub;
            if (p1.IsAmbushReady) atkSub = "1-SHOT MELEE KO!";
            else if (cls.IsMelee) atkSub = "Melee (2 dmg)";
            else if (cls.Archetype == AttackArchetype.RangedIce) atkSub = "Piercing ice (1 dmg)";
            else if (cls.Archetype == AttackArchetype.RangedBow) atkSub = p1.ChargeNormalized > 0.01f ? $"Drawing {(int)(p1.ChargeNormalized * 100)}% (2 dmg!)" : "Hold to draw bow";
            else if (cls.Archetype == AttackArchetype.RangedFireball) atkSub = "Explosive splash (1 dmg)";
            else atkSub = "Homing bolt (1 dmg)";

            GUI.Label(new Rect(t1.x + 4, t1.y + 4, t1.width - 8, 20), atkTitle, _smallStyle);
            GUI.Label(new Rect(t1.x + 4, t1.y + 24, t1.width - 8, 22), atkSub, _smallStyle);
            DrawRect(new Rect(t1.x + 8, t1.y + 49, t1.width - 16, 6), new Color(0.20f, 0.22f, 0.30f));
            float atkBar = (cls.Archetype == AttackArchetype.RangedBow && p1.ChargeNormalized > 0.01f) ? p1.ChargeNormalized : priReady;
            DrawRect(new Rect(t1.x + 8, t1.y + 49, (t1.width - 16) * atkBar, 6), cls.AccentColor);

            // Tile 2: Jump [Space]
            Rect tj = new Rect(t1.xMax + 8f, dockY + 10f, 110f, 62f);
            DrawRect(tj, new Color(0.12f, 0.14f, 0.21f, 0.92f));
            GUI.Label(new Rect(tj.x + 4, tj.y + 4, tj.width - 8, 20), "[SPACE] JUMP", _smallStyle);
            GUI.Label(new Rect(tj.x + 4, tj.y + 24, tj.width - 8, 22), p1.IsAirborne ? "AIRBORNE!" : "Flip / Hop", _smallStyle);
            DrawRect(new Rect(tj.x + 8, tj.y + 49, tj.width - 16, 6), new Color(0.20f, 0.22f, 0.30f));
            DrawRect(new Rect(tj.x + 8, tj.y + 49, (tj.width - 16) * (p1.IsAirborne ? 0.55f : 1f), 6), p1.IsAirborne ? new Color(1f, 0.91f, 0.44f) : new Color(0.54f, 0.91f, 0.72f));

            // Tile 3: Dash [Shift]
            Rect t2 = new Rect(tj.xMax + 8f, dockY + 10f, 118f, 62f);
            DrawRect(t2, new Color(0.12f, 0.14f, 0.21f, 0.92f));
            float dashReady = 1f - p1.DashCooldownNormalized;
            GUI.Label(new Rect(t2.x + 4, t2.y + 4, t2.width - 8, 20), "[SHIFT] DASH", _smallStyle);
            GUI.Label(new Rect(t2.x + 4, t2.y + 24, t2.width - 8, 22), dashReady >= 0.99f ? "Dodge / Moats" : "Recharging...", _smallStyle);
            DrawRect(new Rect(t2.x + 8, t2.y + 49, t2.width - 16, 6), new Color(0.20f, 0.22f, 0.30f));
            DrawRect(new Rect(t2.x + 8, t2.y + 49, (t2.width - 16) * dashReady, 6), dashReady >= 0.99f ? new Color(0.65f, 0.92f, 1f) : new Color(0.45f, 0.50f, 0.62f));

            // Tile 4: Signature Class Ability [RMB / E] — prominent, crystal-clear description & live status
            Rect t3 = new Rect(t2.xMax + 8f, dockY + 8f, dockX + dockW - (t2.xMax + 18f), 66f);
            float abilReady = 1f - p1.AbilityCooldownNormalized;
            float activeRem = p1.AbilityActiveSecondsRemaining;
            bool isReady = abilReady >= 0.99f;

            DrawRect(t3, isReady ? new Color(0.14f, 0.17f, 0.26f, 0.96f) : new Color(0.10f, 0.11f, 0.17f, 0.92f));
            DrawRect(new Rect(t3.x, t3.y, 5f, t3.height), cls.AccentColor);

            string statusTxt = activeRem > 0.05f
                ? $"ACTIVE ({activeRem:0.0}s)"
                : (isReady ? "READY!" : $"{p1.AbilityCooldownSecondsRemaining:0.0}s");

            GUI.Label(new Rect(t3.x + 12, t3.y + 3, 226, 22), $"[RMB / E] {tuning.abilityName.ToUpper()}", _headerStyle);
            DrawRect(new Rect(t3.x + 242, t3.y + 5, 126, 18), new Color(cls.AccentColor.r * 0.32f, cls.AccentColor.g * 0.32f, cls.AccentColor.b * 0.32f, 0.92f));
            GUI.Label(new Rect(t3.x + 242, t3.y + 5, 126, 18), cls.AbilityRoleTag, _smallStyle);
            GUI.Label(new Rect(t3.xMax - 84, t3.y + 4, 78, 20), statusTxt, _smallStyle);

            string hint = cls.AbilityShortHint;
            if (cls.Id == ClassId.Bandit && p1.IsAmbushReady)
                hint = "AMBUSH READY — strike from stealth for a one-hit KO!";

            GUI.Label(new Rect(t3.x + 12, t3.y + 26, t3.width - 20, 24), hint, _bodyStyle);

            DrawRect(new Rect(t3.x + 12, t3.y + 53, t3.width - 24, 7), new Color(0.20f, 0.22f, 0.30f));
            Color barCol = activeRem > 0.05f ? new Color(1f, 0.92f, 0.35f) : (isReady ? cls.AccentColor : new Color(0.45f, 0.52f, 0.65f));
            DrawRect(new Rect(t3.x + 12, t3.y + 53, (t3.width - 24) * abilReady, 7), barCol);
        }

        private void DrawMatchOverOverlay()
        {
            var mm = MatchManager.Instance;
            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(.04f,.03f,.02f,.72f));
            DrawRect(new Rect(188, 67, 904, 594), Ink);
            DrawRect(new Rect(188, 67, 904, 4), Gold);
            GUI.Label(new Rect(200, 83, 880, 44), mm.StatusBanner, _headerStyle);
            string[] headings = { "Rank", "Fighter", "Class", "Wins", "KOs", "Outlasted", "Round", "Points" };
            int[] widths = { 62, 185, 145, 75, 75, 104, 96, 94 };
            void Row(float y, string[] cells, GUIStyle style)
            {
                int x = 222;
                for (int i = 0; i < cells.Length; i++)
                {
                    GUI.Label(new Rect(x, y, widths[i], 34), cells[i], style);
                    x += widths[i];
                }
            }
            Row(138, headings, _smallStyle);
            float top = 176;
            foreach (var s in mm.Standings)
            {
                if (s.WonRound) DrawRect(new Rect(210, top, 860, 35), new Color(.36f,.22f,.09f));
                string team = ConfigManager.Current.match.teamMode ? (s.TeamIndex == 0 ? "Sun   " : "Moon   ") : "";
                Row(top, new[] { "#" + s.Rank, team + s.Name, s.SelectedClass.ToString(), s.Score.ToString(),
                    s.MatchKills.ToString(), s.Outlasted.ToString(), "+" + s.Gained, s.Points.ToString() }, _subtitleStyle);
                top += 40;
            }
            GUI.Label(new Rect(210, 506, 860, 28), "100 points per win   •   10 per KO   •   1 per rival outlasted", _subtitleStyle);
            GUI.Label(new Rect(210, 541, 860, 28), mm.BuildAwardsSummary(), _smallStyle);
            if (mm.State == MatchState.Standings)
                GUI.Label(new Rect(210, 581, 860, 48), $"Next round in {Mathf.CeilToInt(mm.CountdownRemaining)}", _headerStyle);
            else
            {
                if (GUI.Button(new Rect(420, 582, 200, 48), "Rematch", _accentButtonStyle)) mm.StartNewMatch();
                if (GUI.Button(new Rect(660, 582, 200, 48), "Return to party", _buttonStyle)) mm.ReturnToLobby();
            }
        }
    }
}
