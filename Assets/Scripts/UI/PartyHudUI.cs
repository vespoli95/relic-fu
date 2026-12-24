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
    public partial class PartyHudUI : MonoBehaviour
    {
        private const float RefWidth = 1280f;
        private const float RefHeight = 720f;

        private ConfigSliderDrawer _sliderDrawer;
        private Texture2D _whiteTex;
        private int _focusedSlotIndex;
        private readonly Texture2D[] _cards = new Texture2D[8];
        private Texture2D _citadel;
        private bool _pickingArena;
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
            if (MatchManager.Instance.State == MatchState.Title)
            {
                UpdateTitle();
                return;
            }
            if (_battle != null) Destroy(_battle.gameObject);

            if (UpdateOnline() || UpdateOnlineFight()) return;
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
            if (HumanInputSource.WasMenuTogglePressed() && !IsOnlineGuest)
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
            if (WasEscapePressed()) { ReturnToMainMenu(); return; }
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

        private void OnGUI()
        {
            if (MatchManager.Instance == null || (_sliderDrawer != null && _sliderDrawer.IsOpen)) return;
            PrepareHud();

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(Screen.width / RefWidth, Screen.height / RefHeight, 1f));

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
