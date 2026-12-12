using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using ShifrDesk;
using Forms=System.Windows.Forms;

namespace MiniLab {
    public class Options {
        public double X,Y;
        public bool Expanded=true, MiniEnabled=true;
        public string DisplayId;
        public double OffsetX,OffsetY;
        public string Pet;
    }
    internal partial class MiniWindow:Window {
#if MINI_LAB
        internal const string ProductName="Mini Lab",TrayLabel="Mini Lab · тестовая версия",PanelLabel="Панель Pets Utility · бета",ExitLabel="Закрыть Mini Lab";
#else
        internal const string ProductName="Pets Utility",TrayLabel="Pets Utility · питомцы",PanelLabel="Панель Pets Utility",ExitLabel="Выход";
#endif
        internal Forms.NotifyIcon Tray {get{return tray;}}
        internal readonly Canvas Root;
        readonly Host h;
        readonly Desktop desktop;
        readonly Activity activity;
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly AnimationPlayback playback=new AnimationPlayback();
        readonly DragDirection direction=new DragDirection();
        readonly Image pet;
        readonly StackPanel cards;
        readonly TextBox draft;
        readonly Forms.NotifyIcon tray;
        readonly string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"position.json");
        internal Options Opt=new Options();
        internal Activity.View local=new Activity.View();
        internal Snapshot remote=new Snapshot();
        readonly HashSet<string> dismissed=new HashSet<string>();
        List<Card> visible=new List<Card>();
        string rendered="", phase="", gesture="", demo="";
        DateTime until,toastUntil,demoUntil,lastMoved,nextLocal,nextDesktop;
        Point lastCursor,pressed;
        Vector grip;
        Placement place;
        IntPtr hwnd;
        bool composing,dragging,moved,reading,scanning,busy,closed,smoke;
        string cli;
        bool menuOpen;
        readonly ScaleTransform scale=new ScaleTransform();
        readonly RotateTransform rotate=new RotateTransform();
        readonly TranslateTransform offset=new TranslateTransform();
        T El<T>(string name) where T:FrameworkElement {return (T)Root.FindName(name);}
        Button Btn(string name){return El<Button>(name);}
        static Visibility ShowIf(bool value){return value?Visibility.Visible:Visibility.Collapsed;}
        public MiniWindow(Host host,bool test){
            h=host;smoke=test;
            h.Mini=this;
#if MINI_LAB
            h.Config.AutoCheckUpdates=false;h.ShowWhatsNew=false;
#endif
            if(!test && File.Exists(file))try{Opt=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(file))??new Options();}catch{}
#if MINI_LAB
            if(Opt.Pet!=null && h.Library.Find(Opt.Pet)!=null)Choose(Opt.Pet);
#else
            if(!test&&!File.Exists(file)&&h.Config.Left!=-10000&&h.Config.Top!=-10000){
                Opt.X=h.Config.Left+h.Config.Size/2;
                Opt.Y=h.Config.Top+h.Config.Size*208/192+20;
            }
#endif
            desktop=new Desktop(h.Config.NativeWindowHandle);
            activity=new Activity(h.CodexHome());
            Title=ProductName;
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Background=Brushes.Transparent; Topmost=true;
            ShowInTaskbar=false; ShowActivated=false;
            Width=Placement.FrameWidth;Height=600;Left=Top=0;FontFamily=new FontFamily("Segoe UI");
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Mini.xaml"))
                Content=Root=(Canvas)XamlReader.Load(stream);
            Root.Width=Width;
            pet=El<Image>("Pet");cards=El<StackPanel>("Cards");draft=El<TextBox>("Draft");
            var transforms=new TransformGroup();
            transforms.Children.Add(scale);transforms.Children.Add(rotate);transforms.Children.Add(offset);
            pet.RenderTransform=transforms;
            pet.MouseEnter+=delegate{if(!dragging&&local.Phase=="idle"&&h.Config.HoverJump)Gesture("hover",800);};
            foreach(var surface in new FrameworkElement[]{pet,El<Border>("Pill")}){
                surface.MouseLeftButtonDown+=BeginDrag;
                surface.MouseLeftButtonUp+=EndDrag;
                surface.LostMouseCapture+=delegate{if(dragging){dragging=false;timer.Interval=TimeSpan.FromMilliseconds(33);Save();}};
            }
            Btn("Write").Click+=delegate{Compose(true);};
            Btn("Activity").Click+=delegate{
                if(busy)return;
                CloseReply();
                Opt.Expanded=visible.Count==0||!Opt.Expanded;dismissed.Clear();Refresh();Save();
                if(visible.Count==0)Notify("Пока нет активности. Открой локальный чат в Codex.");
            };
            Btn("Voice").Click+=delegate{ToggleVoice();};
            Btn("Submit").Click+=delegate{Submit();};
            Btn("ReplySend").Click+=delegate{SendReply();};
            ReplyText.TextChanged+=delegate{ReplyChanged();};
            Btn("Mode").Click+=delegate{ContextActions();};
            draft.TextChanged+=delegate{
                Mode();
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(ResizeComposer));
            };
            Deactivated+=delegate{if(composing&&!menuOpen&&!busy)Compose(false);};
            PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape){
                    if(replyCard!=null){if(!busy){CloseReply();Refresh();}}
                    else if(composing)Compose(false);
                    else{Opt.Expanded=false;Refresh();Save();}
                    e.Handled=true;
                }else if(replyCard!=null&&ReplyText.IsKeyboardFocusWithin&&e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){
                    e.Handled=true;if(!e.IsRepeat)SendReply();
                }else if(composing&&draft.IsKeyboardFocusWithin&&e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){
                    e.Handled=true;Submit();
                }
            };
            Root.ContextMenu=Menu();
            Gesture("greeting",h.Config.Welcome?2400:0);
            DpiChanged+=delegate{
                // WPF applies its own suggested bounds during WM_DPICHANGED.
                // Restore the latest pointer anchor after that layout, before paint.
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                    if(!closed&&!recovering&&place!=null&&hwnd!=IntPtr.Zero)place.Move(hwnd);
                }));
            };
            Loaded+=delegate{
                hwnd=new WindowInteropHelper(this).Handle;
                if(test||source!=null)return;
                Watch();Restore(false);Refresh();
                timer.Interval=TimeSpan.FromMilliseconds(33);timer.Tick+=delegate{Tick();};timer.Start();
            };
            if(test)return;
            var icon=new System.Drawing.Icon(h.TrayIconPath,Forms.SystemInformation.SmallIconSize);
            tray=new Forms.NotifyIcon{Icon=icon,Text=TrayLabel,Visible=true};
            tray.DoubleClick+=delegate{OpenPanel();};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add(PanelLabel,null,delegate{OpenPanel();});
            menu.Items.Add("Показать / скрыть питомца",null,delegate{h.TogglePet();});
            menu.Items.Add("Автоматический режим",null,delegate{h.ResumeAuto();});
            menu.Items.Add("Вернуть на экран",null,delegate{Restore(true);});
            menu.Items.Add(ExitLabel,null,delegate{h.Exit();});
            tray.ContextMenuStrip=menu;
            Closed+=delegate{
                closed=true;h.Exiting=true;timer.Stop();Unwatch();StopOwnVoice();Save();tray.Visible=false;tray.Dispose();icon.Dispose();menu.Dispose();
                h.FlushMini();if(h.Panel!=null)h.Panel.Close();
                if(!reading)activity.Dispose();h.Reader.Dispose();
#if !MINI_LAB
                if(Application.Current!=null)Application.Current.Shutdown();
#endif
            };
        }
        void Choose(string id){
            var entry=h.Library.Find(id);
            if(entry==null)return;
            if(h.Config.SelectedPetId!=id)h.SelectPet(entry);
            Opt.Pet=id;Gesture("greeting",2400);
        }
        ContextMenu Menu(){
            var menu=new ContextMenu{FontFamily=FontFamily,FontSize=13};
            var heading=new MenuItem{Header=PanelLabel};
            heading.Click+=delegate{OpenPanel();};
            menu.Items.Add(heading);
            var pets=new MenuItem{Header="Питомец"};
            foreach(var entry in h.Library.Entries){
                string id=entry.Id;
                var item=new MenuItem{Header=entry.Name,IsChecked=id==h.Config.SelectedPetId};
                item.Click+=delegate{Choose(id);Save();foreach(MenuItem p in pets.Items)p.IsChecked=p==item;};
                pets.Items.Add(item);
            }
            menu.Items.Add(pets);
            menu.Opened+=delegate{
                foreach(MenuItem item in pets.Items)item.IsChecked=(string)item.Header==h.Config.PetName;
            };
            var demoMenu=new MenuItem{Header="Проверить реакцию"};
            foreach(string name in new[]{"Работа","Думаю","Нужен ответ","Готово","Ошибка","Вернуть живой режим"}){
                string key=new Dictionary<string,string>{{"Работа","working"},{"Думаю","thinking"},{"Нужен ответ","waiting"},{"Готово","ready"},{"Ошибка","failed"},{"Вернуть живой режим",""}}[name];
                var item=new MenuItem{Header=name};
                item.Click+=delegate{
                    if(busy)return;
                    CloseReply();demo=key;demoUntil=DateTime.UtcNow.AddSeconds(7);gesture="";Opt.Expanded=true;
                    Compose(false);Refresh();
                };
                demoMenu.Items.Add(item);
            }
            menu.Items.Add(demoMenu);
            var reset=new MenuItem{Header="Вернуть на основной экран"};
            reset.Click+=delegate{Restore(true);};menu.Items.Add(reset);
            menu.Items.Add(new Separator());
            var exit=new MenuItem{Header=ExitLabel};exit.Click+=delegate{h.Exit();};menu.Items.Add(exit);
            return menu;
        }
        void Save(){
            if(smoke||place==null)return;
            if(!recovering)Displays.Remember(Opt,Displays.At(screens,place.Anchor),place.Anchor);
            Opt.Pet=h.Config.SelectedPetId;
            try{PetLibrary.AtomicJson(file,new JavaScriptSerializer().Serialize(Opt));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal void Restore(bool reset){
            Recover(Displays.Read(),reset);
        }
        internal void Position(Point wanted,Point monitorPoint,bool force=false){
            var old=place;
            double s;Rect work=Placement.Screen(monitorPoint,out s);
            if(work.IsEmpty){SchedulePlacement();return;}
            double extra=composing?editorHeight-40:0;
            bool replying=replyCard!=null&&cards.Visibility==Visibility.Visible;
            place=Placement.Plan(wanted,work,s,DateTime.UtcNow<toastUntil?1:visible.Count,composing,extra,h.Config.Size,replying);
            var display=Displays.At(screens,place.Anchor);
            if(display!=null)ScreenText=display.Caption;
            Height=Root.Height=place.Axis+248;
            pet.Width=place.PetWidth;pet.Height=place.PetHeight;
            Canvas.SetLeft(pet,place.Center-place.PetWidth/2);
            Canvas.SetTop(pet,place.Axis-20-place.PetHeight);
            var pill=El<Border>("Pill");Canvas.SetLeft(pill,place.Center-pill.Width/2);
            Canvas.SetTop(pill,place.Axis-20);Canvas.SetTop(El<Border>("Composer"),place.Axis-20);
            Canvas.SetTop(cards,place.CardY);Canvas.SetLeft(cards,place.CardLeft);
            Canvas.SetTop(El<Border>("Toast"),place.CardY);Canvas.SetLeft(El<Border>("Toast"),place.CardLeft);
            UpdateComposer();
            cards.Height=place.Rows*64+(replying?Placement.ReplyExtra:0);
            LayoutReply();
            cards.Clip=new RectangleGeometry(new Rect(-10,-10,350,cards.Height+10));
            if(hwnd!=IntPtr.Zero && (force||old==null||old.Anchor!=place.Anchor||old.Center!=place.Center||old.Scale!=place.Scale||old.Axis!=place.Axis||smoke))place.Move(hwnd);
        }
        void BeginDrag(object sender,MouseButtonEventArgs e){
            if(place==null||composing||busy)return;
            pressed=Placement.Cursor();grip=(pressed-place.Anchor)/place.Scale;
            dragging=true;moved=false;direction.Begin(pressed.X,pressed.Y);
            ((UIElement)sender).CaptureMouse();timer.Interval=TimeSpan.FromMilliseconds(16);e.Handled=true;
        }
        void Drag(){
            var now=Placement.Cursor();
            if(!moved&&(now-pressed).Length<5)return;
            moved=true;double s;if(Placement.Screen(now,out s).IsEmpty)return;
            direction.Update(now.X,now.Y);Position(now-grip*s,now);
        }
        void EndDrag(object sender,MouseButtonEventArgs e){
            if(!dragging)return;
            Drag();dragging=false;Mouse.Capture(null);timer.Interval=TimeSpan.FromMilliseconds(33);
            if(!moved&&sender==pet)Gesture("click",h.EventSeconds("click",3)*1000);
            Save();
        }
        void Gesture(string key,int ms){gesture=key;until=DateTime.UtcNow.AddMilliseconds(ms);}
        void ContextActions(){
            var popup=new ContextMenu();
            var fileItem=new MenuItem{Header="Вставить путь к файлу…"};
            fileItem.Click+=delegate{
                var picker=new Microsoft.Win32.OpenFileDialog{Title="Добавить путь в текст запроса",Multiselect=true};
                if(picker.ShowDialog(this)==true){
                    draft.SelectedText=String.Join(" ",picker.FileNames.Select(p=>"\""+p+"\""))+" ";
                    draft.CaretIndex=draft.SelectionStart+draft.SelectionLength;
                }
            };
            popup.Items.Add(fileItem);
            popup.Items.Add(new Separator());
            var collapse=new MenuItem{Header="Свернуть",InputGestureText="Esc"};
            collapse.Click+=delegate{Compose(false);};
            popup.Items.Add(collapse);
            menuOpen=true;
            popup.Closed+=delegate{Dispatcher.BeginInvoke(new Action(()=>{menuOpen=false;if(composing)draft.Focus();}));};
            popup.PlacementTarget=Btn("Mode");popup.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
            popup.IsOpen=true;
        }
        void ResizeComposer(){
            if(!composing||closed)return;
            double size=40+Math.Min(4,Math.Max(0,draft.LineCount-1))*18;
            if(size==editorHeight)return;
            editorHeight=size;
            UpdateComposer();
            if(place!=null)Position(place.Anchor,place.Anchor);
            draft.ScrollToLine(Math.Max(0,draft.GetLineIndexFromCharacterIndex(draft.CaretIndex)));
        }
        void Mode(){
            ReplyChanged();
            El<TextBlock>("Hint").Visibility=ShowIf(draft.Text=="");
            Btn("Submit").IsEnabled=!busy&&!String.IsNullOrWhiteSpace(draft.Text);
            Btn("Mode").IsEnabled=!busy;draft.IsReadOnly=busy;
            Btn("Mode").ToolTip="Добавить контекст";
            Btn("Submit").ToolTip="Отправить в Codex · Enter";
            if(!Btn("Submit").IsEnabled)ToolTipService.SetShowOnDisabled(Btn("Submit"),true);
        }
        internal void Compose(bool open){
            if(busy||open==composing||open&&(!HasMini||voicePending||voiceActive))return;
            if(open)CloseReply();
            if(open&&(double)GetValue(RevealProperty)==0)composerOrigin=El<Border>("Pill").Width;
            composing=open;toastUntil=DateTime.MinValue;
            Mode();Refresh();
            SlideComposer(open);
            if(open)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(ResizeComposer));
            if(open&&!smoke){Activate();draft.Focus();Keyboard.Focus(draft);}
            else Keyboard.ClearFocus();
        }
        void Submit(){
            string text=draft.Text.Trim();
            if(text==""||busy||smoke||!HasMini||!composing)return;
            int epoch=generation,pid=Connection.Pid;
            Act(()=>desktop.Send(text,pid,()=>Volatile.Read(ref closed)||Volatile.Read(ref suspended)||
                epoch!=Volatile.Read(ref generation)),()=>{
                draft.Clear();Compose(false);
            });
        }
        void Act(Func<string> action,Action success=null){
            if(busy||smoke)return;
            busy=true;Mode();
            ThreadPool.QueueUserWorkItem(delegate{
                string error;
                try{error=action();}catch{error="Проверь окно Codex. Действие не подтверждено.";}
                Dispatcher.BeginInvoke(new Action(()=>{
                    busy=false;Mode();nextDesktop=DateTime.MinValue;
                    if(error!=""){Notify(error);return;}
                    if(success!=null)success();
                }));
            });
        }
        void Notify(string msg){
            El<TextBlock>("Notice").Text=msg;toastUntil=DateTime.UtcNow.AddSeconds(5);Refresh();
        }
        void Tick(){
            var now=DateTime.UtcNow;
            if(suspended){
                if((now-lastTick).TotalSeconds<8)return;
                Wake();
            }
            WatchTick(now);
            if(dragging)Drag();
            int epoch=generation;
            if(Connected&&!reading && now>=nextLocal){
                reading=true;nextLocal=now.AddMilliseconds(800);
                ThreadPool.QueueUserWorkItem(delegate{
                    Activity.View view;
                    try{view=activity.Poll(h.Config.ThinkBetweenTools);}catch{view=new Activity.View{Message="Жду доступ к чату"};}
                    Dispatcher.BeginInvoke(new Action(()=>{
                        reading=false;if(closed){activity.Dispose();return;}
                        if(epoch!=generation||!Connected)return;
                        local=view;
                        if(h.Config.FollowActiveChat){
                            h.Config.SourcePath=view.Path;h.ChatStatus=view.Message;
                        }
                        Refresh();
                    }));
                });
            }
            if(HasMini&&!scanning&&!busy&&!voicePending&&now>=nextDesktop){
                scanning=true;nextDesktop=now.AddMilliseconds(remote.Available?650:2200);
                ThreadPool.QueueUserWorkItem(delegate{
                    Snapshot snap;
                    try{snap=desktop.Read();}catch{snap=new Snapshot();}
                    Dispatcher.BeginInvoke(new Action(()=>{
                        scanning=false;
                        if(!closed&&!busy&&!voicePending&&epoch==generation&&HasMini){remote=snap;SyncVoice();Refresh();}
                    }));
                });
            }
            if(demo!=""&&now>=demoUntil){demo="";Refresh();}
            if(toastUntil!=DateTime.MinValue&&now>=toastUntil){toastUntil=DateTime.MinValue;Refresh();}
            Draw(now);
        }
        internal void Draw(DateTime now){
            string trigger=demo!=""?demo:local.Phase;
            var top=visible.FirstOrDefault();
            if(demo==""&&top!=null){
                if(top.Waiting)trigger="waiting";
                else if(top.Busy&&trigger=="idle")trigger="working";
            }
            if(!Connected||!h.Config.Auto)trigger="idle";
            else if(!h.Config.FollowActiveChat&&h.Reader!=null)trigger=h.Reader.State.Phase(h.Config.ThinkBetweenTools);
            if(trigger!=phase){phase=trigger;h.Rules.Reset();h.AddEvent("Состояние",h.Status());RefreshPanel();}
            var rule=h.Rules.Resolve(h.Config,trigger,now);
            string key=rule==null?h.Binding(trigger):rule.Animation;
            if(h.ManualAnimation!=null&&now<h.ManualUntil)key=h.ManualAnimation;
            else h.ManualAnimation=null;
            if(now>=until)gesture="";
            bool walk=dragging&&moved;
            if(walk)key=h.EventAnimation(direction.Trigger);
            else if(h.ManualAnimation==null&&gesture!=""&&(gesture=="click"||trigger=="idle"))key=h.EventAnimation(gesture);
            double ms=playback.Elapsed(key,(now-h.Boot).TotalMilliseconds,walk);
            pet.Source=h.Frame(key,ms);
            var pose=MotionPose.For(key,ms);
            scale.ScaleX=scale.ScaleY=pose.Scale;rotate.Angle=pose.Angle;offset.Y=pose.Y;
            if(!dragging&&h.ManualAnimation==null&&trigger=="idle"&&gesture==""&&rule==null&&h.Config.FollowCursor&&h.Art.Rows>=11&&place!=null&&!smoke){
                var cursor=Placement.Cursor();
                if(lastCursor!=cursor){lastCursor=cursor;lastMoved=now;}
                var delta=(cursor-place.Anchor)/place.Scale;delta.Y+=20+place.PetHeight*.58;
                if((now-lastMoved).TotalMilliseconds<1600 && delta.Length>25)
                    pet.Source=h.Art.Look((int)Math.Round(Math.Atan2(delta.X,-delta.Y)*8/Math.PI));
            }
        }
        internal void Refresh(){
            var now=DateTime.UtcNow;
            var all=Feed.Merge(local,remote);
            if(demo!=""){
                string text=new Dictionary<string,string>{{"working","Выполняется команда"},{"thinking","Думаю"},{"waiting","Нужен твой ответ"},{"ready","Ответ готов"},{"failed","Работа прервана"}}[demo];
                all=new List<Card>{new Card{Title="Pets Utility  ·  Проверка реакции",Detail=text,Waiting=demo=="waiting",Failed=demo=="failed",Busy=demo=="working"||demo=="thinking"}};
            }
            dismissed.RemoveWhere(key=>!all.Any(c=>c.NoticeKey==key));
            visible=all.Where(c=>!dismissed.Contains(c.NoticeKey)).ToList();
            PinReply();
            bool toast=now<toastUntil,expanded=Opt.Expanded&&visible.Count>0;
            El<Border>("Toast").Visibility=ShowIf(HasMini&&toast);
            cards.Visibility=ShowIf(HasMini&&expanded&&!toast);
            bool showActivity=visible.Any(c=>c.Busy||c.Waiting);
            if(!visible.Any(c=>c.Busy&&!c.Failed&&!c.Waiting))captionClock.Reset();
            var pill=El<Border>("Pill");
            pill.Width=showActivity?120:80;
            Btn("Activity").Visibility=ShowIf(showActivity);
            El<FrameworkElement>("ActivityDivider").Visibility=ShowIf(showActivity);
            El<FrameworkElement>("Bell").Visibility=ShowIf(showActivity&&!expanded);
            var counter=El<Border>("Badge");
            counter.Visibility=ShowIf(showActivity&&!expanded);
            El<TextBlock>("Count").Text=visible.Count.ToString();
            ApplyTheme();
            El<FrameworkElement>("Arrow").Visibility=ShowIf(showActivity&&expanded);
            Btn("Activity").ToolTip=expanded?"Скрыть активность":"Показать активность";
            RefreshVoice();
            if(place!=null&&!dragging&&!recovering)Position(place.Anchor,place.Anchor);
            RefreshPanel();
            string stamp=String.Join("|",visible.Select(c=>c.Key+"|"+c.Turn+"|"+c.Title+"|"+c.Detail+"|"+c.Status+"|"+c.Busy+"|"+c.Failed+"|"+c.Waiting+"|"+(c==replyCard)));
            UpdateComposer();
            LayoutReply();
            if(rendered==stamp)return;
            rendered=stamp;cards.Children.Clear();
            for(int i=0;i<visible.Count;i++)cards.Children.Add(MakeCard(visible[i],i));
            LayoutReply();
        }
        internal static FrameworkElement StatusIcon(Card c){
            var icon=new Canvas{Width=14,Height=14,Margin=new Thickness(0,0,5,0),VerticalAlignment=VerticalAlignment.Center};
            string label=c.Waiting?"Нужен ответ":c.Failed?"Ошибка":"Готово";
            System.Windows.Automation.AutomationProperties.SetName(icon,label);
            icon.ToolTip=label;
            icon.Children.Add(new System.Windows.Shapes.Ellipse{Width=13.5,Height=13.5,
                Fill=U.Brush(c.Waiting?"#FFB74E":c.Failed?"#FF595B":"#00B74E")});
            string path=c.Waiting?"M 6.75,3.4 V 7.3 M 6.75,9.7 V 9.9":c.Failed?
                "M 4.4,4.4 L 9.1,9.1 M 4.4,9.1 L 9.1,4.4":"M 3.9,6.9 L 6,9 L 9.7,4.5";
            icon.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=U.Brush("#151C19"),
                StrokeThickness=1.55,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            return icon;
        }
    }
}
