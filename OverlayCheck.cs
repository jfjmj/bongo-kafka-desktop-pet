using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Run separately with a visible Bongo Kafka and Game Mode already enabled.
// The same small window simulates a game raising itself several times.
internal sealed class OverlayCheck : Form
{
    private const int NoActivate=0x08000000, ToolWindow=0x80, Topmost=8;
    private const int Layered=0x80000, Transparent=0x20, ExStyle=-20;
    private const int TimeoutMs=1100;
    private static readonly IntPtr HwndTopmost=new IntPtr(-1);

    private delegate bool Visit(IntPtr window,IntPtr unused);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindow(string cls,string name);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] private static extern bool EnumWindows(Visit callback,IntPtr unused);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window,out Rectangle edges);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll",SetLastError=true)]
    private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);

    private readonly bool fullscreen;
    private readonly IntPtr pet,bar,foreground;
    private readonly Rectangle petArea,barArea;

    private static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException(reason);
    }

    private static Rectangle Area(IntPtr window)
    {
        Rectangle r;
        Check(GetWindowRect(window,out r),"Overlay window unavailable.");
        return Rectangle.FromLTRB(r.X,r.Y,r.Width,r.Height);
    }

    private static Point Center(Rectangle r)
    {
        return new Point(r.Left+r.Width/2,r.Top+r.Height/2);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            p.ExStyle|=NoActivate|ToolWindow|Topmost;
            if(fullscreen) p.ExStyle|=Layered|Transparent;
            return p;
        }
    }

    private OverlayCheck(bool useScreen)
    {
        fullscreen=useScreen;
        pet=FindWindow(null,"Bongo Kafka");
        bar=FindWindow(null,"Bongo Kafka \u00b7 Game Mode");
        int petId,barId;
        GetWindowThreadProcessId(pet,out petId);
        GetWindowThreadProcessId(bar,out barId);
        Check(petId!=0 && petId==barId,"Start Bongo Kafka and enable Game Mode first.");
        using(var process=Process.GetProcessById(petId))
            Check(process.ProcessName=="Bongo Kafka","Unexpected window owner.");
        petArea=Area(pet);
        barArea=Area(bar);
        var union=Rectangle.Union(petArea,barArea);
        Check(union.Width<=450 && union.Height<=510 && petArea.Width>=200,
              "Unexpected layout. No test window shown.");
        FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;
        ShowInTaskbar=false;
        TopMost=true;
        StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(42,31,54);
        if(fullscreen)
        {
            // Exercise the entire monitor's bounds without obscuring the user's work or taking clicks.
            Bounds=Screen.FromHandle(pet).Bounds;
            Opacity=1.0/255;
        }
        else
        {
            Bounds=union;
            var cover=new Region(new Rectangle(petArea.Left-union.Left,petArea.Top-union.Top,petArea.Width,petArea.Height));
            cover.Union(new Rectangle(barArea.Left-union.Left,barArea.Top-union.Top,barArea.Width,barArea.Height));
            Region=cover;
        }
        foreground=GetForegroundWindow();
        Check(foreground!=IntPtr.Zero,"No stable foreground window.");
    }

    // Count just these two windows above this cover in a single desktop enumeration.
    private int AboveCover()
    {
        Check(GetForegroundWindow()==foreground,"Foreground changed during the test.");
        int count=0;
        bool seen=false;
        IntPtr cover=Handle;
        EnumWindows(delegate(IntPtr h,IntPtr unused) {
            if(h==cover) { seen=true; return false; }
            if(h==pet || h==bar) count++;
            return true;
        },IntPtr.Zero);
        Check(seen && IsWindowVisible(cover),"Test cover unavailable.");
        return count;
    }

    private void Verify()
    {
        Check(Area(pet)==petArea && Area(bar)==barArea,"Pet or control moved during recovery.");
        Check(IsWindowVisible(pet) && IsWindowVisible(bar) && !IsIconic(pet) && !IsIconic(bar),
              "Pet or control hidden or minimized.");
        const int required=Topmost|Layered|Transparent|NoActivate;
        Check((GetWindowLong(pet,ExStyle)&required)==required,"Pet window styles changed.");
        Check((GetWindowLong(bar,ExStyle)&(Topmost|NoActivate))==(Topmost|NoActivate),
              "Control window styles changed.");
        IntPtr hit=WindowFromPoint(Center(petArea));
        Check(fullscreen ? hit!=Handle && hit!=pet : hit==Handle,"Click-through failed.");
        Check(WindowFromPoint(Center(barArea))==bar,"Control did not receive its own hit test.");
    }

    private void Round(int number)
    {
        // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE. Raise only our own surface.
        bool covered=false;
        for(int attempt=0;attempt<3 && !covered;attempt++)
        {
            if(!SetWindowPos(Handle,HwndTopmost,0,0,0,0,0x13)) throw new Win32Exception();
            Application.DoEvents();
            var count=AboveCover();
            Console.WriteLine("Window count above test {0} / style {1:x} area {2} foreground {3}",count,GetWindowLong(Handle,ExStyle),Area(Handle),GetForegroundWindow()==foreground);
            covered=count==0;
        }
        Check(covered,"Could not confirm both windows below the test surface.");
        var timer=Stopwatch.StartNew();
        while(timer.ElapsedMilliseconds<TimeoutMs)
        {
            Application.DoEvents();
            if(AboveCover()==2)
            {
                long latency=timer.ElapsedMilliseconds;
                Verify();
                Thread.Sleep(50);
                Application.DoEvents();
                Check(AboveCover()==2,"Recovery did not persist.");
                Verify();
                Console.WriteLine("Round {0} recovered both windows in {1} ms.",number,latency);
                return;
            }
            Thread.Sleep(8);
        }
        throw new TimeoutException("Both windows must recover within 1100 ms. Check Game Mode.");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        try
        {
            using(var cover=new OverlayCheck(Array.IndexOf(args,"--fullscreen")!=-1))
            {
                cover.Show();
                cover.Update();
                for(int i=1;i<=3;i++) cover.Round(i);
            }
            Console.WriteLine("Repeated occlusion, stable focus, hit testing and placement passed.");
            return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error.Message); return 1; }
    }
}
