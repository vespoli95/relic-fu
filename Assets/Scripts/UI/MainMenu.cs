using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    // The main menu: a local game, an online one or the tutorial. It opens over the title brawl after "Press any button",
    // and again when players leave the lobby or an online game.
    public partial class PartyHudUI
    {
        private const int PickLocal = 0, PickOnline = 1, PickTutorial = 2, PickSettings = 3, PickLegal = 4, PickQuit = 5, PickLanguage = 6;
        private const float MenuFade = .25f;

        private bool _menuOpen, _menuReturning, _wantsOnline, _wantsTutorial, _onPad;
        private int _menuPick;
        private float _menuTime;

        private void OpenMainMenu()
        {
            _menuOpen = true;
            _menuTime = 0;
            if (PersonalSettings.Current.tutorialShown) return;
            _tutorialGlows = true;
            PersonalSettings.Current.tutorialShown = true;
            PersonalSettings.Save();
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
            var input = MenuInput.Read();
            // Both axes follow the list. Keep left/right for players used to the two cards.
            int step = input.Y != 0 ? -input.Y : input.X;
            if (step != 0) MenuInput.Move(ref _menuPick, NextLink(step));
            _onPad = input.OnPad;
            if (input.Confirm) ChooseFromMenu(_menuPick);
            _onPad = false;
        }

        private int NextLink(int step)
        {
            int next = Mathf.Clamp(_menuPick+step,PickLocal,PickLanguage);
#if !UNITY_STANDALONE
            if (next == PickQuit) next += step;
#endif
            return next;
        }

        private void ChooseFromMenu(int pick)
        {
            if (_titleFade >= 0) return;
            SoundFX.Menu(MenuCue.Confirm);
            if (pick == PickQuit) { Application.Quit(); return; }
            if (pick == PickSettings) { OpenSettings(); return; }
            if (pick == PickLanguage) { OpenSettings(SettingsMenu.Page.Screen); return; }
            if (pick == PickLegal) { OpenLegal(LegalPage.Credits); return; }
            _wantsOnline = pick == PickOnline;
            _wantsTutorial = pick == PickTutorial;
            if (_wantsTutorial) _tutorialGlows = false;
            _tutorialOnPad = _onPad;
            _titleFade = 0;
        }

        // Called as the fade reaches black.
        private void LeaveMainMenu()
        {
            _menuOpen = false;
            if (_wantsTutorial)
            {
                _wantsTutorial = false;
                MatchManager.Instance.StartTutorial(_tutorialOnPad);
                return;
            }
            MatchManager.Instance.OpenLobby();
            if (_wantsOnline && Online != null) OpenOnlinePanel();
            _wantsOnline = false;
        }

        private const float LeafWidth = 510;

        private void DrawMainMenu(float shown)
        {
            var matrix = GUI.matrix;
            bool active = GUI.enabled;
            GUI.matrix = matrix * Matrix4x4.Translate(new Vector3(LeafWidth*(shown-1),0,0));
            GUI.enabled = active && shown >= 1 && _titleFade < 0;

            Chronicle(new Rect(0,0,LeafWidth,RefHeight),132,0);
            Binding(LeafWidth);
            Text(new Rect(128,32,342,90),Words.Raw("Relic Rumble"),58,BlueInk,TextAnchor.MiddleLeft,_grenze);
            DrawRect(new Rect(130,127,332,2),Scarlet);
            MainChoice(PickLocal,155,"Local game","Everyone on this PC, with keyboards, gamepads, phones and bots.");
            MainChoice(PickOnline,270,"Play online","Each friend on their own PC. Create a private game or enter a code.");
            DrawRect(new Rect(130,389,332,1),Hairline);
            MenuLink(PickTutorial,418,"Tutorial");
            MenuLink(PickSettings,466,"Settings");
            MenuLink(PickLegal,514,"Credits & legal");
#if UNITY_STANDALONE
            MenuLink(PickQuit,562,"Quit");
#endif
            MenuLink(PickLanguage,636,Words.Raw(Words.Languages[Words.Index].Name));
            GUI.enabled = active;
            GUI.matrix = matrix;
            if (_menuReturning && shown < 1) DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,1-shown));
            else _menuReturning = false;
        }

        private void MenuLink(int pick, float y, string label)
        {
            var r = new Rect(130,y,255,40);
            Hover(pick,r);
            bool glow = pick == PickTutorial && _tutorialGlows;
            if (glow) DrawTutorialGlow(r,false);
            if (WoodButton(r,label,18,focused:_menuPick == pick)) ChooseFromMenu(pick);
            if (glow) DrawTutorialGlow(r,true);
        }

        private void MainChoice(int pick, float y, string title, string what)
        {
            var board = new Rect(130,y,332,52);
            Hover(pick,board);
            bool selected = _menuPick == pick;
            if (WoodButton(board,title,29,red:selected,focused:selected,font:_grenze)) ChooseFromMenu(pick);
            Text(new Rect(131,y+56,338,53),what,17,BlueInk,TextAnchor.UpperLeft,_medium,true);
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
    }
}
