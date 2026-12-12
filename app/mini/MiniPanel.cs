using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using MiniLab;

namespace ShifrDesk {
    public partial class Host {
        internal MiniLab.MiniWindow Mini;
        internal void FlushMini(){
            save.Stop();
#if MINI_LAB
            Config.AutoCheckUpdates=false;
#endif
            try{Config.Save(Path.Combine(Root,"settings.json"));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    public partial class ControlWindow {
        TextBlock presenceTitle,presenceText,miniTitle,miniDetail,screenName,lastChange,indicator;
        Border light;
        CheckBox miniEnabled;
        Button checkCodex;
        bool updatingPanel;
        internal void ConfigureMini(){
            using(var stream=File.OpenRead(Path.Combine(h.Root,"assets","theme.xaml")))
                Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
#if MINI_LAB
            Title="Pets Utility · Mini Lab 9";
            nav["Обновления"].Visibility=Visibility.Collapsed;
#endif
            petVisibilityButton.ToolTip="Показать или скрыть питомца вместе с Mini";
#if MINI_LAB
            Navigate("Связка с Codex");
#else
            Navigate("Обзор");
#endif
        }
        internal void OpenConnection(){Navigate("Связка с Codex");}
        CheckBox Preference(string label,string caption,Action<bool> apply){
            var box=new CheckBox{Content=label,FontSize=15,Foreground=Brushes.White,Margin=new Thickness(0,0,0,6),ToolTip=caption};
            box.Click+=delegate{if(!updatingPanel)apply(box.IsChecked==true);};
            return box;
        }
        void MiniConnectionPage(){
            TitleBlock("Связка с Codex","Питомец, кнопки и карточки активности перемещаются в одном окне.");
            var status=U.Stack();
            var row=new DockPanel();
            var check=checkCodex=U.Button("Проверить сейчас",()=>h.Mini.CheckNow());
            check.ToolTip="Проверить подключение и запустить Codex, если он установлен и закрыт";
            check.VerticalAlignment=VerticalAlignment.Center;check.Margin=new Thickness(16,0,0,0);
            DockPanel.SetDock(check,Dock.Right);row.Children.Add(check);
            indicator=U.Text("",16);indicator.Margin=new Thickness();indicator.HorizontalAlignment=HorizontalAlignment.Center;indicator.VerticalAlignment=VerticalAlignment.Center;
            light=new Border{Child=indicator,CornerRadius=new CornerRadius(14),Width=28,Height=28,Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Center};
            row.Children.Add(light);
            var connection=U.Stack();
            presenceTitle=U.Text("",18);presenceTitle.FontWeight=FontWeights.SemiBold;
            presenceText=U.Text("",13,"#ADA8BB");presenceText.Margin=new Thickness();
            connection.Children.Add(presenceTitle);connection.Children.Add(presenceText);
            row.Children.Add(connection);status.Children.Add(row);body.Children.Add(U.Card(status));

            var settings=U.Stack();
            var line=new DockPanel();
            miniTitle=U.Text("",12,"#BEABFF");miniTitle.Margin=new Thickness(12,2,0,0);
            DockPanel.SetDock(miniTitle,Dock.Right);line.Children.Add(miniTitle);
            miniEnabled=Preference("Показывать Mini, пока запущен Codex","Подключение в том числе в трее",v=>h.Mini.SetEnabled(v));
            line.Children.Add(miniEnabled);settings.Children.Add(line);
            settings.Children.Add(U.Text("Если закрыть Codex полностью, останется только питомец. При следующем запуске кнопки вернутся автоматически.",13,"#AAA6B7"));
            settings.Children.Add(new Border{Height=1,Background=U.Brush("#323340"),Margin=new Thickness(0,9,0,16)});
            settings.Children.Add(U.Text("Карандаш начинает новый чат. Кнопка ↵ на карточке открывает поле «Продолжить» для ответа в этот чат. Нажми Enter для отправки.",13,"#AAA6B7"));
            miniDetail=U.Text("",13,"#C5B6FF");miniDetail.Margin=new Thickness(0,8,0,0);settings.Children.Add(miniDetail);
            body.Children.Add(U.Card(settings));

            var screens=U.Stack();
            var displayRow=new DockPanel();
            var restore=U.Button("Вернуть на основной экран",()=>{if(!h.PetVisible)h.TogglePet();h.Mini.Restore(true);RefreshMiniConnection();});
            restore.Margin=new Thickness(14,0,0,0);restore.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(restore,Dock.Right);displayRow.Children.Add(restore);
            var info=U.Stack();info.Children.Add(U.Text("Расположение",17));
            screenName=U.Text("",13,"#CDBFFF");info.Children.Add(screenName);displayRow.Children.Add(info);
            screens.Children.Add(displayRow);
            screens.Children.Add(U.Text("После сна Mini проверит положение. Если отключить текущий монитор, питомец перейдёт на доступный. Подключение нового экрана не сдвинет питомца.",13,"#AAA6B7"));
            lastChange=U.Text("",12,"#9691A4");lastChange.Margin=new Thickness(0,8,0,0);
            screens.Children.Add(lastChange);body.Children.Add(U.Card(screens));
            RefreshMiniConnection();
        }
        void RefreshMiniConnection(){
            var mini=h.Mini;
            if(mini==null||page!="Связка с Codex"||lastChange==null)return;
            bool on=mini.Connected;
            presenceTitle.Text=on?"Codex запущен":"Codex закрыт";
            presenceText.Text=on?"Подключение сохраняется при сворачивании в трей.":"Нажми «Проверить сейчас», чтобы запустить Codex.";
            checkCodex.IsEnabled=!mini.CheckPending;
            switch(mini.checkState){
                case CheckState.Checking:
                    presenceTitle.Text="Проверяю Codex…";
                    presenceText.Text="Ищу запущенное приложение и проверяю установку.";break;
                case CheckState.Starting:
                    presenceTitle.Text="Запускаю Codex…";
                    presenceText.Text="Жду, когда приложение откроется.";break;
                case CheckState.Missing:
                    presenceTitle.Text="Codex не установлен";
                    presenceText.Text="Установи настольное приложение Codex и повтори проверку.";break;
                case CheckState.Failed:
                    presenceTitle.Text="Не удалось проверить или запустить Codex";
                    presenceText.Text="Попробуй открыть Codex через меню «Пуск».";break;
                case CheckState.TimedOut:
                    presenceTitle.Text="Codex пока не запустился";
                    presenceText.Text="Приложение установлено. Mini продолжает ждать подключения.";break;
            }
            indicator.Text=mini.CheckPending?"…":on?"✓":"×";
            indicator.Foreground=U.Brush(mini.CheckPending?"#CDBFFF":on?"#7BE6AA":"#FFA4AE");
            light.Background=U.Brush(mini.CheckPending?"#382F4E":on?"#1D4834":"#552B37");
            updatingPanel=true;
            miniEnabled.IsChecked=mini.Opt.MiniEnabled;
            updatingPanel=false;
            miniTitle.Text=!h.PetVisible?"Скрыто":mini.HasMini?"Mini на экране":"Только питомец";
            miniDetail.Text=mini.VoiceStatus;
            screenName.Text=mini.ScreenText+"    ·    Экранов: "+mini.ScreenCount;
            lastChange.Text=mini.Recent;
        }
    }
}

namespace MiniLab {
    internal partial class MiniWindow {
        internal void OpenPanel(){
            if(h.Panel==null){h.Panel=new ShifrDesk.ControlWindow(h);h.Panel.ConfigureMini();}
            h.ShowPanel();
        }
    }
}
