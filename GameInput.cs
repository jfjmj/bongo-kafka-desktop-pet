using System;
using System.Windows.Forms;

namespace BongoKafka
{
    // UI-thread state only. The two sources describe the same controls. No
    // typed characters, press order, event list or device identifiers are kept.
    internal sealed class GameInput
    {
        private struct Button
        {
            internal bool Held, Tap, Confirmed;
        }
        private readonly Button[] buttons=new Button[256];
        private readonly Func<Keys,bool> poll;
        private bool enabled, labels;
        private int pendingScroll;

        internal GameInput(Func<Keys,bool> pollState) { poll=pollState; }

        internal void SetMode(bool active,bool showLabels)
        {
            enabled=active;
            labels=showLabels;
            Reset();
        }
        internal void Reset()
        {
            Array.Clear(buttons,0,buttons.Length);
            pendingScroll=0;
        }

        internal void SetLabels(bool show)
        {
            labels=show;
            if(show) return;
            for(int i=0;i<buttons.Length;i++)
                if(!Pad((Keys)i) && i!=(int)Keys.LButton && i!=(int)Keys.RButton && i!=(int)Keys.MButton)
                    buttons[i]=new Button();
        }
        internal void ForegroundChanged()
        {
            // A change of foreground application can change polling permissions.
            // Keep physical holds until break, including when switching to a game.
            for(int i=0;i<buttons.Length;i++) buttons[i].Confirmed=false;
        }

        private static bool Pad(Keys k)
        {
            return k==Keys.W || k==Keys.A || k==Keys.S || k==Keys.D;
        }

        private void Change(Keys key,bool down)
        {
            int i=(int)key;
            if(buttons[i].Held==down) return; // ignore auto-repeat
            if(down) buttons[i].Tap=true;
            buttons[i].Held=down;
            buttons[i].Confirmed=false;
        }

        internal void Keyboard(ushort vkey,ushort scan,ushort flags)
        {
            if(!enabled || scan==0xff || vkey>=0xff) return;
            Keys k=(Keys)vkey;
            if(!Pad(k))
            {
                if(!labels) return;
                bool extended=(flags&2)!=0;
                if(k==Keys.ControlKey) k=extended ? Keys.RControlKey : Keys.LControlKey;
                if(k==Keys.Menu) k=extended ? Keys.RMenu : Keys.LMenu;
                if(k==Keys.ShiftKey) k=scan==0x36 ? Keys.RShiftKey : Keys.LShiftKey;
                if((k<Keys.LShiftKey || k>Keys.RMenu) && Array.IndexOf(ExtraKeys,k)<0) return;
            }
            Change(k,(flags&1)==0); // RI_KEY_BREAK
        }

        internal void Mouse(ushort flags,short data=0)
        {
            if(!enabled) return;
            if((flags&1)!=0) Change(Keys.LButton,true);
            if((flags&2)!=0) Change(Keys.LButton,false);
            if((flags&4)!=0) Change(Keys.RButton,true);
            if((flags&8)!=0) Change(Keys.RButton,false);
            if((flags&0x10)!=0) Change(Keys.MButton,true);
            if((flags&0x20)!=0) Change(Keys.MButton,false);
            // Wheel deltas are impulses, including high-resolution sub-notch
            // changes. Show the most recent direction if a frame spans a reversal.
            if((flags&0x400)!=0 && data!=0) pendingScroll=Math.Sign(data);
        }

        private bool Down(Keys key)
        {
            int i=(int)key;
            bool sampled=poll(key);
            // Only use a negative poll to repair a missed release when polling
            // has actually seen this press in this foreground application.
            if(buttons[i].Held)
            {
                if(sampled) buttons[i].Confirmed=true;
                else if(buttons[i].Confirmed) buttons[i].Held=false;
            }
            bool active=sampled || buttons[i].Held || buttons[i].Tap;
            buttons[i].Tap=false;
            return active;
        }

