using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace MiniLab {
    internal class Display {
        public string Id,Name;
        public Rect Work;
        public double DpiScale;
        public bool Primary;
        public string Caption {get{return Name+"  ·  "+Work.Width+" × "+Work.Height+"  ·  "+Math.Round(DpiScale*100)+" %";}}
        public double Distance(Point p){
            double x=Math.Max(0,Math.Max(Work.Left-p.X,p.X-Work.Right));
            double y=Math.Max(0,Math.Max(Work.Top-p.Y,p.Y-Work.Bottom));
            return x*x+y*y;
        }
    }

    internal static class Displays {
        [StructLayout(LayoutKind.Sequential)] struct Box {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Info{
            public int Size;public Box Full,Work;public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Device{
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Label;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
        }
        delegate bool Visitor(IntPtr screen,IntPtr dc,IntPtr rect,IntPtr data);
        [DllImport("user32.dll")]static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,Visitor visitor,IntPtr data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr screen,ref Info info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplayDevices(string name,uint index,ref Device info,uint flags);
        [DllImport("Shcore.dll")]static extern int GetDpiForMonitor(IntPtr m,int mode,out uint dx,out uint dy);

        public static Display[] Read(){
            var result=new List<Display>();
            bool ok=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,(m,dc,rect,p)=>{
                var info=new Info{Size=Marshal.SizeOf(typeof(Info))};
                if(!GetMonitorInfo(m,ref info))return false;
                var b=info.Work;
                if(b.R<=b.L||b.B<=b.T)return false;
                var device=new Device{Size=Marshal.SizeOf(typeof(Device))};
                bool identified=EnumDisplayDevices(info.Name,0,ref device,1)&&!String.IsNullOrEmpty(device.Id);
                uint x,y;
                double scale=GetDpiForMonitor(m,0,out x,out y)==0&&x>0?x/96d:1;
                result.Add(new Display{Id=identified?device.Id:info.Name,Name=info.Name.Replace(@"\\.\DISPLAY","Экран "),
                    Primary=(info.Flags&1)!=0,Work=new Rect(b.L,b.T,b.R-b.L,b.B-b.T),DpiScale=scale});
                return true;
            },IntPtr.Zero);
            return ok?result.OrderBy(d=>d.Id).ToArray():new Display[0];
        }
        public static bool Same(Display[] a,Display[] b){
            return a.Length==b.Length&&a.Zip(b,(l,r)=>l.Id==r.Id&&l.Work==r.Work&&l.Primary==r.Primary&&l.DpiScale==r.DpiScale).All(x=>x);
        }
        public static Display At(Display[] screens,Point pt){
            return screens.FirstOrDefault(d=>pt.X>=d.Work.Left&&pt.X<d.Work.Right&&pt.Y>=d.Work.Top&&pt.Y<d.Work.Bottom)
                ??screens.OrderBy(d=>d.Distance(pt)).ThenByDescending(d=>d.Primary).FirstOrDefault();
        }
        public static void Remember(Options opt,Display screen,Point pt){
            opt.X=pt.X;opt.Y=pt.Y;
            if(screen==null)return;
            opt.DisplayId=screen.Id;
            opt.OffsetX=pt.X-screen.Work.Left;
            opt.OffsetY=pt.Y-screen.Work.Top;
        }
        public static Point? Recover(Options opt,Display[] screens,bool reset){
            if(screens.Length==0)return null;
            var old=screens.FirstOrDefault(s=>s.Id==opt.DisplayId);
            var primary=screens.FirstOrDefault(s=>s.Primary)??screens[0];
            if(reset||old==null&&opt.X==0&&opt.Y==0)
                return new Point(primary.Work.Right-244*primary.DpiScale,primary.Work.Bottom-306*primary.DpiScale);
            if(old==null){
                // If the monitor was unplugged, keep a safe inset on the nearest live one.
                var point=new Point(opt.X,opt.Y);
                var target=At(screens,point);
                if(!String.IsNullOrEmpty(opt.DisplayId)&&!target.Work.Contains(point))
                    return new Point(target.Work.Right-190*target.DpiScale,target.Work.Bottom-220*target.DpiScale);
                return point;
            }
            return new Point(old.Work.Left+Math.Max(0,Math.Min(old.Work.Width-1,opt.OffsetX)),
                             old.Work.Top+Math.Max(0,Math.Min(old.Work.Height-1,opt.OffsetY)));
        }
    }
}
