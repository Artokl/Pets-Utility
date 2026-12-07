using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ShifrDesk {
 public class Scene { public string Name {get;set;} public string Animation {get;set;} public int Seconds {get;set;} public Scene(){Name="Моя функция";Animation="waving";Seconds=5;} }
 public class Settings {
  public string PetName {get;set;} public string SelectedPetId {get;set;} public string SourcePath {get;set;} public double Size {get;set;} public double Opacity {get;set;}
  public bool FollowActiveChat {get;set;} public string UpdateRepository {get;set;} public bool AutoCheckUpdates {get;set;} public string LastSeenAppVersion {get;set;}
  public double Left {get;set;} public double Top {get;set;} public bool Topmost {get;set;} public bool FollowCursor {get;set;}
  public bool HoverJump {get;set;} public bool Welcome {get;set;} public bool ThinkBetweenTools {get;set;} public bool Auto {get;set;}
  public bool NativeDockEnabled {get;set;} public bool MoveMiniWithPet {get;set;} public long NativeWindowHandle {get;set;} public int NativeProcessId {get;set;}
  public double NativeRightOffset {get;set;} public double NativeBottomOffset {get;set;}
  public Dictionary<string,string> Bindings {get;set;} public List<Scene> Scenes {get;set;}
  public List<CustomAnimation> CustomAnimations {get;set;} public List<BehaviorRule> Rules {get;set;}
  public Settings(){FollowActiveChat=true;PetName="Питомец";SourcePath="";UpdateRepository="Artokl/Pets-Utility";AutoCheckUpdates=true;LastSeenAppVersion="";Size=176;Opacity=1;Left=-10000;Top=-10000;Topmost=true;FollowCursor=true;HoverJump=true;Welcome=true;Auto=true;ThinkBetweenTools=false;NativeDockEnabled=true;MoveMiniWithPet=true;
   Bindings=new Dictionary<string,string>{{"idle","idle"},{"working","running"},{"thinking","review"},{"ready","review"},{"waiting","waiting"},{"failed","failed"},{"greeting","waving"},{"hover","jumping"},{"click","waving"},{"drag-right","running-right"},{"drag-left","running-left"},{"drag-up","idle"},{"drag-down","idle"}};Scenes=new List<Scene>();CustomAnimations=new List<CustomAnimation>();Rules=new List<BehaviorRule>();}
  public string Animation(string trigger){string value;return Bindings.TryGetValue(trigger,out value)?value:"idle";}
  public string ScopedAnimation(string trigger){string key=Animation(trigger);return key.StartsWith("anim_")&&!CustomAnimations.Any(a=>a!=null&&a.Id==key&&a.PetId==SelectedPetId)?new Settings().Animation(trigger):key;}
  public static Settings Load(string path){try {var s= new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(path,Encoding.UTF8));if(s==null)return new Settings();var defaults=new Settings();if(s.Bindings==null)s.Bindings=defaults.Bindings;foreach(var e in defaults.Bindings)if(!s.Bindings.ContainsKey(e.Key))s.Bindings[e.Key]=e.Value;if(s.Scenes==null)s.Scenes=new List<Scene>();if(s.CustomAnimations==null)s.CustomAnimations=new List<CustomAnimation>();if(s.Rules==null)s.Rules=new List<BehaviorRule>();s.Size=Math.Max(96,Math.Min(300,s.Size));s.Opacity=Math.Max(.35,Math.Min(1,s.Opacity));return s;}catch{return new Settings();}}
  public void Save(string path){string temp=path+".tmp";File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this),Encoding.UTF8);if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}
 }
 public class AnimationPlayback {
  string key="";double started;bool wasContinuous;
  static bool Walk(string value){return value=="running-right"||value=="running-left";}
  public double Elapsed(string next,double now){return Elapsed(next,now,false);}
  public double Elapsed(string next,double now,bool continuous){if(next!=key||continuous!=wasContinuous){if(!((Walk(key)&&Walk(next))||(continuous&&wasContinuous)))started=now;key=next;}wasContinuous=continuous;return Math.Max(0,now-started);}
 }
 public class DragDirection {
  double anchorX,anchorY;public bool Right=true;public string Trigger="drag-right";
  public void Begin(double x){Begin(x,0);}public void Update(double x){Update(x,0);}
  public void Begin(double x,double y){anchorX=x;anchorY=y;Right=true;Trigger="drag-right";}
  public void Update(double x,double y){double dx=x-anchorX,dy=y-anchorY,ax=Math.Abs(dx),ay=Math.Abs(dy);if(Math.Max(ax,ay)<6)return;bool vertical=Trigger=="drag-up"||Trigger=="drag-down";if(ay>ax*1.35)vertical=true;else if(ax>ay*1.35)vertical=false;if(vertical)Trigger=dy<0?"drag-up":"drag-down";else{Right=dx>0;Trigger=Right?"drag-right":"drag-left";}anchorX=x;anchorY=y;}
 }
 public class AnimationInfo {
  public string Key,Title,Description;public int Row,Count;public int[] Durations;
  public AnimationInfo(string k,string title,string desc,int row,int count,int ms,int last){Key=k;Title=title;Description=desc;Row=row;Count=count;Durations=Enumerable.Range(0,count).Select(i=>i==count-1?last:ms).ToArray();}
  public AnimationInfo(string k,string title,string desc,int row,int[] durations){Key=k;Title=title;Description=desc;Row=row;Count=durations.Length;Durations=(int[])durations.Clone();}
  public override string ToString(){return Title;}
  public static readonly AnimationInfo[] All={
   // Codex 26.1201.5006: native idle durations [280,110,110,140,140,320] multiplied by its built-in factor 6.
   new AnimationInfo("idle","Покой","Стандартное дыхание Codex с исходными длительностями кадров. Цикл 6,6 секунды.",0,new[]{1680,660,660,840,840,1920}),
   new AnimationInfo("running-right","Движение вправо","Шаги вправо во время перетаскивания питомца. Это движение окна, а не работа Codex.",1,8,120,220),
   new AnimationInfo("running-left","Движение влево","Шаги влево во время перетаскивания питомца.",2,8,120,220),
   new AnimationInfo("waving","Приветствие","Приветственный жест выбранного питомца. Можно назначить на запуск, щелчок или правило поведения.",3,4,140,280),
   new AnimationInfo("jumping","Прыжок","Приседание, подъём и приземление. По умолчанию реагирует на наведение мыши в покое.",4,5,140,280),
   new AnimationInfo("failed","Неудача","Реакция выбранного питомца на прерывание ответа или ошибку. Ошибка одной команды не означает провал всего ответа.",5,8,140,240),
   new AnimationInfo("waiting","Ждёт тебя","Анимация ожидания решения пользователя. Сейчас включается вручную: надёжное автоматическое ожидание разрешения ещё не подключено.",6,6,150,260),
   new AnimationInfo("running","Работа","Рабочая анимация выбранного питомца. Цикл продолжается до конца активного ответа.",7,6,120,220),
   new AnimationInfo("review","Размышление / результат","Анимация выбранного питомца для готового результата или короткой реакции на событие размышления. Обычная пауза между инструментами не включает её.",8,6,150,280),
   new AnimationInfo("climb-up","Подъём","Вертикальный шаг на основе кадров движения выбранного питомца. Подходит для перетаскивания вверх.",1,8,120,220),
   new AnimationInfo("climb-down","Спуск","Вертикальный шаг на основе кадров движения выбранного питомца. Подходит для перетаскивания вниз.",2,8,120,220),
   new AnimationInfo("joy","Радость","Праздничный прыжок на основе собственных кадров выбранного питомца.",4,5,140,280)
  };
  public static AnimationInfo Find(string key){return All.FirstOrDefault(x=>x.Key==key)??All[0];}
 }
 public class MotionPose {
  public double Y,Angle,Scale=1;
  public static MotionPose For(string key,double milliseconds){double phase=(milliseconds%900)/900,beat=Math.Sin(phase*Math.PI*2);var pose=new MotionPose();if(key=="climb-up"||key=="climb-down"){pose.Y=(key=="climb-up"?-1:1)*3*beat;pose.Angle=3*beat;}else if(key=="joy"){pose.Y=-10*Math.Pow(Math.Sin(Math.PI*phase),2);pose.Angle=4*beat;pose.Scale=1+.025*Math.Sin(Math.PI*phase);}return pose;}
 }
 public class TriggerInfo {
  public string Key,Title,Explanation;public TriggerInfo(string k,string t,string d){Key=k;Title=t;Explanation=d;}
  public override string ToString(){return Title;}
  public static readonly TriggerInfo[] All={
   new TriggerInfo("working","Активная работа","От task_started до task_complete. Паузы без записей не сбрасывают состояние. По умолчанию рабочая анимация продолжается весь ответ."),
   new TriggerInfo("thinking","Событие размышления","Короткая реакция на запись reasoning в журнале. Отсутствие инструмента больше не считается размышлением. Сигнал приходит с задержкой и не показывает точное внутреннее состояние модели."),
   new TriggerInfo("ready","Ответ завершён","Явное событие task_complete. Реакция показывается 6 секунд, затем включается покой. Не означает, что результат уже проверен человеком."),
   new TriggerInfo("idle","Покой","Активного ответа нет. В этом состоянии разрешено следить за мышью. После остановки мыши обычная анимация возобновляется."),
   new TriggerInfo("waiting","Ожидание ввода · вручную","Включается кнопкой «Ждёт меня». Журнал проверенного чата не дал надёжного отдельного события разрешения. Автоматическое распознавание не имитируется."),
   new TriggerInfo("failed","Прерывание / сбой","События turn_aborted или task_failed, если они присутствуют. Такая реакция также доступна вручную. Полный набор сбоев текущего Codex ещё не проверен."),
   new TriggerInfo("greeting","Запуск приложения","Короткое знакомство на 3 секунды. В отличие от встроенного питомца, здесь его можно включать и выключать."),
   new TriggerInfo("hover","Наведение мыши","Короткая реакция при входе указателя на питомца. Во время работы отключена, чтобы не перебивать рабочую анимацию."),
   new TriggerInfo("click","Щелчок по питомцу","Короткое нажатие без перетаскивания. Двойной щелчок всегда открывает панель управления."),
   new TriggerInfo("drag-right","Перетаскивание вправо","Выбранная анимация играет, пока окно перемещается вправо. После отпускания возвращается автоматическое состояние."),
   new TriggerInfo("drag-left","Перетаскивание влево","Выбранная анимация играет, пока окно перемещается влево."),
   new TriggerInfo("drag-up","Перетаскивание вверх","Выбранное движение повторяется, пока ты тянешь питомца вверх. Назначь созданную по описанию анимацию в своём правиле. После отпускания возвращается обычное состояние. Пока движение не назначено, используется покой."),
   new TriggerInfo("drag-down","Перетаскивание вниз","Выбранное движение повторяется, пока ты тянешь питомца вниз. Для спуска можно назначить отдельную анимацию. Небольшое дрожание мыши не меняет направление.")
  };
 }
 public class ActivityState {
  public bool Active;public string TurnId="";public DateTime StartedUtc;public DateTime CompletedUtc;public DateTime LastEventUtc;
  public bool Failed;public string FailureCode="";public HashSet<string> Pending=new HashSet<string>();public int CompletedTurns;
  public DateTime ReasoningUtc=DateTime.MinValue,LastWorkUtc=DateTime.MinValue,WorkUntil=DateTime.MinValue;
  public string Phase(bool enabled){return Phase(enabled,DateTime.UtcNow);}
  public string Phase(bool enabled,DateTime now){if(Active)return enabled&&Pending.Count==0&&now>=WorkUntil&&ReasoningUtc>LastWorkUtc&&ReasoningUtc<=now&&(now-ReasoningUtc).TotalSeconds<3?"thinking":"working";if(Failed&&(now-CompletedUtc).TotalSeconds<8)return "failed";if(CompletedUtc!=DateTime.MinValue&&(now-CompletedUtc).TotalSeconds<6)return "ready";return "idle";}
  public void Work(DateTime stamp){LastWorkUtc=stamp;ReasoningUtc=DateTime.MinValue;WorkUntil=stamp.AddSeconds(3);}
  public void Clear(){Active=false;Pending.Clear();Failed=false;FailureCode="";CompletedUtc=DateTime.MinValue;ReasoningUtc=LastWorkUtc=WorkUntil=DateTime.MinValue;}
 }
 public class ActivityEvent {public DateTime At;public string Kind;public string Detail;public ActivityEvent(string k,string d){At=DateTime.Now;Kind=k;Detail=d;}public override string ToString(){return At.ToString("HH:mm:ss")+"   "+Kind+"   "+Detail;}}
 public class RolloutReader : IDisposable {
  public ActivityState State=new ActivityState();public string PathValue;public string Error="";public string ThreadId="";public long BytesRead;public bool Subagent;
  public event Action<ActivityEvent> Event;private FileStream stream;private Decoder decoder=Encoding.UTF8.GetDecoder();private StringBuilder partial=new StringBuilder();
  static Regex typeRx=new Regex("\"type\"\\s*:\\s*\"([^\"]+)\"",RegexOptions.Compiled);
  static Regex callRx=new Regex("\"call_id\"\\s*:\\s*\"([^\"]+)\"",RegexOptions.Compiled);
  JavaScriptSerializer json=new JavaScriptSerializer {MaxJsonLength=67108864};private bool initial=true;
  public RolloutReader(string path){PathValue=path;}
  void Emit(string kind,string detail){if(!initial&&Event!=null)Event(new ActivityEvent(kind,detail));}
  static string Str(Dictionary<string,object> d,string key){object v;return d.TryGetValue(key,out v)&&v!=null?Convert.ToString(v):"";}
  public void Feed(string line){
   MatchCollection types=typeRx.Matches(line.Length>4096?line.Substring(0,4096):line);if(types.Count<2)return;
   string outer=types[0].Groups[1].Value,kind=types[1].Groups[1].Value;
   DateTime stamp;var stampMatch=Regex.Match(line,"\"timestamp\"\\s*:\\s*\"([^\"]+)\"");if(!DateTime.TryParse(stampMatch.Groups[1].Value,null,System.Globalization.DateTimeStyles.RoundtripKind,out stamp))stamp=DateTime.UtcNow;stamp=stamp.ToUniversalTime();
   if(outer=="response_item"){
    if(kind=="reasoning"){if(State.Active){State.ReasoningUtc=stamp;State.LastEventUtc=stamp;Emit("Событие размышления","Короткая реакция; точная длительность недоступна");}return;}
    if(kind=="message"||kind=="agent_message"){if(State.Active&&Regex.IsMatch(line.Substring(0,Math.Min(4096,line.Length)),"\"role\"\\s*:\\s*\"assistant\""))State.Work(stamp);return;}
    if(kind=="function_call"||kind=="custom_tool_call"||kind=="function_call_output"||kind=="custom_tool_call_output"){
     var m=callRx.Match(line);if(!m.Success)return;string id=m.Groups[1].Value;
     if(kind.EndsWith("_output")){State.Pending.Remove(id);Emit("Инструмент завершён", "Активный ответ продолжается");}
     else {State.Pending.Add(id);Emit("Вызов инструмента", "Выполняется действие");}State.Work(stamp);State.LastEventUtc=stamp;
    }return;
   }
   if(outer!="event_msg")return;
   if(kind!="task_started"&&kind!="task_complete"&&kind!="turn_aborted"&&kind!="task_failed")return;
   var e=json.Deserialize<Dictionary<string,object>>(line);object po;if(!e.TryGetValue("payload",out po))return;var p=po as Dictionary<string,object>;if(p==null)return;
   State.LastEventUtc=stamp;
   if(kind=="task_started"){State.Active=true;State.TurnId=Str(p,"turn_id");State.StartedUtc=stamp;State.CompletedUtc=DateTime.MinValue;State.Pending.Clear();State.Failed=false;State.FailureCode="";State.Work(stamp);Emit("Начало ответа","Питомец работает до явного завершения");}
   else {
    string turn=Str(p,"turn_id");if(turn!=""&&State.TurnId!=""&&turn!=State.TurnId)return;
    object error;bool hasError=p.TryGetValue("error",out error)&&error!=null&&(!(error is string)||!String.IsNullOrWhiteSpace((string)error));var details=error as Dictionary<string,object>;string status=Str(p,"status");
    State.Active=false;State.Pending.Clear();State.CompletedUtc=stamp;State.Failed=kind!="task_complete"||hasError||status=="failed"||status=="error";State.FailureCode=details==null?(State.Failed?kind:""):Str(details,"codex_error_info");if(details!=null&&State.FailureCode=="")State.FailureCode=Str(details,"code");State.CompletedTurns++;
    Emit(State.Failed?"Ответ прерван":"Ответ завершён",State.Failed?"Проверь чат Codex":"Реакция готовности, затем покой");
   }
  }
  public void Poll(){try {
   if(!File.Exists(PathValue)){Error="Журнал не найден. Выбери файл чата в источнике.";return;}
   if(stream!=null&&new FileInfo(PathValue).Length<stream.Position){Dispose();decoder=Encoding.UTF8.GetDecoder();partial.Clear();State=new ActivityState();initial=true;}
   if(stream==null){stream=new FileStream(PathValue,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);}
   byte[] b=new byte[65536];char[] chars=new char[Encoding.UTF8.GetMaxCharCount(b.Length)];int n;
   while((n=stream.Read(b,0,b.Length))>0){BytesRead+=n;int count=decoder.GetChars(b,0,n,chars,0,false);
    for(int i=0;i<count;i++){if(chars[i]=='\n'){string line=partial.ToString();partial.Clear();try{Feed(line);}catch(Exception ex){Error="Пропущена запись журнала: "+ex.GetType().Name;}}else partial.Append(chars[i]);}
   }
   Error="";initial=false;
  }catch(Exception e){Error="Не удалось прочитать журнал: "+e.Message;}}
  public void Dispose(){if(stream!=null){stream.Dispose();stream=null;}}
  public static List<string> RecentSources(string codexHome){
   var result=new List<string>();string sessions=System.IO.Path.Combine(codexHome,"sessions");if(!Directory.Exists(sessions))return result;
   // Read only metadata from the newest month; never load message text to build the picker.
   var candidates=new List<string>();DateTime today=DateTime.Now;
   for(int day=0;day<7;day++){var d=today.AddDays(-day);string dir=System.IO.Path.Combine(sessions,d.ToString("yyyy"),d.ToString("MM"),d.ToString("dd"));if(Directory.Exists(dir))candidates.AddRange(Directory.GetFiles(dir,"*.jsonl"));}
   foreach(string path in candidates.OrderByDescending(x=>System.IO.Path.GetFileName(x)).Take(150))try{
    string first;using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var sr=new StreamReader(f))first=sr.ReadLine();
    if(first==null)continue;var j=new JavaScriptSerializer {MaxJsonLength=67108864}.Deserialize<Dictionary<string,object>>(first);var p=j["payload"] as Dictionary<string,object>;if(p==null)continue;
    string source=Str(p,"thread_source");if(source=="subagent"||source=="guardian_review"||p.ContainsKey("agent_path")&&p["agent_path"]!=null)continue;
    object src;if(p.TryGetValue("source",out src)&&src is Dictionary<string,object>)continue;
    result.Add(path);
   }catch{}
   return result;
  }
 }
}
