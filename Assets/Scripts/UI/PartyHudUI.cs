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
        private GUIStyle _codexNameStyle;
        private GUIStyle _codexBodyStyle;
        private GUIStyle _codexSubStyle;
        private bool _stylesReady;
        private int _focusedSlotIndex;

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
            var slots = MatchManager.Instance.Slots;
            int targetSlot = (_focusedSlotIndex >= 0 && _focusedSlotIndex < slots.Count && slots[_focusedSlotIndex].IsJoined) ? _focusedSlotIndex : 0;
            if (WasLeftPressed()) MatchManager.Instance.CycleSlotClass(targetSlot, -1);
            if (WasRightPressed()) MatchManager.Instance.CycleSlotClass(targetSlot, 1);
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

            _codexNameStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _codexNameStyle.normal.textColor = new Color(1f, 0.96f, 0.86f);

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
            var slots = MatchManager.Instance.Slots;
            if (_focusedSlotIndex < 0 || _focusedSlotIndex >= slots.Count || !slots[_focusedSlotIndex].IsJoined)
                _focusedSlotIndex = 0;

            var focusedSlot = slots[_focusedSlotIndex];
            var focusedDef = ClassCatalog.Get(focusedSlot.SelectedClass);
            var focusedTuning = focusedDef.Tuning;

            DrawRect(new Rect(0, 0, RefWidth, RefHeight), new Color(0.05f, 0.06f, 0.10f, 0.86f));

            // 1. Single-Row Top Bar (y: 12..56)
            DrawRect(new Rect(18, 12, RefWidth - 36, 46), new Color(0.09f, 0.11f, 0.17f, 0.94f));
            GUI.Label(new Rect(30, 13, 210, 44), "RELIC FU", _titleStyle);

            string modeTxt = cfg.match.teamMode ? "MODE: TEAMS (SUN/MOON)" : "MODE: FREE-FOR-ALL";
            if (GUI.Button(new Rect(248, 19, 184, 32), modeTxt, _buttonStyle))
            {
                cfg.match.teamMode = !cfg.match.teamMode;
                ConfigManager.NotifyLiveEdit();
            }

            string arenaTxt = cfg.arena.arenaPreset == 0
                ? "ARENA: ROTATE ALL 4"
                : $"ARENA: {ArenaBuilder.GetThemeName(cfg.arena.arenaPreset).ToUpper()}";
            if (GUI.Button(new Rect(440, 19, 240, 32), arenaTxt, _buttonStyle))
            {
                cfg.arena.arenaPreset = (cfg.arena.arenaPreset + 1) % 5;
                ConfigManager.NotifyLiveEdit();
                ArenaBuilder.Instance?.BuildArena(1);
            }

            string shrineTxt = cfg.match.enableRelicShrines ? "SHRINES: ON" : "SHRINES: OFF";
            if (GUI.Button(new Rect(688, 19, 122, 32), shrineTxt, _buttonStyle))
            {
                cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
                ConfigManager.NotifyLiveEdit();
            }

            string ptsTxt = $"WIN SCORE: {cfg.match.pointsToWin}";
            if (GUI.Button(new Rect(818, 19, 126, 32), ptsTxt, _buttonStyle))
            {
                cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 3 : cfg.match.pointsToWin + 1;
                ConfigManager.NotifyLiveEdit();
            }

#if UNITY_STANDALONE
            string fsLabel = Screen.fullScreen ? "WINDOWED" : "FULLSCREEN";
            if (GUI.Button(new Rect(960, 19, 132, 32), fsLabel, _buttonStyle))
            {
                ToggleFullscreen();
            }
#if !UNITY_EDITOR
            if (GUI.Button(new Rect(1100, 19, 140, 32), "QUIT", _buttonStyle))
            {
                Application.Quit();
            }
