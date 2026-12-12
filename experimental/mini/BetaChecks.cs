using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ShifrDesk;

namespace MiniLab {
    internal partial class Program {
        static void CheckStartup(Host h){
            Check(Path.GetFileName(h.TrayIconPath)=="pets-utility-paw.ico"&&File.Exists(h.TrayIconPath),"light beta tray icon");
            using(var icon=new System.Drawing.Icon(h.TrayIconPath,16,16))Check(icon.Width==16,"tray icon loads");
            var app=CodexStartup.StoreTarget("OpenAI.Codex_2p2nqsd0c76g0!App");
            Check(app!=null&&app.Arguments==@"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App","launch registered app without a prompt");
            Check(CodexStartup.StoreTarget("Other!App")==null,"avoid unrelated store handlers");
            string path=@"D:\Custom Install\Codex.exe";
            Check(CodexStartup.FileTarget(path,p=>true).FileName==path,"installed desktop in custom folder");
            Check(CodexStartup.FileTarget(path,p=>p==path)==null&&CodexStartup.FileTarget(path,p=>false)==null,"reject CLI and missing desktop");
            Check(CodexStartup.FileTarget(@"D:\Other\ChatGPT.exe",p=>true)==null,"unrelated ChatGPT");
            Presence current;
            int starts=0,lookups=0;
            Action<System.Diagnostics.ProcessStartInfo> launch=info=>{starts++;Check(info==app,"correct target");};
            Func<System.Diagnostics.ProcessStartInfo> find=()=>{lookups++;return app;};
            Func<Presence> stopped=()=>new Presence();
            Check(CodexStartup.Run(()=>new Presence{Pid=42},find,launch,out current)==CheckState.Idle&&
                current.Pid==42&&starts==0&&lookups==0,"already running in tray");
            Check(CodexStartup.Run(stopped,()=>null,launch,out current)==CheckState.Missing&&starts==0,"missing app");
            Check(CodexStartup.Run(stopped,find,launch,out current)==CheckState.Starting&&starts==1,"closed app launched once");
            int polls=0;
            Check(CodexStartup.Run(()=>new Presence{Pid=polls++==0?0:42},find,launch,out current)==CheckState.Idle&&
                starts==1&&current.Pid==42,"no duplicate start after concurrent launch");
            Check(CodexStartup.Run(stopped,find,info=>{throw new IOException();},out current)==CheckState.Failed,"launch failure differs from missing install");
            var installed=CodexStartup.Find();
            Log("Installed launch target (no launch): "+(installed==null?"absent":Path.GetFileName(installed.FileName)+" "+installed.Arguments));
        }
        static void ClickReply(StackPanel cards,int row){
            var actions=(StackPanel)((Grid)cards.Children[row]).Children[2];
            ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void CheckInlineReply(MiniWindow w){
            var cards=(StackPanel)w.Root.FindName("Cards");
            var box=(Border)w.Root.FindName("ReplyField");
            var text=(TextBox)w.Root.FindName("ReplyText");
            var send=(Button)w.Root.FindName("ReplySend");
            var first=w.local.Cards[0];
            var other=new Card{Id=Guid.NewGuid().ToString(),Title=first.Title,Detail="Думаю",Busy=true};
            Check(Desktop.ReplyRoute(first.Id,"/local/"+first.Id)&&
                !Desktop.ReplyRoute(first.Id,"/local/"+other.Id)&&!Desktop.ReplyRoute(first.Id,"/new"),"reply checks target thread");
            Check(Desktop.ReplyAction("Скорректировать")&&Desktop.ReplyAction("Send")&&
                Desktop.ReplyAction("Steer")&&!Desktop.ReplyAction("Остановить"),"reply controls");
            ClickReply(cards,0);Render(w,"reply");
            Check(box.Visibility==Visibility.Visible&&box.ActualWidth==302&&box.ActualHeight==32&&
                ((Grid)cards.Children[0]).ActualHeight==102&&send.Visibility==Visibility.Collapsed,"inline reply dimensions");
            Check(((Border)w.Root.FindName("Composer")).Visibility==Visibility.Collapsed,"reply never opens new conversation");
            text.Text="Уточнение по задаче";text.CaretIndex=6;
            first.Detail="Команда выполнена";w.Refresh();Render(w,"reply-text");
            Check(text.CaretIndex==6&&send.Visibility==Visibility.Visible,"preserve reply when status changes");
            w.local.Cards.Insert(0,other);w.Refresh();w.Root.UpdateLayout();
            Check(((Grid)cards.Children[1]).Height==102&&text.CaretIndex==6,"follow thread on reorder");
            ClickReply(cards,0);Check(text.Text=="","isolate drafts for identical chat names");
            text.Text="Другой чат";ClickReply(cards,1);
            Check(text.Text=="Уточнение по задаче","restore per-thread draft");
            first.Busy=false;first.Read=true;w.Refresh();
            Check(box.Visibility==Visibility.Visible&&text.Text=="Уточнение по задаче","keep open reply after completion");
            ClickReply(cards,0);
            Check(box.Visibility==Visibility.Collapsed&&cards.Children.Count==1,"collapse and remove read card");
            ClickReply(cards,0);Check(text.Text=="Другой чат","second draft preserved");
            ClickReply(cards,0);
            w.local.Cards.Remove(other);first.Read=false;first.Busy=true;first.Detail="Выполняется команда";w.Refresh();
        }
        static void CheckDirectSend(){
            Check(Desktop.NewThreadLabel("Поручите что угодно")&&Desktop.NewThreadLabel("Ask Codex to do anything"),"new chat labels");
            Check(!Desktop.NewThreadLabel("Работайте с Codex")&&!Desktop.NewThreadLabel("Work with Codex"),"reject existing chat");
            var field=new Rect(-2360,662,712,40);
            Check(Desktop.Beside(field,new Rect(-1672,710,28,28)),"desktop send button at new composer");
            Check(!Desktop.Beside(field,new Rect(-1752,410,28,28))&&!Desktop.Beside(field,Rect.Empty),"ignore other buttons");
            int sent=0;
            Check(Desktop.SubmitOnce(()=>false,()=>sent++)!=""&&sent==0,"no press on mismatch");
            Check(Desktop.SubmitOnce(()=>true,()=>sent++)==""&&sent==1,"exactly one send");
            Check(Desktop.SubmitOnce(()=>true,()=>{sent++;throw new InvalidOperationException();})!=""&&sent==2,"ambiguous invocation never retried");
        }
        static void CheckTheme(MiniWindow w){
            var config=new[]{
                "[desktop]","appearanceTheme = 'dark'","accentColor='#111111'",
                "[desktop.appearanceDarkChromeTheme]","accent = \"#a67df2\" # purple","ink='#ffffff'","surface='#181818'",
                "[desktop.appearanceDarkChromeTheme.fonts]","accent='#badbad'",
                "[desktop.appearanceLightChromeTheme]","accent='#53b559'","ink='#212121'","surface='#FAFAFA'"
            };
            var previous=w.local.Theme;
            var field=(TextBox)w.Root.FindName("Draft");
            var submit=(Button)w.Root.FindName("Submit");
            var badge=(Border)w.Root.FindName("Badge");
            var composer=(Border)w.Root.FindName("Composer");
            string draft=field.Text;
            w.remote.Accent="#FFA500";
            w.local.Theme=MiniTheme.Parse(config,false);w.Refresh();
            Check(w.local.Theme.Accent=="#a67df2","explicit dark overrides system, legacy and native fallback");
            Check(((SolidColorBrush)submit.Background).Color==Color.FromRgb(166,125,242),"purple send");
            Check(((SolidColorBrush)badge.Background).Color==Color.FromRgb(166,125,242),"purple badge");
            Render(w,"purple");
            config[1]="appearanceTheme='light'";
            w.local.Theme=MiniTheme.Parse(config,true);w.Refresh();
            Check(((SolidColorBrush)submit.Background).Color==Color.FromRgb(83,181,89),"green send");
            Check(((SolidColorBrush)field.SelectionBrush).Color==Color.FromRgb(83,181,89),"green text selection");
            Check(((SolidColorBrush)composer.Background).Color==Color.FromRgb(250,250,250)&&
                  ((SolidColorBrush)field.Foreground).Color==Color.FromRgb(33,33,33),"light surfaces and ink");
            Check(draft==field.Text&&composer.Visibility==Visibility.Visible,"keep editor on theme change");
            Render(w,"light");
            config[1]="appearanceTheme='system'";
            Check(MiniTheme.Parse(config,true).Accent=="#a67df2"&&MiniTheme.Parse(config,false).Accent=="#53b559","system mode");
            Check(MiniTheme.Parse(new[]{"[desktop]","appearanceAccentColor='#FFAA22'"},true).Accent=="#FFAA22","legacy accent");
            Check(MiniTheme.Parse(new[]{"[desktop.appearanceDarkChromeTheme]","accent='bad'"},true).Accent==null,"bad accent");
            w.remote.Accent=null;w.local.Theme=previous;w.Refresh();
        }
        static void CheckComposerMotion(MiniWindow w){
            var pill=(Border)w.Root.FindName("Pill");
            var editor=(Border)w.Root.FindName("Composer");
            var draft=(TextBox)w.Root.FindName("Draft");
            var button=(Button)w.Root.FindName("Write");
            var pet=(Image)w.Root.FindName("Pet");
            var cards=(StackPanel)w.Root.FindName("Cards");
            var initial=pet.PointToScreen(new Point());
            var cardOrigin=cards.PointToScreen(new Point());
            string text=draft.Text;
            double left=Canvas.GetLeft(pill),right=left+pill.Width;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(SystemParameters.ClientAreaAnimation){
                Advance(80);
                Check(editor.Width>pill.Width&&editor.Width<330&&Canvas.GetLeft(editor)<left,"opens to left");
                Check(Math.Abs(Canvas.GetLeft(editor)+editor.Width-right)<.01,"opening right edge");
                Render(w,"opening");
            }
            Advance(300);
            Check(editor.Width==330&&pill.Visibility==Visibility.Collapsed,"fully expanded");
            Check((pet.PointToScreen(new Point())-initial).Length<2&&
                (cards.PointToScreen(new Point())-cardOrigin).Length<2,"stationary pet and activity");
            w.Compose(false);
            if(SystemParameters.ClientAreaAnimation){
                Advance(70);
                Check(editor.Width>pill.Width&&editor.Width<330&&Canvas.GetLeft(editor)>right-330,"closes to right");
                Check(Math.Abs(Canvas.GetLeft(editor)+editor.Width-right)<.01,"closing right edge");
                double before=editor.Width;
                w.Compose(true);
                Check(Math.Abs(editor.Width-before)<1,"reversal without snapping");
                Advance(300);
                Check(editor.Width==330&&draft.Text==text,"reopen with draft");
                w.Compose(false);
            }
            Advance(280);
            Check(editor.Visibility==Visibility.Collapsed&&pill.Visibility==Visibility.Visible&&draft.Text==text,"closed with draft");
            draft.Text="один\nдва\nтри";w.Compose(true);Advance(330);
            Check(editor.Height>40,"expanded multiline draft");
            w.local.Cards[0].Busy=false;w.Refresh();
            Check(Math.Abs(Canvas.GetLeft(editor)+editor.Width-right)<.01,"activity change while typing");
            w.Compose(false);Advance(270);
            Check(editor.Height==40&&pill.Width==80,"collapse to two controls");
            w.local.Cards[0].Busy=true;draft.Text=text;w.Refresh();
            Log("Composer transitions verified");
        }
        sealed class MockAudio:IAudio {
            internal bool played,disposed;
            public byte[] Capture(){return new byte[]{1,2,3,4};}
            public void Play(byte[] audio,int hz,int channels){played=audio.Length==4&&audio[3]==4&&hz==24000&&channels==1;}
            public void Dispose(){disposed=true;}
        }
        static void TestVoice(string thread){
            var audio=new MockAudio();
            var output=new StringWriter();
            var head="{\"id\":1,\"result\":{}}\n";
            var param="\",\"params\":{\"threadId\":\""+thread+"\"";
            int opened=0;
            using(var sim=new QuickChat()){
                sim.Fake(new StringReader(head+"{\"id\":2,\"result\":{}}\n"+
                    "{\"method\":\"thread/realtime/started"+param+"}}\n"+
                    "{\"method\":\"thread/realtime/outputAudio/delta"+param+",\"audio\":{\"data\":\"AQIDBA==\",\"sampleRate\":24000,\"numChannels\":1}}}\n"+
                    "{\"method\":\"thread/realtime/closed"+param+"}}\n"),output);
                sim.Id=thread;sim.Talk(CancellationToken.None,()=>opened++,()=>audio);
            }
            string log=output.ToString();
            Check(opened==1&&audio.played&&audio.disposed,"audio out and cleanup");
            Check(log.Contains("thread/realtime/appendAudio")&&log.Contains("AQIDBA==")&&log.Contains("thread/realtime/stop")&&!log.Contains("turn/start"),"audio in, no text");
            using(var sim=new QuickChat()){
                sim.Fake(new StringReader(head+"{\"id\":2,\"error\":{\"code\":-1}}\n"),new StringWriter());
                sim.Id=thread;
                try{sim.Talk(CancellationToken.None,()=>{},()=>{opened++;return audio;});throw new Exception("session rejection missed");}
                catch(IOException){}
            }
            Check(opened==1,"no recording on rejection");
            Check(Desktop.EndVoice("Завершить голосовой чат")&&!Desktop.EndVoice("Начать голосовой чат"),"voice toggle");
        }
        static void TestDisplays(){
            Check(!Presence.DesktopPath(@"C:\Program Files\WindowsApps\OpenAI.Codex_1\app\resources\codex.exe",false),"ignore console");
            Check(!Presence.DesktopPath(@"C:\Other\ChatGPT.exe",false),"ignore unrelated desktop");
            Check(Presence.DesktopPath(@"C:\Program Files\WindowsApps\OpenAI.Codex_1\app\ChatGPT.exe",true),"desktop in tray");
            var a=new Display{Id="a",Work=new Rect(-1920,0,1920,1000),DpiScale=1};
            var b=new Display{Id="b",Work=new Rect(0,0,2560,1392),DpiScale=2,Primary=true};
            var opt=new Options();
            var pos=new Point(-230,700);
            Displays.Remember(opt,a,pos);
            Check(Displays.Recover(opt,new Display[0],false)==null,"no display while waking");
            Check(Displays.Recover(opt,new[]{a,b},false)==pos,"adding a display");
            a.Work=new Rect(2560,-20,1920,1000);
            Check(Displays.Recover(opt,new[]{b,a},false)==new Point(4250,680),"rearrange");
            var recovered=Displays.Recover(opt,new[]{b},false).Value;
            Check(b.Work.Contains(recovered),"disconnect");
            Displays.Remember(opt,b,recovered);
            Check(Displays.Recover(opt,new[]{a,b},false)==recovered,"reconnect does not pull pet back");
            Check(Displays.At(new[]{a,b},new Point(2560,200))==a,"monitor seam");
        }
        static T FindControl<T>(DependencyObject parent,Func<T,bool> matches) where T:DependencyObject{
            var item=parent as T;
            if(item!=null&&matches(item))return item;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var found=FindControl(VisualTreeHelper.GetChild(parent,i),matches);
                if(found!=null)return found;
            }
            return null;
        }
        static void TestPanel(Host h){
            var panel=h.Panel=new ControlWindow(h);
            panel.ConfigureMini();panel.Opacity=0;panel.ShowActivated=false;panel.ShowInTaskbar=false;
            panel.Show();panel.RefreshLive();panel.UpdateLayout();
            var content=(FrameworkElement)panel.Content;
            Check(content.ActualWidth>0&&content.ActualHeight>0,"connection page");
            var bmp=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(content);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(Root,"panel.png")))encoder.Save(f);
            var check=FindControl<Button>(panel,b=>Equals(b.Content,"Проверить сейчас"));
            Check(check!=null&&check.IsEnabled,"manual check button available");
            check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!check.IsEnabled&&h.Mini.checkState==CheckState.Checking,"repeated clicks blocked");
            for(int i=0;i<100&&h.Mini.checkState==CheckState.Checking;i++)Advance(50);
            Check(h.Mini.checkState!=CheckState.Checking&&h.Mini.checkState!=CheckState.Failed,"manual check finished");
            Log("Button result (launch suppressed): "+h.Mini.checkState);
            var current=h.Mini.Connection;
            h.Mini.ApplyPresence(new Presence());h.Mini.ApplyPresence(new Presence());
            h.Mini.checkState=CheckState.Missing;
            panel.RefreshLive();panel.UpdateLayout();
            Check(check.IsEnabled&&FindControl<TextBlock>(panel,t=>t.Text=="Codex не установлен")!=null,"installation missing shown");
            h.Mini.checkState=CheckState.Starting;
            panel.RefreshLive();
            Check(!check.IsEnabled&&FindControl<TextBlock>(panel,t=>t.Text=="Запускаю Codex…")!=null,"waiting for launch");
            h.Mini.ApplyPresence(current.Running?current:new Presence{Pid=99});
            Check(check.IsEnabled&&h.Mini.checkState==CheckState.Idle&&h.Mini.HasMini,"connection resets button");
            h.Exiting=true;panel.Close();h.Panel=null;
        }
    }
}
