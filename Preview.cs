using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using BongoKafka;

internal static class Preview
{
    // This timeline is synthetic and independent of the Windows input reader.
    private static void Animate(Motion pose,int f)
    {
        if(f==40) pose.SetMode(true);
        if(f==580) pose.SetMode(false);
        int pad=0,mouse=0;
        string key=null;
        if(f>=160 && f<249) pad|=Motion.W;
        if(f>=188 && f<225) pad|=Motion.A;
        if(f>=262 && f<292) pad|=Motion.S;
        if(f>=300 && f<331) pad|=Motion.D;
        if(f>=395 && f<455) pad|=Motion.W;
        if(f>=418 && f<455) pad|=Motion.D;
        if(f>=465 && f<487) pad|=Motion.A;
        if(f>=487 && f<510) pad|=Motion.S;
        if(f>=510 && f<537) pad|=Motion.D;
        if((f>=59 && f<73) || (f>=87 && f<90) || (f>=205 && f<219) ||
           (f>=354 && f<382) || (f>=540 && f<546)) mouse|=Motion.LeftMouse;
        if((f>=112 && f<138) || (f>=311 && f<326) || (f>=363 && f<391)) mouse|=Motion.RightMouse;
        if(f>=118 && f<150) key="Q";
        if(f>=197 && f<229) key="Shift";
        if(f>=276 && f<307) key="Space";
        if(f>=354 && f<389) key="Shift + E";
        if(f>=435 && f<457) key="1";
        if(f>=538 && f<564) key="F1";
        pose.Step(f/60.0,pad,mouse,key);
    }

    // The caption is part of the video only. The actual overlay shows the
    // wheel and arrows directly on the desk, even with key labels off.
    private static readonly string[] MouseTitles={
        "Left click","Right click","Middle click","Scroll up","Scroll down","Click + scroll"
    };

    private static void MouseDemo(Motion pose,int f)
    {
        if(f==0) pose.SetMode(true);
        int scene=f/72, beat=f%72;
        bool pressed=beat>=9 && beat<55;
        int buttons=scene==0 ? Motion.LeftMouse : scene==1 ? Motion.RightMouse :
                    scene==2 ? Motion.MiddleMouse : scene==5 ? Motion.LeftMouse|Motion.MiddleMouse : 0;
        int wheel=0;
        if(scene>=3 && (beat==10 || beat==22 || beat==35 || beat==45))
            wheel=scene==4 || (scene==5 && beat>=35) ? -1 : 1;
        pose.Step(f/60.0,scene==5 && pressed ? Motion.W|Motion.A : 0,
                  pressed ? buttons : 0,scene==5 && pressed ? "Shift" : null,wheel);
    }

