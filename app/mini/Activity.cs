using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using ShifrDesk;

namespace MiniLab {
    // All journal I/O runs on one worker. Only display metadata crosses to WPF.
    internal class Activity : IDisposable {
        readonly string home;
        readonly ActiveChat selector=new ActiveChat();
        readonly List<Entry> entries=new List<Entry>();
        readonly Dictionary<string,string> names=new Dictionary<string,string>();
        DateTime indexStamp;
        string selected="";
        int errors;
        class Entry {
            public RolloutReader Reader;
            public string Id;
            public readonly Completion Completion=new Completion();
        }
        public class View {
            public string Id="", Phase="idle", Message, Path="";
            public MiniTheme Theme;
            public List<Card> Cards=new List<Card>();
        }
        public Activity(string root){home=root;}
        void Titles(){
            string file=Path.Combine(home,"session_index.jsonl");
            if(!File.Exists(file) || File.GetLastWriteTimeUtc(file)==indexStamp)return;
            var stamp=File.GetLastWriteTimeUtc(file);
            var json=new JavaScriptSerializer();
            using(var sr=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete),Encoding.UTF8)){
                string line;
                while((line=sr.ReadLine())!=null)try{
                    var x=json.Deserialize<Dictionary<string,object>>(line);
                    string name=x["thread_name"] as string;
                    if(!String.IsNullOrWhiteSpace(name))names[(string)x["id"]]=name;
                }catch(ArgumentException){}catch(KeyNotFoundException){}
            }
            indexStamp=stamp;
        }
        public View Poll(bool think){
            string path;
            if(selector.Resolve(home,out path)){errors=0;selected=path;}
            else if(++errors>=3)selected="";
            var view=new View{Message=selector.Status,Theme=MiniTheme.Read(home),Path=selected};
            try{Titles();}catch(IOException){}catch(UnauthorizedAccessException){}
            if(selected!=""){
                var found=entries.FirstOrDefault(e=>e.Reader.PathValue==selected);
                if(found==null){
                    string id=ActiveChat.Id(DesktopRoute.Read(home));
                    if(id==""||!ActiveChat.MainChat(selected,id))return view;
                    // A resumed thread can have a new journal under the same ID.
                    foreach(var stale in entries.Where(e=>e.Id==id).ToArray()){
                        stale.Reader.Dispose();
                        entries.Remove(stale);
                    }
                    found=new Entry{Reader=new RolloutReader(selected),Id=id};
                }
                entries.Remove(found);
                entries.Insert(0,found);
                if(entries.Count>3){entries[3].Reader.Dispose();entries.RemoveAt(3);}
                view.Id=found.Id;
            }
            foreach(var e in entries){
                var r=e.Reader;
                r.Poll();
                if(r.Error!=""){if(e.Id==view.Id)view.Message="Журнал чата недоступен";continue;}
                string phase=r.State.Phase(think), title;
                if(e.Id==view.Id)view.Phase=phase;
                if(!names.TryGetValue(e.Id,out title))title=e.Id==view.Id?"Текущий чат":"Чат Codex";
                if(!r.State.Active&&r.State.CompletedUtc==DateTime.MinValue)continue;
                bool hidden=false;
                if(!r.State.Active){
                    bool? read=ReadReceipts.IsRead(home,e.Id,r.State.TurnId);
                    hidden=e.Completion.Hidden(r.State.TurnId,r.State.CompletedUtc,read,
                        !read.HasValue&&e.Id==view.Id&&Desktop.MainWindowFocused(),DateTime.UtcNow);
                }
                string detail=Caption(r.State);
                view.Cards.Add(new Card{Id=e.Id,Turn=r.State.TurnId,Title=title,Detail=detail,
                    Busy=r.State.Active,Failed=r.State.Failed,Read=hidden});
            }
            return view;
        }
        internal static string Caption(ActivityState state){
            if(!state.Active)return state.Failed?(state.FailureCode=="usage_limit_exceeded"?"Лимит исчерпан":"Работа прервана"):"Ответ готов";
            if(state.Pending.Count>0)return "Выполняется команда";
            if(state.ReasoningUtc>state.LastWorkUtc)return "Думаю";
            if(state.LastEventUtc>state.StartedUtc && state.LastWorkUtc==state.LastEventUtc)return "Команда выполнена";
            return "Думаю";
        }
        public void Dispose(){foreach(var e in entries)e.Reader.Dispose();}
    }

    internal static class Feed {
        public static List<Card> Merge(Activity.View local,Snapshot remote){
            var result=new List<Card>();
            foreach(var native in remote.Cards){
                var match=local.Cards.Where(c=>c.Title==native.Title).ToList();
                if(match.Count>1)continue;
                if(match.Count==1){
                    var item=match[0];
                    if(!native.Waiting && (item.Read || item.Busy!=native.Busy))continue;
                    var copy=new Card{Title=native.Title,Detail=native.Detail,Status=native.Status,Id=item.Id,Turn=item.Turn,
                        Busy=native.Busy,Waiting=native.Waiting,Failed=native.Failed||item.Failed,
                        Open=native.Open,Reply=native.Reply};
                    result.Add(copy);continue;
                }
                result.Add(native);
            }
            foreach(var card in local.Cards.Where(c=>!c.Read))
                if(!result.Any(c=>c.Title==card.Title&&c.Id==card.Id))result.Add(card);
            return result.OrderBy(c=>c.Waiting?0:c.Failed?1:c.Busy?2:3).Take(3).ToList();
        }
    }
}
