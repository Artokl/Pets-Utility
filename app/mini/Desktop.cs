using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using ShifrDesk;

namespace MiniLab {
    internal class Card {
        public string Title, Detail, Id, Status, Turn;
        public bool Read;
        public AutomationElement Open, Reply;
        public string Key {get{return Id ?? Title;}}
        public string NoticeKey {get{return Key+"|"+(Turn??"")+"|"+(Busy?"busy":Waiting?"waiting":"done");}}
        public bool Busy, Failed, Waiting;
    }
    internal class Snapshot {
        public bool Available, Voice,VoiceActive;
        public string Accent;
        public AutomationElement Editor, Microphone;
        public List<Card> Cards = new List<Card>();
    }
    // Only accessibility actions on verified Codex windows.
    // No focus-dependent keystrokes or synthetic clicks by screen position.
    internal partial class Desktop {
        delegate bool Visitor(IntPtr w,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visitor callback,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w,out int pid);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w,int index);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public static bool MainWindowFocused(){
            var w=GetForegroundWindow();
            if(w==IntPtr.Zero || NativeDock.IsFloatingMoveTarget(unchecked((uint)GetWindowLong(w,-16)),
                unchecked((uint)GetWindowLong(w,-20)),true))return false;
            int pid;GetWindowThreadProcessId(w,out pid);
            try{using(var p=Process.GetProcessById(pid)){
                return (p.ProcessName=="ChatGPT"||p.ProcessName=="Codex") &&
                    p.MainModule.FileName.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0;
            }}catch{return false;}
        }
        IntPtr hint;
        public Desktop(long handle){hint=new IntPtr(handle);}
        static bool Candidate(IntPtr w){
            int pid;
            if(w==IntPtr.Zero || !IsWindowVisible(w) || !NativeDock.IsFloatingMoveTarget(
                unchecked((uint)GetWindowLong(w,-16)),unchecked((uint)GetWindowLong(w,-20)),true))return false;
            GetWindowThreadProcessId(w,out pid);
            try{using(var p=Process.GetProcessById(pid)){
                return (p.ProcessName=="ChatGPT" || p.ProcessName=="Codex") &&
                    p.MainModule.FileName.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0;
            }}catch{return false;}
        }
        static readonly Condition Controls = new OrCondition(new []{ControlType.Edit,ControlType.Button,ControlType.Image,ControlType.ListItem}
            .Select(t=>(Condition)new PropertyCondition(AutomationElement.ControlTypeProperty,t)).ToArray());
        static bool NewChat(string name){return name=="Начать новый чат" || name=="Start new chat" || name=="Start a new chat";}
        internal static bool EndVoice(string n){
            return n=="Завершить голосовой чат"||n=="Остановить голосовой чат"||n=="Закончить голосовой чат"||
                n=="Завершить разговор"||n=="Отключиться от голосового чата"||n=="End voice chat"||n=="Stop voice chat"||n=="End voice conversation"||
                n=="Завершить голосовой режим"||n=="Выйти из голосового чата"||n=="End voice mode"||n=="Leave voice chat";
        }
        static bool IsVoice(string n){return n=="Начать голосовой чат"||n=="Start voice chat"||n=="Start a voice chat"||EndVoice(n);}
        static bool IsSend(string n){return n=="Отправить сообщение" || n=="Send message" || n=="Send" || n=="Отправить";}
        static IEnumerable<AutomationElement> Items(IntPtr w){
            return AutomationElement.FromHandle(w).FindAll(TreeScope.Descendants,Controls).Cast<AutomationElement>();
        }
        static string ReplyTitle(string name){
            if(name.StartsWith("Ответить на «") && name.EndsWith("»"))return name.Substring(13,name.Length-14);
            if(name.StartsWith("Reply to "))return name.Substring(9).Trim('“','”','"');
            return "";
        }
        internal static string Caption(string title,string status,string visibleText,string accessible){
            // The list item contains the exact on-screen text. The accessible name
            // also has a spoken state and punctuation not present on screen.
            if(!String.IsNullOrEmpty(visibleText)&&visibleText.StartsWith(title,StringComparison.Ordinal)){
                var text=visibleText.Substring(title.Length).Trim();
                if(text.Length>0)return text;
            }
            string detail=accessible.Substring(title.Length).TrimStart(' ','.',',','·');
            if(!String.IsNullOrEmpty(status)&&detail.StartsWith(status,StringComparison.OrdinalIgnoreCase))
                detail=detail.Substring(status.Length).TrimStart(' ','.',',','·');
            return String.IsNullOrEmpty(detail)?status:detail;
        }
        static Snapshot Inspect(IntPtr w){
            var snap=new Snapshot();
            AutomationElement main=null;
            Card current=null;
            string status="",row="";
            foreach(var item in Items(w)){
                var a=item.Current;
                string n=a.Name??"";
                if(a.ControlType==ControlType.ListItem){row=n;main=null;status="";current=null;continue;}
                if(a.ControlType==ControlType.Edit && a.ClassName.StartsWith("ProseMirror") && NewChat(n))snap.Editor=item;
                if(a.ControlType==ControlType.Image && n!="")status=n;
                if(a.ControlType!=ControlType.Button)continue;
                if(IsVoice(n)){
                    snap.Microphone=item;snap.Voice=true;
                    object toggle;
                    snap.VoiceActive=EndVoice(n)||(item.TryGetCurrentPattern(TogglePattern.Pattern,out toggle)&&
                        ((TogglePattern)toggle).Current.ToggleState==ToggleState.On);
                }
                bool collapsed=n.StartsWith("Показать активность")||n.StartsWith("Show activity");
                if(NewChat(n)||IsVoice(n)||n=="Скрыть активность"||collapsed||n=="Hide activity")
                    snap.Available=true;
                if(collapsed)snap.Accent=MiniAccent.FromCounter(w,a.BoundingRectangle);
                if(row!=""&&main==null){main=item;continue;}
                string title=ReplyTitle(n);
                if(main!=null && title!="" && main.Current.Name.StartsWith(title,StringComparison.Ordinal)){
                    string detail=Caption(title,status,row,main.Current.Name);
                    string kind=status.ToLowerInvariant();
                    current=new Card{Title=title,Detail=detail,Status=status,
                        Open=main,Reply=item,Busy=kind.Contains("выполня")||kind.Contains("running")||kind.Contains("работает"),
                        Waiting=kind.Contains("input")||kind.Contains("треб")||kind.Contains("ожида"),
                        Failed=kind.Contains("blocked")||kind.Contains("failed")||kind.Contains("ошиб")||kind.Contains("заблок")||
                            kind.Contains("не удалось")||kind.Contains("прерван")||kind.Contains("сбой")};
                    snap.Cards.Add(current);
                    status="";
                }
            }
            return snap;
        }
        public Snapshot Read(){
            var candidates=new List<IntPtr>();
            if(Candidate(hint))try{
                var first=Inspect(hint);if(first.Available)return first;
            }catch(ElementNotAvailableException){}catch(COMException){}
            EnumWindows((w,data)=>{if(w!=hint && Candidate(w))candidates.Add(w);return true;},IntPtr.Zero);
            foreach(var w in candidates)try{
                var result=Inspect(w);
                if(result.Available){hint=w;return result;}
            }catch(ElementNotAvailableException){}catch(COMException){}
            return new Snapshot();
        }
        public static string Link(string id){
            Guid value;
            if(!Guid.TryParseExact(id,"D",out value))throw new ArgumentException();
            return "codex://threads/"+value.ToString("D");
        }
        public static void Launch(string uri){
            if(!CodexIntegration.Probe().CanOpen)throw new InvalidOperationException("Ссылка Codex недоступна");
            Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});
        }
        public static void Press(AutomationElement item){
            if(item==null || !item.Current.IsEnabled)throw new InvalidOperationException();
            object pattern;
            if(item.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))((InvokePattern)pattern).Invoke();
            else ((TogglePattern)item.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
        }
        internal static bool SameTurn(Card card,string selected,ActivityState state){
            return card.Busy && !String.IsNullOrEmpty(card.Id) && card.Id==selected &&
                state.Active && !String.IsNullOrEmpty(card.Turn) && state.TurnId==card.Turn;
        }
        // Never stop a different chat after a foreground change or a new turn.
        // Only a unique, visible button beside the main Codex editor qualifies.
        public string StopTurn(Card card,string home){
            var button=FindStop(card,home);
            if(button==null)return "Открой нужный чат и нажми «Остановить» в Codex.";
            Press(button);return "";
        }
        internal static AutomationElement FindStop(Card card,string home){
            const AutomationElement unavailable=null;
            if(String.IsNullOrEmpty(card.Id)||String.IsNullOrEmpty(card.Turn))return unavailable;
            string path;
            if(!new ActiveChat().Resolve(home,out path)||String.IsNullOrEmpty(path)||
                !ActiveChat.MainChat(path,card.Id))return unavailable;
            using(var journal=new RolloutReader(path)){
                journal.Poll();
                if(!SameTurn(card,ActiveChat.Id(DesktopRoute.Read(home)),journal.State))return unavailable;
                var windows=new List<IntPtr>();
                EnumWindows((w,data)=>{
                    if(!IsWindowVisible(w)||NativeDock.IsFloatingMoveTarget(unchecked((uint)GetWindowLong(w,-16)),
                        unchecked((uint)GetWindowLong(w,-20)),true))return true;
                    int pid;GetWindowThreadProcessId(w,out pid);
                    try{using(var p=Process.GetProcessById(pid)){
                        if((p.ProcessName=="ChatGPT"||p.ProcessName=="Codex") &&
                            p.MainModule.FileName.IndexOf(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0)windows.Add(w);
                    }}catch{}
                    return true;
                },IntPtr.Zero);
                if(windows.Count!=1)return unavailable;
                var root=AutomationElement.FromHandle(windows[0]);
                var matches=root.FindAll(TreeScope.Descendants,new AndCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                    new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Остановить"),
                        new PropertyCondition(AutomationElement.NameProperty,"Stop"))));
                if(matches.Count!=1||matches[0].Current.IsOffscreen)return unavailable;
                var edits=root.FindAll(TreeScope.Descendants,new AndCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
                    new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Работайте с Codex"),
                        new PropertyCondition(AutomationElement.NameProperty,"Work with Codex"))));
                if(edits.Count!=1||edits[0].Current.IsOffscreen)return unavailable;
                var field=edits[0].Current.BoundingRectangle;
                var stop=matches[0].Current.BoundingRectangle;
                if(stop.IsEmpty||field.IsEmpty||Math.Abs(stop.Right-field.Right)>90||Math.Abs(stop.Top-field.Bottom)>150)return unavailable;
                journal.Poll();
                if(journal.Error!=""||!SameTurn(card,ActiveChat.Id(DesktopRoute.Read(home)),journal.State))return unavailable;
                return matches[0];
            }
        }
        public static bool Matches(string current,string message){
            return !String.IsNullOrWhiteSpace(message) && (current??"").Replace("\r","").Trim()==message.Replace("\r","").Trim();
        }
        // ValuePattern may make the floating composer re-render. Verify the fresh editor
        // and send button together. Never retry an uncertain submission or replace a draft.
        public string Send(string text,int pid,Func<bool> cancelled){
            if(String.IsNullOrWhiteSpace(text)||pid<=0||cancelled())return "Отправка отменена.";
            var editor=Read().Editor;
            if(editor==null)return SendMain(text,pid,cancelled);
            if(cancelled())return "Отправка отменена.";
            var value=(ValuePattern)editor.GetCurrentPattern(ValuePattern.Pattern);
            if(!String.IsNullOrWhiteSpace(value.Current.Value))return "В Mini уже есть черновик. Я его сохранил.";
            value.SetValue(text);
            for(int i=0;i<8;i++){
                Thread.Sleep(120);
                if(!Candidate(hint))break;
                var all=Items(hint).ToList();
                var send=all.SingleOrDefault(x=>x.Current.ControlType==ControlType.Button&&IsSend(x.Current.Name));
                if(send==null||!send.Current.IsEnabled)continue;
                var edit=all.SingleOrDefault(x=>x.Current.ControlType==ControlType.Edit&&x.Current.ClassName.StartsWith("ProseMirror")&&NewChat(x.Current.Name));
                if(edit==null||!Matches(((ValuePattern)edit.GetCurrentPattern(ValuePattern.Pattern)).Current.Value,text))break;
                return SubmitOnce(()=>!cancelled()&&Candidate(hint)&&send.Current.IsEnabled,()=>Press(send));
            }
            return "Проверь черновик в родной Mini. Отправка не подтверждена.";
        }
    }
}
