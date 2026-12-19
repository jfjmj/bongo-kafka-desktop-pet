using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace BongoKafka
{
    internal sealed partial class Art : IDisposable
    {
        public const int Width = 400, Height = 436;
        internal const float DeskTilt = -3.1f;
        private readonly Bitmap[] mice = new Bitmap[8];
        private readonly Bitmap tail, body, arm, mouth;
        private readonly Bitmap[] eyes;
        private readonly Bitmap[] desks = new Bitmap[2];
        private readonly Bitmap[] keycaps = new Bitmap[8];
        private readonly ImageAttributes fade = new ImageAttributes();
        private readonly ColorMatrix opacity = new ColorMatrix();
        private static readonly Color Outline = Color.FromArgb(64,27,61);

        private static Bitmap Load(string asset, int width)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(asset + ".png"))
            using (var source = new Bitmap(stream))
            {
                int height = (int)Math.Round(width * (double)source.Height / source.Width);
                var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(source, 0, 0, width, height);
                }
                return bitmap;
            }
        }

        public Art()
        {
            var head = Load("head", 560);
            var closed = Load("blink", 560);
            eyes = Eyelids.Prepare(head,closed);
            mouth = closed.Clone(new Rectangle(258, 369, 84, 65), PixelFormat.Format32bppPArgb);
            closed.Dispose();
            tail = Load("tail", 302);
            body = Load("body", 324);
            arm = Load("arm", 120);
            for (int i = 0; i < mice.Length; i++) mice[i]=Mouse(i);
            for (int i = 0; i < 2; i++) desks[i] = Board(i == 1);
            for (int i = 0; i < 8; i++) keycaps[i] = Cap("WASD"[i % 4], i >= 4);
        }

        private static Graphics Prepare(Bitmap b)
        {
            var g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(2,2);
            return g;
        }

        private static void Shape(Graphics g, PointF[] points, float radius, Color fill, float stroke)
        {
            using (var path = new GraphicsPath())
            {
                for(int i=0;i<points.Length;i++)
                {
                    PointF corner = points[i];
                    PointF before = Edge(corner,points[(i+points.Length-1)%points.Length],radius);
                    PointF after = Edge(corner,points[(i+1)%points.Length],radius);
                    path.AddBezier(before,corner,corner,after);
                }
                path.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b,path);
                if (stroke > 0) using (var pen = new Pen(Outline,stroke)) g.DrawPath(pen,path);
            }
        }

        private static PointF Edge(PointF a, PointF b, float d)
        {
            float x=b.X-a.X, y=b.Y-a.Y;
            float t = Math.Min(.49f, d / (float)Math.Sqrt(x*x+y*y));
            return new PointF(a.X+x*t, a.Y+y*t);
        }

        private static void Panel(Graphics g, float left, float right, float y, float bottom,
                                  float flare, Color fill, float radius, float border)
        {
            Shape(g,new [] {new PointF(left,y), new PointF(right,y),
                new PointF(right+flare,bottom),new PointF(left-flare,bottom)},radius,fill,border);
        }

        private static Bitmap Board(bool on)
        {
            var b = new Bitmap(800,248,PixelFormat.Format32bppPArgb);
            using(var g=Prepare(b))
            {
                // The front lip is fixed. Key caps move independently above the wells.
                Panel(g,49,350,13,114,37, Color.FromArgb(163,113,167),13,4);
                Panel(g,49,350,6,105,37, Color.FromArgb(245,223,246),13,4);
                Panel(g,55,345,11,99,32, Color.FromArgb(255,246,247),10,0);
                Panel(g,61,156,15,94,23,Color.FromArgb(218,189,224),13,0);
                Panel(g,64,154,16,90,21,Color.FromArgb(235,210,237),12,0);
                using (var shadow=new SolidBrush(Color.FromArgb(95,138,78,135)))
                    g.FillEllipse(shadow,69,49,69,40);
                Panel(g,241,305,12,61,2,Color.FromArgb(188,154,201),10,0);
                Panel(g,190,354,53,98,3,Color.FromArgb(190,149,195),10,0);
                // Compact controller emblem with an LED, matching the tray's Game Mode toggle.
                var ink = Color.FromArgb(122,67,115);
                var shell = on ? Color.FromArgb(141,61,123) : Color.FromArgb(204,178,204);
                Panel(g,200,228,19,41,5,shell,8,0);
                using (var pen = new Pen(Color.White,2.7f))
                {
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    g.DrawLine(pen,203,30,211,30);
                    g.DrawLine(pen,207,26,207,34);
                }
                g.FillEllipse(Brushes.White,220,25,4.5f,4.5f);
                g.FillEllipse(Brushes.White,216,30,4.5f,4.5f);
                using (var light = new SolidBrush(on ? Color.FromArgb(52,203,173) : Color.FromArgb(187,169,186)))
                    g.FillEllipse(light,180,26,9,9);
                using(var pen = new Pen(ink,1.3f)) g.DrawEllipse(pen,180,26,9,9);
                using (var glint = new Pen(Color.FromArgb(255,222,249),2))
                    g.DrawLine(glint,44,109,78,109);
            }
            return b;
        }

        private static Bitmap Cap(char label, bool active)
        {
            var b = new Bitmap(120,92,PixelFormat.Format32bppPArgb);
            using(var g=Prepare(b))
            {
                Color front=active ? Color.FromArgb(207,90,121) : Color.FromArgb(197,156,204);
                Color top=active ? Color.FromArgb(255,203,90) : Color.FromArgb(255,250,255);
                Panel(g,7,53,6,40,1,front,7,2.8f);
                Panel(g,7,53,3,34,1,top,7,2.8f);
                using(var pen=new Pen(active ? Color.FromArgb(255,248,185) : Color.White,2.5f))
                    g.DrawLine(pen,14,6,46,6);
                using(var typeface = new Font("Segoe UI",21,FontStyle.Bold,GraphicsUnit.Pixel))
                using(var brush = new SolidBrush(active ? Color.FromArgb(98,33,74) : Outline))
                using(var fmt = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
                    g.DrawString(label.ToString(), typeface,brush,new RectangleF(5,4,50,29),fmt);
            }
            return b;
        }

        private void DrawFace(Graphics g, Motion motion)
        {
            // Both expressions share the same hair and crown. Eyelids and mouth have separate timing.
            int stage = (int)Math.Round(motion.Blink*(eyes.Length-1));
            g.DrawImage(eyes[stage],-126,-114,252,229);
            opacity.Matrix33 = (float)(1-motion.Smile.Value);
            fade.SetColorMatrix(opacity);
            g.DrawImage(mouth,new Rectangle(-10,62,38,31),0,0,mouth.Width,mouth.Height,GraphicsUnit.Pixel,fade);
        }

        public void Draw(Graphics g, Motion m, float scale)
        {
            g.ResetTransform();
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(scale, scale);
            var scene=g.Save();
            g.TranslateTransform(0,42);
            g.TranslateTransform(200,208);
            g.RotateTransform(DeskTilt);
            g.TranslateTransform(-200,-208);
            double t=m.Clock;
            float breath=(float)Math.Sin(t*2.36);
            float sway=(float)(Math.Sin(1.83*t)+.46*Math.Sin(3.19*t));
            float lean=(float)m.Lean.Value;
            float dip=(float)(m.Press*3.8+m.Smile.Value*1.9);
            float hx=204+2.2f*sway+5*lean;
            float hy=126+breath*2.6f+dip;
            var tailState=g.Save();
            g.TranslateTransform(hx-59,hy-46);
            g.ScaleTransform(.94f,.94f);
            g.RotateTransform((float)(-8 + 6.5*Math.Sin(t*2.04-.6)+2.5*Math.Sin(t*3.58)+4*lean));
            g.DrawImage(tail,-110f,-34f,151f,220f);
            g.Restore(tailState);
            float bodyX=200+9*lean;
            float bodyY=208+breath*2+dip*.5f;
            g.DrawImage(body,bodyX-86,bodyY,172,117);
            g.DrawImage(desks[m.Enabled?1:0],0,260,400,124);
            DrawMouse(g,m);
            for(int i=0;i<4;i++)
            {
                bool pressed=(m.Down & (1<<i))!=0;
                float depth=(float)m.Depth[i].Value;
                float displacement=pressed ? 2.3f+2.5f*depth : 4.8f*depth;
                g.DrawImage(keycaps[i+(pressed?4:0)],Motion.KeyX[i]-30,
                    Motion.KeyY[i]-19+displacement,60,46-depth*3.1f);
            }
            // Both sleeves begin on the same coat. Only a small shoulder roll
            // follows the weight shift, independent of the glove's travel.
            float reach=(float)m.Reach.Value;
            float roll=2.5f*lean+reach*1.8f;
            float click=(float)m.MouseDip.Value;
            float side=(float)m.MouseRoll.Value;
            Coat.Draw(g,arm,bodyX-56,bodyY+32-roll+1.5f*click,104+side*7,311+8*click+3.4f*(float)m.WheelNudge.Value,
                15+breath*1.4f-lean*2-side*8, -1, 6-lean+breath*.6f+click*1.6f);
            Coat.Draw(g,arm,bodyX+56,bodyY+32+roll,
                (float)m.HandX.Value,(float)(m.HandY.Value-m.Lift),
                (float)m.WristAngle.Value, 1, (float)m.Elbow.Value);
            var headState=g.Save();
            g.TranslateTransform(hx,hy);
            g.RotateTransform((float)(-2.4+1.2*Math.Sin(t*1.57)+1.9*lean-.75*m.Press+.7*side));
            g.ScaleTransform(.92f,.92f);
            DrawFace(g,m);
            g.Restore(headState);
            g.Restore(scene);
            DrawBubble(g,m);
        }

        public void Dispose()
        {
            foreach (Bitmap b in mice) b.Dispose();
            foreach (Bitmap b in desks) b.Dispose();
            foreach (Bitmap b in keycaps) b.Dispose();
            foreach (Bitmap b in eyes) b.Dispose();
            foreach (Bitmap b in new[]{mouth,tail,arm,body}) b.Dispose();
            fade.Dispose();
        }
    }
}
