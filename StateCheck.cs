using System;
using System.Drawing;
using System.Drawing.Imaging;
using BongoKafka;

internal class StateCheck
{
    static int checks;
    static void Expect(bool actual,string message)
    {
        if(!actual) throw new InvalidOperationException(message);
        checks++;
    }

    static void Main()
    {
        var m=new Motion();
        double time=0;
        for(int mask=0;mask<16;mask++)
        for(int mouse=0;mouse<8;mouse++)
        {
            m.SetMode(true);
            m.Step(time+=1.0/60,mask,mouse,"Shift + Q",1);
            Expect(m.ScrollDirection==1,"scroll independently of clicks");
            int x=((mouse&Motion.LeftMouse)!=0?1:0)-((mouse&Motion.RightMouse)!=0?1:0);
            Expect(Math.Abs(m.MouseRoll.Value) < .001 && x==0 || Math.Sign(m.MouseRoll.Value)==x,
                   "glove moves toward Kafka's side of the mouse");
            Expect(m.MouseButtons==mouse && m.Down==mask,"mixed input");
            Expect(m.Bubble=="Shift + Q","label alongside WASD");
            m.Step(time+=1.0/60,mask,0);
            Expect(m.MouseButtons==mouse,"short click should remain visible");
            m.Step(time+=.1,0);
            Expect(m.Down==0 && m.MouseButtons==0,"press release");
            m.Step(time+=.15,0);
            Expect(m.Bubble==null,"label timeout");
            m.Step(time+=.05,mask,mouse,"Space",-1);
            m.SetMode(false);
            Expect(m.MouseButtons==0 && m.Down==0 && m.Bubble==null && m.ScrollDirection==0,"immediate clear");
            m.Step(time+=1.0/60,mask,mouse,"E",1);
            Expect(m.MouseButtons==0 && m.Down==0 && m.Bubble==null && m.ScrollDirection==0,"disabled");
        }
        Console.WriteLine("{0} mixed state checks passed",checks);
        using(var art=new Art())
        foreach(int w in new[]{240,320,400})
        using(var b=new Bitmap(w,(int)Math.Ceiling(Art.Height*w/(double)Art.Width),PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(b))
        {
            m.SetMode(true);
            for(int i=0;i<96;++i)
            {
                m.Step(time+=1.0/60,(i/6)%16,(i/4)%8,
                    i%24==0 ? "Ctrl + Shift + Alt + Backspace + Num 0" : null,i%24==4 ? 1 : i%24==12 ? -1 : 0);
                art.Draw(g,m,w/(float)Art.Width);
                for(int x=0;x<b.Width;++x)
                    Expect(b.GetPixel(x,0).A<5 && b.GetPixel(x,b.Height-1).A<5,"vertical clipping");
                for(int y=0;y<b.Height;++y)
                    Expect(b.GetPixel(0,y).A<5 && b.GetPixel(b.Width-1,y).A<5,"horizontal clipping");
            }
            Console.WriteLine("96 unclipped frames at {0}px",w);
        }
    }
}
