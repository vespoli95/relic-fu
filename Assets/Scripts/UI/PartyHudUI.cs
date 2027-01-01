using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RelicRumble.UI
{
    /// <summary>
    /// Resolution-independent (720p Switch handheld & 1080p docked/desktop) UI for:
    /// - 8-Slot Couch Party Class Selection Lobby with FFA/Teams & Arena Picker
    /// - Live Round HUD (score pips, the relic each fighter has, ability & dash bars, kill feed)
    /// - Match Victory overlay with Party Awards & instant rematch
    /// </summary>
    public partial class PartyHudUI : MonoBehaviour
    {
        private const float RefWidth = 1280f;
        private const float RefHeight = 720f;

        private SettingsMenu _settings;
        private Texture2D _whiteTex;
        private int _focusedSlotIndex;
        private bool _pickingArena;
        // Space and A are also jump and attack, so the results ignore them for a moment.
        private const float ResultsPause = 1.5f;
        private float _resultsSince;
        private static readonly Color Gold = new(.93f, .73f, .35f);

        private void Awake()
        {
            useGUILayout = false; // Everything has a fixed place, so Unity can skip a pass over the whole screen.
            _settings = GetComponent<SettingsMenu>();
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
            if (MatchManager.Instance.State != MatchState.Lobby)
            {
                _pickingArena = false;
                _lobbySheet = LobbySheet.None;
            }
            if (MatchManager.Instance.State != MatchState.MatchOver) _resultsSince = Time.unscaledTime;
            if (_legalOpen) { UpdateLegal(); return; }
            if (_settings != null && _settings.IsOpen)
            {
                if (IsOnlineGuest) OnlineWatch.HandsOff = true;
                if (!_settings.CapturesInput && (HumanInputSource.WasMenuTogglePressed() || WasPadSelectPressed())) _settings.SetOpen(false);
                else _settings.ReadKeys();
                return;
            }
            if (_noticeThen != null) { UpdateNotice(); return; }
            if (UpdateShows) { UpdateUpdate(); return; }
            _updateShown = false;
            if (MatchManager.Instance.State == MatchState.Title)
            {
                UpdateTitle();
                return;
            }
            if (_battle != null) Destroy(_battle.gameObject);
            if (UpdateTutorial()) return;

            if (UpdateOnline()) return;
            // Guests keep their own settings but can't tune the host's rules.
            if (IsOnlineGuest && (HumanInputSource.WasMenuTogglePressed() || WasPadSelectPressed())) { OpenSettings(); return; }
            if (UpdateOnlineFight()) return;
            if (_pickingArena)
            {
                if (WasEscapePressed()) { SoundFX.Menu(MenuCue.Back); _pickingArena = false; }
                return;
            }
            if (_lobbySheet != LobbySheet.None)
            {
                if (WasEscapePressed()) { SoundFX.Menu(MenuCue.Back); _lobbySheet = LobbySheet.None; }
                return;
            }
            if (MatchManager.Instance.State == MatchState.Lobby && PhoneRoom.Instance != null && PhoneRoom.Instance.Visible)
            {
                if (WasEscapePressed()) { SoundFX.Menu(MenuCue.Back); PhoneRoom.Instance.Visible = false; }
                return;
            }
            if (HumanInputSource.WasMenuTogglePressed()) { OpenSettings(SettingsMenu.Page.Tuning); return; }
            if (WasPadSelectPressed()) { OpenSettings(); return; }

            var mm = MatchManager.Instance;
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                var pad = Gamepad.all[i];
                if (mm.State != MatchState.Lobby)
                {
                    if (pad.startButton.wasPressedThisFrame) TogglePause(mm);
                    continue;
                }
                var slot = mm.Slots.Find(s => s.Pad == i);
                if (slot == null)
                {
                    if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
                    {
                        mm.JoinPad(i);
                        if (mm.Slots.Exists(s => s.Pad == i)) SoundFX.Menu(MenuCue.Confirm);
                    }
                    continue;
                }
                if (pad.dpad.left.wasPressedThisFrame) CycleClass(slot.SlotIndex, -1);
                if (pad.dpad.right.wasPressedThisFrame) CycleClass(slot.SlotIndex, 1);
                if (pad.buttonWest.wasPressedThisFrame && MatchManager.CanEdit(slot))
                {
                    mm.ToggleSlotTeam(slot.SlotIndex);
                    SoundFX.Menu(MenuCue.Move);
                }
                if (pad.buttonEast.wasPressedThisFrame)
                {
                    mm.Remove(slot);
                    if (!slot.IsJoined) SoundFX.Menu(MenuCue.Back);
                }
                if (pad.startButton.wasPressedThisFrame) StartPartyMatch();
            }
            if (mm.State == MatchState.Lobby)
            {
                HandleLobbyShortcuts();
            }
            else if (MatchManager.Instance.State == MatchState.MatchOver)
            {
                if (WasEscapePressed()) { SoundFX.Menu(MenuCue.Back); mm.ReturnToLobby(); }
                else if (Time.unscaledTime - _resultsSince > ResultsPause && WasConfirmPressed()) { SoundFX.Menu(MenuCue.Confirm); mm.StartNewMatch(); }
            }
            else
            {
                if (WasEscapePressed()) TogglePause(mm);
            }
        }

        private void OpenSettings(SettingsMenu.Page page = SettingsMenu.Page.Sound) => _settings?.SetOpen(true, page);

        private static bool WasPadSelectPressed()
        {
            foreach (var pad in Gamepad.all)
                if (pad.selectButton.wasPressedThisFrame) return true;
            return false;
        }

        private static void TogglePause(MatchManager match)
        {
            bool paused = match.IsPaused;
            match.Pause(!paused);
            if (match.IsPaused != paused) SoundFX.Menu(paused ? MenuCue.Back : MenuCue.Confirm);
        }

        private static void CycleClass(int index, int delta)
        {
            var match = MatchManager.Instance;
            if (!MatchManager.CanEdit(match.Slots[index])) return;
            match.CycleSlotClass(index, delta);
            SoundFX.Menu(MenuCue.Move);
        }

        private static void StartPartyMatch()
        {
            var match = MatchManager.Instance;
            match.StartFromLobby();
            if (match.State != MatchState.Lobby) SoundFX.Menu(MenuCue.Confirm);
        }

        private void HandleLobbyShortcuts()
        {
            var slots = MatchManager.Instance.Slots;
            int targetSlot = (_focusedSlotIndex >= 0 && _focusedSlotIndex < slots.Count && slots[_focusedSlotIndex].IsJoined) ? _focusedSlotIndex : 0;
            if (WasEscapePressed())
            {
                if (!IsOnline) SoundFX.Menu(MenuCue.Back);
                ReturnToMainMenu();
                return;
            }
            if (WasLeftPressed()) CycleClass(targetSlot, -1);
            if (WasRightPressed()) CycleClass(targetSlot, 1);
            if (WasConfirmPressed()) StartPartyMatch();
        }

        private bool WasLeftPressed()
        {
            bool kb = Keyboard.current != null && (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame);
            return kb;
        }

        private bool WasRightPressed()
        {
            bool kb = Keyboard.current != null && (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame);
            return kb;
        }

        private bool WasConfirmPressed()
        {
            bool kb = Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame);
            bool pad = MatchManager.Instance.State == MatchState.MatchOver && Gamepad.all.Count > 0 && Gamepad.all[0].buttonSouth.wasPressedThisFrame;
            return kb || pad;
        }

        private bool WasEscapePressed()
        {
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        }

