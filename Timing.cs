using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using BongoKafka;

class Timing : Form
{
    private FrameClock clock;
    private Art art=new Art();
    private Motion pose=new Motion();
    private Layer surface;
    private Stopwatch wall=new Stopwatch();
    private List<double> times=new List<double>();
    protected override bool ShowWithoutActivation { get{return true;} }
    protected override CreateParams CreateParams {
        get{ var p=base.CreateParams; p.ExStyle|=0x80800a0;return p; }
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        pose.SetMode(true);
        surface=new Layer(Size);
        wall.Start();
        clock=new FrameClock(Handle);
    }
    protected override void WndProc(ref Message msg)
    {
        if(msg.Msg!=FrameClock.TickMessage){base.WndProc(ref msg);return;}
        clock.Dequeue();
        int[] script={0,1,3,2,4,8,0};
        int beat=(int)(wall.Elapsed.TotalSeconds*2);
        pose.Step(wall.Elapsed.TotalSeconds,script[beat%7],beat%8,beat%2==0 ? "Shift + E" : null,
                  beat%3==0 ? 1 : beat%3==1 ? -1 : 0);
        if(!surface.Render(Handle,Location,art,pose)) throw new InvalidOperationException("Failed to present frame.");
        if(wall.ElapsedMilliseconds>500) times.Add(wall.Elapsed.TotalMilliseconds);
        if(times.Count>=420)
        {
            clock.Dispose();
            List<double> gaps=new List<double>();
            for(int i=1;i<times.Count;i++) gaps.Add(times[i]-times[i-1]);
            gaps.Sort();
            double fps=1000*gaps.Count/(times[times.Count-1]-times[0]);
            Console.WriteLine("Rendered {0} | {1:F2} FPS | median {2:F2} ms | p95 {3:F2} ms | max {4:F2} ms",times.Count,fps,gaps[gaps.Count/2],gaps[(int)(gaps.Count*.95)],gaps[gaps.Count-1]);
            art.Dispose();
            surface.Dispose();
            Close();
        }
    }
    [STAThread] static void Main()
    {
        Native.SetProcessDPIAware();
        var f = new Timing {FormBorderStyle=FormBorderStyle.None, ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,AutoScaleMode=AutoScaleMode.None};
        f.Bounds=new Rectangle(SystemInformation.VirtualScreen.Right+300,100,320,(int)Math.Ceiling(Art.Height*.8));
        Application.Run(f);
    }
}
