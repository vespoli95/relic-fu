using RelicFu.Config;
using RelicFu.Core;
using RelicFu.Net;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.UI
{
    // The main menu: a local game or an online one. It opens over the title brawl after "Press any button",
    // and again when players leave the lobby or an online game.
    public partial class PartyHudUI
    {
        private const int PickLocal = 0, PickOnline = 1, PickQuit = 2;
        private const float MenuFade = .25f;

        private bool _menuOpen, _menuReturning, _wantsOnline;
        private int _menuPick;
        private float _menuTime;

        private void OpenMainMenu()
        {
            _menuOpen = true;
            _menuTime = 0;
        }

        /// <summary>Goes from the lobby back to the main menu. Online games have to be left first.</summary>
        private void ReturnToMainMenu()
        {
            if (IsOnline) return;
            MatchManager.Instance.OpenMenu();
            if (MatchManager.Instance.State != MatchState.Title) return;
            _onlineOpen = false;
            _titleFade = -1;
            // Skip the opening, so the fighters are already brawling.
            _titleTime = Mathf.Max(_titleTime,ConfigManager.Current.title.introSeconds+2);
            _menuReturning = true;
            OpenMainMenu();
        }

        private void UpdateMainMenu(float dt)
        {
            _menuTime += dt;
            // The press that opened the menu must not also choose something.
            if (_menuTime < MenuFade) return;
            var (x,y,confirm) = ReadMenuInput();
            if (y < 0) _menuPick = PickQuit;
            else if (y > 0 && _menuPick == PickQuit) _menuPick = PickLocal;
            if (x != 0) _menuPick = x < 0 ? PickLocal : PickOnline;
            if (confirm) ChooseFromMenu(_menuPick);
        }

        private void ChooseFromMenu(int pick)
        {
            if (_titleFade >= 0) return;
            if (pick == PickQuit) { Application.Quit(); return; }
            _wantsOnline = pick == PickOnline;
            _titleFade = 0;
        }

        // Called as the fade reaches black.
        private void LeaveMainMenu()
        {
            _menuOpen = false;
            MatchManager.Instance.OpenLobby();
            if (_wantsOnline && Online != null) OpenOnlinePanel();
            _wantsOnline = false;
        }

        private void DrawMainMenu()
        {
            float shown = Mathf.Clamp01(_menuTime/MenuFade);
            var tint = GUI.color;
            bool active = GUI.enabled;
            GUI.color = new Color(1,1,1,shown);
            GUI.enabled = shown >= 1 && _titleFade < 0;
            MenuCard(PickLocal,new Rect(226,244,400,172),"Local game","Everyone on this PC, with keyboards, gamepads, phones and bots.");
            MenuCard(PickOnline,new Rect(654,244,400,172),"Play online","Each friend on their own PC. Create a private game or enter a code.");
#if UNITY_STANDALONE
            var quit = new Rect(560,640,160,40);
            Hover(PickQuit,quit);
            if (ActionButton(quit,"Quit")) ChooseFromMenu(PickQuit);
            if (_menuPick == PickQuit) Outline(quit,Gold,2);
#endif
            GUI.enabled = active;
            GUI.color = tint;
            // Covers the jump from the lobby back to the title.
            if (_menuReturning && shown < 1) DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,1-shown));
            else _menuReturning = false;
        }

        private void MenuCard(int pick, Rect r, string title, string what)
        {
            Hover(pick,r);
            // The picked card is lit and a little larger. The other sits in shadow.
            bool picked = _menuPick == pick;
            var tint = GUI.color;
            float grow = picked ? 9 : 0, light = picked ? 1 : .68f;
            GUI.color = new Color(light,light,light,tint.a);
            Frame("Paper",new Rect(r.x-grow,r.y-grow,r.width+grow*2,r.height+grow*2));
            GUI.color = tint;
            Text(new Rect(r.x+20,r.y+17,r.width-40,60),title,44,picked ? Rubric : Ink,font:_grenze);
            Text(new Rect(r.x+44,r.y+82,r.width-88,58),what,19,picked ? InkMid : Ink,TextAnchor.UpperCenter,_medium,true);
            if (GUI.Button(r,GUIContent.none,GUIStyle.none)) ChooseFromMenu(pick);
        }

        // The mouse only takes over when it moves, so it doesn't fight the arrow keys.
        private Vector2 _menuMouse;
        private void Hover(int pick, Rect r)
        {
            var mouse = Event.current.mousePosition;
            if (!GUI.enabled || !r.Contains(mouse) || (mouse-_menuMouse).magnitude < .5f) return;
            _menuPick = pick;
            _menuMouse = mouse;
        }

        private static (int x, int y, bool confirm) ReadMenuInput()
        {
#if ENABLE_INPUT_SYSTEM
            int x = 0, y = 0;
            bool confirm = false;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) x = -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) x = 1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) y = -1;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) y = 1;
                confirm = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            }
            foreach (var pad in Gamepad.all)
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) x = -1;
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) x = 1;
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) y = -1;
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) y = 1;
                confirm |= pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            }
            return (x,y,confirm);
#else
            int Axis(KeyCode more, KeyCode less) => UnityEngine.Input.GetKeyDown(more) ? 1 : UnityEngine.Input.GetKeyDown(less) ? -1 : 0;
            return (Axis(KeyCode.RightArrow,KeyCode.LeftArrow),Axis(KeyCode.UpArrow,KeyCode.DownArrow),
                UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.Space));
#endif
        }
    }
}
