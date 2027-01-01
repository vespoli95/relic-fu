using RelicRumble.Core;
using UnityEngine;

namespace RelicRumble.UI
{
    public partial class PartyHudUI
    {
        // Keep the illuminated margins outside the type area, even on a narrow leaf.
        internal void Chronicle(Rect page, float left, float right)
        {
            var paper = Art("Menus/Chronicle");
            void Strip(float x, float width, float u, float span)
            {
                if (width > 0)
                    GUI.DrawTextureWithTexCoords(new Rect(x,page.y,width,page.height),paper,new Rect(u,0,span,1));
            }
            Strip(page.x,left,0,.16f);
            Strip(page.x+left,page.width-left-right,.16f,.68f);
            Strip(page.xMax-right,right,.84f,.16f);
        }

        internal void MenuPage()
        {
            Chronicle(new Rect(0,0,RefWidth,RefHeight),148,138);
            DrawRect(new Rect(159,99,962,1),Hairline);
        }

        // The margin's picture is 16% of the page's width. Drawn this wide at full height, it keeps its shape.
        private const float BattleMargin = 205, BattleText = 210, BattleWidth = 590;

        // A single column of paper over a running battle, with a narrow red binding.
        private void BattlePage()
        {
            DrawRect(new Rect(0,0,RefWidth,RefHeight),new Color(.04f,.06f,.08f,.48f));
            Chronicle(new Rect(0,0,BattleWidth,RefHeight),BattleMargin,0);
            Binding(BattleWidth);
        }

        private void Binding(float edge)
        {
            DrawRect(new Rect(edge-8,0,8,RefHeight),Wine);
            DrawRect(new Rect(edge-6,0,1,RefHeight),Amber);
            DrawRect(new Rect(edge-16,0,1,RefHeight),Scarlet);
            DrawRect(new Rect(edge,0,5,RefHeight),new Color(0,0,0,.32f));
        }

        // Sample a different stretch of the same board for neighbouring buttons.
        private void Plank(Rect r, bool red, bool lit)
        {
            var tint = GUI.color;
            float v = Mathf.Repeat(r.x*.013f+r.y*.031f,.68f);
            var grain = new Rect(.03f,v,.94f,Mathf.Clamp(3*r.height/r.width,.10f,.32f));
            GUI.color = tint * (red ? new Color(1,.53f,.46f) : new Color(.87f,.91f,.94f));
            GUI.DrawTextureWithTexCoords(r,Art("Menus/Oak"),grain);
            GUI.color = tint;
            if (red) DrawRect(r,new Color(.60f,.055f,.028f,.44f));
            if (lit) DrawRect(r,new Color(1,.66f,.27f,.19f));
            Outline(r,new Color(.16f,.07f,.026f,.91f));
            DrawRect(new Rect(r.x+1,r.y+1,r.width-2,2),new Color(1,.75f,.41f,.50f));
            DrawRect(new Rect(r.x+1,r.yMax-3,r.width-2,2),new Color(.08f,.026f,0,.53f));
        }

        // A small, bevelled square nail head viewed point up.
        private void Nail(float x, float y, float size)
        {
            var previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,45),Vector3.one);
            var head = new Rect(-size/2,-size/2,size,size);
            DrawRect(head,new Color32(56,49,43,255));
            DrawRect(new Rect(head.x,head.y,size,1),new Color32(223,199,155,255));
            DrawRect(new Rect(head.x,head.y+1,1,size-1),new Color32(153,145,126,255));
            DrawRect(new Rect(head.xMax-1,head.y+1,1,size-1),new Color32(24,20,19,255));
            GUI.matrix = previous;
        }

        private Vector2? _lastPointer;
        private Vector2 _pointerDelta;

        // Compare successive repaints in canvas coordinates. Opening a panel under a
        // stationary cursor and scrolling a list beneath it must not pluck a string.
        internal void TrackMenuPointer()
        {
            if (Event.current.type != EventType.Repaint) return;
            var now = Event.current.mousePosition;
            _pointerDelta = now - (_lastPointer ?? now);
            _lastPointer = now;
        }

        internal void HoverCue(Rect rect)
        {
            if (Event.current.type != EventType.Repaint || !GUI.enabled || GUIUtility.hotControl != 0) return;
            var mouse = Event.current.mousePosition;
            if (rect.Contains(mouse) && !rect.Contains(mouse - _pointerDelta)) SoundFX.Menu(MenuCue.Move);
        }

        private bool MenuButton(Rect rect, MenuCue cue = MenuCue.Confirm)
        {
            HoverCue(rect);
            if (!GUI.Button(rect, GUIContent.none, GUIStyle.none)) return false;
            SoundFX.Menu(cue);
            return true;
        }

        internal bool WoodButton(Rect r, string label, int size, bool red = false,
            bool enabled = true, bool focused = false, Font font = null, MenuCue cue = MenuCue.Confirm)
        {
            var tint = GUI.color;
            bool active = GUI.enabled;
            GUI.enabled = active && enabled;
            if (Event.current.type == EventType.Repaint)
            {
                if (!GUI.enabled) GUI.color = tint * new Color(1,1,1,.62f);
                bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
                Plank(r,red,hover || focused);
                float inset = r.height >= 40 ? 21 : 12;
                bool nails = r.height >= 28 && r.width >= 114 && Width(label,size,font)+inset*2 <= r.width;
                if (nails)
                {
                    float d = r.height >= 40 ? 7 : 4;
                    Nail(r.x+inset*.62f,r.center.y,d);
                    Nail(r.xMax-inset*.62f,r.center.y,d);
                }
                if (focused || hover) Outline(r,Amber,focused ? 2 : 1);
                float padding = nails ? inset : 4;
                Text(new Rect(r.x+padding,r.y-1,r.width-2*padding,r.height),label,size,Paper,TextAnchor.MiddleCenter,font);
                GUI.color = tint;
            }
            bool clicked = MenuButton(r, cue);
            GUI.enabled = active;
            return clicked;
        }
    }
}
