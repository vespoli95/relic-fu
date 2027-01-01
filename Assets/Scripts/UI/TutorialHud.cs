using RelicRumble.Arena;
using RelicRumble.Config;
using RelicRumble.Core;
using RelicRumble.Input;
using UnityEngine;

namespace RelicRumble.UI
{
    // The tutorial on the screen: its glowing button in the main menu, the lesson at the bottom of the practice round, and its end.
    public partial class PartyHudUI
    {
        // Each lesson's name and why it matters. Its buttons follow the live bindings.
        private static readonly (string title, string why)[] LessonTexts =
        {
            ("Walk around", "That's you, the Templar."),
            ("Hit the training bot", "Get close and face it. It won't fight back yet."),
            ("Leap", "It clears low walls, and for a moment nothing can hurt you."),
            ("Use your ability", "Every fighter has one. It needs time to recharge."),
            ("Take the relic", "Walk into it. Relics make you stronger until the round ends."),
            ("Send the bot flying", "With the Silver Arm, your hits throw rivals far."),
            ("Win the fight", "The last one standing wins the round.")
        };

        private static string[] LessonCaps(Lesson lesson, bool onPad)
        {
            var b = PersonalSettings.Current.controls;
            var device = onPad ? BindDevice.Gamepad : BindDevice.Keyboard1;
            return lesson switch
            {
                Lesson.Move or Lesson.TakeRelic => new[] { onPad ? "Left stick" : b.MoveCap() },
                Lesson.Attack or Lesson.Throw or Lesson.Fight => onPad
                    ? new[] { b.TutorialCap(device, BindAction.Attack) }
                    : new[] { "Mouse", b.TutorialCap(device, BindAction.Attack) },
                Lesson.Leap => new[] { b.TutorialCap(device, BindAction.Leap) },
                _ => new[] { b.TutorialCap(device, BindAction.Ability) }
            };
        }
        private static readonly string[] TickTiles =
        {
            "..........##",
            ".........###",
            "........###.",
            ".......###..",
            "##....###...",
            "###..###....",
            ".######.....",
            "..####......",
            "...##......."
        };

        private const int ResumePick = 0, PauseSettingsPick = 1, LeavePick = 2;
        private const int PlayPick = 0, AgainPick = 1, MenuPick = 2;
        private bool _tutorialGlows, _tutorialOnPad;
        private int _tutorialPick;
        private float _tutorialOverAt;
        private Texture2D _tick;

        // ---- The button in the main menu ----

        /// <summary>A gold light that swells and fades around the button, then a glint that runs over it and sparks that rise from it.</summary>
        private void DrawTutorialGlow(Rect r, bool inFront)
        {
            bool calm = PersonalSettings.Current.reducedFlashing;
            float swell = calm ? .7f : .5f-.5f*Mathf.Cos(_menuTime*2*Mathf.PI/ConfigManager.Current.title.promptPulseSeconds);
            if (!inFront)
            {
                for (int i=12;i>0;i--)
                    DrawRect(new Rect(r.x-i*2,r.y-i*2,r.width+i*4,r.height+i*4),new Color(1,.74f,.24f,Mathf.Lerp(.02f,.13f,swell)));
                return;
            }
            DrawRect(r,new Color(1,.78f,.3f,.08f+.26f*swell));
            Outline(r,new Color(Gold.r,Gold.g,Gold.b,.55f+.45f*swell),2);
            if (calm) return;
            // The glint leans, one thin strip per row of the button.
            float x = Mathf.Repeat(_menuTime,2.4f)/.8f*(r.width+60)-30;
            for (int row=0;row<10;row++)
            {
                float from = Mathf.Max(0,x-row*2.4f), to = Mathf.Min(r.width,x-row*2.4f+20);
                if (to > from) DrawRect(new Rect(r.x+from,r.y+row*4,to-from,4),new Color(1,.95f,.75f,.42f));
            }
            for (int i=0;i<12;i++)
            {
                float seed = i*.618034f%1, life = (_menuTime*(.45f+.3f*seed)+i*.754878f)%1;
                float size = 2.5f+2.5f*seed, at = r.x+r.width*((i*.4142f+Mathf.Floor(_menuTime*(.45f+.3f*seed)+i*.754878f)*.37f)%1);
                DrawRect(new Rect(at+Mathf.Sin(_menuTime*3+i)*4,r.y+4-44*life,size,size),new Color(1,.8f,.35f,Mathf.Sin(life*Mathf.PI)));
            }
        }

