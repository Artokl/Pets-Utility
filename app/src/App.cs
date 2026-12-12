using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Xml;
using System.Windows.Markup;
using System.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace ShifrDesk {
 public class Atlas {
  public ImageSource[,] Frames;public int Rows;public string PathValue;public bool StaticWorkingBase {get;private set;}
  public void Load(string path){var b=new BitmapImage();b.BeginInit();b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;b.CacheOption=BitmapCacheOption.OnLoad;b.UriSource=new Uri(System.IO.Path.GetFullPath(path));b.EndInit();b.Freeze();
   if(b.PixelWidth!=1536||(b.PixelHeight!=2288&&b.PixelHeight!=1872))throw new Exception("Нужен PNG/WebP-атлас 1536 × 2288 или 1536 × 1872. Для Windows рекомендуется PNG.");
   Rows=b.PixelHeight/208;Frames=new ImageSource[Rows,8];for(int r=0;r<Rows;r++)for(int c=0;c<8;c++){var f=new CroppedBitmap(b,new Int32Rect(c*192,r*208,192,208));f.Freeze();Frames[r,c]=f;}PathValue=path;StaticWorkingBase=WorkingBaseIsStatic();
  }
  public ImageSource Frame(string key,double elapsed){var info=AnimationInfo.Find(key);int total=info.Durations.Sum();int phase=(int)(elapsed%total);int i=0;while(i<info.Count-1&&phase>=info.Durations[i]){phase-=info.Durations[i];i++;}return Frames[info.Row,i];}
  public ImageSource Look(int angle){int k=((angle%16)+16)%16;return Rows>=11?Frames[9+k/8,k%8]:Frames[0,0];}
  public bool WorkingBaseIsStatic(){byte[] first=Pixels((BitmapSource)Frames[7,0]);for(int i=1;i<6;i++){byte[] frame=Pixels((BitmapSource)Frames[7,i]);for(int p=124*192*4;p<first.Length;p++)if(frame[p]!=first[p])return false;}return true;}
  static byte[] Pixels(BitmapSource source){var b=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);byte[] bytes=new byte[192*208*4];b.CopyPixels(bytes,192*4,0);return bytes;}
 }
 public partial class Host {
  public string Root=AppDomain.CurrentDomain.BaseDirectory;public Settings Config;public AnimationStore Extras;public RuleClock Rules=new RuleClock();public Atlas Art=new Atlas();public RolloutReader Reader;public PetLibrary Library;string selectedArtStamp;
  public PetWindow Pet;public ControlWindow Panel;public ObservableCollection<string> Events=new ObservableCollection<string>();
  ActiveChat activeChat=new ActiveChat();int chatReadFailures;public string ChatStatus="";
  public CodexAvailability Codex;public bool UseNativeDock{get{return Mini==null&&CodexIntegration.UseNativeDock(Config,Codex);}}
  public bool ShowWhatsNew;public NativeDock Dock=new NativeDock();public string DockCaptureStatus="";
  public string ManualAnimation=null,ManualTitle="";public DateTime ManualUntil;public bool PetVisible=true;public DateTime Boot=DateTime.UtcNow;
  DispatcherTimer save=new DispatcherTimer();Forms.NotifyIcon tray;public bool Exiting;
  public Host(){Codex=CodexIntegration.Probe();Config=Settings.Load(System.IO.Path.Combine(Root,"settings.json"));ShowWhatsNew=UpdateExperience.BeginVersion(Config,ProductInfo.Version);Library=new PetLibrary(Root);Extras=new AnimationStore(Root);var selected=Library.Find(Config.SelectedPetId);if(selected==null&&String.IsNullOrEmpty(Config.SelectedPetId)){selected=Library.Entries.FirstOrDefault(e=>e.Name==Config.PetName);if(selected!=null)Config.SelectedPetId=selected.Id;}Art.Load(selected==null?System.IO.Path.Combine(Root,"assets/spritesheet.png"):selected.FullPath);selectedArtStamp=SelectedArtStamp();
   if(String.IsNullOrEmpty(Config.SourcePath)||!File.Exists(Config.SourcePath)){var sources=RolloutReader.RecentSources(CodexHome());if(sources.Count>0)Config.SourcePath=sources[0];}
   SetSource(Config.FollowActiveChat?"":Config.SourcePath);save.Interval=TimeSpan.FromMilliseconds(500);save.Tick+=delegate{save.Stop();try{Config.Save(System.IO.Path.Combine(Root,"settings.json"));}catch(Exception e){AddEvent("Настройки",e.Message);}};
  }
  public string CodexHome(){string env=Environment.GetEnvironmentVariable("CODEX_HOME");return String.IsNullOrWhiteSpace(env)?System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"):env;}
  public void Start(){
   var mini=new MiniLab.MiniWindow(this,false);
   mini.Show();
   mini.OpenPanel();
   tray=mini.Tray;
   tray.BalloonTipClicked+=delegate{ShowPanel();Panel.OpenUpdates();};
   Panel.StartUpdateMonitoring();
   Save();
   AddEvent("Готово","Питомец и Mini работают в одном окне.");
  }
  internal string TrayIconPath{get{
#if !MINI_LAB
   string dark=System.IO.Path.Combine(Root,"assets","pets-utility-desktop.ico");
   if(File.Exists(dark))return dark;
#endif
   return System.IO.Path.Combine(Root,"assets","pets-utility-paw.ico");
  }}
  public void NotifyUpdate(string version){if(tray==null)return;tray.BalloonTipTitle="Есть новая версия Pets Utility";tray.BalloonTipText="Версия "+version+" доступна. Нажми, чтобы открыть обновления.";tray.BalloonTipIcon=Forms.ToolTipIcon.Info;tray.ShowBalloonTip(7000);}
  public void RefreshCodex(){Codex=CodexIntegration.Probe();if(Pet!=null)SyncDockVisibility();if(Panel!=null)Panel.RefreshLive();}
  public string OpenCodexRequest(string prompt){RefreshCodex();if(!Codex.CanOpen)return CodexIntegration.MissingMessage;try{CodexIntegration.Open(prompt,Codex,uri=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri){UseShellExecute=true}));return "Запрос открыт в Codex. Проверь описание и отправь его — готовый экспорт появится в библиотеке автоматически.";}catch(Exception){Codex=CodexIntegration.Failed(Codex.Running);if(Pet!=null)SyncDockVisibility();AddEvent("Codex",CodexIntegration.FailedMessage);return CodexIntegration.FailedMessage;}}
  public void Save(){save.Stop();save.Start();}
  public void AddEvent(string kind,string detail){Events.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"   "+kind+"  ·  "+detail);while(Events.Count>150)Events.RemoveAt(Events.Count-1);}
  public void FollowChat(){string path;bool resolved=activeChat.Resolve(CodexHome(),out path);ChatStatus=activeChat.Status;if(!resolved){if(++chatReadFailures<3)return;path="";}else chatReadFailures=0;if(path!=Config.SourcePath){ManualAnimation=null;SetSource(path);}}
  public void SetSource(string path){if(Reader!=null)Reader.Dispose();Config.SourcePath=path??"";Rules.Reset();Reader=new RolloutReader(Config.SourcePath);Reader.Event+=e=>AddEvent(e.Kind,e.Detail);Reader.Poll();if(Panel!=null){AddEvent("Источник",System.IO.Path.GetFileName(path));Save();}}
  public string Trigger(){if(!Config.Auto)return "idle";
   if(Mini!=null)return Mini.Phase;
   if(Reader!=null)return Reader.State.Phase(Config.ThinkBetweenTools);return "idle";}
  public string Binding(string trigger){return Config.ScopedAnimation(trigger);}
  public AnimationInfo Info(string key){var custom=Extras.Find(Config,key);return custom==null?AnimationInfo.Find(key):custom.Info();}
  public IEnumerable<AnimationInfo> AvailableAnimations(){return AnimationInfo.All.Concat(Config.CustomAnimations.Where(a=>a!=null&&a.PetId==Config.SelectedPetId).Where(a=>{try{Extras.Validate(a);return true;}catch(Exception e){Extras.Error=e.Message;return false;}}).Select(a=>a.Info()));}
  public ImageSource Frame(string key,double elapsed){ImageSource custom;if(Extras.TryFrame(Config,key,elapsed,out custom))return custom;return Art.Frame(key,elapsed);}
  public BehaviorRule ActiveRule(){return Rules.Resolve(Config,Trigger(),DateTime.UtcNow);}
  public string EventAnimation(string trigger){return BehaviorRule.EventAnimation(Config,trigger);}
  public int EventSeconds(string trigger,int fallback){var rule=BehaviorRule.Find(Config,trigger);return rule==null?fallback:Math.Max(1,rule.Seconds);}
  public string Animation(){if(ManualAnimation!=null&&DateTime.UtcNow<ManualUntil)return ManualAnimation;ManualAnimation=null;string trigger=Trigger();if(trigger=="idle"&&Config.Welcome&&(DateTime.UtcNow-Boot).TotalSeconds<EventSeconds("greeting",3))return EventAnimation("greeting");var rule=ActiveRule();return rule==null?Binding(trigger):rule.Animation;}
  public string Status(){if(ManualAnimation!=null&&DateTime.UtcNow<ManualUntil)return ManualTitle;
   if(!Config.Auto)return "Автоматика на паузе";string t=Trigger();if(t=="working")return "Работает";if(t=="thinking")return "Размышляет";if(t=="ready")return "Ответ готов";if(t=="failed")return Reader!=null&&Reader.State.FailureCode=="usage_limit_exceeded"?"Лимит исчерпан":"Не удалось завершить";return "Отдыхает";}
  public void Preview(string anim,string title,int seconds){ManualAnimation=Info(anim).Key;ManualTitle=title;ManualUntil=seconds<=0?DateTime.MaxValue:DateTime.UtcNow.AddSeconds(seconds);AddEvent("Ручной режим",title+(seconds>0?" · "+seconds+" с":" · до возврата в авто"));}
  public void ResumeAuto(){ManualAnimation=null;Config.Auto=true;Save();AddEvent("Автоматика","Снова следую за выбранным чатом");if(Panel!=null)Panel.RefreshLive();}
  public void ShowPanel(){if(Panel==null)return;RefreshCodex();bool alreadyOpen=Panel.IsVisible&&Panel.WindowState!=WindowState.Minimized;Panel.Show();if(Panel.WindowState==WindowState.Minimized)Panel.WindowState=WindowState.Normal;Panel.Activate();if(alreadyOpen)Panel.CheckAutomaticUpdates();}
  void SyncDockVisibility(){
   if(Mini!=null){Mini.SetPetVisibility(PetVisible);return;}
   Point anchor;bool show=PetVisible&&(!UseNativeDock||Dock.TryAnchor(Config,out anchor));if(show&&!Pet.IsVisible)Pet.Show();else if(!show&&Pet.IsVisible)Pet.Hide();}
  public void TogglePet(){PetVisible=!PetVisible;SyncDockVisibility();if(Panel!=null)Panel.RefreshLive();}
  public void CaptureNative(){if(!String.IsNullOrEmpty(DockCaptureStatus))return;int remaining=5;DockCaptureStatus="Наведи указатель на верхнюю середину блока Mini. Привязка через 5 с — нажимать не нужно.";var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};clock.Tick+=delegate{remaining--;if(remaining>0){DockCaptureStatus="Наведи указатель на верхнюю середину Mini. Осталось "+remaining+" с.";return;}clock.Stop();bool ok=Dock.Capture(Config);DockCaptureStatus="";if(ok){Save();AddEvent("Mini Codex","Привязка сохранена. Исходные кнопки обслуживает Codex.");}else AddEvent("Привязка не выполнена",Dock.LastError);SyncDockVisibility();if(Panel!=null)Panel.RefreshLive();};clock.Start();}
  string SelectedArtStamp(){var entry=Library.Find(Config.SelectedPetId);if(entry==null)return "";var file=new FileInfo(entry.FullPath);return entry.Id+":"+file.Length+":"+file.LastWriteTimeUtc.Ticks;}
  public void ReloadArt(){var selected=Library.Find(Config.SelectedPetId);Art.Load(selected==null?System.IO.Path.Combine(Root,"assets/spritesheet.png"):selected.FullPath);selectedArtStamp=SelectedArtStamp();}
  public void SelectPet(PetEntry entry){if(entry==null)return;var art=new Atlas();art.Load(entry.FullPath);Art=art;Config.SelectedPetId=entry.Id;Config.PetName=entry.Name;ManualAnimation=null;Rules.Reset();selectedArtStamp=SelectedArtStamp();Save();AddEvent("Питомец выбран",entry.Name);if(Panel!=null)Panel.LibraryChanged();}
  public void RefreshLibrary(){try{if(Library.Refresh()){if(SelectedArtStamp()!=selectedArtStamp){ReloadArt();selectedArtStamp=SelectedArtStamp();}AddEvent("Библиотека",Library.Entries.Count+" питомцев"+(String.IsNullOrEmpty(Library.Error)?"":" · есть ошибка импорта"));if(Panel!=null)Panel.LibraryChanged();}}catch(Exception e){Library.Error=e.Message;}}
  public void Exit(){
   if(Exiting)return;
   Exiting=true;
   if(Mini!=null)Mini.Close();
   else Application.Current.Shutdown();
  }
 }
 public class PetWindow:Window {
  public int LastGazeIndex=-1; public int GazeChanges,WalkFrameChanges,CustomFrameChanges; ImageSource lastCustomFrame; public string RenderedAnimation="idle",DragTrigger="";ImageSource lastWalkFrame;ScaleTransform motionScale=new ScaleTransform();RotateTransform motionRotation=new RotateTransform();TranslateTransform motionTranslation=new TranslateTransform();
  Host h;Image image;DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render);AnimationPlayback playback=new AnimationPlayback();DragDirection direction=new DragDirection();DateTime hoverUntil;bool dragging,moved,groupDrag,groupReady;Point previous,pressed;Point lastCursor;DateTime cursorMoved;
  [StructLayout(LayoutKind.Sequential)]public struct POINT{public int X,Y;}
  [DllImport("user32.dll",EntryPoint="GetPhysicalCursorPos")]static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
  [DllImport("user32.dll",EntryPoint="GetWindowLong")]static extern int GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll",EntryPoint="SetWindowLong")]static extern int SetWindowLong(IntPtr hwnd,int index,int value);
  public PetWindow(Host host){h=host;Title="Pets Utility · питомец";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;ResizeMode=ResizeMode.NoResize;
   var stack=new StackPanel();image=new Image {Stretch=Stretch.Uniform,Cursor=Cursors.Hand};var motion=new TransformGroup();motion.Children.Add(motionScale);motion.Children.Add(motionRotation);motion.Children.Add(motionTranslation);image.RenderTransform=motion;image.RenderTransformOrigin=new Point(.5,.8);stack.Children.Add(image);Content=stack;
   SourceInitialized+=delegate{var hwnd=new WindowInteropHelper(this).Handle;SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x08000000|0x80);};
   Left=h.Config.Left;Top=h.Config.Top;if(Left<-999||Top<-999){Left=SystemParameters.WorkArea.Right-h.Config.Size-32;Top=SystemParameters.WorkArea.Bottom-h.Config.Size*208/192-58;}
   Loaded+=delegate{Clamp();};
   image.MouseEnter+=delegate{if(h.Config.HoverJump&&h.Trigger()=="idle"&&!dragging)hoverUntil=DateTime.UtcNow.AddMilliseconds(BehaviorRule.Find(h.Config,"hover")==null?800:h.EventSeconds("hover",1)*1000);};
   image.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){h.ShowPanel();e.Handled=true;return;}POINT p;GetCursorPos(out p);previous=pressed=new Point(p.X,p.Y);direction.Begin(p.X,p.Y);dragging=true;timer.Interval=TimeSpan.FromMilliseconds(16);moved=false;groupDrag=h.UseNativeDock&&h.Config.MoveMiniWithPet;groupReady=!groupDrag||h.Dock.BeginMove(this,h.Config,pressed);image.CaptureMouse();e.Handled=true;};
   image.MouseLeftButtonUp+=delegate{if(!dragging)return;UpdateDrag();dragging=false;image.ReleaseMouseCapture();FinishDrag();if(!moved)h.Preview(h.EventAnimation("click"),"Жест по щелчку",h.EventSeconds("click",3));};
   image.LostMouseCapture+=delegate{if(!dragging)return;dragging=false;FinishDrag();};
   var menu=new ContextMenu();AddMenu(menu,"Панель управления",()=>h.ShowPanel());AddMenu(menu,"Вернуться в авто",()=>h.ResumeAuto());AddMenu(menu,"Ждёт меня · вручную",()=>h.Preview(h.Binding("waiting"),"Жду тебя · вручную",0));AddMenu(menu,"Скрыть питомца",()=>h.TogglePet());AddMenu(menu,"Выход",()=>h.Exit());ContextMenu=menu;
   timer.Interval=TimeSpan.FromMilliseconds(35);timer.Tick+=delegate{Tick();};timer.Start();Closed+=delegate{timer.Stop();};
  }
  void UpdateDrag(){if(!dragging)return;POINT p;if(!GetCursorPos(out p))return;var now=new Point(p.X,p.Y);bool changed=now!=previous;var source=PresentationSource.FromVisual(this);double scaleX=source==null?1:source.CompositionTarget.TransformToDevice.M11,scaleY=source==null?1:source.CompositionTarget.TransformToDevice.M22;
   if(Math.Abs(now.X-pressed.X)+Math.Abs(now.Y-pressed.Y)>5)moved=true;if(moved){bool advanced=true;if(groupDrag){advanced=groupReady&&h.Dock.MoveTo(this,h.Config,now);if(!advanced&&groupReady){groupReady=false;h.AddEvent("Mini не перемещён",h.Dock.MoveStatus);}}else if(changed){Left+=(now.X-previous.X)/scaleX;Top+=(now.Y-previous.Y)/scaleY;}if(advanced&&changed){direction.Update(now.X,now.Y);}}previous=now;
  }
  void FinishDrag(){timer.Interval=TimeSpan.FromMilliseconds(35);if(groupDrag){h.Dock.EndMove();if(moved&&!groupReady)h.AddEvent("Совместное перетаскивание",h.Dock.MoveStatus);}else{Clamp();if(moved&&h.UseNativeDock)h.Dock.StorePetOffset(this,h.Config,image.Height);}h.Config.Left=Left;h.Config.Top=Top;h.Save();}
  void AddMenu(ContextMenu menu,string text,Action a){var item=new MenuItem{Header=text};item.Click+=delegate{a();};menu.Items.Add(item);}
  void Clamp(){var v=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight);if(Left+Width<v.Left+20||Left>v.Right-20||Top+Height<v.Top+20||Top>v.Bottom-20){Left=SystemParameters.WorkArea.Right-Width-28;Top=SystemParameters.WorkArea.Bottom-Height-24;}}
  void Tick(){if(dragging&&(GetAsyncKeyState(1)&0x8000)==0){UpdateDrag();dragging=false;image.ReleaseMouseCapture();FinishDrag();}else UpdateDrag();Width=h.Config.Size;Height=h.Config.Size*208/192;image.Width=h.Config.Size;image.Height=h.Config.Size*208/192;Opacity=h.Config.Opacity;Topmost=h.Config.Topmost;if(h.UseNativeDock&&!dragging&&h.Dock.Position(this,h.Config,image.Height))h.Save();
   string state=h.Animation();if(dragging&&moved)state=h.EventAnimation(direction.Trigger);else if(DateTime.UtcNow<hoverUntil&&h.Trigger()=="idle"&&h.ManualAnimation==null)state=h.EventAnimation("hover");
   DragTrigger=dragging&&moved?direction.Trigger:"";RenderedAnimation=state;double elapsed=playback.Elapsed(state,(DateTime.UtcNow-h.Boot).TotalMilliseconds,dragging&&moved);image.Source=h.Frame(state,elapsed);var pose=MotionPose.For(state,elapsed);motionScale.ScaleX=motionScale.ScaleY=pose.Scale;motionRotation.Angle=pose.Angle;motionTranslation.Y=pose.Y;if(dragging&&moved&&!Object.ReferenceEquals(lastWalkFrame,image.Source)){lastWalkFrame=image.Source;WalkFrameChanges++;}
   if(state.StartsWith("anim_")&&!Object.ReferenceEquals(lastCustomFrame,image.Source)){lastCustomFrame=image.Source;CustomFrameChanges++;}
   POINT p;if(h.Config.FollowCursor&&h.Art.Rows>=11&&h.Trigger()=="idle"&&h.ManualAnimation==null&&h.ActiveRule()==null&&!dragging&&DateTime.UtcNow>=hoverUntil&&(DateTime.UtcNow-h.Boot).TotalSeconds>3&&GetCursorPos(out p)){
    var cursor=new Point(p.X,p.Y);if(cursor!=lastCursor){lastCursor=cursor;cursorMoved=DateTime.UtcNow;}
    var local=PointFromScreen(cursor);double dx=local.X-image.Width/2,dy=local.Y-image.Height*.42;
    if((DateTime.UtcNow-cursorMoved).TotalMilliseconds<1600&&Math.Sqrt(dx*dx+dy*dy)>25){int angle=(int)Math.Round((Math.Atan2(dx,-dy)*180/Math.PI+360)%360/22.5)%16;if(LastGazeIndex!=angle){LastGazeIndex=angle;GazeChanges++;}image.Source=h.Art.Look(angle);}
   }
  }
 }
 static class U {
  public static SolidColorBrush Brush(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
  public static TextBlock Text(string text,double size=14,string color="#ECECF3"){return new TextBlock{Text=text,FontSize=size,Foreground=Brush(color),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,7)};}
  public static Button Button(string text,Action action,bool primary=false){var b=new Button{Content=text,Padding=new Thickness(15,9,15,9),Margin=new Thickness(0,0,8,8),Cursor=Cursors.Hand};if(primary){b.Background=Brush("#BDA8FF");b.Foreground=Brush("#20182E");}b.Click+=delegate{action();};return b;}
  public static Border Card(UIElement child){return new Border{Background=Brush("#1B1C24"),BorderBrush=Brush("#30313B"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(22),Margin=new Thickness(0,0,0,16),Child=child};}
  static ImageSource appIcon;
  public static ImageSource AppIcon(){if(appIcon==null){var decoder=new IconBitmapDecoder(new Uri(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets/pets-utility-paw.ico")),BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);var frame=decoder.Frames.OrderByDescending(f=>f.PixelWidth).First();frame.Freeze();appIcon=frame;}return appIcon;}
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
  public static void DarkTitleBar(Window window){try{int enabled=1;DwmSetWindowAttribute(new WindowInteropHelper(window).Handle,20,ref enabled,4);}catch{}}
  public static Button NavButton(string title,string glyph,Action action){var button=Button("",action);var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,Width=28,VerticalAlignment=VerticalAlignment.Center});row.Children.Add(new TextBlock{Text=title,FontSize=13,VerticalAlignment=VerticalAlignment.Center});button.Content=row;System.Windows.Automation.AutomationProperties.SetName(button,title);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Padding=new Thickness(12,11,8,11);button.Margin=new Thickness(0,0,0,5);button.BorderThickness=new Thickness(0);return button;}
  public static StackPanel Stack(){return new StackPanel();}
  public static WrapPanel Row(){return new WrapPanel{Margin=new Thickness(0,8,0,0)};}
 }
 public partial class ControlWindow:Window {
  Host h;StackPanel body;ScrollViewer contentScroll;TextBlock liveLabel,subLabel,sourceLabel,heroState,renderDiagnostic,dockLabel,moveLabel;Image heroImage;DispatcherTimer visuals=new DispatcherTimer();string lastAnimation="";DateTime previewStarted=DateTime.UtcNow;string page="Обзор";Button petVisibilityButton;TextBlock bridgeStatus;
  Dictionary<string,Button> nav=new Dictionary<string,Button>();ListBox eventList;
  public ControlWindow(Host host){h=host;Title="Pets Utility";Width=1160;Height=840;MinWidth=960;MinHeight=680;Icon=U.AppIcon();SourceInitialized+=delegate{U.DarkTitleBar(this);};WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=U.Brush("#101116");Foreground=Brushes.White;FontFamily=new FontFamily("Segoe UI");FontSize=14;
   var root=new Grid();root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(228)});root.ColumnDefinitions.Add(new ColumnDefinition());
   var side=new DockPanel{Background=U.Brush("#14151B"),Margin=new Thickness(0)};Grid.SetColumn(side,0);root.Children.Add(side);
   var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(24,30,18,30)};brand.Children.Add(new Image{Source=U.AppIcon(),Width=40,Height=40,Margin=new Thickness(0,0,12,0)});var wordmark=U.Stack();var brandName=U.Text("Pets",23);brandName.FontWeight=FontWeights.SemiBold;brandName.Margin=new Thickness(0,0,0,0);wordmark.Children.Add(brandName);wordmark.Children.Add(U.Text("UTILITY",10,"#A49CAC"));brand.Children.Add(wordmark);DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
   var foot=U.Stack();foot.Margin=new Thickness(22,16,22,22);var updateNav=U.NavButton("Обновления","\uE895",()=>Navigate("Обновления"));updateNav.Margin=new Thickness(-8,0,-8,14);nav["Обновления"]=updateNav;foot.Children.Add(updateNav);foot.Children.Add(new Border{Height=1,Background=U.Brush("#30313B"),Margin=new Thickness(0,0,0,16)});foot.Children.Add(U.Text(FooterLabel,11,"#A49CAC"));foot.Children.Add(U.Text("Windows",11,"#777584"));DockPanel.SetDock(foot,Dock.Bottom);side.Children.Add(foot);
   var links=U.Stack();links.Margin=new Thickness(14,0,14,0);string[] titles={"Обзор","Питомцы","Связка с Codex","Поведение","Анимации","Источник и события"};string[] glyphs={"\uE80F","\uE8F1","\uE71B","\uE713","\uE768","\uE9D9"};for(int n=0;n<titles.Length;n++){if(n==0||n==3){var section=U.Text(n==0?"ПРОСТРАНСТВО":"НАСТРОЙКА",10,"#777584");section.Margin=new Thickness(12,n==0?0:24,0,10);links.Children.Add(section);}string captured=titles[n];var button=U.NavButton(titles[n],glyphs[n],()=>Navigate(captured));links.Children.Add(button);nav[titles[n]]=button;}side.Children.Add(links);
   var main=new DockPanel();main.Margin=new Thickness(32,26,32,24);Grid.SetColumn(main,1);root.Children.Add(main);
   var header=new Grid{Margin=new Thickness(0,0,0,20)};header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   var labels=U.Stack();liveLabel=U.Text("Подключение…",18);subLabel=U.Text("",12,"#9995A6");labels.Children.Add(liveLabel);labels.Children.Add(subLabel);header.Children.Add(labels);
   var actions=U.Row();var autoButton=U.Button("Вернуться в авто",()=>h.ResumeAuto(),true);autoButton.ToolTip="Отменить ручную анимацию, снять паузу и следовать событиям чата";actions.Children.Add(autoButton);petVisibilityButton=U.Button("Скрыть питомца",()=>h.TogglePet());petVisibilityButton.ToolTip="Показать или скрыть питомца вместе с Mini";actions.Children.Add(petVisibilityButton);Grid.SetColumn(actions,1);header.Children.Add(actions);DockPanel.SetDock(header,Dock.Top);main.Children.Add(header);
   updateNotice=BuildUpdateNotice();DockPanel.SetDock(updateNotice,Dock.Top);main.Children.Add(updateNotice);body=U.Stack();contentScroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,10,0)};main.Children.Add(contentScroll);Content=root;
   Closing+=(s,e)=>{if(!h.Exiting){e.Cancel=true;Hide();}};IsVisibleChanged+=delegate{UpdateWindowVisibility();};StateChanged+=delegate{UpdateWindowVisibility();};Navigate(!h.ShowWhatsNew&&h.UseNativeDock&&h.Config.NativeWindowHandle==0?"Связка с Codex":"Обзор");visuals.Interval=TimeSpan.FromMilliseconds(50);visuals.Tick+=delegate{RefreshPreview();};visuals.Start();Closed+=delegate{visuals.Stop();};
  }
  public void RefreshLive(){
   if(h.Mini!=null)RefreshMiniConnection();
   RefreshCodexStatus();if(petVisibilityButton!=null)petVisibilityButton.Content=h.PetVisible?"Скрыть питомца":"Показать питомца";liveLabel.Text=h.Config.PetName;string signal=h.Reader==null?"Нет источника":!String.IsNullOrEmpty(h.Reader.Error)?h.Reader.Error:h.Reader.State.Active?"Событие начала получено · ждём явного завершения":"Источник подключён · активного ответа нет";subLabel.Text=h.Status();subLabel.ToolTip=signal;if(dockLabel!=null)dockLabel.Text=!String.IsNullOrEmpty(h.DockCaptureStatus)?h.DockCaptureStatus:h.UseNativeDock?h.Dock.LastError:"Самостоятельное окно · режим Mini не используется";if(moveLabel!=null)moveLabel.Text=h.Config.MoveMiniWithPet?h.Dock.MoveStatus:"Отдельное смещение фигурки: Mini остаётся на месте";if(heroState!=null)heroState.Text=h.Status();if(sourceLabel!=null)sourceLabel.Text=(h.Config.FollowActiveChat?h.ChatStatus+"\n":"")+h.Config.SourcePath;if(renderDiagnostic!=null&&h.Pet!=null)renderDiagnostic.Text="Окно питомца: "+h.Info(h.Pet.RenderedAnimation).Title+". Поворотов за мышью: "+h.Pet.GazeChanges+". Последнее направление: "+(h.Pet.LastGazeIndex<0?"ещё не было":(h.Pet.LastGazeIndex*22.5).ToString("0.#")+"°")+". Кадров ходьбы: "+h.Pet.WalkFrameChanges+". Направление: "+(h.Pet.DragTrigger==""?"не перетаскивается":h.Pet.DragTrigger)+". Низ рабочей анимации: "+(h.Art.StaticWorkingBase?"неподвижен":"анимирован")+". Новых кадров: "+h.Pet.CustomFrameChanges+". Правило: "+(h.ActiveRule()==null?"нет":h.ActiveRule().Name)+". Взгляд включается в покое.";}
  void RefreshPreview(){if(heroImage==null)return;string anim=h.Animation();if(lastAnimation!=anim){lastAnimation=anim;previewStarted=DateTime.UtcNow;}heroImage.Source=h.Frame(anim,(DateTime.UtcNow-previewStarted).TotalMilliseconds);}
  void TitleBlock(string title,string subtitle){var heading=U.Text(title,30);heading.FontWeight=FontWeights.SemiBold;body.Children.Add(heading);body.Children.Add(U.Text(subtitle,13,"#AAA6B7"));body.Children.Add(new Border{Height=12});}
  public void LibraryChanged(){if(page=="Питомцы")Navigate(page);else RefreshLive();}
  void PetsPage(){
   TitleBlock("Библиотека питомцев",h.Library.Entries.Count+" персонажей. Выбери своего спутника.");
   var actions=U.Row();actions.Children.Add(U.Button("Создать питомца",()=>Navigate("Создать питомца"),true));actions.Children.Add(U.Button("Обновить через Codex",()=>OpenPetRequest("sync","","",false)));actions.Children.Add(U.Button("Проверить папку",()=>{h.RefreshLibrary();Navigate("Питомцы");}));body.Children.Add(actions);
   bridgeStatus=U.Text("Новые питомцы из утилиты появятся здесь автоматически. Чтобы обновить коллекцию из Codex, отправь подготовленный запрос.",12,"#AAA6B7");body.Children.Add(bridgeStatus);
   if(!String.IsNullOrEmpty(h.Library.Error))body.Children.Add(U.Card(U.Text("Не всё удалось импортировать: "+h.Library.Error,12,"#FFC787")));
   var grid=new WrapPanel{Margin=new Thickness(0,12,0,0)};
   foreach(var pet in h.Library.Entries){var entry=pet;bool selected=h.Config.SelectedPetId==entry.Id;
    var card=U.Stack();var image=new Image{Width=120,Height=138,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};try{image.Source=PetLibrary.Thumbnail(entry);}catch{}card.Children.Add(image);
    var petName=U.Text(entry.Name,18);petName.Height=25;petName.TextWrapping=TextWrapping.NoWrap;petName.TextTrimming=TextTrimming.CharacterEllipsis;card.Children.Add(petName);card.Children.Add(U.Text((entry.IsCustom?"Свой":"Встроенный")+" · "+(entry.Rows>=11?"Взгляд за мышью":"Базовые анимации"),11,"#AAA6B7"));
    var choose=U.Button(selected?"Используется":"Выбрать",()=>{try{h.SelectPet(entry);}catch(Exception e){MessageBox.Show("Не удалось выбрать питомца: "+e.Message);}},selected);choose.IsEnabled=!selected;choose.Margin=new Thickness(0,8,0,0);card.Children.Add(choose);
    var border=U.Card(card);border.Width=230;border.Height=276;border.Margin=new Thickness(0,0,12,12);border.Padding=new Thickness(16);if(selected)border.BorderBrush=U.Brush("#BDA8FF");grid.Children.Add(border);
   }
   body.Children.Add(grid);body.Children.Add(U.Text(LibraryHint,12,"#AAA6B7"));
  }
  void CreatePetPage(){
   TitleBlock("Создать своего питомца","Codex создаст персонажа через Pets. Утилита подхватит готовый экспорт в библиотеку.");
   var form=U.Stack();form.Children.Add(U.Text("Имя · можно оставить пустым",14));var name=new TextBox{MaxLength=100,Margin=new Thickness(0,0,0,15)};form.Children.Add(name);form.Children.Add(U.Text("Каким он должен быть?",16));
   var concept=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=170,MaxLength=12000,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,0,0,12)};form.Children.Add(concept);
   form.Children.Add(U.Text("Опиши внешность, характер и занятие во время работы. Это может быть робот, зверёк или фантастический персонаж — стиль и характер выбираешь ты.",12,"#AAA6B7"));
   var actions=U.Row();actions.Children.Add(U.Button("Открыть запрос в Codex",()=>OpenPetRequest("create",name.Text,concept.Text,false),true));actions.Children.Add(U.Button("Скопировать запрос",()=>OpenPetRequest("create",name.Text,concept.Text,true)));actions.Children.Add(U.Button("К библиотеке",()=>Navigate("Питомцы")));form.Children.Add(actions);bridgeStatus=U.Text("Откроется новый чат с готовым запросом. Проверь описание и отправь его в Codex. Генерация начинается после отправки, новый питомец появляется после создания и экспорта.",12,"#AAA6B7");form.Children.Add(bridgeStatus);body.Children.Add(U.Card(form));
  }
  void OpenPetRequest(string kind,string name,string concept,bool copy){try{
   var draft=PetCodexBridge.Prepare(h.Library,kind,name,concept);
   if(copy){Clipboard.SetText(draft.Prompt);if(bridgeStatus!=null)bridgeStatus.Text="Запрос скопирован. Вставь и отправь его в Codex. После экспорта библиотека обновится автоматически.";}
   else{string message=h.OpenCodexRequest(draft.Prompt);if(bridgeStatus!=null)bridgeStatus.Text=message;}
   h.AddEvent("Запрос Pets",kind=="create"?"Подготовлено создание питомца":"Подготовлено обновление библиотеки");
  }catch(Exception e){if(bridgeStatus!=null)bridgeStatus.Text=e.Message;}}
  void Navigate(string target){bool changedPage=page!=target;page=target;if(changedPage&&contentScroll!=null)contentScroll.ScrollToTop();heroImage=null;heroState=null;sourceLabel=null;renderDiagnostic=null;dockLabel=null;moveLabel=null;bridgeStatus=null;codexIntegrationLabel=null;codexIntegrationIcon=null;codexIntegrationCircle=null;eventList=null;body.Children.Clear();foreach(var pair in nav){pair.Value.Background=U.Brush(pair.Key==page?"#2B2540":"#14151B");pair.Value.Foreground=U.Brush(pair.Key==page?"#DDCCFF":"#B8B3C4");}
   if(page=="Обзор")Overview();else if(page=="Питомцы")PetsPage();else if(page=="Создать питомца")CreatePetPage();else if(page=="Связка с Codex")NativeIntegration();else if(page=="Поведение")Behavior();else if(page=="Анимации")Animations();else if(page=="Обновления")Updates();else Source();RefreshLive();}
  void NativeIntegration(){MiniConnectionPage();}
