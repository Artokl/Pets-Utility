using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace MiniLab {
    internal partial class MiniWindow {
        bool voicePending,voiceActive;
        CancellationTokenSource call;
        string voiceError="";
        internal string VoiceStatus{
            get{
                if(!HasMini)return "Голосовой чат доступен при запущенном Codex и включённой Mini.";
                if(voicePending)return "Голосовой чат · подключение…";
                if(voiceActive)return "Голосовой чат активен · нажми белый круг, чтобы завершить.";
                if(voiceError!="")return voiceError;
                if(remote.Voice)return "Голосовой чат · использует кнопку Codex.";
                return cli!=null?"Голосовой чат · отдельный сеанс Codex Realtime.":"Голосовой чат сейчас недоступен.";
            }
        }
        int pulseMode;
        void UpdatePulse(bool lit){
            int mode=lit&&HasMini&&SystemParameters.ClientAreaAnimation?(voicePending?1:2):0;
            if(mode==pulseMode)return;
            pulseMode=mode;
            var scale=(ScaleTransform)El<FrameworkElement>("VoiceDot").RenderTransform;
            DoubleAnimation pulse=null;
            if(mode==1){
                pulse=new DoubleAnimation(.96,1.04,TimeSpan.FromMilliseconds(350)){
                    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
                };
            }else if(mode==2){
                pulse=new DoubleAnimation(12d/14,15d/14,TimeSpan.FromMilliseconds(625)){
                    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
                };
            }
            if(pulse!=null){pulse.AutoReverse=true;pulse.RepeatBehavior=RepeatBehavior.Forever;}
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
        }
        void RefreshVoice(){
            bool lit=voicePending||voiceActive;
            UpdatePulse(lit);
            El<FrameworkElement>("VoiceLight").Visibility=ShowIf(lit);
            El<FrameworkElement>("VoiceDot").Visibility=ShowIf(lit);
            El<FrameworkElement>("Wave").Visibility=ShowIf(!lit);
            var button=Btn("Voice");
            button.Tag=lit?"VoiceOn":null;
            button.ToolTip=lit?(voicePending?"Подключение…":"Завершить голосовой чат"):
                remote.Voice?"Начать голосовой чат":"Голосовой чат Codex · микрофон и звук";
            System.Windows.Automation.AutomationProperties.SetName(button,(string)button.ToolTip);
            button.IsEnabled=call!=null||!voicePending;
            Btn("Write").IsHitTestVisible=!lit;
            Btn("Write").Focusable=!lit;
            El<FrameworkElement>("VoiceDivider").Visibility=ShowIf(!lit);
            if(lit)El<FrameworkElement>("ActivityDivider").Visibility=Visibility.Collapsed;
        }
        internal void SyncVoice(){
            if(call==null&&!voicePending)voiceActive=remote.VoiceActive;
        }
        void ToggleVoice(){
            if(smoke||!HasMini)return;
            if(call!=null){StopOwnVoice();return;}
            if(voicePending||busy)return;
            voiceError="";
            bool stop=voiceActive;
            voicePending=true;Refresh();
            int epoch=generation;
            ThreadPool.QueueUserWorkItem(delegate{
                Snapshot state=null;
                string error="";
                bool own=false;
                try{
                    state=desktop.Read();
                    if(state.Microphone==null){
                        if(stop)error="Проверь завершение голосового чата в Codex.";
                        else own=true;
                    }
                    else if(state.VoiceActive==stop && epoch==generation && !closed){
                        // Use the freshly resolved control only. Never retry a toggle
                        // when its result is uncertain, or the second press could hang up.
                        Desktop.Press(state.Microphone);
                        for(int i=0;i<10;i++){
                            Thread.Sleep(260);
                            state=desktop.Read();
                            if(stop?!state.VoiceActive:state.VoiceActive)break;
                        }
                        if(state.VoiceActive==stop)error="Проверь голосовой чат в Codex. Подтверждение не получено.";
                    }
                }catch{error="Codex не подтвердил переключение голоса. Проверь его окно.";}
                Dispatcher.BeginInvoke(new Action(()=>{
                    voicePending=false;
                    if(closed||!HasMini||epoch!=generation)return;
                    if(state!=null)remote=state;
                    if(own&&error==""&&cli!=null&&IsVisible){StartOwnVoice();return;}
                    if(own&&cli==null)error="Голосовой чат недоступен. Проверь установку Codex.";
                    SyncVoice();voiceError=error;
                    if(error!="")Notify(error);else Refresh();
                }));
            });
        }
        void StopOwnVoice(){
            if(call!=null)call.Cancel();
        }
        void StartOwnVoice(){
            if(smoke||call!=null||!HasMini)return;
            string path=cli;
            var cancel=call=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            voicePending=true;Refresh();
            ThreadPool.QueueUserWorkItem(delegate{
                string error="";
                try{
                    using(var api=new QuickChat()){
                        api.Connect(path,cancel.Token);api.NewThread(false);
                        cancel.Token.ThrowIfCancellationRequested();
                        cancel.CancelAfter(TimeSpan.FromMinutes(30));
                        api.Talk(cancel.Token,()=>Dispatcher.BeginInvoke(new Action(()=>{
                            if(closed||cancel.IsCancellationRequested)return;
                            voiceActive=true;voicePending=false;Refresh();
                        })),()=>new PcmDevice());
                    }
                }catch(VoiceDeviceException){error="Не удалось открыть микрофон или динамики. Проверь доступ к ним в Windows.";}
                catch{error="Не удалось подключить голосовой чат Codex. Проверь доступность голоса в приложении.";}
                Dispatcher.BeginInvoke(new Action(()=>{
                    call=null;voicePending=false;voiceActive=false;
                    voiceError=cancel.IsCancellationRequested?"":error;
                    cancel.Dispose();
                    if(!closed){if(voiceError!="")Notify(voiceError);else Refresh();}
                }));
            });
        }
    }

    internal interface IAudio:IDisposable {
        byte[] Capture();
        void Play(byte[] audio,int hz,int channels);
    }
    internal partial class QuickChat {
        // One stdio writer. Wait for the service to accept the session before
        // opening an input device. Audio stays in memory, never in the log.
        internal void Talk(CancellationToken cancel,Action connected,Func<IAudio> device){
            cancel.ThrowIfCancellationRequested();
            int start=++sequence;
            Write(new {id=start,method="thread/realtime/start",@params=new {
                threadId=Id,outputModality="audio",transport=new {type="websocket"},includeStartupContext=false}});
            IAudio sound=null;
            var timeout=DateTime.UtcNow.AddSeconds(25);
            try{
                var next=input.ReadLineAsync();
                while(!cancel.IsCancellationRequested){
                    if(sound==null&&DateTime.UtcNow>timeout)throw new TimeoutException();
                    if(next.Wait(8)){
                        string raw=next.Result;if(raw==null)throw new EndOfStreamException();
                        var msg=json.Deserialize<Map>(raw);
                        string name=Str(msg,"method");
                        if(msg.ContainsKey("error")&&msg["error"]!=null)throw new IOException();
                        if(msg.ContainsKey("id")&&name!=""){
                            Write(new{id=msg["id"],error=new{code=-32601,message="No approvals available in Mini"}});
                            throw new IOException();
                        }
                        var p=Child(msg,"params");
                        if(Str(p,"threadId")==Id){
                            if(name=="thread/realtime/error")throw new IOException();
                            if(name=="thread/realtime/closed"){
                                if(sound==null)throw new IOException();
                                return;
                            }
                            if(name=="thread/realtime/started"&&sound==null){
                                cancel.ThrowIfCancellationRequested();sound=device();connected();
                            }
                            if(name=="thread/realtime/outputAudio/delta"&&sound!=null){
                                var chunk=Child(p,"audio");
                                sound.Play(Convert.FromBase64String(Str(chunk,"data")),Convert.ToInt32(chunk["sampleRate"]),Convert.ToInt32(chunk["numChannels"]));
                            }
                        }
                        next=input.ReadLineAsync();
                    }
                    if(sound!=null&&!cancel.IsCancellationRequested){
                        byte[] bytes=sound.Capture();
                        if(bytes!=null)Write(new{id=++sequence,method="thread/realtime/appendAudio",@params=new{
                            threadId=Id,audio=new{data=Convert.ToBase64String(bytes),sampleRate=24000,numChannels=1,samplesPerChannel=bytes.Length/2,itemId=(string)null}}});
                    }
                }
            }finally{
                if(sound!=null)sound.Dispose();
                try{Write(new{id=++sequence,method="thread/realtime/stop",@params=new{threadId=Id}});}catch(IOException){}catch(ObjectDisposedException){}
            }
        }
    }
}
