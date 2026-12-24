using RelicFu.Config;
using RelicFu.Core;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RelicFu.UI
{
    // The opening screen: the citadel, then the eight fighters brawling in its courtyard.
    // Any button opens the main menu, and a choice there fades to the lobby. Positions are at 1280x720.
    public partial class PartyHudUI
    {
        private const float CitadelTop = 60f, CourtyardTop = 740f;

        private float _titleTime;
        private float _titleFade = -1f; // Seconds since a menu choice, or -1.
        private TitleBattle _battle;

        private void UpdateTitle()
        {
            // Long loading frames must not skip the opening.
            float dt = Mathf.Min(Time.unscaledDeltaTime,.05f);
            _titleTime += dt;
            if (_battle == null) _battle = new GameObject("Title battle").AddComponent<TitleBattle>();
            float intro = ConfigManager.Current.title.introSeconds;
            float pan = Mathf.SmoothStep(0,1,intro > 0 ? _titleTime/intro : 1);
            // The fighters charge in as the courtyard settles.
            _battle.Show(_titleTime-intro*.8f,Mathf.Lerp(CitadelTop,CourtyardTop,pan),dt);

            if (_titleFade < 0)
            {
                if (_menuOpen) UpdateMainMenu(dt);
                else if (WasAnyButtonPressed()) OpenMainMenu();
                return;
            }
            _titleFade += dt;
            if (_titleFade >= ConfigManager.Current.title.fadeSeconds/2) LeaveMainMenu();
        }

        private void DrawTitle()
        {
            if (_battle == null)
            {
                DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f));
                return;
            }
            var cfg = ConfigManager.Current.title;
            GUI.DrawTexture(new Rect(0,0,RefWidth,RefHeight),_battle.Picture,ScaleMode.StretchToFill,false);
            DrawEmbers();
            GUI.DrawTexture(new Rect(0,0,RefWidth,RefHeight),_shade);
            if (_menuOpen) DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,.5f*Mathf.Clamp01(_menuTime/MenuFade)));

            float name = _menuOpen ? 1 : Mathf.Clamp01((_titleTime-.3f)/.9f);
            TitleText(new Rect(140,58,1000,170),"Relic Fu",132,new Color32(244,204,116,255),name,4,_grenze);

            if (_menuOpen) { DrawMainMenu(); return; }
            float prompt = Mathf.Clamp01((_titleTime-cfg.introSeconds-1)/.5f);
            float pulse = .5f+.5f*Mathf.Cos(_titleTime*2*Mathf.PI/cfg.promptPulseSeconds);
            TitleText(new Rect(340,628,600,44),"Press any button to start",28,Cream,prompt*Mathf.Lerp(.45f,1,pulse),2,_medium);
        }

        private void TitleText(Rect r, string value, int size, Color color, float alpha, float outline, Font font)
        {
            if (alpha <= 0) return;
            // Eight copies overlap, so the outline needs a lower alpha to fade with the letters.
            var dark = new Color(.11f,.05f,.02f,alpha*alpha*.75f);
            for (int i=0;i<8;i++)
            {
                float a = i*Mathf.PI/4;
                Text(new Rect(r.x+Mathf.Cos(a)*outline,r.y+Mathf.Sin(a)*outline+outline*.5f,r.width,r.height),value,size,dark,font:font);
            }
            color.a = alpha;
            Text(r,value,size,color,font:font);
        }

        private void DrawEmbers()
        {
            for (int i=0;i<34;i++)
            {
                // Irrational steps scatter the embers without storing any state.
                float seed = i*.618034f%1, other = i*.754878f%1;
                float life = (_titleTime*(.07f+.07f*other)+seed)%1;
                float x = other*RefWidth+Mathf.Sin(_titleTime*(.5f+seed)+i)*26+life*40;
                float y = Mathf.Lerp(RefHeight+10,120,life);
                float glow = Mathf.Sin(life*Mathf.PI)*(.65f+.35f*Mathf.Sin(_titleTime*7+i*2));
                float size = 2+2.5f*seed;
                DrawRect(new Rect(x-size,y-size,size*3,size*3),new Color(1,.35f,.08f,glow*.16f));
                DrawRect(new Rect(x,y,size,size),new Color(1,.62f,.24f,glow*.9f));
            }
        }

        // Darkens the title after a choice, then clears over the lobby.
        private void DrawTitleFade()
        {
            if (_titleFade < 0) return;
            float half = ConfigManager.Current.title.fadeSeconds/2;
            if (MatchManager.Instance.State != MatchState.Title && Event.current.type == EventType.Repaint)
                _titleFade += Mathf.Min(Time.unscaledDeltaTime,.05f);
            float dark = _titleFade <= half ? _titleFade/half : 2-_titleFade/half;
            // Zero is also where the fade starts, so only the lobby can end it.
            if (dark <= 0 && MatchManager.Instance.State != MatchState.Title) { _titleFade = -1; return; }
            DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.05f,.025f,.012f,Mathf.Clamp01(dark)));
        }

        private static bool WasAnyButtonPressed()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            // Leave fullscreen and system shortcuts such as Alt+Tab alone.
            if (kb != null && !kb.f11Key.isPressed && !kb.leftAltKey.isPressed && !kb.rightAltKey.isPressed &&
                !kb.leftMetaKey.isPressed && !kb.rightMetaKey.isPressed && !kb.printScreenKey.wasPressedThisFrame)
            {
                foreach (var key in kb.allKeys)
                    if (key != null && key.wasPressedThisFrame) return true;
            }
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                mouse.middleButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame ||
                mouse.forwardButton.wasPressedThisFrame)) return true;
            foreach (var pad in Gamepad.all)
            {
                if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
                    pad.buttonWest.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
                    pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
                    pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
                    pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame ||
                    pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
                    pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                    pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame) return true;
            }
            return false;
#else
            return UnityEngine.Input.anyKeyDown && !UnityEngine.Input.GetKeyDown(KeyCode.F11) &&
                !UnityEngine.Input.GetKey(KeyCode.LeftAlt) && !UnityEngine.Input.GetKey(KeyCode.RightAlt);
#endif
        }
    }
}
