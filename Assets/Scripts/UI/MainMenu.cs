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
            bool bottom = _menuPick >= PickTutorial;
            if (input.Y < 0 && !bottom) _menuPick = PickTutorial;
            else if (input.Y > 0 && bottom) _menuPick = PickLocal;
            else if (input.X != 0 && bottom) _menuPick = NextLink(input.X);
            else if (input.X != 0) _menuPick = input.X < 0 ? PickLocal : PickOnline;
            _onPad = input.OnPad;
            if (input.Confirm) ChooseFromMenu(_menuPick);
            _onPad = false;
        }

        private int NextLink(int step)
        {
            int next = Mathf.Clamp(_menuPick+step,PickTutorial,PickLanguage);
#if !UNITY_STANDALONE
            if (next == PickQuit) next += step;
#endif
            return next;
        }

        private void ChooseFromMenu(int pick)
        {
            if (_titleFade >= 0) return;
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

        private void DrawMainMenu()
        {
            float shown = Mathf.Clamp01(_menuTime/MenuFade);
            var tint = GUI.color;
            bool active = GUI.enabled;
            GUI.color = new Color(1,1,1,shown);
            GUI.enabled = shown >= 1 && _titleFade < 0;
            MenuCard(PickLocal,new Rect(226,244,400,172),"Local game","Everyone on this PC, with keyboards, gamepads, phones and bots.");
            MenuCard(PickOnline,new Rect(654,244,400,172),"Play online","Each friend on their own PC. Create a private game or enter a code.");
            if (_tutorialGlows) DrawTutorialGlow(LinkAt(299),false);
            MenuLink(PickTutorial,299,"Tutorial");
            if (_tutorialGlows) DrawTutorialGlow(LinkAt(299),true);
            MenuLink(PickSettings,473,"Settings");
            MenuLink(PickLegal,647,"Credits & legal");
#if UNITY_STANDALONE
            MenuLink(PickQuit,821,"Quit");
#endif
            // Under its own name, so people can find it in any language.
            MenuLink(PickLanguage,1096,Words.Raw(Words.Languages[Words.Index].Name));
            GUI.enabled = active;
            GUI.color = tint;
            // Covers the jump from the lobby back to the title.
            if (_menuReturning && shown < 1) DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,1-shown));
            else _menuReturning = false;
        }

        private static Rect LinkAt(float x) => new(x,640,160,40);

        private void MenuLink(int pick, float x, string label)
        {
            var r = LinkAt(x);
            Hover(pick,r);
            if (ActionButton(r,label)) ChooseFromMenu(pick);
            if (_menuPick == pick) Outline(r,Gold,2);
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
    }
}
