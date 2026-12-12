using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;
using ShifrDesk;

namespace MiniLab {
    internal partial class Program {
        static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        static int tests;
        static void Check(bool ok,string detail){
            if(!ok)throw new Exception(detail);
            tests++;
        }
        static void Log(string text){File.AppendAllText(Path.Combine(Root,"test.txt"),text+Environment.NewLine);}
        static void Advance(int milliseconds){
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
            timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static void LayoutTest(MiniWindow w){
            w.Opacity=0;w.Show();w.Compose(false);
            w.UpdateLayout();
            w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            var panel=(StackPanel)w.Root.FindName("Cards");
            var row=(Grid)panel.Children[0];
            var lines=(StackPanel)((Border)row.Children[0]).Child;
            Check(((DockPanel)lines.Children[0]).Children.Count==1,"no busy spinner");
            Check(((StackPanel)row.Children[2]).Children.Count==2,"reply and stop");
            var detail=(TextBlock)lines.Children[1];
            if(SystemParameters.ClientAreaAnimation){
                var gradient=(LinearGradientBrush)detail.Foreground;
                var group=(TransformGroup)gradient.Transform;
                var motion=(TranslateTransform)group.Children[0];
                Check(gradient.GradientStops[1].Color.R==126&&gradient.GradientStops[0].Color.R==175,"dark sweep");
                Check(Math.Abs(((ScaleTransform)group.Children[1]).ScaleX-detail.ActualWidth)<1,"caption width");
                var sweep=MiniWindow.Sweep();
                Check(sweep.Duration.TimeSpan.TotalSeconds==5&&sweep.KeyFrames.Count==49&&
                    sweep.KeyFrames[48].KeyTime.TimeSpan.TotalSeconds==2,"2s sweep then 3s pause");
                var dot=(FrameworkElement)w.Root.FindName("VoiceDot");
                w.remote.VoiceActive=true;w.SyncVoice();w.Refresh();
                var pulse=(ScaleTransform)dot.RenderTransform;
                Advance(80);
                double start=motion.X,small=pulse.ScaleX;
                w.Refresh();
                Advance(510);
                Check(motion.HasAnimatedProperties&&motion.X>start,"caption shimmer moves");
                Check(pulse.HasAnimatedProperties&&pulse.ScaleX>small+.10&&Math.Abs(pulse.ScaleX-pulse.ScaleY)<.001,"voice pulse grows evenly across refresh");
                Advance(320);
                Render(w,"sweep");
                Advance(270);
                Check(pulse.ScaleX<.94,"voice pulse shrinks");
                w.remote.VoiceActive=false;w.SyncVoice();w.Refresh();
                Check(!pulse.HasAnimatedProperties&&pulse.ScaleX==1&&pulse.ScaleY==1,"pulse stops on hang up");
                Advance(1000);
                Check(motion.X==1.25,"caption pause");
                Advance(1350);
                Check(motion.X==1.25,"caption holds");
                Advance(1700);
                Check(motion.X<1,"next cycle");
                Log("Dark sweep, pause, restart and voice pulse verified");
            }else Log("Windows motion is disabled");
            CheckComposerMotion(w);
            var screens=System.Windows.Forms.Screen.AllScreens;
            foreach(var screen in screens.Concat(screens.Reverse())){
                var b=screen.WorkingArea;
                double scale;
                var bounds=Placement.Screen(new Point(b.X+10,b.Y+10),out scale);
                Log("Monitor "+bounds+" x"+scale);
                foreach(var corner in new[]{bounds.BottomRight,bounds.TopLeft,bounds.TopRight,bounds.BottomLeft}){
                    var target=Placement.Plan(corner,bounds,scale,1,false,0,((Image)w.Root.FindName("Pet")).Width);
                    w.Position(corner,new Point(Math.Min(bounds.Right-1,corner.X),Math.Min(bounds.Bottom-1,corner.Y)));
                    w.UpdateLayout();
                    w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    var bar=(Border)w.Root.FindName("Pill");
                    var pet=(Image)w.Root.FindName("Pet");
                    var cards=(StackPanel)w.Root.FindName("Cards");
                    var actual=bar.PointToScreen(new Point(bar.ActualWidth/2,20));
                    var origin=pet.PointToScreen(new Point(pet.ActualWidth/2,pet.ActualHeight));
                    var c=cards.PointToScreen(new Point(0,0));
                    Check((actual-target.Anchor).Length<3,"DPI: "+actual+" vs "+target.Anchor);
                    Check(Math.Abs(actual.X-origin.X)<2&&Math.Abs(actual.Y-origin.Y-20*scale)<3,"shared anchor");
                    Check(bounds.Contains(c)&&bounds.Contains(cards.PointToScreen(new Point(330,56))),"visible card");
                    w.local.Cards[0].Busy=false;w.Refresh();w.UpdateLayout();
                    var idle=bar.PointToScreen(new Point(bar.ActualWidth/2,20));
                    Check(bar.ActualWidth==80&&(idle-target.Anchor).Length<3,"idle controls centred");
                    w.local.Cards[0].Busy=true;w.Refresh();w.UpdateLayout();
                    ClickReply(cards,0);w.UpdateLayout();
                    var replyBox=(Border)w.Root.FindName("ReplyField");
                    Check(replyBox.IsVisible&&bounds.Contains(replyBox.PointToScreen(new Point()))&&
                        bounds.Contains(replyBox.PointToScreen(new Point(302,32))),"inline reply stays on monitor");
                    ClickReply(cards,0);w.UpdateLayout();
                }
            }
            w.Hide();Log("Window geometry checks passed");
        }
        static void Render(MiniWindow w,string file){
            w.Draw(DateTime.UtcNow);
            w.Root.InvalidateArrange();
            w.Root.Measure(new Size(Placement.FrameWidth,600));w.Root.Arrange(new Rect(0,0,Placement.FrameWidth,600));w.Root.UpdateLayout();
            var bmp=new RenderTargetBitmap(Placement.FrameWidth,600,96,96,PixelFormats.Pbgra32);
            bmp.Render(w.Root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(Root,file+".png")))encoder.Save(f);
        }
        static void Test(Host h){
            var completed=DateTime.UtcNow;
            var receipt=new Completion();
            Check(!receipt.Hidden("one",completed,false,true,completed),"unread while open");
            Check(!receipt.Hidden("one",completed,false,false,completed.AddMinutes(3)),"background unread");
            Check(receipt.Hidden("one",completed,true,true,completed.AddMinutes(4)),"read");
            Check(receipt.Hidden("one",completed,null,false,completed.AddMinutes(4)),"read stays hidden");
            Check(!receipt.Hidden("two",completed,null,true,completed),"new turn resets");
            Check(!receipt.Hidden("two",completed,null,false,completed.AddSeconds(3)),"focus interrupted");
            Check(!receipt.Hidden("two",completed,null,true,completed.AddSeconds(4)),"focus grace");
            Check(receipt.Hidden("two",completed,null,true,completed.AddSeconds(7)),"fallback foreground");
            Check(receipt.Hidden("three",completed,null,false,completed.AddMinutes(3)),"expire stale fallback");
            foreach(var work in new[]{new Rect(0,0,2560,1392),new Rect(-2880,0,2880,1524),new Rect(-1280,-90,1280,720)})
            foreach(double scale in new[]{1,1.25,1.5,2})
            foreach(bool compose in new[]{false,true})
            foreach(var p in new[]{work.TopLeft,work.TopRight,work.BottomLeft,work.BottomRight}){
                var plan=Placement.Plan(p,work,scale,compose?1:3,compose,compose?72:0);
                double l=plan.Anchor.X-plan.Center*scale;
                Check(work.Contains(plan.Anchor) && l+plan.CardLeft*scale>=work.Left-1 && l+(plan.CardLeft+330)*scale<=work.Right+1,"horizontal placement");
                foreach(int barWidth in new[]{80,120}){
                    double start=plan.Center-barWidth/2;
                    double end=plan.ComposerLeft(barWidth);
                    Check(end<=start+.01&&end>=19&&end+330<=Placement.FrameWidth-19&&
                        l+end*scale>=work.Left-1&&l+(end+330)*scale<=work.Right+1,"editor inside screen and canvas");
                    if(start+barWidth>=349)Check(Math.Abs(end+330-start-barWidth)<.01,"fixed right edge");
                }
                Check(plan.Anchor.Y-(plan.PetHeight+20)*scale>=work.Top-1 && plan.Anchor.Y+(compose?92:20)*scale<=work.Bottom+1,"vertical placement");
                double y=plan.Anchor.Y+(plan.CardY-plan.Axis)*scale;
                Check(y>=work.Top-1&&y+(plan.Rows*64-6)*scale<=work.Bottom+1,"activity placement");
            }
            Check(Desktop.Matches("Привет\r\nтест\n","Привет\nтест"),"draft match");
            Check(!Desktop.Matches("другое","тест")&&!Desktop.Matches("",""),"no overwrites");
            string thread="01234567-aaaa-bbbb-cccc-abcdef012345";
            var legacy=new System.Web.Script.Serialization.JavaScriptSerializer();
            var migrated=legacy.Deserialize<Options>("{\"Standalone\":true,\"X\":180,\"Expanded\":false}");
            Check(migrated.X==180&&!migrated.Expanded&&!legacy.Serialize(migrated).Contains("Standalone"),"ignore old text preference");
            try{Desktop.Link("file:///bad");throw new Exception("URL accepted");}catch(ArgumentException){}
            var state=new ActivityState{Active=true,StartedUtc=completed,LastWorkUtc=completed,LastEventUtc=completed,TurnId="turn"};
            Check(Activity.Caption(state)=="Думаю","thinking");
            state.Pending.Add("action");
            Check(Activity.Caption(state)=="Выполняется команда","running caption");
            state.Pending.Clear();state.LastWorkUtc=state.LastEventUtc=completed.AddSeconds(1);
            Check(Activity.Caption(state)=="Команда выполнена","finished caption");
            Check(Desktop.Caption("A","Выполняется","AКоманда выполнена","A. Выполняется. Команда выполнена.")=="Команда выполнена","use displayed caption");
            var action=new Card{Id=thread,Turn="turn",Busy=true};
            Check(Desktop.SameTurn(action,thread,state),"matching turn");
            Check(!Desktop.SameTurn(action,"different",state),"ignore other tab");
            action.Turn="old";
            Check(!Desktop.SameTurn(action,thread,state),"ignore other turn");
            var mock=new Activity.View{Phase="working"};
            mock.Cards.Add(new Card{Id=thread,Title="Проверка активности задачи",Detail="Выполняется команда",Busy=true});
            var snap=new Snapshot();
            snap.Cards.Add(new Card{Title=mock.Cards[0].Title,Detail="Команда выполнена",Busy=true,Status="Выполняется"});
            Check(Feed.Merge(mock,snap).Single().Detail=="Команда выполнена","status preference");
            TestVoice(thread);
            CheckStartup(h);
            CheckDirectSend();
            TestDisplays();
            var window=new MiniWindow(h,true);
            window.ApplyPresence(new Presence{Pid=11});
            window.local=mock;window.remote=snap;window.Restore(true);window.Refresh();
            Render(window,"preview");
            var pill=(Border)window.Root.FindName("Pill");
            Check(pill.ActualWidth==120&&pill.ActualHeight==40,"active dimensions");
            snap.Voice=snap.VoiceActive=true;window.SyncVoice();window.Refresh();
            Render(window,"voice");
            Check(((FrameworkElement)window.Root.FindName("VoiceDot")).Visibility==Visibility.Visible&&
                ((Border)window.Root.FindName("Composer")).Visibility==Visibility.Collapsed,"voice only");
            snap.Voice=snap.VoiceActive=false;window.SyncVoice();window.Refresh();
            Check(((FrameworkElement)window.Root.FindName("Wave")).Visibility==Visibility.Visible,"hang up");
            window.PreviewHover=true;
            snap.Cards[0].Status="Выполняется команда";window.Refresh();
            Render(window,"hover");window.PreviewHover=false;
            var bar=(StackPanel)window.Root.FindName("Cards");
            var status=snap.Cards[0];
            mock.Cards[0].Busy=status.Busy=false;
            mock.Phase="ready";status.Detail="Ответ готов";window.Refresh();
            Check(bar.Children.Count==1,"one result");
            Render(window,"success");
            status.Failed=true;status.Detail="Не удалось завершить";mock.Phase="failed";window.Refresh();
            Render(window,"failure");
            mock.Cards[0].Read=true;mock.Phase="idle";window.Refresh();
            Check(bar.Children.Count==0 && bar.Visibility==Visibility.Collapsed,"receipt overrides stale native result");
            Render(window,"idle");
            Check(pill.ActualWidth==80&&((Button)window.Root.FindName("Activity")).Visibility==Visibility.Collapsed,"no idle bell");
            var figure=(Image)window.Root.FindName("Pet");
            Check(Math.Abs(Canvas.GetLeft(pill)+pill.ActualWidth/2-Canvas.GetLeft(figure)-figure.ActualWidth/2)<1,"stable midpoint");
            window.remote=new Snapshot();window.Refresh();
            Check(bar.Children.Count==0,"no local resurrection");
            mock.Cards[0].Read=false;mock.Cards[0].Busy=true;mock.Phase="working";window.Refresh();
            Check(bar.Children.Count==1,"activity comes back on next turn");
            var expander=(Button)window.Root.FindName("Activity");
            expander.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!window.Opt.Expanded,"collapse");
            Render(window,"collapsed");
            Check(((TextBlock)window.Root.FindName("Count")).Text=="1","number on bell");
            mock.Theme=new MiniTheme{Accent="#1880FF"};window.Refresh();
            Check(((SolidColorBrush)((Border)window.Root.FindName("Badge")).Background).Color.B==255,"dynamic accent");
            mock.Theme=new MiniTheme();window.Refresh();
            expander.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(window.Opt.Expanded,"expand");
            CheckInlineReply(window);
            ((Button)window.Root.FindName("Write")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((Border)window.Root.FindName("Composer")).Visibility==Visibility.Visible,"open composer");
            var draft=(TextBox)window.Root.FindName("Draft");
            Render(window,"empty");
            var composer=(Border)window.Root.FindName("Composer");
            Check(composer.ActualWidth==330&&composer.ActualHeight==40,"native dimensions");
            draft.Text="один\nдва\nтри";
            window.Root.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(composer.Height>40,"multi-line composer");
            draft.Text="Как добавить свою анимацию?";
            window.Root.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            Check(composer.Height==40,"single line returns to normal");
            Render(window,"compose");
            CheckTheme(window);
            window.Compose(false);window.Compose(true);
            Check(draft.Text=="Как добавить свою анимацию?","preserve draft");
            foreach(string k in new[]{"idle","working","ready","failed","thinking","drag-up","drag-down","drag-left","drag-right"})
                Check(h.Frame(h.EventAnimation(k),500)!=null,k);
            if(Environment.GetCommandLineArgs().Contains("--screens"))LayoutTest(window);
            window.ApplyPresence(new Presence());
            Check(window.HasMini,"transient miss");
            window.ApplyPresence(new Presence());
            Check(!window.HasMini&&pill.Visibility==Visibility.Collapsed&&bar.Visibility==Visibility.Collapsed&&
                ((Image)window.Root.FindName("Pet")).Visibility==Visibility.Visible,"pet only");
            window.Suspend();window.Wake();window.Restore(false);
            window.ApplyPresence(new Presence{Pid=11});
            Check(window.HasMini&&pill.Visibility==Visibility.Visible&&draft.Text=="Как добавить свою анимацию?","reconnect keeps draft");
            window.SetEnabled(false);Check(!window.HasMini,"disable");
            window.SetEnabled(true);Check(window.HasMini,"enable");
            var livePresence=Presence.Read();
            Log("Desktop process: "+livePresence.Running+", bundled CLI: "+(livePresence.Cli!=null));
            if(livePresence.Running)window.ApplyPresence(livePresence);
            TestPanel(h);
            Log("Checks: "+tests+", pet: "+h.Config.PetName+", frames: "+h.Art.Rows);
            using(var live=new Activity(h.CodexHome())){
                var view=live.Poll(true);
                Log("Selected: "+(view.Id!="")+", phase: "+view.Phase+", cards: "+view.Cards.Count);
                var remote=new Desktop(h.Config.NativeWindowHandle).Read();
                Log("Native: "+remote.Available+", voice: "+remote.Voice+", editor: "+(remote.Editor!=null)+", cards: "+remote.Cards.Count+", config accent: "+(view.Theme==null?"unavailable":view.Theme.Accent));
                Log("Native caption matched: "+Feed.Merge(view,remote).Any(c=>remote.Cards.Any(n=>n.Title==c.Title&&n.Detail==c.Detail&&n.Status==c.Status)));
                if(remote.Available&&view.Cards.Any(c=>c.Busy&&c.Id==view.Id))
                    Log("Stop control identified (no click): "+(Desktop.FindStop(view.Cards.First(c=>c.Busy&&c.Id==view.Id),h.CodexHome())!=null));
                var cli=QuickChat.Find();
                if(cli!=null)using(var api=new QuickChat()){
                    api.Connect(cli);
                    Log("App Server: connected");
                    try{Log("Voice API available: "+api.VoiceApi());}catch(Exception error){Log("Voice unavailable: "+error.Message);}
                    if(view.Id!="")Log("Selected thread metadata: "+api.VerifyThread(view.Id));
                    api.NewThread(true);
                    Log("Ephemeral read-only thread: "+(api.Id!=""));
                }
            }
            Log("OK");
        }
        static void TestReceipts(){
            var home=Path.Combine(Root,"receipt-test");
            string id="11111111-1111-4111-8111-111111111111";
            string turn="22222222-2222-4222-8222-222222222222";
            Check(ReadReceipts.IsRead(home,id,turn)==true,"matching read");
            Check(ReadReceipts.IsRead(home,id,id)==null,"not yet published");
            Check(ReadReceipts.IsRead(home,turn,id)==false,"unread");
            using(var activity=new Activity(home)){
                var snap=new Snapshot();
                var view=activity.Poll(true);
                Check(view.Id==id&&view.Cards.Single().Read&&Feed.Merge(view,snap).Count==0,"read from sqlite");
                string path=Path.Combine(home,"sessions",id+".jsonl");
                File.AppendAllText(path,"{\"type\":\"event_msg\",\"payload\":{\"type\":\"task_started\",\"turn_id\":\""+id+"\"}}\n");
                view=activity.Poll(true);
                Check(Feed.Merge(view,snap).Single().Busy,"new turn active despite previous read");
                File.AppendAllText(path,"{\"type\":\"event_msg\",\"payload\":{\"type\":\"task_failed\",\"turn_id\":\""+id+"\"}}\n");
                view=activity.Poll(true);
                Check(Feed.Merge(view,snap).Single().Failed,"new failure survives stale receipt");
            }
            Log("Receipt checks: "+tests);
        }
        [STAThread] public static int Main(string[] args){
            bool smoke=args.Contains("--smoke");
            bool created;
            using(var once=new Mutex(true,smoke?@"Local\PetsUtility.MiniLab.Test":@"Local\PetsUtility.MiniLab",out created)){
                if(!created){
                    try{using(var signal=EventWaitHandle.OpenExisting(@"Local\PetsUtility.MiniLab.Open"))signal.Set();}
                    catch(WaitHandleCannotBeOpenedException){MessageBox.Show("Предыдущая Mini Lab ещё открыта. Заверши её через значок Mini Lab в трее, затем открой ярлык снова.");}
                    return 0;
                }
                try{
                    var app=new Application();
                    if(smoke)File.WriteAllText(Path.Combine(Root,"test.txt"),"");
                    if(smoke&&args.Contains("--receipt-test")){TestReceipts();return 0;}
                    var host=new Host();
                    if(smoke){app.ShutdownMode=ShutdownMode.OnExplicitShutdown;Test(host);return 0;}
                    var mini=new MiniWindow(host,false);
                    using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PetsUtility.MiniLab.Open")){
                        var wait=ThreadPool.RegisterWaitForSingleObject(signal,delegate{
                            app.Dispatcher.BeginInvoke(new Action(()=>{if(!host.Exiting)mini.OpenPanel();}));
                        },null,Timeout.Infinite,false);
                        mini.ContentRendered+=delegate{if(host.Panel==null)mini.OpenPanel();};
                        try{return app.Run(mini);}finally{wait.Unregister(null);}
                    }
                }catch(Exception e){
                    if(smoke)Log(e.ToString());else MessageBox.Show(e.Message,"Mini Lab");
                    return 1;
                }
            }
        }
    }
}
