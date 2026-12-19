using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BongoKafka
{
    internal static class Coat
    {
        private static readonly Color Ink = Color.FromArgb(57,12,39);
        private static readonly Color Fold = Color.FromArgb(90,19,54);
        private static readonly Color Edge = Color.FromArgb(230,89,146);
        private const float WristToTip = 37;

        // The hand and its frill turn as one piece. The cloth follows a separate
        // line from the shoulder to the wrist, with equal cross-sections on both sides.
        internal static void Draw(Graphics g, Bitmap arm, float sx, float sy,
            float x, float y, float angle, int side, float bend)
        {
            double radians=angle*Math.PI/180;
            float wx=x+WristToTip*(float)Math.Sin(radians);
            float wy=y-WristToTip*(float)Math.Cos(radians);
            // As the wrist comes up toward the cheek, let the top of the sleeve
            // tuck under the head instead of inverting the shoulder.
            float dx=wx-sx, dy=Math.Max(12,wy-sy);
            float length=(float)Math.Sqrt(dx*dx+dy*dy);
            var saved=g.Save();
            g.TranslateTransform(wx,wy);
            g.RotateTransform((float)(Math.Atan2(-dx,dy)*180/Math.PI));
            g.ScaleTransform(side,1);
            Sleeve(g,length,bend);
            g.Restore(saved);

            saved=g.Save();
            g.TranslateTransform(sx,sy);
            g.ScaleTransform(side,1);
            g.RotateTransform(-bend*.55f);
            Mantle(g);
            g.Restore(saved);

            saved=g.Save();
            g.TranslateTransform(x,y);
            g.RotateTransform(angle);
            g.ScaleTransform(-side,1);
            Cuff(g,arm);
            g.Restore(saved);
        }

        // Both ends have a rounded cap. The bend moves both seams together
        // and opens a small fold at the inside of the elbow.
        private static void Sleeve(Graphics g,float length,float bend)
        {
            float top=-length;
            float elbow=top*.49f;
            bend=Math.Max(-length*.19f,Math.Min(length*.19f,bend));
            using(var cloth=new GraphicsPath())
            using(var ink=new Pen(Ink,3.25f))
            using(var fabric=new LinearGradientBrush(new PointF(-42,0),new PointF(42,0),Fold,Edge))
            {
                cloth.AddBezier(-23,top,-23,top-30,23,top-30,23,top);
                Side(cloth,top,bend,1);
                cloth.AddBezier(27,0,26,25,-26,25,-27,0);
                Side(cloth,top,bend,-1);
                cloth.CloseFigure();
                fabric.InterpolationColors=new ColorBlend {
                    Colors=new[]{Fold,Color.FromArgb(115,29,66),Color.FromArgb(144,43,84),
                        Color.FromArgb(123,32,70),Fold},
                    Positions=new[]{0f,.32f,.56f,.85f,1f}
                };
                g.FillPath(fabric,cloth);
                using(var shadow=new SolidBrush(Fold))
                using(var shine=new SolidBrush(Edge))
                using(var crease=new GraphicsPath())
                {
                    Side(crease,top,bend,-1);
                    crease.AddBezier(-23,top,-21+bend*.5f,top*.73f,bend-19,elbow-5,bend-20,elbow);
                    crease.AddBezier(bend-20,elbow,bend-18,elbow-3,bend-14,elbow-5,bend-8,elbow-4);
                    crease.AddBezier(bend-8,elbow-4,bend-21,elbow+2,-22+bend*.45f,elbow*.4f,-19,4);
                    crease.AddLine(-19,4,-27,0);
                    g.FillPath(shadow,crease);
                    crease.Reset();
                    Side(crease,top,bend,1);
                    crease.AddBezier(27,0,24+bend*.45f,elbow*.65f,bend+16,elbow+3,bend+10,elbow);
                    crease.AddBezier(bend+10,elbow,bend+15,elbow-1,bend+19,elbow+1,bend+23,elbow+4);
                    crease.AddBezier(bend+23,elbow+4,bend+25,elbow-4,21+bend*.5f,top*.65f,23,top);
                    g.FillPath(shadow,crease);
                    crease.Reset();
                    crease.AddBezier(20,top+2,17,top-16,5,top-19,-10,top-17);
                    crease.AddBezier(-10,top-17,5,top-24,23,top-14,20,top+2);
                    g.FillPath(shine,crease);
                    crease.Reset();
                    crease.AddBezier(bend+12,elbow+2,bend+17,elbow+3,22+bend*.58f,elbow*.6f,23+bend*.2f,elbow*.16f);
                    crease.AddBezier(23+bend*.2f,elbow*.16f,20+bend*.5f,elbow*.47f,bend+15,elbow+5,bend+12,elbow+2);
                    g.FillPath(shine,crease);
                }
                g.DrawPath(ink,cloth);
            }
        }

        // Paired curves keep the same width through a bend. The two halves
        // share a tangent at the elbow, even when changing direction mid-stroke.
        private static void Side(GraphicsPath path,float top,float bend,int side)
        {
            float elbow=top*.49f;
            float mid=bend+26*side;
            float shoulder=23*side;
            float drape=bend*.48f;
            float hem=27*side;
            if(side>0)
            {
                path.AddBezier(shoulder,top,shoulder+drape,.81f*top,mid,.73f*top,mid,elbow);
                path.AddBezier(mid,elbow,mid,.25f*top,hem+drape,.17f*top,hem,0);
            }
            else
            {
                path.AddBezier(hem,0,hem+drape,.17f*top,mid,.25f*top,mid,elbow);
                path.AddBezier(mid,elbow,mid,.73f*top,shoulder+drape,.81f*top,shoulder,top);
            }
        }

        // A short coat yoke stays with the torso as the arm turns underneath.
        private static void Mantle(Graphics g)
        {
            using(var flap=new GraphicsPath())
            using(var band=new GraphicsPath())
            using(var ink=new Pen(Ink,3))
            using(var pink=new Pen(Color.FromArgb(205,78,126),2))
            using(var cloth=new LinearGradientBrush(new PointF(-18,2),new PointF(20,-15),
                Color.FromArgb(65,22,53),Color.FromArgb(116,39,75)))
            using(var gold=new SolidBrush(Color.FromArgb(255,206,144)))
            {
                ink.LineJoin=LineJoin.Round;
                flap.AddBezier(-23,-27,-6,-28,24,-26,29,-3);
                flap.AddBezier(29,-3,12,-8,-2,0,-17,13);
                flap.AddBezier(-17,13,-23,5,-24,-12,-23,-27);
                g.FillPath(cloth,flap);
                g.DrawPath(ink,flap);
                g.DrawBezier(pink,-17,7,-5,-3,7,-11,23,-8);
                band.AddPolygon(new[]{new PointF(-17,-6),new PointF(-12,-1),
                    new PointF(-17,5),new PointF(-21,-1)});
                g.DrawPath(ink,band);
                g.FillPath(gold,band);
            }
        }

        private static void Cuff(Graphics g,Bitmap arm)
        {
            // Use only the ruffle and mitten from the original arm artwork.
            // The gold piping follows the scalloped seam above the white frill.
            using(var seam=new GraphicsPath())
            using(var border=new Pen(Ink,4.8f))
            using(var gold=new Pen(Color.FromArgb(255,186,126),1.9f))
            {
                border.StartCap=border.EndCap=LineCap.Round;
                gold.StartCap=gold.EndCap=LineCap.Round;
                seam.AddBezier(-23,-42,-15,-55,11,-55,23,-42);
                var state=g.Save();
                using(var mask=(GraphicsPath)seam.Clone())
                {
                    mask.AddLines(new[]{new PointF(23,-42),new PointF(34,-36),
                        new PointF(34,6),new PointF(-34,6),new PointF(-34,-36),new PointF(-23,-42)});
                    mask.CloseFigure();
                    g.SetClip(mask,CombineMode.Intersect);
                    g.DrawImage(arm,new RectangleF(-30,-58,60,61),
                        new RectangleF(0,113,120,arm.Height-113),GraphicsUnit.Pixel);
                }
                g.Restore(state);
                g.DrawPath(border,seam);
                g.DrawPath(gold,seam);
            }
        }
    }
}