#if UNITY_STANDALONE
        private static void ToggleFullscreen()
        {
            var mine = PersonalSettings.Current;
            mine.fullscreen = !Screen.fullScreen;
            mine.ApplyScreen();
            PersonalSettings.Save();
        }

        private static bool WasFullscreenTogglePressed()
        {
            return Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame;
        }
#endif

        private void OnGUI()
        {
            if (MatchManager.Instance == null || (_settings != null && _settings.IsOpen)) return;
            PrepareHud();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

            TrackMenuPointer();
            if (_legalOpen || _noticeThen != null || UpdateShows)
            {
                if (_legalOpen) DrawLegal();
                else if (_noticeThen != null) DrawNotice();
                else DrawUpdate();
                DrawTitleFade();
                GUI.matrix = prevMatrix;
                return;
            }

            switch (MatchManager.Instance.State)
            {
                case MatchState.Title:
                    DrawTitle();
                    break;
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

            float dark = MatchManager.Instance.RoundFade;
            if (dark > 0) DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,Mathf.SmoothStep(0,1,dark)));
            if (_leaving) DrawLeaving();
            else if (MatchManager.Instance.IsPaused) DrawPause();
            DrawTitleFade();
            GUI.matrix = prevMatrix;
        }

        internal void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * prev.a);
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = prev;
        }

        private void DrawPortrait(Rect area, ClassId id)
        {
            var model = ClassPortraitStudio.Instance?.GetPortrait(id);
            if (model != null) GUI.DrawTexture(area, model, ScaleMode.ScaleToFit);
        }
    }
}
