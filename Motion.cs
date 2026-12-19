using System;

namespace BongoKafka
{
    // Closed form of the damped response. Time is measured from the monotonic clock.
    internal sealed class Spring
    {
        internal double Value;
        private double velocity;

        internal Spring(double start) { Value = start; }

        internal void Follow(double target, double frequency, double seconds)
        {
            double offset = Value - target;
            double impulse = velocity + frequency * offset;
            double decay = Math.Exp(-frequency * seconds);
            Value = target + (offset + impulse * seconds) * decay;
            velocity = (velocity - frequency * impulse * seconds) * decay;
        }
    }

    internal sealed class Motion
    {
        internal const int W = 1, A = 2, S = 4, D = 8;
        internal const int LeftMouse = 1, RightMouse = 2, MiddleMouse = 4;
        // Kafka faces the viewer. Keep the input bits physical and mirror only
        // where the glove and the corresponding button appear on screen.
        internal const int ScreenLeft = RightMouse, ScreenRight = LeftMouse;
        internal int ScrollDirection;
        internal double ScrollAge, ScrollRemaining;
        private double scrollStart, scrollUntil;
        internal readonly Spring WheelNudge = new Spring(0);
        internal readonly Spring MouseDip = new Spring(0);
        internal readonly Spring MouseRoll = new Spring(0);
        internal int MouseButtons;
        internal string Bubble;
        internal double BubbleAge;
        private double bubbleStart, bubbleUntil, leftUntil, rightUntil, middleUntil;
        internal static readonly int[] KeyX = { 273, 218, 273, 328 };
        internal static readonly int[] KeyY = { 288, 330, 330, 330 };
        internal readonly Spring HandX = new Spring(318);
        internal readonly Spring HandY = new Spring(298);
        internal readonly Spring WristAngle = new Spring(-8);
        internal readonly Spring Reach = new Spring(0);
        internal readonly Spring Elbow = new Spring(9);
        private readonly Spring arc = new Spring(0);
        private readonly Spring impact = new Spring(0);
        internal readonly Spring Lean = new Spring(0);
        internal readonly Spring Smile = new Spring(0);
        internal readonly Spring[] Depth = { new Spring(0), new Spring(0), new Spring(0), new Spring(0) };
        internal bool Enabled;
        internal int Down;
        internal double Clock;
        internal double Lift;
        internal double Press;
        internal double Blink;
        private int target;
        private double previous;
        private double reachStart = -1;
        private double travelHeight;
        private double pressStart = -1;
        private double nextBlink = 1.67;
        private int blinkCount;
        private static readonly double[] BlinkGaps = { 3.41, 0.34, 4.76, 2.92, 4.3 };

        private static int FirstHeld(int mask)
        {
            return mask & -mask;
        }

        internal void SetMode(bool enabled)
        {
            Enabled = enabled;
            ClearBubble();
            MouseButtons = 0;
            leftUntil = rightUntil = middleUntil = -1;
            ScrollDirection=0;
            scrollUntil=ScrollAge=ScrollRemaining=0;
            WheelNudge.Follow(0,100,1);
            MouseDip.Follow(0,100,1);
            MouseRoll.Follow(0,100,1);
            Down = 0;
            target = 0;
            pressStart = -1;
            reachStart = -1;
            foreach (var key in Depth) key.Follow(0, 100, 1);
        }

        internal void ClearBubble()
        {
            Bubble = null;
            bubbleUntil = -1;
        }

