using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace BongoKafka
{
    // A game can move above other topmost windows on activation or when it
    // recreates its swap chain. Only repair the order when actually necessary.
    internal sealed class Overlay
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left,Top,Right,Bottom; }
        private delegate bool Visitor(IntPtr window,IntPtr state);
        [DllImport("user32.dll")] private static extern bool EnumWindows(Visitor visit,IntPtr state);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window,int index);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window,out Rect bounds);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(
            IntPtr window,int attribute,out int value,int size);

        private readonly Visitor visit;
        private IntPtr pet,bar,foreground;
        private Rectangle petBounds,barBounds;
        private bool sawPet,sawBar,covered;
        private long nextCheck;

        internal Overlay() { visit=Visit; }

        private bool Visit(IntPtr window,IntPtr state)
        {
            if(window==pet) sawPet=true;
            else if(window==bar) sawBar=true;
            else
            {
                if(!IsWindowVisible(window) || IsIconic(window)) return true;
                Rect r;
                if(!GetWindowRect(window,out r)) return true;
                Rectangle bounds=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                // Ignore small popups and overlays on other monitors.
                if(bounds.Width<petBounds.Width || bounds.Height<petBounds.Height) return true;
                if((sawPet || !bounds.IntersectsWith(petBounds)) &&
                   (sawBar || !bounds.IntersectsWith(barBounds))) return true;
                int hidden;
                const int Cloaked=14;
                if(DwmGetWindowAttribute(window,Cloaked,out hidden,sizeof(int))==0 && hidden!=0) return true;
                covered=true;
                return false;
            }
            return !(sawPet && sawBar);
        }

        private static bool NeedsRestore(IntPtr h)
        {
            if(IsWindowVisible(h) && !IsIconic(h)) return false;
            Native.Restore(h);
            return true;
        }

        internal IntPtr Foreground { get { return foreground; } }
        internal void Refresh() { nextCheck=0; }

        internal void Maintain(long now,IntPtr petHandle,IntPtr barHandle,Rectangle body,Rectangle control)
        {
            var active=GetForegroundWindow();
            if(now<nextCheck && active==foreground) return;
            foreground=active;
            nextCheck=now+125;
            pet=petHandle;
            bar=barHandle;
            petBounds=body;
            barBounds=control;
            bool restored=NeedsRestore(pet);
            restored|=NeedsRestore(bar);
            const int ExStyle=-20,Topmost=8;
            sawPet=sawBar=covered=false;
            if(!restored && (GetWindowLong(pet,ExStyle)&GetWindowLong(bar,ExStyle)&Topmost)!=0)
            {
                // The desktop enumeration stops as soon as we reach both windows.
                EnumWindows(visit,IntPtr.Zero);
                if(!covered) return;
            }
            Native.Raise(pet);
            Native.Raise(bar);
        }
    }
}
