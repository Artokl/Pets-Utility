using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ShifrDesk {
 public static class StandardMotions {
  static readonly HashSet<string> ids=new HashSet<string>{"anim_shifr_climb_up_v1","anim_shifr_climb_down_v1","anim_shifr_joy_v1"};
  public static bool Contains(string key){return key!=null&&ids.Contains(key);}
 }
 public class CustomAnimation {
  public string Id {get;set;} public string Name {get;set;} public string PetId {get;set;} public string SpriteFile {get;set;}
  public int Count {get;set;} public int FrameMilliseconds {get;set;}
  public AnimationInfo Info(){return new AnimationInfo(Id,Name,StandardMotions.Contains(Id)?"Стандартная анимация библиотеки Шифра.":"Свои кадры выбранного питомца.",-1,Count,FrameMilliseconds,FrameMilliseconds);}
 }
 public class AnimationStore {
  public string Root;public string Error="";
  Dictionary<string,ImageSource[]> frames=new Dictionary<string,ImageSource[]>();
  Dictionary<string,string> stamps=new Dictionary<string,string>();
  public AnimationStore(string appRoot){Root=Path.Combine(appRoot,"animations");Directory.CreateDirectory(Root);Directory.CreateDirectory(Path.Combine(Root,"inbox"));Directory.CreateDirectory(Path.Combine(Root,"requests"));}
  static BitmapSource Read(string path){if(new FileInfo(path).Length>32*1024*1024)throw new Exception("PNG должен быть меньше 32 МБ.");BitmapSource b;using(var file=File.OpenRead(path)){var decoder=BitmapDecoder.Create(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);if(!(decoder is PngBitmapDecoder))throw new Exception("Выбери PNG, а не файл другого формата.");b=decoder.Frames[0];b.Freeze();}if(b.PixelHeight!=208||b.PixelWidth%192!=0||b.PixelWidth<384||b.PixelWidth>192*64)throw new Exception("Нужна горизонтальная PNG-лента: 2–64 кадра 192 × 208, высота 208 px.");return b;}
  public void Validate(CustomAnimation a){if(a==null||!PetLibrary.ValidId(a.Id)||!a.Id.StartsWith("anim_")||!PetLibrary.ValidId(a.PetId)||String.IsNullOrWhiteSpace(a.Name)||a.Name.Length>100||a.FrameMilliseconds<40||a.FrameMilliseconds>2000)throw new Exception("Проверь имя, питомца и время кадра (40–2000 мс).");string path=PetLibrary.ResolveSprite(Root,a.SpriteFile);var file=new FileInfo(path);string stamp=path+":"+file.Length+":"+file.LastWriteTimeUtc.Ticks+":"+a.Count;string old;if(stamps.TryGetValue(a.Id,out old)&&old==stamp)return;var bitmap=Read(path);if(a.Count!=bitmap.PixelWidth/192)throw new Exception("Число кадров не совпадает с PNG.");var crop=new ImageSource[a.Count];for(int i=0;i<crop.Length;i++){var image=new CroppedBitmap(bitmap,new Int32Rect(i*192,0,192,208));image.Freeze();crop[i]=image;}frames[a.Id]=crop;stamps[a.Id]=stamp;}
  public CustomAnimation Import(Settings settings,string path,string name,string petId,int frameMs){var bitmap=Read(path);var a=new CustomAnimation{Id="anim_"+Guid.NewGuid().ToString("N"),Name=(name??"").Trim(),PetId=petId,Count=bitmap.PixelWidth/192,FrameMilliseconds=frameMs};a.SpriteFile=a.Id+".png";if(String.IsNullOrWhiteSpace(a.Name)||a.Name.Length>100||!PetLibrary.ValidId(petId)||frameMs<40||frameMs>2000)throw new Exception("Укажи имя, выбери питомца и время кадра от 40 до 2000 мс.");string target=PetLibrary.ResolveSprite(Root,a.SpriteFile);File.Copy(path,target);try{Validate(a);settings.CustomAnimations.Add(a);return a;}catch{File.Delete(target);throw;}}
  public CustomAnimation Find(Settings s,string key){return s.CustomAnimations.FirstOrDefault(a=>a!=null&&a.Id==key&&a.PetId==s.SelectedPetId);}
  public bool TryFrame(Settings s,string key,double elapsed,out ImageSource result){result=null;var a=Find(s,key);if(a==null)return false;try{Validate(a);var list=frames[a.Id];int index=(int)(Math.Max(0,elapsed)/a.FrameMilliseconds)%list.Length;result=list[index];return true;}catch(Exception e){Error=e.Message;return false;}}
  public int ReadInbox(Settings s){int added=0;foreach(string path in Directory.GetFiles(Path.Combine(Root,"inbox"),"*.json")){try{if(new FileInfo(path).Length>65536)throw new Exception("Слишком большой файл описания.");var a=new JavaScriptSerializer().Deserialize<CustomAnimation>(File.ReadAllText(path));Validate(a);var existing=s.CustomAnimations.FirstOrDefault(x=>x.Id==a.Id);if(existing!=null)throw new Exception("ID анимации уже существует. Для новой анимации нужен новый ID.");string done=path+".imported";if(File.Exists(done))throw new Exception("Такой импорт уже обработан.");File.Move(path,done);s.CustomAnimations.Add(a);added++;Error="";}catch(Exception e){Error=Path.GetFileName(path)+": "+e.Message;}}return added;}
  public static string RequestName(string name,string concept){if(!String.IsNullOrWhiteSpace(name))return name.Trim();string text=String.Join(" ",(concept??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries));return text.Length<=60?text:text.Substring(0,57).TrimEnd()+"…";}
  public AnimationDraft Prepare(Settings s,PetEntry pet,string name,string concept,int frameMs){name=RequestName(name,concept);if(pet==null)throw new Exception("Сначала выбери питомца в библиотеке.");if(String.IsNullOrWhiteSpace(name)||name.Trim().Length>100||String.IsNullOrWhiteSpace(concept)||concept.Length>12000||frameMs<40||frameMs>2000)throw new Exception("Опиши движение. Название можно оставить пустым; выбери темп.");string id="anim_"+Guid.NewGuid().ToString("N");var spec=new CustomAnimation{Id=id,Name=name.Trim(),PetId=pet.Id,SpriteFile=id+".png",Count=8,FrameMilliseconds=frameMs};string request=Path.Combine(Root,"requests",id+".txt");string prompt="Создай новую анимацию для Pets Utility. Прочитай задание: "+request+". Пользователь уже описал движение; не проси его загружать изображения или готовить кадры. Используй навык imagegen для новых кадров, сохрани характер и внешний вид питомца из указанного референса. Проверь геометрию, прозрачность, плавность цикла и только затем экспортируй PNG и JSON. Это новая локальная анимация утилиты, не создание второго питомца и не замена встроенного атласа Codex.";
   string brief="Pets Utility — новая анимация\nИмя: "+spec.Name+"\nДвижение: "+concept+"\nРеференс персонажа (полный атлас): "+pet.FullPath+"\nСоздай зацикленную горизонтальную PNG-ленту: 8 кадров по 192 × 208, итог 1536 × 208, прозрачный фон. Одинаковый масштаб, опорная линия и положение персонажа, без текста.\nPNG: "+Path.Combine(Root,spec.SpriteFile)+"\nМетаданные: "+Path.Combine(Root,"inbox",id+".json")+"\nПосле проверки PNG запиши JSON атомарно через временный файл. Содержимое JSON:\n"+new JavaScriptSerializer().Serialize(spec)+"\nЕсли выбираешь другое число кадров (2–64), обнови Count и ширину PNG. Не меняй settings.json, библиотеку питомцев, привязку Mini или файлы Codex. Утилита сама проверит и подхватит экспорт. Не утверждай, что новые кадры загружены в облачные Pets.\n";PetLibrary.AtomicJson(request,brief);return new AnimationDraft{File=request,Prompt=prompt,Uri=PetCodexBridge.BuildUri(prompt)};
  }
 }
 public class AnimationDraft {public string File,Prompt,Uri;}
 public class BehaviorRule {
  public string Id {get;set;}public string Name {get;set;}public string PetId {get;set;}public string Trigger {get;set;}public string Animation {get;set;}public int DelaySeconds {get;set;}public int Seconds {get;set;}public bool Enabled {get;set;}
  public BehaviorRule(){Enabled=true;}
  public static readonly string[] Triggers={"working","thinking","ready","idle","failed","greeting","hover","click","drag-right","drag-left","drag-up","drag-down"};
  public static bool Drag(string key){return key!=null&&key.StartsWith("drag-")&&Triggers.Contains(key);}
  public static bool Gesture(string key){return key=="greeting"||key=="hover"||key=="click";}
  public static BehaviorRule Find(Settings s,string trigger){return s.Rules.FirstOrDefault(r=>r!=null&&r.Enabled&&r.PetId==s.SelectedPetId&&r.Trigger==trigger);}
  public static void Validate(Settings s,BehaviorRule r,IEnumerable<AnimationInfo> animations){if(r==null||String.IsNullOrWhiteSpace(r.Name)||r.Name.Length>100||!PetLibrary.ValidId(r.PetId)||!Triggers.Contains(r.Trigger)||r.Seconds<0||r.Seconds>3600||r.DelaySeconds<0||r.DelaySeconds>3600||!animations.Any(a=>a.Key==r.Animation))throw new Exception("Проверь имя, событие, анимацию и время (0–3600 секунд).");if(Gesture(r.Trigger)&&(r.DelaySeconds!=0||r.Seconds==0))throw new Exception("Для щелчка, наведения и запуска: задержка 0 и длительность 1–3600 секунд.");if(Drag(r.Trigger)&&(r.DelaySeconds!=0||r.Seconds!=0))throw new Exception("Перетаскивание: задержка 0, длительность 0 — пока держишь питомца мышью.");if(s.Rules.Any(x=>x!=null&&x.Id!=r.Id&&x.PetId==r.PetId&&x.Trigger==r.Trigger))throw new Exception("Для этого события уже есть правило. Измени прежнее или выбери другое событие.");}
  public static string EventAnimation(Settings s,string trigger){var rule=Find(s,trigger);return rule==null?s.ScopedAnimation(trigger):rule.Animation;}
 }
 public class RuleClock {
  string current="";DateTime entered;
  public void Reset(){current="";}
  public BehaviorRule Resolve(Settings s,string trigger,DateTime now){string next=s.SelectedPetId+":"+trigger;if(current!=next){current=next;entered=now;}if(!s.Auto)return null;var r=BehaviorRule.Find(s,trigger);if(r==null||BehaviorRule.Gesture(trigger))return null;double elapsed=(now-entered).TotalSeconds-r.DelaySeconds;return elapsed>=0&&(r.Seconds==0||elapsed<r.Seconds)?r:null;}
 }
}