    private static void Caption(Graphics g,int scene)
    {
        using(var font=new Font("Segoe UI",44,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var fmt=new StringFormat {Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center})
        using(var path=new GraphicsPath())
        using(var shade=new SolidBrush(Color.FromArgb(255,247,252)))
        using(var ink=new SolidBrush(Color.FromArgb(70,29,67)))
        {
            float w=g.MeasureString(MouseTitles[scene],font).Width+96;
            path.AddArc(480-w/2,912,88,88,90,180);
            path.AddArc(480+w/2-88,912,88,88,270,180);
            path.CloseFigure();
            g.FillPath(shade,path);
            g.DrawString(MouseTitles[scene],font,ink,new PointF(480,954),fmt);
        }
    }

    // A stand-in for the desktop in the reference. All effects here are outside the transparent pet.
    private static Bitmap Wallpaper(Rectangle bounds)
    {
        var b=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(b))
        using(var sky=new LinearGradientBrush(bounds,Color.FromArgb(26,25,48),Color.FromArgb(52,30,58),62f))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillRectangle(sky,bounds);
            float[,] lights={{410,480,580,52},{119,360,3,245},{70,359,1,180},{195,590,3,222},
                {862,148,2,212},{876,155,1,192},{842,324,4,210},{84,753,2,240},{866,701,2,212},
                {779,544,2,175},{212,903,2,185},{713,914,1,200},{251,115,2,210},{771,818,1,145},
                {719,277,2,219},{160,159,1,130},{824,510,1,170},{145,927,1,181},{863,930,2,229}};
            for(int i=0;i<lights.GetLength(0);i++)
            {
                float x=lights[i,0],y=lights[i,1],r=lights[i,2];
                int opacity=(int)lights[i,3];
                float spread=i==0?r:r*7;
                using(var path=new GraphicsPath())
                {
                    path.AddEllipse(x-spread,y-spread,spread*2,spread*2);
                    using(var glow=new PathGradientBrush(path))
                    {
                        glow.CenterColor=i==0?Color.FromArgb(opacity,249,101,171):Color.FromArgb(opacity/3,255,143,63);
                        glow.SurroundColors=new[]{Color.Transparent};
                        g.FillPath(glow,path);
                    }
                }
                if(i!=0) using(var spot=new SolidBrush(Color.FromArgb(opacity,255,208,136)))
                    g.FillEllipse(spot,x-r,y-r,2*r,2*r);
            }
        }
        return b;
    }

    [STAThread]
    public static int Main(string[] args)
    {
        const int width=960, height=1040;
        bool mouseDemo=Array.IndexOf(args,"--mouse")>=0;
        int count=mouseDemo ? 72*MouseTitles.Length : 612;
        var start=new ProcessStartInfo(args[0],
            "-v error -y -f rawvideo -pixel_format bgra -video_size 960x1040 -framerate 60 -i pipe:0 "+
            "-an -c:v libx264 -preset fast -threads 4 -crf 15 -pix_fmt yuv420p -movflags +faststart \""+args[1]+"\"");
        start.UseShellExecute=false;
        start.CreateNoWindow=true;
        start.RedirectStandardInput=true;
        var rect=new Rectangle(0,0,width,height);
        using(var encoder=Process.Start(start))
        using(var art=new Art())
        using(var control = new ModeControl(delegate{},delegate{}))
        using(var actor=new Bitmap(2*Art.Width,2*Art.Height,PixelFormat.Format32bppPArgb))
        using(var stage=new Bitmap(width,height,PixelFormat.Format32bppPArgb))
        using(var spriteGraphics=Graphics.FromImage(actor))
        using(var video=Graphics.FromImage(stage))
        using(var backdrop=Wallpaper(rect))
        {
            var pose=new Motion();
            var raw=new byte[width*height*4];
            var last=new byte[raw.Length];
            int duplicates=0;
            using(var videoStream=encoder.StandardInput.BaseStream)
            {
                for(int frame=0;frame<count;frame++)
                {
                    if(mouseDemo) MouseDemo(pose,frame);
                    else Animate(pose,frame);
                    art.Draw(spriteGraphics,pose,2);
                    spriteGraphics.Flush();
                    video.DrawImageUnscaled(backdrop,0,0);
                    video.DrawImageUnscaled(actor,80,24);
                    if(mouseDemo) Caption(video,frame/72);
                    else
                    {
                        control.SetIndicator(pose.Enabled);
                        var state=video.Save();
                        video.TranslateTransform(230,913);
                        video.ScaleTransform(2.5f,2.5f);
                        control.DrawControl(video);
                        video.Restore(state);
                    }
                    video.Flush();
                    var locked=stage.LockBits(rect,ImageLockMode.ReadOnly,stage.PixelFormat);
                    Marshal.Copy(locked.Scan0,raw,0,raw.Length);
                    stage.UnlockBits(locked);
                    bool identical=true;
                    for(int i=0;i<raw.Length;i+=4)
                        if(raw[i]!=last[i] || raw[i+1]!=last[i+1] || raw[i+2]!=last[i+2])
                        { identical=false;break; }
                    if(identical) duplicates++;
                    videoStream.Write(raw,0,raw.Length);
                    var swap=last;
                    last=raw;
                    raw=swap;
                }
            }
            encoder.WaitForExit();
            Console.WriteLine("Frames {0}, consecutive repeats {1}.",count,duplicates);
            return encoder.ExitCode;
        }
    }
}