#if MINI_LAB
  const string FooterLabel="Pets Utility · Mini Lab 9 β";
  const string MiniHint="Панель Mini и экраны";
  const string LibraryHint="Здесь выбирается питомец для Mini Lab. Внешний вид питомца в Codex не изменится.";
#else
  static string FooterLabel{get{return "Pets Utility v"+ProductInfo.Version;}}
  const string MiniHint="Панель Mini и экраны";
  const string LibraryHint="Выбери питомца для Pets Utility. Если видишь две панели, скрой встроенного питомца в Codex.";
#endif
  void Overview(){TitleBlock("Всё для твоего питомца","Внешность, движения и привычки — в одном месте.");AddWhatsNew();
   var hero=new Grid();hero.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(230)});hero.ColumnDefinitions.Add(new ColumnDefinition());
   var glow=new RadialGradientBrush();glow.GradientStops.Add(new GradientStop(U.Brush("#352B4C").Color,0));glow.GradientStops.Add(new GradientStop(U.Brush("#191A22").Color,1));var stage=new Border{Background=glow,CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,26,0),MinHeight=235};heroImage=new Image{Width=188,Height=214,Stretch=Stretch.Uniform};stage.Child=heroImage;hero.Children.Add(stage);
   var detail=U.Stack();detail.Margin=new Thickness(0,15,0,10);detail.Children.Add(U.Text("АКТИВНЫЙ ПИТОМЕЦ",10,"#BDA8FF"));var name=U.Text(h.Config.PetName,30);name.FontWeight=FontWeights.SemiBold;detail.Children.Add(name);heroState=U.Text(h.Status(),18,"#C7B4FA");detail.Children.Add(heroState);detail.Children.Add(U.Text("Реагирует на события выбранного чата. В покое следит за мышью, во время работы показывает свою анимацию.",13,"#AAA6B7"));var actions=U.Row();actions.Children.Add(U.Button("Выбрать питомца",()=>Navigate("Питомцы"),true));actions.Children.Add(U.Button("Ждёт меня",()=>h.Preview(h.Binding("waiting"),"Жду тебя · вручную",0)));detail.Children.Add(actions);Grid.SetColumn(detail,1);hero.Children.Add(detail);body.Children.Add(U.Card(hero));
   var shortcuts=new Grid();for(int i=0;i<3;i++)shortcuts.ColumnDefinitions.Add(new ColumnDefinition());string[] titles={"Внешность","Поведение","Связка с Codex"};string[] hints={"Встроенные и свои персонажи","Реакции, размер и привычки",MiniHint};string[] destinations={"Питомцы","Поведение","Связка с Codex"};for(int i=0;i<3;i++){string target=destinations[i];var tile=U.Stack();tile.Children.Add(U.Text(titles[i],16));tile.Children.Add(U.Text(hints[i],12,"#AAA6B7"));tile.Children.Add(U.Button("Настроить  →",()=>Navigate(target)));var card=U.Card(tile);card.Padding=new Thickness(18);card.Margin=new Thickness(0,0,i<2?12:0,16);Grid.SetColumn(card,i);shortcuts.Children.Add(card);}body.Children.Add(shortcuts);
   var custom=U.Stack();custom.Children.Add(U.Text("Имя в приложении",16));var input=new TextBox{Text=h.Config.PetName,Margin=new Thickness(0,5,0,10)};input.LostFocus+=delegate{if(!String.IsNullOrWhiteSpace(input.Text)){h.Config.PetName=input.Text.Trim();h.Save();RefreshLive();}};custom.Children.Add(input);custom.Children.Add(U.Text("Локальное имя выбранного питомца. Название в коллекции Pets можно изменить отдельно.",12,"#AAA6B7"));body.Children.Add(U.Card(custom));}
  void Toggle(StackPanel parent,string title,string explain,bool value,Action<bool> changed){var p=U.Stack();var check=new CheckBox{Content=title,IsChecked=value,FontSize=15,Foreground=U.Brush("#ECECF3"),Margin=new Thickness(0,0,0,7)};check.Checked+=delegate{changed(true);h.Save();};check.Unchecked+=delegate{changed(false);h.Save();};p.Children.Add(check);p.Children.Add(U.Text(explain,12,"#AAA6B7"));parent.Children.Add(U.Card(p));}
  void Behavior(){TitleBlock("Поведение","Правила переключения и внешний вид. Изменения сохраняются автоматически.");
   Toggle(body,"Следовать за событиями Codex","Ручной предпросмотр временно имеет приоритет. Нажми «Вернуться в авто», чтобы немедленно вернуться к чату.",h.Config.Auto,v=>{h.Config.Auto=v;h.ManualAnimation=null;});
   Toggle(body,"Размышление по событиям Codex","Короткая реакция на событие размышления в журнале. Обычные паузы между инструментами остаются работой; после инструмента рабочая анимация продолжается минимум 3 секунды. Сигнал журнала приходит с задержкой.",h.Config.ThinkBetweenTools,v=>h.Config.ThinkBetweenTools=v);
   Toggle(body,"Следить за мышью в покое","Питомец поворачивает голову к обычному указателю. Через 1,6 с без движения снова дышит и моргает. Во время работы взгляд не перебивает рабочую анимацию.",h.Config.FollowCursor,v=>h.Config.FollowCursor=v);
   Toggle(body,"Реакция на наведение","Срабатывает только в покое. Анимация назначается ниже.",h.Config.HoverJump,v=>h.Config.HoverJump=v);
   Toggle(body,"Приветствие при запуске","Короткая реакция на запуск приложения. Активная работа чата имеет приоритет.",h.Config.Welcome,v=>h.Config.Welcome=v);
   Toggle(body,"Поверх остальных окон","Можно скрыть питомца верхней кнопкой или через значок в области уведомлений.",h.Config.Topmost,v=>h.Config.Topmost=v);
   var appearance=U.Stack();appearance.Children.Add(U.Text("Размер и прозрачность",18));var size=new Slider{Minimum=96,Maximum=300,Value=h.Config.Size,TickFrequency=8,IsSnapToTickEnabled=true,Margin=new Thickness(0,12,0,12)};var sizeText=U.Text("Размер: "+(int)h.Config.Size+" px",12,"#AAA6B7");size.ValueChanged+=delegate{h.Config.Size=size.Value;sizeText.Text="Размер: "+(int)size.Value+" px";h.Save();};appearance.Children.Add(sizeText);appearance.Children.Add(size);var opacity=new Slider{Minimum=.35,Maximum=1,Value=h.Config.Opacity,Margin=new Thickness(0,8,0,10)};opacity.ValueChanged+=delegate{h.Config.Opacity=opacity.Value;h.Save();};appearance.Children.Add(U.Text("Прозрачность",12,"#AAA6B7"));appearance.Children.Add(opacity);body.Children.Add(U.Card(appearance));
   body.Children.Add(U.Text("Реакции на события",22));body.Children.Add(U.Text("Это обычные назначения. Своё включённое правило внизу страницы имеет приоритет над назначением для того же события.",12,"#AAA6B7"));foreach(var trigger in TriggerInfo.All){var t=trigger;var p=U.Stack();p.Children.Add(U.Text(t.Title,16));p.Children.Add(U.Text(t.Explanation,12,"#AAA6B7"));var row=U.Row();var combo=AnimationCombo(h.Binding(t.Key));combo.Width=240;combo.SelectionChanged+=delegate{var a=combo.SelectedItem as AnimationInfo;if(a!=null){h.Config.Bindings[t.Key]=a.Key;h.Save();}};row.Children.Add(combo);row.Children.Add(U.Button("Проверить",()=>h.Preview(h.Binding(t.Key),t.Title+" · предпросмотр",5)));p.Children.Add(row);body.Children.Add(U.Card(p));}
   var settings=U.Row();settings.Children.Add(U.Button("Экспорт настроек",Export));settings.Children.Add(U.Button("Импорт настроек",Import));body.Children.Add(settings);AppendBehaviorEditor();
  }
  ComboBox AnimationCombo(string key){var box=new ComboBox{ItemsSource=h.AvailableAnimations().ToArray(),MinWidth=200,Margin=new Thickness(0,0,10,8),Padding=new Thickness(9,7,9,7)};box.SelectedItem=((AnimationInfo[])box.ItemsSource).FirstOrDefault(a=>a.Key==key)??AnimationInfo.All[0];return box;}
  void Animations(){TitleBlock("Библиотека движений","Смотри анимации в самом окне питомца. Через 5 секунд он вернётся к событиям чата.");foreach(var a in h.AvailableAnimations()){var item=a;var p=U.Stack();p.Children.Add(U.Text(a.Title,18));p.Children.Add(U.Text(a.Description,13,"#AAA6B7"));var row=U.Row();row.Children.Add(U.Button("▶  Показать 5 секунд",()=>h.Preview(item.Key,item.Title+" · предпросмотр",5),true));row.Children.Add(U.Text(a.Count+" кадров · непрерывный цикл",11,"#9995A6"));if(a.Key.StartsWith("anim_")&&!StandardMotions.Contains(a.Key)){row.Children.Add(U.Button("Назначить поведение",()=>OpenBehaviorEditor(item.Key)));row.Children.Add(U.Button("Убрать из библиотеки",()=>ForgetAnimation(item.Key)));}p.Children.Add(row);body.Children.Add(U.Card(p));}
   var gaze=U.Stack();gaze.Children.Add(U.Text("Взгляд: 16 направлений",18));gaze.Children.Add(U.Text("Вверх → вправо → вниз → влево, с промежуточными поворотами. Включается движением мыши в покое. В 9-строчном атласе направлений нет.",13,"#AAA6B7"));body.Children.Add(U.Card(gaze));
   AppendAnimationCreator();
  }
  void Source(){TitleBlock("Источник и события","Прозрачная диагностика: откуда питомец узнаёт о работе и какое событие пришло последним.");Toggle(body,"Следовать за открытым чатом Codex","Автоматически переключать журнал при смене чата. При выключении можно выбрать журнал вручную.",h.Config.FollowActiveChat,v=>{h.Config.FollowActiveChat=v;if(v)h.FollowChat();});var p=U.Stack();p.Children.Add(U.Text("Журнал выбранного чата",18));sourceLabel=U.Text(h.Config.SourcePath,12,"#AAA6B7");p.Children.Add(sourceLabel);p.Children.Add(U.Text("В автоматическом режиме используется открытый чат. Подагенты и служебные проверки исключаются из списка. Содержимое сообщений, код и результаты команд в журнал панели не попадают.",13,"#AAA6B7"));var row=U.Row();row.Children.Add(U.Button("Выбрать файл чата",BrowseSource,true));row.Children.Add(U.Button("Последний локальный чат",()=>{var sources=RolloutReader.RecentSources(h.CodexHome());if(sources.Count==0){MessageBox.Show("Локальные журналы за последнюю неделю не найдены.");return;}h.Config.FollowActiveChat=false;h.SetSource(sources[0]);Navigate(page);}));p.Children.Add(row);
   renderDiagnostic=U.Text("",12,"#BDA8FF");p.Children.Add(renderDiagnostic);p.Children.Add(U.Text("Если приложение Codex аварийно закрылось без события завершения, активный ответ может остаться в журнале. Кнопка ниже сбрасывает только состояние питомца, не изменяя историю.",12,"#9995A6"));p.Children.Add(U.Button("Сбросить зависшее состояние",()=>{h.Reader.State.Clear();h.ManualAnimation=null;h.AddEvent("Ручной сброс","Ожидаю новое событие начала");}));body.Children.Add(U.Card(p));
   var logs=U.Stack();logs.Children.Add(U.Text("Последние события",18));eventList=new ListBox{ItemsSource=h.Events,Height=285,Background=U.Brush("#14151B"),Foreground=U.Brush("#B8B3C4"),BorderThickness=new Thickness(0),FontFamily=new FontFamily("Consolas"),FontSize=11,Padding=new Thickness(10)};logs.Children.Add(eventList);var controls=U.Row();controls.Children.Add(U.Button("Очистить список",()=>h.Events.Clear()));controls.Children.Add(U.Button("Сохранить диагностику",ExportDiagnostics));logs.Children.Add(controls);body.Children.Add(U.Card(logs));
   var rules=U.Stack();rules.Children.Add(U.Text("Как читаются события",18));rules.Children.Add(U.Text("task_started → работа\ntask_complete → результат готов → покой\nвызов / возврат инструмента → работа минимум 3 секунды\nreasoning → короткая реакция размышления при включённой настройке\nturn_aborted / task_failed → реакция на сбой, если событие поступило\nожидание разрешения → пока вручную",13,"#AAA6B7"));body.Children.Add(U.Card(rules));}
  void BrowseSource(){var d=new OpenFileDialog{Title="Выбери журнал нужного чата Codex",Filter="Журнал Codex (*.jsonl)|*.jsonl",InitialDirectory=Directory.Exists(System.IO.Path.Combine(h.CodexHome(),"sessions"))?System.IO.Path.Combine(h.CodexHome(),"sessions"):h.Root};if(d.ShowDialog()==true){h.Config.FollowActiveChat=false;h.SetSource(d.FileName);Navigate(page);}}
  void Export(){var d=new SaveFileDialog{Filter="Настройки JSON|*.json",FileName="pets-utility-settings.json"};if(d.ShowDialog()==true)try{h.Config.Save(d.FileName);MessageBox.Show("Настройки сохранены.");}catch(Exception e){MessageBox.Show(e.Message);}}
  void Import(){var d=new OpenFileDialog{Filter="Настройки JSON|*.json"};if(d.ShowDialog()!=true)return;try{var text=File.ReadAllText(d.FileName);new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Settings>(text);h.Config=Settings.Load(d.FileName);h.SetSource(h.Config.SourcePath);h.Save();Navigate(page);}catch(Exception e){MessageBox.Show("Не удалось импортировать: "+e.Message);}}

  void ExportDiagnostics(){var d=new SaveFileDialog{Filter="Диагностика JSON|*.json",FileName="pets-utility-diagnostics.json"};if(d.ShowDialog()==true)try{var data=new {version=ProductInfo.Version,nativeWindow=h.Dock.Inspect(h.Config),moveMiniWithPet=h.Config.MoveMiniWithPet,groupMoveRequests=h.Dock.GroupMoveRequests,groupMoveStatus=h.Dock.MoveStatus,nativeDockEnabled=h.Config.NativeDockEnabled,nativeDockStatus=h.Dock.LastError,nativeWindowHandle=h.Config.NativeWindowHandle,state=h.Trigger(),source=h.Config.SourcePath,active=h.Reader.State.Active,pendingTools=h.Reader.State.Pending.Count,sourceError=h.Reader.Error,events=h.Events.ToArray(),limits=new[]{"Ожидание ввода вручную","Автовыбор требует локального маршрута Codex","Событие размышления приходит с задержкой"}};File.WriteAllText(d.FileName,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data));}catch(Exception e){MessageBox.Show(e.Message);}}
 }
 public class Program {
  static Mutex mutex;
  [STAThread] public static void Main(string[] args){if(args.Length==2&&args[0]=="--apply-update"){Environment.Exit(UpdateInstaller.Run(args[1]));return;}if(args.Contains("--self-test")){Environment.Exit(SelfTests.Run(AppDomain.CurrentDomain.BaseDirectory));return;}
   bool created;mutex=new Mutex(true,"Local\\PetsUtility",out created);if(!created){try{using(var signal=EventWaitHandle.OpenExisting("Local\\PetsUtility.OpenPanel"))signal.Set();}catch(WaitHandleCannotBeOpenedException){MessageBox.Show("Pets Utility уже запущена. Открой панель двойным щелчком по значку в области уведомлений.","Pets Utility");}mutex.Dispose();return;}var openPanel=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\PetsUtility.OpenPanel");RegisteredWaitHandle openRegistration=null;
   AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
   var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
   Host host=null;app.DispatcherUnhandledException+=(s,e)=>{try{File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"error.log"),DateTime.Now+" "+e.Exception+Environment.NewLine);}catch{}MessageBox.Show("Ошибка Pets Utility: "+e.Exception.Message,"Pets Utility");e.Handled=true;};
   try{host=new Host();host.Start();openRegistration=ThreadPool.RegisterWaitForSingleObject(openPanel,delegate{app.Dispatcher.BeginInvoke(new Action(()=>{if(!host.Exiting)host.ShowPanel();}));},null,Timeout.Infinite,false);app.Run();}catch(Exception ex){MessageBox.Show(ex.ToString(),"Не удалось запустить Pets Utility");}finally{if(openRegistration!=null)openRegistration.Unregister(null);openPanel.Dispose();mutex.ReleaseMutex();mutex.Dispose();}
  }

 }
}
