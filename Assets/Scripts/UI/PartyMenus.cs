using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Net;
using UnityEngine;

namespace RelicRumble.UI
{
    // The lobby, arena picker and phone room use a 1280x720 canvas.
    public partial class PartyHudUI
    {
        internal static readonly Color Ink = new Color32(33,19,8,255);
        internal static readonly Color InkMid = new Color32(63,40,20,255);
        private static readonly Color Wine = new Color32(134,31,22,255);
        private static readonly Color Amber = new Color32(239,200,112,255);

        private static (string key, string action)[] FooterHints(bool pad)
        {
            var b = PersonalSettings.Current.controls;
            if (pad) return new[]
            {
                ("D-pad","Class"),("Start","Start / Pause"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Attack),"Attack"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Leap),"Leap"),
                (ControlBindings.ShortLabel("East"),"Leave"),
                (b.ActionCap(BindDevice.Gamepad,BindAction.Ability),"Ability")
            };
            return new[]
            {
                (b.MoveCap(),"Move"),("Mouse","Aim"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Attack),"Attack"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Leap),"Leap"),
                (b.ActionCap(BindDevice.Keyboard1,BindAction.Ability),"Ability")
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

        internal void Outline(Rect r, Color color, float width = 1)
        {
            DrawRect(new Rect(r.x,r.y,r.width,width),color);
            DrawRect(new Rect(r.x,r.yMax-width,r.width,width),color);
            DrawRect(new Rect(r.x,r.y+width,width,r.height-width*2),color);
            DrawRect(new Rect(r.xMax-width,r.y+width,width,r.height-width*2),color);
        }

        internal enum LobbySheet { None, Details, Rules }
        private LobbySheet _lobbySheet;
        internal static readonly Color BlueInk = new Color32(15,36,48,255);
        private static readonly Color Scarlet = new Color32(159,39,22,255);
        private static readonly Color Paper = new Color32(255,236,196,255);
        private static readonly Color Hairline = new Color32(24,42,48,74);

        private bool Link(Rect r, string label, int size, Color ink, TextAnchor anchor = TextAnchor.MiddleCenter, MenuCue cue = MenuCue.Confirm)
        {
            bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
            Text(r,label,size,hover ? Color.Lerp(ink,Amber,.48f) : ink,anchor);
            if (hover) DrawRect(new Rect(r.x,r.yMax-2,r.width,2),ink);
            return MenuButton(r, cue);
        }

        private void DrawLobby()
        {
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
            Backdrop("Hillside");
            DrawSpotlight(focus);
            if (_lobbySheet != LobbySheet.None)
            {
                if (_lobbySheet == LobbySheet.Details) DrawDetails(focus);
                else DrawRules();
                if (Link(new Rect(52,22,155,34),"BACK (ESC)",15,Scarlet,TextAnchor.MiddleLeft,cue:MenuCue.Back))
                    _lobbySheet = LobbySheet.None;
                return;
            }

            DrawTopActions();
            Text(new Rect(50,56,512,92),Words.Raw("Relic Rumble"),70,BlueInk,TextAnchor.MiddleLeft,_grenze);
            DrawRoster(focus,room);
            DrawFooter();
        }

        private void DrawTopActions()
        {
            float right = 1241;
            bool Action(string label, float width)
            {
                right -= width;
                bool clicked = Link(new Rect(right,25,width,34),label,14,BlueInk);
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
                if (Link(new Rect(52,22,240,34),Words.Pack("ONLINE {0}/8  •  {1}",players,Words.Raw(Online.Code)),
                    15,Scarlet,TextAnchor.MiddleLeft)) OpenOnlinePanel();
            }
            else if (Link(new Rect(52,22,180,34),"MAIN MENU",15,Scarlet,TextAnchor.MiddleLeft,cue:MenuCue.Back)) ReturnToMainMenu();
        }

        private void DrawRules()
        {
            var cfg = ConfigManager.Current;
            Text(new Rect(50,72,458,76),"MATCH RULES",44,BlueInk,TextAnchor.MiddleLeft,_grenze);
            bool Rule(int index, string name, string value)
            {
                float y = 188+index*73;
                var r = new Rect(52,y,448,68);
                DrawRect(new Rect(52,y,448,1),Hairline);
                Text(new Rect(52,y,132,68),name,16,BlueInk,TextAnchor.MiddleLeft);
                bool hover = !IsOnlineGuest && r.Contains(Event.current.mousePosition);
                Text(new Rect(188,y,280,68),value,20,hover ? Scarlet : BlueInk,TextAnchor.MiddleRight);
                if (IsOnlineGuest) return false;
                Text(new Rect(476,y,24,68),">",24,Scarlet);
                return MenuButton(r, MenuCue.Move);
            }
            bool changed = false;
            if (Rule(0,"MODE",cfg.match.teamMode ? "TEAMS (SUN vs MOON)" : "FREE-FOR-ALL"))
            {
                cfg.match.teamMode = !cfg.match.teamMode;
                changed = true;
            }
            if (Rule(1,"ARENA",cfg.arena.arenaPreset == 0 ? Words.Pack("ROTATE ALL {0}",ArenaThemeBlueprints.Count) :
                Words.Upper(ArenaBuilder.GetThemeName(cfg.arena.arenaPreset)))) PickingArena = true;
            if (Rule(2,"FIRST TO",cfg.match.pointsToWin == 1 ? "1 WIN" : Words.Pack("{0} WINS",cfg.match.pointsToWin)))
            {
                cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 1 : cfg.match.pointsToWin+1;
                changed = true;
            }
            if (changed) ConfigManager.NotifyLiveEdit();
        }

        private void DrawSpotlight(PlayerSlotSetup focus)
        {
            var hero = ClassCatalog.Get(focus.SelectedClass);
            var studio = ClassPortraitStudio.Instance;
            if (studio != null) studio.Preview = hero.Id;
            DrawPortrait(new Rect(795,110,446,446),hero.Id);
            if (_lobbySheet == LobbySheet.Details) return;
            // With the details open, the name is at the top of them.
            Text(new Rect(866,514,304,54),hero.Tuning.displayName,43,Paper,TextAnchor.MiddleCenter,_grenze);
            if (_lobbySheet != LobbySheet.None) return;

            var mm = MatchManager.Instance;
            bool editable = MatchManager.CanEdit(focus);
            if (editable)
            {
                if (Link(new Rect(818,519,46,45),"<",30,Amber,cue:MenuCue.Move)) mm.CycleSlotClass(focus.SlotIndex,-1);
                if (Link(new Rect(1172,519,46,45),">",30,Amber,cue:MenuCue.Move)) mm.CycleSlotClass(focus.SlotIndex,1);
            }
            if (TextWithLink(new Rect(828,565,380,46),hero.Summary,"More details",16)) _lobbySheet = LobbySheet.Details;
            DrawLevels(hero,828,616,116,16,13,Paper,new Color(Paper.r,Paper.g,Paper.b,.24f),Amber);
            for (int i=0;i<ClassCatalog.All.Count;i++)
            {
                var def = ClassCatalog.GetByIndex(i);
                var r = new Rect(798+i*55,648,54,54);
                bool selected = def == hero;
                bool hover = editable && r.Contains(Event.current.mousePosition);
                var thumb = studio?.GetThumbnail(def.Id);
                if (thumb != null) GUI.DrawTexture(r,thumb);
                if (selected || hover) DrawRect(new Rect(r.x+6,r.yMax+3,42,selected ? 3 : 1),selected ? Amber : Paper);
                if (!editable || !MenuButton(r)) continue;
                if (!focus.IsJoined) mm.ToggleSlotMode(focus.SlotIndex);
                mm.SetSlotClass(focus.SlotIndex,def.Id);
            }
        }

        /// <summary>For tests: where the lobby's "More details" is.</summary>
        internal Rect DetailsLink { get; private set; }

        /// <summary>A wrapped text with a link straight after its last word.</summary>
        private bool TextWithLink(Rect r, string text, string link, int size)
        {
            int wanted = size;
            text = Words.Show(text);
            link = Words.Show(link);
            // All of it is one text, so that it wraps and is centered as one. The link's own words stay on one line.
            string before = text+" ";
            while (true)
            {
                before = text+" ";
                if (At(0).y < At(link.Length).y) before = text+"\n";
                if (size <= 9 || Measure(before+link,size,_medium,r.width).y <= r.height) break;
                size--;
            }
            Vector2 At(int letter)
            {
                var style = Style(size,_medium,true);
                style.alignment = TextAnchor.MiddleCenter;
                _content.text = before+link;
                return style.GetCursorPixelPosition(r,_content,before.Length+letter);
            }

            var end = At(link.Length);
            var line = Measure(link,size,_medium);
            var spot = new Rect(end.x-line.x,end.y,line.x,line.y);
            DetailsLink = spot;
            if (Event.current.type == EventType.Repaint)
            {
                bool fits = Measure(before+link,size,_medium,r.width).y <= r.height;
                Drawn?.Invoke(text,wanted,size,fits);
                Drawn?.Invoke(link,wanted,size,fits);
                var style = Style(size,_medium,true);
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = Paper;
                style.richText = true;
                _content.text = $"{before}<color=#{ColorUtility.ToHtmlStringRGB(Amber)}>{link}</color>";
                GUI.Label(r,_content,style);
                style.richText = false;
                bool hover = GUI.enabled && spot.Contains(Event.current.mousePosition);
                DrawRect(new Rect(spot.x,spot.yMax-3,spot.width,hover ? 2 : 1),Amber);
            }
            return MenuButton(new Rect(spot.x-4,spot.y,spot.width+8,spot.height));
        }

        /// <summary>The fighter's three bars, in the lobby and in the details.</summary>
        private void DrawLevels(ClassDefinition hero, float x, float y, float width, float gap, int size, Color ink, Color empty, Color full)
        {
            void Level(string label, float value)
            {
                Text(new Rect(x,y,width,size+7),label,size,ink,TextAnchor.MiddleLeft);
                DrawRect(new Rect(x,y+size+8,width,4),empty);
                DrawRect(new Rect(x,y+size+8,width*value,4),full);
                x += width+gap;
            }
            Level("ATTACK",FighterLevels.Attack(hero));
            Level("SPEED",FighterLevels.Speed(hero));
            Level("ABILITY CD",FighterLevels.Recharge(hero));
        }

        private void DrawDetails(PlayerSlotSetup focus)
        {
            var hero = ClassCatalog.Get(focus.SelectedClass);
            var tuning = hero.Tuning;
            Text(new Rect(50,63,470,62),tuning.displayName,46,BlueInk,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(52,129,460,25),Words.Upper(tuning.title),16,Scarlet,TextAnchor.MiddleLeft);
            Text(new Rect(52,160,460,59),hero.LoreBlurb,17,InkMid,TextAnchor.UpperLeft,_italic,true);
            string damage = hero.IsMelee ? "2 DAMAGE" : hero.Archetype == AttackArchetype.RangedBow ? "1–2 DAMAGE" : "1 DAMAGE";
            Text(new Rect(52,222,215,29),tuning.weaponName,18,BlueInk,TextAnchor.MiddleLeft);
            Text(new Rect(267,222,240,29),Words.Pack("{0}  •  {1}",hero.IsMelee ? "MELEE" : "RANGED",damage),15,Scarlet,TextAnchor.MiddleRight);
            DrawLevels(hero,52,266,137,22,14,BlueInk,Hairline,Scarlet);

            var binds = PersonalSettings.Current.controls;
            var device = focus.Pad >= 0 ? BindDevice.Gamepad : BindDevice.Keyboard1;
            DrawSkill(319,binds.ActionCap(device,BindAction.Attack),hero.BasicAttackName,
                hero.IsMelee ? "PRIMARY MELEE" : "PRIMARY SHOT",hero.BasicAttackSummary,null);
            DrawSkill(437,binds.ActionCap(device,BindAction.Ability),tuning.abilityName,
                hero.AbilityRoleTag,tuning.abilityDescription,Words.Pack("{0}s CD",tuning.abilityCooldown.ToString("0.0")));
            int i = 0;
            foreach (var (key,action) in FooterHints(MatchManager.Instance.Slots.Exists(s => s.Pad >= 0)))
            {
                float x = 52+i%2*202, y = 566+i/2*30;
                Text(new Rect(x,y,78,26),key,14,Scarlet,TextAnchor.MiddleLeft);
                Text(new Rect(x+80,y,120,26),action,15,BlueInk,TextAnchor.MiddleLeft,_medium);
                i++;
            }
        }

        private void DrawSkill(float y, string key, string title, string role, string description, string cooldown)
        {
            DrawRect(new Rect(52,y,444,1),Hairline);
            Text(new Rect(52,y+6,245,34),title,22,BlueInk,TextAnchor.MiddleLeft);
            Text(new Rect(304,y+6,192,34),role,13,Scarlet,TextAnchor.MiddleRight);
            Text(new Rect(52,y+42,440,49),description,16,InkMid,TextAnchor.UpperLeft,_medium,true);
            Text(new Rect(52,y+89,180,23),key,15,Scarlet,TextAnchor.MiddleLeft);
            if (cooldown != null) Text(new Rect(315,y+89,144,23),cooldown,14,InkMid,TextAnchor.MiddleRight);
        }

        private void DrawRoster(PlayerSlotSetup focus, PhoneRoom room)
        {
            var mm = MatchManager.Instance;
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            Text(new Rect(52,158,308,46),"Fighters",33,BlueInk,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(365,158,135,46),Words.Raw($"{joined} / {mm.Slots.Count}"),19,BlueInk,TextAnchor.MiddleRight);
            DrawRect(new Rect(52,205,448,2),BlueInk);

            void Join(PlayerSlotSetup slot)
            {
                mm.ToggleSlotMode(slot.SlotIndex);
                _focusedSlotIndex = slot.SlotIndex;
            }
            var open = mm.Slots.Find(s => s.SlotIndex > 0 && !s.IsJoined);
            bool canJoinKeyboard = !IsOnline && !mm.Slots[0].IsJoined;
            bool botFirst = !IsOnline && !canJoinKeyboard;
            if (!IsOnlineGuest && open != null &&
                Link(new Rect(botFirst ? 52 : 213,213,115,34),"+ ADD BOT",16,Scarlet,
                    botFirst ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter)) Join(open);
            if (mm.CanJoinSecondKeyboard && Link(new Rect(172,213,158,34),"+ KEYBOARD 2",16,Scarlet))
            {
                mm.JoinSecondKeyboard();
                _focusedSlotIndex = 1;
            }
            if (IsOnline)
            {
                Text(new Rect(52,213,156,34),"Invite code",17,BlueInk,TextAnchor.MiddleLeft);
                Text(new Rect(333,213,94,34),Words.Raw(Online.Code),17,BlueInk);
                if (Link(new Rect(431,213,69,34),Time.unscaledTime < _copiedUntil ? "COPIED!" : "COPY",14,Scarlet)) CopyCode();
            }
            else
            {
                if (canJoinKeyboard && Link(new Rect(52,213,156,34),"+ KEYBOARD",16,Scarlet,TextAnchor.MiddleLeft))
                    Join(mm.Slots[0]);
                if (room != null)
                {
                    int phones = mm.Slots.FindAll(s => s.Phone?.Connected == true).Count;
                    string qr = room.Room == null ? "PHONE QR" : Words.Pack("PHONES {0}/8  •  {1}",phones,Words.Raw(room.Room));
                    if (Link(new Rect(333,213,167,34),qr,16,Scarlet,TextAnchor.MiddleRight)) room.Open();
                }
            }

            // Draw only occupied seats. Their input and ownership stay tied to the original slot.
            float y = 256;
            foreach (var slot in mm.Slots)
            {
                if (!slot.IsJoined) continue;
                DrawSeat(slot,y,slot == focus);
                y += 36;
            }
            if (!IsOnline && joined < mm.Slots.Count)
            {
                Text(new Rect(52,y+8,158,30),"Bluetooth gamepad",15,BlueInk,TextAnchor.MiddleLeft);
                Text(new Rect(211,y+8,289,30),"Pair in device settings  ·  A / × to join",15,InkMid,TextAnchor.MiddleRight,_italic);
            }
        }

        private void DrawSeat(PlayerSlotSetup slot, float y, bool selected)
        {
            var mm = MatchManager.Instance;
            int index = slot.SlotIndex;
            var row = new Rect(52,y,448,36);
            if (selected || row.Contains(Event.current.mousePosition))
                DrawRect(row,new Color(0.3f,.12f,.04f,selected ? .12f : .06f));
            if (selected) DrawRect(new Rect(52,y,4,36),Scarlet);
            var def = ClassCatalog.Get(slot.SelectedClass);
            var face = ClassPortraitStudio.Instance?.GetThumbnail(def.Id);
            if (face != null) GUI.DrawTexture(new Rect(60,y,36,36),face);
            Text(new Rect(100,y,110,36),Words.Name(slot.Name),16,BlueInk,TextAnchor.MiddleLeft);
            Text(new Rect(211,y,108,36),def.Tuning.displayName,16,selected ? Scarlet : BlueInk,TextAnchor.MiddleLeft);

            string source;
            if (IsOnline && !slot.IsBot)
                source = slot.Online?.Connected == false ? "RECONN..." : index == Online.OwnSeat ? "YOU" : index == 0 ? "HOST" : "ONLINE";
            else if (slot.Phone != null)
                source = !slot.Phone.Connected ? "RECONN..." : slot.Phone.Ready ? "READY" : "PHONE";
            else if (slot.Pad >= 0) source = Words.Pack("PAD {0}",slot.Pad+1);
            else source = slot.IsBot ? "BOT" : index == 0 ? "HOST KB" : "KEYS 2";
            Text(new Rect(320,y,81,36),source,12,InkMid);

            if (ConfigManager.Current.match.teamMode)
            {
                string team = slot.TeamIndex == 0 ? "SUN" : "MOON";
                var toggle = new Rect(402,y,64,36);
                if (!MatchManager.CanEdit(slot)) Text(toggle,team,13,BlueInk);
                else if (Link(toggle,team,13,Scarlet)) mm.ToggleSlotTeam(index);
            }
            if (!IsOnlineGuest && !(IsOnline && index == 0) && Link(new Rect(468,y,32,36),"×",21,Scarlet,cue:MenuCue.Back))
            {
                mm.Remove(slot);
                return;
            }
            if (MenuButton(row, MenuCue.Move)) _focusedSlotIndex = index;
        }

        private Texture2D _pennant;

        // A forked fly with two narrow woven stripes. Build the alpha mask once.
        private static Texture2D MakePennant()
        {
            const int w = 660, h = 132;
            var cloth = new Texture2D(w,h,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w*h];
            for (int y=0;y<h;y++)
            {
                int edge = Mathf.Min(y,h-1-y);
                int end = w-edge;
                for (int x=0;x<end;x++)
                {
                    int seam = Mathf.Min(edge,end-x);
                    pixels[y*w+x] = seam == 8 || seam == 9 ? new Color32(244,178,97,255) :
                        seam < 8 ? new Color32(125,28,18,255) : new Color32(166,38,23,255);
                }
            }
            cloth.SetPixels32(pixels);
            cloth.Apply(false,true);
            return cloth;
        }

        private void DrawFooter()
        {
            var mm = MatchManager.Instance;
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            int seconds = Mathf.CeilToInt(mm.AutoStart);
            if (seconds > 0)
                Text(new Rect(52,575,416,30),Words.Pack("ALL PHONES READY — STARTING IN {0}...",seconds),15,Scarlet,TextAnchor.MiddleLeft);
            bool waiting = IsOnlineGuest;
            string label = waiting ? "WAITING FOR THE HOST" : seconds > 0 ? Words.Pack("START NOW ({0}s)",seconds) : joined < 2 ? "QUICK MATCH (ENTER)" :
                mm.CanStart() ? "START MATCH (ENTER)" : IsOnline ? "CHECK TEAMS" : "CHECK TEAMS OR PHONES";
            var start = new Rect(0,603,304,66);
            if (_pennant == null) _pennant = MakePennant();
            var tint = GUI.color;
            if (waiting) GUI.color = Color.gray;
            GUI.DrawTexture(start,_pennant);
            GUI.color = tint;
            bool hover = !waiting && start.Contains(Event.current.mousePosition);
            Text(new Rect(12,603,254,66),label,21,hover ? Color.white : Paper);
            if (!waiting)
            {
                if (joined < 2 || mm.CanStart()) HoverCue(start);
                if (GUI.Button(start, GUIContent.none, GUIStyle.none)) StartPartyMatch();
            }
            if (Link(new Rect(307,613,143,46),"MATCH RULES",16,Scarlet)) _lobbySheet = LobbySheet.Rules;
        }

        private void DrawArenaPicker()
        {
            Chronicle(new Rect(0,0,RefWidth,RefHeight),0,0);
            // Only the lower margin has room for a miniature on this spread.
            GUI.DrawTextureWithTexCoords(new Rect(1158,628,122,92),Art("Menus/Chronicle"),
                new Rect(.84f,0,.16f,.30f));
            DrawRect(new Rect(58,152,212,2),Scarlet);
            DrawRect(new Rect(58,152,1164,1),Hairline);
            int selected = ConfigManager.Current.arena.arenaPreset;
            Text(new Rect(58,101,500,50),"Choose an arena",38,BlueInk,TextAnchor.MiddleLeft,_grenze);
            if (WoodButton(new Rect(1060,110,110,32),Words.Pack("Rotate all {0}",ArenaThemeBlueprints.Count),13,selected == 0))
                SelectArena(0);
            if (WoodButton(new Rect(1182,110,40,32),"×",17,cue:MenuCue.Back)) _pickingArena = false;
            if (WoodButton(new Rect(876,110,44,32),"<",18,enabled:_arenaPage>0,cue:MenuCue.Move)) _arenaPage--;
            if (WoodButton(new Rect(990,110,44,32),">",18,enabled:_arenaPage<1,cue:MenuCue.Move)) _arenaPage++;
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
                var preview = new Rect(r.x+2,r.y+3,r.width-4,124);
                GUI.DrawTexture(preview,Art("Menus/Realm"+bp.Id),ScaleMode.ScaleAndCrop);
                if (bp.Id == selected || r.Contains(Event.current.mousePosition))
                {
                    DrawRect(new Rect(r.x,r.y+128,r.width,r.height-128),new Color(.57f,.12f,.05f,.09f));
                    Outline(r,bp.Id == selected ? Scarlet : Brass,2);
                }
                Text(new Rect(r.x+13,r.y+133,198,32),bp.Name,21,bp.Id == selected ? Rubric : Ink,TextAnchor.MiddleLeft,_grenze);
                Text(new Rect(r.x+13,r.y+164,198,42),bp.Hint,15,InkMid,TextAnchor.UpperLeft,_italic,true);
                if (MenuButton(r)) SelectArena(bp.Id);
            }
        }

        private void DrawNewArenas(int selected)
        {
            for (int i = FirstPage; i < ArenaThemeBlueprints.Count; i++)
            {
                var bp = ArenaThemeBlueprints.Get(i + 1);
                var r = new Rect(59+(i-FirstPage)%2*588,174+(i-FirstPage)/2*225,575,207);
                bool focus = selected == bp.Id || r.Contains(Event.current.mousePosition);
                if (focus) Outline(r,bp.Id == selected ? Scarlet : Brass,2);
                GUI.DrawTexture(new Rect(r.x+9,r.y+9,336,189),Art("Menus/Realm"+bp.Id));
                Text(new Rect(r.x+353,r.y+20,213,73),bp.Name,24,focus ? Rubric : Ink,TextAnchor.MiddleCenter,_grenze,true);
                DrawRect(new Rect(r.x+375,r.y+100,169,1),new Color(.44f,.25f,.1f,.5f));
                Text(new Rect(r.x+359,r.y+107,201,85),bp.Hint,16,InkMid,TextAnchor.MiddleCenter,_italic,true);
                if (MenuButton(r)) SelectArena(bp.Id);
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
            Chronicle(new Rect(0,0,RefWidth,RefHeight),171,158);
            DrawRect(new Rect(205,183,870,1),Hairline);
            DrawRect(new Rect(514,200,1,406),Hairline);
            DrawRect(new Rect(221,198,268,269),Color.white);
            DrawRect(new Rect(221,478,268,53),BlueInk);
            Text(new Rect(205,104,750,50),"Phone Controllers — Scan to Join",37,BlueInk,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(205,149,850,22),"Up to 8 friends turn their phones into horizontal arcade controllers — no app install needed.",
                14,InkMid,TextAnchor.MiddleLeft,_italic);
            if (WoodButton(new Rect(976,113,99,28),"CLOSE (ESC)",13,cue:MenuCue.Back)) room.Visible = false;

            if (ok) GUI.DrawTexture(new Rect(234,211,242,242),room.Code);
            else Text(new Rect(240,215,230,230),"No room",18,Rubric);
            Text(new Rect(232,478,108,53),"ROOM CODE",11,new Color32(207,181,136,255),TextAnchor.MiddleLeft);
            Text(new Rect(340,478,137,53),ok ? string.Join(" ",room.Room.ToCharArray()) : "----",28,Amber,TextAnchor.MiddleRight);
            Text(new Rect(214,543,282,30),ok ? Words.Raw(room.Url) : "",12,InkMid,TextAnchor.MiddleLeft,_medium);
            if (WoodButton(new Rect(205,579,147,28),Time.unscaledTime < _copiedUntil ? "COPIED!" : "COPY LINK",13,enabled:ok))
            {
                GUIUtility.systemCopyBuffer = room.Url;
                _copiedUntil = Time.unscaledTime+1.6f;
            }
            if (WoodButton(new Rect(358,579,147,28),"TEST IN BROWSER",13,enabled:ok)) Application.OpenURL(room.Url);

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
                if (slot.IsJoined) DrawRect(r,new Color(.37f,.22f,.08f,.10f));
                DrawRect(new Rect(r.x,r.yMax-1,r.width,1),Hairline);
                if (slot.Phone != null) Outline(r,Color.Lerp(def.AccentColor,InkMid,.4f));
                string tag = !slot.IsJoined ? "OPEN FOR QR" : slot.Phone != null ?
                    !slot.Phone.Connected ? "RECONN..." : slot.Phone.Ready ? "READY" : Words.Upper(def.Tuning.displayName) :
                    slot.Pad >= 0 ? "GAMEPAD" : slot.IsBot ? "BOT" : i == 0 ? "HOST KB" : "KEYS 2";
                bool ready = slot.Phone?.Connected == true && slot.Phone.Ready;
                float width = Width(tag,10)+14;
                Text(new Rect(r.x+11,r.y,26,33),$"P{i+1}",12,Rubric,TextAnchor.MiddleLeft);
                Text(new Rect(r.x+41,r.y,r.width-width-60,33),slot.IsJoined ? Words.Name(slot.Name) : "Empty Slot",14,Ink,TextAnchor.MiddleLeft);
                var badge = new Rect(r.xMax-width-10,r.y+8,width,17);
                DrawRect(badge,ready ? new Color32(36,82,45,255) : new Color(.4f,.26f,.1f,.18f));
                Text(badge,tag,10,ready ? new Color32(230,255,234,255) : InkMid);
            }
            if (WoodButton(new Rect(525,442,550,28),"ALL-PHONES TV MODE (CLEAR BOTS & FREE ALL 8 SLOTS)",13,enabled:ok))
                foreach (var slot in mm.Slots)
                    if (slot.IsJoined && slot.Phone == null) mm.Remove(slot);
            if (WoodButton(new Rect(525,478,271,28),"SWITCH NETWORK",13,enabled:ok)) room.NextAddress();
            if (WoodButton(new Rect(804,478,271,28),"ONLINE PLAY (WEBRTC BRIDGE)",13,enabled:ok)) AfterNotice(room.Online);
            if (WoodButton(new Rect(525,514,271,28),"CLOSE ROOM",13,cue:MenuCue.Back)) { room.CloseRoom(); return; }
            int joined = mm.Slots.FindAll(s => s.IsJoined).Count;
            int seconds = Mathf.CeilToInt(mm.AutoStart);
            if (WoodButton(new Rect(804,514,271,28),joined < 2 ? "NEED 2 PLAYERS" : seconds > 0 ? Words.Pack("START NOW ({0}s)",seconds) : "START BRAWL",
                13,true,mm.CanStart())) mm.StartNewMatch();
        }
    }
}
