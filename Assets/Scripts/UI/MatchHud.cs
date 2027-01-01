using System.Collections.Generic;
using RelicRumble.Arena;
using RelicRumble.Classes;
using RelicRumble.Combat;
using RelicRumble.Config;
using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.UI
{
    public partial class PartyHudUI
    {
        private static readonly Color Cream = new Color32(247,228,191,255);
        private static readonly Color Muted = new Color32(218,191,150,255);
        private static readonly Color Rubric = new Color32(91,20,12,255);
        private static readonly Color Dark = new Color32(39,22,11,255);
        private static readonly Color Brass = new Color32(141,99,50,255);
        private static readonly Color Track = new Color32(21,11,7,230);
        private readonly Dictionary<string,Texture2D> _frames = new();
        private readonly Rect[] _healthLabels = new Rect[8];
        private int _labelCount;

        internal void ReserveHealthLabels(List<Rect> occupied)
        {
            float sx = Screen.width / RefWidth, sy = Screen.height / RefHeight;
            for (int i=0;i<_labelCount;i++)
            {
                var r = _healthLabels[i];
                occupied.Add(new Rect(r.x*sx,r.y*sy,r.width*sx,r.height*sy));
            }
        }
        private Font _alegreya, _medium, _italic, _grenze;
        private string _fontsFor;
        private GUIStyle _hudText;
        private Texture2D _shade;
        private int _framesSeen, _fps, _lastFrame;
        private float _sampleStart;

        internal Font Italic => _italic;
        internal Font Grenze => _grenze;

        internal void PrepareHud()
        {
            if (_fontsFor != Words.Code)
            {
                _fontsFor = Words.Code;
                _alegreya = Words.LoadFont("Alegreya");
                _medium = Words.LoadFont("AlegreyaMedium");
                _italic = Words.LoadFont("AlegreyaItalic");
                _grenze = Words.LoadFont("Grenze");
            }
            if (_hudText != null) return;
            _sampleStart = Time.realtimeSinceStartup;
            _whiteTex = new Texture2D(1,1);
            _whiteTex.SetPixel(0,0,Color.white);
            _whiteTex.Apply();
            _hudText = new GUIStyle {clipping = TextClipping.Clip, richText = false};
            // Match the radial gradient on .inmatch-hud::before.
            const int n = 128;
            _shade = new Texture2D(n,n,TextureFormat.RGBA32,false) {wrapMode=TextureWrapMode.Clamp};
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
            {
                var p = new Vector2(x+.5f,y+.5f)/n - Vector2.one*.5f;
                float t = Mathf.InverseLerp(.53f,1,p.magnitude*Mathf.Sqrt(2));
                _shade.SetPixel(x,y,new Color(.102f,.043f,.02f,t*.35f));
            }
            _shade.Apply(false,true);
        }

        private void OnDestroy()
        {
            if (_shade != null) Destroy(_shade);
            if (_pennant != null) Destroy(_pennant);
            if (_whiteTex != null) Destroy(_whiteTex);
            if (_sun != null) Destroy(_sun);
            if (_moon != null) Destroy(_moon);
            if (_tick != null) Destroy(_tick);
        }

        /// <summary>A picture in Scenery/Hud, or in another folder of Scenery if the name has one.</summary>
        private Texture2D Art(string name)
        {
            if (!_frames.TryGetValue(name,out var texture))
                _frames[name] = texture = Resources.Load<Texture2D>("Scenery/"+(name.Contains("/") ? name : "Hud/"+name));
            return texture;
        }

        // CSS frames include a 16px transparent margin for their original shadows.
        internal void Frame(string name, Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = Art(name);
            float dx = 16*r.width/(texture.width*.5f-32);
            float dy = 16*r.height/(texture.height*.5f-32);
            GUI.DrawTexture(new Rect(r.x-dx,r.y-dy,r.width+dx*2,r.height+dy*2),texture);
        }

        /// <summary>For tests: hears every text that is drawn, the size it was meant to have, the size it got, and if it fits.</summary>
        internal static System.Action<string,int,int,bool> Drawn;

        internal void Text(Rect r, string value, int size, Color color, TextAnchor align=TextAnchor.MiddleCenter,
            Font font=null, bool wrap=false)
        {
            // Labels ignore every other event, so there is nothing to measure for them either.
            if (Event.current.type != EventType.Repaint) return;
            value = Words.Show(value);
            int wanted = size;
            if (Words.Dense) size = Mathf.Max(size,12);
            while (size > 9 && (wrap ? Measure(value,size,font,r.width).y>r.height : Measure(value,size,font).x>r.width)) size--;
            if (Drawn != null) Drawn(value,wanted,size,wrap ? Measure(value,size,font,r.width).y<=r.height : Measure(value,size,font).x<=r.width);
            var s = Style(size,font,wrap);
            s.alignment = align;
            s.normal.textColor = color;
            _content.text = value;
            GUI.Label(r,_content,s);
        }

        private GUIStyle Style(int size, Font font, bool wrap)
        {
            _hudText.font = font != null ? font : _alegreya;
            _hudText.fontSize = size;
            _hudText.wordWrap = wrap;
            return _hudText;
        }

        private readonly GUIContent _content = new();
        // Measuring is slow, and most text stays the same from one frame to the next.
        private readonly Dictionary<(string text, int size, Font font, float width),Vector2> _measured = new();
        private int _measuredFor;

        /// <summary>The size of a text as it is shown, on one line, or wrapped if it gets a width.</summary>
        private Vector2 Measure(string text, int size, Font font=null, float width=0)
        {
            var key = (text,size,font,width);
            // Clocks and cooldowns never stop making new texts.
            if (_measured.Count >= 2000 || _measuredFor != Screen.height) _measured.Clear();
            _measuredFor = Screen.height;
            if (_measured.TryGetValue(key,out var result)) return result;
            var s = Style(size,font,width > 0);
            _content.text = text;
            return _measured[key] = width > 0 ? new Vector2(width,s.CalcHeight(_content,width)) : s.CalcSize(_content);
        }

        // ---- Larger match text, for people who asked for it ----

        private static float TextScale => PersonalSettings.Current.textScale;
        private static int Sized(int size) => Mathf.RoundToInt(size*TextScale);

        /// <summary>Draws everything after it larger, away from this point. Put GUI.matrix back afterwards.</summary>
        private static void Grow(float x, float y)
        {
            var from = new Vector3(x,y,0);
            GUI.matrix *= Matrix4x4.TRS(from,Quaternion.identity,new Vector3(TextScale,TextScale,1))*Matrix4x4.Translate(-from);
        }

        internal bool ActionButton(Rect r, string title, bool accent=false, MenuCue cue=MenuCue.Confirm) =>
            WoodButton(r,title,18,accent,cue:cue);

        // In-fight controls retain the original HUD frame.
        private bool HudButton(Rect r, string title, MenuCue cue = MenuCue.Confirm)
        {
            Frame("Button",r);
            if (GUI.enabled && r.Contains(Event.current.mousePosition)) DrawRect(r,new Color(1,.8f,.45f,.17f));
            Text(r,title,r.height>30 ? 17 : 13,Cream);
            return MenuButton(r, cue);
        }

        private void Meter(Rect r, float value, Color color)
        {
            DrawRect(r,Track);
            r.width *= Mathf.Clamp01(value);
            if (r.width>0) DrawRect(r,color);
        }

        private void DrawPause()
        {
            BattlePage();
            Text(new Rect(BattleText,142,350,72),IsOnlineGuest ? "The host paused the match" : "Paused",45,BlueInk,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(BattleText,220,342,74),ArenaBuilder.Instance.Hint,19,Dark,TextAnchor.UpperLeft,_italic,true);
            if (IsOnlineGuest) return;
            if (MatchManager.Instance.Tutorial != null) { DrawTutorialPause(); return; }
            if (ActionButton(new Rect(BattleText,331,294,44),"Resume",true,cue:MenuCue.Back)) MatchManager.Instance.Pause(false);
            if (ActionButton(new Rect(BattleText,384,294,44),"Settings")) OpenSettings();
            if (ActionButton(new Rect(BattleText,437,294,44),"Return to party",cue:MenuCue.Back)) MatchManager.Instance.ReturnToLobby();
        }

        private void DrawInMatchHud()
        {
            PrepareHud();
            GUI.DrawTexture(new Rect(0,0,RefWidth,RefHeight),_shade);
            var mm = MatchManager.Instance;
            int count = mm.Fighters.Count;
            bool compact = count>6;
            float gap = compact ? 7 : 10;
            float width = Mathf.Min(185,(1012-gap*(count-1))/Mathf.Max(1,count));
            for (int i=0;i<count;i++)
            {
                var f = mm.Fighters[i];
                if (f==null) continue;
                var r = new Rect(16+i*(width+gap),12,width,compact ? 72 : 68);
                DrawCard(r,f,mm.Slots[f.SlotIndex],compact);
            }
            if (mm.Tutorial != null)
            {
                DrawTutorial(mm);
                DrawFps();
                return;
            }

            Frame("Clock",new Rect(1042,12,222,48));
            if (mm.IsSuddenDeath) DrawRect(new Rect(1043,13,220,46),new Color(.5f,.08f,.02f,.62f));
            string timer = mm.IsSuddenDeath ? "SUDDEN DEATH!" : Words.Pack("R{0} • {1}s",mm.RoundNumber,Mathf.CeilToInt(mm.RoundTimerRemaining));
            float grow = TextScale-1;
            Text(new Rect(1042,16-grow*12,222,21+grow*24),timer,Sized(16),Cream);
            Text(new Rect(1042,36,222,19+grow*12),ArenaBuilder.Instance.CurrentArenaName,Sized(12),Muted,font:_italic);
            bool leave = false;
            GUI.enabled = !mm.IsPaused && !_leaving;
            if (IsOnlineGuest)
            {
                if (HudButton(new Rect(1156,66,108,28),"Leave [Esc]")) _leaving = true;
            }
            else
            {
                if (HudButton(new Rect(1042,66,108,28),"Pause [Esc]")) mm.Pause(true);
                leave = HudButton(new Rect(1156,66,108,28),"Lobby",MenuCue.Back);
            }
            GUI.enabled = true;
            if (leave) { mm.ReturnToLobby(); return; }

            DrawWorldHealthBars(mm);
            DrawRelicLabels(mm);
            DrawRelicNews(mm);
            var hud = GUI.matrix;
            Grow(640,708);
            DrawPlayerActionDock(mm);
            GUI.matrix = hud;
            if (mm.TitleRemaining>0) DrawBigTitle("BATTLE!",mm.TitleDuration-mm.TitleRemaining,mm.TitleRemaining,false);
            else if (!string.IsNullOrEmpty(mm.StatusBanner))
            {
                bool intro = mm.State==MatchState.Countdown;
                float w = intro ? 540 : 690;
                float y = compact ? 92 : 86;
                // Below the relics on the score cards.
                if (mm.Fighters.Exists(f=>f!=null && f.ActiveRelic!=RelicKind.None)) y += RelicTagHeight;
                Grow(640,y);
                Frame("Scroll",new Rect(640-w/2,y,w,intro ? 78 : 64));
                Text(new Rect(666-w/2,y+(intro ? 7 : 10),w-52,40),Words.Raw(mm.StatusBanner),28,Rubric,font:_grenze);
                if (intro) Text(new Rect(393,y+43,494,25),ArenaBuilder.Instance.Hint,17,Dark,font:_italic);
                GUI.matrix = hud;
                if (intro && mm.EntranceRemaining<=0 && mm.CountdownRemaining>0)
                {
                    int number = Mathf.CeilToInt(mm.CountdownRemaining);
                    float left = mm.CountdownRemaining-number+1;
                    DrawBigTitle(Words.Raw(number.ToString()),1-left,left,true);
                }
            }
            if (!string.IsNullOrEmpty(mm.KillFeedText))
            {
                // It sits right above the dock, which grows upward.
                float foot = TextScale > 1 ? 702-95*TextScale : 605;
                Grow(640,foot);
                var r = new Rect(390,foot-26,500,26);
                DrawRect(r,Track);
                Text(r,Words.Raw(mm.KillFeedText),15,Cream);
                GUI.matrix = hud;
            }
            DrawFps();
        }

        private void DrawFps()
        {
            if (_lastFrame!=Time.frameCount)
            {
                _lastFrame = Time.frameCount;
                _framesSeen++;
                float now = Time.realtimeSinceStartup;
                if (now-_sampleStart >= .5f)
                {
                    _fps = Mathf.RoundToInt(_framesSeen/(now-_sampleStart));
                    _framesSeen = 0;
                    _sampleStart = now;
                }
            }
            if (_fps <= 0 || !PersonalSettings.Current.showFps) return;
            var fps = new Rect(10,712-21*TextScale,58*TextScale,21*TextScale);
            DrawRect(fps,Track);
            Text(fps,Words.Pack("{0}  FPS",_fps),Sized(11),_fps<30 ? new Color(1,.45f,.36f) : Cream);
        }

        /// <summary>Big gold letters that pop in over the arena, hold and fade.</summary>
        /// <param name="flourish">Adds a line with a diamond on both sides, as beside a chapter number in an old book.</param>
        private void DrawBigTitle(string title, float elapsed, float left, bool flourish)
        {
            float pop = Mathf.Clamp01(elapsed/.14f);
            float alpha = Mathf.Min(pop,Mathf.Clamp01(left/.35f));
            float scale = Mathf.Lerp(1.7f,1,1-(1-pop)*(1-pop)) + .04f*elapsed/Mathf.Max(.01f,elapsed+left);
            var center = new Vector3(640,335,0);
            var prev = GUI.matrix;
            GUI.matrix = prev*Matrix4x4.TRS(center,Quaternion.identity,new Vector3(scale,scale,1))*Matrix4x4.Translate(-center);
            var r = new Rect(140,225,1000,220);
            var outline = new Color(Dark.r,Dark.g,Dark.b,alpha*alpha);
            for (int i=0;i<12;i++)
            {
                float a = i*Mathf.PI/6;
                Text(new Rect(r.x+Mathf.Cos(a)*5,r.y+Mathf.Sin(a)*5+2,r.width,r.height),title,170,outline,font:_grenze);
            }
            var gold = new Color(Gold.r,Gold.g,Gold.b,alpha);
            Text(r,title,170,gold,font:_grenze);
            for (int side=-1; flourish && side<=1; side+=2)
            {
                float from = 640+side*88, to = from+side*150*pop;
                void Line(float grow, Color color) => DrawRect(Rect.MinMaxRect(Mathf.Min(from,to)-grow,338-grow,Mathf.Max(from,to)+grow,342+grow),color);
                Line(3,outline);
                Line(0,gold);
                var turned = GUI.matrix;
                var middle = new Vector3(from+side*34,340,0);
                GUI.matrix = turned*Matrix4x4.TRS(middle,Quaternion.Euler(0,0,45),Vector3.one);
                DrawRect(new Rect(-13,-13,26,26),outline);
                DrawRect(new Rect(-9,-9,18,18),gold);
                GUI.matrix = turned;
            }
            GUI.matrix = prev;
        }

        private void DrawCard(Rect r, FighterController f, PlayerSlotSetup slot, bool compact)
        {
            var cls = f.ClassDef;
            Frame(compact ? "CardSmall" : "Card",r);
            // Small cards have no room beside the name, so the crest goes under the health.
            var crest = compact ? new Rect(r.xMax-29,33,23,26.7f) : new Rect(r.x+11,16,34,39.4f);
            GUI.DrawTexture(crest,Art("Hud/Crest"+cls.Id));
            if (!f.IsAlive) DrawRect(r,new Color(.18f,.035f,.02f,.8f));
            Color stripe = f.TeamIndex==0 ? Gold : f.TeamIndex==1 ? new Color(.3f,.74f,1) : cls.AccentColor;
            DrawRect(new Rect(r.x,r.y,6,r.height),stripe);
            float left = r.x+13, wide = r.width-21;
            float x = compact ? left : left+36, w = compact ? wide : wide-36;
            // A fallen fighter's card is dark.
            Color nameInk = f.IsAlive ? Ink : Cream, classInk = f.IsAlive ? InkMid : Muted;
            string health = f.IsAlive ? Words.Pack("{0}/{1}HP",f.CurrentHealth,f.MaxHealth) : "KO";
            Color healthInk = f.IsAlive ? new Color(.13f,.34f,.12f) : Gold;
            // Beside a small card's crest.
            float beside = compact ? w-25 : w;
            bool marked = MarksShown;
            float mark = marked ? 17 : 0;
            if (marked) DrawTeamMark(new Rect(x-2,compact ? 15 : 18,16,16),f.TeamIndex);
            if (TextScale > 1)
            {
                // The card can't grow, so larger text leaves out the class. The crest still shows it.
                float half = compact ? w : w-48;
                Text(new Rect(x+mark,compact ? 9 : 16,half-mark,24),Words.Name(slot.Name),Sized(compact ? 13 : 14),nameInk,TextAnchor.MiddleLeft);
                Text(compact ? new Rect(x+mark,27,beside-mark,20) : new Rect(r.xMax-60,16,53,24),health,Sized(12),healthInk,compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            }
            else
            {
                Text(new Rect(x+mark,compact ? 13 : 15,w-33-mark,18),Words.Name(slot.Name),compact ? 13 : 14,nameInk,TextAnchor.MiddleLeft);
                Text(new Rect(x+mark,compact ? 26 : 29,beside-mark,17),cls.Tuning.displayName,12,classInk,TextAnchor.MiddleLeft);
                Text(new Rect(r.xMax-42,16,35,17),health,11,healthInk,TextAnchor.MiddleRight);
            }
            int goal = ConfigManager.Current.match.pointsToWin;
            float step = Mathf.Min(13,beside/goal);
            for (int j=0;j<goal;j++)
            {
                Vector2 pivot = new Vector2(x+step*(j+.5f),compact ? 51 : 50);
                float s = step*.55f;
                var prev = GUI.matrix;
                // Unity takes this pivot in screen pixels, after the resolution scale.
                GUIUtility.RotateAroundPivot(45,prev.MultiplyPoint(pivot));
                DrawRect(new Rect(pivot.x-s/2,pivot.y-s/2,s,s),Brass);
                DrawRect(new Rect(pivot.x-s/2+1,pivot.y-s/2+1,s-2,s-2),j<slot.Score ? Gold : new Color(.25f,.18f,.12f));
                GUI.matrix = prev;
            }
            float bottom = r.yMax;
            Meter(new Rect(left,bottom-22,wide,7),1-f.AbilityCooldownNormalized,cls.AccentColor);
            Meter(new Rect(left,bottom-11,wide,4),1-f.DashCooldownNormalized,f.IsAlive ? new Color(.27f,.46f,.6f) : Cream);
            if (f.ActiveRelic!=RelicKind.None)
            {
                // What it does matters more here than its name, and the picture tells which one it is.
                var tag = new Rect(r.x+5,bottom,r.width-6,RelicTagHeight);
                DrawRect(tag,Track);
                DrawRect(new Rect(tag.x,tag.y,2,tag.height),Relics.Ink(f.ActiveRelic));
                GUI.DrawTexture(new Rect(tag.x+4,tag.y+1,30,30),RelicPicture(f.ActiveRelic));
                Text(new Rect(tag.x+36,tag.y+1,tag.width-39,tag.height-2),Relics.Effect(f.ActiveRelic),12,Relics.Ink(f.ActiveRelic),TextAnchor.MiddleLeft,wrap:true);
            }
        }

        // ---- Relics ----

        private const float RelicTagHeight = 32, RelicNewsSeconds = 3.5f;

        private Texture2D RelicPicture(RelicKind kind) => Art("Relics/"+kind);

        /// <summary>A large picture of the relic that has just appeared or been picked up, and what it does.</summary>
        private void DrawRelicNews(MatchManager mm)
        {
            if (Relics.NewsAge>RelicNewsSeconds || !mm.IsGameplayActive) return;
            float shown = Mathf.Min(1,Mathf.Min(Relics.NewsAge/.18f,(RelicNewsSeconds-Relics.NewsAge)/.35f));
            var hud = GUI.matrix;
            // It slides in from the edge.
            GUI.matrix = hud*Matrix4x4.Translate(new Vector3(270*(1-shown)*(1-shown),0,0));
            var r = new Rect(1012,104,252,112);
            DrawRect(r,Brass);
            DrawRect(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),new Color(.09f,.047f,.025f,.96f));
            DrawRect(new Rect(r.x+1,r.y+1,3,r.height-2),Relics.Ink(Relics.NewsOf));
            GUI.DrawTexture(new Rect(r.x+8,r.y+7,98,98),RelicPicture(Relics.NewsOf));
            float x = r.x+110, w = r.width-116;
            string headline = Relics.NewsFor<0 ? "A relic appears!" : Words.Pack("{0} has it!",Words.Name(mm.Slots[Relics.NewsFor].Name));
            Text(new Rect(x,r.y+7,w,18),headline,12,Muted,TextAnchor.MiddleLeft,_italic);
            Text(new Rect(x,r.y+24,w,30),Relics.Name(Relics.NewsOf),20,Relics.Ink(Relics.NewsOf),TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(x,r.y+54,w,52),Relics.Effect(Relics.NewsOf),Sized(14),Relics.Ink(Relics.NewsOf),TextAnchor.UpperLeft,wrap:true);
            GUI.matrix = hud;
        }

        /// <summary>The name and effect of every relic that lies in the arena.</summary>
        private void DrawRelicLabels(MatchManager mm)
        {
            var cam = Camera.main;
            if (cam==null || !mm.IsGameplayActive) return;
            foreach (var relic in RelicShrine.Active)
            {
                if (relic==null) continue;
                var p = cam.WorldToViewportPoint(relic.Top);
                if (p.z<=0) continue;
                string name = Relics.Name(relic.Kind), effect = Relics.Effect(relic.Kind);
                float s = TextScale;
                float wide = Mathf.Max(Measure(Words.Show(name),Sized(15),_grenze).x,Measure(Words.Show(effect),Sized(13)).x)+18*s, high = 38*s;
                var r = new Rect(Mathf.Clamp(p.x*RefWidth-wide/2,2,1278-wide),Mathf.Clamp((1-p.y)*RefHeight-high,99,610-high),wide,high);
                // Above the fighters who stand in front of it.
                for (int i=0;i<_labelCount;i++)
                {
                    if (r.y<=101 || !r.Overlaps(_healthLabels[i])) continue;
                    r.y = Mathf.Max(99,_healthLabels[i].y-high-2);
                    i = -1;
                }
                DrawRect(r,Relics.Ink(relic.Kind));
                DrawRect(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),new Color(.09f,.047f,.025f,.94f));
                Text(new Rect(r.x+3,r.y+1*s,r.width-6,19*s),name,Sized(15),Relics.Ink(relic.Kind),font:_grenze);
                Text(new Rect(r.x+3,r.y+18*s,r.width-6,18*s),effect,Sized(13),Relics.Ink(relic.Kind));
            }
        }

        private void DrawWorldHealthBars(MatchManager mm)
        {
            var cam = Camera.main;
            if (cam==null || (mm.State!=MatchState.Playing && mm.State!=MatchState.Countdown)) return;
            int used = 0;
            _labelCount = 0;
            foreach (var f in mm.Fighters)
            {
                if (f==null || !f.IsAlive || (f.IsStealthed && f.IsBot)) continue;
                var p = cam.WorldToViewportPoint(f.transform.position+Vector3.up*2.25f*f.FighterScale);
                // They come in close together, and their tags would hide them.
                if (p.z<=0 || (mm.EntranceRemaining>0 && f.transform.position.z<ArenaBuilder.Instance.Gate.z+5)) continue;
                float wide = TagWidth(MarksShown), high = 29*TextScale;
                var r = new Rect(Mathf.Clamp(p.x*RefWidth-wide/2,2,1278-wide), Mathf.Clamp((1-p.y)*RefHeight-9-high,99,610-high),wide,high);
                float y = r.y;
                for (int j=0;j<used;j++)
                {
                    if (!r.Overlaps(_healthLabels[j])) continue;
                    r.y = _healthLabels[j].y-high-2;
                    j = -1;
                }
                if (r.y<98)
                {
                    r.y = y;
                    for (int j=0;j<used;j++)
                    {
                        if (!r.Overlaps(_healthLabels[j])) continue;
                        r.y = _healthLabels[j].yMax+2;
                        j = -1;
                    }
                }
                _healthLabels[used++] = r;
                _labelCount = used;
                DrawTag(r,f.IsBot ? "BOT" : mm.Tutorial != null ? "YOU" : !IsOnline ? "P"+(f.SlotIndex+1) : f.SlotIndex==Online.OwnSeat ? "YOU" : Words.Name(mm.Slots[f.SlotIndex].Name),
                    f.ClassDef.AccentColor,f.IsBot ? Brass : f.ClassDef.AccentColor,f.CurrentHealth,f.MaxHealth,f.TeamIndex);
            }
        }

        private static bool MarksShown => PersonalSettings.Current.teamMarks && ConfigManager.Current.match.teamMode;
        private static float TagWidth(bool marked) => (marked ? 128 : 100)*TextScale;

        /// <summary>The name and health over a fighter, with a sun or a moon in front if there is room for one.</summary>
        private void DrawTag(Rect r, string name, Color ink, Color edge, int health, int most, int team)
        {
            float s = TextScale;
            if (r.width > 101*s)
            {
                DrawTeamMark(new Rect(r.x,r.y+1.5f*s,26*s,26*s),team);
                r.x += 28*s;
                r.width -= 28*s;
            }
            DrawRect(r,edge);
            DrawRect(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),new Color(.09f,.047f,.025f,.96f));
            Text(new Rect(r.x,r.y,r.width,18*s),name,Sized(14),ink);
            float step = 90*s/Mathf.Max(1,most);
            for (int h=0;h<most;h++)
                DrawRect(new Rect(r.x+6*s+h*step,r.y+19*s,step-3*s,5*s),h<health ? new Color(.25f,.93f,.4f) : new Color(.3f,.14f,.1f));
        }

        // Told apart by shape, not only by color.
        private static readonly string[] SunTiles =
        {
            "......##......",
            ".##...##...##.",
            ".###......###.",
            "..#..####..#..",
            "....######....",
            "...########...",
            "##.########.##",
            "##.########.##",
            "...########...",
            "....######....",
            "..#..####..#..",
            ".###......###.",
            ".##...##...##.",
            "......##......"
        };
        private static readonly string[] MoonTiles =
        {
            ".....####.....",
            "...####.......",
            "..####........",
            ".####.........",
            ".####.........",
            "####..........",
            "####..........",
            "####..........",
            "#####.........",
            ".#####......#.",
            ".############.",
            "..##########..",
            "...########...",
            ".....####....."
        };
        private Texture2D _sun, _moon;

        private void DrawTeamMark(Rect r, int team)
        {
            if (team < 0) return;
            if (_sun == null)
            {
                _sun = TileMark(SunTiles,new Color32(242,194,61,255));
                _moon = TileMark(MoonTiles,new Color32(191,234,242,255));
            }
            GUI.DrawTexture(r,team == 0 ? _sun : _moon);
        }

        /// <summary>A symbol made of square tiles, with a dark tile around every edge.</summary>
        private static Texture2D TileMark(string[] tiles, Color ink)
        {
            int n = tiles.Length, wide = tiles[0].Length;
            bool Filled(int x, int y) => x >= 0 && y >= 0 && x < wide && y < n && tiles[y][x] == '#';
            var mark = new Texture2D(wide+2,n+2,TextureFormat.RGBA32,false) {filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp};
            for (int y=-1;y<=n;y++)
            for (int x=-1;x<=wide;x++)
            {
                bool near = false;
                for (int i=0;i<9;i++) near |= Filled(x+i%3-1,y+i/3-1);
                mark.SetPixel(x+1,n-y,Filled(x,y) ? ink : new Color(.035f,.043f,.07f,near ? 1 : 0));
            }
            mark.Apply(false,true);
            return mark;
        }

        /// <summary>For the Accessibility page: what the name tags look like now.</summary>
        internal void DrawTagExample(Rect area)
        {
            DrawRect(area,new Color(.13f,.1f,.09f,.92f));
            Outline(area,Brass);
            Text(new Rect(area.x+16,area.y+8,300,24),"How it looks in a match",15,Muted,TextAnchor.MiddleLeft,_italic);
            bool marked = PersonalSettings.Current.teamMarks;
            float wide = TagWidth(marked), high = 29*TextScale;
            for (int i=0;i<4;i++)
            {
                var hero = ClassCatalog.GetByIndex(i*2);
                var at = new Rect(area.x+area.width*(i+.5f)/4-wide/2,area.center.y-high/2+10,wide,high);
                DrawTag(at,i == 0 ? "P1" : "BOT",hero.AccentColor,i == 0 ? hero.AccentColor : Brass,5-i,5,i%2);
            }
        }

        private void DrawPlayerActionDock(MatchManager mm)
        {
            // It would cover the drawbridge.
            if ((mm.State!=MatchState.Playing && mm.State!=MatchState.Countdown) || mm.EntranceRemaining>0) return;
            var p1 = mm.Fighters.Find(f=>f!=null && !f.IsBot && f.SlotIndex==RelicRumble.Net.OnlineRoom.LocalSeat);
            if (p1==null || !p1.IsAlive) return;
            var cls = p1.ClassDef;
            string hint = p1.IsAmbushReady ? "Strike from stealth for 5 damage." : cls.AbilityShortHint;
            float height = Measure(Words.Show(hint),12).x>388 ? 95 : 79;
            float top = 708-height;
            Frame("Dock",new Rect(210,top,860,height));
            DrawRect(new Rect(211,top,858,3),cls.AccentColor);

            void Tile(float x,float w,string title,string sub,float ratio,Color color)
            {
                DrawRect(new Rect(x,top+11,w,height-20),new Color(.4f,.27f,.14f,.83f));
                DrawRect(new Rect(x+1,top+12,w-2,height-22),new Color(.18f,.11f,.065f,.94f));
                Text(new Rect(x+5,top+15,w-10,19),title,11,Cream);
                Text(new Rect(x+5,top+32,w-10,height-52),sub,11,Muted);
                Meter(new Rect(x+11,686,w-22,6),ratio,color);
            }

            var binds = PersonalSettings.Current.controls;
            var device = mm.Slots[p1.SlotIndex].Pad >= 0 ? BindDevice.Gamepad : BindDevice.Keyboard1;
            float priReady = 1f - p1.PrimaryCooldownNormalized;
            string atkTitle = binds.DockTitle(device,BindAction.Attack,Words.Upper(cls.BasicAttackName));
            string atkSub;
            if (p1.IsAmbushReady) atkSub = "Ambush (5 dmg)";
            else if (cls.IsMelee) atkSub = Words.Pack("{0} (2 dmg)",cls.BasicAttackName);
            else if (cls.Archetype == AttackArchetype.RangedIce) atkSub = "Piercing ice (1 dmg)";
            else if (cls.Archetype == AttackArchetype.RangedBow) atkSub = p1.ChargeNormalized > 0.01f ? Words.Pack("Drawing {0}% (2 dmg!)",(int)(p1.ChargeNormalized * 100)) : "Hold to draw bow";
            else if (cls.Archetype == AttackArchetype.RangedFireball) atkSub = "Explosive splash (1 dmg)";
            else atkSub = "Homing bolt (1 dmg)";

            bool drawing = cls.Archetype==AttackArchetype.RangedBow && p1.ChargeNormalized>.01f;
            Tile(221,224,atkTitle,atkSub,drawing ? p1.ChargeNormalized : priReady,cls.AccentColor);
            Tile(453,184,Words.Pack("[{0}] {1}",binds.DockCap(device,BindAction.Leap),"LEAP"),p1.DashCooldownNormalized>.01f ? "Recharging..." : "Dodge / Walls / Moats",1-p1.DashCooldownNormalized,new Color(.67f,.91f,1));

            bool ready = p1.AbilityCooldownNormalized<=.01f;
            float active = p1.AbilityActiveSecondsRemaining;
            string status = active>.05f ? Words.Pack("ACTIVE {0}s",active.ToString("0.0")) : ready ? "READY!" : Words.Pack("{0}s",p1.AbilityCooldownSecondsRemaining.ToString("0.0"));
            DrawRect(new Rect(645,top+11,414,height-20),new Color(.25f,.15f,.08f,.95f));
            DrawRect(new Rect(645,top+11,5,height-20),cls.AccentColor);
            Text(new Rect(660,top+16,164,19),binds.DockTitle(device,BindAction.Ability,Words.Upper(cls.Tuning.abilityName)),13,Cream,TextAnchor.MiddleLeft);
            var role = new Rect(828,top+17,116,17);
            DrawRect(role,cls.AccentColor*.34f);
            Text(role,cls.AbilityRoleTag,10,Cream);
            Text(new Rect(947,top+16,101,19),status,12,Gold,TextAnchor.MiddleRight);
            Text(new Rect(660,top+35,388,height-56),hint,12,Muted,TextAnchor.MiddleLeft,wrap:true);
            Meter(new Rect(660,686,388,6),1-p1.AbilityCooldownNormalized,active>.05f ? Gold : cls.AccentColor);
        }

        private void DrawMatchOverOverlay()
        {
            PrepareHud();
            var mm = MatchManager.Instance;
            Chronicle(new Rect(0,0,RefWidth,RefHeight),196,192);
            string stage = mm.State==MatchState.Standings ? "Leaderboard" : "Final leaderboard";
            Text(new Rect(220,85,840,24),Words.Pack("{0}  •  Round {1}  •  First to {2} wins",stage,mm.RoundNumber,ConfigManager.Current.match.pointsToWin),16,Scarlet,TextAnchor.MiddleLeft);
            Text(new Rect(220,107,840,46),Words.Raw(mm.StatusBanner),36,BlueInk,TextAnchor.MiddleLeft,_grenze);
            void Row(float y, string[] cells, Color color)
            {
                int[] widths = {60,181,140,75,75,105,96,90};
                int x = 229;
                for (int i=0;i<cells.Length;i++)
                {
                    Text(new Rect(x,y,widths[i]-5,33),cells[i],Sized(16),color);
                    x+=widths[i];
                }
            }
            DrawRect(new Rect(226,162,828,33),BlueInk);
            Row(162,new[]{"Rank","Fighter","Class","Wins","KOs","Outlasted","Round","Points"},Cream);
            float top = 196;
            foreach (var s in mm.Standings)
            {
                DrawRect(new Rect(226,top,828,34),s.WonRound ? Scarlet : new Color(.47f,.27f,.10f,.09f));
                string team = ConfigManager.Current.match.teamMode ? Words.Show(s.TeamIndex==0 ? "Sun" : "Moon")+"   " : "";
                Row(top,new[] {"#"+s.Rank,team+Words.Name(s.Name),ClassCatalog.Get(s.SelectedClass).Tuning.displayName,s.Score.ToString(),
                    s.MatchKills.ToString(),s.Outlasted.ToString(),"+"+s.Gained,s.Points.ToString()},s.WonRound ? Cream : Dark);
                top+=36;
            }
            Text(new Rect(220,494,840,26),"100 points per win   •   10 per KO   •   1 per rival outlasted",16,Dark,font:_italic);
            Text(new Rect(220,522,840,39),Words.Raw(mm.BuildAwardsSummary()),15,Rubric,wrap:true);
            if (mm.State==MatchState.Standings) return;
            if (IsOnlineGuest)
            {
                Text(new Rect(392,574,260,44),"Waiting for the host...",19,Dark,font:_italic);
                if (ActionButton(new Rect(678,574,210,44),"Leave game",cue:MenuCue.Back)) LeaveFight();
            }
            else
            {
                if (ActionButton(new Rect(417,574,210,44),"Rematch",true)) mm.StartNewMatch();
                if (ActionButton(new Rect(653,574,210,44),"Return to party",cue:MenuCue.Back)) mm.ReturnToLobby();
            }
        }
    }
}
