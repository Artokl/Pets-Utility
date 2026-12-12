using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Shapes;
using ShifrDesk;

namespace MiniLab {
    internal partial class MiniWindow {
        TextBlock Line(string value,bool bold){
            var line=new TextBlock{
                Text=(value??"").Replace('\r',' ').Replace('\n',' '),FontFamily=new FontFamily("Segoe UI"),
                FontSize=bold?13:12.5,FontWeight=FontWeight.FromOpenTypeWeight(bold?700:430),
                Height=bold?17:16,LineHeight=bold?17:16,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
                TextTrimming=TextTrimming.CharacterEllipsis,Foreground=ThemeBrush(bold?"MiniInk":"MiniMuted")
            };
            TextOptions.SetTextFormattingMode(line,TextFormattingMode.Display);
            return line;
        }
        // Keep the five-second clock across live changes to the status label.
        readonly System.Diagnostics.Stopwatch captionClock=new System.Diagnostics.Stopwatch();
        internal static DoubleAnimationUsingKeyFrames Sweep(){
            var motion=new DoubleAnimationUsingKeyFrames{
                Duration=TimeSpan.FromSeconds(5),RepeatBehavior=RepeatBehavior.Forever
            };
            // Half a line wide. CSS background-position percentages refer to
            // the space left over after subtracting the gradient width.
            for(int step=0;step<=48;step++)
                motion.KeyFrames.Add(new DiscreteDoubleKeyFrame(-.5+1.75*step/48,
                    KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2d*step/48))));
            return motion;
        }
        void Shimmer(TextBlock text){
            if(!SystemParameters.ClientAreaAnimation)return;
            var gradient=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(.5,.5),
                MappingMode=BrushMappingMode.Absolute,ColorInterpolationMode=ColorInterpolationMode.SRgbLinearInterpolation};
            var normal=((SolidColorBrush)text.Foreground).Color;
            bool light=MiniTheme.Pale(ThemeBrush("MiniSurface").Color);
            var dark=MiniTheme.Mix(normal,light?Colors.White:Colors.Black,(light?0x5c:0x47)/255d);
            gradient.GradientStops.Add(new GradientStop(normal,0));
            gradient.GradientStops.Add(new GradientStop(dark,.4));
            gradient.GradientStops.Add(new GradientStop(dark,.6));
            gradient.GradientStops.Add(new GradientStop(normal,1));
            text.HorizontalAlignment=HorizontalAlignment.Left;
            var motion=new TranslateTransform();
            var width=new ScaleTransform(1,1);
            var group=new TransformGroup();
            group.Children.Add(motion);group.Children.Add(width);
            gradient.Transform=group;text.Foreground=gradient;
            text.SizeChanged+=delegate{width.ScaleX=Math.Max(1,text.ActualWidth);};
            text.Loaded+=delegate{
                captionClock.Start();
                var anim=Sweep();
                anim.BeginTime=TimeSpan.FromTicks(-(captionClock.Elapsed.Ticks%anim.Duration.TimeSpan.Ticks));
                motion.BeginAnimation(TranslateTransform.XProperty,anim);
            };
            text.Unloaded+=delegate{motion.BeginAnimation(TranslateTransform.XProperty,null);};
        }
        Button IconButton(string label,string path,int size,bool filled=false){
            bool close=size==20;
            var normal=ThemeBrush(close?"MiniInk":"MiniMuted");
            var shape=new Path{Data=Geometry.Parse(path),Stroke=normal,StrokeThickness=close?2:1.35,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            if(filled){shape.Fill=shape.Stroke;shape.Stroke=null;}
            var canvas=new Canvas{Width=16,Height=16,IsHitTestVisible=false};
            canvas.Children.Add(shape);
            var b=new Button{Width=size,Height=size,Tag="CardAction",ToolTip=label,Content=canvas,Background=ThemeBrush("MiniHover"),
                VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
            System.Windows.Automation.AutomationProperties.SetName(b,label);
            b.MouseEnter+=delegate{if(filled)shape.Fill=Brushes.White;else shape.Stroke=Brushes.White;};
            b.MouseLeave+=delegate{if(filled)shape.Fill=normal;else shape.Stroke=normal;};
            return b;
        }
        void Go(Card card){
            if(demo!="")return;
            Act(()=>{
                if(card.Open!=null)Desktop.Press(card.Open);
                else Desktop.Launch(Desktop.Link(card.Id));
                return "";
            });
        }
        void Stop(Card card){
            if(demo!=""){demo="";Refresh();return;}
            if(card.Busy)Act(()=>desktop.StopTurn(card,h.CodexHome()));
        }
        FrameworkElement MakeCard(Card c,int index){
            bool replying=c==replyCard;
            var row=new Grid{Width=330,Height=replying?102:56,Margin=new Thickness(0,0,0,8)};
            var panel=new Border{CornerRadius=new CornerRadius(28),Background=ThemeBrush("MiniCard"),
                BorderBrush=ThemeBrush("MiniEdge"),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
            var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Height=33};
            var title=new DockPanel();
            bool active=c.Busy&&!c.Failed&&!c.Waiting;
            if(!active)title.Children.Add(StatusIcon(c));
            title.Children.Add(Line(c.Title,true));stack.Children.Add(title);
            var detail=Line(c.Detail,false);
            if(active)Shimmer(detail);
            stack.Children.Add(detail);
            panel.Child=stack;row.Children.Add(panel);
            Func<Card> latest=()=>index<visible.Count&&visible[index].Key==c.Key&&visible[index].Turn==c.Turn?visible[index]:null;
            panel.MouseLeftButtonUp+=delegate{var current=latest();if(current!=null)Go(current);};

            var close=IconButton("Закрыть", "M 5,5 L 11,11 M 11,5 L 5,11",20);
            close.HorizontalAlignment=HorizontalAlignment.Left;close.VerticalAlignment=VerticalAlignment.Top;
            close.Margin=new Thickness(0,-4,0,0);close.Background=ThemeBrush("MiniSurface");
            close.Click+=delegate{if(replying){if(busy)return;CloseReply();}dismissed.Add(c.NoticeKey);Refresh();};
            row.Children.Add(close);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,12,16,0)};
            var reply=IconButton("Ответить на «"+c.Title+"»","M 13.5,3.8 V 6.5 Q 13.5,8.5 11.5,8.5 H 2.8 M 6,5.3 L 2.8,8.5 L 6,11.7",32);
            reply.Click+=delegate{var current=latest();if(current!=null)ToggleReply(current);};
            actions.Children.Add(reply);
            if(active){
                var stop=IconButton("Остановить","M 3,1.5 H 13 Q 14.5,1.5 14.5,3 V 13 Q 14.5,14.5 13,14.5 H 3 Q 1.5,14.5 1.5,13 V 3 Q 1.5,1.5 3,1.5 Z",32,true);
                if(actions.Children.Count>0)stop.Margin=new Thickness(8,0,0,0);
                stop.Click+=delegate{var current=latest();if(current!=null)Stop(current);};
                actions.Children.Add(stop);
            }
            row.Children.Add(actions);
            Action<bool> hover=on=>{
                on=on||replying;
                close.Visibility=actions.Visibility=ShowIf(on);
                stack.Margin=new Thickness(15,10,on?(actions.Children.Count==2?94:54):15,0);
            };
            row.MouseEnter+=delegate{hover(true);};row.MouseLeave+=delegate{hover(false);};
            hover(row.IsMouseOver||smoke&&PreviewHover);
            return row;
        }
        internal bool PreviewHover {get;set;}
    }
}
