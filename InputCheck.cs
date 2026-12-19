using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using BongoKafka;

// Synthetic devices only. No registration, injection, or live input.
internal static class InputCheck
{
    private static readonly Motion pose = new Motion();
    private static readonly HashSet<Keys> polled = new HashSet<Keys>();
    private static readonly GameInput input = new GameInput(Poll);
    private const double Frame = 1.0/60;
    private static int checks;
    private static double now;

    private static bool Poll(Keys key)
    {
        if(!pose.Enabled) throw new InvalidOperationException("Polling while disabled");
        return polled.Contains(key);
    }

    private static void Mode(bool on)
    {
        pose.SetMode(on);
        input.SetMode(on,true);
    }

    private static void Check(double seconds,int pad,int mouse=0,string bubble=null,int wheel=0)
    {
        input.Step(pose,now+=seconds);
        ++checks;
        if(pose.Down!=pad || pose.MouseButtons!=mouse || pose.Bubble!=bubble || pose.ScrollDirection!=wheel)
            throw new InvalidOperationException("Unexpected feedback at check "+checks);
    }

    private static void MousePacket(ushort flags,short delta=0)
    {
        var packet=new Native.Packet { Type=0, Size=Native.HeaderSize+24 };
        packet.Data.MouseFlags=flags;
        packet.Data.MouseData=delta;
        Native.Dispatch(ref packet,packet.Size,input);
    }

    private static void CheckWheel()
    {
        const int left=Motion.LeftMouse, right=Motion.RightMouse, middle=Motion.MiddleMouse;
        const ushort press=0x10, release=0x20, wheel=0x400;
        // A single packet can change buttons and scroll while a label is visible.
        input.Keyboard('E',0x12,0);
        MousePacket(1|4|press|wheel,120);
        Check(Frame,0,left|right|middle,"E",1);
        MousePacket(release|wheel,-120);
        Check(Frame,0,left|right|middle,"E",-1);
        Check(.09,0,left|right,"E",-1);
        MousePacket(2|8);
        input.Keyboard('E',0x12,1);
        Check(.4,0);

        // High-resolution deltas and changes of direction within one frame.
        MousePacket(wheel,-1);
        MousePacket(wheel,1);
        Check(Frame,0,wheel:1);
        MousePacket(wheel,-1);
        Check(Frame,0,wheel:-1);
        Check(.2,0,wheel:-1);
        MousePacket(wheel,-30);
        Check(.2,0,wheel:-1);
        Check(.2,0,wheel:-1);
        Check(.2,0);
        MousePacket(0x800,120); // horizontal
        MousePacket(wheel,0);
        Check(Frame,0);

        MousePacket(press);
        MousePacket(release);
        Check(Frame,0,middle);
        Check(.1,0);
        polled.Add(Keys.MButton);
        Check(Frame,0,middle);
        polled.Clear();
        Check(.1,0);

        MousePacket(press);
        input.SetLabels(false);
        input.Keyboard('Q',0x10,0);
        MousePacket(wheel,120);
        Check(.1,0,middle,wheel:1);
        MousePacket(wheel,-120); // pending when the mode changes
        Mode(false);
        MousePacket(press|wheel,120);
        Check(Frame,0);
        Mode(true);
        Check(Frame,0);
    }

