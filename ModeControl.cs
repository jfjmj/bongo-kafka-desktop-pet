using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BongoKafka
{
    // Only this small control receives mouse clicks. The animated window stays click-through.
    internal sealed class ModeControl : Form
    {
        private const int Grip = 32;
        private readonly Action toggle;
        private readonly Action<Point> move;
        private readonly ToolTip hints = new ToolTip();
        private Point dragStart;
        private bool dragging, armed, on;
        private readonly Font label = new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        private readonly Font status = new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel);

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var p=base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80 | 0x8; // no activation, tool window, topmost
                return p;
            }
        }
        protected override void WndProc(ref Message msg)
        {
            if(msg.Msg==0x21) { msg.Result=(IntPtr)3; return; }
            base.WndProc(ref msg);
        }

        internal ModeControl(Action onToggle, Action<Point> onMove)
        {
            toggle=onToggle;
            move=onMove;
            Text="Bongo Kafka · Game Mode";
            FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;
            TopMost=true;
            DoubleBuffered=true;
            StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=new Size(200,36);
            BackColor=Color.FromArgb(51,28,61);
            using(var path=Pill(0,0,Width,Height)) Region=new Region(path);
            SetKeyHint(true);
        }

        internal void SetKeyHint(bool showLabels)
        {
            hints.SetToolTip(this,"Game Mode shows WASD, all three mouse buttons, scrolling"+(showLabels?" and other key names":"")+
                ".\nUse the tray menu to change key visibility. Drag the dots to move Kafka.");
        }

        private static GraphicsPath Pill(int x,int y,int width,int height)
        {
            var path=new GraphicsPath();
            path.AddArc(x,y,height,height,90,180);
            path.AddArc(x+width-height,y,height,height,270,180);
            path.CloseFigure();
            return path;
        }

        internal void SetIndicator(bool active)
        {
            on=active;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            DrawControl(e.Graphics);
        }

        internal void DrawControl(Graphics g)
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var background=Pill(0,0,Width,Height))
            using(var brush=new SolidBrush(BackColor))
                g.FillPath(brush,background);
            using(var dots=new SolidBrush(Color.FromArgb(215,171,208)))
            {
                for(int i=0;i<6;i++) g.FillEllipse(dots,12+6*(i%2),11+6*(i/2),3,3);
            }
            using(var format=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var fill=new SolidBrush(on ? Color.FromArgb(114,235,202) : Color.FromArgb(255,219,232)))
            using(var track=Pill(134,5,60,26))
            using(var textInk=new SolidBrush(BackColor))
            {
                g.DrawString("Game Mode",label,Brushes.White,new Rectangle(28,0,103,35),format);
                g.FillPath(fill,track);
                int knob=on ? 172 : 138;
                g.FillEllipse(textInk,knob,9,18,18);
                g.DrawString(on?"ON":"OFF",status,textInk,new Rectangle(on?136:156,5,34,25),format);
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left) return;
            dragging=e.X<Grip;
            armed=!dragging;
            dragStart=e.Location;
            Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor=dragging || e.X<Grip ? Cursors.SizeAll : Cursors.Hand;
            if(dragging) move(new Point(MousePosition.X-dragStart.X,MousePosition.Y-dragStart.Y));
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool activate=armed && e.Button==MouseButtons.Left && e.X>=Grip && ClientRectangle.Contains(e.Location);
            dragging=armed=false;
            Capture=false;
            if(activate) toggle();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if(!Capture) dragging=armed=false;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)
            {
                hints.Dispose();
                label.Dispose();
                status.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
