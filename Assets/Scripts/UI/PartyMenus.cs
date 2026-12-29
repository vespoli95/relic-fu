using System;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    // The lobby, arena picker and phone room. exportUnityMenus.mjs renders the empty
    // art from the web stylesheet. Positions here follow the web layout at 1280x720.
    public partial class PartyHudUI
    {
        internal static readonly Color Ink = new Color32(33,19,8,255);
        internal static readonly Color InkMid = new Color32(63,40,20,255);
        private static readonly Color InkMuted = new Color32(95,65,36,255);
        private static readonly Color Vellum = new Color32(255,229,170,255);
        private static readonly Color Wine = new Color32(134,31,22,255);
        private static readonly Color Parchment = new Color32(220,200,160,255);
        private static readonly Color Amber = new Color32(239,200,112,255);
        private static readonly Color MeleeInk = new Color32(111,22,14,255);
        private static readonly Color RangedInk = new Color32(31,69,36,255);

        private static (string key, string action)[] FooterHints(bool pad)
        {
            var b = PersonalSettings.Current.controls;
            if (pad) return new[]
            {
                ("D-pad","Class"),("Start","Start / Pause"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Attack),"Attack"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Jump),"Jump"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Dash),b.padDash == "East" ? "Leave / Dash" : "Dash"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Ability),"Ability")
            };
            return new[]
            {
                (b.MoveCap(),"Move"),("Mouse","Aim"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Attack),"Attack"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Jump),"Jump"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Ability),"Ability"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Dash),"Dash")
            };
        }

        private float _copiedUntil;

        private const int FirstPage = 10; // The ten illustrations on the original parchment.
        private int _arenaPage;

        internal bool PickingArena
        {
            get => _pickingArena;
            set
            {
                _pickingArena = value;
                if (value) _arenaPage = ConfigManager.Current.arena.arenaPreset > FirstPage ? 1 : 0;
            }
        }

        internal void Piece(string name, Rect r) => Frame("Menus/"+name,r);

        internal void Backdrop(string name) =>
            GUI.DrawTexture(new Rect(0,0,RefWidth,RefHeight),Art("Menus/"+name));

        private float Width(string text, int size, Font font = null) => Measure(Words.Show(text),size,font).x;

        internal bool MenuButton(Rect r, string art, string label, int size, Color color, bool enabled = true)
        {
            var tint = GUI.color;
            bool active = GUI.enabled;
            if (!enabled) GUI.color = new Color(1,1,1,.46f);
            Piece(art,r);
            if (enabled && active && r.Contains(Event.current.mousePosition)) DrawRect(r,new Color(1,.85f,.55f,.16f));
            Text(new Rect(r.x+4,r.y,r.width-8,r.height),label,size,color);
            GUI.color = tint;
            GUI.enabled = active && enabled;
            bool clicked = GUI.Button(r,GUIContent.none,GUIStyle.none);
            GUI.enabled = active;
            return clicked;
        }

        internal void Outline(Rect r, Color color, float width = 1)
        {
            DrawRect(new Rect(r.x,r.y,r.width,width),color);
            DrawRect(new Rect(r.x,r.yMax-width,r.width,width),color);
            DrawRect(new Rect(r.x,r.y+width,width,r.height-width*2),color);
            DrawRect(new Rect(r.xMax-width,r.y+width,width,r.height-width*2),color);
        }

        private void Tag(Rect r, string label, int size, Color ink, Color fill, Color border)
        {
            DrawRect(r,fill);
            Outline(r,border);
            Text(r,label,size,ink);
        }

        private void DrawLobby()
        {
            PrepareHud();
            var mm = MatchManager.Instance;
            var room = PhoneRoom.Instance;
            if (_onlineOpen) { DrawOnline(); return; }
            if (_pickingArena) { DrawArenaPicker(); return; }
            if (room != null && room.Visible) { DrawRoom(room); return; }

            var focus = mm.Slots[_focusedSlotIndex];
            if (!focus.IsJoined)
            {
                focus = mm.Slots.Find(s => s.IsJoined) ?? mm.Slots[0];
                _focusedSlotIndex = focus.SlotIndex;
            }
            Backdrop("Lobby");
            Text(new Rect(107,12,320,74),Words.Raw("Relic Rumble"),48,new Color32(27,13,4,255),TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(106,10,320,74),Words.Raw("Relic Rumble"),48,new Color32(236,196,108,255),TextAnchor.MiddleLeft,_grenze);
            DrawTopActions(room);
            DrawRules();
            DrawSpotlight(focus);
            DrawRoster(focus,room);
            DrawFooter();
        }

        private void DrawTopActions(PhoneRoom room)
        {
            float right = 1241;
            bool Action(string label, float width, string art = "Wood")
            {
                right -= width;
                bool clicked = MenuButton(new Rect(right,32,width,28),art,label,13,Cream);
                right -= 8;
                return clicked;
            }
#if UNITY_STANDALONE
            if (Action("QUIT",62)) Application.Quit();
            if (Action(Screen.fullScreen ? "WINDOWED" : "FULLSCREEN",104)) ToggleFullscreen();
#endif
            bool muted = AudioListener.volume <= 0;
            if (Action(muted ? "AUDIO: OFF" : "AUDIO: ON",90)) AudioListener.volume = muted ? 1 : 0;
            if (Action("SETTINGS",96)) OpenSettings();
            if (IsOnline)
            {
                int players = MatchManager.Instance.Slots.FindAll(s => s.IsJoined && !s.IsBot).Count;
                if (Action(Words.Pack("ONLINE {0}/8  •  {1}",players,Words.Raw(Online.Code)),176,"PhoneLive")) OpenOnlinePanel();
                return;
            }
            bool live = room?.Room != null;
            int phones = MatchManager.Instance.Slots.FindAll(s => s.Phone?.Connected == true).Count;
            if (room != null && Action(live ? Words.Pack("PHONES {0}/8  •  {1}",phones,Words.Raw(room.Room)) : "PHONE QR (UP TO 8)",144,live ? "PhoneLive" : "Phone"))
                room.Open();
            if (Action("MAIN MENU",98)) ReturnToMainMenu();
        }

        private void DrawRules()
        {
            var cfg = ConfigManager.Current;
            var rules = new[]
            {
                ("MODE",cfg.match.teamMode ? "TEAMS (SUN vs MOON)" : "FREE-FOR-ALL"),
                ("ARENA",cfg.arena.arenaPreset == 0 ? Words.Pack("ROTATE ALL {0}",ArenaThemeBlueprints.Count) :
                    Words.Upper(ArenaBuilder.GetThemeName(cfg.arena.arenaPreset))),
                ("RELICS",cfg.match.enableRelicShrines ? "ON" : "OFF"),
                ("FIRST TO",cfg.match.pointsToWin == 1 ? "1 WIN" : Words.Pack("{0} WINS",cfg.match.pointsToWin))
            };
            var widths = new float[rules.Length];
            float title = Width("MATCH RULES",14), total = title+24;
            for (int i=0;i<rules.Length;i++)
            {
                widths[i] = Width(rules[i].Item1,10)+Width(rules[i].Item2,14)+36;
                total += widths[i]+8;
            }
            float x = 640-total/2;
            Text(new Rect(x,97,title+4,24),"MATCH RULES",14,Rubric,TextAnchor.MiddleLeft);
            DrawRect(new Rect(x+title+11,101,1,17),new Color(.37f,.23f,.09f,.48f));
            x += title+24;
            for (int i=0;i<rules.Length;i++)
            {
                var r = new Rect(x,95,widths[i],28);
                bool clicked = MenuButton(r,"Rule","",10,InkMuted) && !IsOnlineGuest;
                float key = Width(rules[i].Item1,10);
                Text(new Rect(x+13,97,key+4,24),rules[i].Item1,10,InkMuted,TextAnchor.MiddleLeft);
                Text(new Rect(x+22+key,96,widths[i]-key-28,25),rules[i].Item2,14,Ink,TextAnchor.MiddleLeft);
                x += widths[i]+8;
                if (!clicked) continue;
                if (i == 0) cfg.match.teamMode = !cfg.match.teamMode;
                if (i == 1) { PickingArena = true; continue; }
                if (i == 2) cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
                if (i == 3) cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 1 : cfg.match.pointsToWin+1;
                ConfigManager.NotifyLiveEdit();
            }
        }

        private void DrawSpotlight(PlayerSlotSetup focus)
        {
            var mm = MatchManager.Instance;
            var hero = ClassCatalog.Get(focus.SelectedClass);
            var tuning = hero.Tuning;
            for (int i=0;i<ClassCatalog.All.Count;i++)
            {
                var def = ClassCatalog.GetByIndex(i);
                var r = new Rect(42+i%4*174.5f,160+i/4*36.6f,167.5f,29.6f);
                bool selected = def == hero;
                bool clicked = MenuButton(r,selected ? "CrestActive" : "Crest","",13,Ink);
                string name = Words.Upper(def.Tuning.displayName);
                float width = Mathf.Min(92,Width(name,14)+2);
                float x = r.x+7+Mathf.Max(0,(106-width-15)/2);
                var tint = GUI.color;
                GUI.color = def.AccentColor;
                Piece("Shield",new Rect(x,r.y+8,10,13));
                GUI.color = tint;
                Text(new Rect(x+15,r.y+3,width,23),name,14,selected ? Vellum : Ink,TextAnchor.MiddleLeft);
                Color type = def.IsMelee ? Wine : new Color(.165f,.337f,.188f);
                Color ink = def.IsMelee ? MeleeInk : RangedInk;
                if (selected) ink = def.IsMelee ? new Color(1,.82f,.79f) : new Color(.78f,.96f,.82f);
                Tag(new Rect(r.xMax-51,r.y+7.5f,44,14),def.IsMelee ? "MELEE" : "RANGED",9,ink,
                    new Color(type.r,type.g,type.b,selected ? .5f : .18f),selected ? new Color(ink.r,ink.g,ink.b,.5f) : new Color(type.r,type.g,type.b,.48f));
                if (!clicked || !MatchManager.CanEdit(focus)) continue;
                if (!focus.IsJoined) mm.ToggleSlotMode(focus.SlotIndex);
                mm.SetSlotClass(focus.SlotIndex,def.Id);
            }

            GUI.DrawTexture(new Rect(46,241,256,377),_cards[(int)hero.Id],ScaleMode.StretchToFill);
            Piece("Portrait",new Rect(42,237,264,385));
            if (ClassPortraitStudio.Instance != null) ClassPortraitStudio.Instance.Preview = hero.Id;
            DrawPortrait(new Rect(46,318,256,256),hero.Id);
            Piece("Badge",new Rect(46,241,256,27));
            string owner = Words.Upper(Words.Name(focus.Name));
            if (!focus.IsJoined) owner = "OPEN SLOT";
            else if (IsOnlineGuest && focus.SlotIndex == Online.OwnSeat) owner = Words.Pack("{0} (YOU)",owner);
            else if (focus.SlotIndex == 0 && !focus.IsBot && focus.Phone == null && focus.Pad < 0) owner = Words.Pack("{0} (HOST)",owner);
            Text(new Rect(56,241,236,27),owner,12,Ink);
            Piece(hero.IsMelee ? "Melee" : "Ranged",new Rect(46,588,256,30));
            string damage = hero.IsMelee ? "2 DAMAGE" : hero.Archetype == AttackArchetype.RangedBow ? "1–2 DAMAGE" : "1 DAMAGE";
            Text(new Rect(56,588,236,30),Words.Pack("{0}  •  {1}",hero.IsMelee ? "MELEE" : "RANGED",damage),13,Vellum);

            float nameWidth = Width(tuning.displayName,35,_grenze);
            Text(new Rect(320,228,300,54),tuning.displayName,35,Ink,TextAnchor.MiddleLeft,_grenze);
            // Redraw the initial in red, as in the manuscript heading.
            Text(new Rect(320,228,300,54),Words.Show(tuning.displayName).Substring(0,1),35,Wine,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(334+nameWidth,249,395-nameWidth,24),Words.Upper(tuning.title),14,new Color32(104,37,20,255),TextAnchor.MiddleLeft);
            float lore = Mathf.Min(40,Measure(Words.Show(hero.LoreBlurb),15,_italic,409).y);
            Text(new Rect(320,275,409,lore+1),hero.LoreBlurb,15,InkMid,TextAnchor.UpperLeft,_italic,true);
            float y = 278+lore;
            Piece("Flourish",new Rect(434.5f,y,180,12));

            y += 18;
            Piece("Stats",new Rect(320,y,409,48));
            Text(new Rect(329,y+6,145,14),"WEAPON",10,Rubric,TextAnchor.MiddleLeft);
            Text(new Rect(329,y+21,148,21),tuning.weaponName,15,Ink,TextAnchor.MiddleLeft);
            DrawRect(new Rect(483,y+7,1,34),new Color(.38f,.25f,.1f,.42f));
            void Stat(float x, string label, float value)
            {
                Text(new Rect(x,y+10,71,14),label,10,InkMid,TextAnchor.MiddleLeft);
                var bar = new Rect(x,y+29,71,7);
                DrawRect(bar,new Color(.23f,.13f,.05f,.28f));
                DrawRect(new Rect(x+1,y+30,69*Mathf.Clamp01(value),5),Color.Lerp(Wine,hero.AccentColor,.32f));
                Outline(bar,new Color(.31f,.19f,.07f,.48f));
            }
            Stat(488,"SPEED",Mathf.Max(.2f,(tuning.moveSpeedMultiplier-.85f)*3.2f));
            Stat(568.5f,"ATTACK",Mathf.Max(.2f,(tuning.attackSpeedMultiplier-.85f)*2.6f));
            Stat(649,"ABILITY CD",Mathf.Max(.25f,(6.5f-tuning.abilityCooldown)*.32f));

            y += 54;
            var binds = PersonalSettings.Current.controls;
            var device = focus.Pad >= 0 ? BindDevice.Gamepad : BindDevice.Keyboard1;
            DrawSkill(y,"Skill",binds.ActionCap(device,BindAction.Attack),hero.BasicAttackName,
                hero.IsMelee ? "PRIMARY MELEE" : "PRIMARY SHOT",hero.BasicAttackSummary,null);
            DrawSkill(y+85,"Signature",binds.ActionCap(device,BindAction.Ability),tuning.abilityName,
                hero.AbilityRoleTag,tuning.abilityDescription,Words.Pack("{0}s CD",tuning.abilityCooldown.ToString("0.0")));
        }

        private void DrawSkill(float y, string art, string key, string title, string role, string description, string cooldown)
        {
            bool signature = cooldown != null;
            Piece(art,new Rect(320,y,409,79));
            var cap = new Rect(332,y+8,Width(key,11)+16,21);
            Tag(cap,key,11,signature ? new Color32(255,240,200,255) : new Color32(243,224,184,255),
                signature ? Wine : new Color32(43,25,13,255),signature ? new Color32(210,158,70,255) : new Color32(150,108,52,255));
            float x = cap.xMax+8, width = Width(title,18)+2;
            Text(new Rect(x,y+6,width,24),title,18,Ink,TextAnchor.MiddleLeft);
            Color fill = signature ? new Color(.525f,.12f,.086f,.16f) : new Color(.4f,.26f,.1f,.18f);
            Color border = new Color(fill.r,fill.g,fill.b,.45f);
            x += width+8;
            Tag(new Rect(x,y+9,Mathf.Min(Width(role,10)+18,(signature ? 672 : 720)-x),19),role,10,
                signature ? Rubric : InkMid,fill,border);
            if (signature) Text(new Rect(670,y+8,50,20),cooldown,12,Rubric,TextAnchor.MiddleRight);
            Text(new Rect(332,y+33,388,41),description,15,InkMid,TextAnchor.UpperLeft,_medium,true);
        }

        private void DrawRoster(PlayerSlotSetup focus, PhoneRoom room)
        {
            var mm = MatchManager.Instance;
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            float title = Width("Fighters",30,_grenze);
            Text(new Rect(793,152,200,46),"Fighters",30,Vellum,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(801+title,167,70,24),$"{joined} / {mm.Slots.Count}",16,new Color32(224,186,116,255),TextAnchor.MiddleLeft);
            var open = mm.Slots.Find(s => s.SlotIndex > 0 && !s.IsJoined);
            if (IsOnline) room = null;
            float add = room != null ? 1080 : 1161;
            if (!IsOnlineGuest && MenuButton(new Rect(add,163,76,23),"Wood","+ ADD BOT",11,Cream,open != null))
            {
                mm.ToggleSlotMode(open.SlotIndex);
                _focusedSlotIndex = open.SlotIndex;
            }
            if (room != null && MenuButton(new Rect(1161,163,76,23),room.Room != null ? "PhoneLive" : "Phone",
                room.Room != null ? Words.Raw("QR  •  "+room.Room) : "PHONE QR",11,Cream)) room.Open();
            if (IsOnline)
            {
                Text(new Rect(802,209,150,29),"Invite code",15,Amber,TextAnchor.MiddleLeft);
                Text(new Rect(960,209,170,29),string.Join(" ",Online.Code.ToCharArray()),18,Vellum,TextAnchor.MiddleRight);
                if (MenuButton(new Rect(1146,213,82,21),"Wood",Time.unscaledTime < _copiedUntil ? "COPIED!" : "COPY",11,Cream)) CopyCode();
            }
            else
            {
                Text(new Rect(802,209,150,29),"Bluetooth gamepad",15,Amber,TextAnchor.MiddleLeft);
                Text(new Rect(950,209,278,29),"Pair in device settings  ·  A / × to join",15,Parchment,TextAnchor.MiddleRight,_medium);
            }

            // The browser scrolls a full party. Slightly shorter rows keep all eight in view.
            for (int i=0;i<mm.Slots.Count;i++)
            {
                var row = new Rect(791,247+i*46.9f,448,45);
                if (mm.Slots[i].IsJoined) DrawSeat(mm.Slots[i],row,mm.Slots[i] == focus);
                else DrawOpenSeat(mm.Slots[i],row,room != null);
            }
        }

        private void DrawOpenSeat(PlayerSlotSetup slot, Rect row, bool phones)
        {
            row = new Rect(row.x,row.y+1.5f,row.width,42);
            Piece("RowOpen",row);
            if (IsOnline) Text(new Rect(1000,row.y,228,row.height),IsOnlineGuest ? "Waiting for a player" : "or share the code",14,new Color32(204,180,143,255),TextAnchor.MiddleRight,_italic);
            if (IsOnlineGuest)
            {
                Text(new Rect(802,row.y,190,row.height),Words.Pack("Slot {0} — Open",slot.SlotIndex+1),16,new Color32(240,213,163,255),TextAnchor.MiddleLeft);
                return;
            }
            if (GUI.enabled && row.Contains(Event.current.mousePosition)) DrawRect(row,new Color(.6f,.21f,.13f,.5f));
            Text(new Rect(802,row.y,240,row.height),Words.Pack(slot.SlotIndex == 0 ? "+ Slot {0} — Add Host KB" : "+ Slot {0} — Add Bot",slot.SlotIndex+1),
                16,new Color32(240,213,163,255),TextAnchor.MiddleLeft);
            if (phones) Text(new Rect(1060,row.y,168,row.height),"or Scan Phone QR",14,new Color32(204,180,143,255),TextAnchor.MiddleRight,_italic);
            if (!GUI.Button(row,GUIContent.none,GUIStyle.none)) return;
            MatchManager.Instance.ToggleSlotMode(slot.SlotIndex);
            _focusedSlotIndex = slot.SlotIndex;
        }

        private void DrawSeat(PlayerSlotSetup slot, Rect row, bool selected)
        {
            var mm = MatchManager.Instance;
            var def = ClassCatalog.Get(slot.SelectedClass);
            int index = slot.SlotIndex;
            Piece("Row"+def.Id,row);
            DrawRect(new Rect(row.x+1,row.y+2,5,row.height-4),def.AccentColor);
            if (selected || (GUI.enabled && row.Contains(Event.current.mousePosition)))
                Outline(row,selected ? new Color(1,.76f,.33f) : new Color(.97f,.84f,.6f,.6f),selected ? 2 : 1);
            var thumb = new Rect(805,row.y+4,37,37);
            DrawRect(thumb,new Color32(62,42,28,255));
            var face = ClassPortraitStudio.Instance?.GetThumbnail(def.Id);
            if (face != null) GUI.DrawTexture(thumb,face);
            Outline(thumb,def.AccentColor);

            float right = 1229;
            bool Pill(string art, string label, float width)
            {
                right -= width;
                bool clicked = MenuButton(new Rect(right,row.y+4,width,17),art,label,10,Cream);
                right -= 5;
                return clicked;
            }
            void Badge(string label, Color ink, Color fill, Color border)
            {
                float width = Width(label,10)+16;
                right -= width;
                Tag(new Rect(right,row.y+4,width,17),label,10,ink,fill,border);
                right -= 5;
            }
            bool editable = MatchManager.CanEdit(slot);
            if (!IsOnlineGuest && !(IsOnline && index == 0) && Pill("Kick","×",21)) { mm.Remove(slot); return; }
            string team = slot.TeamIndex == 0 ? "SUN" : "MOON";
            if (ConfigManager.Current.match.teamMode && Pill(slot.TeamIndex == 0 ? "Sun" : "Moon",team,Mathf.Max(44,Width(team,10)+8)) && editable)
                mm.ToggleSlotTeam(index);
            if (IsOnline && !slot.IsBot)
            {
                bool lost = slot.Online?.Connected == false;
                Badge(lost ? "RECONN..." : index == Online.OwnSeat ? "YOU" : index == 0 ? "HOST" : "ONLINE",
                    lost ? Amber : new Color32(224,240,255,255),lost ? new Color32(54,33,15,255) : new Color32(22,51,74,255),
                    lost ? new Color32(184,131,44,255) : new Color32(98,147,184,255));
            }
            else if (slot.Phone != null)
            {
                string state = !slot.Phone.Connected ? "RECONN..." : slot.Phone.Ready ? "READY" : "PHONE";
                float width = Width(state,10)+16;
                right -= width;
                bool ready = slot.Phone.Connected && slot.Phone.Ready;
                Tag(new Rect(right,row.y+4,width,17),state,10,ready ? new Color32(230,255,234,255) : new Color32(224,240,255,255),
                    ready ? new Color32(36,82,45,255) : new Color32(22,51,74,255),ready ? new Color32(101,156,105,255) : new Color32(98,147,184,255));
                right -= 5;
            }
            else if (slot.Pad >= 0)
            {
                right -= 46;
                Tag(new Rect(right,row.y+4,46,17),Words.Pack("PAD {0}",slot.Pad+1),10,Amber,new Color32(54,33,15,255),new Color32(184,131,44,255));
                right -= 5;
            }
            else
            {
                string mode = slot.IsBot ? "AI BOT" : index == 0 ? "HOST KB" : "KEYS 2";
                right -= 54;
                Piece(slot.IsBot ? "Bot" : "Human",new Rect(right,row.y+4,54,17));
                Text(new Rect(right,row.y+4,54,17),mode,10,Cream);
                right -= 5;
                // The second seat can also use the other half of the keyboard.
                if (slot.IsBot && index == 1 && !IsOnline && Pill("Arrow","KEYS 2",54)) mm.ToggleSlotMode(index);
            }
            Text(new Rect(852,row.y+1,Mathf.Max(60,right-856),22),Words.Name(slot.Name),16,new Color32(255,243,218,255),TextAnchor.MiddleLeft);

            float y = row.y+23;
            if (!editable)
            {
                Text(new Rect(852,y-1,377,21),Words.Upper(def.Tuning.displayName),15,Color.Lerp(new Color(1,.98f,.91f),def.AccentColor,.38f),TextAnchor.MiddleLeft);
                if (GUI.Button(row,GUIContent.none,GUIStyle.none)) _focusedSlotIndex = index;
                return;
            }
            if (selected) Tag(new Rect(1177,y+1,52,17),"EDITING",9,Vellum,Wine,Wine);
            float end = selected ? 1145 : 1203;
            if (MenuButton(new Rect(852,y,26,19),"Arrow","<",13,Cream)) { _focusedSlotIndex = index; mm.CycleSlotClass(index,-1); }
            if (MenuButton(new Rect(end,y,26,19),"Arrow",">",13,Cream)) { _focusedSlotIndex = index; mm.CycleSlotClass(index,1); }
            Text(new Rect(882,y-1,end-886,21),Words.Upper(def.Tuning.displayName),15,Color.Lerp(new Color(1,.98f,.91f),def.AccentColor,.38f));
            // Controls above consume their own clicks before the row changes focus.
            if (GUI.Button(row,GUIContent.none,GUIStyle.none)) _focusedSlotIndex = index;
        }

        private void DrawFooter()
        {
            var mm = MatchManager.Instance;
            float x = 37;
            foreach (var (key,action) in FooterHints(mm.Slots.Exists(s => s.Pad >= 0)))
            {
                float cap = Width(key,11)+16, width = Width(action,13,_medium)+3;
                Piece("Key",new Rect(x,668,cap,21));
                Text(new Rect(x,668,cap,21),key,11,Ink);
                Text(new Rect(x+cap+6,667,width,22),action,13,Parchment,TextAnchor.MiddleLeft,_medium);
                x += cap+width+20;
            }
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            int seconds = Mathf.CeilToInt(mm.AutoStart);
            if (seconds > 0)
            {
                Piece("On",new Rect(690,663,300,30));
                Text(new Rect(700,663,280,30),Words.Pack("ALL PHONES READY — STARTING IN {0}...",seconds),13,Vellum);
            }
            bool waiting = IsOnlineGuest;
            string label = waiting ? "WAITING FOR THE HOST" : seconds > 0 ? Words.Pack("START NOW ({0}s)",seconds) : joined < 2 ? "QUICK MATCH (ENTER)" :
                mm.CanStart() ? "START MATCH (ENTER)" : IsOnline ? "CHECK TEAMS" : "CHECK TEAMS OR PHONES";
            var start = new Rect(1004,659,239,38);
            Frame("Accent",start);
            if (waiting) DrawRect(start,new Color(.1f,.05f,.03f,.55f));
            else if (GUI.enabled && start.Contains(Event.current.mousePosition)) DrawRect(start,new Color(1,.8f,.45f,.17f));
            Text(new Rect(1014,659,219,38),label,17,Vellum);
            if (GUI.Button(start,GUIContent.none,GUIStyle.none) && !waiting) mm.StartFromLobby();
        }

        private void DrawArenaPicker()
        {
            Backdrop("Arenas");
            int selected = ConfigManager.Current.arena.arenaPreset;
            Text(new Rect(58,101,500,50),"Choose an arena",32,Rubric,TextAnchor.MiddleLeft,_grenze);
            if (MenuButton(new Rect(1060,110,110,32),selected == 0 ? "CrestActive" : "Wood",Words.Pack("Rotate all {0}",ArenaThemeBlueprints.Count),13,Cream))
                SelectArena(0);
            if (MenuButton(new Rect(1182,110,40,32),"Wood","×",17,Cream)) _pickingArena = false;
            if (MenuButton(new Rect(876,110,44,32),"Arrow","<",18,Cream,_arenaPage>0)) _arenaPage--;
            if (MenuButton(new Rect(990,110,44,32),"Arrow",">",18,Cream,_arenaPage<1)) _arenaPage++;
            Text(new Rect(920,109,70,34),Words.Raw((_arenaPage+1)+" / 2"),17,Ink);
            if (_arenaPage != 0)
            {
                DrawNewArenas(selected);
                return;
            }
            for (int i=0;i<FirstPage;i++)
            {
                var bp = ArenaThemeBlueprints.Get(i+1);
                var r = new Rect(57.6f+i%5*235.35f,171.6f+i/5*225.5f,223.4f,213.5f);
                if (bp.Id == selected || r.Contains(Event.current.mousePosition))
                    GUI.DrawTextureWithTexCoords(r,Art("Menus/ArenasSelected"),
                        new Rect(r.x/RefWidth,1-r.yMax/RefHeight,r.width/RefWidth,r.height/RefHeight));
                Text(new Rect(r.x+13,r.y+133,198,32),bp.Name,21,bp.Id == selected ? Rubric : Ink,TextAnchor.MiddleLeft,_grenze);
                Text(new Rect(r.x+13,r.y+164,198,42),bp.Hint,15,InkMid,TextAnchor.UpperLeft,_italic,true);
                if (GUI.Button(r,GUIContent.none,GUIStyle.none)) SelectArena(bp.Id);
            }
        }

        private void DrawNewArenas(int selected)
        {
            // Continue the parchment under the original illustrations.
            var paper = Art("Menus/Arenas");
            GUI.DrawTextureWithTexCoords(new Rect(54,163,1175,454),paper,new Rect(.09f,.80f,.82f,.07f));
            for (int i = FirstPage; i < ArenaThemeBlueprints.Count; i++)
            {
                var bp = ArenaThemeBlueprints.Get(i + 1);
                var r = new Rect(59+(i-FirstPage)%2*588,174+(i-FirstPage)/2*225,575,207);
                bool focus = selected == bp.Id || r.Contains(Event.current.mousePosition);
                DrawRect(r,focus ? Rubric : new Color(.38f,.23f,.1f,.53f));
                GUI.DrawTextureWithTexCoords(new Rect(r.x+3,r.y+3,r.width-6,r.height-6),paper,
                    new Rect(.05f,.48f,.165f,.095f));
                GUI.DrawTexture(new Rect(r.x+9,r.y+9,336,189),Art("Menus/Realm"+bp.Id));
                Text(new Rect(r.x+353,r.y+20,213,73),bp.Name,24,focus ? Rubric : Ink,TextAnchor.MiddleCenter,_grenze,true);
                DrawRect(new Rect(r.x+375,r.y+100,169,1),new Color(.44f,.25f,.1f,.5f));
                Text(new Rect(r.x+359,r.y+107,201,85),bp.Hint,16,InkMid,TextAnchor.MiddleCenter,_italic,true);
                if (GUI.Button(r,GUIContent.none,GUIStyle.none)) SelectArena(bp.Id);
            }
        }

        private void SelectArena(int preset)
        {
            ConfigManager.Current.arena.arenaPreset = preset;
            ConfigManager.NotifyLiveEdit();
            ArenaBuilder.Instance.BuildArena(1);
            _pickingArena = false;
        }

        private void DrawRoom(PhoneRoom room)
        {
            var mm = MatchManager.Instance;
            bool ok = room.Error == null && room.Room != null;
            Backdrop("Phones");
            Text(new Rect(205,104,600,50),"Phone Controllers — Scan to Join",32,Rubric,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(205,149,600,22),"Up to 8 friends turn their phones into horizontal arcade controllers — no app install needed.",
                14,InkMid,TextAnchor.MiddleLeft,_italic);
            if (MenuButton(new Rect(976,113,99,28),"Wood","CLOSE (ESC)",13,Cream)) room.Visible = false;

            if (ok) GUI.DrawTexture(new Rect(234,211,242,242),room.Code);
            else Text(new Rect(240,215,230,230),"No room",18,Rubric);
            Text(new Rect(220,478,120,53),"ROOM CODE",11,new Color32(207,181,136,255),TextAnchor.MiddleLeft);
            Text(new Rect(340,478,149,53),ok ? string.Join(" ",room.Room.ToCharArray()) : "----",28,Amber,TextAnchor.MiddleRight);
            Text(new Rect(214,543,282,30),ok ? Words.Raw(room.Url) : "",12,InkMid,TextAnchor.MiddleLeft,_medium);
            if (MenuButton(new Rect(205,579,147,28),"Wood",Time.unscaledTime < _copiedUntil ? "COPIED!" : "COPY LINK",13,Cream,ok))
            {
                GUIUtility.systemCopyBuffer = room.Url;
                _copiedUntil = Time.unscaledTime+1.6f;
            }
            if (MenuButton(new Rect(358,579,147,28),"Wood","TEST IN BROWSER",13,Cream,ok)) Application.OpenURL(room.Url);

            var status = new Rect(525,198,550,33);
            var mark = ok ? new Color(.165f,.36f,.188f) : Wine;
            DrawRect(status,new Color(mark.r,mark.g,mark.b,.18f));
            Outline(status,mark);
            Text(new Rect(538,198,524,33),ok ? "Local Wi-Fi room is open. Phones need the same network." : room.Error ?? "The room is closed.",
                14,ok ? new Color32(28,68,33,255) : Rubric,TextAnchor.MiddleLeft);
            int phones = mm.Slots.FindAll(s => s.Phone?.Connected == true).Count;
            Text(new Rect(525,240,400,22),Words.Pack("CONNECTED PHONES ({0} / {1})",phones,mm.Slots.Count),14,Rubric,TextAnchor.MiddleLeft);
            for (int i=0;i<mm.Slots.Count;i++)
            {
                var slot = mm.Slots[i];
                var def = ClassCatalog.Get(slot.SelectedClass);
                var r = new Rect(525+i%2*279,272+i/2*41,271,33);
                Piece(slot.IsJoined ? "Seat" : "SeatOpen",r);
                if (slot.Phone != null) Outline(r,Color.Lerp(def.AccentColor,InkMid,.4f));
                string tag = !slot.IsJoined ? "OPEN FOR QR" : slot.Phone != null ?
                    !slot.Phone.Connected ? "RECONN..." : slot.Phone.Ready ? "READY" : Words.Upper(def.Tuning.displayName) :
                    slot.Pad >= 0 ? "GAMEPAD" : slot.IsBot ? "AI BOT" : i == 0 ? "HOST KB" : "KEYS 2";
                bool ready = slot.Phone?.Connected == true && slot.Phone.Ready;
                float width = Width(tag,10)+14;
                Text(new Rect(r.x+11,r.y,26,33),$"P{i+1}",12,Rubric,TextAnchor.MiddleLeft);
                Text(new Rect(r.x+41,r.y,r.width-width-60,33),slot.IsJoined ? Words.Name(slot.Name) : "Empty Slot",14,Ink,TextAnchor.MiddleLeft);
                var badge = new Rect(r.xMax-width-10,r.y+8,width,17);
                DrawRect(badge,ready ? new Color32(36,82,45,255) : new Color(.4f,.26f,.1f,.18f));
                Text(badge,tag,10,ready ? new Color32(230,255,234,255) : InkMid);
            }
            if (MenuButton(new Rect(525,442,550,28),"Wax","ALL-PHONES TV MODE (CLEAR BOTS & FREE ALL 8 SLOTS)",13,Vellum,ok))
                foreach (var slot in mm.Slots)
                    if (slot.IsJoined && slot.Phone == null) mm.Remove(slot);
            if (MenuButton(new Rect(525,478,271,28),"Wood","SWITCH NETWORK",13,Cream,ok)) room.NextAddress();
            if (MenuButton(new Rect(804,478,271,28),"Wood","ONLINE PLAY (WEBRTC BRIDGE)",13,Cream,ok)) AfterNotice(room.Online);
            if (MenuButton(new Rect(525,514,271,28),"Wood","CLOSE ROOM",13,Cream)) { room.CloseRoom(); return; }
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            int seconds = Mathf.CeilToInt(mm.AutoStart);
            if (MenuButton(new Rect(804,514,271,28),"Wax",joined < 2 ? "NEED 2 PLAYERS" : seconds > 0 ? Words.Pack("START NOW ({0}s)",seconds) : "START BRAWL",
                13,Vellum,mm.CanStart())) mm.StartNewMatch();
        }
    }
}
