using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    // The Play online panel: create a private game, enter a friend's code, or see the code of the current game.
    // Also what a guest sees in place of the host's pause and lobby buttons during a match.
    public partial class PartyHudUI
    {
        private bool _onlineOpen, _leaving;
        private OnlineStatus _onlineSeen;
        private string _onlineName, _onlineCode = "";
        private GUIStyle _fieldText;

        private static OnlineRoom Online => OnlineRoom.Instance;
        private static bool IsOnline => Online != null && (Online.IsHost || Online.IsGuest);
        private static bool IsOnlineGuest => Online != null && Online.IsGuest;

        /// <summary>Follows the connection. Returns true while the panel has the keyboard.</summary>
        private bool UpdateOnline()
        {
            if (Online == null) return false;
            if (Online.Status != _onlineSeen)
            {
                // Guests go straight to the lobby. A game that ends brings the panel back to say why.
                if (Online.IsGuest) { _onlineOpen = false; _focusedSlotIndex = Online.OwnSeat; }
                if (Online.Status == OnlineStatus.Off && Online.Notice != null) _onlineOpen = true;
                _onlineSeen = Online.Status;
            }
            if (MatchManager.Instance.State != MatchState.Lobby) _onlineOpen = false;
            bool open = _onlineOpen;
            if (open && WasEscapePressed()) CloseOnlinePanel();
            return open;
        }

        /// <summary>During a match, a guest can only stay or leave. Returns true if that is the case.</summary>
        private bool UpdateOnlineFight()
        {
            bool watching = IsOnlineGuest && MatchManager.Instance.State != MatchState.Lobby;
            if (!watching) _leaving = false;
            else if (WasEscapePressed() || WasPadStartPressed()) _leaving = !_leaving;
            OnlineWatch.HandsOff = _leaving;
            return watching;
        }

        private static bool WasPadStartPressed()
        {
            foreach (var pad in UnityEngine.InputSystem.Gamepad.all)
                if (pad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        // The fight goes on behind this.
        private void DrawLeaving()
        {
            DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.06f,.03f,.015f,.6f));
            Frame("Scroll",new Rect(370,232,540,92));
            Text(new Rect(390,240,500,42),"Leave the game?",36,Rubric,font:_grenze);
            Text(new Rect(392,279,496,28),Words.Pack("A bot will fight for you. Code {0} lets you back in.",Words.Raw(Online.Code)),17,Dark,font:_italic);
            if (ActionButton(new Rect(424,351,208,44),"Keep playing",true)) _leaving = false;
            if (ActionButton(new Rect(648,351,208,44),"Leave game")) LeaveFight();
            if (ActionButton(new Rect(536,404,208,44),"Settings")) OpenSettings();
        }

        private void LeaveFight()
        {
            _leaving = false;
            Online.Leave();
            ReturnToMainMenu();
        }

        private void OpenOnlinePanel() => AfterNotice(() =>
        {
            _onlineOpen = true;
            _onlineName ??= Online.PlayerName;
        });

        private void CloseOnlinePanel()
        {
            _onlineOpen = false;
            if (IsOnline) return;
            // Without a game there is nothing behind the panel but the main menu.
            Online.Leave();
            ReturnToMainMenu();
        }

        private string Field(Rect r, string name, string value, int length, int size, TextAnchor align)
        {
            _fieldText ??= new GUIStyle {clipping = TextClipping.Clip, richText = false, padding = new RectOffset(10,10,0,0)};
            _fieldText.font = _alegreya;
            _fieldText.fontSize = size;
            _fieldText.alignment = align;
            _fieldText.normal.textColor = Ink;
            GUI.skin.settings.cursorColor = Ink;
            DrawRect(r,new Color(1,.96f,.85f,.8f));
            Outline(r,new Color32(122,80,38,255));
            GUI.SetNextControlName(name);
            return GUI.TextField(r,value,length,_fieldText);
        }

        private void DrawOnline()
        {
            _onlineName ??= Online.PlayerName;
            Backdrop("Lobby");
            DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,.78f));
            Frame("Paper",new Rect(290,140,700,440));
            Text(new Rect(330,164,400,50),"Play online",36,Rubric,TextAnchor.MiddleLeft,_grenze);
            if (MenuButton(new Rect(851,176,99,28),"Wood",IsOnline ? "LOBBY (ESC)" : "BACK (ESC)",13,Cream)) { CloseOnlinePanel(); return; }
            DrawRect(new Rect(330,224,620,1),new Color(.37f,.23f,.09f,.48f));
            switch (Online.Status)
            {
                case OnlineStatus.Off: DrawOnlineChoices(); break;
                case OnlineStatus.Creating: DrawOnlineWait("Opening your game..."); break;
                case OnlineStatus.Joining: DrawOnlineWait("Joining the game..."); break;
                default: DrawOnlineCode(); break;
            }
        }

        private void DrawOnlineChoices()
        {
            Text(new Rect(330,234,620,26),"Private games for up to 8 players. Only people with the code can join.",16,InkMid,TextAnchor.MiddleLeft,_italic);
            Text(new Rect(330,278,110,34),"YOUR NAME",13,Rubric,TextAnchor.MiddleLeft);
            _onlineName = Field(new Rect(440,278,240,34),"name",_onlineName,14,18,TextAnchor.MiddleLeft);

            DrawRect(new Rect(639.5f,338,1,150),new Color(.37f,.23f,.09f,.35f));
            Text(new Rect(330,336,280,34),"Create a game",24,Ink,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(330,370,286,44),"You get a code to send to your friends.",16,InkMid,TextAnchor.UpperLeft,_medium,true);
            if (ActionButton(new Rect(330,434,280,44),"Create private game",true))
            {
                Online.PlayerName = _onlineName;
                Online.Create();
            }

            Text(new Rect(670,336,280,34),"Join a friend",24,Ink,TextAnchor.MiddleLeft,_grenze);
            // Read Enter first, because the text field uses it up.
            bool enter = Event.current.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "code" &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            _onlineCode = OnlineRoom.CleanCode(Field(new Rect(670,376,280,44),"code",_onlineCode,12,26,TextAnchor.MiddleCenter));
            if (_onlineCode.Length == 0) Text(new Rect(670,376,280,44),"Enter code",18,new Color(.25f,.16f,.08f,.45f),font:_italic);
            if (ActionButton(new Rect(670,434,280,44),"Join game",true) || enter)
            {
                Online.PlayerName = _onlineName;
                Online.Join(_onlineCode);
            }
            if (Online.Notice == null) return;
            var r = new Rect(330,508,620,40);
            DrawRect(r,new Color(Wine.r,Wine.g,Wine.b,.16f));
            Outline(r,Wine);
            Text(new Rect(342,508,596,40),Online.Notice,16,Rubric);
        }

        private void DrawOnlineWait(string what)
        {
            Text(new Rect(330,310,620,60),what,30,Rubric,font:_grenze);
            if (ActionButton(new Rect(536,414,208,44),"Cancel")) Online.Leave();
        }

        private void DrawOnlineCode()
        {
            var mm = MatchManager.Instance;
            int players = mm.Slots.FindAll(s => s.IsJoined && !s.IsBot).Count;
            Text(new Rect(330,240,620,28),Online.IsHost ? "Send this code to your friends. They choose Play online and enter it." :
                "You're in. Friends can join with the same code.",17,InkMid,font:_medium);
            var plaque = new Rect(440,284,400,96);
            DrawRect(plaque,new Color32(33,19,8,255));
            Outline(plaque,new Color32(184,131,44,255),2);
            Text(plaque,string.Join(" ",Online.Code.ToCharArray()),54,Amber);
            if (MenuButton(new Rect(546,394,188,30),"Wood",Time.unscaledTime < _copiedUntil ? "COPIED!" : "COPY CODE",14,Cream)) CopyCode();
            Text(new Rect(330,438,620,26),players == 1 ? "Nobody else is here yet." : Words.Pack("{0} of {1} players are here.",players,mm.Slots.Count),17,Ink);
            if (ActionButton(new Rect(416,488,216,44),"Back to the lobby",true)) _onlineOpen = false;
            if (ActionButton(new Rect(648,488,216,44),Online.IsHost ? "Close game" : "Leave game")) { Online.Leave(); ReturnToMainMenu(); }
        }

        private void CopyCode()
        {
            GUIUtility.systemCopyBuffer = Online.Code;
            _copiedUntil = Time.unscaledTime+1.6f;
        }
    }
}
