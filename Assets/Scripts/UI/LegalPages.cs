using System;
using System.Collections.Generic;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;
using UnityEngine.Identifiers;

namespace RelicRumble.UI
{
    // Credits, privacy and licences, and the short notice before someone's first online game.
    // The texts are in Assets/Resources/Legal. Privacy.txt has to match what the game really sends.
    public partial class PartyHudUI
    {
        internal enum LegalPage { Credits, Privacy, Licences }

        private struct LegalBlock
        {
            public Rect At;
            public string Text;
            public int Size;
            public bool Heading;
        }

        // Privacy has two IDs below the text, the other pages one line.
        private static readonly Rect LegalView = new(159,114,978,490), PrivacyView = new(159,114,978,456);
        private static readonly string[] NoticeLines =
        {
            "Online games run through Unity's servers. Unity gets your IP address and gives you a random player ID.",
            "Everyone in the game sees the name you choose. Please don't use your real name.",
            "There is no account, and no ads. If you're under 14, ask a parent first.",
            "Local games stay on this PC and your own network, apart from crash and error reports and update checks."
        };

        private readonly Dictionary<(LegalPage,string),List<LegalBlock>> _legalBlocks = new();
        private bool _legalOpen;
        private LegalPage _legalPage;
        private float _legalScroll, _lastDrawnScroll;
        private int _legalOpenedAt;
        // Unity files crash reports under the first one, and online games under the second.
        private string _installationId, _copiedId;

        // What to do once the notice has been read. Null when it isn't showing.
        private Action _noticeThen;
        private int _noticePick, _noticeOpenedAt;

        // ---- Credits, privacy and licences ----

        internal void OpenLegal(LegalPage page)
        {
            _legalOpen = true;
            _legalPage = page;
            _legalScroll = _lastDrawnScroll = 0;
            _legalOpenedAt = Time.frameCount;
            _installationId ??= Identifiers.installationId ?? "";
        }

        private void UpdateLegal()
        {
            if (Time.frameCount == _legalOpenedAt) return;
            var input = MenuInput.Read();
            if (input.Back) { SoundFX.Menu(MenuCue.Back); _legalOpen = false; return; }
            int turn = input.Page != 0 ? input.Page : input.X;
            if (turn != 0) { SoundFX.Menu(MenuCue.Move); OpenLegal((LegalPage)(((int)_legalPage+turn+3)%3)); }
            // The drawing keeps it inside the page.
            _legalScroll = Mathf.Max(0,_legalScroll-(input.Y*60+input.HeldY*900*Time.unscaledDeltaTime));
        }

        /// <summary>Lines that start with # are headings. A blank line starts a new paragraph.</summary>
        private List<LegalBlock> LegalBlocks(LegalPage page)
        {
            var key = (page,Words.Code);
            if (_legalBlocks.TryGetValue(key,out var blocks)) return blocks;
            _legalBlocks[key] = blocks = new List<LegalBlock>();
            // The licences are only in English, because their exact words count.
            var file = Resources.Load<TextAsset>($"Legal/{Words.Code}/{page}") ?? Resources.Load<TextAsset>("Legal/"+page);
            int size = page == LegalPage.Licences ? 14 : 18;
            float y = 0;
            foreach (string part in file.text.Replace("\r","").Split(new[] {"\n\n"},StringSplitOptions.RemoveEmptyEntries))
            {
                string text = part.Trim('\n');
                bool heading = text.StartsWith("# ");
                if (heading) text = text.Substring(2);
                int letters = heading ? 25 : size;
                float height = Measure(text,letters,heading ? _grenze : _medium,930).y;
                if (heading && y > 0) y += 12;
                blocks.Add(new LegalBlock {At = new Rect(6,y,930,height+2), Text = Words.Raw(text), Size = letters, Heading = heading});
                y += height+(heading ? 4 : 11);
            }
            return blocks;
        }