        // ---- Buttons and keys ----

        /// <summary>The tutorial has one player, who may only have a gamepad. Returns true while it runs.</summary>
        private bool UpdateTutorial()
        {
            var mm = MatchManager.Instance;
            if (!mm.IsTutorialOver) _tutorialOverAt = Time.unscaledTime;
            if (mm.Tutorial == null) return false;
            if (!mm.IsPaused && !mm.IsTutorialOver) _tutorialPick = 0;
            if (HumanInputSource.WasMenuTogglePressed() || WasPadSelectPressed()) { OpenSettings(); return true; }
            if (mm.IsTutorialOver)
            {
                if (WasEscapePressed()) { ChooseAtEnd(MenuPick); return true; }
                var end = MenuInput.Read();
                MenuInput.Move(ref _tutorialPick, Mathf.Clamp(_tutorialPick+(end.Y != 0 ? -end.Y : end.X),PlayPick,MenuPick));
                // The fight may still have a finger on the attack button.
                if (end.Confirm && Time.unscaledTime-_tutorialOverAt > ResultsPause) ChooseAtEnd(_tutorialPick);
                return true;
            }
            if (WasEscapePressed() || WasPadStartPressed()) { TogglePause(mm); return true; }
            if (!mm.IsPaused) return true;
            var input = MenuInput.Read();
            MenuInput.Move(ref _tutorialPick, Mathf.Clamp(_tutorialPick-input.Y,ResumePick,LeavePick));
            if (input.Back) TogglePause(mm);
            else if (input.Confirm) ChooseInPause(_tutorialPick);
            return true;
        }

        private void ChooseInPause(int pick)
        {
            SoundFX.Menu(pick == PauseSettingsPick ? MenuCue.Confirm : MenuCue.Back);
            if (pick == ResumePick) MatchManager.Instance.Pause(false);
            else if (pick == PauseSettingsPick) OpenSettings();
            else LeaveTutorial();
        }

        private void ChooseAtEnd(int pick)
        {
            SoundFX.Menu(pick == MenuPick ? MenuCue.Back : MenuCue.Confirm);
            if (pick == PlayPick) MatchManager.Instance.ReturnToLobby();
            else if (pick == AgainPick) MatchManager.Instance.TeachFrom(Lesson.Move);
            else LeaveTutorial();
        }

        private void LeaveTutorial()
        {
            MatchManager.Instance.ReturnToLobby();
            ReturnToMainMenu();
        }

        private bool TutorialButton(Rect r, string title, int pick, bool accent=false)
        {
            bool back = MatchManager.Instance.IsTutorialOver ? pick == MenuPick : pick != PauseSettingsPick;
            bool clicked = ActionButton(r,title,accent,back ? MenuCue.Back : MenuCue.Confirm);
            if (_tutorialPick == pick) Outline(r,Gold,2);
            return clicked;
        }

        private void DrawTutorialPause()
        {
            string[] titles = {"Resume","Settings","Leave tutorial"};
            for (int i=0;i<titles.Length;i++)
                if (TutorialButton(new Rect(BattleText,331+i*53,294,44),titles[i],i,i == ResumePick)) { ChooseInPause(i); return; }
        }

        // ---- The practice round ----

        private void DrawTutorial(MatchManager mm)
        {
            var tutorial = mm.Tutorial;
            Frame("Clock",new Rect(1042,12,222,48));
            Text(new Rect(1050,15,206,22),"Tutorial",16,Cream);
            Text(new Rect(1050,36,206,19),Words.Pack("Step {0} of {1}",(int)tutorial.Lesson+1,Tutorial.Lessons),12,Muted,font:_italic);
            if (mm.IsTutorialOver) { DrawTutorialEnd(); return; }
            GUI.enabled = !mm.IsPaused;
            if (HudButton(new Rect(1156,66,108,28),"Pause [Esc]")) mm.Pause(true);
            GUI.enabled = true;

            DrawWorldHealthBars(mm);
            DrawRelicLabels(mm);
            DrawRelicNews(mm);
            if (mm.State != MatchState.Playing) return;
            DrawPointer(tutorial);
            var hud = GUI.matrix;
            Grow(640,704);
            DrawLesson(tutorial);
            GUI.matrix = hud;
            if (mm.TitleRemaining > 0) DrawBigTitle("BATTLE!",mm.TitleDuration-mm.TitleRemaining,mm.TitleRemaining,false);
        }

