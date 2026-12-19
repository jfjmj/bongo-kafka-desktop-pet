using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace BongoKafka
{
    internal sealed partial class Art
    {
        // Cache the eight independent button combinations. The wheel animation
        // and direction indicator are layered on top while scrolling.
        private static Bitmap Mouse(int buttons)
        {
            var b = new Bitmap(144,144,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var g=Prepare(b))
            {
                g.TranslateTransform(36,36);
                Panel(g,-26,26,-25,30,2,Color.FromArgb(206,166,199),22,3.3f);
                Panel(g,-26,26,-31,25,2,Color.FromArgb(255,251,244),22,3.3f);
                for(int side=-1;side<=1;side+=2)
                {
                    int button=side<0 ? Motion.ScreenLeft : Motion.ScreenRight;
                    bool active=(buttons & button)!=0;
                    var state=g.Save();
                    if(active) g.TranslateTransform(0,2.5f);
                    g.ScaleTransform(side,1);
                    using(var face=new GraphicsPath())
                    using(var ink=new Pen(Outline,2.9f))
                    using(var fill=new SolidBrush(!active ? Color.FromArgb(255,251,244) :
                        button==Motion.LeftMouse ? Color.FromArgb(255,204,91) : Color.FromArgb(99,228,229)))
                    {
                        face.AddBezier(0,-7,9,-7,18,-9,27,-10);
                        face.AddBezier(27,-10,29,16,25,25,8,25);
                        face.AddLine(8,25,0,25);
                        face.CloseFigure();
                        g.FillPath(fill,face);
                        g.DrawPath(ink,face);
                    }
                    g.Restore(state);
                }
                bool middle=(buttons & Motion.MiddleMouse)!=0;
                var tread=middle ? new RectangleF(-7,5,14,17) : new RectangleF(-5.5f,1,11,18);
                using(var fill=new SolidBrush(middle ? Color.FromArgb(255,74,139) : Color.FromArgb(179,87,144)))
                using(var edge=new Pen(Outline,2.5f))
                using(var glint=new Pen(middle ? Color.White : Color.FromArgb(255,183,214),2.2f))
                {
                    glint.StartCap=glint.EndCap=LineCap.Round;
                    g.FillEllipse(fill,tread);
                    g.DrawEllipse(edge,tread);
                    g.DrawLine(glint,-2,tread.Top+5,2,tread.Top+5);
                }
            }
            return b;
        }

        private void DrawMouse(Graphics g,Motion motion)
        {
            var state=g.Save();
            g.TranslateTransform(104,320);
            g.RotateTransform(14);
            g.DrawImage(mice[motion.MouseButtons],-36,-36,72,72);
            bool middle=(motion.MouseButtons & Motion.MiddleMouse)!=0;
            if(middle)
            {
                using(var spark=new Pen(Color.FromArgb(217,47,112),3.5f))
                {
                    spark.StartCap=spark.EndCap=LineCap.Round;
                    g.DrawLine(spark,-7,34,-10,39);
                    g.DrawLine(spark,0,35,0,42);
                    g.DrawLine(spark,7,34,10,39);
                }
            }
            if(motion.ScrollDirection!=0)
            {
                // Moving ridges distinguish rolling from pressing the wheel.
                float phase=(float)((motion.ScrollAge*6)%1);
                float y=middle ? 14 : 10;
                using(var ridge=new Pen(Color.White,2.1f))
                {
                    ridge.StartCap=ridge.EndCap=LineCap.Round;
                    for(int i=-1;i<1;i++)
                    {
                        float line=y+motion.ScrollDirection*(i+phase)*5;
                        g.DrawLine(ridge,-2.4f,line,2.4f,line);
                    }
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                int button=side<0 ? Motion.ScreenLeft : Motion.ScreenRight;
                if((motion.MouseButtons & button)==0) continue;
                var saved=g.Save();
                g.ScaleTransform(side,1);
                float reach=6+4*(float)motion.MouseDip.Value;
                using(var spark=new Pen(button==Motion.LeftMouse?Color.FromArgb(214,78,78):Color.FromArgb(35,136,156),3.5f))
                {
                    spark.StartCap=spark.EndCap=LineCap.Round;
                    g.DrawLine(spark,34,3,34+reach,0);
                    g.DrawLine(spark,34,11,34+reach,14);
                }
                g.Restore(saved);
            }
            g.Restore(state);
            if(motion.ScrollDirection!=0) DrawScroll(g,motion);
        }

        // Keep the direction readable beside the mouse at the smallest pet
        // size, independent of the keyboard bubble and the glove's position.
        private static void DrawScroll(Graphics g,Motion m)
        {
            var saved=g.Save();
            float exit=(float)Math.Min(1,m.ScrollRemaining/.075);
            float pop=(float)(Math.Sin(m.ScrollAge*31)*Math.Exp(-m.ScrollAge*14));
            float size=(.78f+.22f*exit)*(1+.10f*pop);
            g.TranslateTransform(162,331-m.ScrollDirection*(2+3*pop));
            g.RotateTransform(-DeskTilt);
            g.ScaleTransform(size,size);
            int alpha=(int)(255*exit);
            using(var ink=new Pen(Color.FromArgb(alpha,Outline),2.8f))
            using(var paper=new SolidBrush(Color.FromArgb(alpha,255,251,252)))
            using(var arrow=new Pen(Color.FromArgb(alpha,147,40,108),4.6f))
            {
                g.FillEllipse(paper,-17,-17,34,34);
                g.DrawEllipse(ink,-17,-17,34,34);
                g.ScaleTransform(1,m.ScrollDirection);
                arrow.StartCap=arrow.EndCap=LineCap.Round;
                arrow.LineJoin=LineJoin.Round;
                g.DrawLine(arrow,0,8,0,-7);
                g.DrawLines(arrow,new[]{new PointF(-7.5f,-1),new PointF(0,-8.5f),new PointF(7.5f,-1)});
            }
            g.Restore(saved);
        }

        // The bubble stays level with the screen even when the desk is tilted.
        private static void DrawBubble(Graphics g, Motion m)
        {
            if(m.Bubble==null || !m.Enabled) return;
            var state=g.Save();
            float pop=(float)(Math.Sin(m.BubbleAge*28)*Math.Exp(-m.BubbleAge*14));
            g.TranslateTransform(193,28-3*pop);
            g.ScaleTransform(1+.075f*pop,1+.075f*pop);
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var font=new Font("Segoe UI",27,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat {Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var edge=new Pen(Outline,3.4f))
            using(var text=new SolidBrush(Outline))
            using(var shadow=new SolidBrush(Color.FromArgb(85,115,43,89)))
            using(var bubble=new GraphicsPath())
            {
                float textWidth=g.MeasureString(m.Bubble,font).Width;
                float width=Math.Max(72,Math.Min(345,textWidth+36));
                float half=width/2;
                bubble.AddArc(-half,-21,42,42,90,180);
                bubble.AddArc(half-42,-21,42,42,270,180);
                bubble.AddLine(half-21,21,10,21);
                bubble.AddBezier(10,21,7,25,4,30,-1,31);
                bubble.AddBezier(-1,31,-4,30,-5,25,-9,21);
                bubble.CloseFigure();
                g.TranslateTransform(0,3);
                g.FillPath(shadow,bubble);
                g.TranslateTransform(0,-3);
                edge.LineJoin=LineJoin.Round;
                g.FillPath(Brushes.White,bubble);
                g.DrawPath(edge,bubble);
                var glyphs=g.Save();
                float fit=Math.Min(1f,(width-32)/textWidth);
                g.ScaleTransform(fit,1);
                fmt.FormatFlags=StringFormatFlags.NoWrap;
                g.DrawString(m.Bubble,font,text,new PointF(0,-1.5f),fmt);
                g.Restore(glyphs);
                using(var accent=new SolidBrush(Color.FromArgb(240,131,166)))
                {
                    for(int i=-1;i<=1;i+=2)
                    {
                        float x=i*(half-13);
                        g.FillPolygon(accent,new[]{new PointF(x,-6),new PointF(x+3.5f,0),
                            new PointF(x,6),new PointF(x-3.5f,0)});
                    }
                }
            }
            g.Restore(state);
        }
    }
}
