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

            GUI.Label(new Rect(0, 10, RefWidth, 44), "RELIC FU", _titleStyle);
            GUI.Label(new Rect(0, 52, RefWidth, 22), "MYSTICAL MEDIEVAL ARENA BRAWLER  •  1-SHOT MELEE STRIKES & UNIQUE RANGED CLASSES", _subtitleStyle);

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
            float barY = 78f;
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

            // 6 Fighter Slots Row (with Live 3D Character Designs!)
            var slots = MatchManager.Instance.Slots;
            float cardW = 196f;
            float cardH = 424f;
            float gap = 12f;
            float startX = (RefWidth - (cardW * slots.Count + gap * (slots.Count - 1))) * 0.5f;
            float startY = 116f;

            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                Rect card = new Rect(startX + i * (cardW + gap), startY, cardW, cardH);
                DrawRect(card, new Color(0.11f, 0.13f, 0.19f, 0.96f));

                var classDef = ClassCatalog.Get(slot.SelectedClass);
                var tuning = classDef.Tuning;
                Color bannerCol = slot.IsJoined ? classDef.AccentColor : new Color(0.30f, 0.32f, 0.38f);
                DrawRect(new Rect(card.x, card.y, card.width, 6f), bannerCol);

                GUI.Label(new Rect(card.x + 6, card.y + 8, card.width - 12, 22), slot.Name, _headerStyle);

                if (i > 0)
                {
                    string modeLabel = !slot.IsJoined ? "JOIN (OFF)" : (slot.IsBot ? "AI BOT" : "HUMAN");
                    if (GUI.Button(new Rect(card.x + 24, card.y + 32, card.width - 48, 22), modeLabel, _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotMode(i);
                    }
                }
                else
                {
                    GUI.Label(new Rect(card.x + 6, card.y + 33, card.width - 12, 20), "HOST (MOUSE + WASD)", _smallStyle);
                }

                if (!slot.IsJoined)
                {
                    GUI.Label(new Rect(card.x + 12, card.y + 180, card.width - 24, 60), "Click JOIN above\nfor Bot or\nSwitch Joy-Con", _bodyStyle);
                    continue;
                }

                // Team badge in Team Mode
                float curY = card.y + 58f;
                if (cfg.match.teamMode)
                {
                    string tName = slot.TeamIndex == 0 ? "SUN TEAM (GOLD)" : "MOON TEAM (AZURE)";
                    Color prevBg = GUI.backgroundColor;
                    GUI.backgroundColor = slot.TeamIndex == 0 ? new Color(1f, 0.8f, 0.25f) : new Color(0.3f, 0.75f, 1f);
                    if (GUI.Button(new Rect(card.x + 14, curY, card.width - 28, 20), tName, _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotTeam(i);
                    }
                    GUI.backgroundColor = prevBg;
                    curY += 23f;
                }

                // Class switcher row
                if (GUI.Button(new Rect(card.x + 8, curY, 26, 26), "<", _buttonStyle))
                    MatchManager.Instance.CycleSlotClass(i, -1);

                DrawRect(new Rect(card.x + 36, curY, card.width - 72, 26), new Color(classDef.PrimaryColor.r * 0.45f, classDef.PrimaryColor.g * 0.45f, classDef.PrimaryColor.b * 0.45f, 0.92f));
                GUI.Label(new Rect(card.x + 36, curY, card.width - 72, 26), tuning.displayName.ToUpper(), _headerStyle);

                if (GUI.Button(new Rect(card.x + card.width - 34, curY, 26, 26), ">", _buttonStyle))
                    MatchManager.Instance.CycleSlotClass(i, 1);

                curY += 30f;

                // LIVE 3D Character Design Portrait!
                float portH = cfg.match.teamMode ? 116f : 134f;
                Rect portRect = new Rect(card.x + 12, curY, card.width - 24, portH);
                DrawRect(new Rect(portRect.x - 1, portRect.y - 1, portRect.width + 2, portRect.height + 2), classDef.AccentColor);
                Texture portrait = ClassPortraitStudio.Instance != null ? ClassPortraitStudio.Instance.GetPortrait(slot.SelectedClass) : null;
                if (portrait != null)
                {
                    GUI.DrawTexture(portRect, portrait, ScaleMode.ScaleAndCrop);
                }
                else
                {
                    DrawRect(portRect, new Color(0.08f, 0.09f, 0.14f, 1f));
                }

                // Archetype pill overlaid at bottom of portrait (MELEE 1-SHOT vs RANGED)
                string archTag = classDef.IsMelee ? "MELEE • 1-SHOT KO" : "RANGED • UNIQUE SHOT";
                Color archCol = classDef.IsMelee ? new Color(0.86f, 0.24f, 0.22f, 0.90f) : new Color(0.18f, 0.56f, 0.36f, 0.90f);
                DrawRect(new Rect(portRect.x, portRect.yMax - 19f, portRect.width, 19f), archCol);
                GUI.Label(new Rect(portRect.x, portRect.yMax - 19f, portRect.width, 19f), archTag, _smallStyle);

                curY = portRect.yMax + 4f;

                // Weapon & Basic Attack Box
                DrawRect(new Rect(card.x + 8, curY, card.width - 16, 62f), new Color(0.08f, 0.09f, 0.15f, 0.92f));
                GUI.Label(new Rect(card.x + 10, curY + 2, card.width - 20, 18), $"[LMB] {classDef.BasicAttackName}", _smallStyle);
                GUI.Label(new Rect(card.x + 12, curY + 19, card.width - 24, 42), classDef.BasicAttackSummary, _bodyStyle);

                curY += 66f;

                // Signature Ability Box
                float abilH = Mathf.Max(82f, (card.y + cardH - 6f) - curY);
                DrawRect(new Rect(card.x + 8, curY, card.width - 16, abilH), new Color(0.07f, 0.08f, 0.13f, 0.92f));
                DrawRect(new Rect(card.x + 14, curY + 4, card.width - 28, 17), new Color(classDef.AccentColor.r * 0.36f, classDef.AccentColor.g * 0.36f, classDef.AccentColor.b * 0.36f, 0.92f));
                GUI.Label(new Rect(card.x + 14, curY + 4, card.width - 28, 17), $"[E] {tuning.abilityName.ToUpper()} • {classDef.AbilityRoleTag}", _smallStyle);
                GUI.Label(new Rect(card.x + 12, curY + 23, card.width - 24, abilH - 25), tuning.abilityDescription, _bodyStyle);
            }

            // Bottom Action Buttons
            if (GUI.Button(new Rect(RefWidth * 0.5f - 230, 550, 220, 46), "START BRAWL", _accentButtonStyle))
            {
                MatchManager.Instance.StartNewMatch();
            }
            if (GUI.Button(new Rect(RefWidth * 0.5f + 10, 550, 220, 46), "CONFIG SLIDERS (F1)", _buttonStyle))
            {
                _sliderDrawer?.Toggle();
            }

            DrawRect(new Rect(48, 606, RefWidth - 96, 98), new Color(0.09f, 0.10f, 0.15f, 0.92f));
            string controls =
                "PC (P1):  WASD = Move  |  Mouse Cursor = Aim  |  LMB / Space = Class Basic Attack  |  RMB / E = Class Ability  |  Shift = Dash  |  F1 = Sliders\n" +
                "SWITCH / GAMEPAD:  Stick = Move/Aim  |  South (B/A) = Basic Attack  |  North / West / ZR = Class Ability  |  East / ZL = Dash  |  + = Sliders\n" +
                "COMBAT: Melee heroes (Templar, Shadowblade) 1-SHOT KO up close! Ranged heroes (Ranger Bow, Pyromancer Fireball, Necromancer Soul Bolt) chip down 3-HP rivals from afar!";
            GUI.Label(new Rect(64, 614, RefWidth - 128, 84), controls, _smallStyle);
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

                string hpTag = f.IsAlive ? $"{f.CurrentHealth}/{f.MaxHealth}HP" : "KO";
                string devTag = (!f.IsBot && ConfigManager.Current.match.devUnkillablePlayer) ? " [GOD]" : "";
                GUI.Label(new Rect(r.x + 10, r.y + 3, r.width - 14, 20), $"{slot.Name} ({f.ClassDef.Tuning.displayName}) {hpTag}{devTag}", _smallStyle);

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
                DrawRect(new Rect(RefWidth * 0.5f - 280, RefHeight - 128, 560, 28), new Color(0.08f, 0.09f, 0.14f, 0.84f));
                GUI.Label(new Rect(RefWidth * 0.5f - 280, RefHeight - 126, 560, 24), mm.KillFeedText, _subtitleStyle);
            }

            DrawWorldHealthBars(mm);
            DrawPlayerActionDock(mm);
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
                        ? ((!f.IsBot && ConfigManager.Current.match.devUnkillablePlayer) ? new Color(0.32f, 0.94f, 1f) : new Color(0.32f, 0.92f, 0.42f))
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

            float dockW = 790f;
            float dockH = 82f;
            float dockX = (RefWidth - dockW) * 0.5f;
            float dockY = RefHeight - dockH - 12f;

            DrawRect(new Rect(dockX, dockY, dockW, dockH), new Color(0.07f, 0.08f, 0.13f, 0.88f));
            DrawRect(new Rect(dockX, dockY, dockW, 3f), cls.AccentColor);

            // Tile 1: Class Basic Attack [LMB / Space]
            Rect t1 = new Rect(dockX + 10f, dockY + 10f, 178f, 62f);
            DrawRect(t1, new Color(0.12f, 0.14f, 0.21f, 0.92f));
            float priReady = 1f - p1.PrimaryCooldownNormalized;
            string atkTitle = $"[LMB] {cls.BasicAttackName.ToUpper()}";
            string atkSub;
            if (cls.IsMelee) atkSub = "1-SHOT MELEE KO!";
            else if (cls.Archetype == AttackArchetype.RangedBow) atkSub = p1.ChargeNormalized > 0.01f ? $"Drawing {(int)(p1.ChargeNormalized * 100)}% (2 dmg!)" : "Hold to draw bow";
            else if (cls.Archetype == AttackArchetype.RangedFireball) atkSub = "Explosive splash (1 dmg)";
            else atkSub = "Homing bolt (1 dmg)";

            GUI.Label(new Rect(t1.x + 4, t1.y + 4, t1.width - 8, 20), atkTitle, _smallStyle);
            GUI.Label(new Rect(t1.x + 4, t1.y + 24, t1.width - 8, 22), atkSub, _smallStyle);
            DrawRect(new Rect(t1.x + 8, t1.y + 49, t1.width - 16, 6), new Color(0.20f, 0.22f, 0.30f));
            float atkBar = (cls.Archetype == AttackArchetype.RangedBow && p1.ChargeNormalized > 0.01f) ? p1.ChargeNormalized : priReady;
            DrawRect(new Rect(t1.x + 8, t1.y + 49, (t1.width - 16) * atkBar, 6), cls.AccentColor);

            // Tile 2: Dash [Shift]
            Rect t2 = new Rect(t1.xMax + 10f, dockY + 10f, 128f, 62f);
            DrawRect(t2, new Color(0.12f, 0.14f, 0.21f, 0.92f));
            float dashReady = 1f - p1.DashCooldownNormalized;
            GUI.Label(new Rect(t2.x + 4, t2.y + 4, t2.width - 8, 20), "[SHIFT] DASH", _smallStyle);
            GUI.Label(new Rect(t2.x + 4, t2.y + 24, t2.width - 8, 22), dashReady >= 0.99f ? "Dodge / Moats" : "Recharging...", _smallStyle);
            DrawRect(new Rect(t2.x + 8, t2.y + 49, t2.width - 16, 6), new Color(0.20f, 0.22f, 0.30f));
            DrawRect(new Rect(t2.x + 8, t2.y + 49, (t2.width - 16) * dashReady, 6), dashReady >= 0.99f ? new Color(0.65f, 0.92f, 1f) : new Color(0.45f, 0.50f, 0.62f));

            // Tile 3: Signature Class Ability [RMB / E] — prominent, crystal-clear description & live status
            Rect t3 = new Rect(t2.xMax + 10f, dockY + 8f, dockX + dockW - (t2.xMax + 20f), 66f);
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
            if (cls.Id == ClassId.Shadowblade && p1.IsShadowStrikeEmpowered)
                hint = "EMPOWERED LUNGE READY — your next 1-shot dagger strike leaps twice as far!";

            GUI.Label(new Rect(t3.x + 12, t3.y + 26, t3.width - 20, 24), hint, _bodyStyle);

            DrawRect(new Rect(t3.x + 12, t3.y + 53, t3.width - 24, 7), new Color(0.20f, 0.22f, 0.30f));
            Color barCol = activeRem > 0.05f ? new Color(1f, 0.92f, 0.35f) : (isReady ? cls.AccentColor : new Color(0.45f, 0.52f, 0.65f));
            DrawRect(new Rect(t3.x + 12, t3.y + 53, (t3.width - 24) * abilReady, 7), barCol);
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
