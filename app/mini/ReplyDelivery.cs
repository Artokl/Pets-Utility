using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using ShifrDesk;

namespace MiniLab {
    internal partial class Desktop {
        static readonly Condition ChatEditors=new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Работайте с Codex"),
                new PropertyCondition(AutomationElement.NameProperty,"Work with Codex")));
        static readonly string[] ReplyActions={"Отправить","Отправить сообщение","Скорректировать","Добавить в очередь",
            "Поставить в очередь","Send","Send message","Steer","Queue","Queue message"};
        static readonly Condition ReplyButtons=new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new OrCondition(ReplyActions.Select(label=>(Condition)new PropertyCondition(AutomationElement.NameProperty,label)).ToArray()));
        internal static bool ReplyRoute(string id,string route){
            Guid parsed;
            return Guid.TryParseExact(id,"D",out parsed)&&parsed!=Guid.Empty&&
                ActiveChat.Id(route)==parsed.ToString("D");
        }
        internal static bool ReplyAction(string name){return ReplyActions.Contains(name);}
        static bool Selected(string id,string home){
            try{return ReplyRoute(id,DesktopRoute.Read(home));}catch{return false;}
        }
        static IntPtr SingleChatWindow(int pid){
            var windows=new System.Collections.Generic.List<IntPtr>();
            EnumWindows((w,data)=>{if(MainCodexWindow(w,pid))windows.Add(w);return true;},IntPtr.Zero);
            return windows.Count==1?windows[0]:IntPtr.Zero;
        }
        internal sealed class ChatInput {
            internal IntPtr Window;
            internal AutomationElement Editor,Button;
            internal ValuePattern Value;
            internal InvokePattern Invoke;
            internal bool Ready(string id,string text,int pid,string home){
                var field=Editor.Current;
                var button=Button.Current;
                return field.IsEnabled&&!field.IsOffscreen&&field.ClassName.StartsWith("ProseMirror")&&
                    (field.Name=="Работайте с Codex"||field.Name=="Work with Codex")&&
                    button.IsEnabled&&!button.IsOffscreen&&ReplyAction(button.Name)&&
                    Beside(field.BoundingRectangle,button.BoundingRectangle)&&
                    Matches(Value.Current.Value,text)&&SingleChatWindow(pid)==Window&&Selected(id,home);
            }
        }
        // Only the desktop editor of an existing conversation qualifies here.
        // The new-chat composer and the floating windows use different labels.
        internal static ChatInput FindChatInput(int pid,bool needButton){
            var w=SingleChatWindow(pid);
            if(w==IntPtr.Zero)return null;
            var root=AutomationElement.FromHandle(w);
            var editors=root.FindAll(TreeScope.Descendants,ChatEditors);
            if(editors.Count!=1)return null;
            var edit=editors[0];var field=edit.Current;
            object value,invoke;
            if(!field.IsEnabled||field.IsOffscreen||!field.ClassName.StartsWith("ProseMirror")||
               !edit.TryGetCurrentPattern(ValuePattern.Pattern,out value))return null;
            var target=new ChatInput{Window=w,Editor=edit,Value=(ValuePattern)value};
            if(target.Value.Current.IsReadOnly)return null;
            if(!needButton)return target;
            var buttons=root.FindAll(TreeScope.Descendants,ReplyButtons).Cast<AutomationElement>()
                .Where(b=>!b.Current.IsOffscreen&&b.Current.IsEnabled&&Beside(field.BoundingRectangle,b.Current.BoundingRectangle)).ToList();
            if(buttons.Count!=1||!buttons[0].TryGetCurrentPattern(InvokePattern.Pattern,out invoke))return null;
            target.Button=buttons[0];target.Invoke=(InvokePattern)invoke;
            return target;
        }
        // A card seen only through native accessibility has no thread ID.
        // Open that exact native row and verify the selected journal before
        // touching the desktop editor. Never resolve a destination by title alone.
        string OpenNativeCard(Card card,string home,Func<bool> cancelled){
            if(card.Open==null||cancelled())return null;
            var matches=Read().Cards.Where(c=>c.Title==card.Title).ToList();
            if(matches.Count!=1||!Automation.Compare(card.Open,matches[0].Open)||cancelled())return null;
            Press(matches[0].Open);
            using(var activity=new Activity(home)){
                var timer=Stopwatch.StartNew();
                while(!cancelled()&&timer.ElapsedMilliseconds<5000){
                    Thread.Sleep(220);
                    var view=activity.Poll(false);
                    if(view.Cards.Any(c=>c.Id==view.Id&&c.Title==card.Title)&&Selected(view.Id,home))return view.Id;
                }
            }
            return null;
        }
        internal string ContinueChat(Card card,string text,int pid,string home,Func<bool> cancelled){
            const string mismatch="Не удалось проверить нужный чат. Ответ сохранён в Mini.";
            const string pending="Проверь текст в Codex. Автоматическая отправка остановлена.";
            if(pid<=0||cancelled()||string.IsNullOrWhiteSpace(text))return mismatch;
            string id=card.Id;
            if(String.IsNullOrEmpty(id))id=OpenNativeCard(card,home,cancelled);
            if(String.IsNullOrEmpty(id)||cancelled())return mismatch;
            if(!Selected(id,home)||SingleChatWindow(pid)==IntPtr.Zero)Launch(Link(id));
            var timer=Stopwatch.StartNew();
            ChatInput input=null;
            while(!cancelled()&&timer.ElapsedMilliseconds<6000){
                if(Selected(id,home)){
                    input=FindChatInput(pid,false);
                    if(input!=null)break;
                }
                Thread.Sleep(160);
            }
            if(input==null)return mismatch;
            Thread.Sleep(180);
            if(cancelled()||!Selected(id,home)||SingleChatWindow(pid)!=input.Window)return mismatch;
            if(!String.IsNullOrWhiteSpace(input.Value.Current.Value))return "В чате есть черновик. Сначала проверь его в Codex.";
            if(cancelled()||!Selected(id,home))return mismatch;
            input.Value.SetValue(text);
            timer.Restart();
            while(!cancelled()&&timer.ElapsedMilliseconds<3500){
                Thread.Sleep(140);
                if(!Selected(id,home))return pending;
                var target=FindChatInput(pid,true);
                if(target==null)continue;
                if(target.Window!=input.Window||!target.Ready(id,text,pid,home)||cancelled())return pending;
                return SubmitOnce(()=>!cancelled()&&target.Ready(id,text,pid,home),()=>target.Invoke.Invoke());
            }
            return pending;
        }
    }
}
