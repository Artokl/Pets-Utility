using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MiniLab;

namespace ShifrDesk {
    internal static class MiniReleaseTests {
        public static void Run(Action<bool,string> check){
            if(Application.Current==null)new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var host=new Host();
            host.Config.AutoCheckUpdates=true;
            host.ShowWhatsNew=true;
            var mini=new MiniWindow(host,true);
            var panel=host.Panel=new ControlWindow(host);
            try{
                panel.ConfigureMini();
                check(host.Config.AutoCheckUpdates&&host.ShowWhatsNew,"Release keeps updates and release notes enabled");
                check(panel.Title=="Pets Utility"&&mini.Title=="Pets Utility","Release branding");
                check(Path.GetFileName(host.TrayIconPath)=="pets-utility-desktop.ico","Release uses dark tray icon");
                check(!host.UseNativeDock&&host.Mini==mini,"Release uses integrated Mini");
                panel.OpenConnection();
                mini.Restore(true);
                var pill=(Border)mini.Root.FindName("Pill");
                mini.Refresh();
                check(!mini.HasMini&&pill.Visibility==Visibility.Collapsed,"Disconnected pet has no Mini");
                mini.ApplyPresence(new Presence{Pid=1});
                check(mini.HasMini&&pill.Visibility==Visibility.Visible,"Mini attaches without native dock");
                mini.local.Cards.Add(new Card{Id=Guid.NewGuid().ToString(),Title="Задача",Busy=true,Detail="Думаю"});
                mini.Refresh();
                var cards=(StackPanel)mini.Root.FindName("Cards");
                var actions=(StackPanel)((Grid)cards.Children[0]).Children[2];
                ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                check(((Border)mini.Root.FindName("ReplyField")).Visibility==Visibility.Visible,"Inline reply in release");
                check(UpdateInstaller.Replaceable("assets/pets-utility-desktop.ico")&&!UpdateInstaller.Replaceable("position.json"),
                    "Update installs tray artwork and preserves the Mini position");
            }finally{
                host.Exiting=true;panel.Close();mini.Close();host.Reader.Dispose();
            }
        }
    }
}
