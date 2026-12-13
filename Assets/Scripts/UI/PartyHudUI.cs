using RelicFu.Arena;
using RelicFu.Classes;
using RelicFu.Combat;
using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Input;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.UI
{
    /// <summary>
    /// Resolution-independent (720p Switch handheld & 1080p docked/desktop) UI for:
    /// - 6-Slot Couch Party Class Selection Lobby with FFA/Teams, Arena Picker & Shrine Toggle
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
        private bool _stylesReady;

        private void Awake()
        {
            _sliderDrawer = GetComponent<ConfigSliderDrawer>();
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

            if (HumanInputSource.WasMenuTogglePressed())
            {
                if (_sliderDrawer != null) _sliderDrawer.Toggle();
            }

            if (_sliderDrawer != null && _sliderDrawer.IsOpen) return;

            if (MatchManager.Instance.State == MatchState.Lobby)
            {
                HandleLobbyShortcuts();
            }
            else if (MatchManager.Instance.State == MatchState.MatchOver)
            {
                if (WasConfirmPressed()) MatchManager.Instance.StartNewMatch();
            }
            else
            {
                if (WasEscapePressed()) MatchManager.Instance.ReturnToLobby();
            }
        }

        private void HandleLobbyShortcuts()
        {
            if (WasLeftPressed()) MatchManager.Instance.CycleSlotClass(0, -1);
            if (WasRightPressed()) MatchManager.Instance.CycleSlotClass(0, 1);
            if (WasConfirmPressed()) MatchManager.Instance.StartNewMatch();
        }

        private bool WasLeftPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame);
            bool pad = Gamepad.all.Count > 0 && Gamepad.all[0].dpad.left.wasPressedThisFrame;
            return kb || pad;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow);
#endif
        }

        private bool WasRightPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame);
            bool pad = Gamepad.all.Count > 0 && Gamepad.all[0].dpad.right.wasPressedThisFrame;
            return kb || pad;
#else
            return UnityEngine.Input.GetKeyDown(KeyCode.D) || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow);
#endif
        }

        private bool WasConfirmPressed()
        {
#if ENABLE_INPUT_SYSTEM
            bool kb = Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
            bool pad = Gamepad.all.Count > 0 && Gamepad.all[0].buttonSouth.wasPressedThisFrame;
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
        }

        private void OnGUI()
        {
            if (MatchManager.Instance == null) return;
            EnsureStyles();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

            switch (MatchManager.Instance.State)
            {
                case MatchState.Lobby:
                    DrawLobby();
                    break;
                case MatchState.MatchOver:
                    DrawInMatchHud();
                    DrawMatchOverOverlay();
                    break;
                default:
                    DrawInMatchHud();
                    break;
            }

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
            var cfg = ConfigManager.Current;
            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(0.05f, 0.06f, 0.10f, 0.84f));

            GUI.Label(new Rect(0, 14, RefWidth, 48), "RELIC FU", _titleStyle);
            GUI.Label(new Rect(0, 60, RefWidth, 24), "MYSTICAL MEDIEVAL BOOMERANG PARTY  •  PICK YOUR CLASS & BRAWL (NO LEVELING)", _subtitleStyle);

#if UNITY_STANDALONE
            string fsLabel = Screen.fullScreen ? "WINDOWED (F11)" : "FULLSCREEN (F11)";
            if (GUI.Button(new Rect(RefWidth - 266, 18, 142, 30), fsLabel, _buttonStyle))
            {
                ToggleFullscreen();
            }
#if !UNITY_EDITOR
            if (GUI.Button(new Rect(RefWidth - 116, 18, 96, 30), "QUIT", _buttonStyle))
            {
                Application.Quit();
            }