        // A short tap gets enough screen time to read. Only the visible label
        // exists, and a new one replaces it even while the bubble is animating.
        private void Feedback(double time,double dt,int buttons,string label,int scroll)
        {
            if (Enabled && !String.IsNullOrEmpty(label))
            {
                if(label != Bubble) bubbleStart=time;
                Bubble=label;
                bubbleUntil=Math.Max(bubbleStart+.245,time+.065);
            }
            if(!Enabled || time>=bubbleUntil) ClearBubble();
            BubbleAge=time-bubbleStart;

            if (Enabled && (buttons & LeftMouse)!=0) leftUntil=time+.082;
            if (Enabled && (buttons & RightMouse)!=0) rightUntil=time+.082;
            if (Enabled && (buttons & MiddleMouse)!=0) middleUntil=time+.082;
            MouseButtons=Enabled ? ((time<leftUntil ? LeftMouse : 0) |
                (time<rightUntil ? RightMouse : 0) | (time<middleUntil ? MiddleMouse : 0)) : 0;
            bool pressed=MouseButtons!=0;
            MouseDip.Follow(pressed ? 1 : 0,pressed ? 80 : 38,dt);
            MouseRoll.Follow(((MouseButtons&ScreenRight)!=0 ? 1 : 0)-
                             ((MouseButtons&ScreenLeft)!=0 ? 1 : 0),62,dt);

            if(Enabled && scroll!=0)
            {
                if(ScrollDirection!=scroll || time>=scrollUntil) scrollStart=time;
                ScrollDirection=scroll;
                scrollUntil=time+.32;
            }
            if(!Enabled || time>=scrollUntil) ScrollDirection=0;
            ScrollAge=ScrollDirection==0 ? 0 : time-scrollStart;
            ScrollRemaining=Math.Max(0,scrollUntil-time);
            // Roll away from Kafka on scroll up and back toward her on scroll down.
            WheelNudge.Follow(ScrollRemaining>.21 ? ScrollDirection : 0,35,dt);
        }

        internal void Step(double time, int held, int buttons=0, string label=null, int scroll=0)
        {
            double dt = Math.Min(0.1, Math.Max(0, time - previous));
            Clock = previous = time;
            if (!Enabled) held = 0;
            Feedback(time,dt,buttons,label,scroll);
            int fresh = held & ~Down;
            int next = (fresh != 0) ? FirstHeld(fresh) :
                ((target & held) != 0 ? target : FirstHeld(held));
            if (next != target)
            {
                // Lift across the pad and relax the return stroke.
                travelHeight = next == 0 ? 5 : 8;
                reachStart = time;
                if (next != 0) pressStart = time;
                target = next;
            }
            Down = held;
            double travel = Math.Min(1,(time-reachStart) / .108);
            arc.Follow(Math.Sin(Math.PI*travel)*travelHeight,98,dt);
            Lift = arc.Value;
            double age = time-pressStart;
            impact.Follow(age*18*Math.Exp(1-age*18),65,dt);
            Press = impact.Value;
            double x = 318 + 1.8 * Math.Sin(time * 1.76);
            double y = 298 + 2.1 * Math.Cos(time * 2.6);
            double angle = -8 + 2*Math.Sin(time*1.9-.6);
            double elbow = 9 + 1.4*Math.Sin(time*2.36-.8);
            for (int i = 0; i < 4; ++i)
            {
                bool active = (Down & (1 << i)) != 0;
                Depth[i].Follow(active ? 1 : 0, active ? 116 : 60, dt);
                if (target == (1 << i))
                {
                    x = KeyX[i] + (i == 2 ? -10 : i == 3 ? 7 : 0);
                    angle = i == 0 ? 14 : i == 1 ? 11 : i == 2 ? -41 : -11;
                    elbow = i == 0 ? 5 : i == 1 ? -4 : i == 2 ? -12 : 10;
                    y = KeyY[i] - (i == 2 ? 7 : 9) + 3.8 * Depth[i].Value;
                }
            }
            // The key lights immediately. The glove leads the cuff, then the
            // shoulders take the weight as the torso eases into the reach.
            HandX.Follow(x, target == 0 ? 32 : 48, dt);
            HandY.Follow(y, target == 0 ? 35 : 52, dt);
            WristAngle.Follow(angle,39,dt);
            Elbow.Follow(elbow,30,dt);
            Reach.Follow((target & (A|S|D)) != 0 ? 1 : 0,25,dt);
            Lean.Follow(target == 0 ? 0 : (x - 263) / 72.0, 19, dt);
            Smile.Follow(held==0 && MouseButtons==0 && ScrollDirection==0 && Bubble==null ? 0 : 1,24,dt);
            if (time - nextBlink > 0.21)
            {
                nextBlink += BlinkGaps[blinkCount++ % BlinkGaps.Length];
                if (nextBlink < time) nextBlink = time + 1.4;
            }
            double phase = time - nextBlink;
            double close = phase < 0 ? 0 : Math.Min(1,Math.Min(phase / .075, (.21 - phase) / .106));
            close = Math.Max(0, close);
            Blink = close * close * (3 - 2 * close);
        }
    }
}
