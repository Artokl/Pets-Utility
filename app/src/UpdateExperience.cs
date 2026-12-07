using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;using System.Web.Script.Serialization;using System.Windows;using System.Windows.Controls;
namespace ShifrDesk {
 public class ReleaseNotes {public string version{get;set;}public List<string> items{get;set;}}
 public static class UpdateExperience {
  public static bool BeginVersion(Settings settings,string version){bool first=settings.LastSeenAppVersion!=version;settings.LastSeenAppVersion=version;return first;}
  public static ReleaseInfo Newer(IEnumerable<ReleaseInfo> releases,string installed){return releases.Where(r=>r.Version>new Version(installed)).OrderByDescending(r=>r.Version).FirstOrDefault();}
  public static string[] ReleaseItems(string notes){var items=(notes??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(line=>line.Trim().TrimStart('-','*','•','#',' ').Trim()).Where(line=>line.Length>0).ToArray();return items.Length>0?items:new[]{"В этом релизе нет описания изменений."};}
  public static string[] Notes(string root,string version){try{var notes=new JavaScriptSerializer().Deserialize<ReleaseNotes>(File.ReadAllText(Path.Combine(root,"assets/release-notes.json")));if(notes.version==version&&notes.items!=null)return notes.items.ToArray();}catch{}return new[]{"Установлена новая версия Pets Utility."};}
 }
 public partial class ControlWindow {
  System.Windows.Threading.DispatcherTimer backgroundUpdates;
  public void StartUpdateMonitoring(){if(backgroundUpdates!=null)return;backgroundUpdates=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(15)};backgroundUpdates.Tick+=delegate{CheckAutomaticUpdates();};backgroundUpdates.Start();Closed+=delegate{backgroundUpdates.Stop();};}
  bool automaticUpdateBusy,updateWindowOpen;string notifiedUpdate="";Border updateNotice;TextBlock updateNoticeText;List<ReleaseInfo> cachedReleases=new List<ReleaseInfo>();string autoUpdateError="";Task<List<ReleaseInfo>> releaseRequest;string requestRepo;
  public void OpenUpdates(){Navigate("Обновления");}
  Border BuildUpdateNotice(){var p=U.Stack();updateNoticeText=U.Text("",15,"#DDCCFF");p.Children.Add(updateNoticeText);var row=U.Row();row.Children.Add(U.Button("Открыть обновления",OpenUpdates,true));row.Children.Add(U.Button("Закрыть",()=>updateNotice.Visibility=Visibility.Collapsed));p.Children.Add(row);var result=U.Card(p);result.Visibility=Visibility.Collapsed;return result;}
  async Task<List<ReleaseInfo>> LoadReleases(string repo){repo=UpdateClient.Repository(repo);if(releaseRequest!=null&&!releaseRequest.IsCompleted&&requestRepo==repo)return await releaseRequest;requestRepo=repo;releaseRequest=Task.Run(()=>UpdateClient.Check(repo));var found=await releaseRequest;cachedReleases=found;DisplayAvailableUpdate(found);return found;}
  void DisplayAvailableUpdate(List<ReleaseInfo> found){var next=UpdateExperience.Newer(found,ProductInfo.Version);updateNotice.Visibility=next==null?Visibility.Collapsed:Visibility.Visible;if(next!=null)updateNoticeText.Text="Есть новая версия приложения — "+next.Version.ToString(3);if(nav.ContainsKey("Обновления"))nav["Обновления"].ToolTip=next==null?"Проверить обновления":"Доступна версия "+next.Version.ToString(3);}
  void UpdateWindowVisibility(){bool open=IsVisible&&WindowState!=WindowState.Minimized;if(open==updateWindowOpen)return;updateWindowOpen=open;if(open)CheckAutomaticUpdates();}
  public async void CheckAutomaticUpdates(){if(!h.Config.AutoCheckUpdates||automaticUpdateBusy)return;automaticUpdateBusy=true;try{var found=await LoadReleases(h.Config.UpdateRepository);autoUpdateError="";var next=UpdateExperience.Newer(found,ProductInfo.Version);if(next!=null&&notifiedUpdate!=next.Version.ToString(3)){notifiedUpdate=next.Version.ToString(3);h.NotifyUpdate(notifiedUpdate);}}catch(Exception e){autoUpdateError=UpdateClient.Friendly(e);h.AddEvent("Проверка обновлений",autoUpdateError);}finally{automaticUpdateBusy=false;}}
  void AddWhatsNew(){if(!h.ShowWhatsNew)return;var panel=U.Stack();panel.Children.Add(U.Text("Что нового в "+ProductInfo.Version,20));foreach(var item in UpdateExperience.Notes(h.Root,ProductInfo.Version))panel.Children.Add(U.Text("• "+item,13,"#B8B3C4"));panel.Children.Add(U.Button("Понятно",()=>{h.ShowWhatsNew=false;Navigate("Обзор");}));body.Children.Add(U.Card(panel));}
 }
}
