using System;using System.Linq;
namespace ShifrDesk {
 static class FailureTests {
  static string Event(DateTime at,string payload){return "{\"timestamp\":\""+at.ToString("o")+"\",\"type\":\"event_msg\",\"payload\":{"+payload+"}}";}
  public static void Run(Action<bool,string> check){DateTime now=DateTime.UtcNow;var r=new RolloutReader("unused");r.Feed(Event(now,"\"type\":\"task_started\",\"turn_id\":\"limit\""));
   r.Feed(Event(now,"\"type\":\"task_complete\",\"turn_id\":\"limit\",\"error\":{\"message\":\"You’ve hit your usage limit.\",\"codex_error_info\":\"usage_limit_exceeded\"}"));
   check(r.State.Phase(true,now)=="failed"&&r.State.FailureCode=="usage_limit_exceeded"&&!r.State.Active,"Real task_complete.error usage limit selects failure instead of joy");
   var s=new Settings();s.Bindings["ready"]="anim_shifr_joy_v1";check(s.Animation(r.State.Phase(true,now))=="failed","A configured completion celebration cannot override a limit failure");
   check(r.State.Phase(true,now.AddSeconds(9))=="idle","Limit failure returns to idle after the sad reaction");
   r.Feed(Event(now,"\"type\":\"task_started\",\"turn_id\":\"next\""));check(!r.State.Failed&&r.State.FailureCode==""&&r.State.Phase(false,now)=="working","The next turn clears the old limit failure");
   r.Feed(Event(now,"\"type\":\"task_complete\",\"turn_id\":\"old\",\"error\":{\"code\":\"rate_limit_exceeded\"}"));check(r.State.Active&&!r.State.Failed,"Another turn's error cannot mark the current answer failed");
   r.Feed(Event(now,"\"type\":\"task_complete\",\"turn_id\":\"next\",\"error\":null"));check(r.State.Phase(true,now)=="ready","Null completion error still permits a successful ready reaction");
   r.Feed(Event(now,"\"type\":\"task_complete\",\"turn_id\":\"next\",\"error\":\"Limit reached\""));check(r.State.Phase(true,now)=="failed","String-shaped completion errors also select the sad reaction");r.State.Clear();check(!r.State.Failed&&r.State.FailureCode=="","Reset clears failure details");
  }
 }
}