        private void DrawLesson(Tutorial tutorial)
        {
            var (title,why) = LessonTexts[(int)tutorial.Lesson];
            var r = new Rect(300,606,680,98);
            Frame("Scroll",r);

            // The step's number, then a tick that pops in once it is done.
            var seal = new Rect(r.x+22,r.y+20,58,58);
            bool done = tutorial.IsLessonDone;
            DrawRect(seal,done ? new Color32(36,82,45,255) : Rubric);
            Outline(seal,Gold,2);
            if (done)
            {
                if (_tick == null) _tick = TileMark(TickTiles,new Color32(230,255,214,255));
                float pop = Mathf.Lerp(1.7f,1,Mathf.Clamp01(tutorial.DoneFor/.14f));
                GUI.DrawTexture(new Rect(seal.center.x-23*pop,seal.center.y-20*pop,46*pop,40*pop),_tick);
            }
            else Text(seal,Words.Raw(((int)tutorial.Lesson+1).ToString()),36,Cream,font:_grenze);

            // The buttons, from the right.
            var caps = LessonCaps(tutorial.Lesson,tutorial.OnPad);
            float left = r.xMax-22;
            for (int i=caps.Length-1;i>=0;i--)
            {
                float cap = Mathf.Max(42,Width(caps[i],19)+24);
                left -= cap;
                Piece("Key",new Rect(left,r.y+30,cap,38));
                Text(new Rect(left+4,r.y+30,cap-8,36),caps[i],19,Ink);
                left -= 8;
            }

            float x = seal.xMax+18, w = left-x-8;
            Text(new Rect(x,r.y+13,w,40),title,32,Rubric,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(x,r.y+50,w,38),why,16,Dark,TextAnchor.UpperLeft,_italic,true);
        }

        /// <summary>A gold arrow that bobs over the bot or the relic this lesson is about.</summary>
        private void DrawPointer(Tutorial tutorial)
        {
            var cam = Camera.main;
            if (cam == null || tutorial.IsLessonDone) return;
            Vector3 at;
            float above;
            if (tutorial.Lesson is Lesson.Attack or Lesson.Throw)
            {
                at = tutorial.Bot.transform.position+Vector3.up*(2.25f*tutorial.Bot.FighterScale);
                above = 9+29*TextScale;
            }
            else if (tutorial.Lesson == Lesson.TakeRelic && RelicShrine.Active.Count > 0)
            {
                at = RelicShrine.Active[0].Top;
                above = 38*TextScale;
            }
            else return;
            var p = cam.WorldToViewportPoint(at);
            if (p.z <= 0) return;
            float bob = PersonalSettings.Current.reducedFlashing ? 0 : 5*Mathf.Abs(Mathf.Sin(Time.unscaledTime*4));
            float x = Mathf.Round(p.x*RefWidth), y = Mathf.Round((1-p.y)*RefHeight-above-30-bob);
            for (int pass=0;pass<2;pass++)
            {
                float edge = pass == 0 ? 2 : 0;
                var ink = pass == 0 ? Dark : Gold;
                DrawRect(new Rect(x-4-edge,y-edge,8+edge*2,10+edge*2),ink);
                for (int row=0;row<4;row++) DrawRect(new Rect(x-12+row*3-edge,y+10+row*3-edge,24-row*6+edge*2,3+edge*2),ink);
            }
        }

        private void DrawTutorialEnd()
        {
            BattlePage();
            Text(new Rect(BattleText,142,350,72),"You're ready!",44,BlueInk,TextAnchor.MiddleLeft,_grenze);
            Text(new Rect(BattleText,220,342,74),"There are eight fighters and six relics to try.",19,Dark,TextAnchor.UpperLeft,_italic,true);
            string[] titles = {"Play a local game","Again","Main menu"};
            for (int i=0;i<titles.Length;i++)
                if (TutorialButton(new Rect(BattleText,331+i*53,294,44),titles[i],i,i == PlayPick)) { ChooseAtEnd(i); return; }
        }
    }
}
