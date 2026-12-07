using System;using System.IO;using System.Text;using System.Diagnostics;using System.Runtime.InteropServices;
namespace ShifrDesk {
 public class CodexAvailability {
  public bool CanOpen,DesktopAvailable,Running;public string Handler="",Message="";
 }
 public static class CodexIntegration {
  public const string StandaloneStatus="Codex не найден. Питомец работает самостоятельно. Для создания питомцев и анимаций нужен настольный Codex. Если он установлен — проверь регистрацию ссылок codex://.";
  public const string FailedMessage="Не удалось открыть Codex. Запрос сохранён — нажми «Скопировать запрос» и отправь его вручную. Проверь установку приложения и регистрацию ссылок codex://.";
  public const string MissingMessage="Codex не найден или не зарегистрирован для ссылок codex://. Питомец работает самостоятельно. Запрос сохранён — его можно скопировать и отправить после установки Codex.";
  [DllImport("Shlwapi.dll",CharSet=CharSet.Unicode)]static extern int AssocQueryString(uint flags,uint type,string association,string extra,StringBuilder output,ref uint length);
  static string Association(uint type){try{uint count=32768;var value=new StringBuilder((int)count);return AssocQueryString(0x11540,type,"codex",null,value,ref count)==0?value.ToString():"";}catch{return "";}}
  static bool DesktopRunning(){foreach(string name in new[]{"ChatGPT","Codex"}){Process[] processes;try{processes=Process.GetProcessesByName(name);}catch{continue;}foreach(var process in processes)using(process)try{if(process.MainWindowHandle!=IntPtr.Zero)return true;}catch{}}return false;}
  public static CodexAvailability Evaluate(string executable,string appId,string name,bool running,Func<string,bool> exists){
   // Store/MSIX handlers have an AppUserModelID instead of an executable command.
   bool registered=!String.IsNullOrWhiteSpace(executable)?exists(executable):!String.IsNullOrWhiteSpace(appId)&&!String.IsNullOrWhiteSpace(name);
   return new CodexAvailability{CanOpen=registered,DesktopAvailable=registered||running,Running=running,Handler=name??"",Message=registered?"Codex доступен: системный обработчик codex:// · "+(String.IsNullOrWhiteSpace(name)?"приложение":name):running?"Codex запущен, но ссылки codex:// не зарегистрированы. Запрос можно скопировать и отправить вручную.":StandaloneStatus};
  }
  public static CodexAvailability Probe(){return Evaluate(Association(2),Association(21),Association(4),DesktopRunning(),File.Exists);}
  public static CodexAvailability Failed(bool running){return Evaluate("","","",running,File.Exists);}
  public static bool UseNativeDock(Settings settings,CodexAvailability codex){return settings.NativeDockEnabled&&codex!=null&&codex.DesktopAvailable;}
  public static void Open(string prompt,CodexAvailability codex,Action<string> launch){if(codex==null||!codex.CanOpen)throw new InvalidOperationException(MissingMessage);launch(PetCodexBridge.BuildUri(prompt));}
 }
 public partial class ControlWindow {
  System.Windows.Controls.TextBlock codexIntegrationLabel;
  void AddCodexStatus(){var panel=U.Stack();panel.Children.Add(U.Text("Подключение к Codex",17));codexIntegrationLabel=U.Text(h.Codex.Message,13,"#AAA6B7");panel.Children.Add(codexIntegrationLabel);panel.Children.Add(U.Button("Проверить Codex",()=>{h.RefreshCodex();codexIntegrationLabel.Text=h.Codex.Message;}));body.Children.Add(U.Card(panel));}
 }
}