#endif
#endif

            // Top Match Rule Quick-Toggles Bar
            float barY = 92f;
            string modeTxt = cfg.match.teamMode ? "MODE: TEAMS (SUN vs MOON)" : "MODE: FREE-FOR-ALL";
            if (GUI.Button(new Rect(150, barY, 260, 32), modeTxt, _buttonStyle))
            {
                cfg.match.teamMode = !cfg.match.teamMode;
                ConfigManager.NotifyLiveEdit();
            }

            string arenaTxt = cfg.arena.arenaPreset == 0
                ? "ARENA: ROTATE ALL 4"
                : $"ARENA: {ArenaBuilder.GetThemeName(cfg.arena.arenaPreset).ToUpper()}";
            if (GUI.Button(new Rect(425, barY, 300, 32), arenaTxt, _buttonStyle))
            {
                cfg.arena.arenaPreset = (cfg.arena.arenaPreset + 1) % 5;
                ConfigManager.NotifyLiveEdit();
                ArenaBuilder.Instance?.BuildArena(1);
            }

            string shrineTxt = cfg.match.enableRelicShrines ? "RELIC SHRINES: ON" : "RELIC SHRINES: OFF";
            if (GUI.Button(new Rect(740, barY, 210, 32), shrineTxt, _buttonStyle))
            {
                cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
                ConfigManager.NotifyLiveEdit();
            }

            string ptsTxt = $"WIN SCORE: {cfg.match.pointsToWin}";
            if (GUI.Button(new Rect(965, barY, 165, 32), ptsTxt, _buttonStyle))
            {
                cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 3 : cfg.match.pointsToWin + 1;
                ConfigManager.NotifyLiveEdit();
            }

            // 6 Fighter Slots Row
            var slots = MatchManager.Instance.Slots;
            float cardW = 192f;
            float cardH = 382f;
            float gap = 14f;
            float startX = (RefWidth - (cardW * slots.Count + gap * (slots.Count - 1))) * 0.5f;
            float startY = 136f;

            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                Rect card = new Rect(startX + i * (cardW + gap), startY, cardW, cardH);
                DrawRect(card, new Color(0.11f, 0.13f, 0.19f, 0.95f));

                var classDef = ClassCatalog.Get(slot.SelectedClass);
                var tuning = classDef.Tuning;
                Color bannerCol = slot.IsJoined ? classDef.AccentColor : new Color(0.30f, 0.32f, 0.38f);
                DrawRect(new Rect(card.x, card.y, card.width, 7f), bannerCol);

                GUI.Label(new Rect(card.x + 6, card.y + 12, card.width - 12, 26), slot.Name, _headerStyle);

                if (i > 0)
                {
                    string modeLabel = !slot.IsJoined ? "JOIN (OFF)" : (slot.IsBot ? "AI BOT" : "HUMAN");
                    if (GUI.Button(new Rect(card.x + 24, card.y + 42, card.width - 48, 25), modeLabel, _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotMode(i);
                    }
                }
                else
                {
                    GUI.Label(new Rect(card.x + 6, card.y + 43, card.width - 12, 22), "HOST (PAD 1 / WASD)", _smallStyle);
                }

                if (!slot.IsJoined)
                {
                    GUI.Label(new Rect(card.x + 12, card.y + 160, card.width - 24, 60), "Click JOIN above\nfor Bot or\nSwitch Joy-Con", _bodyStyle);
                    continue;
                }

                // Team badge in Team Mode
                if (cfg.match.teamMode)
                {
                    string tName = slot.TeamIndex == 0 ? "SUN TEAM (GOLD)" : "MOON TEAM (AZURE)";
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = slot.TeamIndex == 0 ? new Color(1f, 0.8f, 0.25f) : new Color(0.3f, 0.75f, 1f);
                    if (GUI.Button(new Rect(card.x + 16, card.y + 72, card.width - 32, 22), tName, _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotTeam(i);
                    }
                    GUI.backgroundColor = prevBg;
                }

                float clsY = cfg.match.teamMode ? card.y + 100 : card.y + 82;
                if (GUI.Button(new Rect(card.x + 8, clsY, 28, 32), "<", _buttonStyle))
                    MatchManager.Instance.CycleSlotClass(i, -1);

                DrawRect(new Rect(card.x + 40, clsY, card.width - 80, 32), new Color(classDef.PrimaryColor.r * 0.45f, classDef.PrimaryColor.g * 0.45f, classDef.PrimaryColor.b * 0.45f, 0.9f));
                GUI.Label(new Rect(card.x + 40, clsY, card.width - 80, 32), tuning.displayName.ToUpper(), _headerStyle);

                if (GUI.Button(new Rect(card.x + card.width - 36, clsY, 28, 32), ">", _buttonStyle))
                    MatchManager.Instance.CycleSlotClass(i, 1);

                GUI.Label(new Rect(card.x + 6, clsY + 36, card.width - 12, 30), $"{tuning.title}\n{tuning.weaponName}", _smallStyle);

                DrawRect(new Rect(card.x + 8, clsY + 72, card.width - 16, 126), new Color(0.07f, 0.08f, 0.13f, 0.88f));
                GUI.Label(new Rect(card.x + 10, clsY + 76, card.width - 20, 22), tuning.abilityName, _headerStyle);
                GUI.Label(new Rect(card.x + 12, clsY + 102, card.width - 24, 92), tuning.abilityDescription, _bodyStyle);

                string stats = $"Move {tuning.moveSpeedMultiplier:0.00}x • Throw {tuning.throwSpeedMultiplier:0.00}x\nCD {tuning.abilityCooldown:0.0}s • Dur {tuning.abilityDuration:0.0}s";
                GUI.Label(new Rect(card.x + 6, card.y + cardH - 44, card.width - 12, 38), stats, _smallStyle);
            }

            // Bottom Action Buttons
            if (GUI.Button(new Rect(RefWidth * 0.5f - 230, 536, 220, 52), "START BRAWL", _accentButtonStyle))
            {
                MatchManager.Instance.StartNewMatch();
            }
            if (GUI.Button(new Rect(RefWidth * 0.5f + 10, 536, 220, 52), "CONFIG SLIDERS (F1)", _buttonStyle))
            {
                _sliderDrawer?.Toggle();
            }

            DrawRect(new Rect(48, 604, RefWidth - 96, 94), new Color(0.09f, 0.10f, 0.15f, 0.92f));
            string controls =
                "NINTENDO SWITCH / GAMEPAD (Single Joy-Con Ready):  Stick = Move/Aim  |  South (B/A) = Hold Throw / Tap Recall  |  West (Y) = Melee Slash & Deflect  |  East / ZL = Dash  |  North / ZR = Class Ability  |  + = Sliders\n" +
                "KEYBOARD P1:  WASD = Move  |  Space / LMB = Throw & Recall  |  K / RMB = Melee Slash  |  Shift = Dash  |  E = Class Ability  |  F1 = Sliders   (P2: Arrows + RShift / Period / RCtrl / Enter)\n" +
                "TIP: Dash across Sunken Moats, fire boomerangs through Runic Portals, smash crates, and grab Relic Shrines for temporary round blessings!";
            GUI.Label(new Rect(64, 612, RefWidth - 128, 78), controls, _smallStyle);
        }

        private void DrawInMatchHud()
        {
            var mm = MatchManager.Instance;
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

                string statusTag = f.IsAlive ? (f.HasBoomerang ? "●" : "○") : "KO";
                GUI.Label(new Rect(r.x + 10, r.y + 3, r.width - 14, 20), $"{slot.Name} ({f.ClassDef.Tuning.displayName}) {statusTag}", _smallStyle);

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
            if (GUI.Button(new Rect(RefWidth - 108, 62, 90, 28), "Lobby", _buttonStyle))
            {
                mm.ReturnToLobby();
            }

            if (!string.IsNullOrEmpty(mm.StatusBanner))
            {
                DrawRect(new Rect(RefWidth * 0.5f - 370, 110, 740, 54), new Color(0.06f, 0.07f, 0.11f, 0.74f));
                GUI.Label(new Rect(RefWidth * 0.5f - 370, 110, 740, 54), mm.StatusBanner, _centerBannerStyle);
            }

            if (!string.IsNullOrEmpty(mm.KillFeedText))
            {
                DrawRect(new Rect(RefWidth * 0.5f - 280, RefHeight - 50, 560, 32), new Color(0.08f, 0.09f, 0.14f, 0.84f));
                GUI.Label(new Rect(RefWidth * 0.5f - 280, RefHeight - 46, 560, 24), mm.KillFeedText, _subtitleStyle);
            }
        }

        private void DrawMatchOverOverlay()
        {
            var mm = MatchManager.Instance;
            DrawRect(new Rect(RefWidth * 0.5f - 320, RefHeight * 0.5f - 175, 640, 360), new Color(0.07f, 0.08f, 0.13f, 0.95f));
            DrawRect(new Rect(RefWidth * 0.5f - 320, RefHeight * 0.5f - 175, 640, 8), new Color(1f, 0.84f, 0.25f));

            GUI.Label(new Rect(RefWidth * 0.5f - 300, RefHeight * 0.5f - 158, 600, 42), mm.StatusBanner, _headerStyle);

            var slots = mm.Slots;
            float y = RefHeight * 0.5f - 108;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsJoined) continue;
                var cls = ClassCatalog.Get(slots[i].SelectedClass).Tuning.displayName;
                string teamTag = ConfigManager.Current.match.teamMode ? (slots[i].TeamIndex == 0 ? "[SUN] " : "[MOON] ") : "";
                GUI.Label(new Rect(RefWidth * 0.5f - 270, y, 540, 24),
                    $"{teamTag}{slots[i].Name} ({cls})  —  {slots[i].Score} pts  |  {slots[i].MatchKills} KOs  |  {slots[i].MatchDeflects} Deflects",
                    _subtitleStyle);
                y += 26f;
            }

            string awards = mm.BuildAwardsSummary();
            if (!string.IsNullOrEmpty(awards))
            {
                DrawRect(new Rect(RefWidth * 0.5f - 290, RefHeight * 0.5f + 64, 580, 32), new Color(0.16f, 0.14f, 0.08f, 0.9f));
                GUI.Label(new Rect(RefWidth * 0.5f - 290, RefHeight * 0.5f + 68, 580, 24), awards, _smallStyle);
            }

            if (GUI.Button(new Rect(RefWidth * 0.5f - 220, RefHeight * 0.5f + 114, 200, 48), "REMATCH", _accentButtonStyle))
            {
                mm.StartNewMatch();
            }
            if (GUI.Button(new Rect(RefWidth * 0.5f + 20, RefHeight * 0.5f + 114, 200, 48), "CHANGE CLASSES", _buttonStyle))
            {
                mm.ReturnToLobby();
            }
        }
    }
}
