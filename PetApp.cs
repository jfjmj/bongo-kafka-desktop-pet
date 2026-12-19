using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BongoKafka
{
    internal sealed class FrameClock : IDisposable
    {
        private readonly IntPtr window;
        private readonly Thread thread;
        private volatile bool stopping;
        private int queued;
        internal const int TickMessage = 0x8000 + 141;

        internal FrameClock(IntPtr handle)
        {
            window=handle;
            thread=new Thread(Run) { IsBackground=true, Name="Kafka frame timer" };
            thread.Start();
        }
        internal void Dequeue() { Interlocked.Exchange(ref queued,0); }

        private void Run()
        {
            const uint access=0x100002; // SYNCHRONIZE | TIMER_MODIFY_STATE
            IntPtr timer=Native.CreateWaitableTimerEx(IntPtr.Zero,null,2,access);
            if(timer==IntPtr.Zero) timer=Native.CreateWaitableTimerEx(IntPtr.Zero,null,0,access);
            var watch=Stopwatch.StartNew();
            long frame=0;
            try
            {
                while(!stopping)
                {
                    double wait=(frame / 60.0) - watch.Elapsed.TotalSeconds;
                    if (wait>0)
                    {
                        long due=-Math.Max(1,(long)(wait*10000000));
                        if(timer!=IntPtr.Zero && Native.SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                            Native.WaitForSingleObject(timer,50);
                        else Thread.Sleep(Math.Max(1,(int)(wait*1000)));
                        continue;
                    }
                    if (Interlocked.Exchange(ref queued,1)==0 &&
                        !Native.PostMessage(window,TickMessage,IntPtr.Zero,IntPtr.Zero))
                        Interlocked.Exchange(ref queued,0); // retry next frame after a full queue
                    frame=Math.Max(frame+1,(long)(watch.Elapsed.TotalSeconds*60)+1);
                }
            }
            finally { if(timer!=IntPtr.Zero) Native.CloseHandle(timer); }
        }

        public void Dispose()
        {
            stopping=true;
            thread.Join();
        }
    }

    internal sealed class PetWindow : Form
    {
        private readonly Art art = new Art();
        private readonly Motion motion = new Motion();
        private readonly Overlay overlay = new Overlay();
        private double anchorX,anchorY;
        private bool placed;
        private long retryAfter;
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly NotifyIcon tray;
        private readonly ModeControl control;
        private readonly RegisteredWaitHandle reopen;
        private Screen display = Screen.FromPoint(Cursor.Position);
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem mode = new ToolStripMenuItem("Game Mode  ·  WASD + mouse");
        private readonly ToolStripMenuItem labels = new ToolStripMenuItem("Show other key names in Game Mode")
            { Checked=true, CheckOnClick=true };
        private readonly GameInput input=new GameInput(Native.KeyDown);
        private bool mouseEvents, keyboardEvents;
        private long nextSubscription;
        private readonly Icon portrait;
        private Layer layer;
        private FrameClock clock;
        private int petWidth = 320;
        private bool right = true;
        private bool bottom = true;
        private bool suspended;
        private bool closing;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                const int Layered=0x80000, ClickThrough=0x20, ToolWindow=0x80, NoActivate=0x08000000;
                var p=base.CreateParams;
                p.ExStyle |= Layered | ClickThrough | ToolWindow | NoActivate | 0x8; // WS_EX_TOPMOST
                return p;
            }
        }

        internal PetWindow(EventWaitHandle showRequest,string[] args)
        {
            Text="Bongo Kafka";
            ShowInTaskbar=false;
            FormBorderStyle=FormBorderStyle.None;
            TopMost=true;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.Manual;
            control=new ModeControl(delegate { SetGameMode(!motion.Enabled); },MoveFromControl);
            Place();
            // A live upgrade can restore placement without storing settings or enabling input.
            int x,y,startWidth;
            if(args.Length==4 && args[0]=="--place" && int.TryParse(args[1],out x) &&
                int.TryParse(args[2],out y) && int.TryParse(args[3],out startWidth) &&
                (startWidth==240 || startWidth==320 || startWidth==400))
            {
                petWidth=startWidth;
                display=Screen.FromPoint(new Point(x,y));
                Place();
                MoveInside(new Point(x,y));
            }
            reopen=ThreadPool.RegisterWaitForSingleObject(showRequest,
                delegate { OnUI(Reveal); },null,Timeout.Infinite,false);
            portrait=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray=new NotifyIcon { Icon=portrait,ContextMenuStrip=menu,Visible=true };
            mode.Click+=delegate { SetGameMode(!motion.Enabled); };
            menu.Items.Add(mode);
            labels.CheckedChanged+=delegate {
                input.SetLabels(labels.Checked);
                if(!labels.Checked) motion.ClearBubble();
                control.SetKeyHint(labels.Checked);
            };
            menu.Items.Add(labels);
            menu.Items.Add("Bring Kafka here",null,delegate { Reveal(); });
            menu.Items.Add(new ToolStripSeparator());
            var sizes = new ToolStripMenuItem("Size");
            foreach(int width in new[]{240,320,400})
            {
                int value=width;
                var item = new ToolStripMenuItem(value+" px") { Checked=value==petWidth };
                item.Click+=delegate {
                    petWidth=value;
                    foreach(ToolStripMenuItem option in sizes.DropDownItems) option.Checked=option==item;
                    Place();
                };
                sizes.DropDownItems.Add(item);
            }
            menu.Items.Add(sizes);
            var corners=new ToolStripMenuItem("Position");
            foreach(string corner in new[]{"Top left","Top right","Bottom left","Bottom right"})
            {
                string name=corner;
                corners.DropDownItems.Add(name,null,delegate {
                    bottom=name.StartsWith("Bottom");
                    right=name.EndsWith("right");
                    Place();
                });
            }
            menu.Items.Add(corners);
            menu.Items.Add("Exit Bongo Kafka",null,delegate { Close(); });
            tray.MouseClick+=delegate(object sender, MouseEventArgs e) {
                if (e.Button==MouseButtons.Left) menu.Show(Cursor.Position);
            };
            SetGameMode(false);
            SystemEvents.DisplaySettingsChanged+=DisplayChanged;
            SystemEvents.SessionSwitch+=SessionChanged;
            SystemEvents.PowerModeChanged+=PowerChanged;
        }

        private void SetGameMode(bool enabled)
        {
            motion.SetMode(enabled && !suspended);
            overlay.Refresh();
            input.SetMode(motion.Enabled,labels.Checked);
            if(motion.Enabled) Subscribe();
            else Unsubscribe();
            control.SetIndicator(motion.Enabled);
            mode.Checked=motion.Enabled;
            tray.Text="Bongo Kafka  |  Game Mode "+(motion.Enabled ? "ON" : "OFF");
        }

        private void Subscribe()
        {
            if(!keyboardEvents) keyboardEvents=Native.Subscribe(Native.Keyboard,Handle);
            if(!mouseEvents) mouseEvents=Native.Subscribe(Native.Mouse,Handle);
            nextSubscription=elapsed.ElapsedMilliseconds+3000;
        }

        private void Unsubscribe()
        {
            if(keyboardEvents) Native.Subscribe(Native.Keyboard,IntPtr.Zero);
            if(mouseEvents) Native.Subscribe(Native.Mouse,IntPtr.Zero);
            keyboardEvents=mouseEvents=false;
            input.Reset();
        }

        private void Place(bool keepAnchor=false)
        {
            display=Array.Find(Screen.AllScreens,s=>s.DeviceName==display.DeviceName) ?? Screen.PrimaryScreen;
            Rectangle screen=display.WorkingArea;
            int height=(int)Math.Ceiling(Art.Height*(double)petWidth/Art.Width);
            int spaceX=Math.Max(0,screen.Width-petWidth);
            int spaceY=Math.Max(0,screen.Height-height-control.Height-3);
            int x=keepAnchor && placed ? (int)Math.Round(anchorX*spaceX) : (right ? spaceX-44 : 20);
            int y=keepAnchor && placed ? (int)Math.Round(anchorY*spaceY) : (bottom ? spaceY-29 : 14);
            Size=new Size(petWidth,height);
            MoveInside(new Point(screen.Left+x,screen.Top+y));
            if(layer!=null) layer.Dispose();
            layer=new Layer(Size);
            overlay.Refresh();
        }

        private void MoveInside(Point location)
        {
            var area=display.WorkingArea;
            int spaceX=Math.Max(0,area.Width-Width);
            int spaceY=Math.Max(0,area.Height-Height-control.Height-3);
            int x=Math.Max(0,Math.Min(spaceX,location.X-area.Left));
            int y=Math.Max(0,Math.Min(spaceY,location.Y-area.Top));
            Location=new Point(area.Left+x,area.Top+y);
            anchorX=x/(double)Math.Max(1,spaceX);
            anchorY=y/(double)Math.Max(1,spaceY);
            placed=true;
            PlaceControl();
        }

        private void PlaceControl()
        {
            control.Location=new Point(Left+(Width-control.Width)/2,Bottom+3);
        }

        private void MoveFromControl(Point bar)
        {
            display=Screen.FromPoint(Cursor.Position);
            MoveInside(new Point(bar.X-(Width-control.Width)/2,bar.Y-Height-3));
        }

        private void Reveal()
        {
            if(closing) return;
            display=Screen.FromPoint(Cursor.Position);
            Native.Restore(Handle);
            Native.Restore(control.Handle);
            Place();
            Native.Raise(Handle);
            Native.Raise(control.Handle);
        }

        private void DisplayChanged(object sender,EventArgs e)
        {
            OnUI(delegate { Place(true); });
        }
        private void SessionChanged(object sender,SessionSwitchEventArgs e)
        {
            if (e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.SessionUnlock ||
                e.Reason==SessionSwitchReason.ConsoleDisconnect || e.Reason==SessionSwitchReason.RemoteDisconnect)
                OnUI(delegate{SetGameMode(false);});
        }
        private void PowerChanged(object sender,PowerModeChangedEventArgs e)
        {
            if(e.Mode==PowerModes.StatusChange) return;
            OnUI(delegate{
                suspended=e.Mode==PowerModes.Suspend;
                SetGameMode(false);
            });
        }
        private void OnUI(Action action)
        {
            if(!closing && IsHandleCreated) BeginInvoke(action);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            control.Show(this);
            elapsed.Start();
            clock=new FrameClock(Handle);
        }
        // A handle recreation invalidates both the frame timer's destination
        // and the raw input target. Rebind both before resuming the overlay.
        protected override void OnHandleDestroyed(EventArgs e)
        {
            if(clock!=null)
            {
                clock.Dispose();
                clock=null;
                Unsubscribe();
            }
            base.OnHandleDestroyed(e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if(!closing && elapsed!=null && elapsed.IsRunning && clock==null)
            {
                if(motion.Enabled) Subscribe();
                overlay.Refresh();
                clock=new FrameClock(Handle);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x21) { m.Result=(IntPtr)3; return; } // MA_NOACTIVATE
            if(m.Msg==0x84) { m.Result=(IntPtr)(-1); return; } // HTTRANSPARENT
            if(m.Msg==0x007e && clock!=null && !closing) // WM_DISPLAYCHANGE
                overlay.Refresh();
            if(m.Msg==0x00fe && motion.Enabled && m.WParam.ToInt64()==2) // GIDC_REMOVAL
                input.Reset();
            if(m.Msg==0x00ff && motion.Enabled && (mouseEvents || keyboardEvents)) // WM_INPUT
                Native.Receive(m.LParam,input);
            if(m.Msg==FrameClock.TickMessage)
            {
                if(closing || clock==null) return;
                clock.Dequeue();
                if(suspended || elapsed.ElapsedMilliseconds<retryAfter) return;
                if(retryAfter!=0)
                {
                    retryAfter=0;
                    Place(true);
                }
                if(motion.Enabled)
                {
                    if((!mouseEvents || !keyboardEvents) && elapsed.ElapsedMilliseconds>=nextSubscription)
                        Subscribe();
                    var previous=overlay.Foreground;
                    if(!menu.Visible && !control.Capture)
                        overlay.Maintain(elapsed.ElapsedMilliseconds,Handle,control.Handle,Bounds,control.Bounds);
                    if(previous!=overlay.Foreground) input.ForegroundChanged();
                }
                input.Step(motion,elapsed.Elapsed.TotalSeconds);
                // A resolution or color-depth switch can invalidate the layered
                // surface between display notifications. Recreate it after a short delay.
                if(!layer.Render(Handle,Location,art,motion))
                    retryAfter=elapsed.ElapsedMilliseconds+150;
                return;
            }
            base.WndProc(ref m);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closing=true;
            reopen.Unregister(null);
            SetGameMode(false);
            SystemEvents.SessionSwitch-=SessionChanged;
            SystemEvents.PowerModeChanged-=PowerChanged;
            SystemEvents.DisplaySettingsChanged-=DisplayChanged;
            if(clock!=null) { clock.Dispose(); clock=null; }
            tray.Visible=false;
            tray.Dispose();
            control.Dispose();
            menu.Dispose();
            portrait.Dispose();
            layer.Dispose();
            art.Dispose();
            base.OnFormClosed(e);
        }
    }

    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool first;
            using(var singleton=new Mutex(true,@"Local\BongoKafka.Desktop.Gaming",out first))
            {
                using (var request=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\BongoKafka.Desktop.Show"))
                {
                    if(!first)
                    {
                        request.Set();
                        return;
                    }
                    Native.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new PetWindow(request,args));
                }
            }
        }
    }
}
