using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Rect=System.Windows.Rect;
using System.Windows.Automation;
using ShifrDesk;

namespace MiniLab {
    internal partial class Desktop {
        // The new-thread link populates a draft. Only activate Send in a
        // verified new-chat composer. Never press Enter in the focused app.
        internal static bool NewThreadLabel(string label){
            return label=="Поручите что угодно"||label=="Ask Codex to do anything";
        }
        internal static bool Beside(Rect editor,Rect button){
            if(editor.IsEmpty||button.IsEmpty||editor.Width<=0||editor.Height<=0||button.Width<=0||button.Height<=0)return false;
            double unit=button.Width;
            return Math.Abs(editor.Right-button.Right)<=unit*2 &&
                   button.Top>=editor.Top-unit && Math.Abs(editor.Bottom-button.Top)<=unit*3;
        }
        static bool MainCodexWindow(IntPtr window,int pid){
            if(window==IntPtr.Zero||!IsWindowVisible(window)||
                NativeDock.IsFloatingMoveTarget(unchecked((uint)GetWindowLong(window,-16)),
                    unchecked((uint)GetWindowLong(window,-20)),true))return false;
            int actual;
            GetWindowThreadProcessId(window,out actual);
            if(actual!=pid||pid<=0)return false;
            try{using(var p=Process.GetProcessById(pid)){
                string path=p.MainModule.FileName;
                return !p.HasExited&&Presence.DesktopPath(path,System.IO.File.Exists(
                    System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),"resources","codex.exe")));
            }}catch(InvalidOperationException){return false;}
              catch(System.ComponentModel.Win32Exception){return false;}
              catch(ArgumentException){return false;}
        }
        internal sealed class Submission {
            internal IntPtr Window;
            internal AutomationElement Editor,Button;
            internal ValuePattern Value;
            internal InvokePattern Invoke;
            internal bool Ready(int pid,string message){
                var field=Editor.Current;
                var send=Button.Current;
                return field.IsEnabled&&!field.IsOffscreen&&NewThreadLabel(field.Name)&&
                    field.ClassName.StartsWith("ProseMirror",StringComparison.Ordinal)&&
                    send.IsEnabled&&!send.IsOffscreen&&IsSend(send.Name)&&
                    Beside(field.BoundingRectangle,send.BoundingRectangle)&&
                    Matches(Value.Current.Value,message)&&MainCodexWindow(Window,pid);
            }
        }
        static readonly Condition NewEditors=new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
            new OrCondition(new PropertyCondition(AutomationElement.NameProperty,"Поручите что угодно"),
                new PropertyCondition(AutomationElement.NameProperty,"Ask Codex to do anything")));
        static readonly Condition SendButtons=new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new OrCondition(new[]{"Отправить","Отправить сообщение","Send","Send message"}.Select(n=>
                (Condition)new PropertyCondition(AutomationElement.NameProperty,n)).ToArray()));
        static Submission FindNewComposer(IntPtr w,int pid,string text){
            if(!MainCodexWindow(w,pid))return null;
            var root=AutomationElement.FromHandle(w);
            var editors=root.FindAll(TreeScope.Descendants,NewEditors);
            if(editors.Count!=1)return null;
            var edit=editors[0];
            object value,invoke;
            if(!edit.TryGetCurrentPattern(ValuePattern.Pattern,out value)||
               !Matches(((ValuePattern)value).Current.Value,text))return null;
            var buttons=root.FindAll(TreeScope.Descendants,SendButtons);
            if(buttons.Count!=1||!buttons[0].TryGetCurrentPattern(InvokePattern.Pattern,out invoke))return null;
            var target=new Submission{Window=w,Editor=edit,Button=buttons[0],Value=(ValuePattern)value,Invoke=(InvokePattern)invoke};
            return target.Ready(pid,text)?target:null;
        }
        internal static Submission WaitForNewComposer(int pid,string text,Func<bool> cancelled){
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<6000&&!cancelled()){
                Thread.Sleep(120);
                var windows=new System.Collections.Generic.List<IntPtr>();
                EnumWindows((w,data)=>{if(MainCodexWindow(w,pid))windows.Add(w);return true;},IntPtr.Zero);
                try{
                    Submission match=null;
                    foreach(var w in windows){
                        var candidate=FindNewComposer(w,pid,text);
                        if(candidate==null)continue;
                        if(match!=null)return null;
                        match=candidate;
                    }
                    if(match==null)continue;
                    Thread.Sleep(90);
                    if(!cancelled()&&timer.ElapsedMilliseconds<6000&&match.Ready(pid,text))return match;
                    return null;
                }catch(ElementNotAvailableException){}catch(COMException){}
            }
            return null;
        }
        internal static string SubmitOnce(Func<bool> ready,Action send){
            if(!ready())return "Не удалось проверить чат Codex. Текст остался в поле ввода.";
            // Never repeat an invocation, even if UI Automation loses the
            // button while Codex switches to the running conversation.
            try{send();return "";}
            catch(Exception){return "Проверь отправку в Codex. Повторно текст не отправлялся.";}
        }
        static string SendMain(string text,int pid,Func<bool> cancelled){
            if(cancelled())return "Отправка отменена.";
            Launch(PetCodexBridge.BuildUri(text));
            var target=WaitForNewComposer(pid,text,cancelled);
            return SubmitOnce(()=>target!=null&&!cancelled()&&target.Ready(pid,text),()=>target.Invoke.Invoke());
        }
    }
}
