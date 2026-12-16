using System;using System.IO;using System.Text;using System.Linq;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Text.RegularExpressions;using System.Web.Script.Serialization;
namespace ShifrDesk {
 public static class DesktopRoute {
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int length,out IntPtr stmt,IntPtr tail);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text(IntPtr stmt,int column);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
  static string Text(IntPtr p){if(p==IntPtr.Zero)return "";int size=0;while(size<1048576&&Marshal.ReadByte(p,size)!=0)size++;var bytes=new byte[size];Marshal.Copy(p,bytes,0,size);return Encoding.UTF8.GetString(bytes);}
  public static string Value(object value){if(value==null)return "";var text=value as string;if(text!=null)return text;var map=value as Dictionary<string,object>;object route;if(map!=null&&map.TryGetValue("route",out route)&&(route==null||route is string))return route as string??"";throw new IOException("Неизвестный формат маршрута Codex");}
  public static string Read(string home){var json=new JavaScriptSerializer{MaxJsonLength=67108864};string file=Path.Combine(home,".codex-global-state.sqlite");if(File.Exists(file)){IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;try{if(sqlite3_open_v2(Encoding.UTF8.GetBytes(file+"\0"),out db,1,IntPtr.Zero)!=0)throw new IOException("Состояние Codex временно недоступно");string sql="SELECT scope,key,value FROM settings WHERE key IN ('electron-renderer-content-owner','desktop-last-route-v1')";if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out stmt,IntPtr.Zero)!=0)throw new IOException("Формат состояния Codex недоступен");var routes=new Dictionary<string,string>();string owner="";int result;while((result=sqlite3_step(stmt))==100){string scope=Text(sqlite3_column_text(stmt,0)),key=Text(sqlite3_column_text(stmt,1)),value=Text(sqlite3_column_text(stmt,2));if(key=="electron-renderer-content-owner"&&scope=="global")owner=json.Deserialize<string>(value);else if(key=="desktop-last-route-v1")routes[scope]=value;}if(result!=101)throw new IOException("Состояние Codex занято");string route;if(owner!=""&&routes.TryGetValue("electron-owner-atoms:"+owner,out route))return Value(json.DeserializeObject(route));if(owner==""&&routes.Count==1)return Value(json.DeserializeObject(routes.Values.First()));throw new IOException("Открытый чат Codex ещё не определён");}finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);if(db!=IntPtr.Zero)sqlite3_close(db);}}
   var root=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(home,".codex-global-state.json")));object raw;string active=root.TryGetValue("electron-renderer-content-owner",out raw)?Convert.ToString(raw):"";object atoms;if(root.TryGetValue("electron-owner-atoms:"+active,out atoms)){var map=atoms as Dictionary<string,object>;if(map!=null&&map.TryGetValue("desktop-last-route-v1",out raw))return Value(raw);}throw new IOException("Открытый чат Codex не найден");
  }
 }
 public class ActiveChat {
  string id="",cached="";DateTime nextScan;public string Status="";
  public static string Id(string route){var match=Regex.Match(route??"",@"^/local/([0-9a-fA-F-]{36})(?:[/?#]|$)");Guid value;return match.Success&&Guid.TryParse(match.Groups[1].Value,out value)?value.ToString():"";}
  static IEnumerable<string> Files(string dir){if(!Directory.Exists(dir))yield break;string[] files,dirs;try{files=Directory.GetFiles(dir,"*.jsonl");dirs=Directory.GetDirectories(dir);}catch{yield break;}foreach(var file in files)yield return file;foreach(var child in dirs){if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0)continue;foreach(var file in Files(child))yield return file;}}
  public static bool MainChat(string file,string id){try{using(var input=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))){var line=new StringBuilder();int ch;while(line.Length<65536&&(ch=input.Read())>=0&&ch!='\n')line.Append((char)ch);var root=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(line.ToString());if(Convert.ToString(root["type"])!="session_meta")return false;var p=root["payload"] as Dictionary<string,object>;object value;if(p==null||!p.TryGetValue("id",out value)||!String.Equals(Convert.ToString(value),id,StringComparison.OrdinalIgnoreCase))return false;if(p.TryGetValue("agent_path",out value)&&value!=null)return false;if(p.TryGetValue("source",out value)&&value is Dictionary<string,object>)return false;if(p.TryGetValue("thread_source",out value)&&(Convert.ToString(value)=="subagent"||Convert.ToString(value)=="guardian_review"))return false;return true;}}catch{return false;}}
  public static string Latest(string home,string target){
   foreach(string folder in new[]{"sessions","archived_sessions"}){
    var match=Files(Path.Combine(home,folder))
     .Where(f=>Path.GetFileName(f).IndexOf(target,StringComparison.OrdinalIgnoreCase)>=0)
     .OrderByDescending(f=>File.GetLastWriteTimeUtc(f))
     .ThenByDescending(f=>Path.GetFileName(f),StringComparer.Ordinal)
     .FirstOrDefault(f=>MainChat(f,target));
    if(match!=null)return match;
   }
   return "";
  }
  public bool Resolve(string home,out string path){path="";try{string next=Id(DesktopRoute.Read(home));if(next==""){id=cached="";Status="В открытом разделе нет локального чата";return true;}if(next!=id){id=next;cached="";nextScan=DateTime.MinValue;}if(cached!=""&&!File.Exists(cached))cached="";if(DateTime.UtcNow>=nextScan){
    nextScan=DateTime.UtcNow.AddSeconds(2);
    cached=Latest(home,id);
   }
   path=cached;Status=path==""?"Журнал открытого чата ещё не появился":"Следую за открытым чатом Codex";return true;}catch(Exception){Status="Не удалось прочитать открытый чат; повторяю проверку";return false;}}
 }
}
