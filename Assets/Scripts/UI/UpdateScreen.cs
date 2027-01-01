using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    // The update, from the download to the restart. It covers the title, the main menu or the Play online panel, and
    // never a lobby or a fight.
    public partial class PartyHudUI
    {
        // Someone may be pressing a button just as it appears.
        private const float UpdatePause = .6f;
        private static readonly string[] UpdateButtons = { "Try again", "Download page", "Not now" };

        private bool _updateLater, _updateShown;
        private int _updatePick;
        private float _updateSince;

        private static GameUpdater Updater => GameUpdater.Instance;
        private static bool UpdateFailed => Updater.Stage == UpdateStage.Failed;

        internal bool UpdateShows => Updater != null && Updater.IsOutdated && !_updateLater && (Online == null || Online.Status == OnlineStatus.Off) &&
            (MatchManager.Instance.State == MatchState.Title ? _titleFade < 0 : MatchManager.Instance.State == MatchState.Lobby && _onlineOpen);

        private void UpdateUpdate()
        {
            if (!_updateShown)
            {
                _updateShown = true;
                _updateSince = Time.unscaledTime;
                _updatePick = 0;
            }
            if (Updater.Stage == UpdateStage.Found) Updater.Begin();
            if (Updater.Stage == UpdateStage.Restarting || Time.unscaledTime-_updateSince < UpdatePause) return;
            var input = MenuInput.Read();
            if (UpdateFailed && input.X != 0) MenuInput.Move(ref _updatePick,Mathf.Clamp(_updatePick+input.X,0,2));
            if (input.Back) { SoundFX.Menu(MenuCue.Back); ChooseFromUpdate(2); }
            else if (input.Confirm)
            {
                int pick = UpdateFailed ? _updatePick : 2;
                SoundFX.Menu(pick == 2 ? MenuCue.Back : MenuCue.Confirm);
                ChooseFromUpdate(pick);
            }
        }

        private void ChooseFromUpdate(int pick)
        {
            if (pick == 0) { Updater.Begin(); return; }
            if (pick == 1) { BugReport.OpenTarget(Updater.Page); return; }
            Updater.Cancel();
            _updateLater = true;
            // Play online waits for the update, so there is only the main menu.
            if (_onlineOpen) CloseOnlinePanel();
        }

        private void DrawUpdate()
        {
            bool failed = UpdateFailed;
            Backdrop("Courier");
            Text(new Rect(90,164,620,50),failed ? "The update didn't work" : "Updating Relic Rumble",41,BlueInk,TextAnchor.MiddleLeft,_grenze);
            DrawRect(new Rect(90,224,620,1),new Color(.37f,.23f,.09f,.48f));
            if (failed) Text(new Rect(90,246,620,58),"Your game hasn't changed. Try again, or get the new version from the download page.",20,Ink,TextAnchor.UpperLeft,_medium,true);
            else
            {
                Text(new Rect(90,246,620,58),Words.Pack("Version {0} is on its way. The game will close and reopen by itself.",Words.Raw(Updater.Newest)),20,Ink,TextAnchor.UpperLeft,_medium,true);
                var bar = new Rect(90,326,540,22);
                DrawRect(bar,Track);
                DrawRect(new Rect(bar.x+2,bar.y+2,(bar.width-4)*Mathf.Clamp01(Updater.Progress),bar.height-4),Gold);
                Outline(bar,Brass);
                Text(new Rect(642,322,68,30),Words.Raw($"{Mathf.FloorToInt(Mathf.Clamp01(Updater.Progress)*100)}%"),20,Ink,TextAnchor.MiddleLeft,_medium);
            }
            Text(new Rect(90,failed ? 320 : 376,620,50),"You can play local games without it. Online games need the newest version.",18,InkMid,TextAnchor.UpperLeft,_italic,true);
            if (Updater.Stage == UpdateStage.Restarting) return;
            for (int i=failed ? 0 : 2;i<3;i++)
            {
                var r = new Rect(90+(failed ? i*212 : 0),500,196,44);
                if (ActionButton(r,UpdateButtons[i],failed && i == 0,i == 2 ? MenuCue.Back : MenuCue.Confirm)) { ChooseFromUpdate(i); return; }
                if (failed && _updatePick == i) Outline(r,Gold,2);
            }
        }
    }
}