        private void DrawLegal()
        {
            MenuPage();
            Text(new Rect(159,47,240,50),"Credits & legal",34,BlueInk,TextAnchor.MiddleLeft,_grenze);
            for (int i=0;i<3;i++)
            {
                bool active = i == (int)_legalPage;
                if (WoodButton(new Rect(420+i*138,58,132,28),((LegalPage)i).ToString(),15,active,cue:MenuCue.Move))
                    OpenLegal((LegalPage)i);
            }
            if (WoodButton(new Rect(1022,58,99,28),"CLOSE [ESC]",13,cue:MenuCue.Back)) _legalOpen = false;

            var blocks = LegalBlocks(_legalPage);
            var view = _legalPage == LegalPage.Privacy ? PrivacyView : LegalView;
            float height = blocks[blocks.Count-1].At.yMax+10;
            _legalScroll = Mathf.Clamp(_settings.ScrollBar(view,height,_legalScroll),0,Mathf.Max(0,height-view.height));
            _legalScroll = GUI.BeginScrollView(view,new Vector2(0,_legalScroll),new Rect(0,0,940,height),GUIStyle.none,GUIStyle.none).y;
            foreach (var block in blocks)
            {
                if (block.At.yMax < _legalScroll || block.At.y > _legalScroll+view.height) continue;
                Text(block.At,block.Text,block.Size,block.Heading ? Rubric : Ink,TextAnchor.UpperLeft,block.Heading ? _grenze : _medium,true);
            }
            GUI.EndScrollView();
            if (_legalScroll != _lastDrawnScroll) SoundFX.Menu(MenuCue.Move);
            _lastDrawnScroll = _legalScroll;

            if (_legalPage != LegalPage.Privacy)
            {
                Text(new Rect(159,620,500,28),Words.Raw($"Relic Rumble {Application.version}"),15,InkMid,TextAnchor.MiddleLeft,_italic);
                return;
            }
            // Unity needs these to find or delete someone's data.
            if (_installationId.Length > 0) DrawId(586,Words.Pack("Your installation ID: {0}",Words.Raw(_installationId)),_installationId);
            string online = PersonalSettings.Current.onlineId;
            DrawId(620,online.Length > 0 ? Words.Pack("Your online player ID: {0}",Words.Raw(online)) : "You have no online player ID yet. You get one with your first online game.",online);
        }

        private void DrawId(float y, string label, string id)
        {
            Text(new Rect(159,y,850,28),label,16,Ink,TextAnchor.MiddleLeft);
            bool copied = _copiedId == id && Time.unscaledTime < _copiedUntil;
            if (id.Length == 0 || !WoodButton(new Rect(1022,y,99,28),copied ? "COPIED!" : "COPY ID",13)) return;
            GUIUtility.systemCopyBuffer = _copiedId = id;
            _copiedUntil = Time.unscaledTime+1.6f;
        }

        // ---- Before the first online game ----

        /// <summary>Shows the privacy notice first if this player hasn't read it, so nothing reaches a server before that.</summary>
        internal void AfterNotice(Action then)
        {
            if (PersonalSettings.Current.privacySeen >= PersonalSettings.PrivacyVersion) { then(); return; }
            _noticeThen = then;
            _noticePick = 0;
            _noticeOpenedAt = Time.frameCount;
        }

        private void UpdateNotice()
        {
            if (Time.frameCount == _noticeOpenedAt) return;
            var input = MenuInput.Read();
            if (input.X != 0) MenuInput.Move(ref _noticePick, Mathf.Clamp(_noticePick+input.X,0,2));
            if (input.Back) { SoundFX.Menu(MenuCue.Back); CloseNotice(false); }
            else if (input.Confirm) ChooseFromNotice(_noticePick);
        }

        private void ChooseFromNotice(int pick)
        {
            SoundFX.Menu(pick == 2 ? MenuCue.Back : MenuCue.Confirm);
            if (pick == 1) OpenLegal(LegalPage.Privacy);
            else CloseNotice(pick == 0);
        }

        private void CloseNotice(bool goOn)
        {
            var then = _noticeThen;
            _noticeThen = null;
            if (goOn)
            {
                PersonalSettings.Current.privacySeen = PersonalSettings.PrivacyVersion;
                PersonalSettings.Save();
                then();
            }
            // Behind the phone room's notice is the phone room. Otherwise there is only the main menu.
            else if (PhoneRoom.Instance == null || !PhoneRoom.Instance.Visible) ReturnToMainMenu();
        }

        private void DrawNotice()
        {
            Backdrop("Courier");
            Text(new Rect(90,164,620,50),"Before you play online",41,BlueInk,TextAnchor.MiddleLeft,_grenze);
            DrawRect(new Rect(90,224,620,1),new Color(.37f,.23f,.09f,.48f));
            for (int i=0;i<NoticeLines.Length;i++)
            {
                float y = 244+i*58;
                DrawRect(new Rect(92,y+8,7,7),Wine);
                Text(new Rect(114,y,590,50),NoticeLines[i],18,Ink,TextAnchor.UpperLeft,_medium,true);
            }
            string[] labels = {"Continue","Privacy page","Back"};
            for (int i=0;i<3;i++)
            {
                var r = new Rect(90+i*212,500,196,44);
                if (ActionButton(r,labels[i],i == 0,i == 2 ? MenuCue.Back : MenuCue.Confirm)) ChooseFromNotice(i);
                if (_noticePick == i) Outline(r,Gold,2);
            }
        }
    }
}