        internal void Step(Motion motion,double time)
        {
            if(!enabled) { motion.Step(time,0); return; }
            int pad=(Down(Keys.W)?Motion.W:0) | (Down(Keys.A)?Motion.A:0) |
                    (Down(Keys.S)?Motion.S:0) | (Down(Keys.D)?Motion.D:0);
            int mouse=(Down(Keys.LButton)?Motion.LeftMouse:0) | (Down(Keys.RButton)?Motion.RightMouse:0) |
                      (Down(Keys.MButton)?Motion.MiddleMouse:0);
            motion.Step(time,pad,mouse,labels ? ReadBubble() : null,pendingScroll);
            pendingScroll=0;
        }

        private string ReadBubble()
        {
            string label=null;
            // Read both sides even if one is held, consuming all one-frame taps.
            if(Down(Keys.LControlKey) | Down(Keys.RControlKey)) label="Ctrl";
            if(Down(Keys.LShiftKey) | Down(Keys.RShiftKey)) label=Join(label,"Shift");
            if(Down(Keys.LMenu) | Down(Keys.RMenu)) label=Join(label,"Alt");
            int count=0;
            foreach(Keys key in ExtraKeys)
                if(Down(key) && count++<2) label=Join(label,KeyName(key));
            return label;
        }

        private static readonly Keys[] ExtraKeys = {
            Keys.B,Keys.C,Keys.E,Keys.F,Keys.G,Keys.H,Keys.I,Keys.J,Keys.K,Keys.L,Keys.M,
            Keys.N,Keys.O,Keys.P,Keys.Q,Keys.R,Keys.T,Keys.U,Keys.V,Keys.X,Keys.Y,Keys.Z,
            Keys.D0,Keys.D1,Keys.D2,Keys.D3,Keys.D4,Keys.D5,Keys.D6,Keys.D7,Keys.D8,Keys.D9,
            Keys.Space,Keys.Tab,Keys.Enter,Keys.Escape,Keys.Back,Keys.CapsLock,
            Keys.Left,Keys.Right,Keys.Up,Keys.Down,Keys.Home,Keys.End,Keys.PageUp,Keys.PageDown,
            Keys.Insert,Keys.Delete,Keys.Pause,Keys.Scroll,Keys.NumLock,Keys.PrintScreen,
            Keys.F1,Keys.F2,Keys.F3,Keys.F4,Keys.F5,Keys.F6,Keys.F7,Keys.F8,Keys.F9,Keys.F10,Keys.F11,Keys.F12,
            Keys.NumPad0,Keys.NumPad1,Keys.NumPad2,Keys.NumPad3,Keys.NumPad4,
            Keys.NumPad5,Keys.NumPad6,Keys.NumPad7,Keys.NumPad8,Keys.NumPad9,
            Keys.Add,Keys.Subtract,Keys.Multiply,Keys.Divide,Keys.Decimal,
            Keys.Oemtilde,Keys.OemMinus,Keys.Oemplus,Keys.OemOpenBrackets,Keys.OemCloseBrackets,
            Keys.OemPipe,Keys.OemSemicolon,Keys.OemQuotes,Keys.Oemcomma,Keys.OemPeriod,Keys.OemQuestion
        };

        private static string KeyName(Keys key)
        {
            if(key>=Keys.D0 && key<=Keys.D9) return ((int)key-(int)Keys.D0).ToString();
            if(key>=Keys.NumPad0 && key<=Keys.NumPad9) return "Num "+((int)key-(int)Keys.NumPad0);
            switch(key)
            {
                case Keys.Enter: return "Enter";
                case Keys.Back: return "Backspace";
                case Keys.Escape: return "Esc";
                case Keys.PageUp: return "PgUp";
                case Keys.PageDown: return "PgDn";
                case Keys.CapsLock: return "Caps";
                case Keys.PrintScreen: return "PrtSc";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Multiply: return "Num *";
                case Keys.Divide: return "Num /";
                case Keys.Decimal: return "Num .";
                case Keys.Oemtilde: return "~";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                default: return key.ToString();
            }
        }

        private static string Join(string a, string b)
        {
            return a==null ? b : a+" + "+b;
        }
    }
}
