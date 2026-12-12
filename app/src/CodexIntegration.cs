using System;using System.IO;using System.Text;using System.Diagnostics;using System.Runtime.InteropServices;using System.Xml;using System.Windows;using System.Windows.Controls;
namespace ShifrDesk {
 public class CodexAvailability {
  public bool CanOpen,DesktopAvailable,Running;public string Handler="",Message="";
 }
 public static class CodexIntegration {
  public const string StandaloneStatus="Codex не найден. Питомец работает самостоятельно. Для создания питомцев и анимаций нужен настольный Codex. Если он установлен — проверь регистрацию ссылок codex://.";
  public const string FailedMessage="Не удалось открыть Codex. Запрос сохранён — нажми «Скопировать запрос» и отправь его вручную. Проверь установку приложения и регистрацию ссылок codex://.";
  public const string MissingMessage="Codex не найден или не зарегистрирован для ссылок codex://. Питомец работает самостоятельно. Запрос сохранён — его можно скопировать и отправить после установки Codex.";
  [DllImport("Shlwapi.dll",CharSet=CharSet.Unicode)]static extern int AssocQueryString(uint flags,uint type,string association,string extra,StringBuilder output,ref uint length);
  internal static string Association(uint type){try{uint count=32768;var value=new StringBuilder((int)count);return AssocQueryString(0x11540,type,"codex",null,value,ref count)==0?value.ToString():"";}catch{return "";}}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint bufferLength,IntPtr buffer);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder path);
  public static bool InstalledPackage(string appId){IntPtr names=IntPtr.Zero,buffer=IntPtr.Zero;try{
   int split=(appId??"").IndexOf('!');if(split<=0||split==appId.Length-1)return false;string family=appId.Substring(0,split),application=appId.Substring(split+1);uint count=0,length=0;
   if(GetPackagesByPackageFamily(family,ref count,IntPtr.Zero,ref length,IntPtr.Zero)!=122||count==0||count>256||length>1048576)return false;
   names=Marshal.AllocHGlobal(checked((int)count*IntPtr.Size));buffer=Marshal.AllocHGlobal(checked((int)length*2));if(GetPackagesByPackageFamily(family,ref count,names,ref length,buffer)!=0)return false;
   for(int i=0;i<count;i++){string fullName=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));uint size=0;if(GetPackagePathByFullName(fullName,ref size,null)!=122||size==0||size>32768)continue;var path=new StringBuilder((int)size);if(GetPackagePathByFullName(fullName,ref size,path)!=0)continue;string manifest=Path.Combine(path.ToString(),"AppxManifest.xml");if(!File.Exists(manifest))continue;
    var xml=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(manifest,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))xml.Load(reader);
    foreach(XmlElement entry in xml.SelectNodes("/*[local-name()='Package']/*[local-name()='Applications']/*[local-name()='Application']")){if(entry.GetAttribute("Id")!=application)continue;bool protocol=false;foreach(XmlElement value in entry.SelectNodes(".//*[local-name()='Protocol']"))if(value.GetAttribute("Name")=="codex")protocol=true;if(!protocol)continue;string executable=entry.GetAttribute("Executable");if(String.IsNullOrWhiteSpace(executable))continue;string root=Path.GetFullPath(path.ToString()).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,target=Path.GetFullPath(Path.Combine(root,executable.Replace('/',Path.DirectorySeparatorChar)));if(target.StartsWith(root,StringComparison.OrdinalIgnoreCase)&&File.Exists(target))return true;}
   }return false;
  }catch{return false;}finally{if(names!=IntPtr.Zero)Marshal.FreeHGlobal(names);if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);}}
  static bool DesktopRunning(){foreach(string name in new[]{"ChatGPT","Codex"}){Process[] processes;try{processes=Process.GetProcessesByName(name);}catch{continue;}foreach(var process in processes)using(process)try{if(process.MainWindowHandle!=IntPtr.Zero)return true;}catch{}}return false;}
  public static CodexAvailability Evaluate(string executable,string appId,string name,bool running,Func<string,bool> exists,Func<string,bool> packageInstalled=null){
   // Store/MSIX handlers have an AppUserModelID instead of an executable command.
   bool registered=!String.IsNullOrWhiteSpace(executable)?exists(executable):!String.IsNullOrWhiteSpace(appId)&&!String.IsNullOrWhiteSpace(name)&&(packageInstalled??InstalledPackage)(appId);
   return new CodexAvailability{CanOpen=registered,DesktopAvailable=registered,Running=running,Handler=name??"",Message=registered?"Codex установлен и доступен для открытия запросов"+(String.IsNullOrWhiteSpace(name)?"":" · "+name):StandaloneStatus};
  }
  public static CodexAvailability Probe(){return Evaluate(Association(2),Association(21),Association(4),DesktopRunning(),File.Exists);}
  public static CodexAvailability Failed(bool running){return Evaluate("","","",running,File.Exists);}
  public static bool UseNativeDock(Settings settings,CodexAvailability codex){return settings.NativeDockEnabled&&codex!=null&&codex.DesktopAvailable;}
  public static void Open(string prompt,CodexAvailability codex,Action<string> launch){if(codex==null||!codex.CanOpen)throw new InvalidOperationException(MissingMessage);launch(PetCodexBridge.BuildUri(prompt));}
 }
 public partial class ControlWindow {
  TextBlock codexIntegrationLabel,codexIntegrationIcon;Border codexIntegrationCircle;
  void RefreshCodexStatus(){if(codexIntegrationLabel==null)return;bool found=h.Codex.CanOpen;codexIntegrationLabel.Text=h.Codex.Message;codexIntegrationIcon.Text=found?"✓":"×";codexIntegrationIcon.Foreground=U.Brush(found?"#78E5A5":"#FF98A4");codexIntegrationCircle.Background=U.Brush(found?"#205A3D":"#602D37");System.Windows.Automation.AutomationProperties.SetName(codexIntegrationCircle,found?"Codex найден":"Codex не найден");}
  void AddCodexStatus(){var panel=U.Stack();panel.Children.Add(U.Text("Подключение к Codex",17));var row=new Grid();row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});row.ColumnDefinitions.Add(new ColumnDefinition());codexIntegrationIcon=U.Text("",15);codexIntegrationIcon.Margin=new Thickness(0);codexIntegrationIcon.FontWeight=System.Windows.FontWeights.Bold;codexIntegrationIcon.HorizontalAlignment=HorizontalAlignment.Center;codexIntegrationIcon.VerticalAlignment=VerticalAlignment.Center;codexIntegrationCircle=new Border{Width=24,Height=24,CornerRadius=new CornerRadius(12),Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Top,Child=codexIntegrationIcon};row.Children.Add(codexIntegrationCircle);codexIntegrationLabel=U.Text("",13,"#AAA6B7");Grid.SetColumn(codexIntegrationLabel,1);row.Children.Add(codexIntegrationLabel);panel.Children.Add(row);panel.Children.Add(U.Button("Проверить Codex",()=>h.RefreshCodex()));RefreshCodexStatus();body.Children.Add(U.Card(panel));}
 }
}
