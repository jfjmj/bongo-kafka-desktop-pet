using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace BongoKafka
{
    // Move upper and lower lids toward their matching landmarks on the happy blink plate.
    internal static class Eyelids
    {
        private static float Ramp(float value)
        {
            float x = Math.Max(0, Math.Min(1, value));
            return x*x*(3-2*x);
        }

        // Top edges sampled along each lash, measured outward from the bridge.
        // Only compress the eye under the moving lid. The hairline stays fixed.
        private static readonly int[] Range = {29,37,46,55,67,79,91,103,115,128,140,150,157,165,173,179};
        private static readonly int[] Raised = {305,295,281,274,268,265,264,265,268,274,282,291,296,297,295,292};
        private static readonly int[] Lowered = {355,349,331,324,316,313,312,313,317,325,332,329,328,328,328,328};

        private static float Edge(int d, int[] landmarks)
        {
            if(d<=Range[0]) return landmarks[0];
            for(int j=1;j<Range.Length;j++)
                if(d<=Range[j]) return landmarks[j-1]+(float)(d-Range[j-1])/
                    (Range[j]-Range[j-1])*(landmarks[j]-landmarks[j-1]);
            return landmarks[landmarks.Length-1];
        }

        private static byte[] Read(Bitmap b, Rectangle region)
        {
            BitmapData data=b.LockBits(region,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            byte[] buffer=new byte[data.Stride*region.Height];
            Marshal.Copy(data.Scan0,buffer,0,buffer.Length);
            b.UnlockBits(data);
            return buffer;
        }

        public static Bitmap[] Prepare(Bitmap open, Bitmap closed)
        {
            var rect=new Rectangle(0,0,open.Width,open.Height);
            var a=Read(open,rect);
            var b=Read(closed,rect);
            var output=new Bitmap[13];
            output[0]=open;
            int stride=open.Width*4;
            for(int i=1;i<output.Length;i++)
            {
                var pixels = (byte[])a.Clone();
                float phase=i/(float)(output.Length-1);
                float mix=Ramp((phase-.62f)/.24f);
                for(int x=105;x<494;x++)
                {
                    int distance=Math.Abs(x-299);
                    float influence=Ramp((distance-24)/10f)*Ramp((193-distance)/14f);
                    float start=Edge(distance,Raised), end=Edge(distance,Lowered);
                    float upper=start+(end-start)*phase;
                    for(int y=234;y<372;y++)
                    {
                        int dst=stride*y+x*4;
                        float exposed=Ramp((upper-y+1)/3)*Ramp(phase*6);
                        float alpha=Math.Max(exposed,mix)*Ramp((y-234)/14f)*Ramp((372-y)/7f);
                        float sourceY=y;
                        if(y>=upper-2 && y<365)
                            sourceY=start+(y-upper)*(365-start)/(365-upper);
                        int row=(int)sourceY;
                        float part=sourceY-row;
                        int src=stride*row+x*4;
                        for(int c=0;c<4;c++)
                        {
                            float eye=a[src+c]+(a[src+stride+c]-a[src+c])*part;
                            float lid=eye+(b[dst+c]-eye)*alpha;
                            pixels[dst+c]=(byte)(a[dst+c]+(lid-a[dst+c])*influence+.5f);
                        }
                    }
                }
                Bitmap texture=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppPArgb);
                var data=texture.LockBits(rect,ImageLockMode.WriteOnly,texture.PixelFormat);
                Marshal.Copy(pixels,0,data.Scan0,pixels.Length);
                texture.UnlockBits(data);
                output[i]=texture;
            }
            return output;
        }
    }
}
