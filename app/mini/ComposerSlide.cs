using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace MiniLab {
    internal partial class MiniWindow {
        static readonly DependencyProperty RevealProperty=DependencyProperty.Register(
            "Reveal",typeof(double),typeof(MiniWindow),
            new PropertyMetadata(0d,(sender,args)=>((MiniWindow)sender).UpdateComposer()));
        double composerOrigin=80,editorHeight=40;

        void SlideComposer(bool open){
            var from=(double)GetValue(RevealProperty);
            double to=open?1:0;
            if(!HasMini||!IsLoaded||!SystemParameters.ClientAreaAnimation||from==to){
                BeginAnimation(RevealProperty,null);
                SetValue(RevealProperty,to);
            }else{
                // Reverse from the displayed width when Esc or a second click
                // arrives mid-transition. The input itself is always full size.
                var duration=(open?250:210)*Math.Sqrt(Math.Abs(to-from));
                var slide=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(duration)){
                    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},
                    FillBehavior=FillBehavior.Stop
                };
                BeginAnimation(RevealProperty,slide,HandoffBehavior.SnapshotAndReplace);
                SetValue(RevealProperty,to);
            }
            UpdateComposer();
        }

        void UpdateComposer(){
            var pill=El<Border>("Pill");
            var field=El<Border>("Composer");
            double t=(double)GetValue(RevealProperty);
            double center=place==null?184:place.Center;
            double start=composing?composerOrigin:pill.Width;
            double left=center-start/2;
            // The activity button can disappear while typing. Retain the
            // expanded endpoint and interpolate back to the current pill.
            double end=place==null?19:place.ComposerLeft(composerOrigin);
            Canvas.SetLeft(pill,center-pill.Width/2);
            pill.Visibility=ShowIf(HasMini&&t<1);
            pill.IsHitTestVisible=!composing;
            field.Visibility=ShowIf(HasMini&&(composing||t>0));
            field.IsHitTestVisible=composing;
            // Where there is space, the right edge stays fixed. At the left
            // screen boundary the field grows into available space instead.
            field.Width=start+(330-start)*t;
            field.Height=40+(editorHeight-40)*t;
            Canvas.SetLeft(field,left+(end-left)*t);
            field.Opacity=Math.Min(1,t*4);
            field.Child.Opacity=Math.Max(0,(t-.5)*2);
            pill.Child.Opacity=Math.Max(0,1-t*4);
        }
    }
}
