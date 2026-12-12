using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace MiniLab {
    // All coordinates outside the WPF canvas are physical pixels. The single
    // anchor is the centre of the controls, never a corner of the activity list.
    internal class Placement {
        [StructLayout(LayoutKind.Sequential)] internal struct XY {
            public int X,Y;
            public XY(Point p){X=(int)Math.Round(p.X);Y=(int)Math.Round(p.Y);}
            public Point Point {get{return new Point(X,Y);}}
        }
        [StructLayout(LayoutKind.Sequential)] struct Box {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)] struct Monitor {public int Size;public Box Bounds,Work;public uint Flags;}
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(XY point,uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr handle,ref Monitor m);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Box box);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr order,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out XY p);
        [DllImport("Shcore.dll")] static extern int GetDpiForMonitor(IntPtr m,int mode,out uint dx,out uint dy);
        public static Point Cursor(){XY p;GetPhysicalCursorPos(out p);return p.Point;}
        public static Rect Screen(Point p,out double scale){
            IntPtr monitor=MonitorFromPoint(new XY(p),2);
            var info=new Monitor{Size=Marshal.SizeOf(typeof(Monitor))};
            if(!GetMonitorInfo(monitor,ref info)||info.Work.R<=info.Work.L||info.Work.B<=info.Work.T){scale=1;return Rect.Empty;}
            var b=info.Work;
            uint x,y;
            scale=GetDpiForMonitor(monitor,0,out x,out y)==0&&x>0?x/96d:1;
            return new Rect(b.L,b.T,b.R-b.L,b.B-b.T);
        }
        static double Clamp(double x,double min,double max){return Math.Max(min,Math.Min(x,max));}
        public Point Anchor;
        // Keep enough transparent space for a 330 DIP field ending at the
        // right of an 80 DIP pill, without shifting the centred activity card.
        public const int FrameWidth=368+125;
        public double Scale, Center, CardLeft, CardY, Axis, PetWidth, PetHeight,RequestedSize;
        public double ComposerLeft(double pillWidth){
            return Math.Max(19,Center+pillWidth/2-330);
        }
        public bool Above;
        public int Rows;
        public const int ReplyExtra=46;
        public static Placement Plan(Point origin,Rect work,double scale,int count,bool compose,double extra=0,double size=120,bool replying=false){
            var p=new Placement{Scale=scale,RequestedSize=size};
            p.PetWidth=Math.Min(size,Math.Max(64,(work.Height/scale-extra-192)*192/208));
            p.PetHeight=p.PetWidth*208/192;
            p.Axis=352+Math.Max(0,Math.Ceiling(p.PetHeight)-130);
            double side=Math.Max(68,p.PetWidth/2+8);
            double x=Clamp(origin.X,work.Left+side*scale,work.Right-side*scale);
            double y=Clamp(origin.Y,work.Top+(p.PetHeight+30)*scale,work.Bottom-(28+extra)*scale);
            int expanded=replying?ReplyExtra:0;
            if(replying){
                double lastBelow=work.Bottom-(32+64+expanded)*scale;
                double firstAbove=work.Top+(p.PetHeight+28+64+expanded)*scale;
                if(y>lastBelow&&y<firstAbove)
                    y=y-lastBelow<firstAbove-y?lastBelow:firstAbove;
            }
            p.Anchor=new Point(Math.Round(x),Math.Round(y));
            double panelLeft=Clamp(p.Anchor.X-165*scale,work.Left+7*scale,work.Right-337*scale);
            double contentLeft=Math.Max(work.Left+7*scale,panelLeft-125*scale);
            p.CardLeft=19+(panelLeft-contentLeft)/scale;
            p.Center=19+(p.Anchor.X-contentLeft)/scale;
            double below=(work.Bottom-p.Anchor.Y)/scale-(32+extra);
            double above=(p.Anchor.Y-work.Top)/scale-p.PetHeight-28;
            p.Rows=Math.Max(1,Math.Min(Math.Min(replying?2:3,count),(int)((Math.Max(above,below)-expanded)/64)));
            double height=p.Rows*64+expanded;
            p.Above=below<height && above>=height;
            p.CardY=p.Axis+(p.Above?-p.PetHeight-28-height:32+extra);
            return p;
        }
        public bool Aligned(IntPtr handle){
            Box b;
            return GetWindowRect(handle,out b)&&Math.Abs(b.L+Center*Scale-Anchor.X)<2&&Math.Abs(b.T+Axis*Scale-Anchor.Y)<2
                &&Math.Abs(b.R-b.L-FrameWidth*Scale)<2&&Math.Abs(b.B-b.T-(Axis+248)*Scale)<2;
        }
        public void Move(IntPtr handle){
            SetWindowPos(handle,IntPtr.Zero,(int)Math.Round(Anchor.X-Center*Scale),(int)Math.Round(Anchor.Y-Axis*Scale),
                (int)Math.Round(FrameWidth*Scale),(int)Math.Round((Axis+248)*Scale),0x214);
        }
    }
}
