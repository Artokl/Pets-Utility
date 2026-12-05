using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ShifrDesk {
 public class PetEntry {
  public string Id{get;set;} public string Name{get;set;} public string Description{get;set;}
  public bool IsCustom{get;set;} public string SpriteFile{get;set;} public string Source{get;set;} public string UpdatedUtc{get;set;}
  [ScriptIgnore]public string FullPath; [ScriptIgnore]public int Rows;
 }
 public class PetCatalog {public int Version{get;set;}public List<PetEntry> Pets{get;set;}}
 public class PetLibrary {
  public string Root;public List<PetEntry> Entries=new List<PetEntry>();public string Error="";public int Revision;
  string fingerprint="";Dictionary<string,List<PetEntry>> goodManifests=new Dictionary<string,List<PetEntry>>(StringComparer.OrdinalIgnoreCase);
  Dictionary<string,string> artStamps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);Dictionary<string,int> artRows=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=4194304};
  public PetLibrary(string appRoot){Root=Path.GetFullPath(Path.Combine(appRoot,"library"));Directory.CreateDirectory(Root);Directory.CreateDirectory(Path.Combine(Root,"inbox"));Directory.CreateDirectory(Path.Combine(Root,"requests"));Directory.CreateDirectory(Path.Combine(Root,"pets"));Refresh();}
  public static bool ValidId(string id){return id!=null&&Regex.IsMatch(id,@"^[A-Za-z0-9][A-Za-z0-9_-]{0,100}$");}
  public static string ResolveSprite(string root,string relative){
   if(String.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(":"))throw new Exception("Нужен относительный путь PNG внутри библиотеки");
   string prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   string path=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
   if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||!String.Equals(Path.GetExtension(path),".png",StringComparison.OrdinalIgnoreCase))throw new Exception("PNG должен находиться внутри библиотеки");
   string part=Path.GetDirectoryName(path);while(part!=null&&part.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){if(Directory.Exists(part)&&(File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new Exception("Ссылки на внешние папки не поддерживаются");part=Path.GetDirectoryName(part);}
   if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new Exception("Внешние ссылки на PNG не поддерживаются");return path;
  }
  void Validate(PetEntry entry){
   if(entry==null||!ValidId(entry.Id)||String.IsNullOrWhiteSpace(entry.Name)||entry.Name.Length>100)throw new Exception("Некорректный ID или имя питомца");
   entry.FullPath=ResolveSprite(Root,entry.SpriteFile);if(!File.Exists(entry.FullPath))throw new Exception("Спрайт ещё не сохранён: "+entry.Name);
   var file=new FileInfo(entry.FullPath);string stamp=file.Length+":"+file.LastWriteTimeUtc.Ticks;string previous;
   if(!artStamps.TryGetValue(entry.FullPath,out previous)||stamp!=previous){var atlas=new Atlas();atlas.Load(entry.FullPath);artRows[entry.FullPath]=atlas.Rows;artStamps[entry.FullPath]=stamp;}
   entry.Rows=artRows[entry.FullPath];
  }
  public bool Refresh(){
   var manifests=new List<string>();string catalog=Path.Combine(Root,"catalog.json");if(File.Exists(catalog))manifests.Add(catalog);manifests.AddRange(Directory.GetFiles(Path.Combine(Root,"inbox"),"*.json").OrderBy(x=>x,StringComparer.OrdinalIgnoreCase));
   var artwork=Directory.GetDirectories(Path.Combine(Root,"pets")).Where(p=>(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0).SelectMany(p=>Directory.GetFiles(p,"*.png"));
   var files=manifests.Concat(artwork);
   string stamp=String.Join("|",files.Select(p=>{var f=new FileInfo(p);return p+":"+f.Length+":"+f.LastWriteTimeUtc.Ticks;}));if(stamp==fingerprint)return false;
   var errors=new List<string>();var next=new Dictionary<string,PetEntry>(StringComparer.Ordinal);
   foreach(string path in manifests){
    List<PetEntry> items=null;
    try {string content=File.ReadAllText(path,Encoding.UTF8);items=path==catalog?json.Deserialize<PetCatalog>(content).Pets:new List<PetEntry>{json.Deserialize<PetEntry>(content)};if(items==null)throw new Exception("Пустой каталог");foreach(var entry in items)Validate(entry);goodManifests[path]=items;}
    catch(Exception e){errors.Add(Path.GetFileName(path)+": "+e.Message);goodManifests.TryGetValue(path,out items);}
    if(items!=null)foreach(var entry in items)next[entry.Id]=entry;
   }
   Entries=next.Values.OrderByDescending(e=>e.IsCustom).ThenBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase).ToList();Error=String.Join("\n",errors.Take(3));fingerprint=stamp;Revision++;return true;
  }
  public PetEntry Find(string id){return Entries.FirstOrDefault(e=>e.Id==id);}
  public static ImageSource Thumbnail(PetEntry entry){
   var image=new BitmapImage();image.BeginInit();image.CreateOptions=BitmapCreateOptions.IgnoreImageCache;image.UriSource=new Uri(entry.FullPath);image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=768;image.EndInit();image.Freeze();
   var frame=new CroppedBitmap(image,new System.Windows.Int32Rect(0,0,96,104));frame.Freeze();return frame;
  }
  public PetEntry ImportLocal(string path,string name){
   var check=new Atlas();check.Load(path);string id="local_"+Guid.NewGuid().ToString("N");string relative="pets/"+id+"/spritesheet.png";string target=ResolveSprite(Root,relative);Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(path,target);
   var entry=new PetEntry{Id=id,Name=String.IsNullOrWhiteSpace(name)?"Мой питомец":name,Description="Импортированный PNG",IsCustom=true,SpriteFile=relative,Source="Локальный PNG",UpdatedUtc=DateTime.UtcNow.ToString("o")};
   AtomicJson(Path.Combine(Root,"inbox",id+".json"),json.Serialize(entry));Refresh();return Find(id);
  }
  public static void AtomicJson(string path,string content){string temp=path+".tmp";File.WriteAllText(temp,content,new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}
 }
 public class PetBridgeRequest {
  public string Id{get;set;}public string Kind{get;set;}public string Name{get;set;}public string Concept{get;set;}public string LibraryRoot{get;set;}public string CreatedUtc{get;set;}
 }
 public class PetBridgeDraft {public string File,Prompt,Uri;}
 public static class PetCodexBridge {
  public static string BuildUri(string prompt){return "codex://threads/new?prompt="+Uri.EscapeDataString(prompt);}
  public static PetBridgeDraft Prepare(PetLibrary library,string kind,string name,string concept){
   if(kind!="create"&&kind!="sync")throw new Exception("Неизвестный вид запроса");
   if(kind=="create"&&String.IsNullOrWhiteSpace(concept))throw new Exception("Сначала опиши питомца, которого хочешь создать.");
   if((concept??"").Length>12000||(name??"").Length>100)throw new Exception("Сократи описание до 12 000 знаков, имя — до 100.");
   string id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
   string path=Path.Combine(library.Root,"requests",id+".json");
   var request=new PetBridgeRequest{Id=id,Kind=kind,Name=name??"",Concept=concept??"",LibraryRoot=library.Root,CreatedUtc=DateTime.UtcNow.ToString("o")};
   PetLibrary.AtomicJson(path,new JavaScriptSerializer().Serialize(request));
   string prompt="[@Pets](plugin://work-pets@openai-curated-remote) "+(kind=="create"?"Создай моего питомца через навык create-pet.":"Обнови полную библиотеку моих питомцев Pets.")+"\nПрочитай запрос: "+path+"\nИнструкция экспорта для утилиты: "+Path.Combine(library.Root,"BRIDGE.md")+"\nПосле выполнения экспортируй проверенные PNG и метаданные в указанную локальную библиотеку. Сохрани Mini в Codex, не включай вторую встроенную фигурку. Не извлекай токены или cookies.";
   return new PetBridgeDraft{File=path,Prompt=prompt,Uri=BuildUri(prompt)};
  }
 }
}
