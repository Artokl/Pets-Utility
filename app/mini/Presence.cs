using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MiniLab {
    internal class Presence {
        public int Pid;
        public string Cli;
        public bool Running{get{return Pid!=0;}}
        public static bool DesktopPath(string exe,bool hasBundledCli){
            string name=Path.GetFileName(exe);
            if(!String.Equals(name,"ChatGPT.exe",StringComparison.OrdinalIgnoreCase)&&
                !String.Equals(name,"Codex.exe",StringComparison.OrdinalIgnoreCase))return false;
            if(String.Equals(Path.GetFileName(Path.GetDirectoryName(exe)),"resources",StringComparison.OrdinalIgnoreCase))return false;
            return exe.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0 ||
                (hasBundledCli && String.Equals(name,"Codex.exe",StringComparison.OrdinalIgnoreCase));
        }
        public static Presence Read(Presence previous=null){
            var result=new Presence();
            int session;
            using(var own=Process.GetCurrentProcess())session=own.SessionId;
            if(previous!=null&&previous.Running)try{
                using(var current=Process.GetProcessById(previous.Pid)){
                    if(current.SessionId==session&&!current.HasExited&&
                       DesktopPath(current.MainModule.FileName,previous.Cli!=null))return previous;
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            // Do not filter by MainWindowHandle. Minimise-to-tray can hide every window.
            foreach(string name in new[]{"ChatGPT","Codex"}){
                DateTime first=DateTime.MaxValue;
                foreach(var process in Process.GetProcessesByName(name))using(process)try{
                    if(process.SessionId!=session||process.HasExited)continue;
                    if(process.StartTime>=first)continue;
                    var exe=process.MainModule.FileName;
                    var cli=Path.Combine(Path.GetDirectoryName(exe),"resources","codex.exe");
                    bool bundled=File.Exists(cli);
                    if(!DesktopPath(exe,bundled))continue;
                    first=process.StartTime;
                    result.Pid=process.Id;result.Cli=bundled?cli:null;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                if(result.Running)break;
            }
            return result;
        }
    }

    internal partial class MiniWindow {
        internal Presence Connection=new Presence();
        internal bool Connected{get{return Connection.Running;}}
        internal bool HasMini{get{return Connected&&Opt.MiniEnabled;}}
        internal string Phase{get{return Connected?phase==""?"idle":phase:"idle";}}
        internal string ScreenText="Определяю экран…";
        internal string Recent="Запуск "+ProductName;
        internal int ScreenCount{get{return screens.Length;}}
        Display[] screens=new Display[0],candidate;
        DateTime nextProbe,nextScreens,nextLibrary,settleAt,lastTick,forceUntil;
        int generation,misses;
        bool probing,suspended,recovering;
        HwndSource source;
        void Note(string message){
            Recent=DateTime.Now.ToString("HH:mm:ss")+"   "+message;
            h.AddEvent(ProductName,message);
        }
        void ScheduleProbe(){nextProbe=nextScreens=DateTime.MinValue;misses=0;}
        void Watch(){
            source=HwndSource.FromHwnd(hwnd);
            source.AddHook(SystemMessage);
            SystemEvents.SessionSwitch+=SessionChanged;
            ScheduleProbe();
        }
        void Unwatch(){
            SystemEvents.SessionSwitch-=SessionChanged;
            if(source!=null&&!source.IsDisposed)source.RemoveHook(SystemMessage);
        }
        void SessionChanged(object sender,SessionSwitchEventArgs e){
            if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.ConsoleDisconnect||
               e.Reason==SessionSwitchReason.RemoteDisconnect)
                Dispatcher.BeginInvoke(new Action(()=>{if(!closed)StopOwnVoice();}));
            if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.ConsoleConnect||
               e.Reason==SessionSwitchReason.RemoteConnect)
                Dispatcher.BeginInvoke(new Action(()=>{if(!closed)Wake();}));
        }
        IntPtr SystemMessage(IntPtr w,int msg,IntPtr wp,IntPtr lp,ref bool handled){
            if(msg==0x218){
                if(wp.ToInt32()==4)Suspend();
                else if(wp.ToInt32()==7||wp.ToInt32()==18)Wake();
            }
            if(msg==0x7e||msg==0x1a||msg==0x219)SchedulePlacement();
            return IntPtr.Zero;
        }
        void EndCapture(){
            if(!dragging)return;
            dragging=false;Mouse.Capture(null);timer.Interval=TimeSpan.FromMilliseconds(33);
        }
        internal void Suspend(){
            suspended=true;EndCapture();Save();StopOwnVoice();
        }
        internal void Wake(){
            suspended=false;EndCapture();lastTick=DateTime.UtcNow;
            generation++;nextDesktop=nextLocal=DateTime.MinValue;
            remote=new Snapshot();ScheduleProbe();SchedulePlacement();
            Note("Восстановление после сна или разблокировки");
        }
        void SchedulePlacement(){
            recovering=true;nextScreens=DateTime.MinValue;
            forceUntil=DateTime.UtcNow.AddSeconds(5);
        }
        internal void Recover(Display[] map,bool reset){
            var point=Displays.Recover(Opt,map,reset);
            if(!point.HasValue)return;
            screens=map;candidate=null;recovering=false;
            EndCapture();
            Position(point.Value,point.Value,true);
            if(place==null)return;
            Save();
        }
        void InspectScreens(DateTime now){
            if(now<nextScreens)return;
            nextScreens=now.AddMilliseconds(recovering||candidate!=null||now<forceUntil?300:2000);
            var map=Displays.Read();
            if(map.Length==0){recovering=true;return;}
            if(!Displays.Same(map,screens)){
                if(candidate==null||!Displays.Same(map,candidate)){
                    candidate=map;recovering=true;settleAt=now.AddMilliseconds(800);return;
                }
                if(now<settleAt)return;
                string oldId=Opt.DisplayId;
                Recover(map,false);
                Note(oldId!=Opt.DisplayId?"Питомец перенесён на доступный экран":"Расположение экранов обновлено");
            }else{
                candidate=null;
                if(dragging)return;
                if(recovering||place==null)Recover(map,false);
                else if(!place.Aligned(hwnd))place.Move(hwnd);
            }
        }
        internal void ApplyPresence(Presence next){
            if(!next.Running&&Connected&&++misses<2)return;
            misses=0;
            if(next.Running)checkState=CheckState.Idle;
            if(next.Pid==Connection.Pid&&next.Cli==cli)return;
            StopOwnVoice();
            CloseReply();
            Connection=next;cli=next.Cli;generation++;
            voiceActive=false;voiceError="";
            remote=new Snapshot();local=new Activity.View();phase="idle";
            nextDesktop=nextLocal=DateTime.MinValue;
            if(!Connected){
                voicePending=false;
                composing=false;SlideComposer(false);toastUntil=DateTime.MinValue;demo="";
                if(draft.IsKeyboardFocusWithin)Keyboard.ClearFocus();
            }
            Note(Connected?"Codex запущен":"Codex закрыт · питомец на экране");
            Refresh();
        }
        internal void SetEnabled(bool value){
            Opt.MiniEnabled=value;
            if(!value){generation++;CloseReply();composing=false;SlideComposer(false);StopOwnVoice();}
            Save();Refresh();
        }
        internal void SetPetVisibility(bool visible){
            if(visible){if(!IsVisible)Show();SchedulePlacement();}
            else{EndCapture();StopOwnVoice();Hide();}
            RefreshPanel();
        }
        internal void RefreshPanel(){
            if(h.Panel!=null&&h.Panel.IsVisible)h.Panel.RefreshLive();
        }
        void WatchTick(DateTime now){
            if(lastTick!=DateTime.MinValue&&(now-lastTick).TotalSeconds>8)Wake();
            lastTick=now;
            InspectScreens(now);
            if(!probing&&checkState!=CheckState.Checking&&now>=nextProbe){
                var previous=Connection;int epoch=generation,request=checkNumber;
                probing=true;nextProbe=now.AddMilliseconds(checkState==CheckState.Starting?400:1100);
                ThreadPool.QueueUserWorkItem(delegate{
                    Presence next=null;
                    try{next=Presence.Read(previous);}catch(Exception){}
                    Dispatcher.BeginInvoke(new Action(()=>{
                        probing=false;
                        if(!closed&&!suspended&&next!=null&&epoch==generation&&request==checkNumber)ApplyPresence(next);
                    }));
                });
            }
            if(checkState==CheckState.Starting&&now>=startDeadline){
                checkState=CheckState.TimedOut;
                Note("Codex пока не ответил");RefreshPanel();
            }
            if(now>=nextLibrary){
                nextLibrary=now.AddSeconds(2);
                h.RefreshLibrary();
                if(h.Extras.ReadInbox(h.Config)>0){h.Save();if(h.Panel!=null)h.Panel.ExtensionsChanged();}
                if(!h.Config.FollowActiveChat&&h.Reader!=null&&Connected)h.Reader.Poll();
                RefreshPanel();
            }
            if(Topmost!=h.Config.Topmost)Topmost=h.Config.Topmost;
            pet.Opacity=h.Config.Opacity;
            if(place!=null&&place.RequestedSize!=h.Config.Size&&!dragging&&!recovering)
                Position(place.Anchor,place.Anchor,true);
        }
    }
}
