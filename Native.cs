using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BongoKafka
{
    internal static class Native
    {
        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr handle, int command);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr handle, IntPtr after, int x, int y, int w, int h, uint flags);
        internal static void Restore(IntPtr handle)
        {
            ShowWindow(handle, 4); // SW_SHOWNOACTIVATE
        }
        internal static void Raise(IntPtr handle)
        {
            SetWindowPos(handle, new IntPtr(-1),0,0,0,0,0x13); // topmost, keep size, position and focus
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        internal static bool KeyDown(Keys key) { return GetAsyncKeyState((int)key)<0; }

        // RIDEV_INPUTSINK delivers changes without taking focus or suppressing
        // the foreground game's controls. Request device removal notices too.
        [StructLayout(LayoutKind.Sequential)]
        private struct Device
        {
            public ushort Page,Usage;
            public uint Flags;
            public IntPtr Window;
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterRawInputDevices(ref Device item,uint count,uint size);

        internal const ushort Keyboard=6, Mouse=2;
        internal static bool Subscribe(ushort usage,IntPtr window)
        {
            const uint Sink=0x100, Notify=0x2000, Remove=1;
            var device=new Device { Page=1,Usage=usage,Window=window,
                Flags=window==IntPtr.Zero ? Remove : Sink|Notify };
            return RegisterRawInputDevices(ref device,1,(uint)Marshal.SizeOf(typeof(Device)));
        }

        // RAWMOUSE and RAWKEYBOARD share a header but have different lengths.
        // Project only the fields required for the visible controls.
        [StructLayout(LayoutKind.Explicit,Size=24)]
        internal struct Payload
        {
            [FieldOffset(0)] internal ushort Scan;
            [FieldOffset(2)] internal ushort KeyFlags;
            [FieldOffset(6)] internal ushort VKey;
            [FieldOffset(4)] internal ushort MouseFlags;
            [FieldOffset(6)] internal short MouseData; // signed wheel delta in the mouse union
        }
        [StructLayout(LayoutKind.Sequential)]
        internal struct Packet
        {
            internal uint Type,Size;
            internal IntPtr Source,Param;
            internal Payload Data;
        }
        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr handle,uint command,out Packet data,ref uint size,uint header);

        internal static readonly uint HeaderSize=(uint)(8+2*IntPtr.Size);
        private static readonly uint PacketSize=(uint)Marshal.SizeOf(typeof(Packet));
        internal static void Receive(IntPtr handle,GameInput input)
        {
            Packet packet;
            uint size=PacketSize;
            uint count=GetRawInputData(handle,0x10000003,out packet,ref size,HeaderSize);
            if(count!=uint.MaxValue) Dispatch(ref packet,count,input);
        }

        internal static void Dispatch(ref Packet packet,uint count,GameInput input)
        {
            if(count>PacketSize || count!=packet.Size) return;
            if(packet.Type==1 && count>=HeaderSize+16)
                input.Keyboard(packet.Data.VKey,packet.Data.Scan,packet.Data.KeyFlags);
            else if(packet.Type==0 && count>=HeaderSize+24 && packet.Data.MouseFlags!=0)
                input.Mouse(packet.Data.MouseFlags,packet.Data.MouseData);
        }

        [DllImport("user32.dll", SetLastError=true)]
        internal static extern bool PostMessage(IntPtr window, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError=true)]
        internal static extern IntPtr CreateWaitableTimerEx(IntPtr attrs, string name, uint flags, uint access);
        [DllImport("kernel32.dll", SetLastError=true)]
        internal static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);
        [DllImport("kernel32.dll")]
        internal static extern uint WaitForSingleObject(IntPtr handle, uint millis);
        [DllImport("kernel32.dll")]
        internal static extern bool CloseHandle(IntPtr handle);
    }

    // One persistent, premultiplied BGRA surface shared by GDI+ and the compositor.
    internal sealed class Layer : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public uint Size;
            public int Width,Height;
            public ushort Planes,BitCount;
            public uint Compression,ImageBytes;
            public int XPels,YPels;
            public uint Colors,Important;
        }
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        private struct Blend
        {
            public byte Op,Flags,Alpha,Format;
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr screen);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateDIBSection(IntPtr dc,
            ref Header info, uint usage, out IntPtr pixels,IntPtr section, uint offset);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,
            IntPtr destination,ref Point position,ref Size size,IntPtr source,ref Point offset,
            uint key,ref Blend blend,uint flags);
        private readonly IntPtr dc, dib, original;
        private readonly Bitmap backing;
        private readonly Graphics canvas;
        private Size size;

        internal Layer(Size dimensions)
        {
            size = dimensions;
            var header = new Header { Size=40,Width=size.Width,Height=-size.Height,Planes=1,BitCount=32 };
            dc=CreateCompatibleDC(IntPtr.Zero);
            IntPtr pixels;
            dib=CreateDIBSection(dc,ref header,0,out pixels,IntPtr.Zero,0);
            if (dib == IntPtr.Zero)
            {
                DeleteDC(dc);
                throw new Win32Exception();
            }
            original=SelectObject(dc,dib);
            backing=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppPArgb,pixels);
            canvas=Graphics.FromImage(backing);
        }

        internal bool Render(IntPtr hwnd, Point position, Art art, Motion motion)
        {
            art.Draw(canvas,motion,(float)size.Width/Art.Width);
            canvas.Flush();
            var blend=new Blend{Alpha=255,Format=1};
            var offset=Point.Empty;
            return UpdateLayeredWindow(hwnd,IntPtr.Zero,ref position,ref size,dc,ref offset,0,ref blend,2);
        }

        public void Dispose()
        {
            canvas.Dispose();
            backing.Dispose();
            SelectObject(dc,original);
            DeleteObject(dib);
            DeleteDC(dc);
        }
    }
}