    public static void Main()
    {
        const int left=Motion.LeftMouse, right=Motion.RightMouse;
        // Polling stays entirely unavailable throughout these holds and releases.
        Mode(true);
        input.Keyboard('W',0x11,0);
        Check(Frame,Motion.W);
        input.Keyboard('A',0x1e,0);
        input.Mouse(1);
        Check(Frame,Motion.W|Motion.A,left);
        input.Keyboard('W',0x11,0); // autorepeat
        input.Mouse(4);
        for(int i=0;i<660;i++) Check(Frame,Motion.W|Motion.A,left|right);
        input.Keyboard('A',0x1e,1);
        input.Mouse(2);
        Check(Frame,Motion.W,left|right);
        Check(.09,Motion.W,right);
        input.Keyboard('W',0x11,1);
        input.Mouse(8);
        Check(Frame,0,right);
        Check(.09,0);

        input.Keyboard((ushort)Keys.ShiftKey,0x2a,0);
        input.Keyboard('E',0x12,0);
        Check(Frame,0,0,"Shift + E");
        Check(.5,0,0,"Shift + E");
        input.Keyboard('E',0x12,1);
        input.Keyboard((ushort)Keys.ShiftKey,0x2a,1);
        Check(.06,0,0,"Shift + E");
        Check(.01,0);

        // Complete taps between renders still get a frame. Only visual effects linger.
        input.Keyboard('S',0x1f,0);
        input.Keyboard('S',0x1f,1);
        input.Keyboard((ushort)Keys.Space,0x39,0);
        input.Keyboard((ushort)Keys.Space,0x39,1);
        input.Mouse(1);
        input.Mouse(2);
        Check(Frame,Motion.S,left,"Space");
        Check(Frame,0,left,"Space");
        Check(.07,0,0,"Space");
        Check(.15,0,0,"Space");
        Check(.02,0);

        input.SetLabels(false);
        input.Keyboard('E',0x12,0);
        input.Keyboard('D',0x20,0);
        input.Mouse(4);
        Check(Frame,Motion.D,right);
        input.SetLabels(true);
        Check(Frame,Motion.D,right);
        input.Reset(); // device lost while held
        Check(.3,0);
        input.Keyboard('W',0x11,0);
        input.Keyboard('E',0x12,0);
        input.Mouse(1);
        Check(Frame,Motion.W,left,"E");
        Mode(false);
        input.Keyboard('A',0x1e,0);
        input.Mouse(4);
        Check(Frame,0);
        Mode(true);
        Check(Frame,0);

        // Polling alone still works if device registration fails.
        polled.UnionWith(new[]{Keys.D,Keys.S,Keys.RButton,Keys.Space});
        Check(Frame,Motion.S|Motion.D,right,"Space");
        polled.Clear();
        Check(.3,0);
        // A held input can cross into a game where the same poll stops working.
        polled.Add(Keys.W);
        input.Keyboard('W',0x11,0);
        Check(Frame,Motion.W);
        input.ForegroundChanged();
        polled.Clear();
        Check(.5,Motion.W);
        input.Keyboard('W',0x11,1);
        Check(Frame,0);

        // When both sources have seen a press, a poll can repair a lost release.
        input.Keyboard('S',0x1f,0);
        polled.Add(Keys.S);
        Check(Frame,Motion.S);
        polled.Clear();
        Check(Frame,0);

        // Validate Win32 union layout and unequal native keyboard/mouse sizes.
        int h=(int)Native.HeaderSize;
        if(Marshal.SizeOf(typeof(Native.Packet))!=h+24 ||
           Marshal.OffsetOf(typeof(Native.Packet),"Data").ToInt32()!=h ||
           Marshal.OffsetOf(typeof(Native.Payload),"VKey").ToInt32()!=6 ||
           Marshal.OffsetOf(typeof(Native.Payload),"MouseData").ToInt32()!=6 ||
           Marshal.OffsetOf(typeof(Native.Payload),"MouseFlags").ToInt32()!=4)
            throw new InvalidOperationException("Unexpected RAWINPUT layout");
        var key=new Native.Packet { Type=1, Size=(uint)h+16 };
        var mouse=new Native.Packet { Type=0, Size=(uint)h+24 };
        key.Data.VKey='D';
        mouse.Data.MouseFlags=5;
        Native.Dispatch(ref key,key.Size-1,input);
        Native.Dispatch(ref mouse,UInt32.MaxValue,input);
        Check(Frame,0);
        Native.Dispatch(ref key,key.Size,input);
        Native.Dispatch(ref mouse,mouse.Size,input);
        Check(Frame,Motion.D,left|right);
        key.Data.KeyFlags=1;
        mouse.Data.MouseFlags=10;
        Native.Dispatch(ref key,key.Size,input);
        Native.Dispatch(ref mouse,mouse.Size,input);
        Check(.11,0);
        CheckWheel();
        Console.WriteLine("{0} synthetic input checks passed",checks);
    }
}
