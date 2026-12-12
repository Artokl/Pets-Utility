using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;

namespace MiniLab {
    internal static class MiniAccent {
        public const string Default="#EE7C37";
        [DllImport("user32.dll")]static extern bool ScreenToClient(IntPtr w,ref Placement.XY point);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr w,IntPtr dc);
        [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);

        // Mini is click-through outside pointer hover. Hit testing by cursor
        // therefore returns the app behind it. Check the actual bell instead.
        public static string FromCounter(IntPtr w,Rect bounds){
            if(!IsWindowVisible(w)||bounds.IsEmpty || bounds.Width<14 || bounds.Width>54 || Math.Abs(bounds.Width-bounds.Height)>1)return null;
            var origin=new Placement.XY(bounds.TopLeft);
            var client=origin;
            if(ScreenToClient(w,ref client)){
                string color=Rim(w,client,bounds.Width/18);
                if(color!=null)return color;
            }
            return Rim(IntPtr.Zero,origin,bounds.Width/18);
        }
        static string Rim(IntPtr surface,Placement.XY origin,double s){
            var dc=GetDC(surface);
            if(dc==IntPtr.Zero)return null;
            try{
                Func<double,double,uint> sample=(x,y)=>GetPixel(dc,origin.X+(int)Math.Floor(x*s),origin.Y+(int)Math.Floor(y*s));
                uint background=sample(1,1);
                if(background==0xffffffff || background!=sample(9,10) || background!=sample(16,16))return null;
                bool bell=false;
                foreach(double dy in new[]{12.5,13,13.5,14}){
                    uint edge=sample(9,dy);
                    if(edge!=0xffffffff&&Math.Abs((int)(background&255)-(int)(edge&255))>90)bell=true;
                }
                if(!bell)return null;
                var samples=new System.Collections.Generic.List<uint>();
                foreach(double x in new[]{12.5,13.5,18.5})
                foreach(double y in new[]{.5,1.5,2.5,3.5}){
                    uint c=sample(x,y);
                    if(c==0xffffffff || c==background || c==0xFFFFFF)continue;
                    samples.Add(c);
                }
                foreach(var c in samples)if(samples.FindAll(x=>x==c).Count>=4)
                    return String.Format("#{0:X2}{1:X2}{2:X2}",c&255,(c>>8)&255,(c>>16)&255);
            }finally{ReleaseDC(surface,dc);}
            return null;
        }
        public static bool Valid(string color){return color!=null&&Regex.IsMatch(color,@"^#[0-9A-Fa-f]{6}$");}

    }
}
