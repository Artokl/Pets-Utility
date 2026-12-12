using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;
using ShifrDesk;

namespace MiniLab {
    internal enum CheckState { Idle, Checking, Starting, Missing, Failed, TimedOut }

    internal static class CodexStartup {
        const string StoreApp="OpenAI.Codex_2p2nqsd0c76g0!App";

        internal static ProcessStartInfo StoreTarget(string appId){
            if(!String.Equals(appId,StoreApp,StringComparison.OrdinalIgnoreCase))return null;
            // Launch the installed desktop app itself, without creating a chat.
            return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                @"shell:AppsFolder\"+StoreApp){UseShellExecute=false};
        }

        internal static ProcessStartInfo FileTarget(string path,Func<string,bool> exists){
            if(String.IsNullOrWhiteSpace(path))return null;
            path=path.Trim().Trim('"');
            if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||!exists(path))return null;
            string dir=Path.GetDirectoryName(path);
            if(String.IsNullOrEmpty(dir)||!Presence.DesktopPath(path,exists(Path.Combine(dir,"resources","codex.exe"))))return null;
            return new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=dir};
        }

        internal static ProcessStartInfo Find(){
            if(CodexIntegration.InstalledPackage(StoreApp))return StoreTarget(StoreApp);
            var registered=FileTarget(CodexIntegration.Association(2),File.Exists);
            if(registered!=null)return registered;
            foreach(var hive in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"}){
                string key=hive+@"\Software\Microsoft\Windows\CurrentVersion\App Paths\Codex.exe";
                var target=FileTarget(Registry.GetValue(key,"",null) as string,File.Exists);
                if(target!=null)return target;
            }
            foreach(var root in new[]{
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs"),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)}){
                var target=FileTarget(Path.Combine(root,"Codex","Codex.exe"),File.Exists);
                if(target!=null)return target;
            }
            return null;
        }

        internal static CheckState Run(Func<Presence> probe,Func<ProcessStartInfo> find,
            Action<ProcessStartInfo> launch,out Presence current){
            current=null;
            try{
                current=probe();
                if(current.Running)return CheckState.Idle;
                var target=find();
                // The user might have started Codex during installation lookup.
                current=probe();
                if(current.Running)return CheckState.Idle;
                if(target==null)return CheckState.Missing;
                launch(target);
                return CheckState.Starting;
            }catch(Exception){return CheckState.Failed;}
        }
    }

    internal partial class MiniWindow {
        internal CheckState checkState;
        int checkNumber;
        DateTime startDeadline;
        internal bool CheckPending{get{return checkState==CheckState.Checking||checkState==CheckState.Starting;}}
        internal void CheckNow(){
            if(closed||suspended||CheckPending)return;
            checkNumber++;
            checkState=CheckState.Checking;
            RefreshPanel();
            ThreadPool.QueueUserWorkItem(delegate{
                Presence current;
                var result=CodexStartup.Run(()=>Presence.Read(),CodexStartup.Find,info=>{
                    if(smoke)return;
                    if(Volatile.Read(ref closed)||Volatile.Read(ref suspended))throw new OperationCanceledException();
                    using(var process=Process.Start(info)){}
                },out current);
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(closed)return;
                    checkState=result;
                    ScheduleProbe();
                    if(current!=null){
                        // The button already checked twice before reporting absence.
                        misses=1;
                        ApplyPresence(current);
                    }
                    switch(result){
                        case CheckState.Starting:
                            startDeadline=DateTime.UtcNow.AddSeconds(25);
                            Note("Запрошен запуск Codex");break;
                        case CheckState.Missing:Note("Приложение Codex не найдено");break;
                        case CheckState.Failed:Note("Не удалось проверить или запустить Codex");break;
                        default:Note("Подключение к Codex проверено");break;
                    }
                    RefreshPanel();
                }));
            });
        }
    }
}