#endif
#endif

            // 2. Left Champion Spotlight & Codex Panel (x: 20, y: 68, w: 790, h: 556)
            Rect spotRect = new Rect(20, 68, 790, 556);
            DrawRect(spotRect, new Color(0.08f, 0.10f, 0.16f, 0.94f));
            DrawRect(new Rect(spotRect.x, spotRect.y, spotRect.width, 4f), focusedDef.AccentColor);

            // Keep all seven class names readable at the reference resolution.
            var allClasses = ClassCatalog.All;
            float crestGap = 8f;
            const int columns = 4;
            float crestW = (spotRect.width - 28f - crestGap * (columns - 1)) / columns;
            for (int c = 0; c < allClasses.Count; c++)
            {
                var def = allClasses[c];
                bool isSel = def.Id == focusedDef.Id;
                Rect cRect = new Rect(spotRect.x + 14 + (c % columns) * (crestW + crestGap), spotRect.y + 8 + (c / columns) * 26, crestW, 24);
                Color prevBg = GUI.backgroundColor;
                if (isSel) GUI.backgroundColor = Color.Lerp(Color.white, def.AccentColor, 0.55f);
                if (GUI.Button(cRect, $"{def.Tuning.displayName.ToUpper()} ({(def.IsMelee ? "M" : "R")})", _buttonStyle))
                {
                    MatchManager.Instance.SetSlotClass(_focusedSlotIndex, def.Id);
                }
                GUI.backgroundColor = prevBg;
            }

            // Large 3D Portrait Stage
            Rect bigPort = new Rect(spotRect.x + 16, spotRect.y + 62, 286, 476);
            DrawRect(new Rect(bigPort.x - 2, bigPort.y - 2, bigPort.width + 4, bigPort.height + 4), focusedDef.AccentColor);
            DrawRect(bigPort, new Color(0.06f, 0.08f, 0.13f, 1f));
            Texture bigTex = ClassPortraitStudio.Instance != null ? ClassPortraitStudio.Instance.GetPortrait(focusedSlot.SelectedClass) : null;
            if (bigTex != null)
            {
                GUI.DrawTexture(new Rect(bigPort.x + 6, bigPort.y + 44, bigPort.width - 12, bigPort.height - 96), bigTex, ScaleMode.ScaleAndCrop);
            }
            DrawRect(new Rect(bigPort.x + 8, bigPort.y + 8, bigPort.width - 16, 28), new Color(0.05f, 0.06f, 0.10f, 0.85f));
            GUI.Label(new Rect(bigPort.x + 8, bigPort.y + 8, bigPort.width - 16, 28), $"EDITING: {focusedSlot.Name.ToUpper()}", _smallStyle);

            Color archCol = focusedDef.IsMelee ? new Color(0.84f, 0.22f, 0.20f, 0.92f) : new Color(0.16f, 0.56f, 0.34f, 0.92f);
            DrawRect(new Rect(bigPort.x + 8, bigPort.yMax - 36, bigPort.width - 16, 28), archCol);
            GUI.Label(new Rect(bigPort.x + 8, bigPort.yMax - 36, bigPort.width - 16, 28), focusedDef.Id == ClassId.Templar
                ? "MELEE • 1-SHOT KO STRIKES" : focusedDef.IsMelee ? "MELEE • 2 DAMAGE"
                : focusedDef.Id == ClassId.Ranger ? "RANGED • 1–2 DAMAGE" : "RANGED • 1 DAMAGE", _smallStyle);

            // Codex Details Right Side
            float cx = bigPort.xMax + 18f;
            float cw = spotRect.xMax - cx - 16f;
            float cy = spotRect.y + 62f;

            GUI.Label(new Rect(cx, cy, cw, 34), focusedTuning.displayName.ToUpper(), _codexNameStyle);
            Color prevCol = GUI.color;
            GUI.color = focusedDef.AccentColor;
            GUI.Label(new Rect(cx, cy + 34, cw, 22), focusedTuning.title.ToUpper(), _codexSubStyle);
            GUI.color = prevCol;
            GUI.Label(new Rect(cx, cy + 58, cw, 48), focusedDef.LoreBlurb, _codexBodyStyle);

            // Weapon & Stats Box
            DrawRect(new Rect(cx, cy + 110, cw, 54), new Color(0.06f, 0.08f, 0.13f, 0.92f));
            GUI.Label(new Rect(cx + 12, cy + 114, cw - 24, 22), $"WEAPON: {focusedTuning.weaponName}", _codexSubStyle);
            GUI.Label(new Rect(cx + 12, cy + 137, cw - 24, 22), $"Move: {focusedTuning.moveSpeedMultiplier:0.00}x   •   Tempo: {focusedTuning.attackSpeedMultiplier:0.00}x   •   Cooldown: {focusedTuning.abilityCooldown:0.0}s", _smallStyle);

            // Primary Attack Box
            DrawRect(new Rect(cx, cy + 174, cw, 134), new Color(0.07f, 0.09f, 0.14f, 0.94f));
            GUI.Label(new Rect(cx + 14, cy + 182, cw - 28, 24), $"[LMB]  {focusedDef.BasicAttackName.ToUpper()}", _codexSubStyle);
            GUI.Label(new Rect(cx + 14, cy + 212, cw - 28, 86), focusedDef.BasicAttackSummary, _codexBodyStyle);

            // Signature Ability Box
            DrawRect(new Rect(cx, cy + 318, cw, 158), new Color(focusedDef.AccentColor.r * 0.14f, focusedDef.AccentColor.g * 0.14f, focusedDef.AccentColor.b * 0.14f, 0.94f));
            DrawRect(new Rect(cx, cy + 318, cw, 4f), focusedDef.AccentColor);
            GUI.Label(new Rect(cx + 14, cy + 328, cw - 28, 24), $"[RMB / E]  {focusedTuning.abilityName.ToUpper()}  •  {focusedDef.AbilityRoleTag}", _codexSubStyle);
            GUI.Label(new Rect(cx + 14, cy + 358, cw - 28, 108), focusedTuning.abilityDescription, _codexBodyStyle);

            // 3. Right Party Roster Panel (x: 826, y: 68, w: 434, h: 556)
            Rect rosterRect = new Rect(826, 68, 434, 556);
            DrawRect(rosterRect, new Color(0.08f, 0.10f, 0.16f, 0.94f));
            int joinedCount = 0;
            for (int i = 0; i < slots.Count; i++) if (slots[i].IsJoined) joinedCount++;
            GUI.Label(new Rect(rosterRect.x + 14, rosterRect.y + 8, rosterRect.width - 28, 26), $"PARTY ROSTER  ({joinedCount} / 6 FIGHTERS)", _headerStyle);

            float rowY = rosterRect.y + 40f;
            float rowH = 80f;
            float rowGap = 6f;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var cls = ClassCatalog.Get(slot.SelectedClass);
                Rect r = new Rect(rosterRect.x + 12, rowY + i * (rowH + rowGap), rosterRect.width - 24, rowH);

                if (!slot.IsJoined)
                {
                    if (GUI.Button(r, $"+ ADD FIGHTER (SLOT {i + 1})", _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotMode(i);
                        _focusedSlotIndex = i;
                    }
                    continue;
                }

                bool isFocus = i == _focusedSlotIndex;
                DrawRect(r, isFocus ? new Color(0.14f, 0.18f, 0.28f, 0.98f) : new Color(0.11f, 0.13f, 0.20f, 0.94f));
                DrawRect(new Rect(r.x, r.y, 5f, r.height), cls.AccentColor);

                // Thumbnail portrait (click to focus)
                Rect thumbR = new Rect(r.x + 12, r.y + 10, 60, 60);
                Texture tTex = ClassPortraitStudio.Instance != null ? ClassPortraitStudio.Instance.GetPortrait(slot.SelectedClass) : null;
                if (tTex != null) GUI.DrawTexture(thumbR, tTex, ScaleMode.ScaleAndCrop);
                if (GUI.Button(new Rect(r.x + 8, r.y + 6, 150, 32), $"{slot.Name}{(i == 0 ? " (HOST)" : "")}", _buttonStyle))
                {
                    _focusedSlotIndex = i;
                }

                if (i > 0)
                {
                    if (GUI.Button(new Rect(r.x + 164, r.y + 8, 76, 26), slot.IsBot ? "AI BOT" : "HUMAN", _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotMode(i);
                    }
                }

                if (cfg.match.teamMode)
                {
                    Color prevTeamBg = GUI.backgroundColor;
                    GUI.backgroundColor = slot.TeamIndex == 0 ? new Color(1f, 0.8f, 0.25f) : new Color(0.3f, 0.75f, 1f);
                    if (GUI.Button(new Rect(r.x + 246, r.y + 8, 70, 26), slot.TeamIndex == 0 ? "SUN" : "MOON", _buttonStyle))
                    {
                        MatchManager.Instance.ToggleSlotTeam(i);
                    }
                    GUI.backgroundColor = prevTeamBg;
                }

                if (GUI.Button(new Rect(r.x + 80, r.y + 42, 34, 28), "<", _buttonStyle))
                {
                    _focusedSlotIndex = i;
                    MatchManager.Instance.CycleSlotClass(i, -1);
                }
                GUI.Label(new Rect(r.x + 118, r.y + 42, 160, 28), cls.Tuning.displayName.ToUpper(), _headerStyle);
                if (GUI.Button(new Rect(r.x + 282, r.y + 42, 34, 28), ">", _buttonStyle))
                {
                    _focusedSlotIndex = i;
                    MatchManager.Instance.CycleSlotClass(i, 1);
                }
            }

            // 4. Bottom Action Bar (y: 636..704)
            DrawRect(new Rect(20, 636, RefWidth - 40, 68), new Color(0.09f, 0.11f, 0.17f, 0.94f));
            GUI.Label(new Rect(36, 644, 710, 52), "WASD Move  •  Mouse Aim  •  LMB Attack  •  Space Jump/Flip  •  RMB/E Ability  •  Shift Dash  •  A/D Switch Champ", _smallStyle);

            if (GUI.Button(new Rect(760, 646, 210, 48), "CONFIG SLIDERS (F1)", _buttonStyle))
            {
                _sliderDrawer?.Toggle();
            }
            if (GUI.Button(new Rect(986, 644, 256, 52), "START BRAWL (ENTER)", _accentButtonStyle))
            {
                MatchManager.Instance.StartNewMatch();
            }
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
            if (cls.Id == ClassId.Templar || p1.IsAmbushReady) atkSub = "1-SHOT MELEE KO!";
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
